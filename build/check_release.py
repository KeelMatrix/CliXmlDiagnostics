"""Validate a version tag against the package, install commands and dated release entry."""
from datetime import date
from pathlib import Path
import re
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
ID = "KeelMatrix.CliXmlDiagnostics"


def release_notes(tag, version, changelog):
    if not re.fullmatch(r"v(?:0|[1-9]\d*)(?:\.(?:0|[1-9]\d*)){2}", tag) or tag != "v" + version:
        raise ValueError("Tag must match the suffix-free package version")
    sections = re.split(r"(?m)^## ", changelog)[1:]
    if not sections or sections[0].splitlines()[0] != "[Unreleased]" or len(sections) < 2:
        raise ValueError("Expected Unreleased and a separate dated release section")
    if tag[1:] in sections[0] or len(sections[0].splitlines()) > 1 and sections[0].partition("\n")[2].strip():
        raise ValueError("Finalize unreleased entries before tagging")
    heading, _, notes = sections[1].partition("\n")
    match = re.fullmatch(r"\[" + re.escape(version) + r"\] - (\d{4}-\d{2}-\d{2})", heading)
    if not match or date.fromisoformat(match[1]) > date.today():
        raise ValueError("Missing matching finalized release date")
    if sum(s.startswith("[" + version + "]") for s in sections) != 1:
        raise ValueError("Ambiguous release entry")
    if not re.search(r"(?m)^- \S", notes) or re.search(r"(?i)\b(unreleased|planned|pending|TBD|not yet published)\b", notes):
        raise ValueError("Missing finalized release notes")
    return notes.strip()


if __name__ == "__main__":
    project = ROOT / "src" / ID
    version = subprocess.check_output(["dotnet", "msbuild", str(project), "-getProperty:PackageVersion"],
                                      cwd=ROOT, text=True).strip()
    for path in (ROOT / "README.md", project / "README.md"):
        if re.findall(r"(?m)^dotnet add package " + re.escape(ID) + r" --version (\S+)$", path.read_text()) != [version]:
            raise ValueError("Install version mismatch in " + str(path))
    print(release_notes(sys.argv[1], version, (ROOT / "CHANGELOG.md").read_text()))
