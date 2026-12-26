# Eroge Weapon Looks

New models and paint for the eight weapons of Eroge Weapon Pack that fell short of the game's own: AGM-158, RBS-15, Stratus,
ASN4G, P-500, P-270, YJ-15 and BrahMos. The pack's other weapons and its file stay as they are. Checked with version 0.3.6.1.

Shapes and paint are our own work. Size, pivots, moving parts and part names are the pack's, so racks, flight and weight don't
change. One picture of 2048 x 1024 for each weapon gives 190 to 440 pixels a metre, with panel lines, fasteners and wear in relief.
All eight take about 56 MB of graphics memory.

## How it works

The pack repairs the materials of its asset bundle once, before anything uses a weapon. Right after that the plugin puts the new
points and pictures into the pack's own meshes and materials. Everything that shows a weapon shares those: racks, missiles in
flight and the hangar's pictures.

`BepInEx/LogOutput.log` says `New looks for 8 of 8 weapons`. If a new version of the pack has other parts, a warning names the
weapon and it keeps its old look.

## Setting

`New models` in `BepInEx/config/tanged123.erogeweaponlooks.cfg` switches it off. It takes effect at the next start.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
python3 -I model/make.py <ErogeWeaponPack DLL> <plugin folder>/weapons
check/run.sh <game folder> <ErogeWeaponPack DLL> <plugin folder>/weapons
```

The plugin's folder holds `ErogeWeaponLooks.dll` and `weapons/`, with one file for each weapon. Those files aren't in git.
`make.py` writes them in about two minutes and needs Python with `numpy`, `Pillow`, `UnityPy`, `etcpak` and `bpy`, and the font
DejaVu Sans Bold. From the pack it reads only where each part sits, and it stops if a new part is more than 5 cm off the old size.

| Script | What it does |
| --- | --- |
| `model/weapons.py` | The eight weapons: their shapes and what is painted where, in metres |
| `model/forge.py` | The tools for that: bodies skinned over cross-sections, plate fins, and paint with relief |
| `model/bake.py` | Shade in corners, worked out by Blender |
| `model/original.py` | Reads places and sizes from the pack |
| `model/make.py` | Puts it together and writes the files |

`check/run.sh` runs the plugin outside the game. It checks that the hook fits the pack, and that every weapon file is whole. It needs Mono.
