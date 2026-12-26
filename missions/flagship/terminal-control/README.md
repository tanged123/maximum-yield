# Modpack Terminal Control

The game's Terminal Control, the war for the Ignus Archipelago, growing from light aircraft to rockets and satellites in 25
to 70 minutes. Fly for either side, alone or together. You start at rank 1 with 45M.

To install it by hand, copy the folder `Modpack Terminal Control` into
`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Missions`. The game lists it under **User** missions.

## The phases

The score is either side's own. The minutes count from the phase before.

| Phase | Begins at | What comes | Aircraft a side | Money for each pilot |
| --- | --- | --- | --- | --- |
| Opening | the start | The original's race for the airport, with half as many aircraft | 2 | |
| Armies | score 100, 5 to 12 min | Patriot, Hawk, S-300, S-75 and Buk batteries on six islands; ten factories change to the pack's vehicles | 3 | 10M |
| Fleets | score 250, 5 to 12 min | The Charles de Gaulle and the Type 004 Fujian with their escorts; a submarine a side; factories make F-16XL, F-35A, MiG-31B and J-20A | 4 | 20M |
| Great guns | score 450, 5 to 14 min | A Stonehenge and an Antlion railgun a side, in a storm | 4 | 40M |
| Giants | score 800, 5 to 15 min | The Aigaion, Kottos and Gyges for Boscali; the battleship Huaqing, the Orlan and two escorts for Primeva; two ADF-01 against two ADFX-02; armoured columns for the airport; factories make one of those superplanes every 25 min | 5 | 80M |
| Orbit | score 1100, 5 to 15 min | Star Front's launch pads, each on an island of its own with a cruiser off the coast | 5 | 120M |

- NOWT's battle size setting raises the number of aircraft, as in the original. Income also grows with each phase.
- The original's units stay as they are, its carriers too. What the pack adds comes on top.
- Nuclear weapons unlock at the same scores as in the original: 257 for tactical and 1120 for strategic ones.

## How to win

As in the original: take Feldspar International Airport, then hold every key airbase. If you sink the enemy's **first**
carriers and destroy their factories, 7 of the 11 are enough for Boscali and 9 for Primeva. The new carrier groups and the
superweapons don't have to go, but Stonehenge and the enemy's giant each have a marker and pay every pilot of your side.

[Modpack Escalation](../escalation/README.md#how-to-win) lists what helps against each threat. What differs here:

- Stonehenge West stands between Southgate Plaza and West Coast Landing, Stonehenge East just west of Opal Airport. The
  fire-control bunker is about 600 m from the gun.
- There are no laser towers. Over open sea they would burn the carriers that the war is about.

## Changing it

Edit the tables at the top of `build.py` and run it, then run `tests/check_flagship.py`. Both need the [game's own mission](../README.md#how-they-are-made). What
[Modpack Escalation](../escalation/README.md#changing-it) says about phases, places, pads and submarines holds here too.

It needs the packs listed in `PACKS_IN` of `parts.py`, the Aerial Fleet of the Macmillan pack, Star Front, Stonehenge Duel
and Submarine Fixes.
