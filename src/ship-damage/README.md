# Ship Damage

Makes the 27 ships of the Eroge Naval Collection that use its own damage model take about as many heavy hits as vanilla,
Aryx and ShipPack ships of the same class, and shows the damage where it was done. The mod's files are not touched.

## What was wrong

The collection divides each of a ship's hull sections (usually five) into compartments, and a ship is lost when about
half of its sections are at zero.

- A compartment passed on only a small part of a hit. One hit could take at most 82 of a section's 100 hit points, about
  50 above the waterline, and about 16 where the hull had been hit before, **however big the warhead**.
- The hull's paint hid 87% of that damage, so a ship near sinking looked almost new.
- Yamato and Huaqing also had 4 to 5 times the blast protection of the collection's other battleships.
- They hardly came apart. A vanilla destroyer is 28 parts with 76 fires, smoke columns and bursts of debris between them.
  24 of the 27 Eroge ships are five long slices with 15, always in the middle of a slice, and nothing on deck
  ever came off.

## What the plugin does

- Half of the damage that a compartment cannot absorb goes on to the hull section. Hits of up to 60 points, such as
  shells, work as before.
- Yamato keeps 40% and Huaqing 25% of its blast tolerance. They and Teton stay the toughest ships in the pack.
- The paint shows the section's real state.
- Smoke, fire and debris come from the compartment that was hit, at deck height on the side of the hit. It smokes at half
  its hit points and burns at zero. A ship gets at most 8 of these, at least 7 m apart, so with the mod's own 15 it stays
  well below a vanilla destroyer.
- Guns and launchers are blown overboard once the hull section they stand on is at zero and the compartment under them is
  destroyed, or when their own armour is gone. This covers 248 mounts on the 27 ships. They leave a fire behind, splash
  and sink. Launch cells inside the deck stay.

Fires and lost weapons are only for show. They use the game's own effects and the ship's own models, deal no damage, and
take off only weapons that the game had already put out of action.

The superstructure is baked into the mod's hull models, so bridges, masts and funnels still go down with their slice.

Armour values are not set here but in [Modpack Balance](../modpack-balance/README.md).

## Hits to sink a ship

300 kg anti-ship missiles (AShM-300), one every 10 seconds, no interceptions. These are averages from a simulation that
follows the damage, flooding and break-up code of the game and the mod with the ships' real numbers, but with box-shaped
hulls and no fires. They are good for comparing ships, not exact.

| Class | Vanilla, Aryx and ShipPack | Eroge before | Eroge now |
| --- | --- | --- | --- |
| Patrol boat | 1 | 2 to 6 | 1 |
| Corvette | 1 | 6 | 2 |
| Frigate | 1 to 2 | 7 to 9 | 2 to 3 |
| Destroyer | 2 | 7 to 10 | 3 to 4 |
| Cruiser | 4 | 9 to 11 | 3 to 4 |
| Battleship, battlecruiser | 6 to 10 | 15 | 8 |
| Teton | | 23 | 19 |
| Yamato | | 57 | 19 |
| Huaqing | | over 60 | 19 |
| Fleet carrier | 9 to 16 | | |

Not changed: Charles de Gaulle and the Type 004 use the game's own damage model.

## Settings

`BepInEx/config/tanged123.shipdamage.cfg`. Changes work at once, except the armour, which applies to ships that appear
afterwards.

| Setting | Default | |
| --- | --- | --- |
| Enabled | true | false = everything as the author made it |
| Carry Through | 0.5 | Share of the unabsorbed damage that reaches the hull; higher sinks ships faster |
| Thinner Flagship Armour | true | Yamato and Huaqing |
| Show Full Damage | true | Paint shows the real damage |
| Fires Where Hit | true | Smoke, fire and debris at the compartment that was hit |
| Weapons Blown Off | true | Guns and launchers go overboard with the deck under them |
| Most Flying Pieces | 12 | In the whole battle at once; past that, weapons vanish in the blast |

When a ship is lost, `LogOutput.log` says how many heavy hits it took, such as `Akizuki_DD lost after about 3 heavy hits.`
In multiplayer every player needs the plugin, with the same settings.

If an update of the naval mod changes the code that one of the changes needs, that change is left out and the log
says so.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
```

`check/run.sh <game folder>` builds the plugin and runs it on the installed naval mod's own compartment code, outside the
game. It needs `mono`, `mcs` and `dotnet`. It does not cover how the ships look or sink.
