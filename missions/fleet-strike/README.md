# Modpack Fleet Strike

An invasion fleet of modded ships lies at anchor west of Ashwood, and you sink it group by group. For one player or
co-op. The base is close enough to rearm, and you can fly again after being shot down.

To install it by hand, copy the folder `Modpack Fleet Strike` into
`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Missions`. The game lists it under **User** missions.

## How it plays

| Stage | Starts | Ships | Ends |
| --- | --- | --- | --- |
| Entry point | At once | None | Within 6 km of the entry point. Two Rafale M join you, and the clock starts. |
| The screen | Then | Cruiser *Liren*, a frigate, a corvette, two missile boats | Four of the five sunk |
| The convoy | Then, with two Su-33 | Two supply ships, two destroyers, a frigate | Four of the five sunk |
| The flagship | Then, with two Su-57 against you and two B-1B for you | Battleship *Super Alsace*, a battlecruiser, a destroyer, a frigate | *Super Alsace* sunk: you win |

You lose if *Super Alsace* still floats 45 minutes after the entry point.

With the Cold War Naval Pack in (see `PACKS_IN` in `parts.py`), a Sarych destroyer guards the convoy and an Atlant
cruiser replaces the frigate beside the flagship.

## Changing it

Edit the tables at the top of `build.py` and run it, then commit both. `tests/check_mission.py` plays the objectives
through to a win and to a loss. The notes for [Bomber Intercept](../bomber-intercept/README.md#changing-it) hold here
as well.

- The balance assumes the Ship Damage plugin. With it *Super Alsace* takes about 8 anti-ship missiles, without it 15.
- Only one group is on the map at a time, plus whatever is left of the ones before, to keep the frame rate up.
