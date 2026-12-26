# Maximum Yield

The home-made part of Maximum Yield, a modpack for [Nuclear Option](https://store.steampowered.com/app/2168680/Nuclear_Option/):
the plugins that make about a hundred mods work, look and fight well together, and the missions made for them.

- **[Pack guide](https://tanged123.github.io/nuclear-option-pack-guide/)**: every aircraft, weapon, ship and vehicle in the
  pack, with what was changed for balance and why.
- **[Mod list](docs/MODS.md)**: every mod in the pack, with a link to its author's page where we know it.

The other mods aren't here and can't be downloaded here. They belong to their authors, and many don't allow copies. Where
our own work changes another author's model or paint, only our code and the scripts are here, not the result.

## What is where

| Path | Contents |
| --- | --- |
| `src/` | Source of the plugins ([list](src/README.md)). Building one needs an installed game. |
| `missions/` | The missions and the scripts that write them ([overview](missions/README.md)) |
| `tools/pack-guide/` | Builds the pack guide from the plugins' own tables |
| `tools/mission-maps/` | Draws the briefing maps |
| `pack/` | Records, installs and publishes the pack ([how](pack/README.md)) |
| `tests/` | The checks that run on every pull request, with those beside the plugins |

## Changing something

[CONTRIBUTING.md](CONTRIBUTING.md) says what may be added here and how to check it.

## Licence

No licence has been chosen for our own code yet. Parts by others keep theirs: the fonts are under the SIL Open Font License
(`tools/mission-maps/OFL-Saira.txt`, `src/fast-start/fonts/`), and the ace squadrons come from NO Aces High
([MIT](src/ace-tiers/squadrons/LICENSE-NO-Aces-High.txt)).

This is an unofficial fan project. Nuclear Option belongs to Shockfront Studios.
