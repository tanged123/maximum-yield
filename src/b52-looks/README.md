# B-52 Looks

New paint, rounder shapes and weapons that fly nose first for the [B-52J Stratofortress](https://github.com/IornMan1213/NO-B52) (checked with 0.9.2). The mod's own
files stay as their author made them.

- **Paint:** the mod's six liveries, painted again: USAF, USAF clean, Boscali, Primeva, SIOP (nuclear alert) and SEA (Southeast Asia).
  They have panel lines and rivets in relief, wear that follows the airflow, bare metal engine lips, and camouflage that runs on
  from part to part. The nose art and badges are the mod's.
- **Shapes:** a rounder nose, hull and engines, in 48 of the mod's meshes.
- **Weapons:** the mod draws its bombs and missiles tail first, all but the AGM-154. They are turned round on the pylons, in the bay and in
  flight.

## How it works

`Paint.cs` changes the picture in the mod's livery when an aircraft is about to wear it, and adds our relief and gloss. Only liveries
that are worn are loaded: 50 MB of graphics memory each, and 18 MB for relief and gloss. The places on the paint sheet are the mod's, so
liveries made by others still fit.

A picture is unpacked in the background straight into the texture's own memory (`../shared/PackedPicture.cs`), so that a B-52J doesn't
stall the game when it first appears. The mod's paint shows until then.

`Shapes.cs` swaps the meshes when the aircraft appears. They are made while the first mission loads (`../shared/MissionLoading.cs`). The mod finds each part's centre of weight and lift from the average of its
mesh's points, and our meshes have more of them. So while the mod measures a part, the part has its old mesh, and the aircraft flies as
before. If a new version of the mod no longer measures in the same places, or its meshes don't match, the mod's own shapes stay.

`Weapons.cs` turns the drawing below each weapon in the templates that the game copies, about its own middle. How the weapons fly and hit
stays the mod's. It only does this for version 0.9.2 of the mod, since a later one may have them right.

`BepInEx/config/tanged123.b52looks.cfg` has a switch for the paint, the shapes and the weapons. They take effect at the next start.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
check/run.sh <game folder> <B52Systems.dll> <folder with the shapes and paint>
```

`check/run.sh` runs the plugin on the game's real code outside the game. It also looks through the mod's code for every place that reads a mesh.
It needs Mono.

## Make the shapes and paint again

They come from the mod's own model, so they are not in this repository. `model/make.sh` makes them in about two minutes:

```
model/make.sh <the mod's .nobp file> <work folder> <plugin folder>
```

| Script | What it does |
| --- | --- |
| `extract.py` | Takes the parts and pictures out of the mod |
| `shapes.py` | Rounds the shapes, and gives faces that reach across half of the paint sheet one plain colour |
| `livery.py` | Colours, camouflage and markings. The tools in `../poeing-looks/model` add panel lines, rivets and wear |
| `export.py` | Writes the plugin's files |
| `render.py` | Draws the aircraft with Blender's `bpy`, to judge a change without the game |

## Credits

The model and textures are based on "[Boeing B-52 Stratofortress](https://sketchfab.com/3d-models/boeing-b-52-stratofortress-38b0c64bd552431394efa8625d7f5144)"
by [bohmerang](https://sketchfab.com/bohmerang), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), as changed for the game by the
B-52J mod. We rounded the shapes and painted the textures again. Neither author endorses this. `NOTICE.txt` goes along with the files.
