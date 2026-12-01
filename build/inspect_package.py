"""Inspect the shipping and symbol archives in place. Run from the repository root."""
import hashlib
import json
from pathlib import Path
import re
import struct
import subprocess
import sys
from xml.etree import ElementTree as ET
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[1]
PROJECT = ROOT / "src/KeelMatrix.CliXmlDiagnostics/KeelMatrix.CliXmlDiagnostics.csproj"
ID = "KeelMatrix.CliXmlDiagnostics"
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


def check(feed):
    p = metadata(PROJECT)
    require(p["PackageId"] == ID and p["IsPackable"] == "true", "Shipping identity mismatch")
    require(set(p["TargetFrameworks"].split(";")) == FRAMEWORKS, "Unexpected library targets")
    manifest = json.loads((ROOT / "keelmatrix.website.json").read_text())
    require(manifest == {"schemaVersion": 1, "packages": {ID: {"visibility": "public-product", "role": "primary"}}},
            "Website classification mismatch")
    tags = set(p["PackageTags"].split(";"))
    require({t for t in tags if t.startswith("keelmatrix-")} == {"keelmatrix-public-product", "keelmatrix-primary"},
            "Incorrect classification tags")
    stem = ID + "." + p["PackageVersion"]
    require({f.name for f in feed.iterdir()} == {stem + ".nupkg", stem + ".snupkg"}, "Unexpected artifact set")
    asset = {f: f"lib/{f}/{ID}" for f in FRAMEWORKS}
    sha = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip()
    with ZipFile(feed / (stem + ".nupkg")) as package:
        check_members(package, {a + ext for a in asset.values() for ext in (".dll", ".xml")} | {"README.md", "LICENSE", "icon.png"})
        meta = ET.fromstring(package.read(ID + ".nuspec")).find("{*}metadata")
        for field, expected in {"id": ID, "version": p["PackageVersion"], "authors": "KeelMatrix", "license": "MIT",
                                "readme": "README.md", "icon": "icon.png", "projectUrl": p["PackageProjectUrl"]}.items():
            require(meta.findtext("{*}" + field) == expected, "Incorrect nuspec field " + field)
        repo = meta.find("{*}repository")
        require(repo.get("type") == "git" and repo.get("url") == p["RepositoryUrl"] and repo.get("commit") == sha,
                "Incorrect source revision or repository")
        require(set(meta.findtext("{*}tags").split()) == tags, "Packed tags differ")
        require(not meta.findall(".//{*}dependency"), "Unexpected runtime dependency")
        require(package.read("README.md") == (PROJECT.parent / "README.md").read_bytes(), "Packed README mismatch")
        require(package.read("LICENSE") == (ROOT / "LICENSE").read_bytes(), "Packed license mismatch")
        icon = package.read("icon.png")
        require(icon == (ROOT / "icon.png").read_bytes(), "Icon byte mismatch")
        require(icon.startswith(b"\x89PNG\r\n\x1a\n") and icon[12:16] == b"IHDR" and
                struct.unpack(">II", icon[16:24]) == (512, 512) and len(icon) <= 200 * 1024, "Invalid icon properties")
        print("icon.png", len(icon), hashlib.sha256(icon).hexdigest())
    with ZipFile(feed / (stem + ".snupkg")) as symbols:
        check_members(symbols, {a + ".pdb" for a in asset.values()})
        for a in asset.values():
            pdb = symbols.read(a + ".pdb")
            require(pdb[:4] == b"BSJB" and sha.encode() in pdb and b"raw.githubusercontent.com" in pdb,
                    "Missing portable symbols or source mapping for " + a)
    for f in sorted(feed.iterdir()):
        print(f.name, hashlib.sha256(f.read_bytes()).hexdigest())


if __name__ == "__main__":
    check(Path(sys.argv[1]))
