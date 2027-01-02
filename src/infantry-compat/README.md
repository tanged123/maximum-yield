# Infantry Compat

Makes [NO Infantry](https://github.com/Leopodeo/NOInfantry) (plugin `leo.no.infantry`, checked with 0.9.24 and 0.9.37) fit beside the rest of
the pack, without touching its files. It belongs to version 1.2 of the pack. NO Infantry's own files are
not in this repository ([issue 244](https://github.com/tanged123/maximum-yield/issues/244)).

In an 88-minute RTS match the mod's own code took 0.1 ms a frame at the start and 5.6 of 85.6 ms at the end, with 75 to 100 squads. It
adds about 7 seconds of loading and 0.8 GB of memory.

| Part | What it does |
| --- | --- |
| `NearMisses.cs` | Lets the Aigaion and the AH-16N's flight deck start. NO Infantry replaces two line casts in the game's bullet code, and those two mods don't start if any of them is missing. Its change comes out before they start. Once every mod has started, one that leaves the line casts alone goes in, so soldiers still go down when bullets land beside them. |
| `OwnScreens.cs` | Leaves out the mod's page on the map, its cargo page in the hangar, its landing mark on the HUD and its message bar. On the map, squads take the game's own orders. |
| `Roster.cs` | Offers eight kinds of squad and nothing else of the mod: riflemen, assault, anti-tank, anti-air, machine gun, mortar, recon and paratroopers. A squad takes up a cargo bay by its number of soldiers; eight of them fit each half of the UH-90 Ibis's bay. The mod's recon drone counts as an aircraft; nothing in the pack launches it, so the encyclopedia and the hangars leave it out. |
| `Cargo.cs` | Squads ride in the game's own cargo bays, chosen in the ordinary cargo panel. They walk off the ramp of a landed aircraft, and get a parachute each from one in flight. |
| `Riders.cs` | Shows the soldiers of a waiting squad in the cargo bay, in two files facing the ramp, while the door is open and somebody is near. |
| `Crashes.cs` | In the game only weapons have a blast, so soldiers survived a crash in their midst. Every part of an aircraft that strikes something at 8 m/s or more now hurts the soldiers around it, up to 10 m away for a heavy, fast one, and so does a fuel tank that goes up, up to 15 m away. |
| `TroopLoad.cs` | The game's own load of troops ("Infantry Squad", "Infantry x40") never leaves the aircraft. Fire now also sends out one real squad for each press: off the ramp below 3 m and 5 m/s, by parachute above 11 m, and not in between. Only for players; the computer's aircraft keep the game's way. |
| `TroopChoice.cs` | That load is off the weapon list of every bay that also takes cargo (VL-85 Goliath, UH-90 Ibis), as squads are picked from the cargo list. Bays without one keep it: SAH-24 Wild Vepr, AH-90 Super Ibis, the CAH-621 Behemoth's seats. Missions that name it, the mission editor and the computer's own choice still have it. Log: `is off the weapon list, squads are in the cargo list`. |
| `SquadStock.cs` | The ordinary squad needs no stock at the base, as the load of troops needed none, or the game's own missions would have no soldiers. Theater Command's matches, where squads are bought, still go by the stock. |
| `Orders.cs` | Lets the computer give orders to squads of every kind, and puts a squad bought at a depot outside its door. |
| `Aircraft.cs` | Leaves out the mod's own seats and racks in aircraft, with their boats, drones and supply gliders, and the seats that newer versions add to the Goliath, the Super Ibis and the Behemoth. |
| `AirfieldCrews.cs` | Leaves out the service crews that newer versions put at airfields and beside parked aircraft. |
| `Plugin.cs` | Also leaves out the crews that the mod puts on flight decks. |

What uses this elsewhere: [Theater Command](https://github.com/tanged123/theater-command) sells squads at depots, and its computer
commanders buy, post and fly them. [Radio Director](../radio-director/General/README.md#squads-of-soldiers) gives them a voice. Each
works without the others.

If a later version of the mod is built differently, the plugin leaves that part out and says so in `BepInEx/LogOutput.log`.

The plugin's GUID is `compat.infantry`, not `tanged123.` like our others, because BepInEx starts plugins in the order of their GUIDs.
This one has to start before the two mods above.

## Settings

`leo.no.infantry.cfg` goes into `BepInEx/config` **before the mod's first start**. It takes the mod's keys away and turns off its
guards at airbases and its squads and drones with the computer's pilots. Its own pilot rescue is off too: it needs special forces,
which the pack doesn't offer, and it blocks the game's own rescue, so that ejected pilots pile up. So are its timings in the log. `RecommendedCombatBalance` has to stay in it, or the mod takes the file for
one of an old version and uses that version's ammunition and prices.

From the mod's own files, leave out `Missions` (it would copy them into the player's folder) and `MissionModChecker` (it downloads mods).
Newer versions also bring `NOInfantry.BattleSpace.dll` (fighting as a soldier, with its own menus and keys) and a copy of AMMDD. Both stay out too.

The plugin has one setting of its own, `Squads In Cargo Bays` in `compat.infantry.cfg`. Off, no aircraft carries squads.

## Measuring what squads cost

`trial/build.py` writes the mission "Infantry Trial", which is no part of the pack. Set `Measure Next Flight` in Smooth Frames, start the
mission and watch the squads for 15 minutes, best with the camera where it starts. Something changes every three minutes:

| Minute | What is there |
| --- | --- |
| 0 | no squads |
| 3 | 20 squads, standing |
| 6 | 50 squads, standing |
| 9 | 30 of them march to the airstrip, four kilometres away |
| 12 | 20 enemy squads appear in front of the others |

Too much is, compared with minutes 0 to 3, a frame that takes over 5 ms longer with 50 squads standing (80 frames a second become
fewer than 57), or over 8 ms longer while they march or fight (fewer than 49). Half of that is fine. In between, Theater Command's
`SquadsPerSide` limits them.

Compare the minutes of Smooth Frames' report. Memory and loading time come from comparing a start with and without the mod;
over 0.3 GB or 2 seconds is too much.

## Build and check

```
dotnet build -c Release "-p:GameDir=<game folder>/"
check/run.sh <game folder> <NOInfantry.dll> <the Aigaion's P1112-P1114.AerialFleet.dll>
```

`check/run.sh` starts the mod, this plugin and the Aigaion's bullet patch on the game's own code outside the game. It needs Mono.
