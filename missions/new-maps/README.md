# Wars on the new maps

One war for each map that [New Maps](../../src/new-maps/README.md) adds. Without that plugin these missions can't be loaded.

| Mission | Map | How it is won |
| --- | --- | --- |
| Modpack Marisol War | Marisol Islands | Take both enemy airfields. Each side has a carrier group. |
| Modpack Slippery Slope | Hvitsund | Boscali lands and must take the coast, then Breen on the ice. Primeva must hold Breen for 45 minutes or sink both carriers. |
| Modpack Kaizen War | Kaizen | Take the neutral airport and the enemy's float. |

You can play either side. You start at rank 1, and money, ranks and nuclear weapons work as in the [flagship wars](../flagship/README.md).

The units, bases and objectives come from Boscali Summer's own missions for these maps. That is why only the script is here, and the missions
themselves are not:

```
python src/new-maps/extract.py <folder of Boscali Summer>/BoscaliSummer.dll
python missions/new-maps/wars.py src/new-maps/data <missions folder>
```

The script also checks that every name in a mission resolves and that no units stand in each other. It leaves out the solar panels, because
none of the game's own missions use them and we can't tell whether the game has them.

For the briefing pictures, make the maps first, then draw as for any other mission:

```
python tools/mission-maps/new_maps.py src/new-maps/data work/maps
```
