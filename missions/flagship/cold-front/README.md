# Modpack Cold Front

The game's Cold Front, the war for the whole of the Inverno Highlands, growing from light aircraft to rockets and satellites
in 25 to 70 minutes. Fly for either side, alone or together. You start at rank 1 with 55.9M.

To install it by hand, copy the folder `Modpack Cold Front` into
`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Missions`. The game lists it under **User** missions.

## The phases

The score is either side's own. The minutes count from the phase before.

| Phase | Begins at | What comes | Aircraft a side | Money for each pilot |
| --- | --- | --- | --- | --- |
| Opening | the start | The original's front, with half as many aircraft | 3 | |
| Armies | score 120, 5 to 12 min | Patriot, Hawk, S-300, S-75 and Buk batteries near the front; ten factories change to the pack's vehicles | 4 | 10M |
| Bombers | score 300, 5 to 12 min | Two B-1B with two F-15EX against two J-36 with two Su-57, the bombers with free-fall bombs; factories make those four types | 5 | 20M |
| Great guns | score 550, 5 to 14 min | A Stonehenge and an Antlion railgun a side, in a blizzard | 5 | 40M |
| Giants | score 900, 5 to 15 min | A flying fortress a side: an Aigaion with the Kottos for Boscali, one with the Gyges for Primeva; two XFA-27 against two XFA-33B; armoured columns; factories make one of those superplanes every 25 min | 6 | 80M |
| Orbit | score 1250, 5 to 15 min | Star Front's launch pads on the map's two launch complexes, each with a laser tower | 6 | 120M |

- NOWT's battle size setting raises the number of aircraft, as in the original. Income also grows with each phase.
- The original's reinforcements, which come once a side has 1462, bring some of the pack's vehicles.
- The original speeds up some aircraft factories at 1000 and 1462. That also holds for what they make here.
- Nuclear weapons unlock at the same scores as in the original: 755 for tactical and 1462 for strategic ones.
- There are no new fleets. The only sea on this map is behind Boscali's lines.

## How to win

As in the original, any one of these is enough:

- Capture the enemy's main airport.
- Destroy 6 of their critical targets: the aircraft factories, the ballistic missile launchers and the enrichment plant.
- Hold 20 of the 26 airfields. Each critical target destroyed lowers that number, down to 15.

The superweapons don't have to go, but Stonehenge and the enemy's Aigaion each have a marker and pay every pilot of your
side. [Modpack Escalation](../escalation/README.md#how-to-win) lists what helps against each threat. What differs here:

- Stonehenge North stands in the hills between Lahar Airbase and Helibase F11, Stonehenge South east of Kramenka Airport.
  The fire-control bunker is about 600 m from the gun. Valleys hide you from it.
- The laser towers reach the middle of the map wherever no mountain is in the way. They burn the flying fortresses, so the
  side that keeps its tower has the better end of the war.

## Changing it

Edit the tables at the top of `build.py` and run it, then run `tests/check_flagship.py`. Both need the [game's own mission](../README.md#how-they-are-made). What
[Modpack Escalation](../escalation/README.md#changing-it) says about phases, places and pads holds here too. This is the
largest of the wars, with up to about 1,670 units, so there is hardly room for more.

It needs the packs listed in `PACKS_IN` of `parts.py`, the Aerial Fleet of the Macmillan pack, Star Front and Stonehenge
Duel.
