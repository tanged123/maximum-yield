#!/usr/bin/env python3
"""Checks the whole pack outside the game and prints a short list of faults. README.md beside this file says how to use it.

    check.py                                    units, prices, weapons and loadouts, from this repository
    check.py --settings FOLDER                  hotkeys, from the game's BepInEx/config (or a copy)
    check.py --plugins FOLDER [--game FOLDER ...]   all plugins; --game is NuclearOption_Data/Managed, for what they need from the game
    check.py --session FOLDER                   the logs of a session: LogOutput.log, Player.log and Modpack Balance's reports
"""
import argparse
import json
import sys
from pathlib import Path

import findings
import key_rules
import plugin_rules
import session
import unit_rules


def main(arguments=None):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--settings", type=existing)
    parser.add_argument("--plugins", type=existing)
    parser.add_argument("--game", type=existing, nargs="+", default=[])
    parser.add_argument("--session", type=existing)
    parser.add_argument("--all", action="store_true", help="also list what waits for a decision, and the exceptions that match nothing")
    parser.add_argument("--facts", action="store_true", help="print each new finding as an entry for exceptions.toml")
    chosen = parser.parse_args(arguments)
    if chosen.game and not chosen.plugins:
        parser.error("--game only helps with --plugins")

    units, warnings = unit_rules.collect()
    found, rules = [*unit_rules.check(units, warnings), *unit_rules.old_tables()], set(unit_rules.RULES)
    dlls = None
    if chosen.plugins:
        dlls = plugin_rules.read(chosen.plugins, chosen.game)
        found += plugin_rules.check(dlls)
        rules |= plugin_rules.RULES
    if chosen.settings:
        found += key_rules.check(chosen.settings, installed=dlls and {p["Guid"] for dll in dlls for p in dll["Plugins"]})
        rules |= key_rules.RULES
    if chosen.session:
        found += session.check(chosen.session, units, dlls)
        rules |= session.RULES

    new, waiting, outdated = findings.sort_out(found, findings.read_exceptions(), rules)
    # A short session says nothing of what didn't happen in it.
    outdated = [entry for entry in outdated if entry["rule"] not in session.RULES]
    report(new, waiting, outdated, chosen)
    return 1 if any(finding.rule != "Log-seen" for finding in new) else 0


def existing(text):
    if not Path(text).is_dir():
        raise argparse.ArgumentTypeError(f"there is no folder {text}")
    return Path(text)


def report(new, waiting, outdated, chosen):
    unseen = [finding for finding in new if finding.rule == "Log-seen"]
    new = [finding for finding in new if finding not in unseen]
    print(f"{len(new)} faults" if len(new) != 1 else "1 fault")
    for finding in new:
        print(f"  {finding}" if not chosen.facts else as_entry(finding))
    for finding in unseen:
        print(finding.text)
    if waiting:
        print(f"{len(waiting)} more are known and wait for a decision or a fix" + (":" if chosen.all else ". --all lists them."))
        if chosen.all:
            for finding, why in waiting:
                print(f"  {finding}\n      {why}")
    if outdated:
        print(f"{len(outdated)} entries of exceptions.toml match nothing here" + (". Remove them if this was the whole pack:" if chosen.all else ". --all lists them."))
        if chosen.all:
            for entry in outdated:
                print(f"  {entry['rule']}: {entry['about']}")


def as_entry(finding):
    lines = [f"[[exception]]  # {finding.text}", f"rule = {quoted(finding.rule)}", f"about = {quoted(finding.about)}"]
    return "\n".join(lines + ([f"facts = {quoted(finding.facts)}"] if finding.facts else []) + ['why = ""', ""])


def quoted(text):
    """JSON's strings are TOML's too."""
    return json.dumps(text, ensure_ascii=False)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
