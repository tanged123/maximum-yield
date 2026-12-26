# Modpack Bomber Intercept

A mission on Ignus Archipelago at dusk, for one player or co-op. B-1Bs are on their way to burn the fuel depot on
Ashwood island, and you are the interceptor. You can fly again after being shot down.

To install it by hand, copy the folder `Modpack Bomber Intercept` into
`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Missions`. The game lists it under **User** missions.

## How it plays

| Stage | Starts | Against you | Ends |
| --- | --- | --- | --- |
| Patrol | At once | Nobody | Within 7 km of the patrol point, 14 km west of the depot. Two F-15EX join you. |
| Sweep | On arrival | Two MiG-31B | Both down, or after 5 minutes |
| Raid | 8 seconds later | Two B-1B high from the west with two Su-57; a minute later two B-1B low from the south-west | All four bombers down, or after 10 minutes |
| Nosferatu | 15 seconds later | A CFA-44 with two Su-57 | The CFA-44 down, or after 10 minutes: you win |

You lose when six of the eight depot targets are gone. The time limits are there so that an enemy who runs for home
cannot stop the mission.

## Changing it

Edit the tables at the top of `build.py` and run it, then commit both. `tests/check_mission.py` checks that the two
match, that every name exists, and plays the objectives through to a win and to a loss.

- A loadout needs exactly one entry per weapon station, or the game silently uses the aircraft's default.
- Primeva needs an airbase. Without one, the game makes its pilots eject when they run out of targets.
- An AI pilot without a target flies to its side's nearest active objective. That is why Primeva has an objective of
  its own for the depot.
- What you can fly, your starting rank and your money are in the tables under "what you can fly".
  [The overview](../README.md) compares all missions and says how it works.
- Both sides' AI aircraft limit is 0, so the game launches nothing on its own. NO Aces High can still send an ace.
