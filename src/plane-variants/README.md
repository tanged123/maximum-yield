# Plane Variants

Adds more versions of aircraft that are already in the pack. Each is a copy of an installed aircraft, made in memory at every start and
changed there. No file of the original's author is changed or included, and without the original its versions are left out.

| | Made from | Needs |
| --- | --- | --- |
| **Su-39 Frogfoot** (`MY_Su39`) | Su-25 Frogfoot | the Su-25, and [Looks](../looks) for its shapes and paint |
| **MiG-29K Fulcrum** (`MY_MiG29K`) | MiG-29SMT Fulcrum | the MiG-29SMT, and Looks for its paint |
| **P-220M Petunia** (`P220PrimroseM`) | P-220 Primrose | the P-220, and Looks for its shapes and paint |
| **F-4J Phantom II** (`MY_F4J`) | F-4E Phantom II | the F-4E, and Looks for its nose and paint |
| **Su-57M Felon** (`MY_Su57M`) | Su-57 Felon | the Su-57, and Looks for its nozzles and paint |
| **B-1R Lancer** (`MY_B1R`) | B-1B Lancer | the B-1B, and Looks for its nozzles and paint |
| **Su-34MP Fullback** (`MY_Su34MP`) | Su-34 Fullback | the Su-34, and Looks for its jammer and paint |
| **AC-48 Bustard** (`MY_AC48`) | UC-48 Bustard | the UC-48, and Looks for its guns' mounts and paint |
| **F-35B Lightning II** (`MY_F35B`) | F-35A Lightning II | the F-35A, the game's FS-20 Vortex, and Looks for its lift fan's doors and paint |
| **J-20S Weilong** (`MY_J20S`) | J-20A Weilong | the J-20A, Looks for its longer canopy, and [Drone Orders](../drone-orders) for its drones |

## Su-39 Frogfoot

The Su-25's tank hunter, also known as the Su-25TM.

| | Su-39 |
| --- | --- |
| Radar | 35 km, 60 degrees to each side, in a pod under the belly; the Su-25 has none |
| Sight | finds ground units up to 14 km away |
| Jammer | in the tail, strength 12 |
| Flares | 192 |
| Thrust | 10% more than the Su-25 |
| Weight | 900 kg more than the Su-25, and up to 21,500 kg with weapons |
| Weapons | the Su-25's, and packs of Vikhr, Kh-25ML, Kh-29T, Kh-31P, Kh-35U and Kh-58UShK |

It has the Su-25's cannon, armour and flight controls. The missiles come from the Ka-50 and the Eroge Weapon Pack; without those mods
it has the Su-25's weapons. Its Vikhr packs are the Ka-50's, with six tubes each. Liveries for the Su-25 fit it too.

Price, rank and the weapons it may select are in [`units/aircraft.toml`](../../units/aircraft.toml), like those of every aircraft. It hasn't
been flown in the game yet.

## MiG-29K Fulcrum

The MiG-29 for aircraft carriers.

| | MiG-29K |
| --- | --- |
| Short decks | a tail hook, flaps that lift 25% more, and a landing gear that damps 40% harder |
| Thrust | 9% more than the MiG-29SMT |
| Weight | 900 kg more than the MiG-29SMT, and up to 24,500 kg with weapons |
| Radar | 80 km |
| Weapons | the MiG-29SMT's |

## P-220M Petunia

Primeva's sea patrol plane, which hunts submarines and ships.

| | P-220M |
| --- | --- |
| Radar | 90 km all around, made for the sea, in place of the P-220's radar dish |
| Camera | finds ships and vehicles up to 15 km away |
| Weapons | the P-220's bays, and a second pair of pylons further out |
| Left out | the radar dish, the combined rear bay and the tail laser |

Its key begins like the P-220's, because that mod and our Looks know their aircraft by it.

## F-4J Phantom II

The Phantom that flew from aircraft carriers before the F-4E.

| | F-4J |
| --- | --- |
| Radar | 45 km, and it sees low aircraft better than the F-4E's |
| Landing gear | damps 20% harder |
| Weapons | the F-4E's without the cannon, the napalm and the anti-radar missiles |

The F-4E's mod runs the gear, hook and damage of this one too. It takes what hangs on the first station for its cannon, which is a missile here,
so `NavyPhantom` steps in at two of its methods. They are left alone for the F-4E.

## Su-57M Felon

The Su-57 with the engines that it was designed for.

| | Su-57M |
| --- | --- |
| Thrust | 18% more than the Su-57 |
| Radar | 75 km, half as far again as the Su-57 |
| Radar signature | 0.003, against 0.01 for the Su-57 and 0.0012 for the F-22E |
| Weapons | the Su-57's |

## B-1R Lancer

The B-1B made harder to find, as a missile carrier that also fights aircraft. The missiles are made for rails under a wing, so `Regional.cs` lets them drop out of
the doors before their motor starts. Inside the bays they add nothing to the signature or the drag.

| | B-1R |
| --- | --- |
| Thrust | 35% more than the B-1B, also with afterburner |
| Radar | 120 km |
| Radar signature | 0.02, against 0.1 for the B-1B and 0.01 for the Darkreach |
| Weapons | the B-1B's bays, or four long-range air-to-air missiles in each of the two front ones |

## Su-34MP Fullback

The Su-34 as a jammer that escorts strikes.

| | Su-34MP |
| --- | --- |
| Jammer | its own is 60% stronger, on twice the power, and its outer pylons take radar jamming pods |
| Left out | the two weapon bays |

The mods of the Su-57 and the B-1B know their aircraft by its key. `Macmillan.cs` shows them the original's key wherever they ask for it, for
our version only.

## AC-48 Bustard

A small gunship for short fields. Its guns look out of the left side, so it circles to the left around the target. Two sit in ball mounts, the howitzer in the door, which stays open.

| | AC-48 |
| --- | --- |
| Front gun | 30 mm, 450 shots a minute, up to 3 km, 500 rounds |
| Middle gun | 40 mm, 120 shots a minute, up to 4.5 km, 200 rounds |
| Rear gun | 105 mm howitzer in the left door, 10 shots a minute, up to 7 km, 40 rounds |
| Sight | finds ground units up to 12 km away |
| Flares | 120 |
| Left out | the cargo bay and the door guns |

## F-35B Lightning II

The F-35 that hovers, for small carriers.

| | F-35B |
| --- | --- |
| Hover | a lift fan behind the cockpit, two small jets in the wings and a nozzle that turns down, flown by the game's own code for the Vortex |
| Takeoff | 120 m |
| Fuel | 30% less than the F-35A |
| Turning | up to 7.5 g |
| Weapons | the F-35A's |

The lift is worked out from the Vortex's, scaled to its weight. It can't hover with a full load.

## J-20S Weilong

The J-20 with a second seat, whose pilot leads drones.

| | J-20S |
| --- | --- |
| Drones | up to four light or two heavy ones, twice as many as other fighters |
| Fuel | 8% less than the J-20A |
| Weapons | the J-20A's |

The J-20A's mod has ten plugins in one file. They know their aircraft by its key, so `Macmillan.cs` answers them too. They also
compare the weight of every part with a list and stop if one differs, so the second seat costs fuel and no weight.

None of these nine has been flown in the game yet.

## Settings

`BepInEx/config/tanged123.planevariants.cfg` has a switch for each aircraft. Everyone in a game needs the same ones.

## Log

- `Su-39 Frogfoot made from the Su-25 Frogfoot: ... kg empty` at the start, and a line like it for each of the others.
- `No Su-39 Frogfoot: ...` if one couldn't be made, with the reason.
- `The Su-39 Frogfoot lacks some weapons` if its pylons are different from what this expects.

## Add another one

1. Derive a class from `Variant` in a folder of its own, and add it to the list in `Plugin.cs`. `Roster` copies, lists and offers it.
2. Write its record in [`units/aircraft.toml`](../../units/README.md), with the original's `family` if the designations differ.
3. Give it its looks in [Looks](../looks), and its changes a section in `check/Check.cs`.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
check/run.sh <game folder> [<F4PhantomMod.dll> [<folder with the Su-57's and the B-1B's DLLs> [<F35A.Vector.dll> [<J-20 DLL> <folder with the plugins inside it>]]]]
```

`check/run.sh` makes each version's changes on a stand-in of its original, with the game's own classes, outside the game. It needs Mono.
With the F-4E's DLL it also tries the two methods that the F-4J changes, and with the others it tries every method that is shown another key.
