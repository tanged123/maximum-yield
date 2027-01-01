# Mission Wingmen

Wingmen that one of the modpack's missions gives you stay with you and keep fighting, until they are out of weapons or fuel.

## Why they left

The game's pilots fly to an objective only until they meet their first enemy. After that, a pilot who has no target for 15
seconds flies to the nearest airbase, lands, and is gone for good. That suits the game's own big battles, which launch new
aircraft all the time. Our missions come in waves, so two Little Owls went home between the first wave and the second.

## What it does

A wingman without a target takes a place between you and the nearest objective on your map, at about your height: at most
3 km ahead of you in a helicopter, 15 km in a jet. There it circles until the next enemy comes. Two wingmen circle opposite
ways. While no player on its side has an aircraft, it flies to the nearest objective, as the game's pilots do at the start.

Everything else stays the game's own: what a wingman attacks and with what, how well it flies, and that it goes home
without weapons or with little fuel. It isn't rearmed.

It applies to armed aircraft that a mission named "Modpack ..." placed on a side with players. Transports, enemies, aces,
the game's own missions and the RTS mode are left alone.

`Enabled` in `BepInEx/config/tanged123.missionwingmen.cfg` turns it off. In multiplayer, only the host needs it.

## In the log

| Line | Meaning |
| --- | --- |
| `Ready: wingmen in the modpack's missions stay in the fight` | It works with this version of the game |
| `Off: the game is different, ...` | It doesn't, and nothing was changed |
| `Owl 2: attacks ... with ..., 4.1 km, 12 of 16 missiles, bombs and rockets left` | A new target |
| `Owl 2: no target, ...` | It takes its place near you |
| `Owl 2: goes home, ..., fuel 20 %` | It leaves, with what it has left |

## Checks

- `dotnet run --project src/mission-wingmen/check/rules` flies simulated wingmen round standing and moving players.
- `src/mission-wingmen/check/game/run.sh <game folder>` runs the plugin on the code of an installed game: who goes home
  and who stays. It needs `mono` and `mcs`.
