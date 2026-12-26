# Su-25 Fixes

A new skin, a rounder hull and a landing gear that folds properly for the Su-25 Frogfoot. The mod's own files stay as their
author made them.

- **Skin**: panel lines, rivets, wear and gloss in relief at 4096 x 4096, with the mod's own camouflage, number and stars redrawn
  cleanly. In the mod, everything you see wears one plain material without relief, and liveries and damage marks only reach
  parts that are hidden. Here they show.
- **Shapes**: rounder hull, engines and intakes, and the ladder's three covers closed.
- **Landing gear**: new bays, round wheels with hubs and brakes, and a main leg with a real ram, brace and jack. Everything moves
  on one clock without jumps, and nothing goes through the hull, the bays or the doors on the way.

The layout of the skin sheet is the mod's, so every livery made for the Su-25 fits, and shows with our relief and gloss.

## How it works

When a Su-25 appears, the plugin gives the mod's visible parts the game's own aircraft material and tells the game's parts about
them, so that liveries and damage reach them. It changes the picture of the mod's own livery, `Su25Camouflage`, and leaves all
others alone. The pictures are unpacked in the background and handed to the graphics card one a frame. They take about 57 MB of
graphics memory, and only once a Su-25 has appeared.

That material is a copy of another aircraft's, so every picture drawn for that aircraft's layout is replaced, its baked shading
(`_AO`) with plain white. Left in place, it blackens the skin wherever the sun doesn't reach.

New shapes go into the mod's own parts, by name. The mod's landing gear is hidden and ours drawn in its place. It reads the state,
wheel spin and spring travel from the game's landing gear, so how the aircraft rolls and lands stays the same. The legs' arms turn
until each wheel has come up by as much as the aircraft has come down, so the tyres stand on the ground with any load.

`BepInEx/LogOutput.log` says `Su-25 shapes`, `Su-25 landing gear` and `Su-25 skin` for the first Su-25. If a new version of the
mod or the game doesn't fit, a warning says which part stopped, and the mod's own look stays.

A wing that is shot off still shows on the aircraft, as in the mod.

## Settings

In `BepInEx/config/tanged123.su25fixes.cfg`, `New skin`, `New shapes` and `New landing gear` switch each part off. They take effect
at the next start.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
check/run.sh <game folder>
```

`check/run.sh` runs the plugin outside the game. It checks the packed files, that every shape is whole, that the landing gear
moves as in `poses.bin` (the movement that `model/hit.py` found free of collisions) and never jumps, that the
tyres face outwards and stand on the ground with any load, that no other aircraft's shading is left on the skin, and that only the
mod's own livery changes. It needs Mono.

## Make the files again

The shapes and pictures come from the mod's own model, so they are not in this repository. The scripts in `model/` write them into
`data/`, where the build looks for them (`-p:DataDir=<folder>/` names another place). They need Python with `numpy`, `scipy`, `numba`, `scikit-image`, `Pillow`,
`UnityPy`, `etcpak` and `bpy`, and a folder for their working files:

```
export SU25_WORK=<work folder>
python3 -I extract.py <the mod's .nobp> $SU25_WORK
python3 posmap.py                      # where on the aircraft each point of the sheet lies
python3 skin.py                        # colour, relief and gloss
python3 gearsheet.py                   # the landing gear's sheet: shade and edges
python3 gearpaint.py                   # and its paint
python3 hit.py                         # prints whatever touches: nothing while the gear folds, nor on the ground until 17 cm
python3 export.py ../data              # or some of them: export.py ../data shapes,gear
```

`render.py 0 q,nose,gearL look` draws the aircraft from a few sides to judge it without the game. Like the game it
shows a face only from its lit side, and `SHADE=1` takes the sun away; judge every new look in both. `newgear.py` holds the landing
gear's movement, `GearPose.cs` the same for the game: change both, and `check/run.sh` compares them.

## Credit and licence

The Su-25 is by [Braianvladzgrid](https://github.com/Braianvladzgrid/su25-frogfoot-nuclear-option), from the
[FGMEMBERS Su-25](https://github.com/FGMEMBERS/Su-25) for FlightGear, under GPL-3.0. The shapes and pictures here are made from it, so
they are under GPL-3.0 as well.
