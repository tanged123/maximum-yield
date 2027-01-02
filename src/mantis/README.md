# Mantis

Finishes the MQ-53 Mantis and makes three more versions of it. The MQ-53 is a large, slow drone in the manner of the MQ-9 and the Global Hawk, for reconnaissance and strikes. Its mod
(MQ53 Mantis Experimental 0.0.29) is an unarmed flight prototype, as its own description says: it has no price, eyes, countermeasures, armour or
ready loadouts. This plugin adds them in memory, and builds the other versions from it there. The mod itself is not included and not changed. Without it, the plugin does nothing.

## What it is for

The pack's other drones are small fighters that fly with a jet. This one works alone. It climbs to medium height, stays there and looks.

- **You** fly it from a medium or large hangar, like the Q-4D.
- **The computer** circles with it at 3,000 m beside the last place where it had a target, or beside the nearest objective. The circle is
  6 km wide and lies 8 km nearer to home, so the place stays in view. It attacks what it finds and goes home without weapons or with
  little fuel. A radar that aims at it drives it down.
- **In the RTS mode** it is bought like any drone. "Patrol" gives it an area and a height, and such orders go before its own circling.

It isn't an escort, so the fighters' drone wingmen don't include it.

## What it gets

| | The mod | Here |
| --- | --- | --- |
| Top speed | 680 to 730 km/h | about 600 km/h, between the Cricket and the Brawler |
| Endurance | | about 1.5 hours at its slowest useful speed, 1 hour at cruise |
| G limit | 6 to 6.5 | 4.5 |
| Maximum weight | 4,500 kg, which left no weight for weapons | 6,000 kg: 900 kg of fuel and 1,500 kg of weapons |
| Camera | none | finds tanks at 18 km, trucks at 12 to 15 km |
| Laser | none | three targets, 15 km |
| Flares | none | 32, the Q-4D's |
| Armour (piercing/blast) | none | body 15/40, the rest 5/20 |
| Inner pylons | AGM-48 x2, ATP-1 x6 | also AGM-68, rockets, Eyeballs and bombs up to 540 kg |
| Outer pylons | AGM-48 x2 | also AGM-68, rockets, Eyeballs, IRM-S1 and bombs up to 290 kg |
| Landing gear | breaks at a touchdown of 3 m/s | stands 6 m/s |

It has no radar and no jammer. Price, rank and radar signature are in [`units/aircraft.toml`](../../units/aircraft.toml), like those of every aircraft.
The rockets in its belly, which shorten take-off and landing, are the mod's own.

Speed, endurance and landing strength come from sums with the game's formulas. It hasn't been flown yet.

## The family

| | What it is for | Who launches it |
| --- | --- | --- |
| **MQ-53N Sea Mantis** | Strikes at sea: folding wings, hook, ship radar, anti-ship missiles and torpedoes | Carriers and airbases, you or the computer |
| **RQ-53 Mantis** | Radar picket: 35 m wings, long-range radar, no weapons. The computer circles with it behind the front | Large hangars, you or the computer |
| **MQ-53L Mantis** | A third smaller, folding wings, a camera and two light missiles or rocket pods | The bays of the C-75, B-75, C-31F, Praetor and Bastion, and the AC-91 |

The N and the RQ are copies of the finished MQ-53. The L wears its shape over the game's Q-4D, whose drone orders, bay and flight it uses.
[Drone Orders](../drone-orders) leads it, [Modpack Balance](../modpack-balance) puts it on those aircraft and
[Palisade Fixes](../palisade-fixes) into the AC-91's hangars. If one version can't be built, the others stay.

## Looks

- **Nozzle and exhaust**: a small turbofan nozzle with depth and a turbine, and a faint hot shimmer behind it in place of the mod's dark smoke.
- **Liveries**: the hull and its small pieces take a livery in full, so one livery fits all four. [Livery Pack](../livery-pack) knows them.
- **Destruction**: wings, tail fins and the tail with the engine break off. Damaged parts show holes and soot, and fire starts at the break.

## Setting

`BepInEx/config/tanged123.mantis.cfg` has `Family`, which adds the three other versions after a restart, and `Circle Without A Target`. With the latter off, computer-flown ones fly low and go home after 15 seconds without
a target, like the game's other aircraft.

## Log

- `MQ-53 Mantis is finished: camera, laser, flares, armour, weapons, exhaust and paint fitted` at the start.
- `The MQ-53 goes without ...` names a part that didn't fit, and `The MQ-53 stays an unarmed prototype` a start that failed altogether.
- `The Mantis family has 3 of 3 variants: ...` at the start. `No MQ-53N ...` or the like names one that couldn't be built, with the reason.
- `The ... doesn't come apart` names one that stays whole when it is shot down.
- `MQ-53 Mantis has no target and circles ...` once for each computer-flown one.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
dotnet run --project check/rules
```

`check/rules` flies the circle with a simple model, drops the landing gear, folds the wings and cuts the shapes. `check/game/run.sh <game folder>` runs the circling on the
game's real pilots, outside the game. It needs `mono`, `mcs` and `dotnet`.
