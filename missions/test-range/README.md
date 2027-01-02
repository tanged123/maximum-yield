# Modpack Test Range

A single-player mission on Ignus Archipelago for trying everything in the pack: every aircraft is unlocked, every
modded ship is somewhere on the map, and nothing shoots until you ask for it.

`install.cmd` puts it in place. To install it by hand, copy the folder `Modpack Test Range` into
`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Missions`. The game lists it under **User** missions.

## Layout

| Where | What |
| --- | --- |
| Ashwood (south-east island) | Home base, with large and medium hangars and helipads |
| East of it | Penumbra and Type 004, both friendly, for the naval jets |
| West end of the same island | Bombing range: depot, armour column, modded vehicles, silent air defence site, coastal guns |
| Sea around it | Nine enemy fleets, grouped by origin |
| Far south-east | Carrier review: Aethel, Charles de Gaulle, Helion and Devotion, friendly, for landing practice |
| South-west of Ashwood | Soviet SAM battery (Cold War SAM Pack) |
| North-east island, west side | Western SAM battery (Cold War SAM Pack) |
| Small island 54 km west-north-west of Ashwood | Gun park: Stonehenge, a railgun, coastal guns, flak (Gunmageddon) |
| Ashwood's west end, beside the bombing range | Armour park (Jp.T Ground Units Pack, General's GroundEx1, our Tank Pack, Baanish Industries' trucks) |
| Sea south of Ashwood, 14 km from the home base | Submarine patrol: only a marker, NOWT launches two boats there (Submarine Pack) |
| North-east island | LIVE FIRE: the only targets that shoot back, a Birdshot flak truck among them |

Each area appears when you come within 14 to 18 km of its marker, which keeps the unit count down. A separate, unmarked
objective does that, because the game draws a marker's own range as a ring on the HUD; the marker's fits its targets. Four seconds later
its ammunition is removed. The game itself can do each of these only once per mission: bringing areas back, respawning
targets and starting dogfights is done by NOWT's test range menu.

The areas that name a pack, and the six Cold War cruisers and destroyers in the American and Russian fleets and
Baanish Industries' two ships in the Expansion 2082 fleet, are only in
the mission once that pack is listed in `PACKS_IN` in `missions/parts.py`. Add it when the game has loaded the mod.

## Changing it

The places are in `build.py`, what stands there is in `missions/ranges.py`, which the [range on Kaizen](../test-range-kaizen/README.md)
uses too. Edit the tables, run the `build.py` of both ranges, then commit it all. `tests/check_mission.py` checks that the
two match and that every name the mission refers to exists.

NOWT finds a range by the mission's name, which starts with "Modpack Test Range", and by these unit names, so keep them:

- `TR_<area>_<...>` for a target or ship. `<area>` never contains an underscore.
- `Area_subs`, the objective that marks where submarines patrol.
- `TR_home_<...>` for the two carriers that are always there.
- `live` is the one area that keeps its ammunition.

Unit heights are the `spawnOffset` of the mods' own definitions. Ship and target positions were checked against the
map's terrain mesh: at least 40 m of water within 1.5 km of every ship, and level ground under every land target.
