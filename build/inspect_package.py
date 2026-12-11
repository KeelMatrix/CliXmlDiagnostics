"""Inspect the shipping and symbol archives in place. Run from the repository root."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import struct
import subprocess
from xml.etree import ElementTree as ET
from zipfile import ZipFile

from check_release import check_release_readme

ROOT = Path(__file__).resolve().parents[1]
PROJECT = ROOT / "src/KeelMatrix.CliXmlDiagnostics/KeelMatrix.CliXmlDiagnostics.csproj"
ID = "KeelMatrix.CliXmlDiagnostics"
REPOSITORY = "https://github.com/KeelMatrix/CliXmlDiagnostics"
FRAMEWORKS = {"net8.0", "netstandard2.0"}


def require(condition, message):
    if not condition:
        raise ValueError(message)


def metadata(project):
    props = "IsPackable,PackageId,PackageVersion,PackageTags,PackageProjectUrl,RepositoryUrl,TargetFrameworks,PackageReadmeFile,PackageIcon"
    data = subprocess.check_output(["dotnet", "msbuild", str(project), "-nologo", "-getProperty:" + props], cwd=ROOT)
    return json.loads(data)["Properties"]


def check_members(archive, expected):
    names = archive.namelist()
    require(len(names) == len(set(names)), "Duplicate archive entry")
    core = [n for n in names if re.fullmatch(r"package/services/metadata/core-properties/[^/]+\.psmdcp", n)]
    require(len(core) == 1, "Missing or ambiguous package properties")
    expected = expected | {"[Content_Types].xml", "_rels/.rels", ID + ".nuspec", core[0]}
    require(set(names) == expected, "Unexpected archive member set: " + str(set(names) ^ expected))


def unique_keys(pairs):
    result = {}
    for key, value in pairs:
        require(key not in result, "Duplicate catalog key " + key)
        result[key] = value
    return result


def check_tags(tags):
    sentinels = sorted(t for t in tags if t.lower().startswith("keelmatrix-"))
    require(sentinels == ["keelmatrix-primary", "keelmatrix-public-product"], "Incorrect classification tags")


def check_catalog(projects, source):
    manifest = json.loads(source, object_pairs_hook=unique_keys)
    require(manifest == {"schemaVersion": 1, "packages": {ID: {"visibility": "public-product", "role": "primary"}}},
            "Website classification mismatch")
    require(type(manifest["schemaVersion"]) is int, "Invalid catalog schema version")
    shipping = [(path, props) for path, props in projects if props["IsPackable"].lower() == "true"]
    require([(path, p["PackageId"]) for path, p in shipping] == [(PROJECT, ID)],
            "Packable projects must match the catalog")
    p = shipping[0][1]
    require(p["PackageProjectUrl"] == p["RepositoryUrl"] == REPOSITORY, "Incorrect canonical repository URL")
    check_tags(p["PackageTags"].split(";"))
    return p


def check_identity(archive, version, sha):
    metadata_nodes = ET.fromstring(archive.read(ID + ".nuspec")).findall("{*}metadata")
    require(len(metadata_nodes) == 1, "Expected one nuspec metadata element")
    meta = metadata_nodes[0]
    for field, expected in {"id": ID, "version": version}.items():
        nodes = meta.findall("{*}" + field)
        require(len(nodes) == 1 and nodes[0].text == expected, "Incorrect nuspec " + field)
    repos = meta.findall("{*}repository")
    require(len(repos) == 1 and repos[0].get("type") == "git" and repos[0].get("url") == REPOSITORY
            and repos[0].get("commit") == sha, "Incorrect source revision or repository")
    return meta


def check(feed, release=False):
    paths = [ROOT / path for path in subprocess.check_output(
        ["git", "ls-files", "--cached", "--others", "--exclude-standard", "--", "*.csproj"], cwd=ROOT,
        text=True).splitlines()]
    p = check_catalog([(path, metadata(path)) for path in paths], (ROOT / "keelmatrix.website.json").read_text())
    require(set(p["TargetFrameworks"].split(";")) == FRAMEWORKS, "Unexpected library targets")
    tags = p["PackageTags"].split(";")
    stem = ID + "." + p["PackageVersion"]
    require({f.name for f in feed.iterdir()} == {stem + ".nupkg", stem + ".snupkg"}, "Unexpected artifact set")
    asset = {f: f"lib/{f}/{ID}" for f in FRAMEWORKS}
    sha = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip()
    with ZipFile(feed / (stem + ".nupkg")) as package:
        check_members(package, {a + ext for a in asset.values() for ext in (".dll", ".xml")} | {"README.md", "LICENSE", "icon.png"})
        meta = check_identity(package, p["PackageVersion"], sha)
        for field, expected in {"authors": "KeelMatrix", "license": "MIT",
                                "readme": "README.md", "icon": "icon.png", "projectUrl": p["PackageProjectUrl"]}.items():
            values = [node.text for node in meta.findall("{*}" + field)]
            require(values == [expected], "Incorrect nuspec field " + field)
        tag_nodes = meta.findall("{*}tags")
        require(len(tag_nodes) == 1, "Expected one packed tags element")
        packed_tags = (tag_nodes[0].text or "").split()
        check_tags(packed_tags)
        require(sorted(packed_tags) == sorted(tags), "Packed tags differ")
        require(not meta.findall(".//{*}dependency"), "Unexpected runtime dependency")
        packed_readme = package.read("README.md")
        if release:
            check_release_readme(packed_readme.decode("utf-8-sig"), p["PackageVersion"], "Packed README.md")
        require(packed_readme == (PROJECT.parent / "README.md").read_bytes(), "Packed README mismatch")
        require(package.read("LICENSE") == (ROOT / "LICENSE").read_bytes(), "Packed license mismatch")
        icon = package.read("icon.png")
        require(icon == (ROOT / "icon.png").read_bytes(), "Icon byte mismatch")
        require(icon.startswith(b"\x89PNG\r\n\x1a\n") and icon[12:16] == b"IHDR" and
                struct.unpack(">II", icon[16:24]) == (512, 512) and len(icon) <= 200 * 1024, "Invalid icon properties")
        print("icon.png", len(icon), hashlib.sha256(icon).hexdigest())
    with ZipFile(feed / (stem + ".snupkg")) as symbols:
        check_members(symbols, {a + ".pdb" for a in asset.values()})
        check_identity(symbols, p["PackageVersion"], sha)
        for a in asset.values():
            pdb = symbols.read(a + ".pdb")
            require(pdb[:4] == b"BSJB" and sha.encode() in pdb and b"raw.githubusercontent.com" in pdb,
                    "Missing portable symbols or source mapping for " + a)
    subprocess.run(["dotnet", "run", "--file", str(ROOT / "build/CheckSymbols.cs"), "--",
                    str((feed / (stem + ".nupkg")).resolve()), str((feed / (stem + ".snupkg")).resolve()),
                    *sorted(asset.values())], cwd=ROOT, check=True)
    for f in sorted(feed.iterdir()):
        print(f.name, hashlib.sha256(f.read_bytes()).hexdigest())


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("feed", type=Path)
    parser.add_argument("--release", action="store_true", help="Require finalized installation text in the package README.")
    args = parser.parse_args()
    check(args.feed, args.release)
