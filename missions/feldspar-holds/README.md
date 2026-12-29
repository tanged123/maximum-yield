# Modpack Feldspar Holds

A scenario for [Theater Command](https://github.com/tanged123/theater-command), the RTS mode: the city on the Ignus map is under siege for an hour. For one player or co-op,
against an AI commander.

It needs Theater Command 0.36.11 or newer. To install it by hand, copy the folder `Modpack Feldspar Holds` into
`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Missions`. The game lists it under **User** missions.

## How it plays

| Minute | What happens |
| --- | --- |
| 0 | You hold Feldspar and nothing else. Primeva holds Broken Atoll, Bifurca and Harmony Sands in the west. |
| 9 | First landing: six vehicles on the west shore. |
| 22 | Second landing: ten vehicles on the north-west shore. |
| 38 | Third landing: fourteen vehicles, on both sides of the city at once. |
| 50 | Your relief ships come into sight in the north-east. |
| 60 | Help arrives. |

You win by holding the airport for 60 minutes, or by taking Broken Atoll. You lose if the airport falls.

The minutes come from distances and top speeds. Nobody has played it yet, so the money and the size of the attacks are first
guesses.

## How it works

- Landing craft are only what you see: they carry nothing. The vehicles appear on the coast road at the minute of the landing,
  unless four fifths of the craft have been sunk before.

What all scenarios share is in [`rts.py`](../rts.py), and [Countdown](../countdown/README.md) explains the rules and names that
Theater Command reads.

## Changing it

Edit the tables at the top of `build.py` and run it, then commit both. Vehicles must start on level ground and ships in deep
water; the places in the tables were measured on the map's own terrain. `tests/check_mission.py` plays the objectives through to
every ending. The radio story is `story.json`, which finds a message by its exact text, so run `tests/check_story.py` after
changing one.
