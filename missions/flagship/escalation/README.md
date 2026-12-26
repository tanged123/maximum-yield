# Modpack Escalation

The game's Escalation, growing from light aircraft to rockets and satellites in 25 to 70 minutes. Fly for either side, alone
or together. You start at rank 0 with 45M.

To install it by hand, copy the folder `Modpack Escalation` into
`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Missions`. The game lists it under **User** missions.

## The phases

The score is either side's own. The minutes count from the phase before.

| Phase | Begins at | What comes | Aircraft a side | Money for each pilot |
| --- | --- | --- | --- | --- |
| Opening | the start | The original's front, with half as many aircraft | 2 | |
| Armies | score 100, 5 to 12 min | Patriot, Hawk, S-300, S-75 and Buk batteries; ten factories change to the pack's vehicles; convoys and fleets set off | 3 | 10M |
| Fleets | score 250, 5 to 12 min | Two warships and a submarine a side; factories make F-15EX, Rafale M, Su-57 and Su-33 | 4 | 20M |
| Great guns | score 450, 5 to 14 min | A Stonehenge and an Antlion railgun a side, in a storm | 4 | 40M |
| Giants | score 800, 5 to 15 min | The Aigaion, Kottos and Gyges for Primeva; the Yamato, Defiant and two escorts for Boscali; two X-02S against two CFA-44; armoured columns; factories make one of those superplanes every 25 min | 5 | 80M |
| Orbit | score 1100, 5 to 15 min | Star Front's launch pads, each with a laser tower | 5 | 120M |

- NOWT's battle size setting raises the number of aircraft, as in the original. Income also grows with each phase.
- The original's carrier groups and convoys come with the pack's ships and vehicles. The game picks one of several fleets.
- Nuclear weapons unlock at the same scores as in the original: 657 for tactical and 1321 for strategic ones.

## How to win

As in the original: destroy all of the enemy's critical factories, then sink the carrier that came with their fleet. The
superweapons don't have to go, but Stonehenge and the enemy's giant each have a marker and pay every pilot of your side.

| Threat | What helps |
| --- | --- |
| Stonehenge | It shoots only at players, not below 600 m and not within 12 km of your own airbases. Hills hide you too. Without its fire-control bunker, 900 m to the east, it fires half as often. |
| Aigaion fleet | It flies at 4,000 m, towards the front. The Kottos jams radar, so take it out first. |
| Submarines | Sonobuoys and MK 54 torpedoes, as in [Sub Hunt](../../sub-hunt/README.md). They carry torpedoes only. |
| Rockets | They stand on the pad for 7 minutes and climb for 5. The first carries a radar satellite. A side that loses half of its ballistic missile launchers can later launch a strike on an airbase. |
| Laser towers | They only burn large aircraft and ships, so come with a fighter. Neither can see the bay. |
| Satellites | Only the ASM-9A Mjolnir reaches them. |

## Changing it

Edit the tables at the top of `build.py` and run it, then run `tests/check_flagship.py`. Both need the [game's own mission](../README.md#how-they-are-made).

- The five phase lines hold when each begins, how many aircraft the game launches, the income and the money. The scores are
  a guess, based on the scores at which the original unlocks nuclear weapons.
- Places on land come from the game's own terrain. Move something only to ground that is known to be level.
- Star Front starts its race as soon as a pad exists. It launches from minute 25 of the mission on, so an early pad would
  fire at the same time in every match.
- The original's aircraft that stand on a carrier's deck start in the air here, because the new carriers have other decks.
- The submarines need their loadouts written out. Their standard ones can be nuclear.

It needs the packs listed in `PACKS_IN` of `parts.py`, the Aerial Fleet of the Macmillan pack, Star Front, Stonehenge Duel
and Submarine Fixes.
