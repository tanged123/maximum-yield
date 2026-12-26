"""The pieces that a submarine breaks into (Undertow's <Boat>_BattleDamage_v058.glb), bent to the new hull and painted from its sheet.
The torn edges, soot and bulkheads stay as the mod made them."""
import json
import struct

import numpy as np

import shape
from airframe import Piece, split
from boat import PAINTED

GONE = ("Mark", "Slot")                                              # painted now
OURS = dict(bow=("BowPlane",), stern=("SternPlane", "Propeller", "Duct", "TowedArrayPod"), sail=("SailPlane",))
FIELDS = dict(VEC2=2, VEC3=3, VEC4=4, SCALAR=1)


def read(path):
    """The file's description, and its parts: name -> (corners, normals, places on the texture, material names)."""
    with open(path, "rb") as f:
        data = f.read()
    size = struct.unpack_from("<I", data, 12)[0]
    about, body = json.loads(data[20:20 + size]), data[28 + size:]

    def take(i):
        a = about["accessors"][i]
        view, kind = about["bufferViews"][a["bufferView"]], {5123: "<u2", 5125: "<u4", 5126: "<f4"}[a["componentType"]]
        wide = FIELDS[a["type"]]
        if view.get("byteStride") not in (None, wide * np.dtype(kind).itemsize):
            raise ValueError("the file's numbers are mixed")
        return np.frombuffer(body, kind, a["count"] * wide, view.get("byteOffset", 0) + a.get("byteOffset", 0)).reshape(-1, wide)

    parts = {}
    for node in about["nodes"]:
        found = []
        for p in about["meshes"][node["mesh"]]["primitives"]:
            i = take(p["indices"]).ravel()
            a = p["attributes"]
            found.append([take(a[k])[i].reshape(len(i) // 3, 3, -1).astype(float) for k in ("POSITION", "NORMAL", "TEXCOORD_0")])
            found[-1].append(np.full(len(i) // 3, about["materials"][p["material"]]["name"]))
        parts[node["name"]] = [np.concatenate(k) for k in zip(*found)]
    return about, body, parts


def write(path, about, body, parts, materials):
    """parts: name -> (corners, normals, places, material names). Pictures and the materials' looks come from the old file."""
    blobs, views, accessors, meshes, nodes = [], [], [], [], []
    at = 0

    def view(raw):
        nonlocal at
        views.append(dict(buffer=0, byteOffset=at, byteLength=len(raw)))
        raw += bytes(-len(raw) % 4)
        blobs.append(raw)
        at += len(raw)
        return len(views) - 1

    def store(a, kind, form, **more):
        accessors.append(dict(bufferView=view(a.tobytes()), componentType=kind, count=len(a), type=form, **more))
        return len(accessors) - 1

    number = {m["name"]: i for i, m in enumerate(materials)}
    for name, (c, n, uv, m) in parts.items():
        primitives = []
        for one in sorted(set(m)):
            mine = m == one
            rows = np.concatenate([c[mine], n[mine], uv[mine]], 2).reshape(-1, 8).astype("<f4")
            _, first, back = np.unique(np.round(rows * np.array([2e4] * 3 + [200] * 3 + [65536] * 2)).astype(np.int64),
                                       axis=0, return_index=True, return_inverse=True)
            v = rows[first]
            primitives.append(dict(attributes=dict(POSITION=store(v[:, :3], 5126, "VEC3", min=v[:, :3].min(0).tolist(), max=v[:, :3].max(0).tolist()),
                                                   NORMAL=store(v[:, 3:6], 5126, "VEC3"), TEXCOORD_0=store(v[:, 6:], 5126, "VEC2")),
                                   indices=store(back.astype("<u4").ravel(), 5125, "SCALAR"), material=number[one]))
        nodes.append(dict(name=name, mesh=len(meshes)))
        meshes.append(dict(name=name, primitives=primitives))
    images = []
    for im in about.get("images", []):
        old = about["bufferViews"][im["bufferView"]]
        start = old.get("byteOffset", 0)
        images.append(dict(im, bufferView=view(bytes(body[start:start + old["byteLength"]]))))
    out = dict(asset=dict(version="2.0", generator="undertow-models"), scene=0, scenes=[dict(nodes=list(range(len(nodes))))], nodes=nodes, meshes=meshes,
               accessors=accessors, bufferViews=views, buffers=[dict(byteLength=at)], materials=materials, images=images)
    for k in ("textures", "samplers"):
        if k in about:
            out[k] = about[k]
    text = json.dumps(out, separators=(",", ":")).encode()
    text += b" " * (-len(text) % 4)
    data = b"".join(blobs)
    with open(path, "wb") as f:
        f.write(struct.pack("<4sIIII", b"glTF", 2, 28 + len(text) + len(data), len(text), 0x4E4F534A) + text + struct.pack("<II", len(data), 0x004E4942) + data)


def shares(old, new):
    """Where the corners of new triangles lie in the old ones that they were cut from."""
    a, e, f = old[:, 0], old[:, 1] - old[:, 0], old[:, 2] - old[:, 0]
    d = new - a[:, None]
    ee, ef, ff = (e * e).sum(1), (e * f).sum(1), (f * f).sum(1)
    de, df = (d * e[:, None]).sum(2), (d * f[:, None]).sum(2)
    whole = np.maximum(ee * ff - ef ** 2, 1e-18)[:, None]
    u, v = (de * ff[:, None] - df * ef[:, None]) / whole, (df * ee[:, None] - de * ef[:, None]) / whole
    return np.stack([1 - u - v, u, v], 2)


class Wreck:
    """places: gives each piece its spots on the sheet, as in aircraft.py."""

    def __init__(self, boat, body, full, low, places):
        self.boat, self.body, self.places = boat, body, places
        self.low = low                                               # the boat's pieces at the middle level of detail
        self.keys = [p.key for p in full if p.part == "Hull" and p.skin]
        self.bow = next(p for p in full if p.key == self.keys[-1])
        self.boxes = {}
        for p in low:
            q = p.corners.reshape(-1, 3)
            lo, hi = self.boxes.get(p.part, (np.full(3, 1e9), np.full(3, -1e9)))
            self.boxes[p.part] = np.minimum(lo, q.min(0)), np.maximum(hi, q.max(0))

    def _divide(self, c, uv, wide=.75, long=3.2):
        def too_long(a, b):
            (ra, ta, _), (rb, tb, _) = self.body.polar(a), self.body.polar(b)
            turn = np.abs((ta - tb + np.pi) % shape.TURN - np.pi)
            return (np.minimum(ra, rb) * turn / wide) ** 2 + ((a[:, 2] - b[:, 2]) / long) ** 2 > 1

        new, who = shape.mend(c, np.arange(len(c)))
        new, who = shape.cut_plane(new, who, 0, self.body.mid[:, 0].mean())
        for z in (*self.boat.BANDS, self.boat.FRONT):
            new, who = shape.cut_plane(new, who, 2, z)
        new, cut = shape.split_long(new, too_long)
        who = who[cut]
        return new, who, shares(c[who], new) @ uv[who]

    def _skin(self, c, n, uv, m):
        """The large piece with the painted hull: its skin takes the sheet, soot on it stays."""
        body, boat = self.body, self.boat
        c, who, uv = self._divide(c, uv)
        m = m[who]
        keep = c.mean(1)[:, 2] < boat.FRONT
        c, uv, m, who = c[keep], uv[keep], m[keep], who[keep]
        p = c.reshape(-1, 3)
        way = self.body.polar(c.mean(1))[1]
        back = (shape.face_normals(c)[:, :2] * np.stack([np.sin(way), np.cos(way)], 1)).sum(1) < -.2
        inner = np.isin(m, ("Well", "Cover")) | back                 # the torn skin has an inside too
        moved, there = body.settle(p, boat.NEAR)
        moved = moved.reshape(-1, 3, 3)
        r, a, middle = body.polar(moved.reshape(-1, 3))
        deep = np.minimum(r, body.at(body.new, moved.reshape(-1, 3)[:, 2], a) - .035)
        sunk = np.c_[middle + deep[:, None] * np.stack([np.sin(a), np.cos(a)], 1), moved.reshape(-1, 3)[:, 2]].reshape(-1, 3, 3)
        moved = np.where(inner[:, None, None], sunk, moved)
        out = shape.smooth_normals(moved, 40)
        lies = there.reshape(-1, 3).all(1) & ~inner
        smooth = body.normal(p).reshape(-1, 3, 3)
        outward = (smooth.mean(1) * shape.face_normals(moved)).sum(1)
        out = np.where((lies & (np.abs(outward) > .5))[:, None, None], smooth * np.sign(outward)[:, None, None], out)
        painted = lies & ~np.char.startswith(m, "M_")
        names = np.where(painted, "Skin", m)
        band = np.searchsorted(boat.BANDS, c.mean(1)[:, 2])
        for b in np.unique(band[painted]):
            mine = painted & (band == b)
            piece = Piece("Hull", names[mine], moved[mine], out[mine], "hull", True, key=self.keys[b])
            spots = self.places([piece])[id(piece)]
            uv[mine] = np.stack([spots[:, :, 0], 1 - spots[:, :, 1]], 2)
        return moved, out, uv, names

    def _detail(self, c, n, uv, m):
        """A fitting, or a ring of torn metal: moves with the skin beside it."""
        p = c.reshape(-1, 3)
        if np.linalg.norm(np.ptp(p, 0)) < 1.2:
            mid = (p.min(0) + p.max(0))[None] / 2
            return c + self.body.move(mid) - mid, n, uv, m
        c, who, uv = self._divide(c, uv, 1.3, 5.)
        moved = self.body.move(c.reshape(-1, 3)).reshape(-1, 3, 3)
        return moved, shape.smooth_normals(moved, 40), uv, m[who]

    def _own(self, *starts):
        """Our own pieces of these parts."""
        out = []
        for piece in self.low:
            if piece.part.startswith(starts) and len(piece.corners):
                spots = self.places([piece])[id(piece)]
                out.append((piece.corners, piece.normals, np.stack([spots[:, :, 0], 1 - spots[:, :, 1]], 2), piece.materials.astype(object).astype(str)))
        return out

    def _burnt_sail(self):
        """The new sail with soot along the torn edge and in patches, and an inside."""
        out = []
        for c, n, uv, m in self._own("Sail"):
            if set(m) != {"Skin"}:
                out.append((c, n, uv, m))
                continue
            mid = c.mean(1)
            low = self.boat.sail.deck
            wave = np.sin(mid[:, 2] * 1.7) + np.sin(mid[:, 2] * .63 + 1) + np.sin(mid[:, 1] * 2.1 + mid[:, 0])
            burnt = (mid[:, 1] < low + .7 + .28 * wave) | (np.hypot(mid[:, 1] - low - 3, mid[:, 2] - self.boat.SAIL[0][0] + 5) < 1.1 + .25 * wave)
            flat = np.stack([c[:, :, 2] * .25, c[:, :, 1] * .25], 2)
            out.append((c, n, np.where(burnt[:, None, None], flat, uv), np.where(burnt, "M_UT58_Soot", m)))
            out.append((c[:, ::-1] - .04 * n[:, ::-1], -n[:, ::-1], flat[:, ::-1], np.full(len(c), "M_UT58_RedOxide")))
        return out

    def part(self, name, c, n, uv, m):
        section = name.split("_")[1]
        m = np.array([k if k.startswith("M_") else k.split("_", 1)[1] for k in m])
        if section == "Radar":
            return [c, n, uv, m]
        which = split(c)
        big = np.bincount(which, np.isin(m, PAINTED)).argmax() if section != "sail" else -1
        ours = OURS.get(section, ())
        boxes = [b for part, b in self.boxes.items() if part.startswith(ours)] if ours else []
        out = []
        for i in range(which.max() + 1):
            mine = which == i
            piece = c[mine], n[mine], uv[mine], m[mine]
            p = piece[0].reshape(-1, 3)
            lo, hi = p.min(0), p.max(0)
            if i == big:
                out.append(self._skin(*piece))
            elif np.isin(piece[3], GONE).any() or any((lo > a - .15).all() and (hi < b + .15).all() for a, b in boxes):
                continue
            elif section == "sail":
                if np.char.startswith(piece[3], "Badge").any() or np.isin(piece[3], PAINTED).sum() > 60:
                    continue
                mid = (lo + hi) / 2
                fixed = self.boat._on_sail("", piece[3], piece[0], mid) if (np.char.startswith(piece[3], "UTD_")).all() else None
                if fixed is None:
                    out.append(piece)
                elif fixed:
                    out.append((fixed[0].corners, piece[1], piece[2], piece[3]))
            else:
                out.append(self._detail(*piece))
        if section == "bow":
            out += [(b.corners, b.normals, np.stack([s[:, :, 0], 1 - s[:, :, 1]], 2), b.materials) for b in [self.bow] for s in [self.places([b])[id(b)]]]
        if ours and not name.endswith("_seal"):
            out += self._own(*ours)
        if section == "sail":
            out += self._burnt_sail()
        return [np.concatenate(k) for k in zip(*out)]


def build(boat, source, target, wreck):
    about, body, parts = read(source)
    prefix = boat.NAME + "_"
    made, names = {}, set()
    for name, old in parts.items():
        c, n, uv, m = wreck.part(name, *old)
        flat = np.linalg.norm(np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0]), axis=1) > 1e-8
        m = np.array([k if k.startswith("M_") else prefix + k for k in m])
        made[name] = c[flat], n[flat], uv[flat], m[flat]
        names |= set(m[flat])
    materials = [k for k in about["materials"] if k["name"] in names]
    looks = {k["name"]: k for k in materials}
    for extra in sorted(names - set(looks)):
        materials.append(dict(name=extra, pbrMetallicRoughness=dict(baseColorFactor=[1, 1, 1, 1], metallicFactor=0, roughnessFactor=.7)))
    tone = lambda rgb: [((v / 255 + .055) / 1.055) ** 2.4 for v in rgb] + [1.]
    for k in materials:                                              # small painted bits have the colour of the sheet around them
        for start, rgb in (("Upper", boat.TOP), ("Deck", boat.DECK), ("Lower", boat.LOW), ("Boot", boat.BAND), ("Tide", boat.BAND), ("Accent", boat.ACCENT)):
            if k["name"].startswith(prefix + start):
                k["pbrMetallicRoughness"] = dict(k["pbrMetallicRoughness"], baseColorFactor=tone(rgb))
    write(target, about, body, made, materials)
    return {k: len(v[0]) for k, v in made.items()}
