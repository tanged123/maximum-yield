# Planes made from others

The looks of three aircraft that [Plane Variants](../../plane-variants) makes from others. Without that plugin nothing here does anything.

| | What is different from the original | Code |
| --- | --- | --- |
| MiG-29K | a navy blue-grey paint; its shapes are the MiG-29SMT's | `SeaFulcrumLook.cs` |
| P-220M | a naval grey paint, a sea radar and a camera under the belly, sonobuoy tubes, feelers, and a submarine detector on the tail | `SubHunterLook.cs` |
| F-4J | a shorter, rounder nose without the cannon's bulge, and the navy's grey and white | [`../f4j`](../f4j) |

## How it works

- **Paint**: a variant lists one livery, which points to the original's asset. `core/OwnPaint.cs` gives it a copy of that asset, so the
  original keeps its own. The F-4E's mod paints its aircraft itself, so there the picture is swapped while it does.
- **Shapes**: `core/Extras.cs` hangs them on the game's parts, and they come off with those. The grey ones wear the aircraft's skin.
- **Nose**: `Nose.cs` bends the F-4E's own meshes in memory, also the torn ones that show after a hit. The radome stays shut on the ground,
  because its hinge doesn't fit the shorter nose.

Each paint is loaded only once such an aircraft appears: about 5.6 MB of graphics memory for the MiG-29K and the F-4J each, and 22 MB for the P-220M.

`BepInEx/LogOutput.log` says `P-220M shapes: 13 on top of the P-220's` and `F-4J nose: bent from the F-4E's` for the first ones.

## Make the data files

The scripts need Python with numpy, scipy, numba and Pillow. They read the originals' models and sheets from the folder in `VARIANTS_WORK`;
each script's first lines say which. Those and the finished files hold other authors' work, so they are not in this repository.

```
python3 model/mig29k.py <data folder>/mig29k
python3 model/f4j.py <data folder>/f4j
python3 model/p220m.py <data folder>/p220m
```
