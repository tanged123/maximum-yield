# Modpack Head Start 2 - Eight for Breakfast

Morning over the Ignus Archipelago, for one player or co-op. Harbour Watch, eight aces from one ship, come for the pilot
who flies in front of the carrier *Resolute*.

Part 2 of the four [Head Start](../README.md#head-start) missions. They share people and a story, but nothing is saved
between them, so they can be flown in any order.

To install it by hand, copy the folder `Modpack Head Start 2 - Eight for Breakfast` into
`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Missions`. The game lists it under **User** missions.

## How it plays

| | When | What |
| --- | --- | --- |
| Patrol point | Within 7 km of it | Two Rafale M join you, four more cover the ship |
| Harbour Watch | 40 seconds later | A CFA-44, three F-22E and four Su-33M |
| First strike | Two and a half minutes after them | Two J-36s with anti-ship missiles, from the west |
| Second strike | Seven minutes after them | Two more, from the south |

You win when Harbour Watch is beaten or has left and both strikes are over. You lose when *Resolute* sinks. Her four escorts
sail with her, and their missiles are your best help. Land-based jets are at Ashwood only (see
[Airfield Limits](../../src/airfield-limits/README.md#ships)).

## What it needs

NO Aces High with our plugin [Ace Tiers](../../src/ace-tiers/README.md#for-missions) 1.10.0 or newer, which brings Harbour Watch when the
mission asks for them. Without it they never come, and after half an hour the mission goes on by itself.

## Changing it

Edit the tables at the top of `build.py` and run it, then commit both. `tests/check_mission.py` plays the objectives
through to every ending. The notes for [Bomber Intercept](../bomber-intercept/README.md#changing-it) hold here as well.
After changing a message, change it in `story.json` too and run `tests/check_story.py`.

- The ships start where Fleet Duel has them, and sail 15 km west over water that its fleet crosses as well.
