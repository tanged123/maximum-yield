# Su-25 Frogfoot

A new skin, a rounder hull, a landing gear that folds properly, an aircraft that breaks apart where it is hit and a whole cockpit, for
the Su-25 Frogfoot. The mod's own files stay as their
author made them.

- **Skin**: panel lines, rivets, wear and gloss in relief at 4096 x 4096, with the mod's own camouflage, number and stars redrawn
  cleanly. In the mod, everything you see wears one plain material without relief, and liveries and damage marks only reach
  parts that are hidden. Here they show.
- **Shapes**: rounder hull, engines and intakes, and the ladder's three covers closed.
- **Landing gear**: new bays, round wheels with hubs and brakes, and a main leg with a real ram, brace and jack. Everything moves
  on one clock without jumps, and nothing goes through the hull, the bays or the doors on the way.
- **Breaking apart**: nose, cockpit, three hull sections, tail, fin, tailplanes, engines and three sections of each wing come off
  with the game's own parts, along torn edges, with bulkheads and broken beams inside. In the mod only flaps, rudders and
  small fittings did; a shot-off wing stayed in place. How much the aircraft takes, and how it flies damaged, is the game's and the
  mod's as before.
- **Cockpit**: from the pilot's seat the mod has no floor and no side walls, so you look at the ground through it. Now they are there,
  with switch panels on the consoles, pedals, cables along the walls, a stick and throttles that move with yours, and worn paint. The
  mod's instruments, seat and sight stay. The switches are only for the eye.

The layout of the skin sheet is the mod's, so every livery made for the Su-25 fits, and shows with our relief and gloss.

## Su-39

The Su-39 that [Plane Variants](../../plane-variants) makes from this aircraft gets all of the above, and the shapes that set it apart: a
humped spine, a blunt nose with the sight's window, the radar pod and the jammer's fairing (`Hunter.cs`). They hang on the game's parts below
them and come off with those. Its own paint is grey. The Su-25's liveries fit it, because the new shapes borrow their places on the sheet
from the hull below. The grey paint takes about 22 MB of graphics memory, and is loaded only once a Su-39 appears.

`BepInEx/LogOutput.log` says `Su-39's shapes` for the first one.

## How it works

When a Su-25 appears, the plugin gives the mod's visible parts the game's own aircraft material and tells the game's parts about
them, so that liveries and damage reach them. It changes the picture of the mod's own livery, `Su25Camouflage`, and leaves all
others alone. The pictures take about 57 MB of graphics memory.

Pictures and shapes are unpacked in the background, and made ready while the first mission loads (`../../shared/MissionLoading.cs`), so the
first Su-25 doesn't hold up the game. A Su-25 that appears earlier, in the hangar
for example, makes them ready itself.

That material is a copy of another aircraft's, so every picture drawn for that aircraft's layout is replaced, its baked shading
(`_AO`) with plain white. Left in place, it blackens the skin wherever the sun doesn't reach.

New shapes go into the mod's own parts, by name. The mod's landing gear is hidden and ours drawn in its place. It reads the state,
wheel spin and spring travel from the game's landing gear, so how the aircraft rolls and lands stays the same. The legs' arms turn
until each wheel has come up by as much as the aircraft has come down, so the tyres stand on the ground with any load.

The mod hangs all it shows on the middle of the aircraft. `Breakup.cs` hangs each shape on the game's part it belongs to, so it moves,
flexes and falls with that part, and swaps the hull, wings, engines and fin for the pieces that `model/cut.py` cut. Cuts lie where the
mod's own hit boxes end. Both sides of a cut have the same jagged line and the same shading, so a whole aircraft looks as before. The
insides are switched off until a part next to them comes off. The landing gear goes with the part that carries it.

`BepInEx/LogOutput.log` says `Su-25 shapes`, `Su-25 landing gear`, `Su-25 breakup` and `Su-25 skin` for the first Su-25. If a
new version of the mod or the game doesn't fit, a warning says which part stopped, and the mod's own look stays.

The game hides the outside of an aircraft while someone looks from its seat, and the mod lists its cockpit's tub as outside. `Cabin.cs`
adds a second one to what is seen from inside, and hides the mod's bare panel and frames, which ours contains. The game already
turns a stick and a throttle here that have no shape in this mod. Ours hang on them, moved to where they belong, and the throttles go
further than the 3 degrees they had. This takes about 8 MB of graphics memory.

`BepInEx/LogOutput.log` then says `Su-25 cockpit: 4 shapes in place of 4`.

## Make the files again

The shapes and pictures come from the mod's own model, so they are not in this repository. The scripts in `model/` need Python with `numpy`, `scipy`, `numba`, `scikit-image`, `Pillow`,
`UnityPy`, `etcpak`, `shapely`, `mapbox_earcut` and `bpy`, and a folder for their working files:

```
export SU25_WORK=<work folder>
python3 -I extract.py <the mod's .nobp> $SU25_WORK
python3 posmap.py                      # where on the aircraft each point of the sheet lies
python3 skin.py                        # colour, relief and gloss
python3 gearsheet.py                   # the landing gear's sheet: shade and edges
python3 gearpaint.py                   # and its paint
python3 hit.py                         # prints whatever touches: nothing while the gear folds, nor on the ground until 17 cm
python3 export.py <data folder>/su25   # or some of them: add shapes,gear
python3 cut.py <data folder>/su25      # the hull in pieces, and the picture of torn metal; needs only extract.py before it
python3 cabin_bake.py <data folder>/su25   # the cockpit; needs only extract.py before it
python3 hunter.py <data folder>/su25       # the Su-39's shapes
python3 hunter_paint.py <data folder>/su25 # and its grey paint; needs skin.py before it
```

`render.py 0 q,nose,gearL look` draws the aircraft from a few sides to judge it without the game. Like the game it
shows a face only from its lit side, and `SHADE=1` takes the sun away; judge every new look in both. `newgear.py` holds the landing
gear's movement, `GearPose.cs` the same for the game: change both. `cabin.py` holds the cockpit's equipment, `cabin_paint.py` its switch
panels, both from the kit in `../../shared/model`; the places where stick and throttles turn are in `Cabin.cs` too, and `cabin_bake.py` prints them.

## Credit and licence

The Su-25 is by [Braianvladzgrid](https://github.com/Braianvladzgrid/su25-frogfoot-nuclear-option), from the
[FGMEMBERS Su-25](https://github.com/FGMEMBERS/Su-25) for FlightGear, under GPL-3.0. The shapes and pictures here are made from it, so
they are under GPL-3.0 as well.
