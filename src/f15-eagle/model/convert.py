#!/usr/bin/env python3
"""Turns the downloaded F-15E model into the file that the plugin loads.

    python3 convert.py <mcdonnell-douglas-f-15-eagle-fighter-jet.zip> <output folder>

Needs numpy, Pillow, etcpak and meshoptimizer. The download holds an OBJ without its material file. Which texture belongs to
which material was worked out by comparing the outlines of its texture islands with the pictures (see TEXTURES).
"""
import ctypes
import gzip
import io
import re
import struct
import sys
import zipfile
from dataclasses import dataclass
from pathlib import Path

import etcpak
import meshoptimizer
import numpy as np
from PIL import Image

# From the model's coordinates to the F-15EX's: nose forward, metres, origin on the engines' centre line. The model is
# 3.5% short for its span, so it is stretched along its length until wings, tail and nose sit where the F-15EX's do.
SCALE = np.array([1.008, 1.02, -1.035])
ENGINE_HEIGHT = 2.32
NOSE = 11.33 - 1.035 * 11.31


@dataclass
class Piece:
    """Triangles that hang together: corners' positions, normals and texture places, each (triangles, 3, n)."""
    object: str
    material: str
    number: int
    p: np.ndarray
    n: np.ndarray
    t: np.ndarray

    @property
    def name(self):
        return f"{self.object}|{self.material}#{self.number}"

    @property
    def lo(self):
        return self.p.reshape(-1, 3).min(0)

    @property
    def hi(self):
        return self.p.reshape(-1, 3).max(0)

    @property
    def size(self):
        return float(np.linalg.norm(self.hi - self.lo))

    def pick(self, mask):
        return Piece(self.object, self.material, self.number, self.p[mask], self.n[mask], self.t[mask])


def read_obj(text):
    points, normals, places, groups = [], [], [], {}
    name = material = None
    for line in text:
        kind, _, rest = line.partition(" ")
        if kind == "v":
            points.append(rest.split()[:3])
        elif kind == "vn":
            normals.append(rest.split()[:3])
        elif kind == "vt":
            places.append(rest.split()[:2])
        elif kind == "o":
            name = rest.strip()
        elif kind == "usemtl":
            material = rest.strip()
        elif kind == "f":
            corners = [[int(i or 1) - 1 for i in corner.split("/")] for corner in rest.split()]
            for i in range(1, len(corners) - 1):
                groups.setdefault((name, material), []).append((corners[0], corners[i], corners[i + 1]))
    return np.array(points, float), np.array(normals, float), np.array(places, float), groups


def components(points, triangles):
    """A number for each triangle, the same for triangles that share a point."""
    parent = {}

    def root(a):
        while parent.setdefault(a, a) != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a

    for a, b, c in triangles:
        parent[root(a)] = root(b)
        parent[root(b)] = root(c)
    return np.unique([root(t[0]) for t in triangles], return_inverse=True)[1]


def load(path):
    outer = zipfile.ZipFile(path)
    inner = zipfile.ZipFile(io.BytesIO(outer.read(next(n for n in outer.namelist() if n.endswith(".zip")))))
    with inner.open(next(n for n in inner.namelist() if n.endswith(".obj"))) as file:
        points, normals, places, groups = read_obj(io.TextIOWrapper(file, errors="replace"))
    _, same = np.unique(points.round(4), axis=0, return_inverse=True)
    points = (points - [0, ENGINE_HEIGHT, 0]) * SCALE + [0, 0, NOSE]
    normals = normals / SCALE
    normals /= np.maximum(np.linalg.norm(normals, axis=1, keepdims=True), 1e-9)
    pieces = []
    for (name, material), triangles in groups.items():
        t = np.array(triangles)
        if len(t) < 2:
            continue
        # Mirrored by the turn from a right-handed to a left-handed system. The winding turns with it, which is what
        # Unity expects, so the corners keep their order reversed once.
        t = t[:, ::-1]
        number = components(points, same.ravel()[t[:, :, 0]])
        for i in range(number.max() + 1):
            c = t[number == i]
            pieces.append(Piece(name, material, i, points[c[:, :, 0]], normals[c[:, :, 2]], places[c[:, :, 1]]))
    return pieces


# --- Which part of the aircraft each piece belongs to ---------------------------------------------------------------
#
# A place is "part" or "part/pivot": the breakaway part of the F-15EX that carries the piece, and the hinge it turns on.
# The numbers are where the F-15EX's own skin is divided, so that a lost part leaves the hole that the game expects.

NOSE_COCKPIT, COCKPIT_FRONT, FRONT_MIDDLE, MIDDLE_REAR, REAR_TAIL, INTAKE_LIP = 9.08, 3.14, 1.18, -3.73, -5.02, 6.2
LEFT_OUT = re.compile(r"extra\d|static_prop|hud_disp|HUD|velo_vec|pitch_ladder|wheel|poly_(16|17|18|19|29|30|31|32)$|lights_2|glass$|.*LOD")
COCKPIT = re.compile(r"cock\d|seats|pedals|screens|poly_2[56]$")
TANKS = {"body2|body1.9#9", "body2|body1.9#15", "body1|body1.1#9", "body1|body1.1#15"}


def split(pieces, axis, value):
    """Cuts pieces along a plane. Returns those below it and those above it."""
    below, above = [], []
    for piece in pieces:
        if piece.hi[axis] <= value + 0.004:
            below.append(piece)
        elif piece.lo[axis] >= value - 0.004:
            above.append(piece)
        else:
            for side, sign in ((below, 1), (above, -1)):
                part = clip(piece, axis, value, sign)
                if len(part.p):
                    side.append(part)
    return below, above


def clip(piece, axis, value, sign):
    corners = np.concatenate([piece.p, piece.n, piece.t], 2)
    depth = (value - corners[:, :, axis]) * sign
    inside = depth >= 0
    whole = inside.all(1)
    result = [corners[whole]]
    for triangle, d in zip(corners[~whole & inside.any(1)], depth[~whole & inside.any(1)]):
        ring = []
        for i in range(3):
            j = (i + 1) % 3
            if d[i] >= 0:
                ring.append(triangle[i])
            if (d[i] >= 0) != (d[j] >= 0):
                ring.append(triangle[i] + (triangle[j] - triangle[i]) * d[i] / (d[i] - d[j]))
        result.extend(np.array([[ring[0], ring[i], ring[i + 1]]]) for i in range(1, len(ring) - 1))
    c = np.concatenate(result)
    c = c[np.linalg.norm(np.cross(c[:, 1, :3] - c[:, 0, :3], c[:, 2, :3] - c[:, 0, :3]), axis=1) > 1e-9]
    return Piece(piece.object, piece.material, piece.number, c[:, :, :3], c[:, :, 3:6], c[:, :, 6:])


def airframe(pieces):
    """The fixed skin, divided into the game's parts."""
    places = {}

    def add(place, some):
        places.setdefault(place, []).extend(some)

    def sideways(some, limits, names):
        """Divides by the distance from the middle. The first name is the middle, the others get _L or _R."""
        left, rest = split(some, 0, -limits[0])
        middle, right = split(rest, 0, limits[0])
        add(names[0], middle)
        for i, name in enumerate(names[1:], 1):
            if i < len(limits):
                left, here_l = split(left, 0, -limits[i])
                here_r, right = split(right, 0, limits[i])
            else:
                here_l, here_r = left, right
            add(name + "_L", here_l)
            add(name + "_R", here_r)

    rest, nose = split(pieces, 2, NOSE_COCKPIT)
    add("nose", nose)
    rest, cockpit = split(rest, 2, COCKPIT_FRONT)
    beside, ahead = split(cockpit, 2, INTAKE_LIP)
    add("cockpit", ahead)
    sideways(beside, [0.70], ["cockpit", "intake"])
    rest, front = split(rest, 2, FRONT_MIDDLE)
    sideways(front, [0.67, 2.04], ["fuselage_F", "intake", "wing1"])
    rear, middle = split(rest, 2, MIDDLE_REAR)
    sideways(middle, [0.52, 2.04, 3.93, 5.61], ["$", "gearbay", "wing1", "wing2", "wingtip"])
    sideways(rear, [0.13, 1.28, 2.04, 3.93, 5.61], ["fuselage_R", "engine", "tail", "wing1", "wing2", "wingtip"])
    # Between the engines the last piece is a part of its own.
    tail, front = split(places.pop("fuselage_R"), 2, REAR_TAIL)
    places["fuselage_R"], places["tail"] = front, tail
    return places


def side_of(piece):
    return "L" if piece.lo[0] + piece.hi[0] < 0 else "R"


# The F-15EX's wheels: radius, and centre with the gear down. The new legs move until their wheels sit there.
WHEELS = {"nose": (0.25, (0.0, -2.13, 4.84)), "L": (0.43, (-1.405, -1.98, -0.57)), "R": (0.43, (1.405, -1.98, -0.57))}
MAIN_NAMES = {"L": ("07", "09", "10", "L_Suspension_02", "L_Suspension_03", "Tire_02"), "R": ("12", "14", "15", "R_Suspension_02", "R_Suspension_03", "Tire_03")}


def landing_gear(pieces):
    """Sorts legs and doors onto the F-15EX's moving gear. Doors that the model shows closed get "closed:"."""
    places = {}
    doors = {"poly_5": "21", "poly_6": "24", "poly_7": "17", "poly_8": "closed:19", "poly_9": "closed:22", "poly_10": "closed:23", "poly_11": "closed:20"}
    part = {"17": "cockpit", "19": "gearbay_L", "20": "gearbay_L", "21": "gearbay_L", "22": "gearbay_R", "23": "gearbay_R", "24": "gearbay_R"}
    legs = {"nose": [], "L": [], "R": []}
    for piece in pieces:
        if piece.object in doors:
            how, _, number = doors[piece.object].rpartition(":")
            places.setdefault(f"{part[number]}/{how + ':' if how else ''}LandingGear_{number}", []).append(piece)
        else:
            legs["nose" if piece.object in ("poly", "poly_2") else "L" if piece.object == "poly_3" else "R"].append(piece)
    for leg, some in legs.items():
        tyre = np.concatenate([piece.p.reshape(-1, 3) for piece in some if piece.material in ("poly.7", "poly.8")])
        centre, radius = (tyre.min(0) + tyre.max(0)) / 2, (tyre[:, 1].max() - tyre[:, 1].min()) / 2
        want, target = WHEELS[leg]
        for piece in some:
            lo, hi, middle = piece.lo, piece.hi, (piece.lo + piece.hi) / 2
            turns = piece.material in ("poly.7", "poly.8") or (
                abs(middle[1] - centre[1]) < 0.03 and abs(middle[2] - centre[2]) < 0.03 and hi[1] - lo[1] > 0.25)
            if leg == "nose":
                door = middle[2] < 4.8 and hi[1] > -1.0 and middle[1] > -1.1 or piece.material in ("body1.3", "body1.9", "body3.1")
                pivot = "cockpit/" + (
                    "Tire_01" if turns else "LandingGear_18" if door else "LandingGear_05" if lo[2] > 5.4 and hi[1] > -0.1
                    else "LandingGear_06" if hi[2] > 5.5 and lo[1] < -1.2 else "F_Suspension" if lo[1] < -1.6 else "LandingGear_01")
            else:
                strut, brace, lower, upper_link, lower_link, wheel = MAIN_NAMES[leg]
                pivot = f"gearbay_{leg}/" + (
                    wheel if turns else lower_link if lo[1] < -1.40 and hi[1] > -1.33 and lo[1] > -1.45 and hi[2] > -0.46
                    else upper_link if lo[1] < -1.30 and hi[1] > -1.2 and hi[2] > -0.46 and lo[1] > -1.36
                    else "LandingGear_" + (lower if middle[1] < -1.36 and lo[1] < -1.5 else brace if lo[2] > -0.42 else strut))
            moved = Piece(piece.object, piece.material, piece.number, piece.p.copy(), piece.n, piece.t)
            if turns:
                moved.p = (moved.p - centre) * [1, want / radius, want / radius] + centre
            moved.p = moved.p + (np.array(target) - centre)
            if pivot.endswith("LandingGear_18"):
                moved.p = piece.p
            places.setdefault(pivot, []).append(moved)
    return places


HINGED = {
    "poly_23": "elevator_L/Pivot_L_Elevator", "poly_24": "elevator_R/Pivot_R_Elevator",
    "poly_15": "wing1_FL/Pivot_Rudder_01", "poly_14": "wing1_FR/Pivot_Rudder_02",
    "poly_20": "flap_L/Pivot_Flap_01", "poly_21": "flap_R/Pivot_Flap_02",
    "aileron_l": "aileron_L/Pivot_L_Aileron", "aileron_r": "aileron_R/Pivot_R_Aileron",
    "poly_12": "fuselage_F/Pivot_AirBrake_01", "poly_13": "fuselage_F/Pivot_AirBrake_02",
    "engine_l": "nozzle_L", "engine_r": "nozzle_R",
}


def assign(pieces):
    """All pieces by place."""
    places, skin, gear = {}, [], []
    for piece in pieces:
        name = piece.object
        if LEFT_OUT.match(name):
            continue
        if piece.name in TANKS or is_tank_fitting(piece):
            places.setdefault("wing2_F" + side_of(piece), []).append(piece)
        elif name in HINGED:
            places.setdefault(HINGED[name], []).append(piece)
        elif name == "pods":
            places.setdefault(f"intake_{side_of(piece)}/pods", []).append(piece)
        elif name == "poly_22":
            side = side_of(piece)
            places.setdefault(f"intake_{side}/Pivot_AirIntake_0{1 if side == 'L' else 2}", []).append(piece)
        elif name == "poly_27" or name == "poly_28":
            places.setdefault("cockpit/canopy", []).append(piece)
        elif name == "glass_2" or name == "hud":
            places.setdefault("cockpit", []).append(piece)
        elif name == "seats" and piece.size > 0.25:
            places.setdefault("cockpit/Seat_" + ("Front" if piece.lo[2] + piece.hi[2] > 11.4 else "Rear"), []).append(piece)
        elif COCKPIT.match(name):
            places.setdefault("cockpit/inside", []).append(piece)
        elif name == "poly" or re.match(r"poly_([2-9]|1[01])$", name):
            gear.append(piece)
        elif name.startswith("body") or name == "lights":
            skin.append(piece)
        else:
            raise ValueError(f"nobody knows where {piece.name} goes")
    for more in (airframe(skin), landing_gear(gear)):
        for place, some in more.items():
            places.setdefault(place, []).extend(some)
    return places


def is_tank_fitting(piece):
    """Pylons, scoops and rails that hang on the conformal tanks: small pieces outside and below the fuselage's corner."""
    if not piece.object.startswith("body") or piece.size > 2.6:
        return False
    x = np.abs(piece.p[:, :, 0])
    middle = (piece.lo + piece.hi) / 2
    return x.min() > 1.3 and x.max() < 2.25 and middle[1] < 0 and -5.8 < middle[2] < 4.5 and x.max() > 1.9 and piece.material == "body1.9"


# --- Pictures -------------------------------------------------------------------------------------------------------
#
# All pictures of the outside go into one, sixteen to a sheet, so that each part of the aircraft is one draw call.

SKIN_SHEET = {
    "body1.0": "mapsix", "body1.1": "mapseven", "body1.2": "mapeight", "body1.3": "mapnine", "body1.4": "mapfour",
    "body1.5": "whitestuff", "body1.9": "mapone", "body1.10": "mapfive", "body1.11": "mapthree", "body3.1": "maptwo",
    "body4.0": "holeexhaust", "engine_l.0": "burners", "pods.0": "2", "poly.7": "tire_side", "poly.8": "tire_round",
}
COCKPIT_SHEET = {
    "cock1.0": "F15_1_C", "cock1.1": "F15_3_C", "cock1.2": "F15_2_C", "cock1.3": "F15_4_C", "cock2.5": "F15_8_C",
    "cock2.6": "F15_7_C", "cock2.7": "F15_5_C", "cock2.8": "F15_9_C", "cock2.10": "F15_6_C", "cock2.11": "F15_6_C",
    "cock2.12": "F15_11_C", "seats.0": "F15_10_C",
}
# Materials without a picture, all in the last tile of a sheet: red, green and blue.
PLAIN = {
    "body1.6": (38, 38, 40), "body1.7": (150, 160, 150), "body1.8": (190, 192, 196), "body5.1": (20, 20, 21), "lights.0": (150, 160, 150),
    "poly.6": (225, 225, 215), "cock2.9": (24, 24, 26), "poly_27.9": (24, 24, 26), "screens.0": (8, 14, 11),
}
GLASS = {"glass"}

# How metallic and how smooth the skin is, by texture or by plain colour, from 0 to 255. The game's shader reads the first
# from the red and the second from the alpha channel. PAINTWORK is what the F-15EX has over most of its skin.
PAINTWORK = (34, 62)
SHINE = {
    "burners": (150, 105), "holeexhaust": (90, 70), "tire_side": (0, 30), "tire_round": (0, 30), "body5.1": (0, 30),
    "body1.7": (20, 180), "lights.0": (20, 180), "body1.8": (190, 135),
}
ACROSS = 4

# How the two jets are painted: the factor for the grey of the skin.
PAINT = {"strike": 0.72, "light": 1.12}
PAINTED = {"mapsix", "mapseven", "mapeight", "mapnine", "mapfour", "mapone", "mapfive", "mapthree"}


def sheet_of(material):
    if material in GLASS:
        return "glass", None
    for name, sheet in (("skin", SKIN_SHEET), ("cockpit", COCKPIT_SHEET)):
        if material in sheet:
            return name, sorted(set(sheet.values())).index(sheet[material])
    if material in ("cock2.9", "poly_27.9", "screens.0"):
        return "cockpit", None
    return "skin", None


def onto_sheet(piece):
    """The sheet that a piece uses, and its texture places there."""
    sheet, tile = sheet_of(piece.material)
    if sheet == "glass":
        return sheet, np.zeros_like(piece.t)
    if tile is None:
        plain = sorted(PLAIN).index(piece.material)
        place = np.array([(plain % 4 + 0.5) / 4, (plain // 4 + 0.5) / 4])
        return sheet, (np.broadcast_to(place, piece.t.shape) + ACROSS - 1) / ACROSS
    inside = piece.t - np.floor(piece.t.mean(1, keepdims=True))
    inside = np.clip(inside, 0.001, 0.999)
    return sheet, (inside + [tile % ACROSS, tile // ACROSS]) / ACROSS


def sheet_picture(archive, sheet, size, paint=1.0):
    """The bottom row of tiles is the first, as in Unity."""
    picture = Image.new("RGB", (size * ACROSS,) * 2)
    names = sorted(set(sheet.values()))
    for i, name in enumerate(names):
        tile = Image.open(io.BytesIO(archive.read(f"textures/{name}.png"))).convert("RGBA")
        tile = Image.alpha_composite(Image.new("RGBA", tile.size, (60, 60, 62, 255)), tile).convert("RGB")
        if tile.size != (size, size):
            tile = tile.resize((size, size), Image.LANCZOS)
        if name in PAINTED and paint != 1.0:
            tile = tile.point(lambda value: min(255, round(value * paint)))
        picture.paste(tile, tile_box(i, size))
    box = tile_box(ACROSS * ACROSS - 1, size)
    for i, name in enumerate(sorted(PLAIN)):
        quarter = size // 4
        left, top = box[0] + i % 4 * quarter, box[1] + (3 - i // 4) * quarter
        picture.paste(PLAIN[name], (left, top, left + quarter, top + quarter))
    return picture


def shine_picture(size=32):
    """How metallic and how smooth each tile is. Each is one even value, so a small picture will do."""
    def even(name):
        metal, smooth = SHINE.get(name, PAINTWORK)
        return metal, metal, metal, smooth

    picture = Image.new("RGBA", (size * ACROSS,) * 2, even(None))
    for i, name in enumerate(sorted(set(SKIN_SHEET.values()))):
        picture.paste(even(name), tile_box(i, size))
    box = tile_box(ACROSS * ACROSS - 1, size)
    for i, name in enumerate(sorted(PLAIN)):
        quarter = size // 4
        left, top = box[0] + i % 4 * quarter, box[1] + (3 - i // 4) * quarter
        picture.paste(even(name), (left, top, left + quarter, top + quarter))
    return picture


def tile_box(i, size):
    left, top = i % ACROSS * size, (ACROSS - 1 - i // ACROSS) * size
    return left, top, left + size, top + size


def write_picture(path, picture):
    """
    DXT1, or DXT5 for a picture with alpha, with all its smaller versions, bottom row first: what the graphics card wants, so
    nothing is decoded in game. DXT1 has no alpha, which the game's shader reads as perfectly smooth.
    """
    alpha = picture.mode == "RGBA"
    compress = etcpak.compress_bc3 if alpha else etcpak.compress_bc1
    picture = picture.transpose(Image.FLIP_TOP_BOTTOM)
    size, blocks = picture.size[0], []
    while picture.size[0] >= 1:
        full = max(4, picture.size[0])
        level = picture if picture.size[0] == full else picture.resize((full, full), Image.NEAREST)
        blocks.append(compress(level.convert("RGBA").tobytes(), full, full))
        if picture.size[0] == 1:
            break
        picture = picture.resize((picture.size[0] // 2,) * 2, Image.BOX)
    with gzip.GzipFile(path, "wb", 6, mtime=0) as file:
        file.write(struct.pack("<4si", b"F15A" if alpha else b"F15T", size))
        for block in blocks:
            file.write(block)


# --- Meshes ---------------------------------------------------------------------------------------------------------

# For each distance: how far a surface may move, the size below which a loose piece is left out (both in metres), and how
# much the lighting and the picture on it matter.
DETAIL = [(0.002, 0.012, 1.0), (0.015, 0.15, 0.03), (0.07, 0.6, 0.004)]
COARSER = {
    "cockpit/inside": 4, "nozzle_L": 2, "nozzle_R": 2, "cockpit/Seat_Front": 3, "cockpit/Seat_Rear": 3, "cockpit/canopy": 2,
    "cockpit/Tire_01": 2, "gearbay_L/Tire_02": 2, "gearbay_R/Tire_03": 2,
}


def declare_simplifier():
    """The Python wrapper leaves out what the function takes, and without that ctypes passes sizes and fractions wrongly."""
    floats, whole, size = ctypes.POINTER(ctypes.c_float), ctypes.POINTER(ctypes.c_uint), ctypes.c_size_t
    function = meshoptimizer.simplifier.lib.meshopt_simplifyWithAttributes
    function.argtypes = [whole, whole, size, floats, size, size, floats, size, floats, size, ctypes.POINTER(ctypes.c_ubyte), size,
                         ctypes.c_float, ctypes.c_uint, floats]
    function.restype = size


def build_mesh(pieces, step, factor):
    """One mesh: corners that agree in everything are shared, and flat areas lose their needless points."""
    error, smallest, looks = DETAIL[step]
    whole = np.concatenate([piece.p.reshape(-1, 3) for piece in pieces])
    # The largest pieces always stay, however small the part is.
    smallest = min(smallest * min(factor, 3), 0.15 * np.linalg.norm(whole.max(0) - whole.min(0)))
    pieces = [piece for piece in pieces if piece.size > smallest]
    corners = np.concatenate([np.concatenate([piece.p, piece.n, onto_sheet(piece)[1]], 2) for piece in pieces]).reshape(-1, 8)
    # Only up close do sharp edges in the lighting matter. The picture's seams must stay, or it smears across them.
    normals = [corners[:, 3:6].round(2)] if step == 0 else []
    same = np.concatenate([corners[:, :3].round(4), corners[:, 6:].round(4), *normals], 1)
    _, first, index = np.unique(same, axis=0, return_index=True, return_inverse=True)
    points, index = corners[first].astype(np.float32), index.ravel().astype(np.uint32)
    out = np.zeros_like(index)
    weights = np.array([0.15, 0.15, 0.15, 4.0, 4.0], np.float32) * (looks if factor == 1 else looks / 20)
    count = meshoptimizer.simplify_with_attributes(
        out, index, np.ascontiguousarray(points[:, :3]), np.ascontiguousarray(points[:, 3:]), weights, target_index_count=0,
        target_error=error * factor,
        options=meshoptimizer.SIMPLIFY_ERROR_ABSOLUTE | (meshoptimizer.SIMPLIFY_LOCK_BORDER if step == 0 and factor == 1 else 0))
    used, index = np.unique(out[:count], return_inverse=True)
    return points[used], index.ravel().astype(np.uint32)


def write_model(path, places):
    """See Model.cs for the reader."""
    declare_simplifier()
    report = []
    with gzip.GzipFile(path, "wb", 9, mtime=0) as file:
        def text(value):
            data = value.encode()
            file.write(struct.pack("<i", len(data)) + data)

        entries = []
        for place, pieces in sorted(places.items()):
            by_sheet = {}
            for piece in pieces:
                by_sheet.setdefault(onto_sheet(piece)[0], []).append(piece)
            for sheet, some in sorted(by_sheet.items()):
                meshes = [build_mesh(some, step, COARSER.get(place, 1)) for step in range(len(DETAIL))]
                entries.append((place, sheet, meshes))
        file.write(struct.pack("<4sii", b"F15S", len(DETAIL), len(entries)))
        for place, sheet, meshes in entries:
            text(place)
            text(sheet)
            for points, index in meshes:
                file.write(struct.pack("<ii", len(points), len(index)))
                file.write(points[:, :3].tobytes() + points[:, 3:6].tobytes() + points[:, 6:].tobytes() + index.astype("<i4").tobytes())
            report.append((place, sheet, [len(index) // 3 for _, index in meshes]))
    return report


def main(source, target):
    target = Path(target)
    target.mkdir(parents=True, exist_ok=True)
    places = assign(load(source))
    report = write_model(target / "F15.model.gz", places)
    for place, sheet, counts in report:
        print(f"{place:36}{sheet:9}{counts}")
    print("triangles:", [sum(counts[i] for _, _, counts in report) for i in range(len(DETAIL))])
    archive = zipfile.ZipFile(source)
    for name, paint in PAINT.items():
        write_picture(target / f"F15.{name}.gz", sheet_picture(archive, SKIN_SHEET, 2048, paint))
    write_picture(target / "F15.cockpit.gz", sheet_picture(archive, COCKPIT_SHEET, 1024))
    write_picture(target / "F15.shine.gz", shine_picture())


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    main(sys.argv[1], sys.argv[2])
