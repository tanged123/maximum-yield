"""What a check finds, and the list of findings that are fine as they are."""
import tomllib
from dataclasses import dataclass
from pathlib import Path

EXCEPTIONS = Path(__file__).resolve().parent / "exceptions.toml"


@dataclass(frozen=True)
class Finding:
    """One fault. `rule` is its number in docs/RULEBOOK.md, or "Load" and "Log" for what the rulebook doesn't cover.

    `about` names the unit, plugin or method. `facts` holds the numbers or names that led to the finding, so that an
    exception stops counting when they change. What follows a dash in `rule` only tells several checks of one rule apart."""
    rule: str
    about: str
    text: str
    facts: str = ""

    def __str__(self):
        return f"{self.rule.split('-')[0]}: {self.text}"


def read_exceptions(path=EXCEPTIONS):
    """The entries of exceptions.toml, checked."""
    entries = tomllib.loads(Path(path).read_text("utf-8")).get("exception", [])
    for entry in entries:
        lacking = {"rule", "about", "why"} - entry.keys()
        unknown = entry.keys() - {"rule", "about", "why", "facts", "open"}
        if lacking or unknown or not entry.get("why", "").strip():
            raise SystemExit(f"{Path(path).name}: {entry.get('about', entry)} needs rule, about and why; facts and open are optional.")
    return entries


def sort_out(findings, entries, rules):
    """(new findings, findings that wait for a decision, entries that match nothing any more).

    Only entries of the rules that ran can be out of date."""
    new, waiting, used = [], [], set()
    for finding in findings:
        for number, entry in enumerate(entries):
            abouts = entry["about"] if isinstance(entry["about"], list) else [entry["about"]]
            if entry["rule"] == finding.rule and finding.about in abouts and entry.get("facts", finding.facts) == finding.facts:
                used.add(number)
                if entry.get("open"):
                    waiting.append((finding, entry["why"]))
                break
        else:
            new.append(finding)
    outdated = [entry for number, entry in enumerate(entries) if number not in used and entry["rule"] in rules]
    return new, waiting, outdated
