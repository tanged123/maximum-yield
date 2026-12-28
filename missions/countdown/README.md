# Modpack Countdown

A scenario for [Theater Command](https://github.com/tanged123/theater-command), the RTS mode: a planned war on the Heartland
map that ends after about eighty minutes at the latest. For one player or co-op, against an AI commander.

It needs Theater Command 0.36.10 or newer and Star Front. To install it by hand, copy the folder `Modpack Countdown` into
`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Missions`. The game lists it under **User** missions.

## How it plays

| Minute | What happens |
| --- | --- |
| 0 | You hold Agrapol. Your vanguard waits 13 km from Dustbowl, an enemy column drives there from 15 km away. The money is enough for a research lab or for more tanks. |
| About 23 | An attack down the centre reaches Dustbowl: 13 vehicles. The radio warns you ten minutes before. |
| About 36 | A second force, 14 vehicles, comes down the west coast to South Boscali. From minute 41 on, what is left of its second half drives on to Agrapol. |
| 50, or when K92 falls | A rocket appears in the far north-east, with air defences around it. It launches 30 minutes later. |

You win by destroying the rocket or by taking Maris Airport. You lose if the rocket launches or if Agrapol falls. In between,
the enemy's commander builds, researches and attacks as in any other match.

The minutes come from the length of the roads and the vehicles' top speeds. Nobody has played it yet, so the money and the size
of the attacks are first guesses.

## How it works

- The rules are mission tags that Theater Command reads, `RULES` in `build.py`. `GC Home` names the base each side must not lose.
- Vehicles named `Column ...` or `Site ...` are left alone by the enemy's commander and drive only where the mission sends them. Everything
  else Primeva has, the commander uses as it likes.
- A vehicle's second goal begins with the objective named in its waypoint. That is how half of the western column goes on to Agrapol.
- `GC Gas Export Terminal` in a building's name makes it an income building.
- The rocket is Star Front's `SF_PadRocket`, which only stands there. Its launch pad `SF_LaunchPad` must not be used here: it starts
  Star Front's own satellite race.
- Tanks need about 29 minutes from K92 to the rocket, so they are hardly in time. That is on purpose, and the briefing says so.

## Changing it

Edit the tables at the top of `build.py` and run it, then commit both. Vehicles must start on level ground; the places in the
tables were measured on the game's own terrain. `tests/check_mission.py` plays the objectives through to every ending. The radio
story is `story.json`, which finds a message by its exact text, so run `tests/check_story.py` after changing one.
