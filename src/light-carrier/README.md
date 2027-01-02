# Light Carrier

Adds the **Vector Class Light Carrier** (`MY_VectorCVL`), Primeva's smallest carrier. It is a copy of the game's Cursor, made in memory
at every start: the same twin hull, weapons, speed and price, with a ski-jump over the starboard bow, new deck markings, and a new bridge
and radar tower on the port side. The Cursor itself stays as it is.

| | Vector |
| --- | --- |
| Price | 800M, like the Cursor |
| Deck | 91 m, with a take-off run of 66 m that ends on a ski-jump of 13 degrees |
| Landing | on three spots, or a short roll from the stern; no arresting wires |
| Lift | one, for one aircraft at a time |
| Flies | what the Cursor does, and the UH-90 Ibis, AH-90 Super Ibis and FQ-102 Hydra |
| Defends itself with | the Cursor's short-range missiles, two guns and a laser |

The computer only takes off from a deck that is longer than the aircraft's own take-off distance, so it flies helicopters, vertical
landers and light drones from here. A player can try more.

Its record is in [`units/ships.toml`](../../units/README.md). It hasn't sailed in the game yet.

## Settings

`BepInEx/config/tanged123.lightcarrier.cfg` has a switch for the ship. Everyone in a game needs the same one.

## Log

- `Vector Class Light Carrier made from the Cursor` at the start.
- `No light carrier: ...` if it couldn't be made, with the reason. Everything else goes on without it.

## The model

`carrier.bin` holds the whole ship: the game's hull with our shapes on it, one mesh for each part that can be shot off, near and far, and
simple blocks for wheels and shells to meet. It isn't in this repository, because most of it is the game's own model. To make it:

```
python3 model/export.py <folder with the game's ships> data/carrier.bin
```

- `model/shapes.py` is all ours: the ski-jump, the markings, the island and the blocks.
- `model/export.py` puts them on the hull and says what it reads.

`Layout.cs` has the numbers that the plugin needs of the ski-jump. Change them with `shapes.py`.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
check/run.sh <game folder>
```

`check/run.sh` reads the real `carrier.bin` and dresses a stand-in of the Cursor with it, outside the game. It needs Mono.
