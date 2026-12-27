# Poeing Looks

Rounder models and new paint for the E-9 Blackout, P-5 Mako and YAL-1 of [Poeing Pack](https://github.com/neurotecgamerpl/NO-Poeing-Pack)
(checked with 1.0.5). The mod's own files stay as their author made them.

| Aircraft | Paint | Shape |
| --- | --- | --- |
| E-9 | Two greys, with the mod's markings | Engines, coarse edges |
| P-5 | White over sea grey, and a wavy navy camouflage; 150 instead of 75 dots a metre | Engines, coarse edges, and the left wing's spoilers, which face down in the mod and can't be seen from above, the walls of its wheel wells, and holes at the left wing root |
| YAL-1 | White over grey with a navy and gold line and a warning ring; 118 instead of 50 to 85 dots a metre | Engines, coarse edges, dents in the hull, and holes beside two fairings under the wing |

The E-9's radome and jammers can also be taken off in the hangar (`Loadouts.cs`). The mod puts them back each time it fits the
aircraft. The radome's two legs were part of the hull and now belong to the radome's hub (`model/radome.py`), so they go with it.
This works with the switch below off too, but the mod's own legs then stay on the hull.

All three get panel lines and rivets in relief, bare metal edges and engine lips, and wear that follows the airflow. The gear's
doors and panels are painted where they are with the gear up, so lines and stains run through them. The E-9's right doors share the
left ones' paint, so its stains are the same on both sides.

## How it works

Poeing Pack reads its models and pictures from its DLL. The plugin hands it the files in its own folder instead (`Swap.cs`), so
the mod does everything else as before: moving parts, damage, liveries and cockpits. Part names, hinges and the simple hulls for hits stay
the same. The P-5's and YAL-1's paint has new places on the sheet. For that reason the P-5's cockpit has a sheet of its own, and
the YAL-1's badges are placed by `Charts.cs`.

The aircraft's pictures are read while the game starts. The mod would read those of damaged aircraft at the first hit, in the middle of a
fight, so the plugin reads all four while the first mission loads (`../shared/MissionLoading.cs`). They take 39 MB on the graphics card.

Pictures are compressed for the graphics card (BC7, relief BC5, gloss BC3) and leave the main memory after the upload. An
aircraft changes completely or not at all. If a file is missing or a new version of the mod doesn't fit, `BepInEx/LogOutput.log`
says so and the mod's own looks stay.

In `BepInEx/config/tanged123.poeinglooks.cfg`, each aircraft has a switch. It takes effect at the next start.

Other paints for these aircraft, such as those in `../livery-pack`, follow the places on the sheet. Version 1.1.2 moved the P-5's,
so paints made for an older version don't fit it.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
check/run.sh <game folder> <PoeingPack.dll> <folder with the models and paint>
```

`check/run.sh` runs the plugin on the real mod outside the game: every patch fits, the mod's loader reads our models with the
same parts, hulls and hinges, no outline moves more than 15 cm, the E-9's hull ends where the radome's legs began, and the badges land where they belong. It needs Mono.

## Make the models and paint again

They come from the mod's own models, take about 520 MB and are not in this repository. `model/make.sh` makes them:

The P-5's shark emblem isn't here either. Put a picture of your own with a clear background into the work folder, as `emblem.png`.

```
model/make.sh <PoeingPack.dll> <work folder> <plugin folder>
```

| Script | What it does |
| --- | --- |
| `extract.py` | Takes the models and pictures out of the DLL |
| `geo.py`, `refine.py`, `smooth_yal.py` | Round the shapes and take out the dents |
| `mend.py` | Turns around faces that the mod has inside out, which showed as holes |
| `atlas.py` | Gives the P-5 and YAL-1 new places on their sheets |
| `prep.py`, `bake.py` | Find where on the aircraft each point of the sheet lies |
| `paint.py` | Paints in metres on the aircraft, so lines run on from part to part |
| `covers.py` | Gives the gear's doors and panels the skin's places on the sheet, where they are with the gear up |
| `radome.py` | Moves the legs of the E-9's radome from the hull to the hub |
| `export.py` | Writes the plugin's files |
| `render.py`, `scene.py` | Draw the aircraft with Blender's `bpy`, to judge a change without the game |
