# Livery Pack

More liveries for the vanilla and the modded aircraft of this pack. The plugin does three things:

- **Own liveries.** The folders under `skins/` beside the DLL are copied to the game's own `Skins` folder (`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Skins`) if they are missing or changed. The game lists them as "(app data)". Other folders there are left alone.
- **Workshop liveries.** `workshop.txt` is a list of 83 picked liveries. If the switch is on, the plugin subscribes the player's own Steam account to them through the game's connection to Steam, one a second, and Steam downloads them (about 480 MB). The pack itself holds none of their files. Each one is subscribed to only once: the numbers already done are in `LiveryPack-subscribed.txt`, one folder above `Skins`, so a livery that the player unsubscribes from stays away.
- **Aircraft that ignore livery files.** The F-35A, F-15D/E, KR-44 and VL-85 paint themselves in their mods' own way. For this pack's own liveries (folders that start with `MY_`) the plugin puts the picture on a copy of their materials, and gives the originals back when one of the mod's own liveries is picked (`Coat.cs`). It also gives them a livery name of their own, so the F-35A no longer lists skins made for the FS-12.

The game reads only the names up front. A picture loads when an aircraft wears it, and takes 5 to 21 MB of graphics memory (the F-15's 43 MB, a few old ones from the Workshop 85 MB). The computer's aircraft wear built-in liveries only.

## Settings

`BepInEx/config/tanged123.liverypack.cfg`

| Setting | Default | What it does |
| --- | --- | --- |
| Install own liveries | on | Copies `skins/` as described above |
| Subscribe to the picked liveries | **off** | Changes the player's Steam account, so everyone decides for themselves |

## Where the liveries come from

| Folders | Author | Terms |
| --- | --- | --- |
| `MY_*` (15) | Made for this pack, painted over the panel lines of each mod's own picture | Same as the mod it belongs to |
| `TAL_*` (9) | [Talamander](https://github.com/Talamander/nuclear-option-liveries), release 1.0.0, unchanged | CC BY 4.0, credit needed: `skins/CREDITS.txt` |

To add one, put its folder (`meta.json`, `catalog_1.json`, `catalog_1.hash` and the bundle) under `skins/`. `Aircraft` in `meta.json` must be the aircraft's Workshop tag or its original name. The skins are too large for this repository, so they are only in the installed plugin folder and the pack's archives.

## Check

`check/run.sh` tests the copying and the list. Subscribing can only be seen in the game: look for "Subscribed to" in `LogOutput.log`. The same goes for the four special aircraft: "MY_... on N surfaces of the ...".
