<#
.SYNOPSIS
Installs the modpack into Nuclear Option, exactly as recorded in its manifest.json.

.DESCRIPTION
Downloads the mod archives, checks every file against lists/, and only then
touches the game: an existing BepInEx folder is moved aside to
"BepInEx-backup-<time>", next to the new one, and nothing in it is deleted.
The pack's missions are copied to the game's own Missions folder. An earlier
copy of the same mission is replaced; other missions are left alone.

.PARAMETER Pack
The folder of the pack: manifest.json, lists/, overlay/ and missions/.

.PARAMETER GameDir
The Nuclear Option folder. Found through Steam when left out.

.PARAMETER Archives
A folder that holds the archives. Archives that are missing from it are
downloaded into it. Keep it to make later updates download only what changed.

.PARAMETER SaveSpace
Download each archive just before it is unpacked and delete it afterwards.

.PARAMETER KeepSettings
Keep the settings (BepInEx\config) that are already in the game folder.

.PARAMETER Check
Change nothing. Report which installed files are missing or different.
#>
param([Parameter(Mandatory)][string]$Pack, [string]$GameDir, [string]$Archives, [switch]$SaveSpace, [switch]$KeepSettings, [switch]$Check)
. (Join-Path $PSScriptRoot 'common.ps1')

# Extracts by hand because ZipFile cannot merge into an existing folder on 5.1.
function Expand-Into($Archive, $Root) {
    $rootFull = [IO.Path]::GetFullPath($Root).TrimEnd('\', '/') + [IO.Path]::DirectorySeparatorChar
    $zip = [IO.Compression.ZipFile]::OpenRead($Archive)
    try {
        foreach ($entry in $zip.Entries) {
            $target = [IO.Path]::GetFullPath((Join-Path $Root $entry.FullName))
            if (-not $target.StartsWith($rootFull, [StringComparison]::OrdinalIgnoreCase)) {
                throw "$Archive holds a file that points outside the game folder: $($entry.FullName)"
            }
            $null = [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $target, $true)
        }
    }
    finally { $zip.Dispose() }
}

# Copies overlay/ into Root and fills in where the game is installed.
function Copy-Settings($Root, $Game) {
    $overlay = Join-Path $RepoRoot 'overlay'
    # Latin-1 maps every byte to one character, so files keep their encoding.
    $bytes = [Text.Encoding]::GetEncoding(28591)
    $gameText = $bytes.GetString([Text.Encoding]::UTF8.GetBytes($Game))
    foreach ($file in Get-ChildItem -LiteralPath $overlay -Recurse -File -Force) {
        $target = Join-Path $Root $file.FullName.Substring($overlay.Length + 1)
        $null = [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
        $text = $bytes.GetString([IO.File]::ReadAllBytes($file.FullName))
        [IO.File]::WriteAllBytes($target, $bytes.GetBytes($text.Replace('{{GAME_DIR}}', $gameText)))
    }
}

# The files of the pack's missions, and where the game looks for them. Most missions come with these scripts. The pack itself
# has the ones made from the game's own, and a picture for every mission.
function Get-MissionFiles {
    $missions = Join-Path $env:USERPROFILE 'AppData/LocalLow/Shockfront/NuclearOption/Missions'
    $folders = @()
    if (Test-Path -LiteralPath $PublicMissions) {
        $folders += Get-ChildItem -LiteralPath $PublicMissions -Directory | ForEach-Object { Get-ChildItem -LiteralPath $_.FullName -Directory }
    }
    $own = Join-Path $RepoRoot 'missions'
    if (Test-Path -LiteralPath $own) { $folders += Get-ChildItem -LiteralPath $own -Directory }
    $names = @($folders | Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'meta.json') } | ForEach-Object { $_.Name })
    foreach ($folder in $folders | Where-Object { $names -contains $_.Name }) {
        foreach ($file in Get-ChildItem -LiteralPath $folder.FullName -File) {
            [pscustomobject]@{
                Source = $file.FullName
                Target = Join-Path (Join-Path $missions $folder.Name) $file.Name
            }
        }
    }
}

function Save-Archive($Component, $Progress) {
    Write-Host ("Downloading {0} {1} ({2:N0} MB unpacked)" -f $Progress, $Component.Id, ($Component.Bytes / 1MB))
    # Renamed only when complete, so an interrupted download is not reused.
    $part = Join-Path $Archives 'download.part'
    $from = if ($Component.Public) { $manifest.public } else { $manifest }
    Invoke-Gh release download $from.release --repo $from.repo --pattern $Component.Archive --output $part --clobber
    Move-Item -LiteralPath $part -Destination (Join-Path $Archives $Component.Archive)
}

$manifest = Read-Manifest
$game = Resolve-GameDir $GameDir
$components = @(Get-Components $manifest)
Write-Host "$($manifest.name) $($manifest.version)"
Write-Host "Game folder: $game"

# NOWT shows this in the main menu: the version on the first line, the pack's name on the second.
$versionFile = 'BepInEx/modpack-version.txt'
$versionText = "$($manifest.version)`n$($manifest.name)`n"
$assembly = Join-Path $game 'NuclearOption_Data/Managed/Assembly-CSharp.dll'
if (-not (Test-Path -LiteralPath $assembly) -or (Get-Sha256 $assembly) -ne $manifest.game.assembly_csharp_sha256) {
    Write-Warning "This is not the game version the pack was made for ($($manifest.game.version)). Some mods may not load."
}

if ($Check) {
    $wrong = 0
    foreach ($component in $components) {
        $problems = @(Find-WrongFiles @(Read-FileList $component.Id) $game)
        $wrong += $problems.Count
        $problems | ForEach-Object { Write-Host "$($component.Id): $_" }
    }
    $installed = Join-Path $game $versionFile
    if (-not [IO.File]::Exists($installed) -or [IO.File]::ReadAllText($installed).Replace("`r`n", "`n") -ne $versionText) {
        $wrong++
        Write-Host "version: missing or different: $versionFile"
    }
    foreach ($file in Get-MissionFiles) {
        if (-not [IO.File]::Exists($file.Target)) { $problem = 'missing' }
        elseif ((Get-Sha256 $file.Target) -ne (Get-Sha256 $file.Source)) { $problem = 'different' }
        else { continue }
        $wrong++
        Write-Host "mission: ${problem}: $($file.Target)"
    }
    Write-Host "$wrong files missing or different."
    exit [int]($wrong -gt 0)
}

Assert-GameClosed
if (-not $Archives) { $Archives = Join-Path $RepoRoot 'dist' }
$Archives = (New-Item -ItemType Directory -Force -Path $Archives).FullName
$missing = @($components | Where-Object { -not (Test-Path -LiteralPath (Join-Path $Archives $_.Archive)) })
if ($missing) { Assert-GhReady }
if (-not $SaveSpace) {
    $number = 0
    foreach ($component in $missing) {
        $number++
        Save-Archive $component "[$number/$($missing.Count)]"
    }
}

# Unpack beside the game so that the final step is a quick rename.
$staging = Join-Path $game '_modpack'
if (Test-Path -LiteralPath $staging) { Remove-Item -LiteralPath $staging -Recurse -Force }
$null = New-Item -ItemType Directory -Path $staging
$number = 0
foreach ($component in $components) {
    $number++
    $archive = Join-Path $Archives $component.Archive
    if (-not (Test-Path -LiteralPath $archive)) { Save-Archive $component "[$number/$($components.Count)]" }
    Write-Host "Unpacking and checking $($component.Id)"
    Expand-Into $archive $staging
    $wrong = @(Find-WrongFiles @(Read-FileList $component.Id) $staging)
    if ($wrong) {
        throw "$archive is damaged ($($wrong[0])). Delete it and run the installer again. The game was not changed."
    }
    if ($SaveSpace) { Remove-Item -LiteralPath $archive }
}
Copy-Settings $staging $game
[IO.File]::WriteAllText((Join-Path $staging $versionFile), $versionText)

$current = Join-Path $game 'BepInEx'
if (Test-Path -LiteralPath $current) {
    if ($KeepSettings -and (Test-Path -LiteralPath (Join-Path $current 'config'))) {
        Copy-Item -Path (Join-Path $current 'config/*') -Destination (Join-Path $staging 'BepInEx/config') -Recurse -Force
    }
    $backup = "BepInEx-backup-$(Get-Date -Format 'yyyyMMdd-HHmmss')"
    Rename-Item -LiteralPath $current -NewName $backup
    Write-Host "Your previous mods are in $(Join-Path $game $backup)"
}
Move-Item -LiteralPath (Join-Path $staging 'BepInEx') -Destination $current
# What is left goes next to the game's own files, such as the loader itself.
foreach ($file in Get-ChildItem -LiteralPath $staging -Recurse -File -Force) {
    $target = Join-Path $game $file.FullName.Substring($staging.Length + 1)
    $null = [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
    Copy-Item -LiteralPath $file.FullName -Destination $target -Force
}
Remove-Item -LiteralPath $staging -Recurse -Force
foreach ($file in Get-MissionFiles) {
    $null = [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($file.Target))
    Copy-Item -LiteralPath $file.Source -Destination $file.Target -Force
}
Write-Host "Installed $($components.Count) components. Start Nuclear Option through Steam."
