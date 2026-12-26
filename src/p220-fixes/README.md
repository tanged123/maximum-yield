# P220 Fixes

New paint and finer shapes for the P220 Primrose. The mod's own files stay as their author made them.

- **Paint**: a new picture for each of the mod's four liveries, at 4096 x 4096 instead of 2048 x 2048. Lines run on across
  doors, wing roots and engines, because the paint is drawn in metres on the aircraft and not on the flat sheet.
- **Surface**: panel lines, rivets, doors and wear in relief, with gloss to match, under all four liveries.
- **Wheels**: round tyres and real hubs. The mod's tyres have twelve corners.
- **Engines**: truly round cowls and lips, a new fan and spinner, soft waves at the nozzle, and a core that sticks out behind it.
- **Landing gear legs**: castings, torque links, brakes, braces and lines. The nose leg's lamps keep the mod's glass.
- **Wheel wells**: each main leg carries a panel that closes its slot in the paint around it, and the wells are as round and as small as
  the wheels, with a rubber seal. The main wheels stay bare, as on the real aircraft.
- **Radar and tail**: round ends on the radar's housing, and closed tail tips where the mod has a flat black cut.

| Livery in the hangar | New look |
| --- | --- |
| P-LINK Demonstrator | Pearl over navy, with a primrose yellow line that runs up the fin |
| Primeva Link Service | White, with a banded teal tail |
| PALA Air Force Grey | Two greys with a wavy edge, a dark nose and low-visibility markings |
| Primevan Royal Family | Ivory over burgundy, with gold lines and a crest |

## How it works

When the game puts a livery on an aircraft, the plugin changes the picture in the livery itself, so that parts painted later,
such as weapons in the aircraft's colours, match. A picture is unpacked in the background when an aircraft first wears it,
and handed to the graphics card one a frame. The mod's paint shows until then. A picture that no aircraft has worn takes no
graphics memory.

In flight the game detaches parts from the aircraft, so the plugin also looks through the game's own list of parts.

The far-away model has a plain material of its own and shows no livery. That is the same as in the mod.

The new shapes go into the mod's own parts, by name, so how these turn, retract and break off stays the same. A part whose
number of materials differs from ours is left alone. The radar is a load like a weapon, so it gets its shape when the game has
hung it on the aircraft. Only the wheel wells' seals are parts of their own, hung under the belly.

`BepInEx/LogOutput.log` says `P220 paint: on ... surfaces` and `P220 shapes: ... parts changed` for the first P220. If a new
version of the mod or the game doesn't fit, a warning says which part stopped, and the mod's own look stays.

## Settings

In `BepInEx/config/tanged123.p220fixes.cfg`, `New paint`, `New wheels` and `New shapes` switch each part off. They take effect at the next
start. The hubs are painted on the new sheets, so without the new paint they are plain.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
check/run.sh <game folder>
```

`check/run.sh` runs the plugin on the game's real livery code outside the game, as the hangar's preview and as an aircraft in
flight with a wing detached. It also swaps shapes on stand-ins for the mod's parts, and checks that every face of our models
looks to its lit side. It needs Mono.

## Make the paint and shapes again

They come from the mod's own model, so they are not in this repository. The scripts in `model/` write them into `data/`, where the build
looks for them (`-p:DataDir=<folder>/` names another place). They need Python with `numpy`, `scipy`, `numba`, `Pillow`, `UnityPy`, `etcpak` and
`bpy`, and a folder for their working files:

```
export P220_WORK=<work folder>
python3 extract.py <game folder>/BepInEx/plugins/P220Primrose/P220Primrose.dll
python3 raster.py                      # where on the aircraft each point of the sheet lies
python3 liveries.py prep               # then the same with: maps, plink, civil, pala, royal
python3 shapes.py                      # lists the new shapes, to see that they still fit the mod's parts
python3 export.py ../data              # or one of them: export.py ../data plink
```

`render.py` draws the aircraft from a few sides to judge a livery without the game. With `up` at the end it folds the landing gear away,
with `up=.5` halfway. `liveries.py` holds the four designs, `wheels.py`, `shapes.py` and `gear_covers.py` the models. Painted surfaces
are the mod's own faces cut finer, so each point keeps its spot on the paint sheet. The gear covers take theirs from the paint beside them.
