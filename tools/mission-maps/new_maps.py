#!/usr/bin/env python3
"""Makes the map pictures that draw.py needs for the maps of the New Maps plugin, as extract.py does for the game's own.

    new_maps.py <src/new-maps/data> <maps folder> [map ...]

Land is shaded by its height and slope, with the lines of the map's own chart (roads, runways, towns) on top. Needs numpy
besides what extract.py needs, and takes up to two minutes a map. The pictures come from the maps' author, so they aren't in this repository.
"""
import json
import sys
import zlib
from pathlib import Path

import numpy as np
import UnityPy
from PIL import Image

SIDE = 2048  # samples across the picture that is kept
# Land that the plugin adds (src/new-maps/NewLand.cs): west, east, south and north edge in metres, and its runways the same way.
ADDED = {"kaizen": ([(-16300, -14900, -4500, -300), (-14900, -14300, -4500, -1330), (14900, 16300, -4500, -300), (14300, 14900, -4500, -1330)],
                    [(-15960, -15840, -4200, -600), (15840, 15960, -4200, -600)])}


def heights(raw, floor, span):
    """The map's heights in metres, first row in the south. The plugin's MapHeightCodec describes the format."""
    if raw[:4] != b"BSHG":
        raise ValueError("not a height asset")
    side, size = (int.from_bytes(raw[at:at + 4], "little") for at in (8, 12))
    data = np.frombuffer(zlib.decompress(raw[16:16 + size], -15), np.uint8).reshape(2, side, side)
    codes = data[0].astype(np.int32) << 8 | data[1]
    steps = (codes >> 1) ^ -(codes & 1)
    every = side // SIDE
    kept, above = [], None
    for y in range(side):
        row, left = steps[y].tolist(), None
        for x, step in enumerate(row):
            if above is None:
                guess = left or 0
            else:
                guess = above[x] if left is None else (left + above[x]) >> 1
            row[x] = left = (guess + step) & 0xFFFF
        above = row
        if y % every == 0:
            kept.append(row[::every])
    return np.array(kept, np.float32) / 65535 * span + floor


def picture(land, chart, metres):
    """Grey levels as draw.py reads them: black sea, and brighter ground the higher and steeper it is."""
    down, across = np.gradient(land, metres)
    light = np.clip(.5 + (across - down) * 1.1, 0, 1)  # from the north-west
    top = max(np.percentile(land[land > 0], 99), 1) if (land > 0).any() else 1
    grey = np.where(land > 0, 34 + 60 * np.clip(land / top, 0, 1) + 60 * light, 0)
    return Image.fromarray(np.clip(np.maximum(grey, chart * 1.0), 0, 255).astype(np.uint8))


def add(land, chart, metres, plots, runways):
    """Puts the plugin's own land into the heights and the chart, both with their first row in the north."""
    for places, field, value in ((plots, land, 13), (runways, chart, 150)):
        for west, east, south, north in places:
            row, column = land.shape[0] / 2, land.shape[1] / 2
            field[round(row - north / metres):round(row - south / metres), round(column + west / metres):round(column + east / metres)] = value


def main(data, out, wanted):
    out.mkdir(parents=True, exist_ok=True)
    for file in sorted(data.glob("*.map.json")):
        name = file.name.removesuffix(".map.json")
        if wanted and name not in wanted:
            continue
        info = json.loads(file.read_text("utf-8-sig"))
        found = {}
        for item in UnityPy.load(str(data / f"{name}.bsmap")).objects:
            if item.type.name in ("TextAsset", "Texture2D"):
                asset = item.parse_as_object()
                if asset.m_Name in ("height_r16", f"bs_{name}_map"):
                    found[asset.m_Name] = asset
        terrain = info["terrain"]
        raw = found["height_r16"].m_Script
        raw = raw.encode("utf-8", "surrogateescape") if isinstance(raw, str) else bytes(raw)
        land = heights(raw, terrain["floor"], terrain["span"])[::-1]
        chart = found[f"bs_{name}_map"].image.convert("L")
        cell = terrain["cell"] * terrain["res"] / land.shape[1]
        wide, deep = round(info["sizeX"] / cell), round(info["sizeY"] / cell)
        top, left = (land.shape[0] - deep) // 2, (land.shape[1] - wide) // 2
        land = land[top:top + deep, left:left + wide]
        chart = np.array(chart.resize(land.shape[::-1], Image.LANCZOS))
        add(land, chart, cell, *ADDED.get(name, ((), ())))
        picture(land, chart, cell).save(out / f"{name}.png")
        print(f"{name}: {land.shape[1]} x {land.shape[0]}, highest point {land.max():.0f} m")


if __name__ == "__main__":
    if len(sys.argv) < 3:
        sys.exit(__doc__)
    main(Path(sys.argv[1]), Path(sys.argv[2]), sys.argv[3:])
