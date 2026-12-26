<#
Records, packs and installs a tiny made-up game folder, then checks the result.
Run with either Windows PowerShell 5.1 or PowerShell 7. Needs Python 3.
#>
$ErrorActionPreference = 'Stop'
$source = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$work = Join-Path ([IO.Path]::GetTempPath()) "modpack-test-$([guid]::NewGuid())"
$repo = Join-Path $work 'repo'
$public = Join-Path $work 'public'
$game = Join-Path $work 'made here/Nuclear Option'
$fresh = Join-Path $work 'other pc/Nuclear Option'
$archives = Join-Path $work 'archives'
$github = Join-Path $work 'github'
$missions = Join-Path $work 'user/AppData/LocalLow/Shockfront/NuclearOption/Missions'
$userProfile = $env:USERPROFILE
$searchPath = $env:PATH
$checkout = $env:MAXIMUM_YIELD
$shell = (Get-Process -Id $PID).Path
$python = if (Get-Command python3 -ErrorAction SilentlyContinue) { 'python3' } else { 'python' }

function Write-TestFile($Path, $Text) {
    $null = [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($Path))
    [IO.File]::WriteAllText($Path, $Text, (New-Object Text.UTF8Encoding $false))
}
function Assert($Condition, $Message) {
    if (-not $Condition) { throw "FAILED: $Message" }
    Write-Host "ok: $Message"
}
function Invoke-Tool($Name) {
    & $shell -NoProfile -File (Join-Path $repo 'tools/start.ps1') $Name @args | Out-Host
}
# Puts a made-up GitHub tool in front of the real one.
function Install-FakeGitHub {
    $fake = Join-Path $source 'pack/tests/fake_gh.py'
    $programs = Join-Path $work 'programs'
    if ([IO.Path]::DirectorySeparatorChar -eq '\') {
        # A batch file would trip over the & in web addresses, so this builds a small program.
        $code = @"
using System;
using System.Diagnostics;
using System.Linq;
static class Gh {
    static int Main(string[] args) {
        var all = new[] { @"$fake", @"$github" }.Concat(args).Select(a => "\"" + a.Replace("\"", "\\\"") + "\"");
        var start = new ProcessStartInfo("$python", string.Join(" ", all)) { UseShellExecute = false };
        using (var process = Process.Start(start)) { process.WaitForExit(); return process.ExitCode; }
    }
}
"@
        Write-TestFile "$work/gh.cs" $code
        $null = New-Item -ItemType Directory -Force -Path $programs
        # Only Windows PowerShell can write a program.
        & powershell -NoProfile -Command "Add-Type -Path '$work/gh.cs' -ReferencedAssemblies System.Core -OutputAssembly '$programs/gh.exe' -OutputType ConsoleApplication"
    }
    else {
        Write-TestFile "$programs/gh" "#!/bin/sh`nexec $python '$fake' '$github' `"`$@`"`n"
        & chmod +x "$programs/gh"
    }
    $env:PATH = $programs + [IO.Path]::PathSeparator + $env:PATH
}
function Invoke-ToolWithGitHub($Name, $Arguments) {
    $script = Join-Path $repo 'tools/start.ps1'
    & $shell -NoProfile -Command "& '$script' $Name $Arguments; exit `$LASTEXITCODE" | Out-Host
}
function Read-Releases {
    # Windows PowerShell passes a JSON list on as one item; a variable is listed item by item.
    $list = ConvertFrom-Json ([IO.File]::ReadAllText("$github/releases.json"))
    $list
}
function Invoke-Capture {
    Push-Location $repo
    & $python (Join-Path $public 'pack/capture.py') --game $game @args | Out-Host
    Pop-Location
}

try {
    $null = New-Item -ItemType Directory -Force -Path $repo
    $null = New-Item -ItemType Directory -Force -Path "$repo/tools", $public
    Copy-Item -Path (Join-Path $source 'pack/start.ps1') -Destination "$repo/tools"
    Copy-Item -Path (Join-Path $source 'pack') -Destination $public -Recurse
    $env:MAXIMUM_YIELD = $public
    # The installer copies missions below the user's profile: point it at a made-up one.
    $env:USERPROFILE = Join-Path $work 'user'
    Write-TestFile "$public/missions/range/Test Range/Test Range.json" 'mission'
    Write-TestFile "$public/missions/range/Test Range/meta.json" 'meta'
    Write-TestFile "$public/missions/range/README.md" 'notes'
    Write-TestFile "$repo/missions/Test Range/preview.jpg" 'picture'
    Write-TestFile "$repo/missions/War/War.json" 'war'
    Write-TestFile "$repo/missions/War/meta.json" 'meta'
    Write-TestFile "$repo/missions/stock/Original.json" 'original'
    Write-TestFile "$missions/Test Range/meta.json" 'old meta'
    Write-TestFile "$missions/Mine/Mine.json" 'mine'
    foreach ($folder in $game, $fresh) {
        Write-TestFile "$folder/NuclearOption.exe" 'game'
        Write-TestFile "$folder/NuclearOption_Data/Managed/Assembly-CSharp.dll" 'code'
    }
    Write-TestFile "$game/winhttp.dll" 'loader'
    Write-TestFile "$game/.hidden_version" '4.4'
    Write-TestFile "$game/BepInEx/core/BepInEx.dll" 'core'
    Write-TestFile "$game/BepInEx/plugins/Big Mod/Mod [1].dll" 'mod'
    Write-TestFile "$game/BepInEx/plugins/Big Mod/cache/skip.tmp" 'skip'
    Write-TestFile "$game/BepInEx/plugins/Ours/Ours.dll" 'ours'
    Write-TestFile "$game/BepInEx/config/mod.cfg" "Name = Zo$([char]0xEB)`r`nFolder = C:\Steam\common\Nuclear Option\Data`r`n"
    Write-TestFile "$repo/pack.json" @'
{ "name": "Test Pack", "version": "1.2.3", "repo": "nobody/none", "release": "files",
  "public": { "repo": "nobody/open", "release": "plugins", "commit": "0000000000000000000000000000000000000000" },
  "game": { "version": "1", "assembly_csharp_sha256": "5694d08a2e53ffcae0c3103e5ad6f6076abd960eb1f8a56577040bc1028f702b" },
  "components": [
    { "id": "loader", "paths": ["winhttp.dll", ".hidden_version", "BepInEx/core/"] },
    { "id": "big-mod", "paths": ["BepInEx/plugins/Big Mod/"], "exclude": ["BepInEx/plugins/Big Mod/cache/"] },
    { "id": "ours", "public": true, "paths": ["BepInEx/plugins/Ours/"] } ],
  "overlay": { "paths": ["BepInEx/config/*.cfg"] },
  "ignore": { "backups": ["BepInEx/config/*.bak"] },
  "scan": ["BepInEx/plugins/", "BepInEx/config/"] }
'@

    Write-TestFile "$game/BepInEx/plugins/Forgotten.dll" 'stray'
    Invoke-Capture
    Assert ($LASTEXITCODE -ne 0) 'capture refuses a mod that pack.json does not list'
    Remove-Item -LiteralPath "$game/BepInEx/plugins/Forgotten.dll"

    Write-TestFile "$game/BepInEx/config/private.cfg" "Password = hunter2`r`n"
    Invoke-Capture
    Assert ($LASTEXITCODE -ne 0) 'capture refuses settings that hold a password'
    Remove-Item -LiteralPath "$game/BepInEx/config/private.cfg"

    Invoke-Capture
    Assert ($LASTEXITCODE -eq 0) 'capture records the pack'
    $overlay = [IO.File]::ReadAllText("$repo/overlay/BepInEx/config/mod.cfg")
    Assert ($overlay.Contains('Folder = {{GAME_DIR}}\Data')) 'the game folder becomes a placeholder'

    $built = @(Get-ChildItem "$repo/dist/plugins" -Filter 'ours-*.zip')
    Assert ($built.Count -eq 1) 'and zips our own plugin for the public repo'

    Invoke-Tool publish -GameDir $game -OutDir $archives
    Assert ($LASTEXITCODE -eq 0) 'publish makes the archives'
    Assert (@(Get-ChildItem $archives -Filter *.zip).Count -eq 3) 'there is one archive per component'

    Write-TestFile "$repo/docs/release-notes.md" "Notes of version 1.2.3`n"
    Install-FakeGitHub
    Write-TestFile "$github/manifest.json" '{ "version": "0" }'
    Invoke-ToolWithGitHub publish "-GameDir '$game'"
    Assert ($LASTEXITCODE -ne 0) 'publish refuses a folder that is not the pack on GitHub'
    Assert (-not (Test-Path -LiteralPath "$github/releases.json") -or -not (Read-Releases)) 'and uploads nothing'

    Copy-Item -LiteralPath "$repo/manifest.json" -Destination "$github/manifest.json" -Force
    & gh release create plugins --repo nobody/open --title 'Plugins' --notes 'ours'
    Invoke-ToolWithGitHub publish "-GameDir '$game'"
    Assert ($LASTEXITCODE -ne 0) 'publish refuses while our own plugin is not on the public repo'
    & gh release upload plugins $built[0].FullName --repo nobody/open
    Invoke-ToolWithGitHub publish "-GameDir '$game'"
    Assert ($LASTEXITCODE -eq 0) 'publish uploads to GitHub'
    $releases = @(Read-Releases | Where-Object { $_.repo -eq 'nobody/none' })
    Assert (($releases | ForEach-Object { $_.tag_name }) -join ' ' -eq 'files v1.2.3') 'the archives and the version are releases'
    Assert ($releases[0].prerelease -and -not $releases[1].prerelease) 'only the version counts as a full release'
    Assert ($releases[0].assets.Count -eq 2) 'every archive but our own is uploaded'
    Assert ($releases[1].notes.Trim() -eq 'Notes of version 1.2.3') 'the version has the release notes'
    Assert ($releases[1].title -eq 'Test Pack 1.2.3') 'and the name of the pack'

    $cut = [IO.File]::ReadAllText("$github/releases.json")
    $first = $cut.IndexOf('"uploaded"', $cut.IndexOf('"files"'))
    Write-TestFile "$github/releases.json" ($cut.Substring(0, $first) + '"starter"' + $cut.Substring($first + 10))
    Write-TestFile "$github/calls.txt" ''
    Invoke-ToolWithGitHub publish "-GameDir '$game'"
    Assert ($LASTEXITCODE -eq 0) 'publish can be run again'
    $uploads = @([IO.File]::ReadAllLines("$github/calls.txt") | Where-Object { $_ -like 'release upload*' })
    Assert ($uploads.Count -eq 1) 'only the upload that was cut off is repeated'
    Assert (@(Read-Releases).Count -eq 3) 'the version is not published twice'

    Invoke-ToolWithGitHub install "-GameDir '$fresh' -Archives '$work/downloads'"
    Assert ($LASTEXITCODE -eq 0) 'install downloads the archives from GitHub'
    Remove-Item -LiteralPath "$fresh/BepInEx" -Recurse -Force
    Invoke-ToolWithGitHub install "-GameDir '$fresh' -Archives '$work/little' -SaveSpace"
    Assert ($LASTEXITCODE -eq 0 -and (Test-Path -LiteralPath "$fresh/BepInEx/plugins/Big Mod/Mod [1].dll")) 'install works with little space'
    Assert (@(Get-ChildItem "$work/little").Count -eq 0) 'and leaves no archives behind'
    Remove-Item -LiteralPath "$fresh/BepInEx" -Recurse -Force

    Write-TestFile "$fresh/BepInEx/plugins/Old.dll" 'old mod'
    Invoke-Tool install -GameDir $fresh -Archives $archives
    Assert ($LASTEXITCODE -eq 0) 'install succeeds without a download when the archives are there'
    Assert (Test-Path -LiteralPath "$fresh/BepInEx/plugins/Big Mod/Mod [1].dll") 'the mod is installed'
    Assert ([IO.File]::ReadAllText("$fresh/BepInEx/modpack-version.txt") -eq "1.2.3`nTest Pack`n") 'the version is there for the main menu'
    Assert (Test-Path -LiteralPath "$fresh/.hidden_version") 'files beside the game are installed'
    Assert (-not (Test-Path -LiteralPath "$fresh/BepInEx/plugins/Big Mod/cache")) 'excluded files are left out'
    Assert (-not (Test-Path -LiteralPath "$fresh/BepInEx/plugins/Old.dll")) 'old mods do not mix with the pack'
    $backup = @(Get-ChildItem -LiteralPath $fresh -Directory -Filter 'BepInEx-backup-*')
    Assert (Test-Path -LiteralPath "$($backup[0].FullName)/plugins/Old.dll") 'the old mods are kept as a backup'
    $settings = [IO.File]::ReadAllText("$fresh/BepInEx/config/mod.cfg")
    $expected = "Name = Zo$([char]0xEB)`r`nFolder = $((Resolve-Path -LiteralPath $fresh).ProviderPath)\Data`r`n"
    Assert ($settings -ceq $expected) 'settings point at the new game folder and keep their encoding'

    Assert ([IO.File]::ReadAllText("$missions/Test Range/Test Range.json") -eq 'mission') 'the mission is installed'
    Assert ([IO.File]::ReadAllText("$missions/Test Range/meta.json") -eq 'meta') 'an older copy of the mission is replaced'
    Assert ([IO.File]::ReadAllText("$missions/Test Range/preview.jpg") -eq 'picture') 'its picture comes from the pack'
    Assert ([IO.File]::ReadAllText("$missions/War/War.json") -eq 'war') 'a mission of the pack itself is installed'
    Assert (-not (Test-Path -LiteralPath "$missions/stock")) 'the originals it is made from are not'
    Assert ([IO.File]::ReadAllText("$missions/Mine/Mine.json") -eq 'mine') 'other missions are left alone'
    Assert (@(Get-ChildItem -LiteralPath $missions -Recurse -File).Count -eq 6) 'only the missions themselves are copied'

    Invoke-Tool install -GameDir $fresh -Check
    Assert ($LASTEXITCODE -eq 0) 'check passes after installing'
    Write-TestFile "$missions/Test Range/Test Range.json" 'changed'
    Invoke-Tool install -GameDir $fresh -Check
    Assert ($LASTEXITCODE -ne 0) 'check notices a changed mission'
    Write-TestFile "$fresh/BepInEx/core/BepInEx.dll" 'changed'
    Invoke-Tool install -GameDir $fresh -Check
    Assert ($LASTEXITCODE -ne 0) 'check notices a changed file'

    Write-TestFile "$fresh/BepInEx/config/mod.cfg" 'mine'
    Start-Sleep -Seconds 1
    Invoke-Tool install -GameDir $fresh -Archives $archives -KeepSettings
    Assert ([IO.File]::ReadAllText("$fresh/BepInEx/config/mod.cfg") -eq 'mine') 'KeepSettings keeps settings'

    Write-TestFile "$game/BepInEx/plugins/Big Mod/Mod [1].dll" 'updated'
    Invoke-Tool publish -GameDir $game -OutDir "$work/again"
    Assert ($LASTEXITCODE -ne 0) 'publish refuses a mod that changed since it was recorded'
    Assert (@(Get-ChildItem "$work/again" -Filter *.zip).Count -eq 0) 'before it makes any archive'
    $big = Get-ChildItem $archives -Filter 'big-mod-*.zip'
    Copy-Item (Get-ChildItem $archives -Filter 'loader-*.zip').FullName $big.FullName -Force
    Invoke-Tool install -GameDir $fresh -Archives $archives
    Assert ($LASTEXITCODE -ne 0) 'install refuses a wrong archive'
    Assert (Test-Path -LiteralPath "$fresh/BepInEx/plugins/Big Mod/Mod [1].dll") 'a refused install leaves the game as it was'
    Write-Host 'All checks passed.'
}
finally {
    $env:USERPROFILE = $userProfile
    $env:PATH = $searchPath
    $env:MAXIMUM_YIELD = $checkout
    Remove-Item -LiteralPath $work -Recurse -Force
}
# The refusals above leave a failing exit code behind.
exit 0
