"""Judges a session of the game from its logs: which lines are missing that a healthy session has, and which tell of a fault."""
import re
import sys
import tomllib
from collections import Counter, defaultdict
from pathlib import Path

from findings import Finding

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "pack-guide"))
import read_units  # noqa: E402

TABLE = Path(__file__).resolve().parent / "log-lines.toml"
RULES = {"Log", "Log-line", "Log-seen", "P2", "B1-game", "B1-RTS", "B3-game", "W3-game", "N3-game", "Log-parts"}
LINE = re.compile(r"\[(\w+)\s*:\s*(.*?)\s*\] (.*)")
LOADING = re.compile(r"\] Loading \[(.+) ([\d.]+)\]")
# P2: a mod that takes longer to start is a finding until it was made faster or its cost was accepted.
SECONDS = 2
# Memory counts for all mods together. The game takes it in large steps, and a step lands on whichever mod happens to be loading: on
# Dec 27 the same 400 MB moved from one mod to another between two sessions, while the sum stayed. ALL_MODS is that sum when the last
# plugin has loaded (3,977 to 4,069 MB in three sessions). Raise it when the cost of a new group of mods was accepted.
ALL_MODS, MEGABYTES = 4070, 300
# In the RTS mode prices of one class of vehicle must follow one scale: more than this between two of them is a fault.
SCALE_SPREAD = 3
# Copies of one weapon may differ this much in price or range.
COPY_SPREAD = 1.1


def number(version):
    return tuple(int(part) for part in re.findall(r"\d+", version))


def versions(log):
    """{plugin name: version} of everything that the mod loader started."""
    return {name: version for name, version in LOADING.findall(log)}


class Session:
    def __init__(self, folder):
        self.folder = Path(folder)
        self.log = self.read("LogOutput.log")
        self.player = self.read("Player.log")
        if not self.log:
            raise SystemExit(f"{folder} has no LogOutput.log. It is in the game's BepInEx folder, Player.log where the game keeps its saves.")
        self.versions = versions(self.log)
        self.said = defaultdict(list)
        for match in map(LINE.match, self.log.splitlines()):
            if match:
                self.said[match[2]].append((match[1], match[3]))

    def read(self, name):
        path = self.folder / name
        return path.read_text("utf-8", errors="replace") if path.is_file() else ""


def check(folder, units=None, dlls=None):
    """`units`: the pack's own tables, to compare the game's numbers with. `dlls`: the plugins that are installed now."""
    session = Session(folder)
    table = tomllib.loads(TABLE.read_text("utf-8"))
    loads = len(re.findall(table["loaded"], session.log))
    yield from not_started(session, loads)
    if dlls:
        yield from not_seen(session, dlls)
    for plugin in table["plugin"]:
        yield from expected(session, plugin, loads)
    yield from warnings(session, table)
    yield from absent_parts(session)
    yield from exceptions(session.player, table)
    yield from slow_starts(session.read("startup-times.log"))
    yield from rts_prices(session)
    yield from different_copies(session)
    yield from hidden_yields(session)
    if units:
        # Other versions of the balance plugin had other numbers.
        if session.versions.get("Modpack Balance") == units["about"]["version"]:
            yield from other_numbers(session.read("ModpackBalance-units.tsv"), units)
        yield from ready_loadouts(session, units)


def not_seen(session, dlls):
    """Plugins that are installed now, but weren't in this session. So nothing here speaks for them."""
    absent, others = [], []
    for plugin in (p for dll in dlls for p in dll["Plugins"]):
        seen = session.versions.get(plugin["Name"])
        if seen is None:
            absent.append(plugin["Name"])
        elif number(seen) != number(plugin["Version"]):
            others.append(f"{plugin['Name']} {plugin['Version']} (was {seen})")
    if absent:
        yield Finding("Log-seen", "absent", f"Installed, but not started in this session: {', '.join(sorted(absent))}", ", ".join(sorted(absent)))
    if others:
        yield Finding("Log-seen", "versions", f"Not seen yet in this version: {', '.join(sorted(others))}", ", ".join(sorted(others)))


def not_started(session, loads):
    if "Chainloader startup complete" not in session.log:
        yield Finding("Log", "start", f"The game stopped while the mods started. The last one was {list(session.versions)[-1]}.")
    elif loads == 0:
        last = [line for line in session.log.splitlines() if line.strip()][-1]
        yield Finding("Log", "start", f"The battle behind the main menu never finished loading. Last line: {last[:160]}")
    for problem in re.findall(r"\] (Could not load \[.+|Error loading \[.+|Skipping \[.+ because .+)", session.log):
        yield Finding("Log", problem.split("[")[1].split("]")[0], problem)


def expected(session, plugin, loads):
    """Good lines that are missing and bad ones that are there."""
    name = plugin["name"]
    if name not in session.versions and not (plugin.get("early") and name in session.said):
        return
    version = number(session.versions.get(name, "999"))
    text = "\n".join(f"] {line}" for _, line in session.said.get(name, []))
    for good in plugin.get("good", []):
        if version < number(good.get("since", "0")) or loads < (2 if good.get("when") == "mission" else 1):
            continue
        if "after" in good and not re.search(good["after"], session.log):
            continue
        there = list(re.finditer(good["line"], text))
        if good.get("equal") and there and there[-1][1] != there[-1][2]:
            yield Finding("Log-line", name, f"{name}: only \"{there[-1][0]}\"", good["line"])
        elif not there:
            yield Finding("Log-line", name, f"{name}: the line \"{readable(good['line'])}\" is missing", good["line"])
    for bad in plugin.get("bad", []):
        found = [line for _, line in session.said.get(name, []) if re.search(bad, f"] {line}")]
        if found:
            yield Finding("Log-line", name, f"{name}{times(len(found))}: {found[0][:200]}", bad)


def readable(pattern):
    """A pattern as a person would write the line."""
    return re.sub(r"\(\?:|[()^$]|\\\] ", "", re.sub(r"\(\\d\+\)|\\d\+|\\1|\[1-9\]\\d\*|\[\\d\.\]\+", "N", pattern).replace(".*", " ... "))


def times(count):
    return f" ({count} times)" if count > 1 else ""


def warnings(session, table):
    """Every warning or error that isn't known. The same kind of line counts once."""
    noise = defaultdict(list)
    bad = defaultdict(list)
    for plugin in table["plugin"]:
        for name in plugin["name"].split("|"):
            noise[name] += [entry["line"] for entry in plugin.get("noise", [])]
            bad[name] += plugin.get("bad", [])
    for name, lines in session.said.items():
        # Log sources may have a longer name than the table gives, such as "AH-16N Little Owl • Flight deck".
        known = [n for key, patterns in noise.items() if name.startswith(key) for n in patterns] + bad[name]
        seen = {}
        for level, line in lines:
            if level not in ("Warning", "Error", "Fatal") or any(re.search(n, f"] {line}") for n in known):
                continue
            shape = re.sub(r"-?[\d.,]+", "#", line)[:60]
            seen.setdefault(shape, [0, line])[0] += 1
        for count, line in seen.values():
            yield Finding("Log", name, f"{name}{times(count)}: {line[:200]}", re.sub(r"-?[\d.,]+", "#", line)[:60])


def absent_parts(session):
    """Pictures, sounds and effects that a mod takes from the game under a name that the game doesn't have."""
    parts = defaultdict(set)
    for _, line in session.said.get("Blueprinter", []):
        if match := re.search(r"\] \((.+?)\) Patch (.+?)\|.* unresolved", line):
            parts[match[1]].add(match[2])
    for mod, absent in parts.items():
        listed = ", ".join(sorted(absent))
        yield Finding("Log-parts", mod, f"{mod} asks for {len(absent)} parts that the game doesn't have: {listed}", listed)


def exceptions(player, table):
    """Exceptions in the game's own log, each kind once, with the first place in the code that isn't the game engine's."""
    lines = player.splitlines()
    seen = Counter()
    leaving = False
    for number, line in enumerate(lines):
        # A map is being cleared from the way back to the menu until the next map is set up.
        if "Trying to load 'Assets/Scenes/MainMenu/" in line:
            leaving = True
        elif "[LevelInfo] ApplyMapSettings" in line:
            leaving = False
        if not re.match(r"[\w.]*(Exception|Error): ", line):
            continue
        place = ""
        for step in lines[number + 1:number + 30]:
            if match := re.match(r"\s+at (?!System|Unity|HarmonyLib|\(wrapper)([\w.<>+/`]+)", step) or re.match(r"(?!System|Unity)([\w.<>+/]+:[\w.<>]+) ?\(", step):
                place = match[1]
                break
        known = [entry["text"] for entry in table.get("exception", []) if leaving or not entry.get("leaving")]
        if not any(text in line or text in place for text in known):
            seen[(line[:160], place)] += 1
    for (line, place), count in seen.items():
        yield Finding("Log", place or "Player.log", f"Player.log{times(count)}: {line}" + (f", in {place}" if place else ""), line)


def slow_starts(text):
    """How long each mod took to start, and the memory of all of them, from Fast Start's list. What they load later isn't in it."""
    took, name = {}, None
    for cells in (line.split("\t") for line in text.splitlines() if not line.startswith("#")):
        if len(cells) < 7:
            continue
        if name:
            took[name] += float(cells[1])
        if match := re.match(r"Loading \[(.+) [\d.]+\]", cells[6]):
            name = match[1]
            took[name] = 0
        elif cells[6].startswith("Chainloader startup complete"):
            name, held = None, int(cells[2])
            if held > ALL_MODS + MEGABYTES:
                yield Finding("P2", "All mods", f"All mods together hold {held} MB when the last one has loaded, {held - ALL_MODS} MB more than usual. "
                              f"The limit is {MEGABYTES} MB. Compare content-sizes.log and memory-census.log with an earlier session.")
    for name, seconds in took.items():
        if seconds > SECONDS:
            yield Finding("P2", name, f"{name} takes {seconds:.1f} s to start. The limit is {SECONDS} s.")


def rts_prices(session):
    """The RTS mode puts its own scale on the prices of vehicles. Two scales in one class mean that another mod wrote its prices
    over some of them: on Dec 27 radars cost 100 million and the Hawk 375, beside a Patriot at 14."""
    base = {}
    for line in session.read("ModpackBalance-units.tsv").splitlines():
        kind, _, name, fields = read_units.parse(line)
        if kind == "vehicle" and fields.get("price"):
            base[name] = fields["price"]
    classes = defaultdict(dict)
    for _, line in session.said.get("Theater Command", []):
        if "price rule once more" in line:  # another mod's prices were put right, so what the rosters said no longer holds
            for prices in classes.values():
                prices.update(dict.fromkeys(prices))
        paid = re.search(r"bought (?:an? )?(.+?) for ([\d.]+)", line)
        if paid:
            for prices in classes.values():
                if paid[1] in prices:
                    prices[paid[1]] = float(paid[2])
        if re.match(r"(Specialist|Counter) roster", line):
            for name, cls, price in re.findall(r"(?:[:,;] )([^:,;\[\]]+?) \[([\w -]+), ([\d.]+)", line):
                if name in base:
                    classes[cls][name] = float(price)
    wrong, examples = [], []
    for cls, prices in classes.items():
        scales = {name: price / base[name] for name, price in prices.items() if price and price >= 5}  # smaller ones are rounded too much
        dear, cheap = max(scales, key=scales.get, default=None), min(scales, key=scales.get, default=None)
        if dear and scales[dear] / scales[cheap] > SCALE_SPREAD:
            wrong.append(cls)
            examples.append((scales[dear] / scales[cheap], f"{dear} {prices[dear]:g} (base {base[dear]:g}) beside {cheap} {prices[cheap]:g} (base {base[cheap]:g})"))
    if wrong:
        best = "; ".join(text for _, text in sorted(examples, reverse=True)[:3])
        yield Finding("B1-RTS", "RTS prices", f"RTS prices follow two scales in {', '.join(sorted(wrong))}: {best}", ", ".join(sorted(wrong)))


def different_copies(session):
    """Modpack Balance lists weapons of one name with different numbers each time the game's list grows; the last list counts.
    Guns stay out, because a turret and a pod of one calibre aren't copies, and so do pallets, which hold more or fewer rounds."""
    lists = [line for _, line in session.said.get("Modpack Balance", []) if line.startswith("One name, different numbers: ")]
    for name, copies in re.findall(r"(?:: |; )([^;]+?) \((\w+ price=[^)]*)\)", lists[-1] if lists else ""):
        if "gun=1" in copies or name in ("???", "Cargo") or name.startswith("Rapid "):
            continue
        for field in ("price", "range"):
            values = sorted({float(value) for value in re.findall(rf"\b{field}=([\d.]+)", copies)})
            if len(values) > 1 and values[-1] > COPY_SPREAD * values[0]:
                listed = " and ".join(f"{value:g}" for value in values)
                yield Finding("B3-game", name, f"{name} has more than one {field} in the game: {listed}", f"{field} {listed}")


def hidden_yields(session):
    """Nuclear weapons whose name doesn't show the yield that the game uses. Modpack Balance reports the yield since 1.58.0."""
    if number(session.versions.get("Modpack Balance", "0")) < (1, 58):
        return
    for line in session.read("ModpackBalance-units.tsv").splitlines():
        kind, _, name, *fields = line.split("\t")
        fields = dict(field.split("=", 1) for field in fields if "=" in field)
        if kind != "weapon" or fields.get("nuclear") != "1":
            continue
        if "yield" not in fields:
            yield Finding("N3-game", name, f"{name} is nuclear, but has no yield")
        elif f"({fields['yield']})" not in name:
            yield Finding("N3-game", name, f"{name} has {fields['yield']}, but its name doesn't show it", fields["yield"])


def other_numbers(text, tables):
    """Prices and ranks that differ in the game from the pack's tables, though the plugin is the same version."""
    units = {u["key"]: u for kind in ("aircraft", "ships", "vehicles") for u in tables[kind]}
    for line in text.splitlines():
        _, key, name, fields = read_units.parse(line)
        for field in ("price", "rank"):
            ours, there = units.get(key, {}).get(field), fields.get(field)
            if ours and there is not None and abs(there - ours) > 0.01 * ours + 0.005:
                yield Finding("B1-game", name, f"{name}: {field} {there:g} in the game, {ours:g} in the pack's table. An old settings file, or another mod?", f"{field} {there:g}")


def ready_loadouts(session, units):
    """The checks that the guide's reader makes before it takes over the ready-made loadouts."""
    ready, report, lines = (session.read(f"ModpackBalance-{name}") for name in ("ready.tsv", "loadouts.txt", "units.tsv"))
    if not (ready and report and lines and units):
        return
    guns = {w["name"] for w in units["weapons"] if w["kind"] == "Gun or laser"}
    for fault in read_units.ready_faults(ready.splitlines(), report, guns) + read_units.broken_promises(ready.splitlines(), report, lines.splitlines()):
        yield Finding("W3-game", fault.split(",")[0], f"Loadout of {fault}", fault)
