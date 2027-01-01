# UC-48 Bustard

A small transport with two propellers for rank 1, with the model from [Boscali Summer](https://github.com/GrabowMar/Boscali-Summer) by
GrabowMar. Once Blueprinter has loaded all its packs, the plugin copies the game's own CI-22 Cricket in memory and dresses the copy:
hull, paint, propellers, landing gear and ramp are the Bustard's; controls, propeller and engine scripts stay the CI-22's. Every part gets its own weight, wing and drag. The CI-22 stays as it was, and Boscali Summer isn't needed.

| | UC-48 | CI-22 Cricket |
| --- | --- | --- |
| Price, rank | 25M, rank 1 | 11.5M, rank 0 |
| Speed at sea level | about 495 km/h | 510 km/h |
| Runway, light and with 6 t | about 90 m and 310 m | 100 m |
| G limit | 4 | 6.5 |
| Weight empty | 6,640 kg | 3,100 kg |
| Hold | 6.5 t, 1.8 × 1.7 × 5.3 m | none |
| Key for missions and settings | `BS_UC48Bustard` | `COIN` |

It brings supplies or a small vehicle to a field that is too short for the C-75, faster than a helicopter. It is slow for a plane, hardly
armoured, and can't take a tank.

- **Hold:** the game's own cargo bay. The ramp and the door above it open for a load, on the ground and in the air.
- **Door guns:** 12.7 mm or 40 mm grenades, one at each side door. The doors slide open when guns are fitted.
- **Pylons:** four, for gun pods, rockets, one light missile each, or a jammer.
- **Landing gear:** fixed. The key for the gear does nothing.
- **Small propellers:** eight along the wing stand out when the flaps are down, turn with the throttle, and fold away otherwise. They are only seen: `PartRules.cs`
  counts what they add as part of the flaps.
- **First-person cockpit:** the author's, for two side by side. The yokes, pedals, throttles and dials on both sides work, and the screen
  between them shows the CI-22's map with its weapons, or its targeting camera.
- **Numbers:** `PartRules.cs` holds what each part weighs and lifts. `model/speeds.py` works out from it how it flies.
- **Left out:** the author's other paints.

It needs Blueprinter. It has no hotkeys, menus or messages of its own. If Boscali Summer is installed too, this one stays out and
says so in the log.

## Credit

The model, its paint and the idea are GrabowMar's. Boscali Summer's code is under the MIT licence
([copy](LICENSE-Boscali-Summer.txt)). **The model and the paint are not covered by that licence and are not included here**, so what is
in this repository builds a plugin without an aircraft until you make the files from your own copy of the mod.

Changed: the paint drawn again at a higher resolution in the author's pattern, a rounded tail end, and other numbers and weapons.

## The model

`model/export.py` turns the reworked model into the plugin's files. It needs numpy, scipy, Pillow, etcpak and meshoptimizer:

```
export BUSTARD_WORK=<a folder with shape.pkl and paint/>
python3 model/export.py ../data
python3 model/cockpit.py <the mod's UC48Bustard.uc48-bustard bundle> ../data
```

`shape.pkl` holds a list of meshes, each with its name, place, corners, normals, places on the paint and triangles by material, in metres
on the aircraft, with its doors shut. `paint/` holds `colour.png` and the author's other `UC48_` pictures.

`model/cockpit.py` reads the first-person cockpit from the author's own Unity bundle, which is packed into the end of
`BoscaliSummer.dll`, and draws new dials that work. It also needs UnityPy. [shared/deck](../shared/deck) puts it into the copy.

| File, next to `Bustard.dll` | What it holds |
| --- | --- |
| `shapes.bin` | Every part in three levels of detail (77,000, 29,000 and 12,000 triangles), hinges, and the closed shapes that shots hit |
| `colour.bin`, `relief.bin`, `gloss.bin` | The paint, its seams, and how metallic and smooth it is |
| `metal-*.bin` | The same for the landing gear, propellers, ramp and flap tracks |
| `cabin-*.bin` | The same for the cabin, seen from outside, and the hold |
| `deck.bin`, `deck-*.bin` | The cockpit as its crew sees it (25,000 triangles), its instruments, and its paint |

## If something is wrong

The log (`BepInEx/LogOutput.log`) has lines from `UC-48 Bustard` at start-up. `UC-48 Bustard built in N ms` means that it worked.
`No UC-48 Bustard` says what is missing; the aircraft is then left out, and the rest of the game goes on as before.

## Files

| File | What it does |
| --- | --- |
| `Plugin.cs`, `Transport.cs` | Copies the CI-22, gives the copy its name and numbers, and enters it in the game's list |
| `Model.cs`, `Meshes.cs`, `Kit.cs`, `Paint.cs` | Reads the files and makes shapes and materials of them |
| `Airframe.cs`, `Detail.cs` | Takes the old surfaces off, hangs the new ones on parts and hinges, and picks the level of detail |
| `Propellers.cs` | Two engines and two propellers out of the CI-22's one of each |
| `Undercarriage.cs`, `FixedGear.cs` | The legs and wheels, and why the gear never folds |
| `Linkage.cs`, `SurfaceRules.cs` | Flaps, spoilers, rudders, small propellers and side doors that follow the CI-22's systems |
| `Handling.cs`, `PartRules.cs` | Weights, wings, fuel, engines, G limit and radar |
| `Stores.cs` | Hold, door guns, pylons and what fits them |
| `Pictures.cs` | Map icon and damage display, drawn from the model |
| `Hangars.cs` | Offers it wherever the CI-22 is offered |
| `../shared/` | Unpacking files and drawing outlines, shared with our other aircraft. `deck/` holds the first-person cockpits |

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
dotnet run --project check
```

`check` tests everything that needs neither the game nor Unity: the reader, the weight and balance with every load, and the flaps. With
`shapes.bin` as argument it checks that file too.
