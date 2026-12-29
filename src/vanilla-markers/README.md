# Vanilla Markers

Modded units use the game's own markers on the HUD, and every unit has a clear symbol on the maps and in lists.

The game marks every aircraft on the HUD with the same picture, and every missile with another. Ships, vehicles and buildings
have a small set by type. Some mods bring a picture of their own instead: the J-20A put its map outline on the HUD, where it
looks like a tiny plane rather than a target.

## The rules

A unit that already has one of the game's markers is left alone. The others get these:

| Unit | HUD | Map |
| --- | --- | --- |
| Aircraft, helicopter, drone | The game's aircraft marker | Its own outline stays |
| Submarine (built as an aircraft by its mod) | Ship | The submarine symbol |
| Ship | Ship, or carrier if aircraft fly from it | The symbol of its class |
| Missile, bomb, shell | The game's missile marker | The game's missile |
| Vehicle | By the type it shows, such as MBT or SAM R, otherwise by what it is armed against | The symbol of its type |
| Emplaced gun or launcher | The same | The symbol of its type |
| Container or pallet of ammunition or fuel | Building | The symbol of its load |
| Building | By the type it shows, otherwise radar or building | A rectangle of its size |

- Aircraft keep their outlines on the map because the game gives each of its own one too.
- Colours of the sides, the box around a target and every other sign on the HUD are not touched.
- A unit without any picture stays without.
- The HUD rules need no list of mods or units, so mods added later are covered.

In the pack this changes the J-20A, the F-35A, the P-1112 family and the submarines. `BepInEx/LogOutput.log` names every
unit that was changed.

## The map symbols

The game draws every vehicle on the map as the same box, and mods add ship and aircraft pictures of different sizes, some on a
black square. The hangar, the encyclopedia and the RTS mode show the same pictures in their lists. So the plugin replaces them:

- Vehicles, emplaced guns, ships and supply containers get one of 51 solid symbols by type: tank, anti-aircraft gun, radar, frigate and so on.
  The game's own units get them too. `symbol` in a unit's [record](../../units/README.md) says which it gets. A unit without a record goes by the
  type it shows, then by what it is armed against.
- Aircraft keep their outline, but white on a clear ground, centred, and all of one size in lists. On the map they stay as large
  as they were.
- On the maps, vehicles, emplaced guns, ships and containers stand upright in a thin frame on a dark plate, like the game's marks on
  the HUD, so they stay readable over roads and beside each other. They are larger than the game's marks and of one size.
  Aircraft have a dark edge instead of a frame, because they turn with their heading, and their thin parts, such as rotor
  blades, are drawn thicker. Everything has the colour of its side. Lists show the plain symbol.
- The cockpit HUD keeps the game's markers.

![The symbols](symbols/symbols.png)

The symbols are drawn in `symbols/icons.py`. After a change, `python3 symbols/build.py` makes `symbols.png` and
`symbols.txt`, which are built into the plugin. It needs Node with Playwright.

## The weapon screen

Many modded aircraft keep the cockpit of the game's aircraft that they were made from. If they have more pylons than
its weapon screen shows, the game stops with an error when you enter the aircraft, and the screen never changes. The F-4E and the
Su-35S did. `WeaponScreen.cs` adds empty entries for the missing ones, so the rest of the screen works. The extra pylons are not
drawn. The log names the aircraft.

## Settings

`Enabled` under `Vanilla Markers`, `Map Symbols` and `Weapon Screen` in `BepInEx/config/tanged123.vanillamarkers.cfg`, and
`Dark Edges On Maps` under `Map Symbols`. They need a restart. The symbols also need `Vanilla Markers` to be on.

## How it works

The plugin reads the game's pictures before any mod adds its units to the game's list. After the mods, and again when a scene
loads, it writes them into the definitions of units with other pictures. It also looks at a unit when its marker is made, for
definitions that a mod adds or changes later. The rules are in `MarkerRules.cs` and
`MapSymbols.cs`, and `OutlineShape.cs` cleans the outlines.
`MapMark.cs` draws the frames and dark edges, and `MapMarks.cs` puts them on the game's map.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
dotnet run --project check/rules
check/game/run.sh <game folder>
```

`check/rules` tries the rules and runs in CI. `check/game` runs the plugin on the game's own code outside the game and needs
Mono.
