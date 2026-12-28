# Infantry Compat

Makes [NO Infantry](https://github.com/Leopodeo/NOInfantry) (plugin `leo.no.infantry`, checked with 0.9.24) fit beside the rest of
the pack, without touching its files. NO Infantry is **not in the pack**. This is for a trial that shows what squads cost in frame
rate, memory and loading time ([issue 244](https://github.com/tanged123/maximum-yield/issues/244)).

| Part | What it does |
| --- | --- |
| `NearMisses.cs` | Lets the Aigaion and the AH-16N's flight deck start. NO Infantry replaces two line casts in the game's bullet code, and those two mods don't start if any of them is missing. Its change comes out before they start. Once every mod has started, one that leaves the line casts alone goes in, so soldiers still go down when bullets land beside them. |
| `OwnScreens.cs` | Leaves out the mod's page on the map, its cargo page in the hangar, its landing mark on the HUD and its message bar. On the map, squads take the game's own orders. |
| `Aircraft.cs` | Keeps squads, boats, drones and supply gliders out of aircraft for now. |
| `Plugin.cs` | Also leaves out the crews that the mod puts on flight decks, so that the trial measures squads only. |

If a later version of the mod is built differently, the plugin leaves that part out and says so in `BepInEx/LogOutput.log`.

The plugin's GUID is `compat.infantry`, not `tanged123.` like our others, because BepInEx starts plugins in the order of their GUIDs.
This one has to start before the two mods above.

## Settings

`leo.no.infantry.cfg` goes into `BepInEx/config` **before the mod's first start**. It takes the mod's keys away and turns off its
guards at airbases and its squads with the computer's pilots. `RecommendedCombatBalance` has to stay in it, or the mod takes the file for
one of an old version and uses that version's ammunition and prices.

From the mod's own files, leave out `Missions` (it would copy them into the player's folder) and `MissionModChecker` (it downloads mods).

## The trial

`trial/build.py` writes the mission "Infantry Trial", which is no part of the pack. Set `Measure Next Flight` in Smooth Frames, start the
mission and watch the squads for 15 minutes, best with the camera where it starts. Something changes every three minutes:

| Minute | What is there |
| --- | --- |
| 0 | no squads |
| 3 | 20 squads, standing |
| 6 | 50 squads, standing |
| 9 | 30 of them march to the airstrip, four kilometres away |
| 12 | 20 enemy squads appear in front of the others |

Compare the minutes of Smooth Frames' report. Memory and loading time come from comparing a start with and without the mod.

## Build and check

```
dotnet build -c Release "-p:GameDir=<game folder>/"
check/run.sh <game folder> <NOInfantry.dll> <the Aigaion's P1112-P1114.AerialFleet.dll>
```

`check/run.sh` starts the mod, this plugin and the Aigaion's bullet patch on the game's own code outside the game. It needs Mono.
