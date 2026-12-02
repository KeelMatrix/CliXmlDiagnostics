"""Run the documented consumer with equivalent scratch paths and a failing restore."""
import os
from pathlib import Path
import subprocess
import sys
import tempfile

SCRIPT = Path(__file__).with_name("consumer.ps1").resolve()


def exercise(feed):
    package, = feed.glob("*.nupkg")
    with tempfile.TemporaryDirectory() as temporary:
        root = Path(temporary)
        scratch = root / "consumer scratch"
        scratch.mkdir()
        sibling = scratch / ("clixml-consumer-" + "0" * 32)
        sibling.mkdir()
        marker = sibling / "keep.txt"
        marker.write_text("unrelated")
        invalid = root / "invalid"
        invalid.mkdir()
        (invalid / package.name).write_bytes(b"Invalid package fixture")
        env = dict(os.environ, TMP=str(scratch), TEMP=str(scratch), TMPDIR=str(scratch), DOTNET_CLI_UI_LANGUAGE="en-US")
        for path in (None, str(scratch), str(scratch) + os.sep):
            for source in (feed, invalid):
                command = ["pwsh", "-NoProfile", "-File", str(SCRIPT), "-Feed", str(source.resolve()),
                           "-Framework", "net10.0"]
                if path is not None:
                    command.extend(["-Scratch", path])
                result = subprocess.run(command, capture_output=True, text=True, errors="replace", env=env)
                output = result.stdout + result.stderr
                if source == feed:
                    passed = result.returncode == 0 and ".NETCoreApp,Version=v8.0" in output
                else:
                    archive_error = any(word in output.lower() for word in ("central directory", "corrupt"))
                    passed = result.returncode != 0 and archive_error and "Unexpected consumer directory" not in output
                if not passed:
                    raise RuntimeError(f"Consumer returned {result.returncode} for {source} and {path!r}\n{output}")
                if set(scratch.glob("clixml-consumer-*")) != {sibling} or marker.read_text() != "unrelated":
                    raise RuntimeError("Consumer cleanup changed a sibling or left its workspace behind")
                print(f"{path!r}: {source.name}, exit {result.returncode}, cleanup verified")


if __name__ == "__main__":
    exercise(Path(sys.argv[1]))
