# Modpack Sky Carrier

Primeva's flying ship, the AC-91 Palisade, comes for the depot on Ashwood island, and you have to bring it down. For one
player or co-op, on Ignus Archipelago at sunrise, above broken cloud. You can fly again after being shot down.

**It needs the AC-91 by Leopodeo and [Palisade Fixes](../../src/palisade-fixes/README.md) 1.1.1.** Without the mod there is
no carrier, and the mission can't be won. None of the mod's files are in this repository.

To install it by hand, copy the folder `Modpack Sky Carrier` into
`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Missions`. The game lists it under **User** missions.

## How it plays

| Stage | Starts | Against you | Ends |
| --- | --- | --- | --- |
| Patrol | At once | Nobody | Within 7 km of the patrol point, 14 km west of the depot. Two F-15EX join you. |
| Picket | On arrival | Four MiG-29 | All down, or after 5 minutes |
| The carrier | 10 seconds later | The AC-91 with up to 24 drones at a time, and two Su-57. Two Rafale M join you, and every five minutes four more fighters. | The AC-91 shot down: you win |

You lose when eight of the depot's ten buildings are gone, or 40 minutes after the carrier appears.

The carrier fires at what Primeva has found. The mission shows it the fuel tanks after 20 seconds, the ammunition and the
radar after 10 minutes, and the workshops after 20 minutes. So the depot can't fall in the first 20 minutes, however badly
it goes.

The carrier circles 40 to 60 km west of the depot. From there its AGM-99 reach the depot, and its air defence missiles don't
reach aircraft that take off from Ashwood Air Base. Cliffline Airbase, in the north, is out of its reach altogether.

The five flights of helpers come from the AC-91's first two fights on the test range. The first took eleven minutes and about
30 friendly aircraft, while it used up all 48 drones and 100 missiles. The second, against what was left of them, took four.
The first flight of the mission itself was won in an F-15EX, about three minutes after the carrier appeared.

## Changing it

Edit the tables at the top of `build.py` and run it, then commit both. `tests/check_mission.py` plays the objectives
through to a win and to a loss, and checks the distances above. The notes for
[Bomber Intercept](../bomber-intercept/README.md#changing-it) hold here as well.
After changing a message, change it in `story.json` too and run `tests/check_story.py`.
