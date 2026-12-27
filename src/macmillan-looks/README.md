# Macmillan Looks

Rounder shapes and sharper paint for the Ace Combat jets of the Macmillan pack. The mods' own files stay as their authors made them.

So far it covers one aircraft, the **ADA-01B Adler**:

- **Shapes**: two and a half times the triangles, 30,000 in all, so that the hull, intakes and wheels are round. Flaps, slats, ailerons, tails and
  the parts beside them keep the mod's shape, because a curve there would open gaps, and the mod works out from their size how they steer.
- **Paint**: the mod's four liveries at 4096 pixels instead of 2048. Its blurred panel lines are drawn again as clean ones, with depth, rivets,
  plates in slightly different tones, wear and small stencils. The colours, camouflage and badges are the mod's.

## How it works

The Macmillan mods build their aircraft in code, all in the same way. The plugin changes the meshes right after a mod has read its model,
before any aircraft is made from it, and the pictures when the mod first mixes a livery. Nothing is done per aircraft or per frame.

- The parts keep their names, places and paint sheets, so damage, hit areas, landing gear and the cockpit work as before.
- The mod closes the gap where a part breaks off with faces that pick their corners by number. It gets the numbers of its own parts for that.
- The pictures are unpacked in the background. Until they are there, usually for less than a second, the aircraft shows the mod's.
- If one part differs from the version these shapes were made for (2.0.58), the mod keeps all of its own shapes, with a warning in the log.
  After any other problem the mod's look stays too.

`BepInEx/LogOutput.log` says `ADA-01B Adler shapes: 103 parts changed` and `ADA-01B Adler paint: livery 1 of 4`.

The pictures take 22 MB of graphics memory each: relief, gloss, and one for each livery in use.

## Settings

`BepInEx/config/tanged123.macmillanlooks.cfg` has one switch per aircraft. It takes effect at the next start.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
check/run.sh <game folder> <folder of the .bin files> <folder of the Macmillan mods' DLLs>
```

The `.bin` files belong in a folder `data` beside the plugin's DLL. `check/run.sh` runs the plugin on the mods' real code outside the game. It
needs Mono.

## Make the shapes and the paint again

They come from the mod's own model, so they are not in this repository. The scripts in `model/` need Python with `numpy`, `scipy`, `numba`,
`scikit-image`, `Pillow`, `etcpak`, `texture2ddecoder` and `bpy`, and the resources of the mod's DLL as files in one folder:

```
export LOOKS_WORK=<a work folder outside the repository>
model/run.sh archive.py ada01 <folder with the resources>       # the mod's parts and pictures
model/run.sh skin.py adler map art                              # where each part lies on the sheet, and the mod's drawing
model/run.sh skin.py adler relief gloss gunmetal arctic woodland vanquish
model/run.sh export.py adler <folder of the .bin files>
```

To add an aircraft, write a file like `model/adler.py` and an entry in `Jet.cs`.
