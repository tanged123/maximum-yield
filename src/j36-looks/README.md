# J-36 Looks

A smoother skin for the J-36 Yulong, as a stealth aircraft has it. The mod's own files stay as their author made them.

- No rivets, bolted panels or zigzag joints on the outer skin, in the relief as well as in the paint.
- The long seams stay at about half their depth and darkness, and so do the toothed ends of the belly bays.
- The mod's camouflage, badges and lettering stay. The bays, the landing gear and damaged parts keep the mod's look.
- Liveries from elsewhere only bring colours, so they get the smoother relief too. Lines that are painted on them stay.

## How it works

All skin materials of the J-36 share three pictures for relief, shade and gloss. While your first mission loads, the plugin puts its own in
their place on the model that every J-36 is copied from. It gets ready once Blueprinter has added the J-36: the battle behind the main menu
loads earlier than that. The mod's two liveries get theirs when an aircraft first wears one. Nothing is done per frame. The pictures are
unpacked in the background and take 28 MB of graphics memory.

`BepInEx/LogOutput.log` says `J-36 found` in the menu, and `J-36 skin: N materials changed` when a mission has loaded. If a file is missing
or the mod has changed its materials, it says `The J-36 keeps its own skin` and the reason. Made for version 0.0.17 of the mod.

## Settings

`Smooth skin` in `BepInEx/config/tanged123.j36looks.cfg`. It takes effect at the next start.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
python3 -I model/smooth.py <the mod's .nobp file> <plugin folder>
check/run.sh <game folder> <plugin folder>
```

The five `.bin` files belong beside the plugin's DLL. They are made from the mod's own pictures, so they are not in this repository. The
script needs Python with `numpy`, `Pillow`, `opencv-python`, `etcpak` and `UnityPy`, and writes a `.png` of each to look at.
`check/run.sh` runs the plugin on the game's real livery code outside the game. It needs Mono.
