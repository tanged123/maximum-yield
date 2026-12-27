# KR-44 Looks

A slimmer nose, a rounder hull and sharper paint for the KR-44 Revenant. The mod's own files stay as their author made them.

- **Nose**: about as wide as it is tall. In the mod it is 1.7 times as wide. It is also a little longer, and the shoulders beside
  the canopy slope into it. The canopy, the cockpit and everything in it stay where they are.
- **Hull, wings and tails**: twice the triangles on the round parts, and one even shading across all of them. Thin parts keep their
  straight edges.
- **Gun**: its open pit is closed, and only the fairing with the barrel shows. The muzzle moves inwards with it, by 16 cm.
- **Windshield**: a dark floor under it instead of bare paint.
- **Paint**: the mod's three liveries with drawn panels, rivets, hatches and wear in place of its blurred ones, and a radome of a
  sensible length. The colours, badges and numbers are the mod's. Liveries from elsewhere get the new relief and gloss.

## How it works

The mod builds one model at the start of the game, and every KR-44 is a copy of it. The plugin waits for that and swaps the shapes and
the pictures in it, so nothing is done per aircraft. The parts keep their names, places and paint sheets, which is why damage, landing
gear and liveries work as before.

The colours of the mod's other two liveries are read when an aircraft first wears one. That happens in the background, so that it
doesn't stop a battle, and the aircraft shows the first livery until they are there, usually for less than a second.

Before it swaps shapes, the plugin compares the number of corners of each with the version it was made for (1.2.1), and leaves all of them
alone if one differs. After any other problem the mod's own look stays too, with a warning in the log. `BepInEx/LogOutput.log`
says `KR-44 shapes: 79 parts changed` and `KR-44 paint: 5 materials changed`.

The pictures are block-compressed. They take about 100 MB of graphics memory, and the mod's, which they replace, are not compressed.

The hit areas are those of the game's KR-67, as in the mod.

## Settings

In `BepInEx/config/tanged123.kr44looks.cfg`, `New shapes` and `New paint` switch each part off. They take effect at the next start.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
check/run.sh <game folder> <Phantasm.KR44.dll> <folder with the .bin files>
```

The `.bin` files belong beside the plugin's DLL. `check/run.sh` lets the mod build its real model outside the game with the plugin in place,
then cuts it up with the mod's own damage code. It needs Mono.

## Make the shapes and the paint again

They come from the mod's own model, so they are not in this repository. The scripts in `model/` need Python with `numpy`, `scipy`,
`numba`, `Pillow`, `opencv-python`, `trimesh`, `etcpak` and `bpy`, and work in the current folder:

```
python3 extract.py <Phantasm.KR44.dll>
python3 shapes.py                      # the new shapes. gaps.py compares the open edges before and after
python3 ao.py                          # how much sky each spot sees
python3 paint.py 1001                  # and 1002 to 1005: the five sheets
python3 export.py <folder> shapes 1001 1002 1003 1004 1005
```

`render.py` draws the aircraft from many sides, before and after, to judge it without the game.
