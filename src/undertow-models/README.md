# Undertow Models

Makes the weapons and both aircraft of [Undertow](https://github.com/worldfish5212-design/Undertow) (`com.undertow.core`, MIT, checked with
0.11.1) look less flat. The mod's own files stay as they are.

- **Parachute** of the air-dropped torpedoes: a round canopy with folds, seams, a vent and cords, lit by the sun. Undertow
  draws a cone with an unlit material, so it looks like an evenly coloured disc from every side.
- **Sonobuoys**: a new body, float collar and drogue on the parts that Undertow moves, so they float and sink as before.
- **All 24 weapons**: Undertow's shapes with round shading, where each flat side used to show, and finer paint with panel seams,
  screws, wear and relief.
- **SH-52**: a round hull, nose, windscreen, engines and side pods in place of six-sided tubes, wings with a proper section, and
  new paint about three times as fine. Doors, wheels, windows and rotor keep their places, so they move and break off as before.
- **MR-7**: the same for its hull, cockpit, engines, wheel fairings and nose, curved wings and tail in place of flat wedges, and paint
  about twice as fine. Its nose wheels also stand on the ground now: Undertow places them 20 cm too high.

`BepInEx/config/tanged123.undertowmodels.cfg` has the switches `Weapons` and `Aircraft`. If a file is missing or a later Undertow is built
differently, that part keeps the mod's look and `BepInEx/LogOutput.log` says so.

The paint is stored in the graphics card's own compressed form. It takes 58 MB in memory for all weapons and 39 MB for
each aircraft, and replaces uncompressed pictures.

## Build and check

```
python3 model/chute.py small.bin                          # the parachute and sonobuoy
python3 model/stores.py <Undertow's resources folder> stores   # the paint of each weapon
python3 model/aircraft.py <Undertow's plugin folder> aircraft      # shape and paint of both aircraft, about three minutes
dotnet build -c Release "-p:GameDir=<game folder>/"
check/run.sh <game folder> <Undertow.Core.dll> <folder that holds stores/ and aircraft/> <Undertow's models folder>
```

Install `UndertowModels.dll`, `stores/` and `aircraft/` together in `BepInEx/plugins/UndertowModels`. The two folders are 42 MB,
are made from the mod and aren't in this repo. The scripts need numpy, scipy, Pillow and etcpak, and `aircraft.py` also bpy and
UnityPy; `check/run.sh` needs Mono and runs the
plugin on the real mod outside the game.

## How the aircraft are made

`model/shape.py` measures the outline of each tube of the old model at every place along it and makes a smooth outline that still
encloses the cabin. All parts on that tube move outwards by the difference, so they stay flush. `model/angler.py` (SH-52) and
`model/skua.py` (MR-7) say which part belongs to which tube or wing, `model/airframe.py` does what both need. `model/atlas.py`
unwraps the result, `model/angler_paint.py` and `model/skua_paint.py` paint it by position on the aircraft, and `model/aircraft.py`
writes it in Undertow's own file form with the mod's part names, pivots and materials. The plugin hands Undertow that file in place
of its own.
