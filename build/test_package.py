"""Exercise the pre-publication inspector with the actual archive and altered symbol packages."""
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
from xml.etree import ElementTree as ET
from zipfile import ZipFile

from inspect_package import ID, ROOT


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
    check_rejections(Path(sys.argv[1]))
