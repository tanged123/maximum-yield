# F-15E Strike Eagle and F-15D Eagle

Two F-15s next to the F-15EX/MTD of the Macmillan pack: a strike version, and a plain one without its conformal tanks.

They need the F-15EX/MTD (`BepInEx/plugins/Macmillan-Jets/F15EX.MTD.dll`, made for version 1.2.23). When the game
starts, the plugin copies that finished aircraft in memory twice and changes the copies: physics, hinges, landing gear,
engine scripts and the pilot's own view of the cockpit stay, everything seen from outside comes from another model. None
of the F-15EX's files are changed or included here.

| | F-15E Strike Eagle | F-15D Eagle | F-15EX/MTD |
| --- | --- | --- | --- |
| Key for missions and settings | `F15E_StrikeEagle` | `F15C_Eagle` | `F15EX_MTD` |
| Price, rank | 95M, rank 4 | 75M, rank 3 | 115M, rank 4 |
| Empty weight, fuel | 14,900 kg, 7,300 kg | 12,973 kg, 6,100 kg | 16,100 kg, 7,500 kg |
| Thrust of each engine, with afterburner | 68 kN, 114 kN | 65 kN, 106 kN | 71 kN, 121 kN |
| Radar range | 45 km | 40 km | 50 km |
| Radar signature | 0.75 | 0.7 | 0.6 |
| Conformal tanks, targeting pods | Yes | No | Yes |
| Thrust vectoring, canards | No | No | Yes |

The plain one was a single-seat F-15C at first and kept that key, so that missions and settings go on working. The AI may
fly both like any other ordinary fighter: Equalizer goes by price and role, so they need no entry there.

## The model

[McDonnell Douglas F-15 Eagle Fighter Jet](https://sketchfab.com/3d-models/mcdonnell-douglas-f-15-eagle-fighter-jet-703a300c4e0546429a9f9038b3344a5d)
by Muhamad Mirza Arrafi, offered under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Changed here: stretched
to the F-15EX's size, cut into the parts that can break off, simplified for distance, and repainted.

**The model is not included**, neither as it was nor converted.

To make them, download the model there, then (needs numpy, Pillow, etcpak and meshoptimizer):

```
python3 model/convert.py mcdonnell-douglas-f-15-eagle-fighter-jet.zip <folder of F15Eagle.dll>
```

| File | What it holds |
| --- | --- |
| `F15.model.gz` | Every part in three levels of detail: 205,000, 39,000 and 30,000 triangles |
| `F15.strike.gz`, `F15.light.gz` | The two paints, dark and light grey, ready for the graphics card |
| `F15.cockpit.gz`, `F15.shine.gz` | The cockpit seen from outside, and how metallic and smooth the skin is |

Both aircraft share all of it.

## What is different from the F-15EX

- **Looks:** body, moving surfaces, landing gear, nozzles, seats, canopy and the cockpit seen from outside. The most
  detailed shapes show within 45 m, the simplest beyond 220 m.
- **First-person cockpit:** still the F-15EX's, with its working screens.
- **Taken off:** the canards and the outermost wing pylons on both, and the conformal tanks on the plain one, with their
  lift, drag, armour and fuel.
- **Weapons:** the F-15E has the F-15EX's stations but the outermost. The plain one has four missiles along the lower
  edges of the fuselage, one on each of four wing rails, and one pylon under each wing for two missiles or one bomb. The
  gun fires from the right wing root.
- **Handling:** the centre of gravity moves aft to suit an aircraft without canards, and the pack's flight control
  tuning gets numbers worked out for these weights and shapes.
- **Pictures:** map icon, damage display and stores page are drawn from the model.

## If something is wrong

The log (`BepInEx/LogOutput.log`) has lines from `F-15 Eagle` at start-up:

- `F-15E Strike Eagle built from the F-15EX/MTD in N ms`, and the same for the F-15D: it worked.
- `No F-15E: the model could not be read`: a file listed above is missing next to `F15Eagle.dll`, or from another version.
- `No F-15E Strike Eagle: ...`: a new version of the F-15EX changed. Everything else works as before.
- `Our F-15s go without the F-15EX's ...`: one extra, such as the start-up animation, no longer fits.
- `F-15E, left pointing at removed pieces: ...`: a place to look first if something odd happens.

## Files

| File | What it does |
| --- | --- |
| `PackedFile.cs` | Unpacks the model and paint files in the background while the game loads |
| `Variant.cs` | The numbers that tell the two aircraft apart |
| `Plugin.cs`, `Eagle.cs` | Copies the F-15EX, gives the copy its name and numbers, and enters it in the game's list |
| `model/convert.py`, `Model.cs`, `Meshes.cs` | Writes, reads and builds the shapes |
| `Kit.cs`, `Paint.cs`, `Livery.cs` | Materials, and the two paints to pick from |
| `Airframe.cs`, `ExModel.cs`, `Detail.cs` | Takes the old shapes off, hangs the new ones on the parts and hinges, and picks the level of detail |
| `Stores.cs`, `StoresPage.cs` | Weapon stations, and the cockpit page that shows them |
| `Handling.cs`, `Balance.cs` | Weight, fuel and G limit |
| `EagleEngines.cs`, `Nozzle.cs` | Thrust and nozzles |
| `ExLinks.cs` | Things the F-15EX looks up by name, such as warning lights and flight control tuning |
| `Pictures.cs`, `Silhouette.cs` | Icons drawn from the model |
| `Hangars.cs` | Offers both wherever the F-15EX is offered |

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
dotnet run --project check
check/patches/run.sh <game folder>
```

`check` tests the model reader, the nozzles, the weight sums and the pictures, and needs neither the game nor Unity. With
`F15.model.gz` as argument it checks that file too. `check/patches` installs the plugin's patches on the real game and
F-15EX code outside the game, which shows whether an update broke something. It needs Mono.
