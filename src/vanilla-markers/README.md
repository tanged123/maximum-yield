# Vanilla Markers

Modded units use the game's own markers on the HUD, and every unit has a clear symbol in lists. The maps look as the
game draws them.

The game marks every aircraft on the HUD with the same picture, and every missile with another. Ships, vehicles and buildings
have a small set by type. Some mods bring a picture of their own instead: the J-20A put its map outline on the HUD, where it
looks like a tiny plane rather than a target.

## The rules

A unit that already has one of the game's markers is left alone. The others get these:

| Unit | HUD | Lists | Map |
| --- | --- | --- | --- |
| Aircraft, helicopter, drone | The game's aircraft marker | Its own outline, cleaned | Its own outline |
| Submarine (built as an aircraft by its mod) | Ship | The submarine symbol | Its own outline |
| Ship | Ship, or carrier if aircraft fly from it | The symbol of its class | Its own outline |
| Missile, bomb, shell | The game's missile marker | The game's missile | The game's missile |
| Vehicle | By the type it shows, such as MBT or SAM R, otherwise by what it is armed against | The symbol of its type | The game's square |
| Emplaced gun or launcher | The same | The symbol of its type | The game's picture, or a rectangle of its size |
| Container or pallet of ammunition or fuel | Building | The symbol of its load | The game's square |
| Building | By the type it shows, otherwise radar or building | None | A rectangle of its size |

- Aircraft keep their outlines on the map because the game gives each of its own one too.
- Some mods leave a unit the map picture of the one it was copied from: the Su-34 looked like a KR-67, and 27 ships like one
  corvette. `map_from_model` in the unit's [record](../../units/README.md) has the plugin draw its picture from its own model
  instead, seen from above. The maps then show that one.
- Colours of the sides, the box around a target and every other sign on the HUD are not touched.
- A missile without a picture gets them too, because the map draws it as a plain square. Any other unit without one stays without.
- The HUD rules need no list of mods or units, so mods added later are covered.

In the pack this changes the J-20A, the F-35A, the P-1112 family and the submarines. `BepInEx/LogOutput.log` names every
unit that was changed.

## The symbols in lists

The hangar, the encyclopedia and the RTS mode show a unit's map picture in their lists. The game has the same box for every
vehicle, and mods add ship and aircraft pictures of different sizes, some on a black square. So the plugin replaces them there:

- Vehicles, emplaced guns, ships and supply containers get one of 59 solid symbols by type: tank, infantry squad, anti-aircraft gun, radar, frigate and so on.
  The game's own units get them too. `symbol` in a unit's [record](../../units/README.md) says which it gets. A unit without a record goes by the
  type it shows, then by what it is armed against.
- Aircraft keep their outline, but white on a clear ground, centred, and all of one size.
- The maps show none of this. Their marks keep the game's pictures, sizes and look, except that
  no ship is drawn longer than two vehicle boxes. Before, the ships of one group covered each other.
- The cockpit HUD keeps the game's markers.

![The symbols](symbols/symbols.png)

The symbols are drawn in `symbols/icons.py`. After a change, `python3 symbols/build.py` makes `symbols.png` and
`symbols.txt`, which are built into the plugin. It needs Node with Playwright.

## The ground of the HUD markers

The HUD adds a marker's picture to the view, so black parts of it stay invisible. The ground of the game's pictures is not quite black
after their compression, which shows as a faint square around a marker on a dark night. `DarkGround.cs` makes it black once after
the game has loaded, in the pictures themselves. The lines stay as they are.

## The weapon screen

Many modded aircraft keep the cockpit of the game's aircraft that they were made from. If they have more pylons than
its weapon screen shows, the game stops with an error when you enter the aircraft, and the screen never changes. The F-4E and the
Su-35S did. `WeaponScreen.cs` adds empty entries for the missing ones, so the rest of the screen works. The extra pylons are not
drawn. The log names the aircraft.

## Settings

`Enabled` under `Vanilla Markers`, `Map Symbols` and `Weapon Screen` in `BepInEx/config/tanged123.vanillamarkers.cfg`. They
need a restart. The symbols also need `Vanilla Markers` to be on.

## How it works

The plugin reads the game's pictures before any mod adds its units to the game's list. After the mods, and again when a scene
loads, it writes them into the definitions of units with other pictures. It also looks at a unit when its marker is made, for
definitions that a mod adds or changes later. The rules are in `MarkerRules.cs` and
`MapSymbols.cs`, `OutlineShape.cs` cleans the outlines, and `ModelShape.cs` draws a model from above. The log's line
"Same map picture" lists the aircraft and ships that still share one, such as variants of one airframe.
The map takes its pictures from the same definitions, so the plugin remembers the game's one and puts it back on each map mark.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
dotnet run --project check/rules
check/game/run.sh <game folder>
```

`check/rules` tries the rules and runs in CI. `check/game` runs the plugin on the game's own code outside the game and needs
Mono.
