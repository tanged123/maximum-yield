"""Models that are wholly our own, made with the tools of ../../eroge-weapons/model: from a shape and its painter to entries
for a .looks file."""
import copy
import sys
from dataclasses import replace
from pathlib import Path

sys.path.append(str(Path(__file__).parents[2] / "eroge-weapons" / "model"))

import numpy as np

import bake
import forge
import looks


def shade(model):
    """Baked shade, never quite black. Parts of one model that aren't shown together must not shade each other, so they are baked apart."""
    apart = copy.copy(model)
    apart.parts = {name: [{**piece, "v": piece["v"] + [20 * number, 0, 0]} for piece in pieces] for number, (name, pieces) in enumerate(model.parts.items())}
    return np.maximum(np.array(bake.ao(apart, w=model.W)), .22)


def make(name, model, painter, old, width, height, margin=.02, shadow=0, tint=1, tinted=None):
    """old: for each part of the model the bundle.Part it stands for, in the same axes.
    shadow: how much of the baked shade goes into the colour as well, for materials that have no place for it.
    tint: how much the mod's material darkens its picture, which is made lighter by as much.

    tinted: a second painter, for the game's paint that takes the colour of the aircraft: the same picture, but white where it does.

    Returns the three or four pictures, and for each part (part, corners, submeshes)."""
    model.pack(width, height)
    seed = sum(map(ord, name)) % 97
    colour, normal, gloss = forge.sheet(model, painter, seed=seed)
    entries = []
    for part, was in old.items():
        mesh = model.mesh(part)
        low, high = was.points.min(0), was.points.max(0)
        off = max(abs(mesh["v"].min(0) - low).max(), abs(mesh["v"].max(0) - high).max())
        assert off < margin, f"{name} {part}: {off * 100:.1f} cm off the old size"
        corners = np.hstack([mesh["v"], mesh["n"], mesh["uv"]])
        entries.append((was, corners, mesh["t"]))
    up = lambda a: a[::-1]      # the painter's sheets start at the top
    dark = shade(model)
    shaded = lambda rgb: (rgb * (1 - shadow * (1 - dark))[..., None] / tint).clip(0, 1)
    colour = shaded(colour)
    pictures = [looks.colour(up(colour)),
                looks.mask(up(np.dstack([gloss[..., 0], dark, 0 * gloss[..., 0], gloss[..., 1]]))),
                looks.relief(up(normal / 2 + .5))]
    if tinted: pictures.append(looks.colour(up(shaded(forge.sheet(model, tinted, seed=seed)[0]))))
    print(f"{name}: {round(model.ppm)} pixels a metre,", ", ".join(f"{was.name} {len(t[0])} triangles" for was, _, t in entries), flush=True)
    return pictures, entries


class Book:
    """Collects the models of one mod, a sheet for each group."""

    def __init__(self):
        self.pictures, self.sheets, self.models = [], [], []

    def add(self, pictures, entries):
        first = len(self.pictures)
        self.pictures += pictures
        self.sheets.append(tuple(range(first, first + len(pictures))))
        self.models += [looks.model(was.name, len(was.points), was.size, corners, submeshes, len(self.sheets) - 1) for was, corners, submeshes in entries]

    def write(self, path, name): looks.write(path, name, self.pictures, self.sheets, self.models)


def upright(part):
    """The part as it stands in the weapon, for mods whose meshes lie on their side or are scaled by the object they hang on."""
    normals = part.normals @ np.linalg.inv(part.place[:3, :3])
    return replace(part, points=part.points @ part.place[:3, :3].T + part.place[:3, 3], normals=normals / np.linalg.norm(normals, axis=1, keepdims=True))


def laid(entries, places):
    """The way back for what make() returned: each part's corners in the space of its own object, whose place in the weapon is given."""
    out = []
    for (part, corners, submeshes), place in zip(entries, places):
        assert np.linalg.det(place[:3, :3]) > 0, f"{part.name} is mirrored"
        corners = corners.copy()
        corners[:, :3] = (corners[:, :3] - place[:3, 3]) @ np.linalg.inv(place[:3, :3]).T
        corners[:, 3:6] = corners[:, 3:6] @ place[:3, :3]
        corners[:, 3:6] /= np.linalg.norm(corners[:, 3:6], axis=1, keepdims=True)
        out.append((part, corners, submeshes))
    return out
