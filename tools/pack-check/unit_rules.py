"""Rules for aircraft, ships, vehicles and weapons, on the numbers that the pack guide shows."""
import re
import statistics
import subprocess
import sys
from collections import defaultdict
from pathlib import Path

from findings import Finding

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "pack-guide"))
sys.path.append(str(Path(__file__).resolve().parents[1] / "units"))  # behind pack-guide, because both have a build.py
import build  # noqa: E402
import units  # noqa: E402

RULES = {"A1", "B1", "B2", "B3", "N1", "N2", "N3", "W1", "W2", "W3", "W4"}

# An aircraft may cost this many times as much, or as little, as the middle one of its rank.
RANK_SPREAD = 2.5
# A ship or vehicle needs another one of its class, no further from its price than this.
CLASS_SPREAD = 2.5
# So many of the numbers in COPIED equal to the same aircraft of the game are a copy, not chance.
COPIED = ("rcs", "speed", "g", "radar", "hp", "armour", "flares")
COPIED_LIMIT = 6
MOST_LOADOUTS = 6
# Modded aircraft that go without some of the game's weapons. The F-35A's list is about what fits its bays, the old jets' about their age.
FEWER_WEAPONS = {"F35A_Vector2080", "MY_F35B", "F4E_Phantom", "MY_F4J", "MiG21K", "P_Trisurface1"}  # the last one goes without drones only


def collect():
    """The units as the guide shows them. The only place that knows where they come from."""
    data, warnings = build.collect()
    return data, warnings


def old_tables(command=(sys.executable, str(Path(units.__file__).with_name("build.py")), "--check")):
    """Tables in the plugins that no longer match the records in units/. Equalizer's has to be checked out beside this repository."""
    done = subprocess.run(command, capture_output=True, text=True, encoding="utf-8")
    if done.returncode:
        text = (done.stderr or done.stdout).strip()
        yield Finding("A1", "UnitTables", text, text)


def check(data, warnings=()):
    """All findings about the units, in the order of the rules' subjects."""
    yield from (Finding("A1", warning, warning) for warning in warnings)
    yield from (Finding("N2", a["name"], f"{a['name']} has no nation") for a in data["aircraft"] if a["mod"] != "game" and not a.get("home"))
    yield from prices_by_rank(data["aircraft"])
    yield from prices_by_class(data["ships"], "ship")
    yield from prices_by_class(data["vehicles"], "vehicle")
    yield from copied_numbers(data["aircraft"])
    yield from weapon_versions(data["weapons"])
    yield from names(data)
    yield from hidden_yields(data["weapons"])
    yield from loadouts(data["aircraft"])
    yield from super_weapons(data)
    yield from fewer_weapons(units.load()["aircraft"])


def money(price):
    return f"${price:g}m"


def prices_by_rank(aircraft):
    by_rank = defaultdict(list)
    for a in aircraft:
        if a["price"]:
            by_rank[a["rank"]].append(a["price"])
    for a in aircraft:
        if a["mod"] == "game" or a.get("why"):
            continue  # the guide gives players the reason
        if not a["price"]:
            yield Finding("B1", a["name"], f"{a['name']} has no price")
            continue
        middle = statistics.median(by_rank[a["rank"]])
        if not 1 / RANK_SPREAD <= a["price"] / middle <= RANK_SPREAD:
            yield Finding("B1", a["name"], f"{a['name']} costs {money(a['price'])}, the middle of rank {a['rank']:g} is {money(middle)}",
                          f"{a['price']:g} at rank {a['rank']:g}")


def prices_by_class(units, kind):
    by_class = defaultdict(list)
    for u in units:
        by_class[u["cls"]].append(u)
    by_class.pop("Other", None)  # nothing alike
    for cls, members in by_class.items():
        for u in members:
            if u["mod"] == "game" or u.get("why"):
                continue
            if not u["price"]:
                yield Finding("B1", u["name"], f"{u['name']} has no price")
                continue
            others = [o for o in members if o is not u and o["price"]]
            if not others or any(1 / CLASS_SPREAD <= u["price"] / o["price"] <= CLASS_SPREAD for o in others):
                continue
            nearest = min(others, key=lambda o: max(o["price"] / u["price"], u["price"] / o["price"]))
            yield Finding("B1", u["name"], f"{u['name']} costs {money(u['price'])}, the nearest {kind} of its class ({cls}) is {nearest['name']} at {money(nearest['price'])}",
                          f"{u['price']:g}")


def copied_numbers(aircraft):
    own = [a for a in aircraft if a["mod"] == "game"]
    for a in aircraft:
        if a["mod"] == "game":
            continue
        for g in own:
            same = [field for field in COPIED if a.get(field) and a.get(field) == g.get(field)]
            relatives = set(a["name"].split()[1:]) & set(g["name"].split()[1:])
            if len(same) >= COPIED_LIMIT and not relatives:
                yield Finding("B2", a["name"], f"{a['name']} has the numbers of the {g['name']}: {', '.join(same)}", ", ".join(same))


def plain(name):
    """A weapon's name without what only tells copies apart: spaces, brackets, dashes, "LEGACY"."""
    return re.sub(r"\(\d+ rounds\)|legacy|[^a-z0-9]", "", name.lower())


def weapon_versions(weapons):
    """Copies of one weapon. Guns are left out: their price goes with the rounds they carry."""
    by_name = defaultdict(list)
    for w in weapons:
        if w["kind"] == "Gun or laser" or "[RK]" in w["name"]:
            continue
        by_name[plain(re.sub(r" \((B-52J|Su-35S)\)$", "", w["name"]))].append(w)
    for versions in by_name.values():
        for field, unit in (("price", "$ million"), ("range", "km")):
            values = {w[field] for w in versions if w.get(field) is not None}
            if len(values) > 1:
                name = versions[0]["name"]
                listed = " and ".join(f"{v:g}" for v in sorted(values))
                yield Finding("B3", name, f"{name} has more than one {field}: {listed} {unit}", f"{field} {listed}")


def hidden_yields(weapons):
    for w in weapons:
        if w.get("nuclear") and not re.search(r"\((\d+x )?[\d.]+[kM]t\)", w["name"]):
            yield Finding("N3", w["name"], f"{w['name']} is nuclear, but its name doesn't show the yield")


def names(data):
    seen = defaultdict(list)
    for a in data["aircraft"]:
        seen[a["name"]].append(a["key"])
        if a["mod"] != "game" and re.search(r"[()\[\]_]|legacy", a["name"], re.I):
            yield Finding("N1", a["name"], f"{a['name']}: no brackets, keys or \"LEGACY\" in the name of an aircraft")
    for kind in ("ships", "vehicles"):
        for u in data[kind]:
            seen[u["name"]].append(u["key"])
            if u["mod"] != "game" and re.search(r"_|legacy|\(clone\)|  ", u["name"], re.I):
                yield Finding("N1", u["name"], f"{u['name']} looks like an internal name")
    for name, keys in seen.items():
        if len(keys) > 1:
            yield Finding("N1", name, f"{name} is the name of {len(keys)} units: {', '.join(keys)}", ", ".join(sorted(keys)))
    ragged = sorted(w["name"] for w in data["weapons"] if w["mod"] != "game" and re.search(r"legacy|\w_\w|\w  \(", w["name"], re.I))
    if ragged:
        yield Finding("N1", "weapon names", f"{len(ragged)} weapon names have a leftover or two spaces in them: {', '.join(ragged[:3])}" + (" ..." if ragged[3:] else ""), ", ".join(ragged))


def loadouts(aircraft):
    for a in aircraft:
        armed = any(items for _, _, items in a["stations"])
        for station, offered, items in a["stations"]:
            if a["mod"] != "game" and not items:
                yield Finding("W1", a["name"], f"{a['name']}: nothing fits on {station}", station)
        if not armed:
            continue
        ready = a.get("ready") or []
        # The game lists the loadouts, and it hasn't run with an "expected" aircraft yet.
        if not 1 <= len(ready) <= MOST_LOADOUTS and not (a.get("expected") and not ready):
            yield Finding("W3", a["name"], f"{a['name']} has {len(ready)} ready-made loadouts, not one to {MOST_LOADOUTS}", str(len(ready)))
        for job, _, carried, *_ in ready:
            if not carried:
                yield Finding("W3", a["name"], f"{a['name']}: the loadout \"{job}\" is empty", job)
        jobs = [job for job, *_ in ready]
        if "Stealth" in jobs[1:]:
            yield Finding("W4", a["name"], f"{a['name']}: \"Stealth\" comes after \"{jobs[0]}\", not first", jobs[0])


def super_weapons(data):
    tiers = {a["key"]: (a["name"], a["tier"], a["mod"]) for a in data["aircraft"]}
    for w in data["weapons"]:
        if w["mod"] == "game" or not re.search(r"bombers and superplanes only", w.get("rule") or "", re.I):
            continue
        wrong = sorted(tiers[key][0] for key in w["on"] if key in tiers and tiers[key][1] in ("Fodder", "Workhorse", "Advanced") and tiers[key][2] != "game")
        if wrong:
            yield Finding("W2", w["name"], f"{w['name']} is for bombers and superplanes, but {', '.join(wrong)} can carry it", ", ".join(wrong))


def fewer_weapons(records):
    """New records in units/ that take the game's own weapons from an aircraft."""
    for key, record in records.items():
        if record.get("never_carries") and key not in FEWER_WEAPONS:
            yield Finding("W1", record["name"], f"{record['name']} goes without some of the game's weapons (never_carries in units/aircraft.toml)", "never_carries")
