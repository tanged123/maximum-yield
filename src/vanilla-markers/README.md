# Vanilla Markers

Modded units use the game's own markers on the HUD and the map.

The game marks every aircraft on the HUD with the same picture, and every missile with another. Ships, vehicles and buildings
have a small set by type. Some mods bring a picture of their own instead: the J-20A put its map outline on the HUD, where it
looks like a tiny plane rather than a target.

## The rules

A unit that already has one of the game's markers is left alone. The others get these:

| Unit | HUD | Map |
| --- | --- | --- |
| Aircraft, helicopter, drone | The game's aircraft marker | Its own outline stays |
| Submarine (built as an aircraft by its mod) | Ship | Its own outline stays |
| Ship | Ship, or carrier if aircraft fly from it | Its own outline stays |
| Missile, bomb, shell | The game's missile marker | The game's missile |
| Vehicle | By the type it shows, such as MBT or SAM R, otherwise by what it is armed against | The game's vehicle square |
| Building | By the type it shows, otherwise radar or building | A rectangle of its size |

- The outlines on the map stay because the game gives each of its own aircraft and ships one too. The aircraft pictures in the
  hangar and the encyclopedia are the same pictures, so they stay as well.
- Colours of the sides, the box around a target and every other sign on the HUD are not touched.
- A unit without any picture stays without.
- There is no list of mods or units, so mods added later are covered.

In the pack this changes the J-20A, the F-35A, the P-1112 family and the submarines. `BepInEx/LogOutput.log` names every
unit that was changed.

## The weapon screen

Many modded aircraft keep the cockpit of the game's aircraft that they were made from. If they have more pylons than
its weapon screen shows, the game stops with an error when you enter the aircraft, and the screen never changes. The F-4E and the
Su-35S did. `WeaponScreen.cs` adds empty entries for the missing ones, so the rest of the screen works. The extra pylons are not
drawn. The log names the aircraft.

## Settings

`Enabled` under `Vanilla Markers` and under `Weapon Screen` in `BepInEx/config/tanged123.vanillamarkers.cfg`. Both need a restart.

## How it works

The plugin reads the game's pictures before any mod adds its units to the game's list. After the mods, and again when a scene
loads, it writes them into the definitions of units with other pictures. It also looks at a unit when its marker is made, for
definitions that a mod adds or changes later. The rules are in `MarkerRules.cs`.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
dotnet run --project check/rules
check/game/run.sh <game folder>
```

`check/rules` tries the rules and runs in CI. `check/game` runs the plugin on the game's own code outside the game and needs
Mono.
