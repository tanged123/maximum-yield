"""Rules for the plugins, from what inspect/ reads in their DLLs. Nothing in them is run."""
import json
import subprocess
from collections import defaultdict
from pathlib import Path

from findings import Finding

HERE = Path(__file__).resolve().parent
RULES = {"Load", "P1", "P3", "Clash", "S1", "F1-window"}
OURS = ("tanged123.", "nowt.")
BLUEPRINTER = "com.nikkorap.blueprinter"
FONTS = ("Arial", "Barlow", "Consolas", "Courier New")


def read(plugins, others=()):
    """The facts of every DLL under a folder. `others`: folders with DLLs that they refer to, such as the game's own."""
    output = run(["dotnet", "run", "-c", "Release", "--project", str(HERE / "inspect"), "--", str(plugins), *map(str, others)])
    dlls = [json.loads(line) for line in output.splitlines() if line.startswith("{")]
    return [dll for dll in dlls if not dll["File"].startswith("_downloads/")]  # backups of earlier installs, which nothing loads


def run(command):
    done = subprocess.run(command, capture_output=True, text=True, encoding="utf-8")
    if done.returncode:
        raise SystemExit(f"{' '.join(command)} failed:\n{(done.stderr or done.stdout)[-2000:]}")
    return done.stdout


def name(dll):
    return dll["Plugins"][0]["Name"] if dll["Plugins"] else dll["Assembly"]


def ours(dll):
    return any(p["Guid"].startswith(OURS) for p in dll["Plugins"])


def check(dlls):
    yield from loading(dlls)
    yield from clashes(dlls)
    for dll in dlls:
        yield from windows(dll)
        if ours(dll):
            yield from too_early(dll)
            yield from fonts(dll)
            for search in dll["FrameSearches"]:
                yield Finding("P1", name(dll), f"{name(dll)} searches the whole scene every frame ({search})", search)


def loading(dlls):
    """Why a plugin wouldn't start, or would stop while it starts."""
    seen = defaultdict(list)
    for dll in dlls:
        for plugin in dll["Plugins"]:
            seen[plugin["Guid"]].append(dll["File"])
    for guid, files in seen.items():
        if len(files) > 1:
            yield Finding("Load", guid, f"{guid} is there twice, only one of them starts: {', '.join(files)}", ", ".join(files))
    for dll in dlls:
        for plugin in dll["Plugins"]:
            for need in plugin["Needs"]:
                if need not in seen:
                    yield Finding("Load", plugin["Name"], f"{plugin['Name']} won't start: it needs {need}, which isn't there", need)
        if not dll["Plugins"]:
            continue
        for kind, words in (("Missing", "uses"), ("Gone", "patches or looks up")):
            if dll[kind]:
                more = f" and {len(dll[kind]) - 1} more" if len(dll[kind]) > 1 else ""
                yield Finding("Load", name(dll), f"{name(dll)} {words} what isn't there (any more): {dll[kind][0]}{more}", ", ".join(dll[kind]))
        for method in dll["RunTwice"]:
            yield Finding("Load", name(dll), f"{name(dll)}: {method} runs twice, because Harmony runs a method of that name in a class of patches by itself. Call it something else.", method)


def clashes(dlls):
    """Methods whose code one mod rewrites (a transpiler) while another rewrites it too, or can leave it out (a prefix that returns
    false). Only one of ours can be repaired here, so one of them has to be ours. Other kinds of patches live side by side."""
    rewrites, skips = defaultdict(set), defaultdict(set)
    our_names = {name(dll) for dll in dlls if ours(dll)}
    for dll in dlls:
        for patch in dll["Patches"]:
            if patch["Kind"] in ("transpiler", "skip"):
                (rewrites if patch["Kind"] == "transpiler" else skips)[patch["Target"].replace("/", ".")].add(name(dll))
    for dll in dlls:
        if ours(dll):
            # A target that it looks up and that others rewrite: how it patches it isn't known, so it counts as rewriting.
            known = {p["Target"].replace("/", ".") for p in dll["Patches"]}
            for target in {t.replace("/", ".") for t in dll["Lookups"]} - known:
                if target in rewrites:
                    rewrites[target].add(name(dll))
    for target, writers in sorted(rewrites.items()):
        both = writers | skips[target]
        if len(both) > 1 and both & our_names:
            method = ".".join(target.split(".")[-2:])
            who = ", ".join(sorted(both))
            short = who if len(both) < 6 else f"{', '.join(sorted(both & our_names))} and {len(both - our_names)} other mods"
            yield Finding("Clash", method, f"{method} is rewritten or skipped by {short}. Check in a log that all of them still work.", who)


def too_early(dll):
    """The first mission is the battle behind the main menu. Blueprinter adds modded units only while it loads, so what looks for
    them then has to wait for Blueprinter."""
    calls, words = set(dll["Calls"]), set(dll["Strings"])
    waits = "Api.add_StateChanged" in calls or BLUEPRINTER in {need for p in dll["Plugins"] for need in p["Needs"]}
    if "MissionLoading.Prepare" in calls and "Encyclopedia.Lookup" in calls and not waits:
        yield Finding("P3", name(dll), f"{name(dll)} looks up units while the first mission loads and doesn't wait for Blueprinter, so modded ones may be missing", "MissionLoading.Prepare")
    if any("AssignFromBundles" in w for w in words) and not any("ApplyingOps" in w for w in words):
        yield Finding("P3", name(dll), f"{name(dll)} works on Blueprinter's models when it has loaded them (AssignFromBundles). They get their materials later (ApplyingOps).", "AssignFromBundles")


def fonts(dll):
    used = sorted({font for font in FONTS for text in dll["Strings"] if text.startswith(font)})
    if used:
        yield Finding("S1", name(dll), f"{name(dll)} names other fonts than the pack's two: {', '.join(used)}", ", ".join(used))


def windows(dll):
    if dll["Windows"] and dll["Plugins"]:
        types = ", ".join(dll["Windows"])
        yield Finding("F1-window", name(dll), f"{name(dll)} draws windows or messages of its own ({types})", "")
