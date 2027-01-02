# Planes made from others

The looks of nine aircraft that [Plane Variants](../../plane-variants) makes from others. Without that plugin nothing here does anything.

| | What is different from the original | Code |
| --- | --- | --- |
| MiG-29K | a navy blue-grey paint; its shapes are the MiG-29SMT's | `SeaFulcrumLook.cs` |
| P-220M | a naval grey paint, a sea radar and a camera under the belly, sonobuoy tubes, feelers, and a submarine detector on the tail | `SubHunterLook.cs` |
| F-4J | a shorter, rounder nose without the cannon's bulge, and the navy's grey and white | [`../f4j`](../f4j) |
| Su-57M | flat nozzles with toothed edges, and a dark grey paint | `FlatNozzleLook.cs` |
| B-1R | flat nozzles, and a dark grey paint | `FlatNozzleLook.cs` |
| Su-34MP | a two-tone grey paint, a jammer under the belly and aerials on the back | `JammerLook.cs` |
| AC-48 | three guns with their mounts in the left side, two camera balls, and a dark grey paint | `GunshipLook.cs` |
| F-35B | a raised back with the lift fan's doors, a nozzle that turns down, and a dark grey paint | `JumpJetLook.cs` |
| J-20S | a longer canopy for two seats and a higher back, in the J-20A's paint | `TwinSeatLook.cs` |

## How it works

- **Paint**: a variant lists one livery, which points to the original's asset. `core/OwnPaint.cs` gives it a copy of that asset, so the
  original keeps its own. The F-4E's mod paints its aircraft itself, so there the picture is swapped while it does.
  The Su-57's and the B-1B's mods paint theirs too: ours goes on right after, on the same surfaces. The Su-34's mod asks for its
  picture by number, and ours has a number of its own.
- **Shapes**: `core/Extras.cs` hangs them on the game's parts, and they come off with those. The grey ones wear the aircraft's skin.
  The flat nozzles hang on the round ones, which are no longer drawn, so they turn and come off as those do.
- **Nose**: `Nose.cs` bends the F-4E's own meshes in memory, also the torn ones that show after a hit. The radome stays shut on the ground,
  because its hinge doesn't fit the shorter nose.
- **Canopy**: `TwinSeatLook.cs` swaps 46 of the J-20A's meshes for stretched ones, all or none. They keep their names and number of
  triangles, which the J-20A's mod compares with a list.

Each paint is loaded only once such an aircraft appears: about 5.6 MB of graphics memory for the MiG-29K, the F-4J, the Su-57M and the B-1R each,
and 22 MB for the P-220M and the Su-34MP each.

`BepInEx/LogOutput.log` says `P-220M shapes: 13 on top of the P-220's` and `F-4J nose: bent from the F-4E's` for the first ones.

## Make the data files

The scripts need Python with numpy, scipy, numba and Pillow. They read the originals' models and sheets from the folder in `VARIANTS_WORK`;
each script's first lines say which. Those and the finished files hold other authors' work, so they are not in this repository.

```
python3 model/mig29k.py <data folder>/mig29k
python3 model/f4j.py <data folder>/f4j
python3 model/p220m.py <data folder>/p220m
python3 model/su57m.py <data folder>/su57m
python3 model/b1r.py <data folder>/b1r
python3 model/su34mp.py <data folder>/su34mp
python3 model/ac48.py <data folder>/ac48
python3 model/f35b.py <data folder>/f35b
python3 model/j20s.py <data folder>/j20s
```
