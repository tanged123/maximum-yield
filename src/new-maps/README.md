# New Maps

Adds three maps to the game's own list. They show up wherever the game lists maps, such as the mission editor, and ordinary mission files
can use them. No keys or menus, and one setting.

| Map | What it is | Airfields |
| --- | --- | --- |
| Marisol Islands | Two large tropical islands 70 km apart, with islets between them. 164 x 82 km. | Two with 2,400 m runways, two short gravel strips |
| Hvitsund | A mountainous Antarctic coast with fjords and an ice sheet. 102 x 102 km. | Eight, from 1,000 to 2,500 m |
| Kaizen | A floating city around a 2,400 m space elevator. 82 x 82 km of sea. | One with a 3,600 m runway, two floats for helicopters and jump jets with an airfield of the same size beside each, and a pad on the tower |

None of them has a large hangar, so the C-75, B-52J and C-31F can't start there.

The maps are from [Boscali Summer](https://github.com/GrabowMar/Boscali-Summer) by GrabowMar. `boscali/` is its map code under the MIT licence
in [`boscali/LICENSE`](boscali/LICENSE), without the caves, war modes, weather and own mission menu. The mod's changes to how computer
pilots taxi and take off apply on these three maps only. Our changes to its ground: the processor chooses which pieces are drawn
(`GroundPieces.cs`, about half a millisecond for 3,000 pieces), because the count on the graphics card ran away and left holes, and the detail
glides between 2 and 4 pixels of error and never jumps (`GroundDetail.cs`), where the mod could flatten every mountain in view at once. The nearest ground is drawn first, so that the graphics card skips
what stands behind it (a fifth of the ground's pixels on Hvitsund were drawn for nothing), and only pieces whose shadow can be seen are drawn
into the shadow map, about one in ten. Neither changes the picture. The ground's textures are sharpened at most 4x where you look along them
(`GroundFilter.cs`), because each of its pixels reads about 20 of them; everything else keeps the game's own anisotropic filtering. That can make
distant ground a little softer. `Sharpness At Flat Angles = 16` in `tanged123.newmaps.cfg` takes it back. The map files are the author's too and aren't in this repository.

## The land beside Kaizen's floats

The author's Kaizen has no ground to build on where the two sides start. `NewLand.cs` adds 8 km² of level ground beside each float, 13 m above
the sea like its deck and touching its southern end, and on it the map's own airport again: runway, taxiways, three hangars, tower, vehicle
depot, fuel tanks and helipad. The map files stay as they are: the plugin raises the ground in memory when Kaizen opens, and the collider, the
drawn terrain and the small map follow from that.

The airfields are "Kaizen Strip 5" (Republic Field, west) and "Kaizen Strip 6" (PALA Field, east). They are closed unless a mission opens
them, so missions made before 1.0.9 play as they did, with land to build on beside their floats. They have no large hangar either.


## Streets in Kaizen's city

The author's city has buildings and bridges but no roads in the game's sense, so the computer's vehicles drove straight at their target, into
walls and the sea. `CityStreets.cs` adds a road network when Kaizen opens: 128 streets and 12 bridges, from the outer western island over the
middle one with the elevator to the outer eastern one. It also lays 72 short asphalt ramps, because many bridges and pavements end in a step
of half a metre or more that no vehicle climbs. The ramps are one sheet, painted with the game's own asphalt.

Both come from `kaizen.streets.txt`, whose first lines explain its format. The list was made outside the game from the map's own colliders: a
grid of 2 m cells with the height of the ground and everything that stands on it, streets laid through the gaps with at least 2 m to each side,
and then a walk along every street looking for steps above 25 cm. A street's ends are junctions, and the game joins ends within 10 m. To add
a street, add a line whose ends are existing junctions or new ones, and run the check below: it says whether the network is still one piece.

[Street by Street](../../missions/street-by-street/README.md) is fought on them. The other islands have no streets yet.

## Cost

- **Starting the game:** only the maps' descriptions and small pictures are read, under 1 MB. The large files are opened when a map is.
- **Opening a map:** the first time, some buildings are copied from the game's own maps, which are loaded for that. Kaizen needs three of them.
  They are freed again before the mission starts; the log's "Borrowed maps freed" says how much that was.
- **With Nuke Aftermath:** up to 7 MB, a list of the map's trees (`BurntForests.cs`). That mod needs it to burn and flatten the forest after a
  nuclear blast, because our maps store their trees compressed. Without the mod nothing is kept.
- **Disk:** 332 MB.

## Build and check

```
python src/new-maps/extract.py <folder of Boscali Summer>/BoscaliSummer.dll
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
check/run.sh <game folder> [NoNukeAftermath.dll]
```

The first line fills `data/`. Install the DLL with `data/` beside it. `check/run.sh` runs the plugin's code on the real game outside the
game: every patch must find its place, every method must fit this game version, and the map files must be whole. It needs Mono.
How the maps look, load and play can only be seen in the game. `BepInEx/LogOutput.log` names each map with "is available", and "Built" when it opens.

[missions/new-maps](../../missions/new-maps/README.md) makes a war for each map.
