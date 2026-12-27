# Model Looks

Finer shapes and paint for the weakest models of several mods. The mods' own files stay as they are, and so do sizes, pivots, part
names, hit areas and damage.

| Mod | What changes |
| --- | --- |
| Gunmageddon and its Expansion | The barrels, posts, lamps and concrete pillars of all guns are round instead of eight-sided. The guns on trailers (L-40, L-25, F-88, F-120, SL-1) get real wheels in place of eight-sided ones with white discs. Checked with 0.0.44.31 and Expansion 1.3.0. |
| MiG-29 | New models and paint for the R-73, R-27R, R-27T and R-60M, their launch rails, both drop tanks with their pylons and the decoy pod, in place of plain white ones. Checked with 0.9.7. |
| MiG-29SMT | New models and paint for the R-77, Kh-29L, Kh-31P, KAB-500L, their racks and the decoy pod. The weapons it shares with the MiG-29 get that mod's new models. Checked with 0.3.1. |
| B-52J | New models and paint for its bombs, mines and missiles, in place of plain shapes in flat colours. The AGM-154, GBU-12 and GBU-31 keep their own, which have proper paint. Checked with 0.9.2. |
| 1509 Ship Pack | New gun turrets for the Destrier battleship, three large and four small, and for the coastal batteries with the same guns. Hull and bridge stay as they are. Checked with 0.2.1. |
| Macmillan superplanes | New paint for the Starfire (X-02S Strike Wyvern), a round ADMM in place of a twelve-sided one (CFA-44 Nosferatu), and the ADFX-02 Morgan's MPBM for the ADA-01B Adler, whose own is a coarse copy of it. Checked with 2.0.60, 2.0.71, 2.0.57 and 2.0.58. |
| MC-260 Chimera | Round wheels, barrels and posts for its ground vehicles: the Serval and its mortar carrier, the tank, the howitzer, the engineer vehicle and the launchers, wrecks included. The aircraft stays as it is. Checked with 1.2.9. |
| Eroge Naval Collection | New models and paint for the HHQ-9C, HHQ-26, 48N6, 9M96E2 and Dark Eagle, and new paint for the Zircon. Checked with 0.2.1. |
| Multi-Missile | A round R-27ER in place of an eight-sided one, and light models of the Brimstone and the CUDA that look the same: 2,200 triangles in one piece instead of 514,000 in 204, and 2,100 instead of 202,000. |

## How it works

Blueprinter loads all mods and then gives them the game's own materials and shaders. Right after that, before the game uses any of them, every object that shows one of
the old meshes gets the new one, wrecks included. An old mesh is known by its name, number of points and size, so a model that
changes in a mod's next version simply keeps its own look. The superplanes and the Eroge ships build their weapons in code while the
game fills its lists of units or right after, so those go in after that (`LateWeapons.cs`). The file is read and unpacked beside the game's loading.

- Round parts keep the mod's own paint. A ring of 8 to 12 points becomes a circle of 16 to 36, and only the faces that touch
  it change. Tubes thinner than 9 cm stay as they are.
- A trailer gun has 15,000 to 21,000 triangles near by, up from 4,000 to 10,000. Of the mod's simpler shapes for a distance only
  the wheels are new: 1,536 and 320 triangles for all four.
- The wheels are our own, with one sheet of 1024 x 1024 in two greens. All of it takes about 4 MB of graphics memory.
- The MiG-29's weapons are wholly our own and take 260 to 2,000 triangles each. Six sheets take about 24 MB of graphics memory.
- The MiG-29SMT's take 390 to 2,700 triangles each. Five sheets take about 21 MB.
- The B-52J's take 1,200 to 2,100 triangles each, about 45 MB for 17 sheets. Weapons that share an old model share the new one.
  The AGM-158, AGM-129, AGM-181 and ADM-160 are stealthy, so they have no rivets, only thin seams, a few flush hatches and light wear. Part of the shade is in the colour, because the mod's paint has no picture of ours for it.
- The Starfire keeps its shape of 1,474 triangles and gets a sheet of 2048 x 2048, about 10 MB. The ADMM has 1,850 triangles, up from 384,
  and takes 2 MB. The Adler's missile is the one that the Morgan has in memory anyway.
- The Eroge ships' missiles take 2,400 to 3,200 triangles, the Dark Eagle 7,800 in five parts that fall off in turn. Six sheets take about
  48 MB. Their points stay readable where the mod's were, because the mod reads them when a stage comes off.
- The Brimstone is one new model. The other 203 pieces get an empty one, but only on a missile that has the new model. Three sheets
  take about 9 MB for all of Multi-Missile's.
- The Destrier's large turret takes 6,900 triangles with its guns, up from 1,500, and the small one 3,900, up from 700. Two sheets take
  about 17 MB. The turrets keep the game's ship material, so they still show damage. Its shapes for a distance are the mod's.
- The MC-260's vehicles keep their own paint. The tracked ones take 4,600 to 9,300 triangles, up from 3,100 to 7,000.

`BepInEx/LogOutput.log` says `Gunmageddon: N of 115 new models in M places`. Without the Expansion N is smaller.
For the MiG-29 it says `MiG-29: 14 of 14 new models in M places`, for the MiG-29SMT `MiG-29SMT: 8 of 8 new models in M places`, for the B-52J `B-52J: 31 of 31 new models in M places`,
for the Destrier `1509 Ship Pack: 7 of 7 new models in M places`,
for the superplanes `Superplanes: 3 of 3 new models in M places` and `The Adler carries the Morgan's MPBM`,
for the Eroge ships `Eroge ships' missiles: 11 of 11 new models in M places`,
for Multi-Missile `Multi-Missile: 3 of 4 new models in M places` (the CUDA is in the file twice, for with and without Smooth Frames),
and for the MC-260 `MC-260 ground vehicles: 17 of 17 new models in M places`.

No weapon has its name painted on, only small lot numbers and warnings. The tools in `../eroge-weapon-looks/model/forge.py` say how much
detail stealthy, old, modern and new weapons get.

## Settings

`BepInEx/config/tanged123.modellooks.cfg` has a switch for each mod, `Gunmageddon`, `MiG-29 weapons`, `MiG-29SMT weapons`, `B-52J weapons`,
`Destrier turrets`, `MC-260 ground vehicles`, `Superplane weapons`, `Eroge ship missiles` and `Multi-Missile weapons`. They take effect at the next start.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
python3 -I model/guns.py <Gunmageddon's .nobp file> <plugin folder>
python3 -I model/fulcrum.py <the MiG-29's .nobp file> <plugin folder>
python3 -I model/fulcrum_smt.py <the MiG-29SMT's .nobp file> <plugin folder>
python3 -I model/stratofortress.py <the B-52J's .nobp file> <plugin folder>
python3 -I model/phoenix.py <the 1509 Ship Pack's .nobp file> <plugin folder>
python3 -I model/aryx.py <the MC-260's DLL> <plugin folder>
python3 -I model/macmillan.py <resources of X02S.StrikeWyvern.dll> <resources of CFA44.Nosferatu.dll> <plugin folder>
python3 -I model/naval.py <resources of the Eroge Naval Collection's DLL> <plugin folder>
python3 -I model/multimissile.py <Multi-Missile.dll> <plugin folder>
check/run.sh <game folder> <Blueprinter DLL> <plugin folder> <folder with the Macmillan DLLs>
```

The plugin's folder holds `ModelLooks.dll` and a `.looks` file for each mod. These files aren't in git: the scripts make them again.
`guns.py` rounds the mod's own parts, takes 15 seconds and needs Python with `numpy`, `scipy`, `Pillow`, `UnityPy` and `etcpak`.
`fulcrum.py` and `fulcrum_smt.py` take only sizes from the mod, need `bpy` as well and take about a minute each.
`stratofortress.py` works in the same way and takes about three, `phoenix.py` about one.
`aryx.py` rounds parts as `guns.py` does.

| Script | What it does |
| --- | --- |
| `model/guns.py` | Gunmageddon's guns: which parts become round, and where the wheels go |
| `model/aryx.py` | The ground vehicles that come with the MC-260 |
| `model/roundness.py` | Finds the rings of points in a mesh that stand for circles, and makes them round |
| `model/wheel.py` | The wheel and its paint |
| `model/fulcrum.py` | The MiG-29's weapons |
| `model/fulcrum_smt.py` | What the MiG-29SMT carries beyond them |
| `model/stratofortress.py` | The B-52J's weapons |
| `model/phoenix.py` | The Destrier's gun turrets |
| `model/macmillan.py` | The superplanes' Starfire and ADMM |
| `model/naval.py` | The Eroge ships' missiles |
| `model/multimissile.py` | Multi-Missile's R-27ER, Brimstone and CUDA |
| `model/arms.py` | Shapes and markings that all missiles and bombs share |
| `model/own.py` | From a shape and its painter to entries for the file, with baked shade |
| `model/bundle.py` | Reads meshes and their places from a mod's asset bundle |
| `model/looks.py` | Writes the plugin's file |

`check/run.sh` runs the plugin outside the game. It checks that the hook fits Blueprinter, that every model is whole, as large as the
old one and not inside out, and that the pictures are complete. It needs Mono.
