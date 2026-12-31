# XF-72 Nightjar

A hypersonic superplane for rank 7, with the model from [Boscali Summer](https://github.com/GrabowMar/Boscali-Summer) by GrabowMar.
Once Blueprinter has loaded all its packs, the plugin copies the game's own KR-67 Ifrit in memory and dresses the copy: hull, paint,
doors, flaps, fins, exhausts and the first-person cockpit are the Nightjar's; physics, controls and landing gear stay the KR-67's. The
KR-67 itself stays as it was, and Boscali Summer isn't needed.

| | XF-72 | FR-88 Peregrine | The other superplanes |
| --- | --- | --- | --- |
| Price, rank | 450M, rank 7 | 450M, rank 7 | 425M to 475M, rank 7 |
| Top speed | 5,250 km/h at 22 km, for as long as the fuel lasts | 2,400 km/h, 3,600 for 20 seconds | 2,120 to 2,950 km/h |
| Speed at sea level | 1,500 km/h | | |
| G limit | 6.5 | 7.5 | 7.8 to 19.5 |
| Radar signature | 0.0015 | 0.001 | 0.001 |
| Key for missions and settings | `BS_Nightjar` | `MY_FR88_Peregrine` | |

So it is the fastest by far and the worst in a fight. It is made to stay high: against aircraft, ground targets and satellites.

- **Speed comes with height.** Full throttle above 11 km and 1,800 km/h lights the scramjets. Then they burn for as long as there is
  fuel, also at half throttle, and hold more than 5,000 km/h between 18 and 31 km. Above 32 km the engines go out. Getting from
  take-off to full speed takes some five minutes, 235 km and half of the fuel. `model/speeds.py` works these numbers out with the game's formulas.
- **It cruises at Mach 4 at 30 km.** Up there it rides on its own shock wave: from 2,500 km/h and 20 km on, its wings count for more, so that
  it stays level with the nose 4 degrees up. Half throttle is enough, and without the afterburner half the fuel lasts for well over an hour.
- **Down low it is weak.** Below 9 km the turbines alone make it slower than most fighters. It needs 685 km/h to pull its 6.5 g, and at
  540 km/h it only pulls 4.1. At 5,000 km/h it turns 2.6 degrees a second. The take-off run is some 600 m.
- **Hard to see on radar, easy to see by its heat.** At full speed the hot skin shows to heat seekers four times as brightly.
- **Weapons:** missiles and bombs, all inside: two bays in the belly and one short range missile on each side. No gun, no pylons and no
  tail hook, and no speed at which the weapons are locked. The KR-67's nuclear bombs fit too. Modpack Balance adds two of the FS-41's
  AAM-45 Sabres for each large bay. Star Front Carriers puts one ASM-9A Mjolnir against satellites on its back, in place of the rear bay's load.
- **Ready-made loadouts:** Long range, Strike, Bombing, Anti-satellite and Air to air. Modpack Balance chooses them.
- **Cockpit:** the author's flight deck, with two side windows and no view straight ahead. The two large screens are the game's own radar
  map and flight display. The small ones show Mach, height, climb and the last minute's height, and engines, fuel, heat and whether
  the scramjets are lit. Three dials show climb, height and voltage. All other switches are for show.
- **Left out:** the author's cloak, rocket boosters and hypersonic missiles.

It needs Blueprinter. It has no hotkeys, menus or messages of its own. If Boscali Summer is installed too, this one stays out and
says so in the log.

## Credit

The model, its paint and the idea are GrabowMar's. Boscali Summer's code is under the MIT licence
([copy](LICENSE-Boscali-Summer.txt)); the ideas of doors that follow the KR-67's and of balance marks come from it. **The model and
the paint are not covered by that licence and are not included here**, so what is in this repository builds a plugin without an
aircraft until you make the files from your own copy of the mod.

Changed: values and drawing of the small screens, a dial for height instead of the rocket's seconds, new engine housings, intakes and exhausts, the KR-67's landing gear, and other numbers and weapons.

## The model

The scripts need numpy, scipy, numba, Pillow, etcpak and meshoptimizer:

```
export NIGHTJAR_WORK=<an empty folder>
cd model
python3 source.py <the mod's model file>
python3 paint.py <a folder with the mod's paint as pictures>
python3 export.py ../data
python3 deck.py <the mod's cockpit file> <a folder with its cockpit pictures> ../data
python3 flame.py ../data
```

| File, next to `Nightjar.dll` | What it holds |
| --- | --- |
| `shapes.bin` | Every part in three levels of detail (63,000, 13,000 and 7,000 triangles), hinges, and the closed shapes that shots hit |
| `colour.bin`, `relief.bin`, `gloss.bin` | The paint, the seams between the heat tiles, and how metallic and smooth they are |
| `deck.bin` | The flight deck, 49,000 triangles, joined by material |
| `deck-*.bin` | Its pictures, about 23 MB of graphics memory |
| `flame.bin`, `flame-sheets.bin` | The scramjets' flame, made by the FR-88's script |
| `plates.bin` | The two small screens without their values, and the signs to write those with |

## If something is wrong

The log (`BepInEx/LogOutput.log`) has lines from `XF-72 Nightjar` at start-up. `XF-72 Nightjar built in N ms` means that it worked.
`No XF-72 Nightjar` says what is missing; the aircraft is then left out, and the rest of the game goes on as before.

## Files

| File | What it does |
| --- | --- |
| `Plugin.cs`, `Superplane.cs` | Copies the KR-67, gives the copy its name and numbers, and enters it in the game's list |
| `Model.cs`, `Meshes.cs`, `Kit.cs`, `Paint.cs` | Reads the files and makes shapes and materials of them |
| `Airframe.cs`, `Detail.cs` | Takes the old surfaces off, hangs the new ones on parts and hinges, and picks the level of detail |
| `Linkage.cs`, `SurfaceRules.cs` | Doors, flaps and fins that follow the KR-67's |
| `Handling.cs`, `HighSpeed.cs`, `SpeedRules.cs` | Engines, G limit and radar, the scramjets, the thrust at each height and the heat |
| `ScramFlame.cs`, `../peregrine/FlameSheets.cs` | The scramjets' flame |
| `Stores.cs` | The bays and what fits them |
| `Pictures.cs` | Map icon and damage display, drawn from the model |
| `Hangars.cs` | Offers it wherever the KR-67 is offered. Airfield Limits then takes it off the ships |
| `../shared/` | Unpacking files and drawing outlines, shared with the YF-23 |

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
dotnet run --project check
```

`check` tests everything that needs neither the game nor Unity: the reader, the speeds, the heat and the flaps. With `shapes.bin` as
argument it checks that file too.
