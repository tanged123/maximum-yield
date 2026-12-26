# Modpack Low and Slow

A helicopter mission over the Heartland at first light, for one player or co-op. A Primeva column drives down the valley
to take Maris Heliport. Only helicopters and slow aircraft are in stock, and you can fly again after being shot down.

To install it by hand, copy the folder `Modpack Low and Slow` into
`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Missions`. The game lists it under **User** missions.

## How it plays

| Stage | Starts | Against you | Ends |
| --- | --- | --- | --- |
| Hold point | At once | Nobody | Within 1.5 km of the hold point. Two AH-16N join you. |
| The column | On arrival | Two tanks and five light vehicles, one with missiles | All destroyed |
| Kiowas | 20 seconds later | Two OH-58G | Both down, or after 7 minutes |
| Dustbowl strip | Then | Guns, shoulder-fired missiles, and a radar site further south | Both depots and the ammunition destroyed |
| Wild Vepr | 45 seconds later | An SAH-24 | It is down, or after 10 minutes: you win |

You lose when three of the four vehicles that hold the heliport are gone.

With the Cold War SAM Pack in (see `PACKS_IN` in `parts.py`), the column has a Strela-10 and the strip a Shilka.
With the Jp.T Ground Units Pack, the column has a light truck with twin 23 mm guns, and the garrison an AFV8 with twin
30 mm guns.

## Changing it

Edit the tables at the top of `build.py` and run it, then commit both. `tests/check_mission.py` plays the objectives
through to a win and to a loss. The notes for [Bomber Intercept](../bomber-intercept/README.md#changing-it) hold here
as well.

Maris Heliport is not part of the map: the mission brings it, with the pad's `Airbase` set to its name. Everything on
the ground stands where one of the game's own missions has something, and the column takes the road from Convoy Attack.
