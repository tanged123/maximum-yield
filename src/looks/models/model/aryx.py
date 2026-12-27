"""Makes aryx.looks: round wheels, barrels and posts for the ground vehicles that come with the MC-260 Chimera.

    python3 -I aryx.py <the MC-260's DLL> <output folder>

The mod keeps its asset bundle inside the DLL. Takes about half a minute. Needs numpy, scipy, Pillow, UnityPy and etcpak.
"""
import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))

import bundle
import looks
from guns import rounded

# The Serval (CRVL), the Badger's family (ADLT, FRCV), the engineer vehicle, the guns and launchers on trailers, and their wrecks.
VEHICLES = re.compile(r"^Aryx_(CRVL|ADLT|FRCV|HeavyCEV|MC260_R9_SAM|MC260_35mmAAGun)")

LEFT = {"Aryx_HeavyCEV1_MGTurret"}      # small, and one of its own faces is turned against its shading


def main():
    source, folder = sys.argv[1:3]
    models = {}
    for part in bundle.parts(bundle.inside(source), VEHICLES.match):
        if part.name.endswith("_col") or part.name in LEFT: continue
        made = rounded(part)
        if made: models.setdefault((part.name, len(part.points), part.size), made)
    looks.write(Path(folder) / "aryx.looks", "MC-260 ground vehicles", [], [], list(models.values()))
    print(len(models), "models")


if __name__ == "__main__":
    main()
