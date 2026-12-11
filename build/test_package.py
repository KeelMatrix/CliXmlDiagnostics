"""Exercise the pre-publication inspector on the built archives and isolated negative controls."""
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
from xml.etree import ElementTree as ET
from zipfile import ZipFile

from inspect_package import ID, ROOT
from test_checks import README_MARKERS


def check_release_readmes(feed):
    command = [sys.executable, "-B", str(ROOT / "build/inspect_package.py")]
    subprocess.run([*command, str(feed), "--release"], cwd=ROOT, check=True)
    package, = feed.glob("*.nupkg")
    symbols, = feed.glob("*.snupkg")
    with tempfile.TemporaryDirectory() as tmp, ZipFile(package) as original:
        shutil.copyfile(symbols, Path(tmp) / symbols.name)
        for message, marker in README_MARKERS.items():
            with ZipFile(Path(tmp) / package.name, "w") as changed:
                for entry in original.infolist():
                    data = original.read(entry)
                    if entry.filename == "README.md":
                        data += ("\n" + marker + "\n").encode()
                    changed.writestr(entry.filename, data, compress_type=entry.compress_type)
            result = subprocess.run([*command, tmp, "--release"], cwd=ROOT, capture_output=True, text=True)
            if result.returncode == 0 or "Packed README.md: " + message not in result.stderr:
                raise ValueError(f"Unexpected release inspection for {message}: {result.returncode}\n{result.stderr}")
            print("Rejected packed README:", message)


def check_rejections(feed):
    package, = feed.glob("*.nupkg")
    symbols, = feed.glob("*.snupkg")
    manifest = ID + ".nuspec"
    with ZipFile(symbols) as archive:
        contents = {name: archive.read(name) for name in archive.namelist()}
    first, second = sorted(name for name in contents if name.endswith(".pdb"))
    cases = [
        ("transposed", {first: contents[second], second: contents[first]}, "Portable PDB does not match"),
        ("duplicate first", {second: contents[first]}, "Portable PDB does not match"),
        ("duplicate second", {first: contents[second]}, "Portable PDB does not match"),
    ]
    for field, value in (("id", ID + ".Other"), ("version", "9.9.9"), ("commit", "0" * 40),
                         ("url", "https://example.org"), ("type", "other")):
        root = ET.fromstring(contents[manifest])
        meta = root.find("{*}metadata")
        if field in ("id", "version"):
            meta.find("{*}" + field).text = value
            expected = "Incorrect nuspec " + field
        else:
            meta.find("{*}repository").set(field, value)
            expected = "Incorrect source revision or repository"
        cases.append((field, {manifest: ET.tostring(root)}, expected))

    with tempfile.TemporaryDirectory() as tmp:
        local = Path(tmp)
        shutil.copyfile(package, local / package.name)
        for name, changes, expected in cases:
            with ZipFile(local / symbols.name, "w") as archive:
                for entry, data in contents.items():
                    archive.writestr(entry, changes.get(entry, data))
            result = subprocess.run([sys.executable, "-B", str(ROOT / "build/inspect_package.py"), tmp],
                                    cwd=ROOT, capture_output=True, text=True)
            if result.returncode == 0 or expected not in result.stderr:
                raise ValueError(f"Unexpected inspector outcome for {name}: {result.returncode}\n{result.stderr}")
            print("Rejected symbol package:", name)


if __name__ == "__main__":
    feed = Path(sys.argv[1])
    check_release_readmes(feed)
    check_rejections(feed)
