# Modpack Last Flight Out

Sunset over Kaizen, with a storm on the way, for one player or co-op. Three transports come to take the last people out of a floating city. Keep them and the
airport alive, then meet Even Odds, a married pair of aces, beside the space elevator.

To install it by hand, copy the folder `Modpack Last Flight Out` into
`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Missions`. The game lists it under **User** missions.

## How it plays

| | When | What |
| --- | --- | --- |
| Patrol point | Within 5 km of it | Three C-75s come in from the west, and two Rafale M join you |
| Fighters | 15 seconds later | Two MiG-29s, after the transports |
| Bombers | 100 seconds after the patrol point | Two B-1Bs from the east with a Su-57 and an FS-42 Opala, Primeva's newest fighter, for the airport |
| Attack jets | Six minutes after it | Three Brawlers from the south, low between the towers |
| Even Odds | When both raids are over and the people are aboard | Heads and Tails, two aces |

You win when Even Odds are beaten or have left. You lose when two of the three transports are shot down, or four of the airport's six
buildings are destroyed. A raid that lasts longer than ten minutes counts as over.

## What it needs

[New Maps](../../src/new-maps/README.md), which brings the map. Without it the mission can't be loaded.

NO Aces High with our plugin [Ace Tiers](../../src/ace-tiers/README.md#for-missions) 1.10.0 or newer, which brings Even Odds when the
mission asks for them. Without it they never come, and after half an hour the mission ends by itself.

## Changing it

Edit the tables at the top of `build.py` and run it, then commit both. `tests/check_mission.py` plays the objectives
through to every ending. The notes for [Bomber Intercept](../bomber-intercept/README.md#changing-it) hold here as well.
After changing a message, change it in `story.json` too and run `tests/check_story.py`.

- The transports count as safe after `HOME_FREE` seconds. That has to be before the first can land, because the game counts an aircraft
  that has landed as gone.
- Kaizen has almost 20,000 buildings, so watch the frame rate before adding units.
