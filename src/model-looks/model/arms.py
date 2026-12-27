"""Shapes and paint that missiles and bombs of all mods have in common, on top of the tools of ../../eroge-weapon-looks/model."""
import own  # noqa: F401 - finds the folder of those tools

import numpy as np

from forge import *  # noqa: F403 - the names of one small painting language
from second_group import bump, cut, strap, tube, turned
from weapons import VOID, side

CROSS = 45, 135, 225, 315
PALE, BARE = (.70, .71, .70), (.50, .49, .47)
GLASS = (.035, .04, .05)
SCARLET = (.60, .10, .08)


def rounds(profile, k=6):
    """Cross-sections from (z, radius) pairs; 'hard' starts a new face."""
    return [q if q == "hard" else circle(q[0], q[1], k=k) for q in profile]


def nozzle(end, radius, mouth, depth=.12):
    """The rear of a missile: a rounded edge, then the inside of its motor."""
    return [(end, radius), "hard", (end, mouth), "hard", (end + depth, mouth * .62), "hard", (end + depth, .001)]


def paint_missile(name, base, body, fins, small=GREY, **skin):
    """A painter, skin being stealth=True or an age for the canvas: body(c, S) adds what is special, S(a, up) being the angle a little above the middle of the left (1) or right (0) side."""

    def paint(island, canvas):
        if island.kind == "fin":
            c = canvas(base=fins.get(island.name, base), smooth=.45, **skin)
            c.finedge(k=1.2)
            if island.w > .3 and not skin: c.panel(np.mean(c.Z[c.h // 2]), island.h * .35 + c.A.min(), island.w * .3, island.h * .22, .006)
            return c.finish(1.2, 1.1)
        if island.name != "body":
            c = canvas(base=small, smooth=.45)
            c.wear += .25
            return c.finish(1.2)
        c = canvas(base=base, smooth=.5, **skin)
        body(c, side)
        return c.finish(.8, 1.1)

    return paint


def seams(c, rows):
    for z, bolts in rows: c.seam(z, bolts, -1)


def labels(c, S, rows):
    for z, up, kind in rows:
        for a in (0, 1):
            if kind == "label": c.label(z, S(a, up), .05, .028)
            elif kind == "triangle": c.triangle(z, S(a, up), .035, SCARLET)
            elif kind == "cross": c.crossbox(z, S(a, up), .03)
            elif kind == "panel": c.panel(z, S(a, up), .12, .05, .006)
            else: c.text(kind, z, S(a, up), .012, k=.75, cut=False)


def lugs(m, part, top, low, places=(.175, -.175)):
    """The hooks a weapon hangs on."""
    share = None
    for z in places:
        share = m.loft(part, [box(z + .034, .012, top - .012, low, .004), box(z + .022, .015, top, low, .006), box(z - .022, .015, top, low, .006),
                              box(z - .034, .012, top - .012, low, .004)], "lug", share=share, plain=True)


def fins(m, part, spans, angles, name="tail", **more):
    """The same fin at several angles, with one place on the sheet."""
    share = None
    for a in angles: share = m.fin(part, spans, a, name=name, share=share, **more)
    return share


def again(m, to, source, skip=(), size=None):
    """Another part with the paint of 'source', without the pieces named in skip, stretched to a size (x, y, z) if one is given."""
    pieces = [p for p in m.parts[source] if p["isl"].name not in skip]
    points = np.vstack([p["v"] for p in pieces])
    k = np.ones(3) if size is None else np.array(size) / np.ptp(points, axis=0)
    for p in pieces:
        n = p["n"] / k
        m.parts.setdefault(to, []).append({**p, "v": p["v"] * k, "n": n / np.linalg.norm(n, axis=1, keepdims=True).clip(1e-9), "first": False})


def inside(c, end):
    """Black inside of a tube made by nozzle() or in the same way, whose edge is at z = end."""
    if c.Z.min() < end + .02: c.void(round(float(c.S.max())) - 3.5)
