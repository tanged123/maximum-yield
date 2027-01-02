# Modpack Test Range Kaizen

The [test range](../test-range/README.md) on Kaizen, the floating city of the [New Maps](../../src/new-maps/README.md) plugin: the same
aircraft, ships and targets, and the same rules, in other places.

It needs New Maps, NOWT for its menu, and Airfield Limits 1.4.3 or newer, so that every jet may fly from the carriers. To install it by
hand, copy the folder `Modpack Test Range Kaizen` into `%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Missions`. The game lists
it under **User** missions.

## Layout

| Where | What |
| --- | --- |
| Kaizen International | Home base, with medium hangars and a 3,600 m runway |
| Republic Float, Kaizen Tower | Friendly, for helicopters and jump jets |
| Round field 12 km west of the airport | Bombing range in the middle, and round it the Soviet and the Western SAM battery, the gun park and the armour park |
| PALA Float, 18 km south-east of the airport | LIVE FIRE: short-range missiles and flak guns that shoot back |
| 11 and 17 km north-east of the airport | Penumbra and Type 004, friendly, for the naval jets |
| Sea all round the city | Nine enemy fleets |
| 24 km east of the airport | Carrier review, friendly, for landing practice |
| Sea north-west of the city | Submarine patrol: only a marker, NOWT launches two boats there (Submarine Pack) |

What differs from the range on Ignus:

- There is no large hangar, so the largest aircraft (C-75, B-52J, C-31F and the like) can't start here.
- All targets on land share the one open field, so they appear closer to you, at 9 km instead of 14. From the airport it stays empty.
- LIVE FIRE has no long-range radar missiles. They would reach the airport.
- With "Targets shoot back" on, the SAM batteries on the field do reach the airport.

## Changing it

The places are in `build.py`, what stands there is in `missions/ranges.py`. Run `build.py` after changing either, and the other range's too
after changing the second. The unit names follow the [rules of the other range](../test-range/README.md#changing-it).

NOWT knows a range by a name that starts with "Modpack Test Range". Where its start in the air is stands in NOWT's `RangePlan.cs`, for
each map.

Places were measured on the map's own height data, buildings and scenery: at least 40 m of water within 1.5 km of every ship, nothing
built on the field within 1,660 m of its middle, and more than 600 m between two groups of targets.
