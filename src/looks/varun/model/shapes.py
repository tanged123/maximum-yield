"""New shapes for the Varun: a longer nose with an air data boom, a deck behind the seat, aerials, a sensor ahead of the windscreen and
other small fittings, and a landing gear with braces, torque links, brakes, lines and lamps.

    python3 -I shapes.py <the mod's .nobp file> <work folder> <data folder>/varun

writes shapes.looks. The work folder needs map.npz (extract.py). Every part keeps its name, place and materials; fittings are added to the
part they sit on, so they come off with it and take its paint."""
import sys
from pathlib import Path

HERE = Path(__file__).parent
sys.path[:0] = [str(HERE), str(HERE.parents[1] / "models" / "model")]

import numpy as np

import bundle
import looks
import own
from arms import *  # noqa: F403 - the names of one small painting language
from ibis import ACROSS, UPWARDS, disc, nuts, placed
from phoenix import about_x, about_y, block, rod

LONGER = .55                # how much the nose grows
RADOME = 6.2                # from here on
TIP = 7.59


# ---- the nose ----

def stretched(points, normals):
    """Ahead of the radome's joint the nose grows ever faster, so that it leaves the joint without a kink."""
    points, normals = points.copy(), normals.copy()
    along = (points[:, 2] - RADOME).clip(0)
    k = LONGER / (TIP - RADOME) ** 2
    points[:, 2] += k * along ** 2
    normals[:, 2] /= 1 + 2 * k * along
    return points, normals / np.linalg.norm(normals, axis=1, keepdims=True)


# ---- fittings ----

class Fittings:
    """Shapes in the aircraft's axes that are added to parts of the mod, by the part's material."""

    def __init__(self, work):
        m = np.load(work / "map.npz")
        used = m["part"] > 0
        self.rows, self.columns = np.nonzero(used)
        self.points, self.normals = m["pos"][used], m["nor"][used].astype(float)
        self.parts, self.names = m["part"][used], list(m["names"])
        self.added = {}

    def paint(self, part, at):
        """The place on the sheet of the paint nearest to a point, on the given part."""
        own_ = np.nonzero(self.parts == self.names.index(part))[0]
        i = own_[np.linalg.norm(self.points[own_] - at, axis=1).argmin()]
        return np.array([(self.columns[i] + .5) / 4096, 1 - (self.rows[i] + .5) / 4096])

    def surface(self, x, z, up, near=.03):
        """The height of the skin there, seen from above (1) or below (-1)."""
        fits = (np.abs(self.points[:, 0] - x) < near) & (np.abs(self.points[:, 2] - z) < near) & (self.normals[:, 1] * up > .4)
        return float((self.points[fits, 1] * up).max() * up)

    def add(self, part, material, build, paint_at=None):
        """build draws into a forge model; paint_at: whose paint it takes, where the material shows the livery."""
        m = Model()
        build(m)
        m.pack(512, 512)
        mesh = m.mesh("x")
        place = np.zeros(2) if paint_at is None else self.paint(part, np.array(paint_at))
        middle = mesh["v"].mean(0)
        flat = place + (mesh["v"][:, [2, 0]] - middle[[2, 0]]) * .006        # a speck of one tone, but not a single point
        self.added.setdefault(part, []).append((material, mesh["v"].astype(float), mesh["n"].astype(float), flat, mesh["t"][0]))


def blade(at, height, length, sweep, up=1, thick=.011):
    """A blade aerial, standing on the skin."""
    def build(m):
        lens = lambda k, tall: (tall, [(-thick * k, -length * (1 - k) * .2 - length / 2 * k), (-thick * k * .9, 0), (0, length / 2 * k), (thick * k * .9, 0), (0, -length / 2 * k)], .002, 1)
        rows = [(t, 1 - .45 * t ** 1.5) for t in np.linspace(0, 1, 6)]
        for (t0, k0), (t1, k1) in [((0, 1), (1, .5))]:
            p = []
            for t, k in rows:
                outline = [(thick * k * np.sin(a) * (1 if abs(np.cos(a)) < .98 else 1), length / 2 * k * np.cos(a)) for a in np.linspace(0, 2 * np.pi, 15)[:-1]]
                p.append((t * height, [(x, z - sweep * t) for x, z in outline], .0006, 1))
            cap = (height * 1.004, [(x * .05, z * .05 - sweep * .97) for x, z in [(thick * .5 * np.sin(a), length * .27 * np.cos(a)) for a in np.linspace(0, 2 * np.pi, 15)[:-1]]], .00001, 1)
            foot = (-.03, p[0][1], .0006, 1)
            turn = np.array([[1., 0, 0], [0, 0, 1], [0, 1, 0]]) * [[1], [up], [1]]          # x stays, the outline's y runs along the hull, the length stands up
            m.loft("x", [cap, "hard", *p[::-1], foot], "blade", move=placed(turn, at), plain=True)
    return build


def pod(at, profile, squash=1., k=6):
    """A body along the line of flight. profile: (forward, radius)."""
    def build(m):
        m.loft("x", [(z, [(r * np.cos(a), r * squash * np.sin(a)) for a in np.linspace(0, 2 * np.pi, 4 * k + 1)[:-1]], .00001, 1) for z, r in profile], "pod", move=placed(np.eye(3), at), plain=True)
    return build


def drawn(*pieces):
    """Blocks (middle, size) and rods (from, to, radius)."""
    def build(m):
        for a, b, *r in pieces:
            if r: rod(m, "x", a, b, r[0], "rod")
            else: block(m, "x", a, b, "block", None, min(b) * .22)
    return build


RIM = np.array([(2.16, .36, .82), (2.25, .45, .73), (2.4, .52, .64), (2.55, .58, .56), (2.7, .61, .52), (2.86, .64, .47)])       # the canopy's edge: forward, out, height


def deck(m):
    """A shelf behind the seat that closes the empty tub, with a wall down to the floor at its front."""
    slices = []
    for z, x, y in RIM[::-1]:
        x, y = x + .03, y - .06
        slices.append((z, [(-x, y - .02), (-x * .72, y + .035), (-x * .3, y + .055), (x * .3, y + .055), (x * .72, y + .035), (x, y - .02), (x, y - .05), (-x, y - .05)], .004, 1))
    z, x, y = RIM[-1]
    front = [(-x - .02, y - .08), (-x * .72, y - .025), (-x * .3, y - .005), (x * .3, y - .005), (x * .72, y - .025), (x + .02, y - .08), (x * .8, -.36), (-x * .8, -.36)]
    small = [(a * .02, .1 + b * .02) for a, b in front]
    m.loft("x", [(z + .012, small, .00001, 1), "hard", (z + .012, front, .004, 1), (z - .02, front, .004, 1)], "wall", plain=True)
    m.loft("x", slices, "shelf", plain=True)


def fittings(f):
    nose, hull, front = "nose", "baanish_varun", "cockpit"
    # air data boom
    tip = np.array([0, -.215, TIP + LONGER - .07])
    f.add(nose, 1, pod(tip, [(.60, .0005), (.598, .0055), (.34, .0075), (.33, .0125), (.10, .0155), (.0, .027), (-.08, .036)], k=4))
    f.add(nose, 2, pod(tip, [(.352, .0125), (.347, .0155), (.330, .0155), (.325, .0125)], k=4))
    for s in (-1, 1):
        f.add(nose, 1, drawn((tip + [0, 0, .27], tip + [s * .05, 0, .235], .004), ))          # vanes of the boom
    # infrared sensor ahead of the windscreen, to the right
    y = f.surface(.17, 6.05, 1)
    f.add(front, 0, pod((.17, y - .035, 6.02), [(.13, .002), (.12, .028), (.09, .055), (.04, .078), (-.02, .086), (-.10, .082), (-.22, .058), (-.36, .02), (-.40, .002)], .95), (.17, y, 6.0))
    f.add(front, 2, pod((.17, y + .022, 6.085), [(.064, .002), (.058, .024), (.042, .043), (.018, .057), (-.01, .061), (-.03, .055), (-.05, .002)], 1.))
    # probes and aerials
    for s in (-1, 1): f.add(front, 3, drawn(((s * .44, -.02, 5.72), (s * .56, -.045, 5.76), .007), ((s * .555, -.043, 5.74), (s * .555, -.043, 5.90), .006)))
    f.add(hull, 0, blade((0, f.surface(0, .10, 1), .10), .15, .21, .09), (0, 1., .1))
    f.add(hull, 0, blade((0, f.surface(0, -1.42, 1), -1.42), .10, .16, .05), (0, .9, -1.4))
    f.add(front, 0, blade((0, f.surface(0, 2.35 + 1.9, -1), 4.05), .11, .17, .06, -1), (.25, -.7, 4.05))
    f.add(hull, 0, blade((0, f.surface(0, -.9, -1), -.9), .12, .18, .07, -1), (.3, -.7, -.9))
    # jackets of the flaps' drives, under the wing ahead of the hinges
    for side in "LR":
        s = -1 if side == "L" else 1
        for part, x, z in ((f"wing1a_{side}", 1.95, -3.40), (f"wing2_{side}", 3.25, -3.16)):
            y = f.surface(s * x, z, -1)
            f.add(part, 0, pod((s * x, y - .012, z), [(.62, .002), (.55, .018), (.40, .038), (.18, .052), (-.02, .052), (-.14, .040), (-.20, .024), (-.21, .002)], .95, 4), (s * x, y, z + .3))
        # wicks that let static go, on the trailing edges
        for part, ends in ((f"flap_{side}_visible", (1.75, 2.45)), (f"aileron_{side}_visible", (3.05, 3.45, 3.85))):
            own_ = f.points[f.parts == f.names.index(part)]
            for x in ends:
                edge = own_[np.abs(np.abs(own_[:, 0]) - x) < .02]
                end = edge[edge[:, 2].argmin()].astype(float)
                f.add(part, 1, drawn((end + [0, 0, .02], end - [0, 0, .11], .0035)))
    # warning receivers at the top of the fin
    f.add("vstab2", 0, pod((0, 2.955, -5.30), [(.66, .002), (.60, .022), (.46, .046), (.20, .060), (-.25, .062), (-.58, .056), (-.66, .046)], 1.), (0, 2.9, -5.1))
    f.add("vstab2", 1, pod((0, 2.955, -5.30), [(-.655, .046), (-.69, .040), (-.715, .022), (-.722, .001)], 1.))
    # behind the seat
    f.add(front, 1, deck)
    y = lambda z: np.interp(z, RIM[:, 0], RIM[:, 2])
    f.add(front, 3, drawn(((-.25, y(2.66) + .050, 2.66), (.20, .07, .20)), ((.27, y(2.70) + .045, 2.70), (.16, .065, .15)), ((.25, y(2.46) + .045, 2.47), (.14, .06, .14)), ((0, y(2.80) + .05, 2.80), (0, y(2.28) + .09, 2.24), .022)))
    f.add(front, 2, drawn(((-.25, y(2.42) + .05, 2.42), (.20, .09, .14)), ((-.13, y(2.64) + .05, 2.66), (.18, y(2.70) + .05, 2.70), .009), ((.27, y(2.60) + .04, 2.62), (.25, y(2.54) + .04, 2.52), .010), ((-.40, y(2.78) - .0, 2.80), (-.36, y(2.36) + .0, 2.36), .012),
                          ((.42, y(2.78) - .0, 2.80), (.37, y(2.36) + .0, 2.36), .012)))


# ---- landing gear: the right main leg and the nose leg, standing at the height where they turn ----

ENAMEL, FORGING, CHROME, HOSE, BRAKE, BRASS = (.66, .675, .68), (.50, .51, .52), (.80, .81, .83), (.05, .05, .055), (.20, .19, .185), (.55, .47, .30)
MAIN_AXLE, NOSE_AXLE = -1.615, -1.257        # where the axles are, below the point the leg turns about


def column(m, part, rows, name, at=(0, 0, 0)):
    """A turned piece standing upright. rows: (height, radius), from the top down."""
    out = []
    for q in rows: out.append(q if q == "hard" else circle(q[0], q[1], k=6))
    m.loft(part, out, name, move=placed(UPWARDS, at), plain=True)


def links(m, part, a, b, half_a, half_b, name, x=0.):
    """One half of a torque link: two bars from a pair of lugs to the joint at its tip, and a web between them."""
    share = None
    for s in (-1, 1): share = rod(m, part, (x + s * half_a, *a), (x + s * half_b, *b), .0115, name, share)
    rod(m, part, (x - half_a - .018, *a), (x + half_a + .018, *a), .013, "pin")
    mid = (np.array(a) + np.array(b)) / 2
    rod(m, part, (x - (half_a + half_b) / 2, *mid), (x + (half_a + half_b) / 2, *mid), .008, name)


def lamp(m, part, at, r):
    m.loft(part, [circle(.012, .001, k=5), circle(.009, r * .6, k=5), circle(.0, r * .9, k=5), "hard", circle(.008, r * .92, k=5), circle(.008, r, k=5), circle(-.01, r * 1.02, k=5), circle(-.045, r * .7, k=5), circle(-.06, r * .3, k=5)], "lamp", move=placed(np.eye(3), at), plain=True)


def main_leg():
    m, up, low = Model(), "sprung", "unsprung"
    m.loft(up, [circle(z, r, k=6) if z != "hard" else "hard" for z, r in [(.150, .001), ("hard", 0), (.150, .040), (.146, .046), (.112, .046), ("hard", 0), (.110, .066), (.100, .070), (-.090, .070), (-.100, .066), ("hard", 0), (-.102, .046), (-.116, .046), (-.120, .040), ("hard", 0), (-.120, .001)]], "trunnion", plain=True)
    column(m, up, [(.06, .050), (-.05, .066), (-.16, .064), "hard", (-.165, .072), (-.205, .072), "hard", (-.21, .060), (-.47, .058), "hard", (-.475, .068), (-.515, .068), "hard", (-.52, .058), (-.74, .058), "hard", (-.745, .072), (-.755, .075), (-.825, .075), (-.835, .072), "hard",
                   (-.837, .062), (-.875, .060), (-.885, .052), "hard", (-.885, .030)], "cylinder")
    # the web between trunnion and cylinder, and the braces
    for s in (-1, 1): rod(m, up, (0, .0, s * .095), (0, -.47, s * .030), .018, "brace")
    rod(m, up, (.085, .045, .02), (.055, -.49, .02), .020, "jack")
    rod(m, up, (.058, -.44, .02), (.052, -.68, .02), .012, "ram")
    block(m, up, (.052, -.70, .02), (.040, .055, .050), "lug", None, .008)
    block(m, up, (.088, .045, .02), (.050, .060, .060), "lug", None, .008)
    nuts(m, up, about_y(0), (0, 0, .149), .030, 6, .0055, .005)
    for a in (-.19, -.495): block(m, up, (-.066, a, 0), (.030, .034, .045), "clamp", None, .006)
    for z in (-.018, .018):
        for a, b in (((-.085, -.02), (-.086, -.19)), ((-.086, -.19), (-.086, -.50)), ((-.086, -.50), (-.084, -.82))): rod(m, up, (*a, z), (*b, z), .0065, "hose")
    block(m, up, (0, -.79, -.078), (.085, .050, .050), "lug", None, .008)
    links(m, up, (-.79, -.100), (-1.16, -.185), .034, .016, "link")
    # what moves with the wheel. Its own height is counted from the axle, which lies beside the leg
    x = .172
    h = lambda y: y - MAIN_AXLE
    column(m, low, [(h(-.80), .041), (h(-1.50), .041)], "slider", (x, 0, 0))
    column(m, low, [(.165, .043), (.160, .056), (.120, .060), (.055, .064), (.0, .070), (-.045, .060), (-.062, .030), (-.064, .001)], "knuckle", (x, 0, 0))
    rod(m, low, (x, 0, 0), (-.06, 0, 0), .034, "axle")
    m.loft(low, [circle(z, r, k=8) if z != "hard" else "hard" for z, r in [(.120, .001), ("hard", 0), (.120, .060), (.118, .135), (.114, .140), ("hard", 0), (.112, .128), (.098, .128), ("hard", 0), (.096, .140), (.084, .140), ("hard", 0), (.082, .128), (.070, .128)]], "brake", move=placed(ACROSS), plain=True)
    for s in (-1, 1): block(m, low, (.108, .100, s * .066), (.050, .075, .070), "caliper", None, .010)
    links(m, low, (.120, -.062), (h(-1.16), -.185), .034, .016, "link", x)
    block(m, low, (x, .120, -.055), (.085, .050, .040), "lug", None, .008)
    rod(m, low, (x - .05, .50, -.030), (.115, .15, -.075), .0065, "hose")
    rod(m, low, (x - .045, h(-.9), -.02), (x - .05, .50, -.030), .0065, "hose")
    return m, {"sprung": .1, "unsprung": .1}


def nose_leg():
    m, up, low = Model(), "sprung", "unsprung"
    m.loft(up, [(q if q == "hard" else circle(*q, k=6)) for q in [(.108, .001), "hard", (.108, .034), (.104, .038), (.078, .038), "hard", (.076, .052), (-.076, .052), "hard", (-.078, .038), (-.104, .038), (-.108, .034), "hard", (-.108, .001)]], "trunnion", move=placed(ACROSS), plain=True)
    column(m, up, [(.05, .040), (-.03, .052), (-.13, .050), "hard", (-.135, .060), (-.165, .060), "hard", (-.17, .048), (-.36, .047), "hard", (-.365, .066), (-.37, .069), (-.425, .069), (-.43, .066), "hard", (-.435, .048), (-.49, .048), "hard", (-.495, .060), (-.53, .060), (-.54, .050), "hard", (-.54, .028)], "cylinder")
    for s in (-1, 1): rod(m, up, (s * .066, .0, 0), (s * .030, -.30, 0), .014, "brace")
    for s in (-1, 1): rod(m, up, (s * .075, -.395, .030), (s * .075, -.395, -.055), .017, "jack")          # steering
    for s in (-1, 1): rod(m, up, (s * .075, -.395, .030), (s * .075, -.395, .055), .009, "ram")
    block(m, up, (0, -.270, .062), (.190, .036, .034), "clamp", None, .006)
    for s in (-1, 1): lamp(m, up, (s * .062, -.270, .118), .050)
    for s in (-1, 1):
        rod(m, up, (s * .020, -.02, -.060), (s * .020, -.33, -.058), .0055, "hose")
        rod(m, up, (s * .020, -.33, -.058), (s * .040, -.52, -.055), .0055, "hose")
    block(m, up, (0, -.505, -.060), (.070, .040, .040), "lug", None, .007)
    links(m, up, (-.505, -.078), (-.80, -.150), .028, .014, "link")
    h = lambda y: y - NOSE_AXLE
    column(m, low, [(h(-.49), .033), (.10, .033)], "slider")
    column(m, low, [(.125, .034), (.120, .044), (.07, .047), (.0, .052), (-.035, .044), (-.046, .022), (-.047, .001)], "knuckle")
    rod(m, low, (-.168, 0, 0), (.168, 0, 0), .026, "axle")
    links(m, low, (.095, -.050), (h(-.80), -.150), .028, .014, "link")
    block(m, low, (0, .095, -.042), (.070, .040, .032), "lug", None, .007)
    rod(m, low, (0, -.02, .045), (0, -.02, .085), .013, "pin")          # for the tow bar
    return m, {"sprung": .1, "unsprung": .1}


def gear_paint(i, canvas):
    kinds = dict(cylinder=(ENAMEL, .46, 0), trunnion=(ENAMEL, .46, 0), knuckle=(ENAMEL, .46, 0), brace=(ENAMEL, .46, 0), link=(ENAMEL, .46, 0), jack=(FORGING, .5, .5), ram=(CHROME, .8, .9), slider=(CHROME, .84, .9), lug=(FORGING, .45, .4),
                 clamp=(FORGING, .45, .5), hose=(HOSE, .35, 0), nut=(FORGING, .5, .7), pin=(FORGING, .5, .7), axle=(FORGING, .55, .7), brake=(BRAKE, .42, .7), caliper=(BRASS, .42, .3), lamp=(FORGING, .5, .6))
    base, smooth, metal = kinds[i.name]
    c = canvas(base=base, smooth=smooth, age="modern")
    c.me += metal
    if i.name == "lamp": c.put((c.S < .055) * 1., (.86, .88, .90), 1, .9, .2)
    if i.name == "cylinder":
        c.label(-.30, 180, .050, .036)
        c.label(-.62, 180, .050, .030)
        c.dirt += .25
    clean = i.name in ("slider", "ram", "lamp")
    return c.finish(.2 if clean else 1.0, .15 if clean else 1.2)


def mirrored(corners, submeshes):
    corners = corners.copy()
    corners[:, [0, 3]] *= -1
    return corners, [t[:, ::-1] for t in submeshes]


def main(source, work, out):
    parts = {p.path.split("/")[-1] + ("#" if "lod1" in p.path.split("/")[-1] else ""): p for p in bundle.parts(source, lambda n: n == "baanish_varun")}
    book = own.Book()
    for name, (m, margins), old in (("varun main leg", main_leg(), ("gear_L_sprung", "gear_L_unsprung")), ("varun nose leg", nose_leg(), ("gear_F", "gear_F_unsprung"))):
        pictures, entries = own.make(name, m, gear_paint, dict(zip(("sprung", "unsprung"), (parts[o] for o in old))), 1024, 512, margin=.32, shadow=.55)
        book.add(pictures, entries)
        if "main" in name:
            sheet = len(book.sheets) - 1
            for (was, corners, submeshes) in entries:
                twin = parts[{"gear_L_sprung": "gear_R_sprung", "gear_L_unsprung": "gear_R_unsprung"}[was.path.split("/")[-1]]]
                corners, submeshes = mirrored(corners, submeshes)
                book.models.append(looks.model(twin.name, len(twin.points), twin.size, corners, submeshes, sheet))

    f = Fittings(Path(work))
    fittings(f)
    for name in {*f.added, "nose", "nose_lod1#"}:
        p = parts[name]
        points, normals, paint, submeshes = p.points, p.normals, p.paint, [t.copy() for t in p.submeshes]
        if name.startswith("nose"):
            world = points @ p.place[:3, :3].T + p.place[:3, 3]
            world, normals = stretched(world, normals @ np.linalg.inv(p.place[:3, :3]))
            points, normals = (world - p.place[:3, 3]) @ np.linalg.inv(p.place[:3, :3]).T, normals @ p.place[:3, :3]
        back = np.linalg.inv(p.place)
        flipped = np.linalg.det(p.place[:3, :3]) < 0
        for material, v, n, uv, t in f.added.get(name, ()):
            submeshes[material] = np.concatenate([submeshes[material], (t[:, ::-1] if flipped else t) + len(points)])
            points = np.concatenate([points, v @ back[:3, :3].T + back[:3, 3]])
            n = n @ p.place[:3, :3]
            normals, paint = np.concatenate([normals, n / np.linalg.norm(n, axis=1, keepdims=True).clip(1e-9)]), np.concatenate([paint, uv])
        print(f"{name}: {sum(map(len, p.submeshes))} triangles, now {sum(map(len, submeshes))}")
        book.models.append(looks.model(p.name, len(p.points), p.size, np.hstack([points, normals, paint]), submeshes))
        kept[name] = points, normals, paint, submeshes
    book.write(Path(out) / "shapes.looks", "HF-30 Varun")


kept = {}          # for render checks

if __name__ == "__main__": main(*sys.argv[1:4])
