"""Places on the streets of Kaizen's city, from the list that New Maps builds them by: what stands there is on a street, at its height."""
import math
from pathlib import Path

LIST = Path(__file__).resolve().parents[2] / "src" / "new-maps" / "kaizen.streets.txt"
STEP = 4  # metres between the places that are tried
JUNCTION = 26  # metres around a junction that stay free


def read():
    """The streets, without the bridges: lists of (x, y, z)."""
    streets = []
    for line in LIST.read_text("utf-8").splitlines():
        kind, *numbers = line.split()
        if kind == "street":
            values = [float(number) for number in numbers]
            streets.append([tuple(values[i:i + 3]) for i in range(0, len(values), 3)])
    return streets


def places(streets):
    """(x, y, z), direction of the street in degrees: every few metres, away from the junctions."""
    for points in streets:
        ends = points[0], points[-1]
        for a, b in zip(points, points[1:]):
            length = math.dist(a, b)
            direction = math.degrees(math.atan2(b[0] - a[0], b[2] - a[2]))
            for step in range(int(length // STEP)):
                share = step * STEP / length
                place = tuple(round(p + (q - p) * share, 1) for p, q in zip(a, b))
                if all(math.dist(place, end) > JUNCTION for end in ends):
                    yield place, direction


def height(streets, x, z):
    """The height of the street nearest to a place."""
    return min((math.dist((x, z), (point[0], point[2])), point[1]) for street in streets for point in street)[1]


def towards(direction, east):
    """The direction of a street in which one drives east, or west."""
    ahead = math.sin(math.radians(direction))
    return round(direction if (ahead >= 0) == east else direction + 180) % 360


def line_up(streets, count, apart, where, first, east, taken=()):
    """So many places that where(x, z) allows, at least so many metres from each other and from what is taken, those with the
    lowest first(x, z) first."""
    chosen = []
    for place, direction in sorted(places(streets), key=lambda item: first(item[0][0], item[0][2])):
        if len(chosen) < count and where(place[0], place[2]) and all(
                math.dist(place, other) >= apart for other in [*taken, *(spot for spot, _ in chosen)]):
            chosen.append((place, towards(direction, east)))
    if len(chosen) < count:
        raise ValueError(f"only {len(chosen)} of {count} places")
    return chosen
