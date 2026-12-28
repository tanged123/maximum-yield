#!/usr/bin/env python3
"""Check that each mission's story.json fits its mission: messages, units and flags exist, and nothing is left unsaid.

src/radio-director/README.md describes the format. The plugin's own check reads the same files with the game's code.
"""
import itertools
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
DUEL = (ROOT / "src/stonehenge-duel/Duel.cs").read_text("utf-8")  # its warnings are messages too
LONGEST = 190  # letters in a caption, which is about twelve seconds of speech


def names(pattern):
    """The names in a condition. A name may end in "*"."""
    return pattern.split("|")


def fits(name, known):
    return any(k.startswith(name[:-1]) if name.endswith("*") else k == name for k in known)


def check(story, mission):
    errors = []
    messages = {item["Message"] for item in mission["outcomes"] if item["Type"] == "ShowMessage"}
    warnings = set(re.findall(r'Say\(___target, \$"([^"{]+)', DUEL)) if "Stonehenge (duel)" in json.dumps(mission) else set()
    units = {item["UniqueName"] for key in ("aircraft", "ships", "vehicles", "buildings") for item in mission[key]}
    objectives = {item["UniqueName"] for item in mission["objectives"]}
    raised = {flag for t in story["triggers"] for flag in t.get("set", []) if flag[0] != "!"}
    asked = {flag.lstrip("!") for t in story["triggers"] for flag in t.get("if", [])}
    errors += [f"nothing puts up the flag {flag}" for flag in sorted(asked - raised)]
    errors += [f"nothing asks for the flag {flag}" for flag in sorted(raised - asked - {"quiet"})]

    for t in story["triggers"]:
        when = t.get("when", {})
        if t["on"] == "message" and "text" not in when:
            errors.append("a trigger answers every message")
        if t["on"] in ("objective started", "objective done") and when.get("text") not in objectives:
            errors.append(f"the mission has no objective {when.get('text')}")
        if t["on"] == "message" and "text" in when and when["text"] not in messages and not (
                when["text"].endswith("*") and when["text"][:-1].strip() in {w.strip() for w in warnings} | {
                    w[:len(when["text"]) - 1].strip() for w in warnings}):
            errors.append(f"the mission has no message {when['text']}")
        errors += [f"the mission has no unit {name}" for name in names(when.get("unit", "")) if name and not fits(name, units)]

    # Whatever has happened before, a message must be spoken once, or its words are lost: some states of the flags would
    # leave it to the message box, others would say it twice.
    for message in sorted(messages):
        now = [t for t in story["triggers"] if t["on"] == "message" and t["when"].get("text") == message
               and t.get("play") and not t.get("after")]
        flags = sorted({flag.lstrip("!") for t in now for flag in t.get("if", [])})
        for state in itertools.product((False, True), repeat=len(flags)):
            up = {flag for flag, on in zip(flags, state) if on}
            spoken = sum(all((flag[1:] not in up) if flag[0] == "!" else flag in up for flag in t.get("if", [])) for t in now)
            if not spoken:
                errors.append(f"with {sorted(up) or 'no flags'}, nobody speaks the message {message}")

    said = {line for t in story["triggers"] for exchange in t.get("play", []) for line in exchange}
    errors += [f"line {line} is never said" for line in story["lines"] if line not in said]
    errors += [f"there is no line {line}" for line in sorted(said - set(story["lines"]))]
    speakers = {line["by"] for line in story["lines"].values()}
    errors += [f"{who} never speaks" for who in story["cast"] if who not in speakers]
    errors += [f"line {name} is too long" for name, line in story["lines"].items() if len(line["say"]) > LONGEST]
    words = [line["say"] for line in story["lines"].values()]
    errors += [f"said by two lines: {text}" for text in sorted({w for w in words if words.count(w) > 1})]
    return errors


def main():
    failed = False
    for path in sorted((ROOT / "missions").glob("*/story.json")):
        story = json.loads(path.read_text("utf-8"))
        file = path.parent / story["mission"] / f"{story['mission']}.json"
        errors = check(story, json.loads(file.read_text("utf-8"))) if file.is_file() else [f"no mission {story['mission']}"]
        failed |= bool(errors)
        print(f"{story['mission']}: " + ("\n  ".join(["wrong", *errors]) if errors else
              f"fine, {len(story['lines'])} lines, {sum(len(l['say']) for l in story['lines'].values())} letters"))
    return failed


if __name__ == "__main__":
    sys.exit(main())
