"""Joins the new fittings to the mod's parts: python make_shapes.py <aircraft>..."""
import os
import pickle
import sys

import shapes
from render import parts

for aircraft in sys.argv[1:]:
    with open(f"{os.environ['LOOKS_WORK']}/{aircraft}/shaped.pkl", 'wb') as out:
        pickle.dump(shapes.apply(aircraft, parts(aircraft)), out)
