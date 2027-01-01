# FQ-20AN

Nobody sits in the FQ-20AN, but it has the canopy, the seat and the glass of the FS-20 that it is made from. This closes its nose with one
smooth piece of hull. The mod's own files stay as their author made them, and the FQ-20A keeps its canopy.

- **Shape**: canopy, glass, seat and the black tub behind them are gone. The new piece meets the hull at the joint of the old canopy frame, with the
  slope that the hull has there, and is up to 34 cm lower than the canopy. The shape for far away is lowered with it.
- **Paint**: made for whatever livery the aircraft wears, also for liveries from the Workshop. The camouflage at the joint runs on across the nose.
- **Details**: a few faint seams with toothed ends, five flush hatches, no rivets and no lettering.
- **From the operator's seat** the instruments and the sill around them stay, without glass in front of them. The nose is only for the outside.
- The canopy of a parked FQ-20AN no longer opens, because there is none.

How it flies, what it weighs, its radar size and what it takes to shoot it down don't change.

## How it works

Every FQ-20AN is a copy of one template, which `DroneNoseLook.cs` changes while the first mission loads. The new shape takes the place of
the canopy frame, because all of the game's lists already have it: what wears the livery, what gets scorched, what is hidden from the seat.
Parts that should be gone keep their place on those lists and only lose their shape. Everything is looked up and measured before anything is changed, so
another version of the mod or the game keeps its canopy, and the log says why.

The shapes in the game aren't the files' own. The mod cuts every shape of the fuselage along its new bay doors (`Fs20SkinSurgery.Cut`), so the canopy
frame has 3140 points instead of 868 and the far-away shape 296 instead of 106, in the same form. So nothing here may count points or look for
one at a known place: the frame is known by the space it fills, and whatever stands above the nose comes down.

A livery has no paint for the nose, since there is glass. When the game puts one on, `NoseSheet.cs` takes its colours at 222 places along
the joint, sorts them into fields, and lets each field run on until it meets the next. Seams and hatches come on top. That takes about 60 ms in the
background; the last paint shows until then. Each aircraft has its own picture of 1024 x 1024, 5.6 MB of graphics memory. Relief and gloss take 1.4 MB each, once.

The material's name must not contain `SmallFighter1_skin`. The mod cleans stencils out of every material named like that, with the layout of the game's sheet.

`BepInEx/LogOutput.log` says `FQ-20AN nose: closed, ... pieces of canopy and seat gone` when the first mission after the start has loaded.

## Make the files again

The joint and the hull's slope come from the game's own FS-20, so the files are not in this repository. `model/export.py` needs Python with `numpy`, `scipy`,
`opencv-python-headless`, `Pillow`, `etcpak` and `bpy`, and the FS-20 read out of the game's resources as a pickle (`van.pkl`): `P` has the parts of each
aircraft with their places, `G` the meshes.

```
python3 model/export.py <van.pkl> <data folder>/fq20an
```

- `surface.py`: the shape. The line of the back is `SPINE`.
- `sheet.py`: seams, hatches, relief, gloss, and where the livery's colours are taken from.

`nose.bin` holds the shape and what `NoseSheet.cs` paints with. `relief.bin` and `gloss.bin` are pictures as
`../../shared/PackedPicture.cs` reads them.
