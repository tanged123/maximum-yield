# Modpack Head Start 1 - Ferry Escort

Sunset over the Heartland, for one player or co-op. Three C-75s bring people out of the south, and the Lamplighters come
for you: four veterans in very new jets.

Part 1 of the four [Head Start](../README.md#head-start) missions. They share people and a story, but nothing is saved
between them, so they can be flown in any order.

To install it by hand, copy the folder `Modpack Head Start 1 - Ferry Escort` into
`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Missions`. The game lists it under **User** missions.

## How it plays

| | When | What |
| --- | --- | --- |
| Meeting point | Within 7 km of it | Two Rafale M join you, and the three C-75s appear 54 km south of it |
| Patrol | 40 seconds later | Two MiG-29s from the east, for the transports |
| Lamplighters | A minute after the patrol is gone, or after three minutes at the latest | An ADFX-02, a YF-23 and two Su-57 |
| Home free | 280 seconds after the transports appear | They are near North Boscali's own missiles and can't be lost any more |

You win when the transports are home free and the Lamplighters are beaten or have left. You lose when all three transports
are shot down before that.

## What it needs

NO Aces High with our plugin [Ace Tiers](../../src/ace-tiers/README.md#for-missions) 1.10.0 or newer, which brings the Lamplighters when the
mission asks for them. Without it they never come, and after half an hour the mission goes on by itself.

## Changing it

Edit the tables at the top of `build.py` and run it, then commit both. `tests/check_mission.py` plays the objectives
through to every ending. The notes for [Bomber Intercept](../bomber-intercept/README.md#changing-it) hold here as well.
After changing a message, change it in `story.json` too and run `tests/check_story.py`.

- The transports carry nothing, because a pilot of the game's without weapons or cargo flies to the nearest long runway of
  its side and lands. So North Boscali must stay Boscali's only open base.
- The game counts an aircraft that has landed as gone. `HOME_FREE` must therefore pass before the first C-75 can land; the
  test compares it with the distance.
