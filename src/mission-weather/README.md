# Mission Weather

Weather and time of day belong to the mission. To change them, use the Customize Mission page (Environment) before the start.

## Why

[Client Effects & Weather](https://github.com/Kelly-D-Ripper/Kellys-Client-Effects) read the mission's weather once and then went its
own way: a new random sky at every start, and other weather moving across the map. What was set on the Customize Mission page soon
no longer counted, and a storm that a mission builds up never came. The mod also put an "FX" button on the map, with a panel that
changed the weather and the clock in the middle of a flight.

## What it does

- The sky stays as the mission has it, and the same mission has the same sky every time.
- It changes only when the mission changes it: in a step of the mission, or through "Random conditions" and "Random direction" on
  the Customize Mission page. Clouds, cloud height and wind then move as fast as the game's own would.
- The FX button and the weather window are gone. The mod's effects (rain, sounds, lights) keep their switches in its settings (F1).

The clock runs as before, at the mission's "Time speed". A change of turbulence in the middle of a mission still doesn't reach the
weather mod; none of our missions has one.

There is nothing to set. Without Client Effects & Weather the plugin does nothing: the game's own weather already works this way.
Other weather mods are not covered.

## In the log

| Line | Meaning |
| --- | --- |
| `Ready: weather and time of day are the mission's` | It works with this version of the weather mod |
| `Off: Client Effects & Weather is different, ...` | It doesn't, and nothing was changed |
| `The mission's weather: conditions 0.15, ...` | Once at the start of each mission |
| `The mission changes the weather: ...` | One step on the way to other weather |

## Check

`src/mission-weather/check/run.sh <game folder>` runs the plugin on the real weather mod outside the game. It needs `mono` and `mcs`.
