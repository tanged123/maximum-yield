# KR-37 Rosomakha

A heavy jump jet with a crew of two for rank 3, with the model from [Boscali Summer](https://github.com/GrabowMar/Boscali-Summer) by
GrabowMar. Once Blueprinter has loaded all its packs, the plugin copies the game's own FS-20 Vortex in memory and dresses the copy:
hull, paint, nozzles, fans, landing gear and doors are the Rosomakha's; controls and hovering stay the FS-20's.
Weights, wings and engines grow to its size. The FS-20 stays as it was, and Boscali Summer isn't needed.

| | KR-37 | FS-20 Vortex | KR-67 Ifrit |
| --- | --- | --- | --- |
| Price, rank | 70M, rank 3 | 90M, rank 3 | 126M, rank 4 |
| Top speed at sea level | 1,370 km/h | 1,495 km/h | 1,500 km/h |
| G limit | 6.5 | 9 | 9 |
| Radar signature | 0.08 | 0.001 | 0.0015 |
| Weapons | Gun, 12 cells, 8 pylons, 2 rails | Gun, bays, pylons | Gun, bays, pylons |
| Straight up, full of fuel | with 1.5 t of weapons | with 1.8 t | no |
| Key for missions and settings | `BS_KR37Rosomakha` | `SmallFighter1` | `Multirole1` |

So it can fight from a small deck or a clearing, and a short run gets it off the ground with a full load. It pays for that by being slower
than the other jets of its rank, with wide turns, no stealth and one drive for all its fans.

- **Nozzles:** three slanted joints turn each engine's end down, as on the Yak-141. They follow the FS-20's nozzle. The hull
  ends in an arch over each of them and a narrow tail in between, so that they stand free in every position.
- **First-person cockpit:** the author's flight deck for two, with the FS-20's pages on its screens and four round instruments that work.
- **Lift fans:** four behind the cockpit, under louvres that open in the hover. When the part with the fans is lost, it can't hover.
- **Cells:** twelve small missiles stand in its back, each under a hatch that opens for the shot. The author's drones are left out.
- **Size:** `SizeRules.cs` holds how the FS-20 grows. `model/speeds.py` works out from it how fast it flies and what it lifts.
- **Ready-made loadouts:** Multirole, Air to air, Strike and Anti-ship, chosen by Modpack Balance, and one light enough to go
  straight up, with the tanks at 70%.
- **Left out:** the author's other paints, and the drones in its back.

It needs Blueprinter. It has no hotkeys, menus or messages of its own. If Boscali Summer is installed too, this one stays out and
says so in the log.

## Credit

The model, its paint and the idea are GrabowMar's. Boscali Summer's code is under the MIT licence
([copy](LICENSE-Boscali-Summer.txt)); the joints of the nozzles come from it. **The model and the paint are not covered by that licence
and are not included here**, so what is in this repository builds a plugin without an aircraft until you make the files from your own
copy of the mod.

Changed: one closed body with a round nose and smooth intakes in place of the author's boxes, wheel doors cut from that body, paint
drawn again in the author's scheme, and other numbers and weapons.

## The model

`model/export.py` turns the reworked model into the plugin's files. It needs numpy, scipy, Pillow, etcpak and meshoptimizer:

```
export ROSOMAKHA_WORK=<a folder with flat.pkl and paint/>
python3 model/export.py ../data
python3 model/cockpit.py <the mod's KR37Rosomakha.kr37-rosomakha bundle> ../data
```

`flat.pkl` holds two lists of meshes, those with our paint and the rest, each as (name, material, corners, normals, places on the paint,
triangles), in metres on the aircraft, with its doors shut and its legs down. `paint/` holds `colour.png`, `relief.png` and `gloss.png`
for the first list and the author's `KR37_GearMech` pictures for the second.

`model/cockpit.py` reads the first-person cockpit from the author's own Unity bundle, which is packed into the end of
`BoscaliSummer.dll`, and draws new dials that work. It also needs UnityPy. [shared/deck](../shared/deck) puts it into the copy.

| File, next to `Rosomakha.dll` | What it holds |
| --- | --- |
| `shapes.bin` | Every part in three levels of detail (75,000, 33,000 and 15,000 triangles), hinges, and the closed shapes that shots hit |
| `colour.bin`, `relief.bin`, `gloss.bin` | The paint, its seams, and how metallic and smooth it is |
| `metal-colour.bin`, `metal-relief.bin`, `metal-gloss.bin` | The same for the landing gear, nozzles, wells and fans |
| `deck.bin`, `deck-*.bin` | The cockpit as its crew sees it (21,000 triangles), its instruments, and its paint |

## If something is wrong

The log (`BepInEx/LogOutput.log`) has lines from `KR-37 Rosomakha` at start-up. `KR-37 Rosomakha built in N ms` means that it worked.
`No KR-37 Rosomakha` says what is missing; the aircraft is then left out, and the rest of the game goes on as before.

## Files

| File | What it does |
| --- | --- |
| `Plugin.cs`, `JumpJet.cs` | Copies the FS-20, gives the copy its name and numbers, and enters it in the game's list |
| `Model.cs`, `Meshes.cs`, `Kit.cs`, `Paint.cs` | Reads the files and makes shapes and materials of them |
| `Airframe.cs`, `Detail.cs` | Takes the old surfaces off, hangs the new ones on parts and hinges, and picks the level of detail |
| `Undercarriage.cs` | The legs: where they stand, how they fold, and their doors |
| `Linkage.cs`, `NozzleRules.cs`, `SurfaceRules.cs` | Nozzles, fans, louvres, flaps and tails that follow the FS-20's systems |
| `Handling.cs`, `SizeRules.cs` | Weights, wings, engines, G limit, radar and heat |
| `Stores.cs` | Gun, cells, pylons and what fits them |
| `Pictures.cs` | Map icon and damage display, drawn from the model |
| `Hangars.cs` | Offers it wherever the KR-67 is offered |
| `../shared/` | Unpacking files and drawing outlines, shared with the YF-23, the Nightjar and the Sparrowhawk. `deck/` holds the first-person cockpits |

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
dotnet run --project check
```

`check` tests everything that needs neither the game nor Unity: the reader, the nozzles' joints, the flaps, and that it can hover. With
`shapes.bin` as argument it checks that file too.
