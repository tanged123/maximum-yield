# Startup Notices

Removes the causes of two Blueprinter messages. Both of Blueprinter's checks stay on, so a mod that is
really outdated or really floods the log is still reported. The other mods' files are not touched.

| Message | Cause | Fix |
| --- | --- | --- |
| "Outdated mods", listing nearly every mod | Ace Combat Reloads adds its name to the game version (`0.35.4_acecombatreloads-v1.3`). Blueprinter cannot read that as a version and reports every mod. | The check gets the plain version. |
| The same, for KR-33, ShipPack, Kestrel, J-36, MiG-21 and Su-25 | They really are 0.34 builds, but Legacy Mod Compat and Eroge Compat make them work on 0.35. | These exact versions are left out while the helper plugin is loaded and the game is 0.35. |
| "Error flood detected" | The C-31F transport changes its meshes' vertex layout while they still hold old vertices. Unity cannot convert those and logs two errors per mesh, 282 in all, although the mod then writes the right vertices. | The old vertices are removed first. |
| The same, while a mission loads | The game's "Recent" list still names Workshop missions that are no longer installed, and logs three errors for each. | Missing ones are skipped. They return once Steam installs them again. |
| The same, before the main menu | The Submarine Pack's AI submarine manager asks for the network manager on every frame while the game is still loading it. The game logs an error each time, about 500 in all. | The submarine manager waits until the network manager is there. |
| The same, after a single small burst of errors | Blueprinter counts errors per frame over five seconds. While the game loads, one frame can take 25 seconds, so three errors in two frames were a "flood". | Fewer than 30 errors in five seconds don't count; from 30 on, all do. The game's "was not preloaded by menu" note, about 50 at every launch, never counts. |
| "no field Aircraft.Player", thousands of times | To tell AI submarines from players' ones, the Submarine Pack looks for a field that is a property in game 0.35. Seen while a submarine is shown in the encyclopedia. | The pack reads the property. |

It also fixes one message that is not Blueprinter's: "the game has no mesh ... The game's own part stays for now", from
Cosmetic Enhancement's aircraft exteriors. They make their parts from the game's own models and may start before the game
has loaded those, which it logged 70 times for the Vortex. They now wait until the aircraft are loaded.
The Chicane's models are now also read in the main menu, one a frame. The mod read all of them when the first Chicane
appeared, which stopped the game for 0.4 seconds.

When another 0.34 mod is made to work, add its name, version and helper plugin to `CoveredMods` in `OutdatedCheck.cs`.

## Check

`check/run.sh <game folder>` runs the patches on the real Blueprinter and C-31F code outside the game. It needs the
.NET SDK and Mono. Unity itself is stubbed, so whether the mesh errors are gone can only be seen in `Player.log`:
search it for "Unsupported conversion of vertex data".
