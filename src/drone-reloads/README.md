# Drone Reloads

Drones carried by an aircraft can be launched again after a reload or rearm. The game's and the other mods' files are
not touched.

## What was wrong

A weapon station launches its racks in order and remembers which one is next. When the game rearms missiles it moves
that marker back; for drones it does not. The drones reappeared and were counted, but the station still thought it had
launched them all: after 8 launches a C-31F showed "8 ready" and nothing came out. This is a bug in the game
(`WeaponStation.Rearm`), so it affected every aircraft with drones, with
[Ace Combat Reloads](https://github.com/tanged123/Ace-Combat-Style-Reloads-For-Nuclear-Option) and at an airbase alike.

The game also put a drone back on every empty rack when only one was due.

## What the plugin does

- A reload or rearm fills as many racks as were asked for, and each launch takes the next loaded rack.
- A rack is not refilled while its last drone is still sliding off.
- A drone destroyed on its rack is replaced by a new one once it has been launched and reloaded.

It covers every weapon built on the game's drone rack (`MountedUnit`): the Q-4D variants, FQ-102 Hydra and the ADF-11F's
drones, on any aircraft. Missiles, bombs and cargo work as before.

## Spare drones

With Ace Combat Reloads, an aircraft has 8 spares of each drone type, and a launched drone is replaced after 60 seconds.
Ace Combat Reloads itself goes by weight for weapons it doesn't know, which gave the Q-4D (A2A) 48 spares at 12 seconds.
Change both numbers in `BepInEx/config/tanged123.dronereloads.cfg`. An entry for one drone under `Per-weapon overrides` in
`AceCombatReloads.cfg` wins over them, and that mod's multipliers still apply.

A C-75 with the C-75 Mothership mod gets no such spares: it takes its drones back aboard and rearms them from its own supplies.

In multiplayer every player needs the plugin, with the same two numbers.

Each reload writes a line to `LogOutput.log`, such as `Q-4D (A2A): 1 back on the rack, 8 of 8 ready.`

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
```

`check/run.sh <game folder>` builds the plugin and runs it against the code of the installed game and Ace Combat Reloads,
outside the game. It needs `mono`, `mcs` and `dotnet`. It does not cover the drone's spawn or how the rack looks.
