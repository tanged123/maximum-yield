# Modpack Fjord Run

A grey morning on Hvitsund, for one player or co-op. Fly up a fjord below the enemy's radar, climb out at its head and strike the
airfield on the ice above it, before its anti-ship missiles are ready.

To install it by hand, copy the folder `Modpack Fjord Run` into
`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Missions`. The game lists it under **User** missions.

## How it plays

| | When | What |
| --- | --- | --- |
| The mouth | Within 4 km of it | The clock starts: 35 minutes |
| The bend and the head | Within 2.5 km of each | A corvette after the bend, two missile boats near the head |
| Storvidda | From the start | Five of six targets: three missile stores, two fuel tanks, the radar. Short-range defences only |
| The way out | When Storvidda is hit | Two EA-36s go for the southern missile site, two Rafale M come to meet you |
| Fighters | 20 seconds later | Two Su-57s and two MiG-29s from Midtisen |

You win when you reach the open sea after the strike. You lose when the clock runs out or *Resolute* sinks. Everything flies from the
carrier.

## What it needs

[New Maps](../../src/new-maps/README.md), which brings the map. Without it the mission can't be loaded.

## Changing it

Edit the tables at the top of `build.py` and run it, then commit both. `tests/check_mission.py` plays the objectives
through to every ending. The notes for [Bomber Intercept](../bomber-intercept/README.md#changing-it) hold here as well.
After changing a message, change it in `story.json` too and run `tests/check_story.py`.

- Three missile sites stand on the plateau, two to three kilometres behind the edge. By the map's own heights none of them sees an
  aircraft below 300 metres in the fjord, and each of them sees one at 1,500 metres. Moving a site changes that.
- The targets count from the start, so a player who comes another way doesn't fly for nothing.
