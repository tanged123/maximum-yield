# Livelier Sea

Client Effects & Weather (`UnifiedEffects.dll`) already draws the pack's sea on the graphics card: waves, foam, ripples and the
sky's reflection. How strong they are follows the wind, and in light wind, which is most of the time, nearly all of it is turned
down. This plugin turns it up. It changes numbers that the mod hands its shader each frame, so nothing more is drawn or worked
out than before.

| | Before, in light wind | With it |
| --- | --- | --- |
| Foam | almost none | lace on the crests, in patches twice as wide |
| Waves | 0.7 m | 1.5 m |
| Ripples | faint | clear |
| Water | light blue | deep blue |

In strong wind and storms the mod's own, higher values stay.

Only the picture changes. Ships, aircraft and missiles go by a flat sea, as they always did.

Settings are in `BepInEx/config/tanged123.liveliersea.cfg` and apply at once: `Livelier Sea` (off gives the old sea back), `Foam`,
`Least wind for waves` and `Darker water`.

If a later version of the mod is built differently, the plugin leaves the sea alone and says so in `BepInEx/LogOutput.log`.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
check/run.sh <game folder>
```

`check/run.sh` runs the plugin on the real mod outside the game. It needs Mono.
