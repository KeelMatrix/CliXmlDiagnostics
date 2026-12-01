# Contributing

Use SDK 10.0.404, PowerShell 7.3 or later and Python 3.10 or later. Run these commands from the repository root.

```powershell
dotnet restore --locked-mode
dotnet test -c Release --filter FullyQualifiedName~DecoderTests
./build/check.ps1 -Stage Source
./build/check.ps1
./build/consumer.ps1 -Feed artifacts/packages -Framework net10.0
```

The default check builds, tests and packs both targets, then inspects the package and symbols. The consumer check creates a fresh project and package cache and removes them on exit. Install SDK 11 for `-Framework net11.0`. Use `-UseStandardAsset` on modern .NET to exercise the .NET Standard assembly explicitly. Use `-Trim` for a self-contained trimmed smoke test. Use `-Framework net481` on Windows with .NET Framework 4.8.1 installed.

The allocation regression uses a roughly one-million-code-unit capture with 25,000 records. Its 128 MiB managed allocation budget allows runtime and runner variation while detecting per-record copies of the envelope. The test logs allocation and elapsed time. Consumers should measure their own capture sizes and workload.

Keep original-range coverage assertions for new framing cases. Use `dotnet format analyzers src/KeelMatrix.CliXmlDiagnostics/KeelMatrix.CliXmlDiagnostics.csproj --diagnostics RS0016 --severity warn` for intentional additions to the public API. Review the resulting API signatures, XML documentation, consumer examples and [decoder contract](docs/decoding.md).

Submit a focused pull request with the observable behavior and verification. Use the [security policy](SECURITY.md) to report vulnerabilities privately.
