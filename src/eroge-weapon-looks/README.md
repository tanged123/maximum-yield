# Eroge Weapon Looks

New models and paint for the fifteen weapons of Eroge Weapon Pack that fell short of the game's own: AGM-158, RBS-15, Stratus,
ASN4G, P-500, P-270, YJ-15, BrahMos, CM-102, CM-401, YJ-17, YJ-19, YJ-20, YJ-20A and PL-16. The pack's other weapons and its file
stay as they are. Checked with version 0.3.6.1.

Shapes and paint are our own work. Size, pivots, moving parts and part names are the pack's, so racks, flight and weight don't
change. One picture of 2048 x 1024 for each weapon gives 190 to 460 pixels a metre, with panel lines, fasteners and wear in relief.
How much of that a weapon gets depends on what it is: `cv(stealth=True)` in the scripts gives the AGM-158 and Stratus a skin without
rivets, with thin seams, a few flush hatches and light wear, and `age` makes newer weapons cleaner than Cold War ones. No weapon has its name painted on.
All fifteen take about 105 MB of graphics memory.

## How it works

The pack repairs the materials of its asset bundle once, before anything uses a weapon. Right after that the plugin puts the new
points and pictures into the pack's own meshes and materials. Everything that shows a weapon shares those: racks, missiles in
flight and the hangar's pictures. Some of the pack's meshes are kept on the graphics card only and can't be written to. The plugin
exchanges those for new ones in every object of the bundle that uses them.

`BepInEx/LogOutput.log` says `New looks for 15 of 15 weapons`. If a new version of the pack has other parts, a warning names the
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
`make.py` writes them in about four minutes and needs Python with `numpy`, `Pillow`, `UnityPy`, `etcpak` and `bpy`, and the font
DejaVu Sans Bold. From the pack it reads only where each part sits, and it stops if a new part is more than 5 cm off the old size.

| Script | What it does |
| --- | --- |
| `model/weapons.py`, `model/second_group.py` | The weapons: their shapes and what is painted where, in metres |
| `model/forge.py` | The tools for that: bodies skinned over cross-sections, plate fins, and paint with relief |
| `model/bake.py` | Shade in corners, worked out by Blender |
| `model/original.py` | Reads places and sizes from the pack |
| `model/make.py` | Puts it together and writes the files |

`check/run.sh` runs the plugin outside the game. It checks that the hook fits the pack, and that every weapon file is whole. It needs Mono.
