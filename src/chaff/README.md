# Chaff

Older jets carry chaff, flown by the player or by the computer. It helps against radar missiles, much more against old ones than against
modern ones, and always less than ECM.

The game has working chaff, but none of its aircraft carry any. In the modpack only the MiG-29 and the MiG-29SMT came with it.

## Who carries it

| Aircraft | Bundles |
| --- | --- |
| MiG-21K, F-4E Phantom II | 60 |
| Su-25, Su-33, Mirage 4000 | 90 |
| A-10E | 120 |
| B-52J | 180 |
| MiG-29, MiG-29SMT | What their mods give them |

These are real, older designs that aren't stealthy. Each has `chaff = <bundles>` in [`units/aircraft.toml`](../../units/aircraft.toml), and
`tools/units/build.py` writes them into `UnitTables.cs`. The bundles are the game's own and leave in pairs, every half second, where the
flares do. Their look, sound and symbol come from the MiG-29, so without that mod the other jets go without chaff.

It is one more countermeasure to select, after flares and ECM, on the game's usual keys. Rearming fills it up.

## What it does

A radar missile loses an aircraft whose echo is too weak. That happens when the aircraft flies across the missile's path, because then the
echo doesn't stand out from the ground by its speed. ECM takes a fixed amount off the echo, which makes this easier. Here chaff does the same:

| | Taken off the echo |
| --- | --- |
| ECM of these jets | 7 to 10 |
| Chaff against a semi-active missile (R-27R, AIM-7M, StratoLance R9) | 6.5 |
| Chaff against a missile with its own radar (AAM-29, R-77, AIM-120) | 2.5 |

- Chaff alone can shake off an old missile, with a narrower margin than ECM. Alone it hardly ever shakes off a modern one.
- Chaff and ECM add up, so chaff is worth using on top.
- Flying straight at a missile or away from it, neither helps.
- Two pairs make a full cloud, which counts for two seconds. More bundles at once don't do more.
- Radars of aircraft, ships and the ground aren't fooled, and missiles that follow heat or a radar's signal aren't either.

The game's own sums are switched off. They blind a missile for a moment per bundle, trouble missiles with their own radar more than old ones,
and never touch the AAM-36.

**The computer** turns across a missile's path and switches its ECM on. With chaff aboard it now releases that too. Before, an AI MiG-29 took
chaff instead of its ECM, because the game picks the first countermeasure by name.

The numbers come from the game's code and from sums, not yet from flights.

## Setting

`BepInEx/config/tanged123.chaff.cfg` has `Enabled`. Off: only the MiG-29s carry chaff, with the game's rules.

## Log

`On: chaff for 7 older jets and the MiG-29s` at the start, and `... carries 60 bundles of chaff` the first time each of them appears.
`Off: the game is different in this version` and `No chaff for the older jets` name what is missing.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
dotnet run --project check/rules
```

`check/game/run.sh <game folder>` runs the plugin on the game's real code, outside the game. It needs `mono`, `mcs` and `dotnet`. It doesn't
show how the chaff looks or how a whole missile flight ends.
