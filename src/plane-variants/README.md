# Plane Variants

Adds more versions of aircraft that are already in the pack. Each is a copy of an installed aircraft, made in memory at every start and
changed there. No file of the original's author is changed or included, and without the original its versions are left out.

| | Made from | Needs |
| --- | --- | --- |
| **Su-39 Frogfoot** (`MY_Su39`) | Su-25 Frogfoot | the Su-25, and [Looks](../looks) for its shapes and paint |

## Su-39 Frogfoot

The Su-25's tank hunter, also known as the Su-25TM.

| | Su-39 |
| --- | --- |
| Radar | 35 km, 60 degrees to each side, in a pod under the belly; the Su-25 has none |
| Sight | finds ground units up to 14 km away |
| Jammer | in the tail, strength 12 |
| Flares | 192 |
| Thrust | 10% more than the Su-25 |
| Weight | 900 kg more than the Su-25, and up to 21,500 kg with weapons |
| Weapons | the Su-25's, and packs of Vikhr, Kh-25ML, Kh-29T, Kh-31P, Kh-35U and Kh-58UShK |

It has the Su-25's cannon, armour and flight controls. The missiles come from the Ka-50 and the Eroge Weapon Pack; without those mods
it has the Su-25's weapons. Its Vikhr packs are the Ka-50's, with six tubes each. Liveries for the Su-25 fit it too.

Price, rank and the weapons it may select are in [`units/aircraft.toml`](../../units/aircraft.toml), like those of every aircraft. It hasn't
been flown in the game yet.

## Settings

`BepInEx/config/tanged123.planevariants.cfg` has a switch for each aircraft. Everyone in a game needs the same ones.

## Log

- `Su-39 Frogfoot made from the Su-25 Frogfoot: ... kg empty` at the start.
- `No Su-39 Frogfoot: ...` if it couldn't be made, with the reason.
- `The Su-39 Frogfoot lacks some weapons` if its pylons are different from what this expects.

## Add another one

1. Derive a class from `Variant` in a folder of its own, and add it to the list in `Plugin.cs`. `Roster` copies, lists and offers it.
2. Write its record in [`units/aircraft.toml`](../../units/README.md), with the original's `family`.
3. Give it its looks in [Looks](../looks), and its changes a section in `check/Check.cs`.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
check/run.sh <game folder>
```

`check/run.sh` makes each version's changes on a stand-in of its original, with the game's own classes, outside the game. It needs Mono.
