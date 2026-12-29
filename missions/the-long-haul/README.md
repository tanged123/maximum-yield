# Modpack The Long Haul

A scenario for [Theater Command](https://github.com/tanged123/theater-command), the RTS mode: a supply convoy has to get through the mountains of the Inverno map. For one player or co-op,
against an AI commander.

It needs Theater Command 0.36.11 or newer. To install it by hand, copy the folder `Modpack The Long Haul` into
`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Missions`. The game lists it under **User** missions.

## How it plays

| Minute | What happens |
| --- | --- |
| 0 | You hold Badlands, Primeva holds Kuria. Ten trucks and three escorts wait on the road, 32 km from Pathara, behind two roadblocks. |
| About 26 | Ten enemy vehicles reach Badlands. The radio warns you. |
| When both roadblocks are gone, or 40 | The convoy leaves. It needs about 45 minutes. |
| 18 after that | Twelve vehicles set off from the Kuria road. They reach Pathara about when the convoy does. |

You win when the trucks reach Pathara, or by taking Kuria. You lose if seven of the ten trucks are lost, if the convoy needs more than
75 minutes, or if Badlands falls.

The minutes come from distances and top speeds. Nobody has played it yet, so the money and the size of the attacks are first
guesses.

## How it works

- Units named `Convoy ...` can't be ordered by the player. That name is new in Theater Command 0.36.11.
- Pathara can't be captured until the convoy leaves. Then its defence is so high that only the trucks, with a capture strength
  to match, can open it. They must also outnumber the enemy's vehicles there.
- The trucks set off when the objective `Convoy on the road` starts, which is named in their waypoint.

What all scenarios share is in [`rts.py`](../rts.py), and [Countdown](../countdown/README.md) explains the rules and names that
Theater Command reads.

## Changing it

Edit the tables at the top of `build.py` and run it, then commit both. Vehicles must start on level ground and ships in deep
water; the places in the tables were measured on the map's own terrain. `tests/check_mission.py` plays the objectives through to
every ending. The radio story is `story.json`, which finds a message by its exact text, so run `tests/check_story.py` after
changing one.
