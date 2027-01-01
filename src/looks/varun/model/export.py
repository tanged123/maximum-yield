"""Packs the pictures that paint.py made: python export.py <work folder> <data folder>/varun"""
import sys
from pathlib import Path

sys.path.insert(1, str(Path(__file__).parents[3] / "courier-fixes" / "model"))

from concurrent.futures import ThreadPoolExecutor

from PIL import Image

import pack

LIVERIES = "bdf", "pala", "navy", "sea_mist", "blue_reef", "flight_test"


def main(work, out):
    Path(out).mkdir(parents=True, exist_ok=True)
    new = lambda name: Image.open(f"{work}/new_{name}.png")
    jobs = {name: lambda name=name: pack.colour(new(name).convert("RGBA")) for name in LIVERIES}
    jobs["relief"] = lambda: pack.relief(new("relief"))
    jobs["gloss"] = lambda: pack.texture(new("gloss").resize((2048, 2048), Image.BOX), 3)
    with ThreadPoolExecutor(4) as pool: list(pool.map(lambda job: pack.write(f"{out}/{job[0]}.bin", job[1]()), jobs.items()))


if __name__ == "__main__": main(*sys.argv[1:3])
