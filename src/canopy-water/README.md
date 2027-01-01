# Canopy Water

Dawn Visual Pack makes the weather: clouds, falling rain, lightning, sound. Better Weather draws better water: streams on the
canopy, wet and shiny aircraft, water that runs off wings and roofs, lights that glow in the rain. Both would drive the sky, so
they can't run together as they are. This plugin leaves Better Weather only the water and lets Dawn say how hard it rains. It
also makes runways and roads wet.

It does nothing unless both mods are installed. There is nothing to set, no key and no message on the screen.

## What it does

| Mod | Keeps | Loses |
| --- | --- | --- |
| Better Weather 1.0.1 | water, mist and ice on the canopy; wet aircraft; water running off; glow of lamps in the rain, at a third of its strength | moving storms, clouds, fog, lightning, falling drops, curtains of rain, its sounds |
| Dawn Visual Pack 0.2.0 or 0.3.0 | everything else | its own drops on the canopy |

- Better Weather starts first, because its id comes earlier in the alphabet. Then this plugin removes the patches that Better Weather put
  into the game, and skips the methods of its rain controller that do the other jobs (`RainOnly`).
- Its question "how hard does it rain here?" is answered with Dawn's rain and cloud at the camera (`DawnRain`). Dawn has already
  counted in roofs and the height of the clouds. Snow makes no drops.
- One method moves both the falling drops and the water that runs off. It still runs, and its list of falling drops is emptied
  afterwards.
- Parts that are hidden with `forceRenderingOff`, as our new models do with the old ones, don't drip.
- Better Weather's own limits stay: up to 8 aircraft within 250 m look wet, and water drips from up to 4 within 60 m that are
  slower than 45 m/s.
- In Better Weather's settings `Mist`, `Intensity` and `Mode` still work. `Lightning`, `Automatic`, `Drops3D` and the volumes do
  nothing any more.

### Wet runways and roads

Dawn can draw wet ground with puddles and rings, but it looks for a terrain shader named `Shader Graphs/TerrainShader`. In game
0.35 that is `TerrainShader2`, so it never shows. `WetPaving` uses Dawn's effect on the paving instead: every object of the map
that has an asphalt or road material, including its concrete. It follows Dawn's switch for wet ground and Dawn's rain, gets wet
in 35 seconds of full rain and dries in three minutes. Grass and rock stay dry, because drawing the terrain twice would cost too
much. The log says how many pieces were found on a map.

If a new version of either mod no longer fits, the log says `Off:` and why. Better Weather is then switched off, so that Dawn
runs alone with its own canopy rain.

Neither mod is included here. Nothing in this folder is copied from them.

## Checking it

`check/run.sh <game folder>` builds the plugin and installs it over the real files of both mods outside the game. It needs
`BetterWeather.dll` and `DawnVisualPack.dll` somewhere below `BepInEx/plugins`.
