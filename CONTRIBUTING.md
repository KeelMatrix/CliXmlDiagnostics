# Contributing

Use SDK 10.0.404, PowerShell 7.4 or later and Python 3.10 or later. Run these commands from the repository root.

```powershell
dotnet restore --locked-mode
dotnet test -c Release --filter FullyQualifiedName~DecoderTests
./build/check.ps1 -Stage Source
./build/check.ps1
./build/consumer.ps1 -Feed artifacts/packages -Framework net10.0
```

The source check builds both targets. Its .NET 10 test project exercises the net8.0 assembly through a project reference. On Windows the producer check loads that assembly in the PowerShell 7.4+ runner and captures output from Windows PowerShell 5.1 and PowerShell 7 in separate processes. The default check also packs both targets and verifies the archives, catalog metadata and matching debug symbols.

Each consumer run installs the archive into a fresh project and package cache and removes them on exit. On modern .NET run the command above once normally for net8.0 and again with `-UseStandardAsset` for netstandard2.0. Install SDK 11 and repeat with `-Framework net11.0` for .NET 11. Use `-Trim` for a self-contained trimmed smoke. Use `-Framework net481` on Windows with .NET Framework 4.8.1 installed for natural .NET Standard asset selection.

Direct dependency versions are in `Directory.Packages.props`. After finalizing release notes, run `python build/check_release.py v0.1.0` (substitute the intended version for later releases) before tagging. The release workflow runs the same check. The first release has one Added section describing its capabilities. Later releases use the categories appropriate to changes since the preceding published version.

The allocation regression uses a roughly one-million-code-unit capture with 25,000 records. Its 128 MiB managed allocation budget allows runtime and runner variation while detecting per-record copies of the envelope. The test logs allocation and elapsed time. Consumers should measure their own capture sizes and workload.

Keep original-range coverage assertions for new framing cases. Use `dotnet format analyzers src/KeelMatrix.CliXmlDiagnostics/KeelMatrix.CliXmlDiagnostics.csproj --diagnostics RS0016 --severity warn` for intentional additions to the public API. Review the resulting API signatures, XML documentation, consumer examples and [decoder contract](docs/decoding.md).

Submit a focused pull request with the observable behavior and verification. Use the [security policy](SECURITY.md) to report vulnerabilities privately.
