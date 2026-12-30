# Maximum Yield

The home-made part of Maximum Yield, a modpack for [Nuclear Option](https://store.steampowered.com/app/2168680/Nuclear_Option/):
the plugins that make about a hundred mods work, look and fight well together, and the missions made for them.

- **[Pack guide](https://tanged123.github.io/maximum-yield/)**: every aircraft, weapon, ship and vehicle in the
  pack, with what was changed for balance and why.
- **[Design rulebook](docs/RULEBOOK.md)**: the rules that make a hundred mods feel like one game.
- **[Mod list](docs/MODS.md)**: the mods in the pack, with a link to its author's page where we know it.

## Where it stands

Version 1.0.0, from December 26, 2026, is for Nuclear Option 0.35.4: 96 mods and plugins, their settings and twelve missions. The pack
as a whole isn't offered for download, because many authors don't allow copies of their mods.

This repository and the guide are ahead of that version. Added since, still being tested and not in any version yet:

- **Aircraft:** MiG-21K, F-4E Phantom II, YF-23 Black Widow II, PW-Mk.I, XF-72 Nightjar, FR-88 Peregrine, Su-25, MiG-29 and MiG-29SMT, Su-34, Su-35S, B-52J, P220 Primrose, VL-85 Goliath, MS-17 Poacher,
  RH-68 Sparrowhawk, KR-37 Rosomakha, UC-48 Bustard, FS-9B Lawin, B-75 Mercator, SAH-10A Adder, AH-90 Super Ibis, CAH-621 Behemoth
- **On land:** seventeen tanks and other vehicles of our own, such as the M1A2 Abrams, T-90M, a truck that launches drones and a land cruiser,
  and baanish's Birdshot, a truck with a 155 mm flak gun
- **Maps:** Marisol Islands, Hvitsund and Kaizen, each with a war
- **At sea:** Undertow's submarine hunters and submarines, and a tsunami after a nuclear blast
- **Looks:** new models or paint for the Su-25, B-52J, B-1B, Centurion, Praetor, P220, KR-44, ADA-01B, XFA-27, J-36 and PB-22, the
  Poeing Pack and the weapons of several mods, and a set of new liveries
- **Weapons:** Rapid Dragon, boxes of cruise missiles that cargo planes drop
- **Missions:** Theater Command, a real-time strategy mode with its own missions, six scenarios for it, each on a map of its
  own, Head Start, four linked missions against the named ace squadrons, and three missions on the new maps: Fjord Run, Landfall and
  Last Flight Out
- **Radio:** spoken stories for twenty-one missions, and pilots, ships and ground units that react to the battle
- **Computer pilots:** they take turns on runways and taxiways, so airfields no longer jam

The [mod list](docs/MODS.md) says which mod is in which of the two.

## What isn't here

The other mods aren't here and can't be downloaded here. They belong to their authors, and many don't allow copies. Where
our own work changes another author's model or paint, only our code and the scripts are here, not the result.

## What is where

| Path | Contents |
| --- | --- |
| `src/` | Source of the plugins ([list](src/README.md)). Building one needs an installed game. |
| `missions/` | The missions and the scripts that write them ([overview](missions/README.md)) |
| `tools/pack-guide/` | Builds the pack guide from the plugins' own tables. GitHub publishes it after every change on `main`. |
| `tools/pack-check/` | Looks through units, plugins, hotkeys and game logs for faults ([how](tools/pack-check/README.md)) |
| `tools/mission-maps/` | Draws the briefing maps |
| `pack/` | Records, installs and publishes the pack ([how](pack/README.md)) |
| `tests/` | The checks that run on every pull request, with those beside the plugins |

## Changing something

[CONTRIBUTING.md](CONTRIBUTING.md) says what may be added here and how to check it.

## Licence

No licence has been chosen for our own code yet. Parts by others keep theirs: the fonts are under the SIL Open Font License
(`tools/mission-maps/OFL-Saira.txt`, `src/fast-start/fonts/`, `src/ace-tiers/fonts/`), and the ace squadrons come from NO Aces High
([MIT](src/ace-tiers/squadrons/LICENSE-NO-Aces-High.txt)).

This is an unofficial fan project. Nuclear Option belongs to Shockfront Studios.
