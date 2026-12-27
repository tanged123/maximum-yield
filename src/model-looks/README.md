# Model Looks

Finer shapes and paint for the weakest models of several mods. The mods' own files stay as they are, and so do sizes, pivots, part
names, hit areas and damage.

| Mod | What changes |
| --- | --- |
| Gunmageddon and its Expansion | The barrels, posts, lamps and concrete pillars of all guns are round instead of eight-sided. The guns on trailers (L-40, L-25, F-88, F-120, SL-1) get real wheels in place of eight-sided ones with white discs. Checked with 0.0.44.31 and Expansion 1.3.0. |

## How it works

Blueprinter tells the plugin when it has loaded all mods. Right then, before the game uses any of them, every object that shows one of
the old meshes gets the new one, wrecks included. An old mesh is known by its name, number of points and size, so a model that
changes in a mod's next version simply keeps its own look. The file is read and unpacked beside the game's loading.

- Round parts keep the mod's own paint. A ring of 8 to 12 points becomes a circle of 16 to 36, and only the faces that touch
  it change. Tubes thinner than 9 cm stay as they are.
- A trailer gun has 15,000 to 21,000 triangles near by, up from 4,000 to 10,000. Of the mod's simpler shapes for a distance only
  the wheels are new: 1,536 and 320 triangles for all four.
- The wheels are our own, with one sheet of 1024 x 1024 in two greens. All of it takes about 4 MB of graphics memory.

`BepInEx/LogOutput.log` says `Gunmageddon: N of 115 new models in M places`. Without the Expansion N is smaller.

## Setting

`Gunmageddon` in `BepInEx/config/tanged123.modellooks.cfg` switches it off. It takes effect at the next start.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
python3 -I model/guns.py <Gunmageddon's .nobp file> <plugin folder>
check/run.sh <game folder> <Blueprinter DLL> <plugin folder>
```

The plugin's folder holds `ModelLooks.dll` and `gunmageddon.looks`. That file isn't in git, because the round parts are made from the
mod's own. `guns.py` writes it in 15 seconds and needs Python with `numpy`, `scipy`, `Pillow`, `UnityPy` and `etcpak`.

| Script | What it does |
| --- | --- |
| `model/guns.py` | Gunmageddon's guns: which parts become round, and where the wheels go |
| `model/roundness.py` | Finds the rings of points in a mesh that stand for circles, and makes them round |
| `model/wheel.py` | The wheel and its paint |
| `model/bundle.py` | Reads meshes and their places from a mod's asset bundle |
| `model/looks.py` | Writes the plugin's file |

`check/run.sh` runs the plugin outside the game. It checks that the hook fits Blueprinter, that every model is whole, as large as the
old one and not inside out, and that the pictures are complete. It needs Mono.
