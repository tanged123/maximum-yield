# RH-68 Sparrowhawk

An attack tiltrotor with a crew of two for rank 2, with the model from [Boscali Summer](https://github.com/GrabowMar/Boscali-Summer)
by GrabowMar. Once Blueprinter has loaded all its packs, the plugin copies the game's own VT-7 Vagrant in memory and dresses the copy:
hull, paint, engines, rotors, landing gear and doors are the Sparrowhawk's; physics, controls and hovering stay the VT-7's. The spinning rotors look and sound like the VL-49 Tarantula's. The VT-7 and the VL-49 stay as they were, and Boscali
Summer isn't needed.

| | RH-68 | SAH-46 Chicane | VT-7 Vagrant |
| --- | --- | --- | --- |
| Price, rank | 60M, rank 2 | 31M, rank 1 | 28.9M, rank 1 |
| Top speed | 600 km/h | 360 km/h | 1,060 km/h |
| G limit | 4.5 | 3 | 8 |
| Radar signature | 0.01 | 0.02 | 0.12 |
| Weapons | Gun, two side bays, belly bay, two pylons | Gun, two side bays, four pylons | Seven pylons |
| Key for missions and settings | `BS_RH68Sparrowhawk` | `AttackHelo1` | `VTOLTrainer1` |

So it gets there faster than any helicopter, and most of what it carries is hidden. It costs twice as much as one.

- **Rotors:** in the air the engines at the wingtips point where the VT-7's jets push. On the ground they stand up, and lean forward
  while it rolls, but never so far that the blades would touch the ground. They push hardest in the hover and weakly at speed, as
  rotors do. `model/speeds.py` works the top speed out with the game's formulas.
- **Losing a wingtip** stops that side's rotor. The lift comes from the VT-7's jets underneath, so it doesn't drop at once.
- **First-person cockpit:** the author's, without windows. The outside shows between thin frames, as if on screens, and four displays hold
  the VT-7's map or targeting camera, engines, weapons and flight data.
- **Gun:** the game's 20 mm turret does the shooting, out of sight. The gun of the model points where that one does.
- **Bays:** the weapons of the side bays hang on the doors and swing out with them.
- **Main wheels:** the legs pull in while they fold and turn about a slanted line, because the hull is hardly wider than a wheel is high.
  `model/wells.py` cuts the openings and makes the doors out of the same skin. The line in `Undercarriage.cs` comes from a search for a way
  that only leads through the opening.
- **Ready-made loadouts:** Stealth, Close support, Air to air and Bombing. Modpack Balance chooses them.
- **Left out:** the author's missile cells in the nose and four of the five paints.

It needs Blueprinter. It has no hotkeys, menus or messages of its own. If Boscali Summer is installed too, this one stays out and
says so in the log.

## Credit

The model, its paint and the idea are GrabowMar's. Boscali Summer's code is under the MIT licence
([copy](LICENSE-Boscali-Summer.txt)); how the landing gear is rebuilt and the balance marks come from it. **The model and the paint are
not covered by that licence and are not included here**, so what is in this repository builds a plugin without an aircraft until you
make the files from your own copy of the mod.

Changed: a smooth shoulder where the wing had left a gap behind the radar dish, rounder engines, paint drawn again in the author's
scheme, and other numbers and weapons. The stub wings are shorter, because in forward flight the author's reach into the rotors.

## The model

`model/export.py` turns the reworked model into the plugin's files. It needs numpy, scipy, Pillow, etcpak and meshoptimizer:

```
export SPARROWHAWK_WORK=<a folder with flat.pkl and paint/>
python3 model/export.py ../data
python3 model/cockpit.py <the mod's RH68Sparrowhawk.rh68 bundle> ../data
```

`flat.pkl` holds two lists of meshes, those with our paint and the rest, each as (name, material, corners, normals, places on the paint,
triangles), in metres on the aircraft. `paint/` holds `colour.png`, `relief.png` and `gloss.png` for the first list and the author's
`RH68_GearMech` pictures for the second.

`model/cockpit.py` reads the first-person cockpit from the author's own Unity bundle, which is packed into the end of
`BoscaliSummer.dll`. It also needs UnityPy. [shared/deck](../shared/deck) puts it into the copy.

| File, next to `Sparrowhawk.dll` | What it holds |
| --- | --- |
| `shapes.bin` | Every part in three levels of detail (85,000, 31,000 and 22,000 triangles), hinges, and the closed shapes that shots hit |
| `colour.bin`, `relief.bin`, `gloss.bin` | The paint, its seams, and how metallic and smooth it is |
| `metal-colour.bin`, `metal-relief.bin`, `metal-gloss.bin` | The same for the landing gear, the wells and the bays |
| `deck.bin`, `deck-*.bin` | The cockpit as its crew sees it (5,000 triangles), its instruments, and its paint |

## If something is wrong

The log (`BepInEx/LogOutput.log`) has lines from `RH-68 Sparrowhawk` at start-up. `RH-68 Sparrowhawk built in N ms` means that it
worked. `No RH-68 Sparrowhawk` says what is missing; the aircraft is then left out, and the rest of the game goes on as before.

## Files

| File | What it does |
| --- | --- |
| `Plugin.cs`, `Tiltrotor.cs` | Copies the VT-7, gives the copy its name and numbers, and enters it in the game's list |
| `Model.cs`, `Meshes.cs`, `Kit.cs`, `Paint.cs` | Reads the files and makes shapes and materials of them |
| `Airframe.cs`, `Detail.cs` | Takes the old surfaces off, hangs the new ones on parts and hinges, and picks the level of detail |
| `Undercarriage.cs` | The legs: where they stand, how they fold, and their doors |
| `Rotors.cs`, `TiltRules.cs`, `RotorLooks.cs` | Tilting engines, turning rotors and their sound |
| `Linkage.cs`, `SurfaceRules.cs` | Flaps, V-tail, gun and camera ball that follow the VT-7's systems, and hiding what is behind shut doors |
| `Handling.cs`, `SpeedRules.cs` | Thrust at each speed, drag, G limit, radar and heat |
| `Stores.cs` | Gun, bays, pylons and what fits them |
| `Pictures.cs` | Map icon and damage display, drawn from the model |
| `Hangars.cs` | Offers it wherever the VT-7 is offered |
| `../shared/` | Unpacking files and drawing outlines, shared with the YF-23 and the Nightjar. `deck/` holds the first-person cockpits |

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
dotnet run --project check
```

`check` tests everything that needs neither the game nor Unity: the reader, the tilting engines, the thrust and the flaps. With
`shapes.bin` as argument it checks that file too.
