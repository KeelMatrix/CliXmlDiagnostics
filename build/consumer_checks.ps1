function Assert-FrameworkHost($OS, [string]$Architecture, [int]$Release, [switch]$RequireWindows11) {
    if ($Architecture -ne 'X64') { throw 'The .NET Framework smoke requires an x64 OS.' }
    if ($Release -lt 533320) { throw '.NET Framework 4.8.1 is required.' }
    if ($RequireWindows11 -and ($OS.ProductType -ne 1 -or [int]$OS.BuildNumber -lt 22000 -or
        $OS.Caption -notmatch '\bWindows 11\b')) {
        throw 'The native check requires a Windows 11 client.'
    }
}

function Assert-SelectedAsset($Selection, [string]$Expected) {
    foreach ($kind in 'compile','runtime') {
        if (!$Selection -or $Selection[$kind].Count -ne 1 -or $Selection[$kind].Keys -cnotcontains $Expected) {
            throw "Unexpected $kind asset. Expected $Expected."
        }
    }
}

function Get-ArchiveHash([string]$Package, [string]$Asset) {
    $archive = [IO.Compression.ZipFile]::OpenRead($Package)
    try {
        $stream = $archive.GetEntry($Asset).Open()
        try { (Get-FileHash -Algorithm SHA256 -InputStream $stream).Hash }
        finally { $stream.Dispose() }
    } finally { $archive.Dispose() }
}
