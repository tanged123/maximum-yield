# Modpack The Strait

A scenario for [Theater Command](https://github.com/tanged123/theater-command), the RTS mode: a war for the water between two islands on the Marisol map. For one player or co-op,
against an AI commander.

It needs Theater Command 0.36.11 or newer and [New Maps](../../src/new-maps/README.md). To install it by hand, copy the folder `Modpack The Strait` into
`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Missions`. The game lists it under **User** missions.

## How it plays

| Minute | What happens |
| --- | --- |
| 0 | You hold Marisol Main in the east, Primeva holds Isla Brava, 75 km away. Punta Ceniza and Cayo Largo belong to nobody. |
| 5 to 14 | Three landing craft and a patrol boat come from the north. Eight vehicles land near Punta Ceniza if they get through. |
| 20 to 34 | Four landing craft and a corvette come from the west. Eleven vehicles land and drive to Marisol Main. |
| 45 | A relief fleet of four ships sails for Isla Brava. It arrives 30 minutes later. |

You win by taking Isla Brava. You lose if the relief fleet arrives or if Marisol Main falls. Sinking all four ships stops the clock,
and then the war goes on without a limit.

The minutes come from distances and top speeds. Nobody has played it yet, so the money and the size of the attacks are first
guesses.

## How it works

- Landing craft are only what you see: they carry nothing. The vehicles appear on the coast road at the minute of the landing,
  unless four fifths of the craft have been sunk before.
- The second landing follows the map's sea lanes, because islands block the straight way.
- No road joins the islands. Theater Command's own commander never lands troops by sea, so both landings are the mission's.

What all scenarios share is in [`rts.py`](../rts.py), and [Countdown](../countdown/README.md) explains the rules and names that
Theater Command reads.

## Changing it

Edit the tables at the top of `build.py` and run it, then commit both. Vehicles must start on level ground and ships in deep
water; the places in the tables were measured on the map's own terrain. `tests/check_mission.py` plays the objectives through to
every ending. The radio story is `story.json`, which finds a message by its exact text, so run `tests/check_story.py` after
changing one.
