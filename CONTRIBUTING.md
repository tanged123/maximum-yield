# Contributing

The [design rulebook](docs/RULEBOOK.md) says how everything in the pack should look, play and behave. Read it first.

## What may go in

Everyone can read this repository, and nothing can be taken back from it. So only our own work goes in. These stay out:

- Other people's mods, whole or in part, and changed or ported copies of them, unless their licence allows it. Then their
  licence text goes in beside the files.
- Models, paint and shapes made from another mod's or the game's files. The script that makes them may be here.
  So may a plugin's code that uses them: the files go into its `data` folder, which git ignores.
- Voice recordings, the game's own files and missions, and pictures drawn over the game's maps.
- Names of people, paths on somebody's PC, and passwords. That includes commit messages and pull requests.

If in doubt, leave it out. `tests/check_public.py` finds the plain cases. A new picture, font or other binary file has to
be added to its list on purpose.

## Checks

GitHub runs these on every pull request. They need Python 3 and the .NET SDK, but not the game.
The checks of the units need [Equalizer](https://github.com/tanged123/equalizer-mod) checked out beside this repository:

```
python3 tests/check_public.py
python3 pack/tests/test_record.py
python3 tests/check_mission.py
python3 tests/check_story.py
python3 tools/units/test_units.py
python3 tools/units/build.py --check
python3 tools/pack-guide/build.py --check
python3 tools/pack-check/check.py
python3 tools/pack-check/tests/test_rules.py
python3 src/ace-tiers/check/squadrons.py
dotnet run --project src/ace-tiers/check/rules
dotnet run --project src/airfield-limits/check/rules
dotnet run --project src/chaff/check/rules
dotnet run --project src/mantis/check/rules
dotnet run --project src/ground-traffic/check/sim
dotnet run --project src/far-horizon/check/bands
dotnet run --project src/vanilla-markers/check/rules
dotnet run --project src/wing-vapour/check/rules
dotnet run --project src/radio-director/check/rules missions
dotnet run --project src/f15-eagle/check
dotnet run --project src/black-widow/check
dotnet run --project src/peregrine/check
dotnet run --project src/nightjar/check
dotnet run --project src/sparrowhawk/check
dotnet run --project src/rosomakha/check
dotnet run --project src/bustard/check
dotnet run --project src/lawin/check
dotnet run --project src/courier-fixes/check/gear
```

The checks of `smooth-frames` and `fast-start/check/panel` need Windows. Most plugins also have a `check/run.sh` that runs them on the
game's real code. It needs an installed game, so it can't run on GitHub.

Everything about an aircraft, ship or vehicle is in one record: [`units/README.md`](units/README.md) says how to add or change one.

`tools/pack-check/check.py` also checks installed plugins, hotkeys and the logs of a session ([how](tools/pack-check/README.md)). If it reports
something that is meant to be so, add it to `exceptions.toml` there with the reason.

After changing a balance table, run `python3 tools/pack-guide/build.py` and commit what it writes.
Once that is on `main`, GitHub publishes the guide at <https://tanged123.github.io/maximum-yield/> by itself.

A new mod goes into `docs/MODS.md` under "Added since", and into `"since"` in `tools/pack-guide/notes.json`, until a version of the pack
has it. When a version is published, bring both and the README up to date with it.
