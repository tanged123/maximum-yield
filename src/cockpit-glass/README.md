# Cockpit Glass

Makes modded canopies see-through again from the pilot's seat. The mods' own files stay as their authors made them.

Game version 0.35 changed the shader for the inside of a canopy. The alpha of its colour is now how opaque clear glass is, and
the colour how much it mirrors. The game's own canopies use a dark colour with an alpha of 0.35 or less. Mods made before
that left it at white, so the pilot looks through a bright fog, and the canopy frame shows as a blurry ghost.

| Aircraft | Alpha in the mod's file | From the pilot's seat |
| --- | --- | --- |
| AH-31 Kukri 1.1.1 | 1.00 | fogged |
| J-36 Yulong 0.0.17 | 0.85 | fogged |
| FR-80 Huntsman 0.5.35 | 1.00 | not drawn at all, because this glass faces outwards |

These three are the ones found among the aircraft in the pack. The plugin has no list of names: when the camera enters a
cockpit, any canopy with an alpha above 0.4 gets the colour and haze of the game's SAH-46 Chicane (alpha 0.25), and the
game's dirt and crack pictures where it has none. The mod's own picture stays, with its tint, frame edges and markings.
Canopies that are already clear aren't touched, so an author's own fix wins.

It takes the canopy from the game's list of cockpit renderers. Looking below the aircraft doesn't work, because in flight the
game detaches the cockpit from it. Version 1.0.0 did that and so repaired nothing.

`BepInEx/LogOutput.log` has one line for each canopy it repaired, `Cleared the canopy of ...`, and one for each other aircraft
whose cockpit was entered, `Nothing to clear in ...`.

## Setting

In `BepInEx/config/tanged123.cockpitglass.cfg`, `Hide Repaired Glass` draws no glass at all from the pilot's seat in the
aircraft that needed a repair. It is off.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
check/run.sh <game folder>
```

`check/run.sh` runs the plugin on the game's real cockpit code outside the game, with stand-ins for Unity's materials, and
checks that the game's shader still has every property the plugin copies. It needs Mono.
