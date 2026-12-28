# Modpack Landfall

Early morning on the Marisol Islands, for one player or co-op. Silence two coastal guns, bring a landing force to a small island,
hold its airstrip and strike the enemy's main base from there.

To install it by hand, copy the folder `Modpack Landfall` into
`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Missions`. The game lists it under **User** missions.

## How it plays

| | When | What |
| --- | --- | --- |
| The guns | Within 30 minutes | Two coastal guns and a small garrison on Cayo Largo. Two Rafale M join you at the meeting point |
| The crossing | When both guns are gone | Four landing craft, seven minutes. Two missile boats come after one minute |
| The strip | When the marines land | They take Cayo Largo, and you can rearm there |
| The counterattack | 40 seconds and 3 minutes later | Two Wild Veprs, then two Brawlers. Hold for seven minutes |
| Isla Brava | After that | Five of six targets, a Buk and short-range defences, two Su-33s |

You win when Isla Brava is hit. You lose when the guns still fire after 30 minutes, three landing craft sink, five of the six landed vehicles
are lost, or *Resolute* sinks.

## What it needs

[New Maps](../../src/new-maps/README.md), which brings the map. Without it the mission can't be loaded.

## Changing it

Edit the tables at the top of `build.py` and run it, then commit both. `tests/check_mission.py` plays the objectives
through to every ending. The notes for [Bomber Intercept](../bomber-intercept/README.md#changing-it) hold here as well.
After changing a message, change it in `story.json` too and run `tests/check_story.py`.

- The landing craft stop just off the beach, and the marines appear there when the crossing is over. The game steers landing craft that are
  sent onto land to the nearest road, and Cayo Largo has none that leads anywhere.
- `CROSSING` has to be longer than the craft need. It assumes about 50 km/h.
