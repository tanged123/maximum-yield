# Modpack Head Start 4 - One Arrow Each

A moonlit night over the Heartland, for one player or co-op. Archer hunts one target a night, and tonight it's you.

Part 4 of the four [Head Start](../README.md#head-start) missions. They share people and a story, but nothing is saved
between them, so they can be flown in any order.

To install it by hand, copy the folder `Modpack Head Start 4 - One Arrow Each` into
`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Missions`. The game lists it under **User** missions.

## How it plays

| | When | What |
| --- | --- | --- |
| Clearing | Within 7 km of it | Two quiet minutes, while Archer talks to you |
| Archer | After that | The FR-88 Peregrine and four FR-80 Huntsman |
| Lamplighters | After four and a half minutes of the hunt, or once two of Archer are down | The four from the first mission, on your side |

You win when the hunt is over. The ending depends on whether Rowan Hale was shot down or Archer broke off. You lose when you
are shot down three times from the clearing on. In co-op each further player brings one more life.

## What it needs

NO Aces High with our plugin [Ace Tiers](../../src/ace-tiers/README.md#for-missions) 1.10.0 or newer, which brings Archer and the Lamplighters when the
mission asks for them. Without it they never come, and after half an hour the mission goes on by itself.

## Changing it

Edit the tables at the top of `build.py` and run it, then commit both. `tests/check_mission.py` plays the objectives
through to every ending. The notes for [Bomber Intercept](../bomber-intercept/README.md#changing-it) hold here as well.
After changing a message, change it in `story.json` too and run `tests/check_story.py`.

- Nobody but the two squadrons flies here, so the mission file has no units at all.
- "Aces left: Archer 5" is done as soon as Archer has really arrived. The time until help comes counts from there, because
  the Lamplighters can only help while somebody is up.
