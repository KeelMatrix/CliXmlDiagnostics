#Requires -Version 7.4
# Running out of tree exercises package restore independently of the solution.
param(
    [Parameter(Mandatory)][string]$Feed,
    [Parameter(Mandatory)][ValidateSet('net10.0','net11.0','net481')][string]$Framework,
    [switch]$UseStandardAsset,
    [switch]$Trim,
    [string]$Scratch = [IO.Path]::GetTempPath()
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
if ($Trim -and $Framework -eq 'net481') { throw 'Trimming requires modern .NET.' }
$id = 'KeelMatrix.CliXmlDiagnostics'
$packages = @(Get-ChildItem -LiteralPath $Feed -Filter '*.nupkg')
if ($packages.Count -ne 1 -or $packages[0].Name -notmatch '^KeelMatrix\.CliXmlDiagnostics\.(\d+\.\d+\.\d+)\.nupkg$') {
    throw 'Expected one versioned library package.'
}
$version = $Matches[1]
$feedPath = [Security.SecurityElement]::Escape((Resolve-Path -LiteralPath $Feed).Path)
$parent = [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath((Resolve-Path -LiteralPath $Scratch).ProviderPath))
$consumerDir = Join-Path $parent ('clixml-consumer-' + [guid]::NewGuid().ToString('N'))
$projectDir = Join-Path $consumerDir 'project'
$null = New-Item -ItemType Directory -Path $projectDir -Force
$oldPackages = $env:NUGET_PACKAGES
Push-Location -LiteralPath $projectDir
try {
    # Keep cached DLLs outside the SDK's project-wide candidate assembly search.
    $env:NUGET_PACKAGES = Join-Path $consumerDir 'packages'
    $extra = ''
    if ($UseStandardAsset -and $Framework -ne 'net481') {
        $extra = @'
    <PackageReference Update="KeelMatrix.CliXmlDiagnostics" ExcludeAssets="compile;runtime" GeneratePathProperty="true" />
    <Reference Include="KeelMatrix.CliXmlDiagnostics" HintPath="$(PkgKeelMatrix_CliXmlDiagnostics)/lib/netstandard2.0/KeelMatrix.CliXmlDiagnostics.dll" Private="true" />
'@
    }
    @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType><TargetFramework>$Framework</TargetFramework><LangVersion>12</LangVersion>
    <IsPackable>false</IsPackable><TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <DisableImplicitNuGetFallbackFolder>true</DisableImplicitNuGetFallbackFolder>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="$id" Version="[$version]" />
$extra
  </ItemGroup>
</Project>
"@ | Set-Content Consumer.csproj
    @"
<configuration>
  <packageSources><clear/><add key="local" value="$feedPath"/><add key="public" value="https://api.nuget.org/v3/index.json"/></packageSources>
  <packageSourceMapping>
    <packageSource key="local"><package pattern="$id"/></packageSource>
    <packageSource key="public"><package pattern="*"/></packageSource>
  </packageSourceMapping>
  <fallbackPackageFolders><clear/></fallbackPackageFolders>
</configuration>
"@ | Set-Content NuGet.config
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Consumer.cs') -Destination Program.cs
    $expected = if ($UseStandardAsset -or $Framework -eq 'net481') { '.NETStandard,Version=v2.0' } else { '.NETCoreApp,Version=v8.0' }
    if ($Trim) {
        $rid = [Runtime.InteropServices.RuntimeInformation]::RuntimeIdentifier
        dotnet publish -c Release -r $rid --self-contained true -p:PublishTrimmed=true -p:ILLinkTreatWarningsAsErrors=true -o publish
        $name = if ($IsWindows) { 'Consumer.exe' } else { 'Consumer' }
        & (Join-Path $projectDir "publish/$name") $expected
    } else {
        dotnet restore --configfile NuGet.config
        dotnet run -c Release --no-restore -- $expected
    }
} finally {
    Pop-Location
    $env:NUGET_PACKAGES = $oldPackages
    $resolved = (Resolve-Path -LiteralPath $consumerDir).Path
    if ([IO.Path]::GetDirectoryName($resolved) -cne $parent -or (Split-Path -Leaf $resolved) -notmatch '^clixml-consumer-[0-9a-f]{32}$') {
        throw "Unexpected consumer directory $resolved"
    }
    Remove-Item -Recurse -Force -LiteralPath $resolved
}
