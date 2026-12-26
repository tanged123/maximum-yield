# Vanilla Weapons

Ordinary modded weapons aim, guide and show like the game's own.

A few mods add messages on the screen or launch rules of their own to missiles that otherwise work like the game's. This
plugin takes those additions away. The mods' files stay as their authors made them.

## What changes

| Mod | Taken away | What happens now |
| --- | --- | --- |
| MiG-29, MiG-29SMT | "R-77 on datalink: keep the radar on", the R-27R's "hold the lock" and "lock lost" lines, the BEAM message | Only the game's own weapon display |
| MiG-29, MiG-29SMT | A gunsight ring, a mark where bombs and rockets land, a helmet sight (Ctrl+H) that picks targets | The game's gunsight and target selection |
| MiG-29, MiG-29SMT | Eight pairs of chaff per press, and special sums for whether chaff works for them | The game's chaff |
| MiG-29, MiG-29SMT | An R-27R without a target flies straight on and arms | The game's rule for a semi-active missile without a target |
| Eroge Weapon Pack: R-27R, R-27ER, R-24R, AIM-7M, PL-11, Sedjeel | They only launch at, and only follow, the first selected target, and only inside the radar's cone | The game's rule: the radar must reach the target, see it and not be jammed. Several targets can be shot at |
| Su-35S | Its R-27ER turns towards whoever jams it and keeps its lock through jamming | The game's rule for semi-active missiles: jamming breaks the lock |
| Su-35S | Flares that confuse heat-seeking missiles more than other aircraft's | The game's flares. It still carries 84 |

Range, speed, damage and price are not touched. Neither are the MiGs' and the Su-35S's cockpit screens, voices, warning tones, infrared search, fuel
readouts and drop tank keys, because those belong to the aircraft.

## What stays special on purpose

Weapons whose own behaviour is the point: superweapons and lasers, drones, torpedoes and the submarines' weapons, StarFront's
anti-satellite missile, the Vortex's AAM-98i (guided by datalink, then by heat) and the Huntsman's own visor. Warnings that
the game itself shows for its laser-guided weapons, such as NOT LASED, stay as well.

## Settings

`BepInEx/config/tanged123.vanillaweapons.cfg` has one switch each for the MiGs' display, the MiGs' chaff and R-27R, the
semi-active missiles, the Su-35S's R-27ER and its flares. They need a restart.

## How it works

At startup, after the mods it changes, the plugin removes their patches from the game's methods and stops their classes that
draw messages. `BepInEx/LogOutput.log` has one line for each part. When an update of a mod no longer has the parts, that mod
keeps its own ways and the log says so as an error.

Eroge's rules also covered two cases the game has no answer for: a semi-active missile on an aircraft without a radar, and one
whose launching aircraft is gone. The plugin keeps those two: the first doesn't launch, the second loses its target.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
check/game/run.sh <game folder>
```

`check/game` applies the installed mods' real patches outside the game, runs the plugin on them and looks at what is left. It
needs Mono. Run it again after an update of one of these mods.
