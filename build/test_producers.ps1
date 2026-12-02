#Requires -Version 7.4
# Load a local Release build and verify literal output from both Windows producers.
param([string]$PowerShell = (Get-Command pwsh).Source)
$ErrorActionPreference = 'Stop'
$library = Join-Path $PSScriptRoot '../src/KeelMatrix.CliXmlDiagnostics/bin/Release/net8.0/KeelMatrix.CliXmlDiagnostics.dll'
Add-Type -Path $library
foreach ($producer in @((Get-Command powershell.exe).Source, $PowerShell)) {
    $processInfo = [Diagnostics.ProcessStartInfo]::new($producer)
    $processInfo.UseShellExecute = $false
    $processInfo.RedirectStandardOutput = $true
    $processInfo.RedirectStandardError = $true
    foreach ($arg in @('-NoProfile', '-NonInteractive', '-OutputFormat', 'XML', '-Command',
        "'capture sample'; Write-Error 'synthetic error' -ErrorAction Continue; exit 0")) {
        $processInfo.ArgumentList.Add($arg)
    }
    $process = [Diagnostics.Process]::Start($processInfo)
    try {
        $stdout = $process.StandardOutput.ReadToEndAsync()
        $stderr = $process.StandardError.ReadToEndAsync()
        if (!$process.WaitForExit(30000)) {
            $process.Kill($true)
            throw 'Producer timeout.'
        }
        if ($process.ExitCode) { throw "Producer exited with $($process.ExitCode)" }
        foreach ($capture in @(@($stdout.Result, 'Output', 'capture sample'), @($stderr.Result, 'Error', 'synthetic error'))) {
            $doc = [KeelMatrix.CliXmlDiagnostics.CliXmlDecoder]::Decode($capture[0])
            $offset = 0
            foreach ($frame in $doc.Frames) {
                if ($frame.Start -ne $offset) { throw 'Non-adjacent frame.' }
                $offset += $frame.Length
            }
            $matchesStream = @($doc.Frames.Records | Where-Object { $_.StreamKind -eq $capture[1] })
            if ($offset -ne $capture[0].Length -or ($matchesStream.DisplayText -join '') -notlike "*$($capture[2])*") {
                throw "Capture verification failed for $producer"
            }
        }
    } finally {
        $process.Dispose()
    }
}
