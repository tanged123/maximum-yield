#!/usr/bin/env python3
"""Check that nothing gets into this public repository that shouldn't: see CONTRIBUTING.md."""
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
# Files that aren't text and were looked at before they were added.
BINARIES = [r"src/ace-tiers/squadrons/[^/]+/[\w-]+\.png",
            r"src/far-horizon/forests/trees\.bundle",
            r"src/courier-fixes/(?:gear|engine|skin)\.bin", r"src/(?:ace-tiers|fast-start)/(?:fonts|emblems)/[\w-]+\.ttf",
            r"src/ace-tiers/fonts/patch-letters\.bin\.gz",
            r"src/looks/undertow/small\.bin", r"tools/mission-maps/\w+-\w+\.ttf",
            r"src/vanilla-markers/symbols/symbols\.png",
            r"src/peregrine/model/(?:parts\.npz|plan\.png)"]
FORBIDDEN = {
    "a path on somebody's PC": r"[a-z]:[\\/]+users[\\/]|/home/\w|/mnt/|\\appdata\\local\\",
    "a password or key": r"(?:password|api[_ ]?key|auth[_ ]?token)[ \t]*[=:][ \t]*[^\s\"']|gh[pousr]_\w{30}",
    "a mail address": r"[\w.+-]+@[\w-]+\.(?:com|edu|org|net)\b",
    "a link to something private": r"nuclear-option-modpack|claude\.ai/",
}
# The fonts' licences name their makers, this file its own patterns. The recorder looks for passwords, and its tests make some up.
EXEMPT = re.compile(r"(?:^|/)OFL-\w+\.txt$|^tests/check_public\.py$|^tools/pack-guide/build\.py$|^pack/capture\.py$|^pack/tests/")


def main():
    listed = subprocess.run(["git", "-C", str(ROOT), "ls-files", "-z"], capture_output=True, check=True).stdout.decode()
    errors = []
    for name in filter(None, listed.split("\0")):
        content = (ROOT / name).read_bytes()
        if b"\0" in content:
            if not any(re.fullmatch(pattern, name) for pattern in BINARIES):
                errors.append(f"{name}: not a text file. If it is our own work, add it to BINARIES.")
            continue
        if EXEMPT.search(name):
            continue
        text = content.decode("utf-8", "replace")
        for what, pattern in FORBIDDEN.items():
            for match in re.finditer(pattern, text, re.I):
                line = text.count("\n", 0, match.start()) + 1
                errors.append(f"{name}:{line}: {what}: {match[0]!r}")
    print("\n".join(errors) or "Nothing that shouldn't be public")
    return bool(errors)


if __name__ == "__main__":
    sys.exit(main())
