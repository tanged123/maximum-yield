# Modpack Fleet Duel

Two carrier groups of modded ships in the south of Ignus Archipelago, for one player or co-op. You fly from the
supercarrier Resolute or from Ashwood Air Base, and you can fly again after being shot down. Land-based jets are at
Ashwood only (see [Airfield Limits](../../src/airfield-limits/README.md#ships)).

To install it by hand, copy the folder `Modpack Fleet Duel` into
`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Missions`. The game lists it under **User** missions.

## The fleets

| | Yours | Theirs |
| --- | --- | --- |
| Carrier | Aryx supercarrier *Resolute* | Type 004 *Taihang* |
| Battleship | *Missouri* | *Yamato* |
| Escorts | *Ticonderoga*, *Gravely*, *Takanami*, *Constellation*, *Mogami* | Type 055, 052D, 054B, 056A and Project 956EM |

## How it plays

You win when *Taihang* and three of its six escorts are sunk. You lose when *Resolute* sinks. The fleets start 80 km
apart and sail towards each other.

Coming within 6 km of the picket point brings two Rafale M for you and two Su-33 for them. Four minutes later two J-36
with anti-ship missiles go for *Resolute*, and after nine minutes an ekranoplan comes up behind it.

With the Cold War Naval Pack in (see `PACKS_IN` in `parts.py`), the nuclear cruiser *Frunze* and the destroyer *Sarych*
arrive once Primeva has lost two escorts. You must then sink *Frunze* as well.

## Changing it

Edit the tables at the top of `build.py` and run it, then commit both. `tests/check_mission.py` plays the objectives
through to a win and to a loss. The notes for [Bomber Intercept](../bomber-intercept/README.md#changing-it) hold here
as well.

- The balance assumes the Ship Damage plugin. Without it *Yamato* needs 57 anti-ship missiles instead of about 19.
- Ships stand where the game's own Carrier Duel or the older Armada Duel mission has some, so the water is deep enough.
