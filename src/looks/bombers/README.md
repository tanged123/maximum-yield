# MRB-100 Centurion, SB-150 Praetor, B-1B Lancer and PB-22 Trident

New liveries and finer shapes for the MRB-100 Centurion, the SB-150 Praetor and the B-1B Lancer, and sharper liveries for the PB-22 Trident. The mods' own files stay as their
authors made them.

- **Paint**: a new picture for each livery on each aircraft. Lines and camouflage run on across doors, wing
  sections and engines, because the paint is drawn in metres on the aircraft and not on the flat sheet.
- **Surface**: relief and gloss to match. The Centurion and Praetor are designs of the 2080s: large panels with thin, faint lines, a few hatches, light wear
  and no rivets, not even the mods' own. The B-1B is an older aircraft and has rivets and closer panels.
- **Fittings** (Centurion and Praetor): chin sensor turrets, missile warning eyes, flare dispensers, soft teeth on
  the engines' rear edges and vanes on the engine cowls.
- **Rounder B-1B**: engines, nozzles, wheels, gear legs and hull follow curves where the mod has flat faces. The bay lining that
  stuck out of its back as a black wedge lies below the skin.
- **Praetor's nose gear leg**: the mod gives it the hull's paint sheet by mistake, so it shows random bits of panel. It gets the gear's.

| Livery in the hangar | New look |
| --- | --- |
| BDF matte grey | Two greys with a wavy edge, a pale belly and a dark nose |
| BDF forest green | Two greens and a dark grey, all round |
| PALA matte black | Hard-edged dark splinters with dull red markings |
| PALA desert camo | Sand, tan and brown over a pale belly |
| Maritime Blue (with Livery Pack) | Two sea blues over a pale belly |
| Arctic Splinter (with Livery Pack) | White, ice grey and slate, hard-edged |

| B-1B livery | New look |
| --- | --- |
| Dyess Gunship Gray | Gunship grey with touched-up patches |
| Dark Strategic Camo | Dark grey, olive drab and slate with soft edges |
| SAC Euro One Woodland | Two greens and a dark grey, all round |
| Prototype Anti-Flash White | White with a black panel ahead of the windscreen and a blue fin band |

The B-1B's sheets are 4096 pixels instead of 1024. Its unit badges stay the mod's; the tail code, serial, stars and rescue
arrows are drawn again.

The PB-22's nine liveries keep the mod's colours, emblems and lettering. Its sheets are 4096 pixels instead of 2048: the mod's own panel
lines and hatches are thin and sharp and lie in relief, with rivets, frames, small stencils and light wear. Its shapes are the mod's.

## How it works

When the game puts a livery on an aircraft, the plugin changes the picture in the livery itself, so that parts painted later,
such as weapons in the aircraft's colours, match. A picture is unpacked in the background when an aircraft first wears it, and
handed to the graphics card one a frame (`../../shared/PackedPicture.cs`). The mod's paint shows until then. The unpacked bytes go
straight into the texture's own memory: 22 MB in ordinary arrays made the runtime clean up, which stopped the game for 100 ms. A picture that no aircraft has worn takes no memory.
Each takes 22 MB on the graphics card: a Centurion or B-1B needs three of them, and a Praetor four.

The Praetor borrows the Centurion's nozzles, gear legs and flap fairings, and keeps a list of which Centurion livery goes with
each of its own. It looks entries up by picture, so the plugin changes the pictures in that list too, and adds entries for the two liveries from Livery Pack (`Borrowed.cs`).

The fittings are joined to the mod's own parts while the first mission loads (`../../shared/MissionLoading.cs`), or when the first aircraft
of a kind appears, if that is earlier. Only our own points are in the
file. How a part moves, breaks off and is painted stays the mod's. The sections of the wing that slide in and out get none, and
neither do doors. A part whose number of points differs from the version the fittings were made for (Centurion 0.5.4,
Praetor 0.1.2) is left alone.

Both sides of the Praetor's hull wear the same piece of the paint sheet, so a name painted there reads backwards on the right.
`model/moved.py` picks the faces under the air force's name on the right, near and far view, and gives them a copy of that paint on an
empty spot of the sheet, with the name turned round. The plugin moves the same faces when it joins the fittings. A Praetor livery
from anywhere else would show the plain colour of that spot there. After any change to the text, look at **both** sides of the aircraft.

The B-1B (`../jets`, `Lancer`) is built in code by its mod, with its own meshes and liveries. The plugin follows two of the mod's
methods: after `B1BModel.Load` it exchanges the 97 parts it has better meshes for, before any aircraft is built from them, and after
`B1BLiveries.CreatePalette` it puts our pictures on the material that every B-1B in that livery shares. Before `FleetSeams.Builder.Skin` it hands over the
points of the mod's own part, because the mod picks the corners of the faces that close a break by their number. The points where faces
met stay where they were, so parts still close. Wings, flaps, slats and escape hatches keep the mod's shape, because a curve there would open
gaps beside them. Colliders are untouched. Made for version 1.1.6.

`BepInEx/LogOutput.log` says `Centurion paint: on ... surfaces` and `Centurion shapes: 5 of 5 parts changed` for the first
Centurion, and the same with 11 parts for the first Praetor.
After the mod's `B1BCockpit.Bind`, `../jets/FlightDeck.cs` hangs switch panels, pedals and wall fittings on the mod's cockpit, for both pilots, and a grip
on each stick, which moves with it. The mod leaves those places blank. The switches are only for the eye. This takes about 8 MB of graphics memory.

For the B-1B it says `B-1B shapes: 97 parts changed` while the game loads, and `B-1B paint: livery ...` when one appears. `B-1B cockpit: 4 shapes added` comes with the first B-1B that the mod builds.
The B-1B's own mod then says `[FleetSeams] B1B_Lancer added ... breakaway faces`, not `retained original seams`. If a new version of a mod or the game doesn't fit, a warning says
what stopped, and the mod's own look stays.

## Make the files again

The scripts in `model/` need Python with `numpy`, `scipy`, `numba`, `Pillow`, `UnityPy`, `etcpak`, `opencv-python-headless` and `bpy`, and a folder for their
working files. The Centurion comes first, because the Praetor uses its parts.

```
export LOOKS_WORK=<work folder>
python3 extract.py <Centurion .nobp> $LOOKS_WORK/centurion
python3 extract.py <Praetor.dll> $LOOKS_WORK/praetor <Centurion .nobp>
python3 extract_trim.py <Centurion .nobp>
python3 raster.py centurion            # where on the aircraft each point of the sheet lies
python3 layers.py centurion            # what is paint, and the lines and roundels in it
python3 paint.py centurion maps gray green black desert navy arctic
python3 make_shapes.py centurion
python3 export.py <out> centurion_{gray,green,black,desert,navy,arctic,relief,gloss,shapes}
```

Then the same with `praetor`, with `python3 moved.py` before `paint.py`. `flatview.py` draws the paint straight from the right, left, top or
below, and `shot.py` draws the new look without the game and `render.py` the mod's own.

The B-1B's model and pictures lie inside its DLL. Unpack it with `ilspycmd -p` into `$LOOKS_WORK/src/b1b`, then:

```
python3 b1b_extract.py                 # meshes, joints and movements
python3 b1b_pictures.py                # the mod's sheets
python3 b1geo.py                       # the parts in place, wings forward
python3 smooth.py                      # the rounder parts
python3 raster.py b1b
python3 b1paint.py layers maps dyess dark euro white
python3 export.py <out> b1b_{dyess,dark,euro,white,relief,gloss,shapes}
python3 ../jets/model/lancer_cabin.py $LOOKS_WORK/b1b/acts.pkl <data folder>/b1b $LOOKS_WORK   # the cockpit; needs only b1b_extract.py before it, and bpy
```

The PB-22 is painted by the scripts of `../jets/model`, with `trident.py` for what is its own. The names are `grey`,
`maritime` and `lowlevel`, alone and with `_bdf` or `_pala` behind them:

```
python3 extract.py <PB22Trident.dll> $LOOKS_WORK/trident/src
../../jets/model/run.sh skin.py trident map art relief gloss <name>...
../../jets/model/run.sh export.py trident <out> relief gloss <name>...
```

`b1b_shot.py <degrees> <livery> <view>` draws it with the wings swept to any angle.
