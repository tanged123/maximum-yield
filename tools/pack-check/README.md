# Pack check

One command that looks through the whole pack without starting the game and prints a short list of faults. It installs nothing,
changes nothing and doesn't run any mod. Each fault starts with the number of its rule in the [rulebook](../../docs/RULEBOOK.md), or
with "Load", "Clash" or "Log".

```
python3 tools/pack-check/check.py                      # units, prices, weapons, loadouts
python3 tools/pack-check/check.py --plugins PLUGINS --game MANAGED --settings CONFIG
python3 tools/pack-check/check.py --session LOGS
```

| Folder | What to give |
| --- | --- |
| `PLUGINS` | The game's `BepInEx`, or a copy of it with the new builds put in |
| `MANAGED` | The game's `NuclearOption_Data/Managed`, to see whether everything that a plugin uses is still there. To check one build alone, name `BepInEx/core` after it. |
| `CONFIG` | `BepInEx/config`, for the hotkeys |
| `LOGS` | A folder with `LogOutput.log`, and if there are any `Player.log`, `startup-times.log` and the three `ModpackBalance-` files, all of one session |

Have the newest main of [Equalizer](https://github.com/tanged123/equalizer-mod) checked out as `equalizer-mod` beside this repository, because
its table of units is compared too.

It needs Python 3.11, and the .NET SDK for `--plugins`. It ends with 1 if there is a new fault.

## When

- **Every pull request:** GitHub runs the first form, so a price that is far off stops there.
- **Before an install:** the second form, on a copy of the installed plugins with the new builds in it.
- **After a session:** the third. Together with `--plugins` it also names what is installed but wasn't in that session, so nobody takes
  a new build for tested.

## What it looks for

| Rule | Fault |
| --- | --- |
| B1 | A modded aircraft at more than 2.5 times the middle price of its rank, or less than a 2.5th. A ship or vehicle with nothing of its class that near. In a session: other prices than in our tables, and RTS prices on two scales. |
| B2 | Six or more of seven numbers (radar size, speed, G, radar, hit points, armour, flares) equal to an aircraft of the game |
| B3 | Copies of one weapon with different prices or ranges. Guns don't count. |
| N1, N2 | Internal names, two units with one name, two spaces in a name; no nation |
| N3 | A nuclear weapon whose name doesn't show its yield; in a session, not the yield that the game uses |
| W1 | A station that nothing fits on; an aircraft that newly goes without some of the game's weapons |
| W2 | Weapons for bombers and superplanes on smaller aircraft |
| W3, W4 | Not one to six ready-made loadouts (none is fine until the game has listed the aircraft), empty ones, ones that don't do what their name says; "Stealth" that isn't first |
| A1 | A unit without an entry in the guide or a rule for the computer; a plugin's `UnitTables.cs` that doesn't match `units/` |
| F1 | A hotkey that isn't in `keys.toml`, two mods on one key, a mod on a key of the game, windows of a mod's own |
| S1 | Other fonts in our plugins |
| P1, P3 | Our plugins: searches through the whole scene every frame; looking for modded units before Blueprinter has added them |
| P2 | A mod that takes more than 2 seconds to start, or all mods together holding 300 MB more than usual once they have loaded |
| Load | A plugin that needs something that isn't there, is there twice, or runs a set-up method twice |
| Clash | A method of the game that one mod rewrites while another rewrites or skips it, if one of the two is ours |
| Log | A start that hangs, lines that a healthy session has and this one hasn't, known bad lines, warnings and errors that aren't known |

It can't judge looks or anything that only shows in flight. Other checks test some rules: `src/vanilla-markers/check` I1 and I3,
`src/vanilla-weapons/check/game` E1, `src/airfield-limits/check` A3, `tests/check_mission.py` A4, `tests/check_public.py` P5, and NOWT's own
tests S2.

It doesn't see every clash: a mod that works out its target while it runs stays unknown.

## Something it reports is fine

Few false alarms matter more than many rules, so nothing that is fine should stay on the list.

- **A fault that is meant to be so:** run it again with `--facts`, copy the entry into `exceptions.toml` and write why. It counts only
  while the facts stay the same. With `open = true` it is a real fault that waits; `--all` lists those.
- **A new hotkey:** `keys.toml`, with the reason that the game has no key for it (F1).
- **A harmless line in the log:** `log-lines.toml`, under the plugin's `noise`, with the reason.
- **A harmless exception:** an `exception` entry in the same file. `leaving = true` if it is only harmless while a map is being cleared.

## A new plugin of ours

Add it to `log-lines.toml` with the line that shows it works, and lines that tell of a fault but aren't warnings. Better still, let
the plugin write a warning when something is wrong: those are reported without an entry.

## Files

`check.py` is the command. `unit_rules.py`, `plugin_rules.py`, `key_rules.py` and `session.py` hold the rules, with their limits at the top.
`findings.py` sorts out the exceptions. `inspect/` reads DLLs with Mono.Cecil and prints facts, no judgements. `tests/test_rules.py` shows each
part a made-up fault.
