# Flagship wars

The game's own big wars, with everything this modpack adds. Each starts with light aircraft and grows, within one match,
to superweapons and weapons in orbit. They stand beside the game's own missions, which stay as they are. Nothing is saved
between matches.

| War | Made from |
| --- | --- |
| [Modpack Escalation](escalation/README.md) | Escalation |
| [Modpack Terminal Control](terminal-control/README.md) | Terminal Control |
| [Modpack Cold Front](cold-front/README.md) | Cold Front |

## How they are made

- The game's own missions are the game's files, and so is most of a finished war, so neither is in this repository. Take the originals out
  of your game with [`extract.py`](../../tools/mission-maps/extract.py) and put them into `data/stock/` here, as `Escalation.json` and so on.
  They were made for version 0.35.4. `FLAGSHIP_DATA` names another folder than `data`. The finished wars are written into it too.
- `flagship.py` has what the wars share: swapping the original's units for others, adding groups and fleets, and the phases.
- Each war's `build.py` holds its tables and writes the mission. `tests/check_flagship.py` checks them all: that every name
  resolves, that nothing appears inside something else, and that the phases come in order whether a side does well or not.

After a game update, replace the files in `data/stock/`, then run every `build.py` and the check.

## Rules for phases

- A phase begins when either side's score is high enough. Without that it begins after a while, and never within five
  minutes of the phase before it. A destroyed unit is worth the square root of its price in millions.
- The original's own objectives and victory conditions stay.
- What appears is spread over a minute or two, because many units at once make the game stutter. Units that haven't
  appeared yet cost next to nothing. Keep all of them together below 1,700, the most that was measured to run well.
- The game can't lift a ban on an aircraft or a weapon in the middle of a mission. What unlocks aircraft is rank, money
  and what the factories make.
