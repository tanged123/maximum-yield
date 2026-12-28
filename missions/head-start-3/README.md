# Modpack Head Start 3 - Please Hold

Night and low cloud over the Inverno Highlands, for one player or co-op. Three listening stations in the mountains write
down how you fly, and Switchboard comes to answer in person.

Part 3 of the four [Head Start](../README.md#head-start) missions. They share people and a story, but nothing is saved
between them, so they can be flown in any order.

To install it by hand, copy the folder `Modpack Head Start 3 - Please Hold` into
`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Missions`. The game lists it under **User** missions.

## How it plays

| | When | What |
| --- | --- | --- |
| Entry point | Within 6 km of it | Two Rafale M join you, and the clock starts: 40 minutes |
| Stations | In any order | Three radar stations. When one is gone, its batteries have no ammunition any more |
| Interceptors | After the first station | Two MiG-31B |
| Switchboard | After the second station | An EA-36 and three FS-41 |

You win when all three stations are destroyed and Switchboard is beaten or has left. You lose when the clock runs out with
a station still standing. The clock stops with the last station.

## What it needs

NO Aces High with our plugin [Ace Tiers](../../src/ace-tiers/README.md#for-missions) 1.10.0 or newer, which brings Switchboard when the
mission asks for them. Without it they never come, and after half an hour the mission goes on by itself.

## Changing it

Edit the tables at the top of `build.py` and run it, then commit both. `tests/check_mission.py` plays the objectives
through to every ending. The notes for [Bomber Intercept](../bomber-intercept/README.md#changing-it) hold here as well.
After changing a message, change it in `story.json` too and run `tests/check_story.py`.

- Stations and batteries stand where the game's own Cold Front has the same or similar ones, so the ground is level.
