# FR-88 Peregrine

A tailless superplane for rank 7, built from the [FR-80 Huntsman](https://github.com/oxygenwalrus/FR-80-Huntsman) by Nomad. Once
Blueprinter has loaded the Huntsman, the plugin copies it in memory and changes the copy. The Huntsman itself stays as it was, and it
has to be installed: its cockpit, landing gear, bays, engine effects and flight controls are what the FR-88 flies with.

| | FR-88 | FR-80 | The other superplanes |
| --- | --- | --- | --- |
| Price, rank | 450M, rank 7 | 295M, rank 6 | 425M to 475M, rank 7 |
| Top speed | 2,400 km/h, 3,600 for 20 seconds | 2,250 km/h | 2,120 to 2,950 km/h |
| G limit | 7.5 | 9 | 7.8 to 19.5 |
| Radar signature | 0.001 | 0.0009 | 0.001 |

So it is the best at getting in and out, average in weapons and the worst in a turning fight.

- **Scramjets:** above 8 km and 1,800 km/h, full throttle closes the exhausts to a slot and lights them. They burn for about 20 seconds
  and need 90 to cool. Weapons stay locked from then until it is slower than 2,900 km/h, it hardly turns, and infrared missiles see it
  from much further away. There is no key or message for it: the exhaust's tiles glow until the scramjets are ready again.
  For an intro, `Scramjet.Show(seconds)` lights them at any height and speed. They push as usual, but need no time to cool afterwards.
- **Swing wings:** from 1,000 km/h on the wings turn back with the speed, up to 21 degrees at 1,800 km/h and always during a burst. They
  turn about the shoulder and slide into the hull, under plates that are always there (span 22 m to 16 m). First the flaps and slats come
  to rest, then the wing turns. That is only for the eye: parts, colliders, lift and the AI's flying stay as they are. Our own skin is drawn on the wings all
  the time, so nothing is swapped when they move; a wing that has lost a part shows the Huntsman's own again.
- **Control surfaces:** the wing tips stand still, unlike the Huntsman's. The elevons steer, and two flaps on each leading edge move with
  them. How it flies is unchanged: the lift of the tips still turns with the controls, only nothing drawn hangs on it.
- **Closed cockpit:** the canopy is part of the hull, with a few sensors. From the seat the outside is on 42 screens around the
  Huntsman's own cockpit. Those are drawn as the seams between them, so there is no second camera to cost frame rate.
- **Shoulder lasers:** two that fire forward and reach aircraft up to about 2 km well, and less and less up to 8 km. They take the
  place of the Huntsman's belly laser, which shot down missiles.
- **Micromissiles:** 32 heat seekers under doors on the engines, for up to 5 km. At most four fly at the same target at a time.
- **Bays:** the Huntsman's, with the game's own weapons and its ordinary ones. Pylons, all nuclear weapons, the Huntsman's
  Maul-P and Helios and the towed decoy are left out.
- **Liveries:** Prototype White, Archer (night green, for the ace squadron of that name), Black Arrow, Winter Splinter and Midnight
  Gold. A paint's pictures (28 MB of graphics memory) load when an aircraft first wears it.
- **Shape:** larger outer wings (22 m, folding like the Huntsman's), wider inlets and exhausts, our own heat tiles, new paint.

It has no hotkeys, menus or messages of its own.

## Credit

The Huntsman's model and paint are by Nomad, under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), its code under the MIT
licence. Changed here: inlets and exhausts are enlarged, the hull is repainted over the author's shading, parts are added, and stations,
weapons and numbers differ. None of the author's files are in this folder. `hull.bin`, which you make from your own copy, holds the
repainted skin, and `wings.bin` the author's wings, cut where ours turn.

## The model

`model/parts.npz` holds our own shapes, right half, in the aircraft's axes (x right, y up, z ahead), and `model/plan.png` the paint as
seen from above. The scripts need numpy, scipy, numba, Pillow, etcpak, UnityPy and,
for `wings.py`, bpy:

```
cd model
python3 hull.py <Nuclear Option>/<...>/NukeOps_Huntsmen.nobp <an empty folder>
for step in paint tiles flame icon; do python3 $step.py <that folder>; done
python3 liveries.py <that folder> <Archer's emblem, a PNG>
python3 export.py <that folder> ../data
python3 wings.py <that folder> ../data
```

| File, next to `Peregrine.dll` | What it holds |
| --- | --- |
| `shapes.bin` | Our shapes (48,000 triangles), the flaps' movement, the doors, the missiles' places and the flame's sheets |
| `hull.bin`, `parts.bin`, `gloss.bin` | The paint of the Huntsman's hull and of our shapes, and how smooth those are |
| `liveries/*_hull.bin`, `liveries/*_parts.bin` | The same two pictures for each other livery. The hulls are made over the author's shading, so they aren't in this folder either |
| `wings.bin` | The wings and how they change at 16 stages, 24 MB unpacked. Partly made from the Huntsman's wings, so like `hull.bin` it isn't in this folder |
| `tiles.bin`, `tiles_glow.bin`, `tiles_relief.bin` | The exhaust's heat tiles |
| `flame.bin`, `icon.bin` | The scramjets' flame, and the mark on the map |

## If something is wrong

The log (`BepInEx/LogOutput.log`) has lines from `FR-88 Peregrine` at start-up. `FR-88 Peregrine built in N ms` means that it worked. Any
other line says what is missing, for example after an update of the Huntsman; the aircraft is then left out, and the rest of the game goes
on as before.

## Files

| File | What it does |
| --- | --- |
| `Plugin.cs`, `Superplane.cs` | Copies the Huntsman, gives the copy its name and numbers, and enters it in the game's list |
| `Shapes.cs`, `Meshes.cs` | Read the unpacked files (`../shared/PackedFile.cs`) and build the shapes |
| `Airframe.cs`, `Warp.cs`, `Paint.cs` | Enlarges inlets and exhausts, adds our shapes to the parts beneath them, and paints |
| `Liveries.cs`, `Outfit.cs` | The liveries, and putting one on an aircraft. The game takes an aircraft near the camera apart, so its surfaces are listed while it is built |
| `Exhaust.cs`, `FlameSheets.cs` | The exhausts' flaps, tiles and flame |
| `WingShapes.cs`, `WingRules.cs`, `SwingWing.cs` | The sweeping wings: their shapes, their timing, and what is drawn meanwhile |
| `Steering.cs` | Which parts of the wings are seen to steer |
| `Handling.cs`, `Scramjet.cs`, `ScramRules.cs` | Speed and G limit, and the scramjets |
| `Stores.cs`, `Lasers.cs` | Stations, loadouts and the shoulder lasers |
| `Micromissiles.cs`, `MicroLoad.cs`, `MicroRack.cs`, `MicroBay.cs`, `SalvoRules.cs` | The micromissile, its launchers and doors, and four at most for each target |
| `WeaponLimits.cs` | Keeps weapons locked during and after a burst |
| `Hangars.cs` | Offers it wherever the Huntsman is offered |

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
dotnet run --project check
```

`check` tests everything that needs neither the game nor Unity: the reader, the enlarged shapes, the scramjets, the wings' timing, the salvos
and the flame. With `shapes.bin`, `wings.bin` and the folder `liveries` as arguments it checks those files too.
