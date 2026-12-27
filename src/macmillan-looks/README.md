# Macmillan Looks

Better looks for the Ace Combat jets of the Macmillan pack. The mods' own files stay as their authors made them.

**ADA-01B Adler**

- **Shapes**: two and a half times the triangles, 30,000 in all, so that the hull, intakes and wheels are round. Flaps, slats, ailerons, tails and
  the parts beside them keep the mod's shape, because a curve there would open gaps, and the mod works out from their size how they steer.
- **Paint**: the mod's four liveries at 4096 pixels instead of 2048, on a clean skin. The colours, camouflage and badges are the mod's.

**XFA-27 Scarface**

- **Paint**: the mod's ten liveries at 4096 pixels instead of 2048, on a clean skin with crisp camouflage edges. The colours, numbers and
  emblems are the mod's.
- **Shapes**: the mod's. The aircraft is angular by design.

Both are futuristic aircraft that should be hard to see on radar, so there are no rivets and no painted names. They aren't blank either, or they
would look like plastic: thin clear seams with a strip of lighter tape, flush hatches with pointed or toothed ends, panels that differ slightly in
tone, a few dark flat sensors, darker edges on wings and fins, and light streaks behind the seams.

## How it works

The Macmillan mods build their aircraft in code, all in the same way. The plugin changes the meshes right after a mod has read its model,
before any aircraft is made from it, and the pictures when the mod first mixes a livery. Nothing is done per aircraft or per frame.

- The parts keep their names, places and paint sheets, so damage, hit areas, landing gear and the cockpit work as before.
- The mod closes the gap where a part breaks off with faces that pick their corners by number. It gets the numbers of its own parts for that.
- The pictures are unpacked in the background. Until they are there, usually for less than a second, the aircraft shows the mod's.
- If one part of the Adler differs from the version these shapes were made for (2.0.58), the mod keeps all of its own shapes, with a warning in the log.
  After any other problem the mod's look stays too.

`BepInEx/LogOutput.log` says `ADA-01B Adler shapes: 103 parts changed`, `ADA-01B Adler paint: livery 1 of 4`
and `XFA-27 Scarface paint: livery 1 of 10`.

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

The Scarface goes the same way, without shapes: `archive.py xfa27`, `skin.py scarface map art`, then `relief`, `gloss` and the names under
`LIVERIES` in `model/scarface.py`.

The J-36 Yulong is painted here too, although the plugin in `src/looks` puts it on: `yulong.py <the mod's .nobp file>`, `skin.py yulong map art`, then `relief`,
`gloss`, `shade` and the names under `LIVERIES`. Relief and liveries are packed at 4096 pixels, gloss and shade at 2048. Its last four liveries belong to the Livery
Pack; their paint without lines comes first, as `src/night.png` and so on in the work folder.

To add an aircraft, write a file like `model/adler.py` and an entry in `Jet.cs`; without a `Model` there, only the paint changes.

`SMOOTH` in the file is for stealth and futuristic aircraft: no rivets and light wear, but tape along the seams, `SENSORS` and dark `EDGES`, which the
file lists in metres. A livery marked `plain` has crisp patches already, so its stains are evened out instead of drawn sharp. Older aircraft, such as the PB-22 in
[Bomber Looks](../bomber-looks/README.md), go without it and keep rivets, plates and wear. `LINES` says what happens to the mod's panel lines:

- `traced`: drawn again as clean strokes. For lines that are strong but blurred.
- `sharpened`: kept and made crisp. For a clean but faint drawing, of which tracing would lose the faintest lines.
- `laid`: left out, and drawn from lists in metres. For lines that are too many or too blurred.
