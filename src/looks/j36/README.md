# J-36 Yulong

A clean but not bare skin for the J-36 Yulong, as a stealth aircraft has it. The mod's own files stay as their author made them.

- Thin clear seams and flush hatches, drawn in metres after the mod's own panel plan. No rivets, bolted panels or zigzag joints.
- The mod's camouflage, badges and lettering stay. The bays, the landing gear and damaged parts keep the mod's look.
- Liveries from elsewhere only bring colours, so they get the new relief too. Lines that are painted on them stay.

## How it works

All skin materials of the J-36 share three pictures for relief, shade and gloss. While your first mission loads, the plugin puts its own in
their place on the model that every J-36 is copied from. It gets ready once Blueprinter has added the J-36: the battle behind the main menu
loads earlier than that. The mod's two liveries get theirs when an aircraft first wears one. Nothing is done per frame. The pictures are
unpacked in the background. Colours and relief have 4096 pixels, and a J-36 in the mission takes about 78 MB of graphics memory.

`BepInEx/LogOutput.log` says `J-36 skin: N materials changed` when a mission has loaded. If a file is missing or the mod has changed
its materials, a warning gives the reason and the mod's own skin stays. Made for version 0.0.17 of the mod.

## Make the pictures again

The scripts are those of [`jets`](../jets/README.md#make-the-shapes-and-the-paint-again), with `yulong.py` for what is the J-36's own. The five `.bin` files are made
from the mod's own pictures, so they are not in this repository.
