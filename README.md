# Maximum Yield

The home-made part of Maximum Yield, a modpack for [Nuclear Option](https://store.steampowered.com/app/2168680/Nuclear_Option/):
the plugins that make about a hundred mods work, look and fight well together, and the missions made for them.

- **[Pack guide](https://tanged123.github.io/maximum-yield/)**: every aircraft, weapon, ship and vehicle in the
  pack, with what was changed for balance and why.
- **[Design rulebook](docs/RULEBOOK.md)**: the rules that make a hundred mods feel like one game.
- **[Mod list](docs/MODS.md)**: the mods in the pack, with a link to its author's page where we know it.

## Where it stands

Version 1.2.0, from January 2, 2027, is for Nuclear Option 0.35.4: 158 mods and plugins, their settings and 30 missions. The pack
as a whole isn't offered for download, because many authors don't allow copies of their mods.

New since version 1.1.0:

- **Aircraft:** FS-42 Opala, F-35C Lightning II, JAS 39E Gripen, Mirage 4000, Su-47 Berkut, J-16, HF-30 Varun, and the light jets CI-39
  Baklan, CI-41 Pelikan, CI-42 Rybak and CI-43 Potapka
- **Drones:** one set of orders for the drones of every carrier plane, wingmen for modern fighters, and drones that land back aboard in
  flight
- **Sky and weather:** new clouds, rain and lightning, weather and time of day set by the mission, water on the canopy, and new missile
  flames, explosions and flares
- **Flying ships:** the AC-91 Palisade, a flying carrier and the boss of the new mission Sky Carrier, and a tougher Aigaion, Kottos and Gyges
- **Real-time strategy:** squads of soldiers with their own supply and research, and no fixed limit of 200 supply for ground forces
- **Weapons:** 27 new missiles in the Eroge Weapon Pack, and chaff for seven older jets
- **Liveries:** 92 new paints, and the hangar offers those of both sides
- **Computer pilots:** jets without missiles go home

The [mod list](docs/MODS.md) has every mod with its version.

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
