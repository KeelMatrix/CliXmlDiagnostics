#Requires -Version 7.4
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/consumer_checks.ps1"

function Assert-Rejected([scriptblock]$Check, [string]$Reason) {
    try { & $Check }
    catch {
        if ($_.Exception.Message -notlike "*$Reason*") { throw }
        Write-Host "Rejected: $Reason"
        return
    }
    throw "Expected rejection: $Reason"
}

# Client and server builds can coincide. An x64 process can also run on Arm64.
$client = @{ Caption = 'Microsoft Windows 11 Pro'; ProductType = 1; BuildNumber = 26100 }
$server = @{ Caption = 'Microsoft Windows Server 2025'; ProductType = 3; BuildNumber = 26100 }
$other = @{ Caption = 'Microsoft Windows 11 Pro'; ProductType = 3; BuildNumber = 26100 }
Assert-FrameworkHost $client X64 533320 -RequireWindows11
Assert-Rejected { Assert-FrameworkHost $other X64 533325 -RequireWindows11 } 'Windows 11 client'
$other.ProductType = 1
$other.BuildNumber = 19045
Assert-Rejected { Assert-FrameworkHost $other X64 533325 -RequireWindows11 } 'Windows 11 client'
Assert-FrameworkHost $server X64 533325
Assert-Rejected { Assert-FrameworkHost $server X64 533325 -RequireWindows11 } 'Windows 11 client'
$win10 = @{ Caption = 'Microsoft Windows 10 Pro'; ProductType = 1; BuildNumber = 19045 }
Assert-Rejected { Assert-FrameworkHost $win10 X64 533325 -RequireWindows11 } 'Windows 11 client'
Assert-Rejected { Assert-FrameworkHost $client Arm64 533325 -RequireWindows11 } 'x64 OS'
Assert-Rejected { Assert-FrameworkHost $client X64 533319 -RequireWindows11 } '.NET Framework 4.8.1'

$consumer = Join-Path $PSScriptRoot 'consumer.ps1'
Assert-Rejected { & $consumer -Feed . -Framework net10.0 -RequireWindows11 -PackageSha256 ('0' * 64) } 'Use -RequireWindows11'
Assert-Rejected { & $consumer -Feed . -Framework net481 -RequireWindows11 } 'Use -RequireWindows11'
Assert-Rejected { & $consumer -Feed . -Framework net481 -UseStandardAsset } 'natural asset selection'
Assert-Rejected { & $consumer -Feed . -Framework net481 -Trim } 'natural asset selection'

$standard = 'lib/netstandard2.0/Example.dll'
$selection = @{ compile = @{ $standard = @{} }; runtime = @{ $standard = @{} } }
Assert-SelectedAsset $selection $standard
foreach ($kind in 'compile','runtime') {
    $wrong = $selection.Clone()
    foreach ($case in @(@{}, @{ 'lib/net8.0/Example.dll' = @{} }, @{ $standard = @{}; 'lib/net8.0/Example.dll' = @{} })) {
        $wrong[$kind] = $case
        Assert-Rejected { Assert-SelectedAsset $wrong $standard } "Unexpected $kind asset"
    }
}
