# Vanilla Weapons

Ordinary modded weapons aim, guide, show and explode like the game's own.

A few mods add messages on the screen or launch rules of their own to missiles that otherwise work like the game's. This
plugin takes those additions away. The mods' files stay as their authors made them.

## What changes

| Mod | Taken away | What happens now |
| --- | --- | --- |
| MiG-29, MiG-29SMT | "R-77 on datalink: keep the radar on", the R-27R's "hold the lock" and "lock lost" lines, the BEAM message | Only the game's own weapon display |
| MiG-29, MiG-29SMT | A gunsight ring, a mark where bombs and rockets land, a helmet sight (Ctrl+H) that picks targets | The game's gunsight and target selection |
| MiG-29, MiG-29SMT | Eight pairs of chaff per press, and special sums for whether chaff works for them | The game's chaff, with the sums of [Chaff](../chaff/README.md) |
| MiG-29, MiG-29SMT | An R-27R without a target flies straight on and arms | The game's rule for a semi-active missile without a target |
| Eroge Weapon Pack: R-27R, R-27ER, R-24R, AIM-7M, PL-11, Sedjeel | They only launch at, and only follow, the first selected target, and only inside the radar's cone | The game's rule: the radar must reach the target, see it and not be jammed. Several targets can be shot at |
| Su-35S | Its R-27ER turns towards whoever jams it and keeps its lock through jamming | The game's rule for semi-active missiles: jamming breaks the lock |
| Su-35S | Flares that confuse heat-seeking missiles more than other aircraft's | The game's flares. It still carries 84 |

## Explosions

The game has one set of explosions for each size of warhead, with separate ones for the air, armour, ground, the sea's surface
and under water. When a modded warhead goes off, the plugin compares its explosions with the set for its yield and exchanges:

- explosions that a mod made itself, such as the CFA-44 micro-missile's orange dome or Aryx's 3000 kg glide bomb,
- missing ones,
- ones that are too small: Su-35S UPAB-1500B and Grom-2, Multi-Missile JDAM and SDB II, Huntsman Maul-P, Aryx 400 kg glide bomb,
  heavy rocket and R85, and the B-52J's nuclear weapons, whose clouds were those of 1 and 20 kt,
- ones that are too large, where that leaves the damage alone, such as the Zircon's air burst.

| Yield | Explosions of |
| --- | --- |
| 2 to 6 kg | SAM_IR1 |
| to 40 kg | AAM1 |
| to 200 kg | AGM_heavy, bombs bomb_125_1 |
| to 2 t | AShM1, bombs bomb500 |
| to 100 t | bomb_demolition |
| to 5 kt, to 70 kt, above | nuclearBomb1, CruiseMissile20kt, nuclearBomb1_strategic |

The yield itself is not changed. Above 200 kg, though, the game's blast comes with the explosion, and its small explosions have
none. So the too weak ones above did less damage than their data says, and now do what it says.

These keep their explosions: the ADF-01's fuel-air bomb, the Aerial Fleet's Nimbus, the F-4's napalm, and nuclear explosions that
a mod made itself. So do cluster bombs, drop tanks and solid rounds. A few small warheads and decoys with a large explosion
(ADM-160, ADM-15, Kh-59M, Kh-31AD, Kh-69 with bomblets) stay too, because the smaller one would take damage away. Motor flames and
smoke trails were compared as well: nearly all modded missiles already use the game's.

Range, speed, yield and price are not touched. Neither are the MiGs' and the Su-35S's cockpit screens, voices, warning tones, infrared search, fuel
readouts and drop tank keys, because those belong to the aircraft.

## What stays special on purpose

Weapons whose own behaviour is the point: superweapons and lasers, drones, torpedoes and the submarines' weapons, StarFront's
anti-satellite missile, the Vortex's AAM-98i (guided by datalink, then by heat) and the Huntsman's own visor. Warnings that
the game itself shows for its laser-guided weapons, such as NOT LASED, stay as well.

## Settings

`BepInEx/config/tanged123.vanillaweapons.cfg` has one switch each for the MiGs' display, the MiGs' chaff and R-27R, the
semi-active missiles, the Su-35S's R-27ER, its flares and the explosions. They need a restart.

## How it works

At startup, after the mods it changes, the plugin removes their patches from the game's methods and stops their classes that
draw messages. `BepInEx/LogOutput.log` has one line for each part. When an update of a mod no longer has the parts, that mod
keeps its own ways and the log says so as an error.

Eroge's rules also covered two cases the game has no answer for: a semi-active missile on an aircraft without a radar, and one
whose launching aircraft is gone. The plugin keeps those two: the first doesn't launch, the second loses its target.

Explosions are exchanged on the missile that goes off, because several mods only fit theirs after the launch. The log names each
weapon once with what was exchanged.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
check/game/run.sh <game folder>
```

`check/game` applies the installed mods' real patches outside the game, runs the plugin on them and looks at what is left. It
also checks that the explosions of the game's own weapons stay as they are. It needs Mono. Run it again after an update of one of these mods.
