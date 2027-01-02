# Modpack Counterweight

A scenario for [Theater Command](https://github.com/tanged123/theater-command), the RTS mode: both sides want the airport of Kaizen, the floating city. For one player or co-op,
against an AI commander.

It needs Theater Command 0.36.11 or newer and [New Maps](../../src/new-maps/README.md). To install it by hand, copy the folder `Modpack Counterweight` into
`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Missions`. The game lists it under **User** missions.

## How it plays

| Minute | What happens |
| --- | --- |
| 0 | Each side has a float and an equal fleet. The airport belongs to nobody. |
| 6 | Your marines land at its west end, eight vehicles. |
| 9 | Eight enemy vehicles land at its east end. |
| 32 to 40 | Four more landing craft, with twelve vehicles, five tanks among them. |

Whoever holds the airport for 30 minutes in total wins. You also win by taking PALA Float, and lose if Republic Float falls. There is
no other limit.

The minutes come from distances and top speeds. Nobody has played it yet, so the money and the size of the attacks are first
guesses.

## How it works

- Landing craft are only what you see: they carry nothing. The vehicles appear on the coast road at the minute of the landing,
  unless four fifths of the craft have been sunk before. Your marines don't come if both of yours are sunk.
- The count is a chain of steps for each side: wait until it holds the airport, then wait a minute. A minute that has begun counts
  even if the airport is lost in it.
- The floats have no room for income buildings, and the land that New Maps adds beside them is empty at the start. `GC Base Income 50` pays each side as much as two of them.

What all scenarios share is in [`rts.py`](../rts.py), and [Countdown](../countdown/README.md) explains the rules and names that
Theater Command reads.

## Changing it

Edit the tables at the top of `build.py` and run it, then commit both. Vehicles must start on level ground and ships in deep
water; the places in the tables were measured on the map's own terrain. `tests/check_mission.py` plays the objectives through to
every ending. The radio story is `story.json`, which finds a message by its exact text, so run `tests/check_story.py` after
changing one.
