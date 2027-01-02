#!/usr/bin/env python3
"""Draws the briefing map of a mission: the terrain, the bases and units of both sides, and where they are going.

    draw.py --maps <folder> --out <folder> [--sheet sheet.png] <mission.json or folder> ...

--maps is the folder extract.py makes. Views (what part of the map, which arrows) come from views.py by the mission's
name; a mission without one gets a view around its units and no arrows. See README.md.
"""
import argparse
import json
import math
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont, ImageOps

from views import VIEWS

Image.MAX_IMAGE_PIXELS = None

WIDTH, HEIGHT = 1200, 670  # twice the size of the game's own mission pictures
SS = 2                     # drawn at this multiple, then scaled down
FONT = Path(__file__).with_name("SairaSemiCondensed-SemiBold.ttf")
STREETS = Path(__file__).resolve().parents[2] / "src" / "new-maps"

# The map a mission names -> picture, width and depth in km. The world's origin is the middle of the picture.
HEARTLAND, IGNUS, INVERNO = ("heartland", 81.92, 81.92), ("ignus", 163.84, 81.92), ("inverno", 163.84, 163.84)
MAPS = {"": HEARTLAND, "Terrain1": HEARTLAND, "Terrain_naval": IGNUS, "Inland": INVERNO, "Terrain_inland1": INVERNO,
        "bs.marisol": ("marisol", 163.84, 81.92), "bs.hvitsund": ("hvitsund", 102.4, 102.4), "bs.kaizen": ("kaizen", 81.92, 81.92)}

FRIEND, ENEMY, NEUTRAL, TARGET, DARK = (96, 190, 255), (255, 96, 82), (190, 198, 200), (255, 208, 92), (6, 12, 18)
KINDS = ("aircraft", "vehicles", "ships", "buildings")


class Mission:
    """The parts of a mission file that a map needs, in any of the file versions the game still reads."""

    def __init__(self, data, name):
        self.data, self.name = data, name
        self.map = MAPS[(data.get("MapKey") or {}).get("Path") or ""]
        saved = data["objectives"]
        self.objectives = saved["Objectives"] if isinstance(saved, dict) else saved
        self.outcomes = saved["Outcomes"] if isinstance(saved, dict) else data["outcomes"]
        self.player = self._player()
        self.surprises = self._surprises()

    @staticmethod
    def _type(item):
        return item.get("TypeName") or item["Type"]

    @staticmethod
    def _names(item, key):
        return {d["StringValue"] for d in item["Data"]} if "Data" in item else set(item.get(key) or ())

    def _player(self):
        """The one side the player can be on, or None when they choose."""
        flown = {u["faction"] for u in self.data["aircraft"] if u.get("playerControlled")}
        open_sides = {f["factionName"] for f in self.data["factions"] if not f.get("preventJoin")}
        for sides in (open_sides, flown):
            if len(sides) == 1:
                return next(iter(sides))
        return None

    def _surprises(self):
        """Units that only appear later, unless the briefing's own objectives already name them."""
        later, told = set(), set()
        for outcome in self.outcomes:
            if self._type(outcome) == "SpawnUnit":
                later |= self._names(outcome, "UnitsToSpawn")
        for objective in self.objectives:
            if not objective.get("Hidden"):
                told |= {x for x in self._strings(objective) if x in later}
        return later - told

    def _strings(self, value):
        if isinstance(value, str):
            yield value
        elif isinstance(value, (dict, list)):
            for item in value.values() if isinstance(value, dict) else value:
                yield from self._strings(item)

    def colour(self, faction):
        """Blue is the player's side; when they can choose, Boscali is blue and Primeva red."""
        if faction not in ("Boscali", "Primeva"):
            return NEUTRAL
        return FRIEND if faction == (self.player or "Boscali") else ENEMY

    def units(self, kind, surprises=()):
        """(faction, x, z in km, type) of each unit."""
        return [(u["faction"], u["globalPosition"]["x"] / 1000, u["globalPosition"]["z"] / 1000, u["type"])
                for u in self.data.get(kind, []) if kind in surprises or u["UniqueName"] not in self.surprises]

    def airbases(self):
        for base in self.data.get("airbases", []):
            if base.get("Disabled") or not base.get("DisplayName"):
                continue
            shared = {b["faction"] for b in self.data["airbases"] if b.get("DisplayName") == base["DisplayName"]}
            if len(shared) > 1 and base["faction"] == max(shared):
                continue  # both sides use it: once is enough
            yield (base["DisplayName"].replace("AIrbase", "Airbase"), "" if len(shared) > 1 else base["faction"],
                   base["Center"]["x"] / 1000, base["Center"]["z"] / 1000)


def view_of(mission, views=VIEWS):
    """The view written for this mission. "X Co-op as BDF" and "X Co-op as PALA" share X's, with only the player's arrows."""
    name, _, side = mission.name.partition(" Co-op as ")
    view = dict(views.get(name, {}))
    if side:
        view["arrows"] = [a for a in view.get("arrows", []) if a[0] == {"BDF": "Boscali", "PALA": "Primeva"}[side]]
    if "at" not in view:
        view["at"] = _around(mission)
    return view


def _around(mission):
    points = [(x, z) for kind in KINDS for f, x, z, _ in mission.units(kind) if f] + [(x, z) for *_, x, z in mission.airbases()]
    if not points:
        return 0, 0, mission.map[1]
    xs, zs = zip(*points)
    width = max(max(xs) - min(xs), (max(zs) - min(zs)) * WIDTH / HEIGHT) * 1.3
    return (min(xs) + max(xs)) / 2, (min(zs) + max(zs)) / 2, max(width, 20)


class Picture:
    """A stretch of the map around (cx, cz), `width` km wide, that things can be drawn on in world kilometres."""

    def __init__(self, maps, world, cx, cz, width):
        name, wide, deep = world
        self.cx, self.cz, self.width, self.depth = cx, cz, width, width * HEIGHT / WIDTH
        source = Image.open(Path(maps) / f"{name}.png").convert("L")
        scale = source.width / wide
        left, top = (cx - width / 2 + wide / 2) * scale, (deep / 2 - cz - self.depth / 2) * scale
        box = [round(v) for v in (left, top, left + width * scale, top + self.depth * scale)]
        land = source.crop(box).resize((WIDTH * SS, HEIGHT * SS), Image.LANCZOS)
        if name in ("inverno", "hvitsund"):  # their land goes on to the edge of the picture: let it fade out there
            land = ImageChops.multiply(land, self._fade(land.size, wide, deep))
        land = land.point(lambda v: 0 if v < 14 else min(255, int(v * 1.6)))
        self.image = ImageOps.colorize(land, (9, 24, 36), (205, 222, 214), mid=(74, 110, 108))
        self.pen = ImageDraw.Draw(self.image, "RGBA")
        self.taken = []  # boxes of labels and base rings, so that names don't cover each other
        self._grid()

    def _fade(self, size, wide, deep, border=5):
        fade = Image.new("L", (size[0] // 8, size[1] // 8), 0)
        edge = [v / 8 for v in (*self.at(-wide / 2 + border, deep / 2 - border), *self.at(wide / 2 - border, border - deep / 2))]
        ImageDraw.Draw(fade).rectangle(edge, fill=255)
        return fade.filter(ImageFilter.GaussianBlur(border / 2.5 / self.width * fade.width)).resize(size, Image.BICUBIC)

    def at(self, x, z):
        return ((x - self.cx + self.width / 2) / self.width * WIDTH * SS, (self.cz + self.depth / 2 - z) / self.depth * HEIGHT * SS)

    def shows(self, x, z):
        px, py = self.at(x, z)
        return 0 < px < WIDTH * SS and 0 < py < HEIGHT * SS

    def _grid(self):
        step = 10 if self.width > 50 else 5 if self.width > 25 else 2
        for i in range(-100, 101, step):
            x, y = self.at(i, 0)[0], self.at(0, i)[1]
            self.pen.line((x, 0, x, HEIGHT * SS), fill=(150, 200, 220, 26), width=SS)
            self.pen.line((0, y, WIDTH * SS, y), fill=(150, 200, 220, 26), width=SS)

    def streets(self, city):
        """A city's streets, and its bridges brighter and wider."""
        for line in (STREETS / f"{city}.streets.txt").read_text("utf-8").splitlines():
            kind, *numbers = line.split()
            if kind in ("street", "bridge"):
                points = [self.at(float(x) / 1000, float(z) / 1000) for x, z in zip(numbers[::3], numbers[2::3])]
                bridge = kind == "bridge"
                self.pen.line(points, fill=(214, 226, 218, 215 if bridge else 120), width=(5 if bridge else 3) * SS, joint="curve")

    def arrow(self, points, colour):
        """A dashed curve through the points with an arrowhead at the last one."""
        line = [self.at(*p) for p in curve(points)]
        (x0, y0), (x1, y1) = line[-2:]
        length = math.dist(line[-2], line[-1])
        ux, uy = (x1 - x0) / length, (y1 - y0) / length
        head, side = 24 * SS, 11 * SS
        tip = (x1, y1)
        while len(line) > 2 and math.dist(line[-2], tip) < 18 * SS:  # end the line inside the arrowhead
            line.pop(-2)
        line[-1] = (x1 - ux * 18 * SS, y1 - uy * 18 * SS)
        fill, travelled = colour + (215,), 0
        for a, b in zip(line, line[1:]):
            length, t = math.dist(a, b), 0
            while t < length:  # the dashes carry on around corners
                phase = travelled % (26 * SS)
                step = min((16 * SS if phase < 16 * SS else 26 * SS) - phase, length - t)
                if phase < 16 * SS:
                    p, q = ([a[i] + (b[i] - a[i]) * s / length for i in (0, 1)] for s in (t, t + step))
                    self.pen.line((*p, *q), fill=fill, width=4 * SS)
                t, travelled = t + max(step, 0.01), travelled + max(step, 0.01)
        self.pen.polygon([tip, (tip[0] - ux * head - uy * side, tip[1] - uy * head + ux * side),
                          (tip[0] - ux * head + uy * side, tip[1] - uy * head - ux * side)], fill=fill)

    def ground(self, x, z, colour):
        px, py = self.at(x, z)
        a = 8 * SS
        self.pen.rectangle((px - a, py - a, px + a, py + a), fill=colour + (235,), outline=DARK, width=2 * SS)

    def ship(self, x, z, colour):
        px, py = self.at(x, z)
        a = 9 * SS
        self.pen.polygon([(px - a, py), (px - a * .5, py - a * .5), (px + a * 1.1, py - a * .5), (px + a * .7, py + a * .55),
                          (px - a * .7, py + a * .55)], fill=colour + (240,), outline=DARK)

    def plane(self, x, z, colour):
        px, py = self.at(x, z)
        a = 11 * SS
        self.pen.polygon([(px, py - a), (px + a * .8, py + a), (px, py + a * .45), (px - a * .8, py + a)], fill=colour + (240,), outline=DARK)

    def dot(self, x, z, colour):
        px, py = self.at(x, z)
        a = 4 * SS
        self.pen.ellipse((px - a, py - a, px + a, py + a), fill=colour + (230,))

    def ring(self, x, z, colour):
        px, py = self.at(x, z)
        q = 12 * SS
        self.pen.ellipse((px - q, py - q, px + q, py + q), outline=colour + (255,), width=3 * SS)
        self.pen.line((px - q * .6, py + q * .6, px + q * .6, py - q * .6), fill=colour + (255,), width=3 * SS)
        self.taken.append((px - q, py - q, px + q, py + q))

    def label(self, x, z, text, colour):
        """A name beside a point: on the first side where it is inside the picture and clear of the other names."""
        font = ImageFont.truetype(str(FONT), 19 * SS)
        px, py = self.at(x, z)
        w, h, gap = self.pen.textlength(text, font=font), 26 * SS, 18 * SS
        spots = [(px + gap, py - h / 2), (px - gap - w, py - h / 2), (px - w / 2, py - gap - h), (px - w / 2, py + gap)]
        edge = 10 * SS
        for lx, ly in spots:
            box = (lx, ly, lx + w, ly + h)
            inside = box[0] > edge and box[1] > edge and box[2] < WIDTH * SS - edge and box[3] < HEIGHT * SS - edge
            if inside and not any(box[0] < t[2] and t[0] < box[2] and box[1] < t[3] and t[1] < box[3] for t in self.taken):
                self.taken.append(box)
                self.pen.text((lx, ly), text, font=font, fill=colour, stroke_width=2 * SS, stroke_fill=DARK)
                return True
        return False

    def search_area(self, x0, z0, x1, z1, colour):
        """An area where submarines hide, in place of where they are."""
        (x0, y0), (x1, y1) = self.at(x0, z0), self.at(x1, z1)
        solid = colour + (240,)
        self.pen.ellipse((x0, y0, x1, y1), fill=colour + (26,))
        for t in range(0, 360, 8):
            self.pen.arc((x0, y0, x1, y1), t, t + 4.5, fill=colour + (230,), width=3 * SS)
        x, y, q = (x0 + x1) / 2, (y0 + y1) / 2, 2 * SS
        self.pen.rounded_rectangle((x - 26 * q, y - 6 * q, x + 26 * q, y + 6 * q), 6 * q, fill=solid)
        self.pen.polygon([(x - 6 * q, y - 5 * q), (x - 4 * q, y - 15 * q), (x + 5 * q, y - 15 * q), (x + 7 * q, y - 5 * q)], fill=solid)
        self.pen.polygon([(x - 24 * q, y), (x - 33 * q, y - 7 * q), (x - 33 * q, y + 7 * q)], fill=solid)

    def finish(self):
        """Darkens the edges and scales down."""
        light = Image.new("L", (150, 84), 0)
        ImageDraw.Draw(light).rectangle((12, 8, 138, 76), fill=255)
        light = light.filter(ImageFilter.GaussianBlur(14)).resize(self.image.size, Image.BICUBIC)
        dark = self.image.point(lambda p: int(p * .45))
        return Image.composite(self.image, dark, light).resize((WIDTH, HEIGHT), Image.LANCZOS)


def curve(points, steps=16):
    """A smooth line through all of the points (Catmull-Rom); two points give a straight one."""
    if len(points) < 3:
        return points
    ends = [points[0], *points, points[-1]]
    line = []
    for p0, p1, p2, p3 in zip(ends, ends[1:], ends[2:], ends[3:]):
        for i in range(steps):
            t = i / steps
            line.append(tuple(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3)
                              for a, b, c, d in zip(p0, p1, p2, p3)))
    return line + [points[-1]]


def grouped(units, radius):
    """One (faction, x, z) for each cluster of a side's units."""
    groups = []
    for faction, x, z, _ in units:
        for f, members in groups:
            if f == faction and math.dist(members[0], (x, z)) < radius:
                members.append((x, z))
                break
        else:
            groups.append((faction, [(x, z)]))
    return [(f, sum(x for x, _ in m) / len(m), sum(z for _, z in m) / len(m)) for f, m in groups]


def draw(mission, maps, view=None):
    view = view or view_of(mission)
    picture = Picture(maps, mission.map, *view["at"])
    if "streets" in view:
        picture.streets(view["streets"])
    for faction, *points in view.get("arrows", []):
        picture.arrow(points, mission.colour(faction))
    colour, surprises = mission.colour, view.get("surprises", ())
    near = picture.width * view.get("group", .035)
    submarine = lambda u: u[3].startswith("LVT_")
    aircraft = mission.units("aircraft", surprises)
    if view.get("dots"):
        for f, x, z, _ in mission.units("ships", surprises) + mission.units("vehicles", surprises):
            picture.dot(x, z, colour(f))
    else:
        everything = view.get("units", True)
        for f, x, z in grouped([u for u in mission.units("vehicles", surprises) + mission.units("buildings", surprises) if everything and u[0] in ("Boscali", "Primeva")], near):
            picture.ground(x, z, colour(f))
        for f, x, z in grouped(mission.units("ships", surprises), picture.width * view.get("group_ships", 0)):
            picture.ship(x, z, colour(f))
        if any(map(submarine, aircraft)):
            picture.search_area(*view["search"], ENEMY)
        for f, x, z in grouped([u for u in aircraft if everything and not submarine(u) and u[0] in ("Boscali", "Primeva")], near):
            picture.plane(x, z, colour(f))
    bases = [b for b in [*view.get("bases", []), *mission.airbases()] if picture.shows(*b[2:])]
    bases = [b for b in bases if b[0] not in view.get("skip_bases", ())]
    of_base = lambda name, faction: TARGET if name in view.get("targets", ()) else colour(faction)
    for name, faction, x, z in bases:
        picture.ring(x, z, of_base(name, faction))
    for name, faction, x, z in bases:
        if name in view.get("names", [name]):
            picture.label(x, z, name, of_base(name, faction))
    return picture.finish()


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("missions", nargs="*", type=Path)
    parser.add_argument("--plain", action="store_true", help="also draw each whole map without a mission")
    parser.add_argument("--maps", required=True, type=Path)
    parser.add_argument("--out", required=True, type=Path)
    parser.add_argument("--sheet", type=Path, help="also put all of them on one picture, to look them over")
    args = parser.parse_args()
    args.out.mkdir(parents=True, exist_ok=True)
    files = [f for m in args.missions for f in (sorted(m.glob("*.json")) if m.is_dir() else [m])]
    small = []
    for file in files:
        mission = Mission(json.loads(file.read_text("utf-8-sig")), file.stem)
        picture = draw(mission, args.maps)
        picture.save(args.out / f"{file.stem}.jpg", quality=84)
        small.append((file.stem, picture.resize((600, 335), Image.LANCZOS)))
    for world in (HEARTLAND, IGNUS, INVERNO) if args.plain else ():
        name, wide, deep = world
        picture = Picture(args.maps, world, 0, 0, max(wide, deep * WIDTH / HEIGHT)).finish()
        picture.save(args.out / f"{name}.jpg", quality=84)
        small.append((name, picture.resize((600, 335), Image.LANCZOS)))
    if args.sheet:
        columns, font = 3, ImageFont.truetype(str(FONT), 20)
        sheet = Image.new("RGB", (columns * 608, -(-len(small) // columns) * 368))
        pen = ImageDraw.Draw(sheet)
        for i, (name, picture) in enumerate(small):
            x, y = i % columns * 608, i // columns * 368
            sheet.paste(picture, (x, y + 26))
            pen.text((x + 4, y), name, font=font, fill="white")
        sheet.save(args.sheet)


if __name__ == "__main__":
    main()
