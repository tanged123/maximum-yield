# Canopy Water

Dawn Visual Pack makes the weather: clouds, falling rain, lightning, sound. Better Weather draws the better water on the
canopy, with drops that run together into streams. Both would drive the sky, so they can't run together as they are. This plugin
leaves Better Weather only the water on the glass and lets Dawn say how hard it rains.

It does nothing unless both mods are installed. There is nothing to set, no key and no message on the screen.

## What it does

| Mod | Keeps | Loses |
| --- | --- | --- |
| Better Weather 1.0.1 | drops, streams, mist and ice on the canopy, seen from the seat and from outside | moving storms, clouds, fog, lightning, falling drops, wet hulls, its sounds |
| Dawn Visual Pack 0.2.0 | everything else | its own drops on the canopy |

- Better Weather starts first, because its id comes earlier in the alphabet. Then this plugin removes the patches that Better Weather put
  into the game, and skips the methods of its rain controller that do the other jobs (`GlassOnly`).
- Its question "how hard does it rain here?" is answered with Dawn's rain and cloud at the camera (`DawnRain`). Dawn has already
  counted in roofs and the height of the clouds. Snow makes no drops.
- In Better Weather's settings `Mist`, `Intensity` and `Mode` still work. `Lightning`, `Automatic`, `Drops3D` and the volumes do
  nothing any more.

If a new version of either mod no longer fits, the log says `Off:` and why. Better Weather is then switched off, so that Dawn
runs alone with its own canopy rain.

Neither mod is included here. Nothing in this folder is copied from them.

## Checking it

`check/run.sh <game folder>` builds the plugin and installs it over the real files of both mods outside the game. It needs
`BetterWeather.dll` and `DawnVisualPack.dll` somewhere below `BepInEx/plugins`.
