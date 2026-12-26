# Rapid Dragon

The American way to launch cruise missiles from a cargo plane, beside Eroge Weapon Pack's Rapid Loong. A closed box of missiles
leaves by the ramp, hangs under a parachute with the open end down, and drops its missiles one after another. They unfold
their wings, start their engines and pull up.

Boxes are cargo. They are loaded in the game's cargo hold, in NOWT's cargo panel, next to vehicles and supplies. Rapid Loong's pallets
moved there too, and are no longer weapon racks.

| Aircraft | Rapid Dragon boxes that fit | Rapid Loong pallets that fit |
| --- | --- | --- |
| C-75 Mercator | 8 | 8 |
| MC-260 Chimera | 3 | 3 |
| JFD-28 Courier | 12 | 14 |
| C-31F, main bay | 14 | 16 |
| C-31F, lower deck | 1 | 2 |

A box holds nine missiles, weighs about 10 t and costs what its missiles cost: 13.5M with JASSM-ER for land targets, 18M with
LRASM for ships. It is paid for with the aircraft and refunded with it.

Select targets and fire: each press drops one pallet, and the targets are shared out among the pallets one after another. Drop from at
least 1,500 m. Computer-flown aircraft don't load pallets, because the game's AI doesn't use cargo as a weapon.

The sight of Cargo CCIP / CCRP Reticle, which shows where a crate would land, stays off while a pallet is next, because the missiles fly to
their targets by themselves.

Left out are the VL-49 and VL-85, which fly too low and slow for the drop, the KC-75, AC-75 and Bastion, which have no cargo hold, and the
small helicopters, whose cabins are narrower than a box.

It needs two mods, whose files it doesn't touch. Without one of them it does nothing.

- **Eroge Weapon Pack** (made for 0.3.6.1) does the drop: sliding out, parachute, release, and the box's marker on the map.
- **B-52J Stratofortress** (made for 0.9.2) has the missiles.

Modpack Balance, if installed, hides pallets with missiles that don't suit a plane's nation or strength.

## How it works

`DropSystem.cs` looks up the few parts of Eroge's code that are used. If one is missing, the plugin writes a warning and stops.
`Pallets.cs` makes a cargo unit of each pallet after Eroge has registered its racks, and takes those racks off the four planes. `Carriers.cs`
decides which plane's cargo list shows them, also on the C-31F, whose mod keeps a list of its own. The game charges all cargo alike, so
`Costs.cs` adds the price of the pallets wherever the game sums up a loadout. `Drop.cs` hangs the pallet in the hold and hands it to Eroge's
drop as it leaves the ramp.

The box is our own model, built from blocks when the game starts (`Crate.cs`). The missiles in it are the shapes that the B-52J
carries, taken from that mod in the running game.

The B-52J mod's files hold its weapons with the tail in front. The plugin turns the two missiles it uses round. If a later
version of the mod does that itself, nothing is turned. `Nose First` in `BepInEx/config/tanged123.rapiddragon.cfg` switches this off.

`BepInEx/LogOutput.log` lists the pallets with price, mass and size once they are in.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
check/run.sh <game folder>
model/run.sh <game folder> <folder>
```

`check/run.sh` hooks the plugin into the installed Eroge Weapon Pack outside the game. It checks how many pallets fit each hold, that the missiles
fit the boxes, and that prices and targets come out right. It can't show how a box looks or falls. `model/run.sh` writes the
model as `.obj` files. Both need Mono.
