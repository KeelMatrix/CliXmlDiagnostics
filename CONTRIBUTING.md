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

Each consumer run installs the archive into a fresh project and package cache and removes them on exit. On modern .NET run the command above once normally for net8.0 and again with `-UseStandardAsset` for netstandard2.0. Install SDK 11 and repeat with `-Framework net11.0` for .NET 11. Use `-Trim` for a self-contained trimmed smoke. On Windows x64 with .NET Framework 4.8.1, use `-Framework net481` to test NuGet's default selection. The [Windows 11 procedure](#windows-11-x64-package-test) adds host and package checks.

GitHub runs [Validate](.github/workflows/validate.yml) on pushes to `main` and when a pull request opens, reopens or receives new commits. In the `main` commit history, open the status next to your commit. Confirm that the run triggered by the push passed the package job and all six consumer jobs.

Direct dependency versions are in `Directory.Packages.props`.

### Windows 11 x64 package test

Use an x64 Windows 11 client with .NET Framework 4.8.1, Git and the tools listed above. Compare the edition, version and build with [Microsoft's Windows 11 servicing dates](https://learn.microsoft.com/en-us/windows/release-health/windows11-release-information). Record the test date and confirm the edition is still in service. The script checks client identity and architecture. Servicing dates require a separate check.

Start with a clean checkout of the commit from the Validate run. Extract that run's `packages` artifact into an empty directory outside the checkout. Keep the `.nupkg` and `.snupkg` together. Use the **.nupkg SHA-256** from the package job log. A local build of the same version can have different bytes.

```powershell
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$feed = Read-Host 'Directory containing the two archives'
$digest = Read-Host 'Expected .nupkg SHA-256 from Validate'
git rev-parse HEAD
python -B build/inspect_package.py $feed
./build/consumer.ps1 -Feed $feed -Framework net481 -RequireWindows11 -PackageSha256 $digest
```

The inspector checks both archives against the checkout, including the source revision. The consumer restores an exact package reference from the local feed into a fresh cache. NuGet.org can supply SDK dependencies such as reference assemblies. The script checks the restored archive, both compile and runtime selections in `project.assets.json`, the x64 .NET Framework process and the loaded DLL against `lib/netstandard2.0/KeelMatrix.CliXmlDiagnostics.dll`. Leave `-UseStandardAsset` off for this test.

Save the commands, elapsed time and console output with the commit and servicing check. Expect the [quick start](README.md#quick-start), exact input reconstruction, malformed and unsupported cases, and all four limits at the maximum and one unit above. Any error fails the test. A Windows Server or Windows 10 run without `-RequireWindows11` gives [separate compatibility evidence](docs/decoding.md#compatibility-across-versions).

### Prepare a release

Keep the unreleased badge, notice and installation heading in the root README throughout first-release review. After the candidate is accepted, remove the badge and notice, restore `## Install`, and verify the install command and affected links. Make these changes in the same pre-tag commit that finalizes `CHANGELOG.md`. Describe the initial capabilities under Added. For later releases, use the categories appropriate to changes since the preceding published version.

Build the packages on that commit with `./build/check.ps1`. Run `python build/check_release.py v0.1.0` and `python build/inspect_package.py artifacts/packages --release` (use the intended tag for later versions). The tag workflow repeats these checks against the tagged source and the downloaded archives before publishing. Tag only after independent verification, successful CI and authorization for that exact commit.

If first publication is postponed or fails, verify availability on NuGet.org. While the package is still unpublished, restore the markers on the default branch. If it is published, document any installation problem against the published version.

The allocation regression uses a roughly one-million-code-unit capture with 25,000 records. Its 128 MiB managed allocation budget allows runtime and runner variation while detecting per-record copies of the envelope. The test logs allocation and elapsed time. Consumers should measure their own capture sizes and workload.

Keep original-range coverage assertions for new framing cases. Use `dotnet format analyzers src/KeelMatrix.CliXmlDiagnostics/KeelMatrix.CliXmlDiagnostics.csproj --diagnostics RS0016 --severity warn` for intentional additions to the public API. Review the resulting API signatures, XML documentation, consumer examples and [decoder contract](docs/decoding.md).

Submit a focused pull request with the observable behavior and verification. Use the [security policy](SECURITY.md) to report vulnerabilities privately.
