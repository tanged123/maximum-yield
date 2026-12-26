<#
.SYNOPSIS
Gets the scripts and missions that a pack was made with, and runs one of the scripts.

.DESCRIPTION
This file is copied into the pack's own repo, and everything else comes from the public one. manifest.json names the commit
of the public repo. Its pack/ and missions/ folders are downloaded once into dist/ of the pack.
To try changed scripts, set MAXIMUM_YIELD to a checkout of the public repo.

.PARAMETER Script
install or publish. All other arguments go to that script. With "fetch", nothing is run.
#>
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$script = $args[0]
$rest = @($args | Select-Object -Skip 1)
$pack = Split-Path -Parent $PSScriptRoot
$public = ([IO.File]::ReadAllText((Join-Path $pack 'manifest.json')) | ConvertFrom-Json).public

function Get-PublicFiles($Target) {
    Write-Host "Downloading the installer and the missions from $($public.repo)"
    # Windows PowerShell doesn't offer GitHub a new enough protocol by itself.
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
    $null = New-Item -ItemType Directory -Force -Path (Split-Path -Parent $Target)
    $zipFile = "$Target.zip"
    Invoke-WebRequest -UseBasicParsing -Uri "https://github.com/$($public.repo)/archive/$($public.commit).zip" -OutFile $zipFile
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    # Renamed only when complete, so that an interrupted download is not reused.
    $part = "$Target.part"
    if (Test-Path -LiteralPath $part) { Remove-Item -LiteralPath $part -Recurse -Force }
    $zip = [IO.Compression.ZipFile]::OpenRead($zipFile)
    try {
        foreach ($entry in $zip.Entries) {
            # Every path starts with a folder named after the commit. It is left out, because Windows limits how long a path may be.
            $path = $entry.FullName.Substring($entry.FullName.IndexOf('/') + 1)
            if ($path -notmatch '^(pack|missions)/.*[^/]$' -or $path -match '(^|/)\.\.(/|$)') { continue }
            $file = Join-Path $part $path
            $null = [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($file))
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $file, $true)
        }
    }
    finally { $zip.Dispose() }
    Remove-Item -LiteralPath $zipFile
    Move-Item -LiteralPath $part -Destination $Target
}

$source = $env:MAXIMUM_YIELD
if (-not $source) {
    $source = Join-Path $pack "dist/public-$($public.commit.Substring(0, 12))"
    if (-not (Test-Path -LiteralPath $source)) { Get-PublicFiles $source }
}
if ($script -eq 'fetch') { return }
if ('install', 'publish' -notcontains $script) { throw 'Say what to run: install or publish.' }
# As a program of its own, so that "-Name value" reaches the script as typed.
$shell = (Get-Process -Id $PID).Path
& $shell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $source "pack/$script.ps1") -Pack $pack @rest
exit $LASTEXITCODE
