# Livery Pack

More liveries for the vanilla and the modded aircraft of this pack. The plugin does six things:

- **Own liveries.** The folders under `skins/` beside the DLL are copied to the game's own `Skins` folder (`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Skins`) if they are missing or changed. The game lists them as "(app data)". Other folders there are left alone.
- **Workshop liveries.** `workshop.txt` is a list of 80 picked liveries. If the switch is on, the plugin subscribes the player's own Steam account to them through the game's connection to Steam, one a second, and Steam downloads them (about 480 MB). The pack itself holds none of their files. Each one is subscribed to only once: the numbers already done are in `LiveryPack-subscribed.txt`, one folder above `Skins`, so a livery that the player unsubscribes from stays away.
- **Lists without duds.** An aircraft doesn't list liveries that it can't show: those of the aircraft it was made from if its mod only takes their main colour (VL-85, SH-52, MR-7), and KR-67 liveries on Ifrits with wings of their own, apart from this pack's own for the KR-67-X2. A livery that a mod enters once for each side is listed once. Forty-nine that are too loud for this pack are left out too, such as the F-4E's orange anniversary paint and an anime character on the Fenrir; the lists are `garish` and `garishFolders` in `LiveryList.cs`.
- **Engines and pods that match.** The AC-75's engines and the KC-75's refuelling pods have a grey picture of their own. They get the livery's main colour (`Trim.cs`).
- **Aircraft that ignore livery files.** The F-35A, F-15D/E, KR-44, VL-85, E-9, P-5 and YAL-1 paint themselves in their mods' own way, the Su-35S, SH-52 and MR-7 have no place for liveries in their skin, and 20 Ace Combat and newer real jets, the B-1B, the KR-67-X2, the YF-23, the C-31F and the Ka-50 only know their own list. For this pack's own liveries (folders that start with `MY_`) the plugin puts the picture on a copy of their materials, and gives the originals back when one of the mod's own liveries is picked (`Coat.cs`). The KR-44 builds the model you see only once it is flying, after the game has put the livery on, so the plugin keeps looking for up to a minute until there is something to paint. It also gives them a livery name of their own, so the F-35A no longer lists skins made for the FS-12. The KR-44, F-35C, KR-67-X2 and C-31F use several pictures, which are cut out of one (`Tiles.cs`); aircraft in the same paint share them. The Ka-50 uses four, and looks at a quarter of the whole sheet with each. The MQ-53 Mantis and its versions share one sheet of four squares, which only fits the materials that [our Mantis plugin](../mantis/README.md) gives them. The liveries of the E-9, P-5 and YAL-1 need this pack's [Looks](../looks/poeing/README.md); without it these three keep their mod's paint.
- **The whole aircraft and nothing else.** The game paints the surfaces that each part of an aircraft lists. The J-36's mod left out the middle of the hull and the bay doors, so the standard camouflage showed through every livery, and the J-20A's lists its nozzles, which have a picture of their own. On modded aircraft the plugin also paints surfaces that show the same picture as the listed ones, and gives the J-20A's nozzles theirs back (`WholeSkin.cs`). Which aircraft need the second is a list in that file: a jet with one sheet for the body and one for the wings, such as the KRB-67A, looks the same to a program but has to wear the livery on both. The log names each aircraft once: "liveries now cover N surfaces that its mod left out".
- **The computer's aircraft.** The game gives them any of an aircraft's built-in liveries. The plugin gives them a military one that suits the land around their base: camouflage for that land first, then grey, and no airshow, ace, rescue, airline or joke paint (`AiLiveries.cs`, `AiPaint.cs`). It goes by the words in the livery's name. A name that says nothing, such as "Mobius 1", is worn only if the aircraft has nothing better. Players can still pick all of them. Aircraft that fly from a ship wear navy colours.
- **Each side in its own paint.** The game keeps a livery to one side only if its maker said so, and many didn't. Liveries whose title or paint names the other side (`AiPaint.OtherSide`) are left out of the computer's choice, as long as the aircraft has any other. In the hangar, players can pick any livery on either side; an aircraft opened for the first time arrives in one of the player's own side (`HangarChoice.cs`). In multiplayer, a player without this plugin sees the standard paint instead of a livery file that its maker gave to the other side. The E-9, P-5 and YAL-1 come only in Boscali's paint and with its badge on top, so Primeva has liveries of its own for them (`MY_*_PALA`), on which the badge becomes Primeva's (`Coat.cs`).

The game reads only the names up front. A picture loads when an aircraft wears it, and takes 5 to 21 MB of graphics memory (the F-15's 43 MB, the E-9's, P-5's and YAL-1's 25 MB, a few old ones from the Workshop 85 MB).

## Settings

`BepInEx/config/tanged123.liverypack.cfg`

| Setting | Default | What it does |
| --- | --- | --- |
| Install own liveries | on | Copies `skins/` as described above |
| Subscribe to the picked liveries | **off** | Changes the player's Steam account, so everyone decides for themselves |

| Military liveries that suit the map | on | See below |

## What the computer's aircraft wear

| Around the base | Mostly | Where |
| --- | --- | --- |
| Woodland | green camouflage | Heartland's north and west |
| Desert | tan camouflage | Heartland's south-east |
| Islands | navy colours and green camouflage | Ignus |
| Highlands | tan camouflage, sometimes grey or white | Inverno |
| Snow | white camouflage | maps made by others, by the colour of their ground |
| A ship | navy colours | |

Each type wears one livery per side and kind of land for the whole match, like a real squadron. A picture is loaded once however many aircraft wear it, so this takes no more pictures than the game's own way.

Built-in liveries are sorted by the words in their names. Of the others, only the ones in `ai-liveries.txt` are used, if the player has them; ace squadron paints and the largest pictures are left out there. Aces and the aircraft that a mission places keep their own.

## Where the liveries come from

| Folders | Author | Terms |
| --- | --- | --- |
| `MY_*` (156) | Made for this pack, painted over the panel lines of each mod's own picture | Same as the mod it belongs to, for the Su-25 GPL-3.0 |
| `TAL_*` (9) | [Talamander](https://github.com/Talamander/nuclear-option-liveries), release 1.0.0, unchanged | CC BY 4.0, credit needed: `skins/CREDITS.txt` |

To add one, put its folder (`meta.json`, `catalog_1.json`, `catalog_1.hash` and the bundle) under `skins/`. `Aircraft` in `meta.json` must be the aircraft's Workshop tag, its original name or its key. With keys it may be several, with commas and no spaces. The skins are too large for this repository, so they are only in the installed plugin folder and the pack's archives.

## Check

`check/game/run.sh` puts liveries on a KR-44 with that mod's real paint code, outside the game. It also tries `WholeSkin.cs` on a made-up aircraft. Run it after every update of the KR-44 and every change to these two files.

To see every aircraft in every livery, set `Check every livery` to `true` in `BepInEx/config/tanged123.liverypack.cfg`, start the game and open the encyclopedia. It goes through all of them by itself in about ten minutes (an estimate) and says on the screen when it is done. The setting is off again as soon as it begins. Leaving the encyclopedia stops it and keeps the pictures; set it to `true` again to go on from there, or delete the folder first to begin anew. `BepInEx/LiveryCheck` then has a picture of each, `liveries.txt` with their names and `unchanged.txt` with the surfaces that look the same in every livery (`LiveryCheck.cs`).

`check/run.sh` tests the copying, the lists and the choice for the computer's aircraft. In the game, look for "AI livery:" in `LogOutput.log`. Subscribing can only be seen in the game: look for "Subscribed to" in `LogOutput.log`. The same goes for the special aircraft: "MY_... on N surfaces of the ...". "MY_... found nothing to paint on the ..." means that a mod changed.
