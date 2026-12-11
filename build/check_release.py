"""Validate a version tag against the package, finalized READMEs and dated release entry."""
from datetime import date
from pathlib import Path
import re
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
ID = "KeelMatrix.CliXmlDiagnostics"
FIRST_VERSION = "0.1.0"
CATEGORIES = {"Added", "Changed", "Deprecated", "Removed", "Fixed", "Security"}
INITIAL_HISTORY = re.compile(
    r"\b(now|no\s+longer|previously|formerly|used\s+to|fixed|fixes|corrected|resolved|"
    r"addressed|this\s+removes|this\s+fixes|changed\s+from)\b", re.IGNORECASE)


def check_release_readme(text, version, location):
    # GitHub renders the notice as a block quote, which can wrap across lines.
    prose = " ".join(re.sub(r"(?m)^[ \t]*>[ \t]?", "", text).lower().split())
    markers = {
        "unreleased notice": ("this project is currently under active development and has not yet been released",
                              "the nuget package is not available at this time",
                              "installation instructions are provided in anticipation of the first public release"),
        "unreleased badge": ("![status: unreleased]", "img.shields.io/badge/status-unreleased-yellow"),
    }
    for marker, phrases in markers.items():
        if any(phrase in prose for phrase in phrases):
            raise ValueError(f"{location}: {marker}")
    lines = text.splitlines()
    if any(re.fullmatch(r"#{1,6}\s+Installation\s+\(Coming Soon\)(?:\s+#+)?", line.strip(), re.I)
           for line in lines):
        raise ValueError(f"{location}: coming-soon heading")
    if lines.count("## Install") != 1:
        raise ValueError(f"{location}: expected one ## Install heading")
    if re.findall(r"(?m)^dotnet add package " + re.escape(ID) + r" --version (\S+)\r?$", text) != [version]:
        raise ValueError("Install version mismatch in " + str(location))


def release_notes(tag, version, changelog):
    if not re.fullmatch(r"v(?:0|[1-9]\d*)(?:\.(?:0|[1-9]\d*)){2}", tag) or tag != "v" + version:
        raise ValueError("Tag must match the suffix-free package version")
    sections = re.split(r"(?m)^## ", changelog)[1:]
    if not sections or sections[0].splitlines()[0] != "[Unreleased]" or len(sections) < 2:
        raise ValueError("Expected Unreleased and a separate dated release section")
    if any(s.splitlines()[0] == "[Unreleased]" for s in sections[1:]):
        raise ValueError("Duplicate Unreleased section")
    if version == FIRST_VERSION and len(sections) != 2:
        raise ValueError("The initial changelog must have only Unreleased and the first release")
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
    parts = re.split(r"(?m)^[ ]{0,3}(#{1,6}[ \t]+[^\n]*)$", notes)
    headings = parts[1::2]
    categories = [heading.removeprefix("### ") for heading in headings]
    if (parts[0].strip() or not headings or any(h != "### " + c or c not in CATEGORIES
                                               for h, c in zip(headings, categories))
            or len(categories) != len(set(categories))
            or any(not re.search(r"(?m)^- \S", body) for body in parts[2::2])):
        raise ValueError("Expected a distinct changelog category with entries in each section")
    if version == FIRST_VERSION and (categories != ["Added"] or INITIAL_HISTORY.search(notes)):
        raise ValueError("Describe initial capabilities under Added only")
    return notes.strip()


if __name__ == "__main__":
    project = ROOT / "src" / ID
    version = subprocess.check_output(["dotnet", "msbuild", str(project), "-getProperty:PackageVersion"],
                                      cwd=ROOT, text=True).strip()
    for path in (ROOT / "README.md", project / "README.md"):
        check_release_readme(path.read_text(encoding="utf-8-sig"), version, path)
    print(release_notes(sys.argv[1], version, (ROOT / "CHANGELOG.md").read_text()))
