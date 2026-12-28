# Modpack Before the Storm

A scenario for [Theater Command](https://github.com/tanged123/theater-command), the RTS mode: a race up the ice of the Hvitsund map before winter closes it. For one player or co-op,
against an AI commander.

It needs Theater Command 0.36.11 or newer and [New Maps](../../src/new-maps/README.md). To install it by hand, copy the folder `Modpack Before the Storm` into
`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Missions`. The game lists it under **User** missions.

## How it plays

| Minute | What happens |
| --- | --- |
| 0 | You hold Nordkapp on the coast, with a carrier group. Primeva holds Breen on the ice and Polaris Field on your flank. |
| About 20 | Nine vehicles from Polaris Field reach Nordkapp. The radio warns you twelve minutes before. |
| 30, 55, 72, 84 | The weather gets worse each time. |
| About 60 | Twelve vehicles come down the ice to Vestbreen. |
| 90 | The storm. Whoever holds Breen has won. |

You win if you hold Breen when the storm comes, or at once if you hold Breen and Polaris Field together. You lose if Breen isn't
yours at the end or if Nordkapp falls.

The minutes come from distances and top speeds. Nobody has played it yet, so the money and the size of the attacks are first
guesses.

## How it works

- `GC Objectives Win` leaves the decision to the mission's own goals, so that Primeva can lose Breen and take it back.
- At the end the mission asks once whether Boscali holds Breen. If the answer hasn't come after five seconds, it is no.
- By road it is 75 km from Nordkapp to Breen. That is on purpose, and the briefing suggests transports.

What all scenarios share is in [`rts.py`](../rts.py), and [Countdown](../countdown/README.md) explains the rules and names that
Theater Command reads.

## Changing it

Edit the tables at the top of `build.py` and run it, then commit both. Vehicles must start on level ground and ships in deep
water; the places in the tables were measured on the map's own terrain. `tests/check_mission.py` plays the objectives through to
every ending. The radio story is `story.json`, which finds a message by its exact text, so run `tests/check_story.py` after
changing one.
