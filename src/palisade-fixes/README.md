# Palisade Fixes

Makes the [AC-91 Palisade](https://github.com/Leopodeo/NOAirborneCarrier), a flying carrier by Leopodeo, into a flying ship that the computer
fights with. Written for its version 1.3.0. The author's files stay as they are, and none of them are here. Without the AC-91 this plugin does
nothing.

No player flies it: no hangar, shop or list of planes offers it. Missions place it in the air, and NOWT's test range calls it as a friend or
an enemy.

## What it does

- **Flies** a circle about 20 km across at the height where it started, with the mod's own pilot. It keeps at least
  540 m above the ground, uses flares against missiles, and doesn't run out of fuel.
- **Drones**: both hangars are full, 48 in all. With our Mantis plugin every fourth one is a small MQ-53L with two missiles for ground targets,
  the others are Q-4D armed for aircraft. Eight patrol beside it. When an enemy aircraft comes within 70 km it launches until 24 are out, and
  replaces those that are lost. The Mantises leave formation for enemies on the ground or at sea within 40 km of it. All come back when they
  run low on fuel or after two quiet minutes, a Mantis also when it has fired everything. Below 30 frames a second it stops at 12.

| Weapon | Where | Use |
| --- | --- | --- |
| 2 strike launchers, 8 rounds each | The engine housings | Salvos of four AShM-300 at a ship within 150 km, or of two AGM-99 at a target on land within 80 km, every 50 seconds |
| 3 air defence launchers, 16 rounds each | The wing roots and the stern | AAM-36 Scimitar up to 60 km, AAM-29 Scythe within 18 km, at most two at one aircraft |
| 6 lasers, the C-75's | Two under the bow, two under the stern, two on the back | Each burns one target at a time, missiles at the ship first. They don't need the ship's capacitor. |
| 2 jamming pods | The wing roots | At the two nearest aircraft or radars within 45 km |
| Radar, 2 ECM pods, flares | | The mod's own |

With several turrets of one kind on an aircraft, the game turns each to its own target but never tells the lasers, so their beams go straight
ahead and miss. `PointDefence.cs` gives each laser the target of its own turret, and keeps it dark while the hull is in the way.

An air defence launcher gets a round back every minute, a strike launcher every two minutes, so a long attack wears the ship down.

## How it is beaten

| Destroyed | Effect |
| --- | --- |
| An engine | Less thrust. Five of eight, and it goes down. |
| A hangar | No more drones from there |
| An engine housing or wing root at zero | Its launcher and jammer are silent |
| Bow or stern at zero | Its three lasers, and the stern's launcher, are silent. Without its bow the ship is lost. |
| The radar | Missiles only within 18 km |
| A wing or engine housing that comes off, or the keel | It goes down |

In a simulation with the real hull shapes and the game's blast rules, about ten AAM-29 Scythe into one engine housing cost it most of that
side's engines, and about a dozen into the middle break the keel.

Shot down, it burns, loses a fin, a wing and its stern on the way, with one blast after another, and breaks into its sections where it hits.
The mod itself lets it hit the ground in one piece. The wreck stays two minutes instead of 30 seconds, because the fall can take longer.

## Look

The mod's exhausts are rows of chrome-like slats, with dark plates of uneven length behind them. Here each engine has one wide, flat mouth of dull
metal under a pointed lip, and a soft stain fades backwards on the hull. `Exhaust.shapes` and `Exhaust.paint` are fitted to the mod's own hull and
paint, so they aren't in this repository. Both belong beside `PalisadeFixes.dll`. The stain needs the mod's `MaximumTextureSize` at 2048 or below,
which the pack uses.

## Settings

`BepInEx/config/tanged123.palisadefixes.cfg`: `Own Panels` brings back the mod's panel on the End key, its map box and its exercises.
`Most Out At Once` is the limit of 24. Each part is on its own: if one doesn't fit the installed version of the mod, it stays off and the log
says so.

## In the log

| Line | Meaning |
| --- | --- |
| `On: ...` / `Off: ...` | A part works, or doesn't fit this version of the mod |
| `AC-91 Palisade is a flying ship now: 11 stations, ...` | Weapons, armour and crew are aboard |
| `AC-91 Port bow laser: ... sits at ... m, the hull is at ... m.` | Each laser and pod is set against the hull, by the size of its own shape |
| `AC-91 lasers, 6 of the C-75's: ...` | What the game's laser can do |
| `The AC-91 goes without ...` | One step of the refit failed, the others are done. This shows at the main menu, before any fight. |
| `AC-91 Palisade at ... s: ... drones out, ... fired ...; lasers burned for ... s, ... missiles shot down` | How a fight goes, every half minute |
| `AC-91 Palisade: Engine S.02 is destroyed.` | A part is out of action |
| `AC-91 Palisade is lost at ... s: ...` | Why it goes down |
| `AC-91 Palisade hits the ground at ... km/h, ... s into the mission, and breaks up.` | The crash |
| `AC-91 Palisade: new exhausts and their heat stain are on.` | Both files fit |

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
DATA=<folder of both Exhaust files> src/palisade-fixes/check/run.sh <game folder> <NOAirborneCarrier.dll>
```

The check runs every patch on the real code of the game and the mod, outside the game, and looks up every part that is named here in the mod's
own model file. It needs `mono` and `mcs`. It can't fly.
