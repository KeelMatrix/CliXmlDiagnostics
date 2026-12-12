#Requires -Version 7.4
# Running out of tree exercises package restore independently of the solution.
param(
    [Parameter(Mandatory)][string]$Feed,
    [Parameter(Mandatory)][ValidateSet('net10.0','net11.0','net481')][string]$Framework,
    [switch]$UseStandardAsset,
    [switch]$Trim,
    [switch]$RequireWindows11,
    [ValidatePattern('^[a-fA-F0-9]{64}$')][string]$PackageSha256,
    [string]$Scratch = [IO.Path]::GetTempPath()
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
. "$PSScriptRoot/consumer_checks.ps1"
if ($RequireWindows11 -and ($Framework -ne 'net481' -or !$PackageSha256)) {
    throw 'Use -RequireWindows11 with -Framework net481 and the recorded -PackageSha256.'
}
$architecture = [Runtime.InteropServices.RuntimeInformation]::OSArchitecture
if ($Framework -eq 'net481') {
    if (!$IsWindows -or $Trim -or $UseStandardAsset) { throw 'Use net481 on Windows with natural asset selection.' }
    $os = Get-CimInstance Win32_OperatingSystem
    $release = Get-ItemPropertyValue 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full' -Name Release
    $versionInfo = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
    Write-Host "$($os.Caption) $($versionInfo.DisplayVersion) $($os.Version).$($versionInfo.UBR), ProductType $($os.ProductType), OS $architecture, Framework Release $release"
    Assert-FrameworkHost $os $architecture $release -RequireWindows11:$RequireWindows11
} else {
    Write-Host "$([Runtime.InteropServices.RuntimeInformation]::OSDescription), OS $architecture"
}
$id = 'KeelMatrix.CliXmlDiagnostics'
$packages = @(Get-ChildItem -LiteralPath $Feed -Filter '*.nupkg')
if ($packages.Count -ne 1 -or $packages[0].Name -notmatch '^KeelMatrix\.CliXmlDiagnostics\.(\d+\.\d+\.\d+)\.nupkg$') {
    throw 'Expected one versioned library package.'
}
$version = $Matches[1]
$packageHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $packages[0].FullName).Hash
Write-Host "$($packages[0].Name) SHA-256 $packageHash"
if ($PackageSha256 -and $PackageSha256 -ne $packageHash) { throw 'Package SHA-256 mismatch.' }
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
    if ($UseStandardAsset) {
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
    <PlatformTarget Condition="'$Framework' == 'net481'">x64</PlatformTarget>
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
    $asset, $expected = if ($UseStandardAsset -or $Framework -eq 'net481') {
        'netstandard2.0', '.NETStandard,Version=v2.0'
    } else {
        'net8.0', '.NETCoreApp,Version=v8.0'
    }
    $entry = "lib/$asset/$id.dll"
    Write-Host "Consumer SDK $(dotnet --version)"
    if ($Trim) {
        $rid = [Runtime.InteropServices.RuntimeInformation]::RuntimeIdentifier
        dotnet publish -c Release -r $rid --self-contained true -p:PublishTrimmed=true -p:ILLinkTreatWarningsAsErrors=true -o publish
        $name = if ($IsWindows) { 'Consumer.exe' } else { 'Consumer' }
        & (Join-Path $projectDir "publish/$name") $expected trimmed
    } else {
        dotnet restore --configfile NuGet.config
        $cache = Join-Path $env:NUGET_PACKAGES "$id/$version/$id.$version.nupkg".ToLowerInvariant()
        if ((Get-FileHash -Algorithm SHA256 -LiteralPath $cache).Hash -ne $packageHash) {
            throw 'Restored package differs from the feed.'
        }
        if (!$UseStandardAsset) {
            $assets = Get-Content obj/project.assets.json -Raw | ConvertFrom-Json -AsHashtable
            if (!$assets.targets.Count) { throw 'Missing restore targets.' }
            foreach ($target in $assets.targets.Keys) {
                Assert-SelectedAsset $assets.targets[$target]["$id/$version"] $entry
                Write-Host "$target compile and runtime selected $entry"
            }
        }
        $archiveHash = Get-ArchiveHash $packages[0].FullName $entry
        Write-Host "$entry SHA-256 $archiveHash"
        dotnet run -c Release --no-restore -- $expected $archiveHash
        if ($Framework -eq 'net481') {
            Get-FileHash -Algorithm SHA256 -LiteralPath "bin/Release/net481/$id.dll" | Format-List
            if ($RequireWindows11) { Write-Host 'Windows 11 x64 package smoke passed. Verify the servicing dates separately.' }
        }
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
