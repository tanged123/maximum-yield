# Modpack Street by Street

Noon on Kaizen, for one player or co-op. Two armoured forces fight their way through the city from both ends, over its bridges and around the
foot of the elevator. You help the western one from the air.

To install it by hand, copy the folder `Modpack Street by Street` into
`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Missions`. The game lists it under **User** missions.

## How it plays

Ten districts on five islands, from west to east:

| | Boscali's at the start | Nobody's | Primeva's at the start |
| --- | --- | --- | --- |
| Outer island | Westgate | | Eastgate |
| Inner island | Meridian | | Lanterns |
| The middle, north | Glassworks | North Dock | Exchange |
| The middle, south | Orchard Row | South Dock | Stadium |

- Each side sends seven waves of 18 vehicles: tanks, fighting vehicles, troop carriers and air defence, on the northern streets, the avenue
  and the southern streets. The next wave sets out when 60 % of the last is destroyed, or after eight minutes.
- Every vehicle goes for the nearest district that its side doesn't hold. So there is a front line, and it moves both ways.
- A district falls to the side with more strength in it, troop carriers counting most. A column of six
  needs about twenty seconds for an empty one and twice that for one of the other side.
- Three vehicles guard each district that somebody holds at the start.
- Little Owls and two Rafales help your side; Wild Veprs, Brawlers and MiG-29s come for the other.

You win when Eastgate falls and lose when Westgate does. After 45 minutes, whoever holds both docks wins, and if nobody does for another
15 minutes, Primeva keeps the city.

## What it needs

[New Maps](../../src/new-maps/README.md) 1.0.10 or newer, which brings the map and its streets. With an older one the vehicles have no streets
and get stuck between the buildings.

## Changing it

Edit the tables at the top of `build.py` and run it, then commit both. `tests/check_mission.py` plays the objectives
through to every ending. The notes for [Bomber Intercept](../bomber-intercept/README.md#changing-it) hold here as well.

- `streets.py` reads the streets from New Maps' own list, so vehicles always start on one. Run `build.py` again after that list changes.
- A district is an airbase without a runway, and its middle has to be a junction of the streets.
- Vehicles drive towards any objective of their own side, also a hidden one. Whatever only counts losses belongs to neither side (`Story.spent`).
- The two sides are equally strong, so without a player the front should stay near the docks.
- At most about 120 vehicles should be alive at once. For a weaker computer, lower `WAVES` or shorten `COLUMN`.
