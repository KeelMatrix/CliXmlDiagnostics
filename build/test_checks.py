import subprocess
import tempfile
import unittest
from pathlib import Path

from check_release import release_notes


def check_ignores(directory):
    for path in ("src/App/bin/test.dll", "src/App/obj/build.cache", ".vs/launch", ".idea/workspace.xml",
                 "Example.csproj.user", "TestResults/run.trx", ".env.local", "feed/example.nupkg"):
        if subprocess.run(["git", "check-ignore", "--no-index", "-q", "--", path], cwd=directory).returncode != 0:
            raise ValueError("Unignored local artifact: " + path)


class MaintenanceChecks(unittest.TestCase):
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
            subprocess.run(["git", "init", "-q", tmp], check=True)
            rules = (root / ".gitignore").read_text()
            (Path(tmp) / ".gitignore").write_text(rules.replace("*.user\n", ""))
            # Do not allow a global ignore file to hide the missing repository rule.
            (Path(tmp) / "no-excludes").touch()
            subprocess.run(["git", "config", "core.excludesFile", str(Path(tmp) / "no-excludes")], cwd=tmp, check=True)
            with self.assertRaisesRegex(ValueError, "Example.csproj.user"):
                check_ignores(tmp)


if __name__ == "__main__":
    unittest.main()
