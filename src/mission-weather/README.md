# Mission Weather

Weather and time of day belong to the mission. To change them, use the Customize Mission page (Environment) before the start.

## Why

Two weather mods read the mission's weather once and then go their own way, so that what was set on the Customize Mission page soon
no longer counts, and a storm that a mission builds up never comes:

- [Client Effects & Weather](https://github.com/Kelly-D-Ripper/Kellys-Client-Effects) has a new random sky at every start and moves
  other weather across the map. It also puts an "FX" button on the map, with a panel that changes the weather and the clock in the
  middle of a flight.
- Dawn Visual Pack 0.3.0 rounds the mission's weather to one of five kinds. With "Random conditions" it then goes on with a random list of
  its own, and it never notices when a mission changes the weather. It also has a "weather action" in its settings.

## What it does

- The sky stays as the mission has it, and the same mission has the same sky every time.
- It changes only when the mission changes it: in a step of the mission, or through "Random conditions" and "Random direction" on
  the Customize Mission page. Clouds, cloud height and wind then move as fast as the game's own would.
- The FX button and the weather window are gone, and so are Dawn's weather action and the settings (F1) that decided its weather.
  Everything about how the two mods look and sound keeps its switches there.

Dawn has to be 0.3.0 or newer; for 0.2.0 use Mission Weather 1.1.0. With Dawn, conditions of about 0.65 and more bring rain, 0.8 and more thunderstorms. Places on the map differ a little, as in Dawn.

The clock runs as before, at the mission's "Time speed". Two things don't follow the mission: turbulence that it changes on the way
(none of our missions does), and turbulence in clouds and rain, which the weather mods add to the mission's. In someone else's game
the host's Dawn decides the weather.

There is nothing to set. Without either mod the plugin does nothing: the game's own weather already works this way. Other weather
mods are not covered.

## In the log

| Line | Meaning |
| --- | --- |
| `Ready for Dawn: weather and time of day are the mission's` | It works with this version of that mod |
| `Off for Dawn: it is different, ...` | It doesn't, and nothing was changed in that mod |
| `Dawn isn't installed: nothing to do for it` | As it says; the other mod is covered on its own |
| `The mission's weather: conditions 0.15, ...` | Once at the start of each mission |
| `The mission changes the weather: ...` | One step on the way to other weather |

## Check

`src/mission-weather/check/run.sh <game folder>` runs the plugin on the real weather mods outside the game, both of which have to be in
that folder. It needs `mono` and `mcs`.
