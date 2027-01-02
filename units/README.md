# Unit records

One record per unit. Everything the pack says about an aircraft, ship or vehicle is here, and the plugins and the pack guide
read it. Weapons are in `src/modpack-balance/BalanceTable.cs` and `Arsenal.cs`.

| File | Holds |
| --- | --- |
| [`aircraft.toml`](aircraft.toml) | Every aircraft, the submarines (the game builds them as aircraft) and the variants that the pack hides |
| [`ships.toml`](ships.toml) | Every ship, Undertow's submarines included |
| [`vehicles.toml`](vehicles.toml) | Every vehicle and gun emplacement |

## Add or change a unit

1. Add a section to its file, or change one. The heading is the unit's `jsonKey` in the game. The easiest start is a copy of a
   similar unit's section. Say in a comment why a value is what it is, if that isn't obvious.
2. Run `python3 tools/units/build.py`. It lists everything that is missing or wrong, all at once.
3. Run `python3 tools/pack-guide/build.py`, and commit what both wrote.
4. A plugin whose `UnitTables.cs` changed needs a new version.

GitHub runs the same checks. They also fail when the game's last report (`tools/pack-guide/pack-data.json`) has a unit
without a record, or shows another name for it.

In the game nothing breaks if a unit has no record: it keeps its author's name and numbers. An aircraft keeps every weapon that
mods offer it and gets general ready-made loadouts, and the log names it.

## Every ordinary aircraft needs

| Field | Meaning |
| --- | --- |
| `name` | The name players see. No other aircraft has it. |
| `mod` | The mod it comes from, as under `"mods"` in `tools/pack-guide/notes.json`. `game` is the game itself. |
| `group` | Its heading in the hangar and the guide |
| `ai` | How often the computer flies it: `common`, `rare`, `ace` (aces only: superplanes, flying lasers), `carried` (only from another aircraft) or `never` |
| `nation` | Who made or flies it, or `none`. It doesn't affect weapons. |
| `tier` | How strong its weapons may be: `Fodder`, `Workhorse`, `Advanced`, `Elite`, `Bomber`, `Ace` |
| `weapons_of` | The nations whose real weapons it may carry. Fictional weapons fit everyone. |
| `loadouts` | Its ready-made loadouts by job, the first one being the default. `"Close support: AGM-68 \| @Rocket"` names what it prefers. |

## Versions of one vehicle

An aircraft, ship or vehicle that comes in several versions is one row in the lists of the hangar, the encyclopedia, the mission editor
and the RTS mode. A click opens the row. Only the lists change: each version stays a unit of its own, with its own price, rank and missions.

| Field | Meaning |
| --- | --- |
| `family` | What the row is called, such as `AFV8`. The same text in the record of every version, all in one file, two at least. |
| `version` | What the version is called in the open row. Leave it out if its name is the family's and then what sets it apart: `AFV8 EW` is listed as `EW`. For an aircraft it is a few words after its designation, such as `Carriers`. |
| `leads_family` | `true` for the version that the family goes by: the row has its symbol and stands under its heading. Only needed if that isn't the first one in the file. |

Aircraft with the same designation, like the F-16M and the F-16XL, are a family without any of this. NOWT sees that by itself.
The launcher and the radars of a missile battery are one family. Trucks that share a chassis are split by what they do.

## What counts as a drone

Nobody is aboard, and it is meant to come back. Aircraft like that are in the group `Drones`, vehicles in the class `Ground drone`.
Something that is used up in one attack is a weapon, however long it flies: Shahed-type drones, interceptor drones and the ADF-11F's
weapon drones. The Nekton boat counts as crewed. An aircraft that launches drones isn't one itself, even without a pilot.

## Where it applies

| Field | Meaning |
| --- | --- |
| `ai_jobs` | Needed unless `ai` is `carried` or `never`: what the ordinary AI flies it as. It takes the place of a stocked aircraft that shares a job: `prop`, `light`, `fighter`, `attack`, `bomber`, `attack helicopter`, `utility helicopter`, `transport`, `support`, `drone`. `submarine hunter` comes on top of another. |
| `callsign` | Needed with `ai_jobs`: the name of its squadrons on the radio, one word that is easy to hear. Close variants share one. Don't take a name of an ace squadron or an aircraft. [Recordings](../src/radio-director/General/README.md) have to say it. |
| `earned` | `true` for a superplane that a commander of the RTS mode may earn, because an AI pilot can fly it from a hangar |
| `ace_tier` | Needed for fighters and superplanes: 1, 2 or 3 as in [Ace Tiers](../src/ace-tiers/README.md), or 0 if no ace flies it |
| `takeoff_music` | The game's aircraft whose track it gets instead of its own |
| `no_own_music` | `true` if its mod brings no track, so that `takeoff_music` only fills the gap |
| `kind` | Only for what isn't an ordinary aircraft: `submarine` (computer only), `weapon` (a drone that is fired like a missile) or `hidden` (a variant that the pack hides). These need fewer fields. |
| `rename` | `true` if the mod calls it something else, so that Modpack Balance has to rename it |
| `arsenal` | `Boscali`, `Primeva` or `both`: who gets it in a mission with "Faction arsenals" on. Only needed if it differs from what its nation says: Western, Japanese, South Korean, Osean and Usean aircraft are Boscali's, Russian, Chinese and the other Ace Combat ones Primeva's. |
| `code` | A short code to show instead of the mod's |
| `price`, `rank`, `radar_size` | A number we changed: `{ ours = 95, author = 60 }`. Prices are in millions. If a published version had another number, add `earlier`, so that saved settings follow. |
| `rule_earlier` | The same for `tier` and `weapons_of` |
| `why` | Why we changed its numbers. The guide shows it. |
| `note`, `drones` | More for the guide: something to know about it, and the drones it launches |
| `nation_guessed` | `true` if no text names its nation |
| `carries` | The only modded weapons it may select, for real aircraft and for a jet whose mod takes over other mods' weapons |
| `carries_added` | More of them, added in a later version. They are listed only here, newest last, so that saved settings get them too. |
| `never_carries` | Weapons of the game that it may not select |
| `gear` | The only tanks, pods, guns and other equipment it may select, for a jet whose mod lets its pylons take every mount in the game |
| `not_on_station` | The same for single stations, by the start of the station's name |
| `fastest` | Speed in km/h that it reaches, if that is more than the top speed its mod lists, for example in a short burst. The overspeed warning waits for it. |
| `top_speed` | Speed in km/h to show in place of the one its mod lists |
| `engine_limit` | `{ sea = 1480, high = 2200 }`: near these speeds in km/h, at sea level and from 11 km up, its engines fade out. For a jet whose mod makes it far too fast. In level flight it ends a little below. |
| `armour` | `"20/60"`: the average armour of its parts against piercing and blast hits, for a jet whose mod gave it far more. Its parts are scaled down to it. |
| `radar_range` | How far its radar sees, in km, for a jet whose mod lets it see much further than its neighbours. It only ever makes the range shorter. |
| `no_nuclear` | `true` for no nuclear weapons at all |
| `ignore_author_loadouts` | `true` if its author's loadouts shouldn't widen what it may select |
| `own_weapons` | The weapons its own mod brings, by kind, the best first. Its loadouts take these first. |
| `own_racks` | How the keys of its own racks start, if a weapon pack has racks for the same weapons |
| `heavy` | `true` if its loadouts should carry as much as fits |
| `prefers_real_weapons` | `true` for a real aircraft without `carries` |
| `borrowed_skins` | `true` if it still has the Workshop tag of the aircraft it was made from |
| `map_from_model` | `true` if its mod left it the map picture of another airframe. Vanilla Markers then draws one from its own model. |
| `skin_names` | Other names that player-made skins for it go by |
| `in_guide` | `false` to leave it out of the public guide |
| `in_missions` | `false` if no mission may give it out, for example because its mod isn't installed yet. The test range has it in stock all the same. |

Where it may fly from ([Airfield Limits](../src/airfield-limits/README.md)):

| Field | Meaning |
| --- | --- |
| `from_ships` | Whether it flies from ships. The guide shows it. Leave it out if nobody knows yet. |
| `tail_hook` | Whether a tail hook can be selected for it, for aircraft that a mod offers on some ship |
| `hook_misleads` | `true` if `from_ships` differs from what the tail hook says. The plugin goes by the hook, so it has to be told. |
| `lands_vertically` | `true` if it needs no hook and no runway |
| `span`, `length`, `takeoff`, `hangars` | Its measures in metres and the hangars its mod puts it in. The plugin reads them from the game. Here they are for the check that every aircraft keeps enough airbases. |
| `angel_flares` | `true` if it pours out a salvo of [angel flares](../src/angel-flares/README.md). Every plane with a span of 35 m or more has to, except superplanes. |
| `chaff` | How many bundles of [chaff](../src/chaff/README.md) it carries, an even number. For real, older jets that aren't stealthy. Its mod must not bring any. |
| `large_hangar_only` | `true` if it doesn't fit a medium hangar although it is less than 60 m wide |
| `helipad_only` | `true` for a tiltrotor that belongs on helipads, not in hangars. The plugin offers it there. Helicopters go there by themselves. |

Radar signatures: the distance at which a radar sees an aircraft follows the fourth root of `radar_size`. In the game itself the
FS-20 has 0.001, the FS-12 0.08, the A-19 0.6, the C-75 20, and helicopters 0.02 to 0.03.

## Ships and vehicles

| Field | Meaning |
| --- | --- |
| `name`, `mod` | Needed, as for aircraft |
| `class` | Needed: its kind in the guide, such as `Frigate` or `Radar SAM`. `tools/units/units.py` lists them. |
| `symbol` | Needed: its map symbol, one of [`symbols.txt`](../src/vanilla-markers/symbols/symbols.txt) |
| `map_from_model` | Ships only: `true` if its mod left it another ship's map picture, as for aircraft |
| `ai` | Needed for modded ones: how often a side fields it, see below |
| `side` | `Boscali` or `Primeva`, if only that side gets it: Western and Japanese ships sail for Boscali, Russian and Chinese ones for Primeva. A vehicle needs it only if both sides have the one it stands in for. |
| `stands_in_for` | Vehicles only: the game's vehicles that do the same work. A depot may send it out instead of one of them. |
| `arsenal` | `Boscali`, `Primeva` or `both`: who gets it in a mission with "Faction arsenals" on. A ship needs it if it has no `side`. A vehicle goes by its `side`, or by the vehicles it stands in for. |
| `counterpart` | The game's own vehicles of one side only: what a depot sends out instead when such a mission stocks the other side with it |
| `needs_enemy_ships` | Vehicles only: `true` if its missiles only work against ships, so that it waits until the side knows of one |
| `hunts_submarines` | Ships only: `true` if it is built to find submarines |
| `rename` | `true` if the mod calls it something else |
| `price` | A price we changed, as for aircraft. For a vehicle it also sets what a kill pays and how much the AI wants the target. |
| `armour` | Ships only: the hull armour we gave it, as `"pierce/blast/tier/toughness"` |
| `height` | How far its origin is above the water or ground, in metres. A mission can only place units that have it. |
| `building` | Vehicles only: `true` if the game counts it as a building |
| `why`, `note` | For the guide: why we changed a number, and something to know about it |

What `ai` can be:

| Value | Vehicles | Ships, which only the RTS mode's commanders buy |
| --- | --- | --- |
| `common` | As often as any other | As often as any other |
| `rare` | A quarter as often: strong ones, and support ones a side needs few of | A quarter as often: battleships, battlecruisers and the ekranoplan |
| `early` | An older tank, more often at the start of a match | |
| `earned` | | A superweapon that a dock can launch, earned late in a match |
| `placed` | | A superweapon that only a mission can put in the air |
| `never` | Nuclear and hypersonic launchers, land superheavies, emplacements, and whatever only works as part of a battery with its own radar | One that does nothing for a fleet without a crew to run it |

## Equalizer

[Equalizer](https://github.com/tanged123/equalizer-mod) decides what the ordinary AI fields and has a repository of its own. Check it
out beside this one, and `tools/units/build.py` writes its `UnitTables.cs` too. The RTS mode asks Equalizer.

GitHub compares Equalizer's main with the records and fails if it is behind. So when a change here also changes Equalizer's table, merge
Equalizer's pull request first and this one right after it, because until then the check fails for everyone.

## Add a field

Give it a rule under `AIRCRAFT`, `SHIP` or `VEHICLE` in `tools/units/units.py`, a row above, and a table in `tools/units/build.py` for the plugin that
needs it. `tools/units/test_units.py` tests the rules.
