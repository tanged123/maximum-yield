# Rapid Dragon

The American way to launch cruise missiles from a cargo plane, beside Eroge Weapon Pack's Rapid Loong. A closed box of missiles
leaves by the ramp, hangs under a parachute with the open end down, and drops its missiles one after another. They unfold
their wings, start their engines and pull up.

| Aircraft | Boxes | JASSM-ER (land targets) | LRASM (ships) |
| --- | --- | --- | --- |
| C-75 Mercator | 5 of 9 missiles | 67.5M | 90M |
| MC-260 Chimera | 2 of 6 missiles | 18M | 24M |

The numbers of missiles are the real ones: a C-17 takes up to five boxes of nine, and a C-130 two of six. A box costs what its missiles
cost. Select targets and fire once: the missiles are shared out among them, and as many boxes leave as the targets need. Drop from
at least 1,500 m.

It needs two mods, whose files it doesn't touch. Without one of them it does nothing.

- **Eroge Weapon Pack** (made for 0.3.6.1) does the drop: sliding out, parachute, release, and the box's marker on the map.
- **B-52J Stratofortress** (made for 0.9.2) has the missiles.

The aircraft that get the boxes are those that already take Eroge's own AGM-158 pallets. The C-31F takes none of either.

## How it works

`DropSystem.cs` looks up the few parts of Eroge's code that are used. If one is missing, the plugin writes a warning and stops.
`Racks.cs` builds a rack for each missile and plane after Eroge has registered its own, and gives the falling boxes their names on the map.
The game would price a box as a single missile, so the plugin sets price, mass and name again whenever the game works them out.

The box is our own model, built from blocks when the game starts (`Crate.cs`). The missiles in it are the shapes that the B-52J
carries, taken from that mod in the running game.

The B-52J mod's files hold its weapons with the tail in front. The plugin turns the two missiles it uses round. If a later
version of the mod does that itself, nothing is turned. `Nose First` in `BepInEx/config/tanged123.rapiddragon.cfg` switches this off.

`BepInEx/LogOutput.log` lists the four racks with price and mass once they are in.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
check/run.sh <game folder>
model/run.sh <game folder> <folder>
```

`check/run.sh` hooks the plugin into the installed Eroge Weapon Pack outside the game. It checks that the boxes fit the bays and the missiles
the boxes, and that prices stay right. It can't show how a box looks or falls. `model/run.sh` writes the
model as `.obj` files. Both need Mono.
