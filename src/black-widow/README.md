# YF-23 Black Widow II

The jet that lost to the F-22, as an American stealth fighter for rank 5 beside the F-22E. Once Blueprinter has loaded all its
packs, the F-22E's weapon racks among them, the plugin copies the game's own KR-67 Ifrit in memory and rebuilds the copy: shape, paint, moving parts, weapon bays, weights and engines.
The KR-67 itself stays as it was.

| | YF-23 | F-22E |
| --- | --- | --- |
| Key for missions and settings | `AC7_YF23_BlackWidowII` | `Aryx_F22E_StrikeRaptor` |
| Price, rank | 200M, rank 5 | 200M, rank 5 |
| Top speed | 2470 km/h | 2414 km/h |
| G limit | 8 | 9 |
| Radar signature | 0.0008 | 0.0012 |
| Radar range | 60 km | 60 km |
| Weapons | Inner bays and a gun only | Inner bays, a gun and pylons |
| Ships | No tail hook | Yes |

So it is the choice for getting in and out unseen. The F-22E turns better, can carry more and flies from carriers.

- **Bays:** two side by side in the belly, with the racks of the F-22E's bays, and a short range missile on each bay door.
  Racks of mods that aren't installed are left out, and the game's own fill the bays.
- **Ready-made loadouts:** Stealth, Long range, Strike and SEAD, all inside. Modpack Balance chooses them.
- **Paint:** Black Widow II (dark grey), Gray Ghost (light grey), Service Grey, and P-61 Heritage (black with stripes).
  The skin is clean but not bare, as on a stealth aircraft: no rivets, but thin clear seams under tape, flush hatches, dark sensors
  and edges, and light wear.
- **Moving parts:** landing gear with springs, bays, canopy, leading edges, flaps, the two all-moving tails and the nozzle flaps.
- **First-person cockpit:** the YF-23's own from the same mod. Its screens show the KR-67's map, targeting camera, weapons and flight data,
  and its attitude indicator and stick move.

It needs Blueprinter. It has no hotkeys, menus or messages of its own. If QL81's mod is installed too, this one stays out and says so in the log.

## The model

The shape comes from QL81's mod "YF-23 Pure Runtime" 0.8.8 (`YF23PureRuntime.dll`), and from Ace Combat 7 before that. The mod
itself is not needed in the game. **Neither its model nor anything made from it is included here**, so what is in this repository
builds a plugin without an aircraft until you make the files from your own copy of the mod.

`model/` rounds the shape, cuts it into the parts that can break off, moves the landing gear by the model's own animation, and
paints new skins. The mod's picture stays for the bays, wheels and cockpit. It needs numpy, scipy, numba, Pillow, etcpak
and meshoptimizer, and bpy for the pictures of `render.py`:

```
export WIDOW_WORK=<an empty folder>
cd model
python3 -c "import archive; archive.extract('YF23PureRuntime.dll')"
python3 shapes.py
python3 place.py
python3 paint.py skin
for sheet in maps widow ghost raptor heritage; do python3 paint.py $sheet; done
python3 export.py ../data
python3 cockpit.py ../data
```

| File, next to `BlackWidow.dll` | What it holds |
| --- | --- |
| `shapes.bin` | Every part in three levels of detail (121,000, 41,000 and 9,000 triangles), hinges, landing gear movements |
| `widow.bin`, `ghost.bin`, `raptor.bin`, `heritage.bin` | The four paints, ready for the graphics card |
| `relief.bin`, `gloss.bin`, `gloss_heritage.bin` | Panel lines, and how metallic and smooth the skin is |
| `deck.bin`, `deck-*.bin` | The cockpit as its crew sees it (40,000 triangles), its instruments, and its paint |

## If something is wrong

The log (`BepInEx/LogOutput.log`) has lines from `YF-23 Black Widow II` at start-up. `YF-23 Black Widow II built in N ms` means that
it worked. Any other line says what is missing; the aircraft is then left out, and the rest of the game goes on as before.

## Files

| File | What it does |
| --- | --- |
| `Plugin.cs`, `Widow.cs` | Copies the KR-67, gives the copy its name and numbers, and enters it in the game's list |
| `Model.cs`, `Meshes.cs` | Unpacks the files in the background, reads them and builds the shapes |
| `Kit.cs`, `Paint.cs`, `Livery.cs` | Materials, and the paints to pick from |
| `Airframe.cs`, `Covers.cs`, `Detail.cs` | Takes the old shapes off, hangs the new ones on parts and hinges, and picks the level of detail |
| `GearPose.cs`, `GearView.cs` | The landing gear, folding and on its springs |
| `Stores.cs` | Gun, bays and what fits them |
| `Handling.cs` | Weight, fuel, engines, drag and radar |
| `../shared/deck/` | Builds the first-person cockpit in place of the KR-67's |
| `Pictures.cs`, `../shared/Outlines.cs` | Map icon and damage display, drawn from the model |
| `Hangars.cs` | Offers it wherever the KR-67 is offered. Airfield Limits then takes it off the ships |

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
dotnet run --project check
```

`check` tests the model reader and the pictures, and needs neither the game nor Unity. With `shapes.bin` as argument it checks that
file too.
