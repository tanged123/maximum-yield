"""Shapes for the seams that skin.py lays: points as (how far forward, how far out or up), in metres."""
import math


def box(z0, z1, x0, x1, cut=0.):
    """A hatch, with its corners cut off."""
    c = cut
    return [(z0 + c, x0), (z1 - c, x0), (z1, x0 + c), (z1, x1 - c), (z1 - c, x1), (z0 + c, x1), (z0, x1 - c), (z0, x0 + c), (z0 + c, x0)]


def hatch(z, x, long, wide, turn=0, toothed=False):
    """A flush hatch around its middle: both ends come to a point, or have two teeth. turn is in degrees, from straight ahead towards the wing tip."""
    a, b, tip = long / 2, wide / 2, min((.18 if toothed else .35) * wide, .2 * long)
    end = [(a - tip, -b), (a, -b / 2), (a - tip, 0), (a, b / 2), (a - tip, b)] if toothed else [(a - tip, -b), (a, 0), (a - tip, b)]
    points = end + [(-u, -v) for u, v in end]
    c, s = math.cos(math.radians(turn)), math.sin(math.radians(turn))
    points = [(z + u * c - v * s, x + u * s + v * c) for u, v in points]
    return points + points[:1]


def frame(z, x0, x1):
    return [(z, x0), (z, x1)]


def teeth(z, x0, x1, deep=.075, wide=.17):
    """A sawtooth edge, as stealth aircraft have on doors and large joints."""
    count = round((x1 - x0) / wide)
    return [(z - deep * (i % 2), x0 + (x1 - x0) * i / count) for i in range(count + 1)]


def door(z0, z1, x0, x1, deep=.12, wide=.3):
    """A door or bay: straight sides, both ends with teeth."""
    return [teeth(z0, x0, x1, deep, wide), teeth(z1, x0, x1, deep, wide), [(z0, x0), (z1, x0)], [(z0, x1), (z1, x1)]]
