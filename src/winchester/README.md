# Winchester

Computer-flown jets go home when they have fired all their missiles, bombs and rockets, instead of fighting on with the gun until
they're shot down. "Winchester" is radio talk for being out of weapons.

## Why they stayed

The game's pilots do fly home without ammunition, but a gun with rounds counts as ammunition. It can hit anything, so such a pilot
always found another target, turned in towards it, and died among missiles with a gun in hand.

## What it does

Fifteen seconds after its last launch, which is time to guide the missile in, a jet with empty racks gives up its target. It flies to
the nearest airbase that it can land at, low and at full power, and evades missiles on the way. 20 km out, the game's own landing
takes over, and the aircraft goes back into its side's stock. Ground Traffic queues it for the runway like any other.

These fight on:

- Aircraft that took off with nothing but a gun, or that still have a missile, bomb, rocket, laser or cargo.
- Attack planes with close support loadouts, such as the A-19 and the A-10, and gunships, jammers and radar planes. `UnitTables.cs` lists
  them, made from the [unit records](../../units/README.md).
- Helicopters and drones.
- Aces. Aces High sends them home itself.
- Everybody while no airbase is left to land at, because the game's pilots would bail out.

A jet with an order of the RTS mode is left to that mode, which rearms the player's aircraft and sends them out again. It can ask for
the same rule: `Winchester.Rule.IsSpent(Aircraft)`.

If Ace Combat Reloads gives the computer reloads in flight (`AffectAI`, off in this pack), nobody leaves, because empty racks fill up again.

`Enabled` in `BepInEx/config/tanged123.winchester.cfg` turns it off. In multiplayer, only the host needs it.

## In the log

| Line | Meaning |
| --- | --- |
| `Ready: jets without missiles go home` | It works with this version of the game |
| `Off: the game or another mod is different, ...` | It doesn't, and nothing was changed |
| `F-16M King Viper has no missiles left and goes home, 42 km` | One jet leaves the fight |

## Check

`src/winchester/check/game/run.sh <game folder>` runs the plugin on the code of an installed game: who leaves, who stays, and when it
lands. It needs `mono` and `mcs`.
