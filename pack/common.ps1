# Shared by install.ps1 and publish.ps1. Works in Windows PowerShell 5.1 and later.

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
# The folder of the pack, which holds manifest.json. The scripts that use this file take it as -Pack.
$RepoRoot = (Resolve-Path -LiteralPath $Pack).ProviderPath
# The missions that the pack shares with this repo.
$PublicMissions = Join-Path (Split-Path -Parent $PSScriptRoot) 'missions'
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
# Windows PowerShell has to be told what the code needs; PowerShell 7 finds it by itself.
$needs = @{}
if ($PSVersionTable.PSVersion.Major -lt 6) {
    $needs.ReferencedAssemblies = 'System.Core', 'System.IO.Compression', 'System.IO.Compression.FileSystem'
}
Add-Type -Path (Join-Path $PSScriptRoot 'PackFiles.cs') @needs

function Read-Manifest {
    $path = Join-Path $RepoRoot 'manifest.json'
    return [IO.File]::ReadAllText($path) | ConvertFrom-Json
}

# Each component as an object with its id, archive name, file count and size.
function Get-Components($Manifest) {
    foreach ($entry in $Manifest.components.PSObject.Properties) {
        [pscustomobject]@{
            Id      = $entry.Name
            Archive = $entry.Value.archive
            Files   = $entry.Value.files
            Bytes   = $entry.Value.bytes
            # Our own plugins are downloaded from the public repo.
            Public  = [bool]($entry.Value.PSObject.Properties['public'] -and $entry.Value.public)
        }
    }
}

# The files of one component: a list of objects with Hash and Path.
function Read-FileList($Id) {
    $path = Join-Path $RepoRoot "lists/$Id.sha256"
    foreach ($line in [IO.File]::ReadAllLines($path)) {
        if ($line.Length -gt 66) {
            [pscustomobject]@{ Hash = $line.Substring(0, 64); Path = $line.Substring(66) }
        }
    }
}

function Get-Sha256($Path) {
    $sha = [Security.Cryptography.SHA256]::Create()
    $stream = [IO.File]::OpenRead($Path)
    try {
        return [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-', '').ToLowerInvariant()
    }
    finally {
        $stream.Dispose()
        $sha.Dispose()
    }
}

# Waits for a task of PackFiles and shows its messages, and how far it is when it takes long.
function Wait-PackTask($Task, $What, $Count) {
    $started = Get-Date
    $shown = $started
    do {
        try { $finished = $Task.Wait(200) }
        catch { throw $_.Exception.GetBaseException().Message }
        $line = $null
        while ([PackFiles]::Messages.TryDequeue([ref]$line)) { Write-Host $line; $shown = Get-Date }
        if (-not $finished -and ((Get-Date) - $shown).TotalSeconds -ge 10) {
            $shown = Get-Date
            Write-Host ("  {0}: {1:N0} of {2:N0} done after {3:N0} s" -f $What, [PackFiles]::Done, $Count, ($shown - $started).TotalSeconds)
        }
    } until ($finished)
}

# Paths of the listed files that are missing below Root or differ from the list.
function Find-WrongFiles($Files, $Root) {
    $Files = @($Files)
    $task = [PackFiles]::Check($Root, [string[]]@($Files | ForEach-Object { $_.Path }), [string[]]@($Files | ForEach-Object { $_.Hash }))
    Wait-PackTask $task 'Files checked' $Files.Count
    $task.Result
}

function Assert-GameClosed {
    if (Get-Process -Name NuclearOption -ErrorAction SilentlyContinue) {
        throw 'Nuclear Option is running. Close it and try again.'
    }
}

# The game folder: the one given, or the one Steam knows about.
function Resolve-GameDir($Given) {
    if ($Given) {
        $candidates = @($Given)
    }
    else {
        $candidates = @()
        $steam = (Get-ItemProperty 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue).SteamPath
        if ($steam) {
            $libraries = @($steam)
            $index = Join-Path $steam 'steamapps/libraryfolders.vdf'
            if (Test-Path -LiteralPath $index) {
                $found = [regex]::Matches([IO.File]::ReadAllText($index), '"path"\s+"([^"]+)"')
                $libraries += $found | ForEach-Object { $_.Groups[1].Value.Replace('\\', '\') }
            }
            $candidates = $libraries | ForEach-Object { Join-Path $_ 'steamapps/common/Nuclear Option' }
        }
    }
    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath (Join-Path $candidate 'NuclearOption.exe')) {
            return (Resolve-Path -LiteralPath $candidate).ProviderPath
        }
    }
    throw 'Could not find Nuclear Option. Pass its folder with -GameDir "C:\...\Nuclear Option".'
}

# Runs the GitHub command line tool and stops on failure.
function Invoke-Gh {
    & gh @args
    if ($LASTEXITCODE -ne 0) { throw "gh $($args[0]) $($args[1]) failed." }
}

# Every item of a list on GitHub, page by page.
function Read-GhList($Path) {
    for ($page = 1; ; $page++) {
        $text = & gh api "${Path}?per_page=100&page=$page"
        if ($LASTEXITCODE -ne 0) { throw "Could not read $Path." }
        $items = ConvertFrom-Json ($text -join "`n")
        $items
        if (@($items).Count -lt 100) { return }
    }
}

function Assert-GhReady {
    if (-not (Get-Command gh -ErrorAction SilentlyContinue)) {
        throw 'The GitHub command line tool is missing. Run "winget install GitHub.cli", open a new window and try again.'
    }
    # Windows PowerShell turns redirected error output into an exception under 'Stop'.
    $ErrorActionPreference = 'Continue'
    & gh auth status --hostname github.com *> $null
    $signedIn = $LASTEXITCODE -eq 0
    $ErrorActionPreference = 'Stop'
    if (-not $signedIn) {
        Write-Host 'Sign in to GitHub first:'
        Invoke-Gh auth login --hostname github.com --web --git-protocol https
    }
}
