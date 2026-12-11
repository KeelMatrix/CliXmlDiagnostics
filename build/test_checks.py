import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

from check_release import check_release_readme, release_notes
from inspect_package import check_catalog, check_tags, ID, PROJECT, REPOSITORY, ROOT


README_MARKERS = {
    "unreleased badge": "![Status: Unreleased](https://img.shields.io/badge/Status-Unreleased-yellow)",
    "unreleased notice": ("> [!IMPORTANT]\n> This project is currently under active development and has not yet\n"
                          "> been released. The NuGet package is not available at this time.\n"
                          "> Installation instructions are provided in anticipation of the first\n> public release."),
    "coming-soon heading": "## Installation (Coming Soon)",
}


IGNORE_CASES = {
    "bin/": "src/App/bin/test.dll", "obj/": "src/App/obj/restore.json",
    ".vs/": ".vs/launch", ".idea/": ".idea/workspace.xml", ".vscode/": ".vscode/settings.json",
    "*.user": "Example.csproj.user", "*.suo": "Example.suo", "*.userprefs": "Example.userprefs",
    "*.log": "restore.log", "*.cache": "local.cache", "TestResults/": "TestResults/run.trx",
    ".env.*": ".env.local", "*.nupkg": "feed/example.nupkg",
    "**/Properties/launchSettings.json": "src/App/Properties/launchSettings.json",
}


def check_ignores(directory):
    paths = set(IGNORE_CASES.values())
    result = subprocess.run(["git", "check-ignore", "--no-index", "--", *sorted(paths)], cwd=directory,
                            capture_output=True, text=True)
    if result.returncode not in (0, 1):
        raise RuntimeError(result.stderr)
    visible = paths.difference(result.stdout.splitlines())
    if visible:
        raise ValueError("Unignored local artifact: " + ", ".join(sorted(visible)))


class MaintenanceChecks(unittest.TestCase):
    def test_release_install_section(self):
        command = f"dotnet add package {ID} --version 0.1.0"
        finalized = "## Install\r\n\r\n```sh\r\n" + command + "\r\n```\r\n"
        check_release_readme(finalized, "0.1.0", "README")
        for heading in ("## Setup", "## Install\n## Install"):
            with self.subTest(heading=heading), self.assertRaisesRegex(ValueError, "expected one ## Install"):
                check_release_readme(finalized.replace("## Install", heading), "0.1.0", "README")
        for install in ("", command.replace("0.1.0", "0.2.0"), command + "\n" + command):
            with self.subTest(install=install), self.assertRaisesRegex(ValueError, "Install version mismatch"):
                check_release_readme(finalized.replace(command, install), "0.1.0", "README")

    def test_tagged_readmes(self):
        # Exercise the tag workflow command on a finalized checkout fixture.
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            project = root / "src" / ID
            project.mkdir(parents=True)
            (root / "build").mkdir()
            shutil.copyfile(ROOT / "global.json", root / "global.json")
            script = root / "build/check_release.py"
            shutil.copyfile(ROOT / "build/check_release.py", script)
            (project / (ID + ".csproj")).write_text(
                '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net8.0</TargetFramework>'
                '<Version>0.1.0</Version></PropertyGroup></Project>')
            (root / "CHANGELOG.md").write_text(
                "## [Unreleased]\n\n## [0.1.0] - 2026-01-01\n\n### Added\n\n- Decode captures.\n")
            finalized = ("> [!IMPORTANT]\n> Escape untrusted output.\n\n## Install\n\n"
                         f"```sh\ndotnet add package {ID} --version 0.1.0\n```\n")
            paths = (root / "README.md", project / "README.md")
            for path in paths:
                path.write_text(finalized)
            command = [sys.executable, str(script), "v0.1.0"]
            good = subprocess.run(command, cwd=root, capture_output=True, text=True)
            self.assertEqual(0, good.returncode, good.stderr)
            self.assertIn("Decode captures.", good.stdout)
            for path in paths:
                for message, marker in README_MARKERS.items():
                    with self.subTest(path=path, marker=message):
                        path.write_text(finalized + "\n" + marker)
                        result = subprocess.run(command, cwd=root, capture_output=True, text=True)
                        self.assertNotEqual(0, result.returncode)
                        self.assertIn(f"{path.resolve()}: {message}", result.stderr)
                path.write_text(finalized)

    def test_catalog_matches_all_packable_projects(self):
        source = (ROOT / "keelmatrix.website.json").read_text()
        props = {"IsPackable": "true", "PackageId": ID, "PackageTags": "keelmatrix-primary;keelmatrix-public-product",
                 "RepositoryUrl": REPOSITORY, "PackageProjectUrl": REPOSITORY}
        projects = [(PROJECT, props), (ROOT / "tests.csproj", {"IsPackable": "false"})]
        self.assertEqual(props, check_catalog(projects, source))
        for key in ("role", "visibility", "schemaVersion", "packages", ID):
            duplicate = source.replace('"' + key + '":', '"' + key + '": null, "' + key + '":')
            with self.subTest(key=key), self.assertRaisesRegex(ValueError, "Duplicate"):
                check_catalog(projects, duplicate)
        for changed in (source.replace(ID, "Other"), source.replace("primary", "component"),
                        source.replace("public-product", "internal-package")):
            with self.assertRaises(ValueError):
                check_catalog(projects, changed)
        for added in (dict(props, PackageId="Other"), props):
            with self.assertRaises(ValueError):
                check_catalog(projects + [(ROOT / "extra.csproj", added)], source)
        for changes in ({"PackageProjectUrl": "https://example.org"}, {"RepositoryUrl": REPOSITORY + ".git"},
                        {"PackageProjectUrl": REPOSITORY + "/", "RepositoryUrl": REPOSITORY + "/"}):
            with self.assertRaises(ValueError):
                check_catalog([(PROJECT, dict(props, **changes))], source)

    def test_classifications_preserve_case_and_multiplicity(self):
        tags = ["keelmatrix-primary", "keelmatrix-public-product"]
        for i in range(len(tags)):
            for changed in (tags[:i] + tags[i + 1:], tags + [tags[i]], tags + [tags[i].upper()],
                            [tags[i].upper(), tags[1 - i]], tags + ["keelmatrix-component"],
                            tags + ["keelmatrix-internal-package"]):
                with self.subTest(tags=changed), self.assertRaises(ValueError):
                    check_tags(changed)

    def test_release_state(self):
        final = "# Changelog\n\n## [Unreleased]\n\n## [0.1.0] - 2026-01-01\n\n### Added\n\n- Decode captures.\n"
        self.assertIn("Decode captures", release_notes("v0.1.0", "0.1.0", final))
        for tag, version, log in [
            ("v0.1.1", "0.1.0", final), ("v0.1.1", "0.1.1", final),
            ("v0.1.0", "0.1.0", final.replace("2026-01-01", "2026-02-30")),
            ("v0.1.0", "0.1.0", final.replace("Decode captures", "Planned")),
            ("v0.1.0", "0.1.0", "## [Unreleased]\n- Planned 0.1.0\n"),
        ]:
            with self.assertRaises(ValueError):
                release_notes(tag, version, log)

    def test_ignore_rules(self):
        root = Path(__file__).resolve().parents[1]
        check_ignores(root)
        with tempfile.TemporaryDirectory() as tmp:
            subprocess.run(["git", "init", "-q", "--template=", tmp], check=True)
            rules = (root / ".gitignore").read_text()
            # Do not allow a global ignore file to hide the missing repository rule.
            (Path(tmp) / "no-excludes").touch()
            subprocess.run(["git", "config", "core.excludesFile", str(Path(tmp) / "no-excludes")], cwd=tmp, check=True)
            ignore_file = Path(tmp) / ".gitignore"
            ignore_file.write_text(rules)
            check_ignores(tmp)
            for pattern, path in IGNORE_CASES.items():
                with self.subTest(pattern=pattern), self.assertRaises(ValueError) as error:
                    ignore_file.write_text("\n".join(line for line in rules.splitlines() if line != pattern))
                    check_ignores(tmp)
                self.assertIn(path, str(error.exception))

    def test_release_categories_and_initial_history(self):
        initial = "## [Unreleased]\n\n## [0.1.0] - 2026-01-01\n\n"
        added = "### Added\n\n- Decode captured messages.\n"
        for phrase in ("now", "no longer", "previously", "formerly", "used to", "fixed", "fixes",
                       "corrected", "resolved", "addressed", "this removes", "this fixes", "changed from"):
            with self.subTest(phrase=phrase), self.assertRaises(ValueError):
                release_notes("v0.1.0", "0.1.0", initial + added.replace("Decode", phrase.upper() + " decode"))
        for notes in ("- Decode input.", added + added, added + "### Fixed\n- Fix a regression.",
                      "### Changed\n- Preserve text.", "### Security\n- Set bounds.", "### Fixed\n- Decode.",
                      "### Added\n", "### Other\n- Decode.", "#### Added\n- Decode.",
                      added + initial, added + "## Fixed\n- Correction.",
                      added + "## [0.1.0] - 2026-01-01\n" + added):
            with self.subTest(notes=notes), self.assertRaises(ValueError):
                release_notes("v0.1.0", "0.1.0", initial + notes)
        later = initial.replace("0.1.0", "0.1.1") + "### Fixed\n- Corrected stream handling.\n" + added
        self.assertIn("Corrected", release_notes("v0.1.1", "0.1.1", later))


if __name__ == "__main__":
    unittest.main()
