#Requires -Version 7.4
param(
    [ValidateSet('Source','Package')][string]$Stage = 'Package',
    [string]$Output = 'artifacts/packages'
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    $solution = 'CliXmlDiagnostics.slnx'
    dotnet restore $solution --locked-mode --configfile NuGet.config -warnaserror
    dotnet format whitespace $solution --no-restore --verify-no-changes
    dotnet build $solution -c Release --no-restore -warnaserror -p:ContinuousIntegrationBuild=true
    dotnet test tests/CliXmlDiagnostics.Tests -c Release --no-build --logger 'console;verbosity=normal'
    if ($IsWindows) { & ./build/test_producers.ps1 }
    & ./build/test_consumer_checks.ps1
    python -B build/test_checks.py
    $audit = dotnet package list --project $solution --vulnerable --include-transitive --no-restore --format json | ConvertFrom-Json
    if ($audit.problems -or !$audit.projects -or @($audit.projects.frameworks | Where-Object { $_.topLevelPackages -or $_.transitivePackages }).Count) {
        throw 'Dependency audit failed or reported a vulnerable package.'
    }
    if ($Stage -eq 'Package') {
        dotnet pack src/KeelMatrix.CliXmlDiagnostics -c Release --no-build -p:ContinuousIntegrationBuild=true -o $Output
        python -B build/inspect_package.py $Output
        python -B build/test_package.py $Output
    }
} finally {
    Pop-Location
}
