<#
.SYNOPSIS
Uploads the mod archives that the pack's Releases page does not have yet, then
publishes the pack's version as a release.

.DESCRIPTION
manifest.json names one archive per component. For each archive that is missing
from the release, this checks the installed files against lists/, zips them and
uploads the zip. Nothing in the game folder is changed. Safe to stop and rerun.
Once every archive is up, the version in manifest.json becomes a release with
docs/release-notes.md as its text, unless that version was published before.

Archives are packed and uploaded several at a time. Our own plugins, marked public in
manifest.json, are on the public repo's release already; this only checks that.

.PARAMETER Pack
The folder of the pack: manifest.json, lists/ and docs/release-notes.md.

.PARAMETER GameDir
The Nuclear Option folder. Found through Steam when left out.

.PARAMETER OutDir
Write all the archives to this folder instead of uploading them.
#>
param([Parameter(Mandatory)][string]$Pack, [string]$GameDir, [string]$OutDir)
. (Join-Path $PSScriptRoot 'common.ps1')

$manifest = Read-Manifest
$game = Resolve-GameDir $GameDir
$components = @(Get-Components $manifest)
$repo = $manifest.repo
$tag = $manifest.release
$present = @()

if ($OutDir) {
    $work = (New-Item -ItemType Directory -Force -Path $OutDir).FullName
}
else {
    Assert-GhReady
    $private = & gh api "repos/$repo" --jq .private
    if ($LASTEXITCODE -ne 0) { throw "Cannot reach $repo with this GitHub account." }
    if ($private -ne 'true') {
        throw "$repo is public. Several mods may not be shared publicly (see docs/MODS.md), so nothing was uploaded."
    }
    # An old copy of this folder would publish an old pack under the new version.
    $current = (& gh api -H 'Accept: application/vnd.github.raw' "repos/$repo/contents/manifest.json") -join "`n"
    if ($LASTEXITCODE -ne 0) { throw 'Could not read the pack on GitHub.' }
    $local = [IO.File]::ReadAllText((Join-Path $RepoRoot 'manifest.json')).Replace("`r`n", "`n")
    if ($current.Trim() -ne $local.Trim()) {
        throw "This folder and $repo hold different versions of the pack. Get the newest copy of the repo and run its publish.cmd."
    }
    $releases = @(Read-GhList "repos/$repo/releases")
    $store = @($releases | Where-Object { $_.tag_name -eq $tag })
    if (-not $store) {
        Invoke-Gh release create $tag --repo $repo --prerelease --title 'Mod files' --notes 'The mod archives that the installer downloads. manifest.json says which ones belong to the current pack.'
    }
    else {
        # An upload that was cut off stays listed in another state.
        $assets = @(Read-GhList "repos/$repo/releases/$($store[0].id)/assets")
        $present = @($assets | Where-Object { $_.state -eq 'uploaded' } | ForEach-Object { $_.name })
    }
    $work = Join-Path ([IO.Path]::GetTempPath()) 'maximum-yield-upload'
    $null = New-Item -ItemType Directory -Force -Path $work
}

if (-not $OutDir) {
    # The installer fetches these from the public repo, so they have to be there first.
    $shared = @($components | Where-Object { $_.Public })
    if ($shared) {
        $from = $manifest.public
        $id = & gh api "repos/$($from.repo)/releases/tags/$($from.release)" --jq .id
        if ($LASTEXITCODE -ne 0) { throw "Could not read the release $($from.release) of $($from.repo)." }
        $built = @(Read-GhList "repos/$($from.repo)/releases/$id/assets" | Where-Object { $_.state -eq 'uploaded' } | ForEach-Object { $_.name })
        $absent = @($shared | Where-Object { $built -notcontains $_.Archive } | ForEach-Object { $_.Archive })
        if ($absent) { throw "Not on the release of $($from.repo) yet: $($absent -join ', '). Nothing was uploaded." }
        $components = @($components | Where-Object { -not $_.Public })
    }
}
$todo = @($components | Where-Object { $present -notcontains $_.Archive })
Write-Host "$($components.Count) archives in the pack, $($todo.Count) to make."

# Check everything first, so that a changed mod shows now and not in the middle of the upload.
Write-Host 'Checking the installed files.'
$files = @()
$owner = @{}
$archives = @()
foreach ($component in $todo) {
    $list = @(Read-FileList $component.Id)
    $files += $list
    foreach ($file in $list) { $owner[$file.Path] = $component.Id }
    $archives += New-Object PackArchive -Property @{
        Id    = $component.Id
        Path  = Join-Path $work $component.Archive
        Files = [string[]]@($list | ForEach-Object { $_.Path })
    }
}
$changed = @(Find-WrongFiles $files $game | Group-Object { $owner[($_ -split ': ', 2)[1]] } |
    ForEach-Object { "$($_.Name) ($($_.Group[0]))" })
if ($changed) {
    throw "Changed since the pack was recorded: $($changed -join ', '). Run capture.py or record.py and commit the result first. Nothing was uploaded."
}

if ($OutDir) {
    Write-Host 'Packing.'
    $program = $null
    $arguments = $null
}
else {
    Write-Host 'Packing and uploading. Large mods take a few minutes each.'
    $program = (Get-Command gh -CommandType Application | Select-Object -First 1).Source
    $arguments = "release upload $tag {0} --repo $repo --clobber"
}
if ($archives) {
    Wait-PackTask ([PackFiles]::Pack($game, [PackArchive[]]$archives, $program, $arguments, 4)) 'Mods finished' $archives.Count
}
Write-Host 'Done. Every archive of the pack is in place.'

if (-not $OutDir) {
    $version = "v$($manifest.version)"
    if (@($releases | Where-Object { $_.tag_name -eq $version })) {
        Write-Host "$version was published before. For a new release, raise the version in pack.json."
    }
    else {
        $notes = Join-Path $RepoRoot 'docs/release-notes.md'
        Invoke-Gh release create $version --repo $repo --target main --latest --title "$($manifest.name) $($manifest.version)" --notes-file $notes
        Write-Host "Published $version."
    }
}
