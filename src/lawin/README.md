# FS-9B Lawin

A cheap strike jet with a crew of two for rank 2, after the FS-9B of [Boscali Summer](https://github.com/GrabowMar/Boscali-Summer) by
GrabowMar, with a new shape. Once Blueprinter has loaded all its packs, the plugin copies the game's own T/A-30 Compass in memory and
dresses the copy: hull, paint, wings, landing gear, canopy and cabin are the Lawin's; controls and engine scripts stay the T/A-30's. Every part gets its own weight, wing and drag. The T/A-30 stays as it was, and Boscali Summer isn't needed.

| | FS-9B | T/A-30 Compass | Su-25 Frogfoot |
| --- | --- | --- | --- |
| Price, rank | 30M, rank 2 | 21.8M, rank 1 | 34M, rank 2 |
| Speed at sea level | about 1,240 km/h | 1,060 km/h | 740 km/h |
| G limit | 8 | 9 | 7.5 |
| Radar | none | none | none |
| Weapons | 27 mm gun, 4 pylons, 2 rails | Gun, pylons | Gun, pylons |
| Runway, light and with 2.5 t | about 120 m and 280 m | 300 m | 500 m |
| Key for missions and settings | `BS_FS9BLawin` | `trainer` | `Su25_Frogfoot` |

It fills the place between the slow, armoured Su-25 and the JF-17: it gets to its target fast and gets away once its bombs are gone. It
pays for that with thin armour, few pylons and no radar, so it carries no missile that needs one.

- **Shape:** the nose slopes down so that both of the crew see the ground, the wings sit high to leave room for bombs, and the intakes
  lie under them.
- **First-person cockpit:** the author's, with eleven dials that work. The radar scope shows the T/A-30's map or its targeting camera, and the
  telephone at the windscreen its weapons and countermeasures.
- **Airbrake:** both ailerons rise together.
- **Engine:** the T/A-30 has two. Here they are the halves of one, side by side in one duct with one exhaust.
- **Numbers:** `PartRules.cs` holds what each part weighs and lifts. `model/speeds.py` works out from it how it flies.
- **Ready-made loadouts:** Strike, Close support, Bombing and Anti-ship, chosen by Modpack Balance.

It needs Blueprinter. It has no hotkeys, menus or messages of its own. If Boscali Summer is installed too, this one stays out and
says so in the log.

## Credit

The idea, the cabin, the landing gear, the exhaust, the gun and the colours are GrabowMar's. Boscali Summer's code is under the MIT
licence ([copy](LICENSE-Boscali-Summer.txt)). **The model and the paint are not covered by that licence and are not included here**, so
what is in this repository builds a plugin without an aircraft until you make the files from your own copy of the mod.

Changed: a new hull, canopy, wings and tail, paint drawn again in the author's colours, and other numbers and weapons.

## The model

`model/export.py` turns the reworked model into the plugin's files. It needs numpy, scipy, Pillow, etcpak and meshoptimizer:

```
export LAWIN_WORK=<a folder with flat.pkl and paint/>
python3 model/export.py ../data
python3 model/cockpit.py <the mod's FS9Lawin.fs9-lawin bundle> ../data
```

`flat.pkl` holds a list of meshes, each as (name, material, corners, normals, places on the paint, triangles), in metres on the aircraft,
with its doors shut and its legs down. `paint/` holds `colour.png`, `relief.png` and `gloss.png` for the hull and the author's
`FS9_Mech` and `FS9_Cockpit` pictures.

`model/cockpit.py` reads the first-person cockpit from the author's own Unity bundle, which is packed into the end of
`BoscaliSummer.dll`, and draws new dials that work. It also needs UnityPy. [shared/deck](../shared/deck) puts it into the copy.

| File, next to `Lawin.dll` | What it holds |
| --- | --- |
| `shapes.bin` | Every part in three levels of detail (93,000, 26,000 and 13,000 triangles), hinges, and the closed shapes that shots hit |
| `colour.bin`, `relief.bin`, `gloss.bin` | The paint, its seams, and how metallic and smooth it is |
| `metal-*.bin` | The same for the landing gear, exhaust and wheel wells |
| `cabin-*.bin` | The same for the cabin, seen from outside |
| `deck.bin`, `deck-*.bin` | The cockpit as its crew sees it (43,000 triangles), its instruments, and its paint |

Together they take about 57 MB of memory.

## If something is wrong

The log (`BepInEx/LogOutput.log`) has lines from `FS-9B Lawin` at start-up. `FS-9B Lawin built in N ms` means that it worked.
`No FS-9B Lawin` says what is missing; the aircraft is then left out, and the rest of the game goes on as before.

## Files

| File | What it does |
| --- | --- |
| `Plugin.cs`, `Striker.cs` | Copies the T/A-30, gives the copy its name and numbers, and enters it in the game's list |
| `Model.cs`, `Meshes.cs`, `Kit.cs`, `Paint.cs` | Reads the files and makes shapes and materials of them |
| `Airframe.cs`, `Detail.cs` | Takes the old surfaces off, hangs the new ones on parts and hinges, and picks the level of detail |
| `Undercarriage.cs` | The legs: where they stand, how they fold, and their doors |
| `Linkage.cs`, `SurfaceRules.cs` | Flaps, ailerons, tailplanes and rudder that follow the T/A-30's systems |
| `Handling.cs`, `PartRules.cs` | Weights, wings, fuel, engine, G limit and radar signature |
| `Stores.cs` | Gun, pylons, rails and what fits them |
| `Pictures.cs` | Map icon and damage display, drawn from the model |
| `Hangars.cs` | Offers it wherever the T/A-30 is offered |
| `../shared/` | Unpacking files and drawing outlines, shared with our other aircraft. `deck/` holds the first-person cockpits |

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
dotnet run --project check
```

`check` tests everything that needs neither the game nor Unity: the reader, the weight and balance with every load, and the surfaces.
With `shapes.bin` as argument it checks that file too.
