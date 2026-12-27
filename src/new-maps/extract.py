#!/usr/bin/env python3
"""Takes the map files out of an installed or downloaded Boscali Summer into the plugin's data folder.

    python src/new-maps/extract.py <BoscaliSummer.dll> [<data folder>]

They are GrabowMar's files, so they aren't in this repository. Needs only Python.
"""
import struct
import sys
from pathlib import Path

MAPS = ("marisol", "hvitsund", "kaizen")
PARTS = (".bsmap", ".map.json", ".modes.json", ".card.png", ".built.bundle", ".vault.bundle")
SHARED = ("mapkit.bskit", "map-shared-tex.bundle", "scenery-instancing.bundle", "terrain-gpu.bundle")
PREFIX = "BoscaliSummer.Maps."


def contents(file):
    """Name -> (offset, length) of what the mod carries behind its code: a header, the files, then a list of them."""
    file.seek(-24, 2)
    start, _, magic = struct.unpack("<QQ8s", file.read(24))
    if magic != b"BSAPACK1":
        sys.exit("This isn't a Boscali Summer DLL with its files inside.")
    file.seek(start)
    _, version, _, table, _, count = struct.unpack("<4sHHQII", file.read(24))
    if version != 1:
        sys.exit(f"The mod's container has format {version}, and this script knows only 1.")
    file.seek(start + table)
    found = {}
    for _ in range(count):
        record = file.read(struct.unpack("<H", file.read(2))[0])
        offset, length = struct.unpack_from("<QQ", record, 2)
        size = struct.unpack_from("<H", record, 50)[0]
        found[record[52:52 + size].decode()] = (start + offset, length)
    return found


def main(dll, data):
    data.mkdir(parents=True, exist_ok=True)
    wanted = [name + part for name in MAPS for part in PARTS] + list(SHARED)
    with open(dll, "rb") as file:
        found = contents(file)
        for name in wanted:
            if PREFIX + name in found:
                offset, length = found[PREFIX + name]
                file.seek(offset)
                (data / name).write_bytes(file.read(length))
                print(f"{length / 1e6:8.1f} MB  {name}")


if __name__ == "__main__":
    if len(sys.argv) not in (2, 3):
        sys.exit(__doc__)
    main(Path(sys.argv[1]), Path(sys.argv[2]) if len(sys.argv) == 3 else Path(__file__).parent / "data")
