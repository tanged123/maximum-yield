# Fast Start

A BepInEx patcher (`BepInEx/patchers/FastStart/FastStart.dll`) that makes slow start-up steps faster without
changing what they do. Measured on the pack's main PC, December 25: 98 to 99
seconds to the main menu without it, 85 with it, and 69 with [Lean Memory](../lean-memory/README.md) as well.

| Part | What was slow |
| --- | --- |
| `TypeLookup` | Harmony's `AccessTools.TypeByName` lists every type of every loaded mod on each call |
| `NativeSha256` | Mods check their embedded packs with .NET's own SHA-256; Windows' version is many times faster |
| `FileHashes` | Mods check files of up to 450 MB with SHA-256 at every start (Gunmageddon's converted pack, the Eroge weapon pack twice for the J-20), and the J-20 reads one of 283 MB into memory whole for it. Now those that were checked at the last start (`BepInEx/cache/FastStart/checked-files.txt`) are checked in the background, each once per start, and never held whole |
| `ConfigSaves` | BepInEx rewrites a mod's whole settings file for each new setting; now once per plugin |
| `OverwatchPreload` | Overwatch reads its list of 165,000 recordings; now in the background from the moment it loads |
| `EmbeddedPacks` | Mods unpack large gzip files from inside their DLL while the game waits; now in the background as soon as the mod is loaded, for any mod |
| `ColdFiles` | When Windows hasn't got the mods' files at hand, each first opening waits for the disk or the virus scanner, one after another; now several at once in the background, WSOYappinator's voice lines too |
| `ModFileSearch` | BepInEx and some mods search every folder of `plugins`, and list Overwatch's 165,000 recordings on the way: 1.6 to 2.4 seconds for the first search after Windows has started. These searches now leave the recordings' folder out |
| `SongStreams` | Aircraft mods load their takeoff songs whole, and Unity unpacks each at once: about 4 s and 0.6 GB for 17 songs. Streamed, they stay packed in memory and are unpacked while they play |
| `BuildOnce` | Harmony builds a patched game method anew for every mod that patches it; further plain prefixes and postfixes now wait, and each method is built once more when the last mod has loaded. Patches that might not fit, and all other kinds, are still built at once, so a mod gets the same errors as before |
| `PhantomWeapons` | The F-4E Phantom searches all weapons of all mods for those it can carry, and works the same answers out again for every pylon and loadout: about 2.6 s. Now once per search |
| `ModelReader` | The Poeing pack reads its three planes' models number by number through the DLL's file stream: about 1.5 s of every start. Now straight from memory, 0.25 s |
| `QuickExit` | When the game closes, mods take their Harmony patches out one by one, and each time the patched method is built anew; the process is ending, so the patches now stay in |

`SongStreams` can only be proven in the running game. The first start streams one song, plays it unheard in the menu
(start, middle, start again) and writes `BepInEx/cache/FastStart/streamed-songs.txt` if that worked; later starts then
stream them all. The log says how the trial went. `Stream Takeoff Music` in `tanged123.faststart.cfg` turns it off.

It also shows a black strip with a progress bar along the bottom while mods load (`LoadingPanel`), in the look and
fonts of NOWT's mission loading screen (both fonts are under the Open Font License, see `fonts/`). The aircraft mods build their planes
inside a single frame of the game, about 28 seconds in which it can't draw or answer a click, so it looked frozen. The
strip is a window of its own with its own thread. The bar compares the time since the launch with the last start's
(`BepInEx/cache/FastStart/last-start.txt`), and the name is the mod that wrote the last log line. Windows no longer
greys the game out when it is clicked then. Turn both off with `Show Loading Panel` in
`BepInEx/config/tanged123.faststart.cfg`. `check/panel` tests it on Windows; CI runs that and keeps a picture.

Each part is installed on its own. If a new version of a mod or of BepInEx no longer fits, that part logs
"not sped up" and everything works as it would without it.

One more part, faster painting for LCV45 Variants, follows that mod's own code closely, so it is not in this repository. C# files in `data/`, or
in the folder that `-p:DataDir=<folder>/` names, are built into the plugin. `Patcher.InstallMore` is where they start.

## Logs

- `BepInEx/startup-times.log`: every log line of the start with the time, the time since the line before, and the
  memory the game held, in all and for C# objects. Sort it by the second or fourth column to find what is slow or large.
- `BepInEx/memory-census.log`: totals and the 250 largest textures, models and sounds, for the first four maps. That
  is the map the game loads by itself, the battle behind the menu, and then two missions. When one of the last three
  ends it is written again, with the 250 largest things that came in since its map had loaded.
- `BepInEx/LogOutput.log`: "Patching took ..." says how long Harmony spent building patched methods while the plugins
  loaded, and how often it built the same method again (`PatchTimes`). "Built N patched methods once more ... instead of M
  times" says how many builds were saved (`BuildOnce`).

To remove it, delete the `FastStart` folder.
