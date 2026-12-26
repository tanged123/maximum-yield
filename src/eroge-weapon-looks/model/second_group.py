"""The second group of weapons, in the same way as weapons.py: CM-102, YJ-17, YJ-19, YJ-20 and YJ-20A, PL-16 and CM-401."""

import numpy as np
from forge import *  # noqa: F403 - the names of one small painting language
from weapons import VOID, jacket, side

CROSS = (135, 45, 225, 315)  # four fins in an X
SOOT = (0.13, 0.13, 0.135)


def turned(turn, y=0.0):
    """The matrix that swings something on top of a body (whose axis lies at height y) around it; 90 is the left side"""
    a = np.radians(turn)
    M = np.eye(4)
    M[:2, :2] = [[np.cos(a), -np.sin(a)], [np.sin(a), np.cos(a)]]
    M[1, 3] = y
    return M


def bump(m, part, turn, r, z0, z1, w, h, name, share=None, axis=0.0, nose=0.03, x=0.0, round_=0.35):
    """A box on the skin of radius r, sloping down over 'nose' metres at both ends"""
    low = r - 0.02
    st = [
        box(z0, w * 0.75, r + 0.001, low, w * 0.1, x),
        box(z0 - nose, w, r + h, low, min(w, h) * round_, x),
        box(z1 + nose, w, r + h, low, min(w, h) * round_, x),
        box(z1, w * 0.75, r + 0.001, low, w * 0.1, x),
    ]
    return m.loft(part, st, name, share=share, move=turned(turn, axis), plain=True)


def strap(m, part, z0, z1, r, h, share=None, axis=0.0, name="strap"):
    st = [
        circle(z0, r - 0.001, axis),
        circle(z0 - 0.002, r + h, axis),
        "hard",
        circle(z1 + 0.002, r + h, axis),
        "hard",
        circle(z1, r - 0.001, axis),
    ]
    return m.loft(part, st, name, share=share, plain=True)


def cut(m, part, st, *at, name="body", **k):
    """A long body on several strips of the sheet, cut at the stations at these places"""
    i = 0
    for z in at:
        j = next(j for j, q in enumerate(st) if q != "hard" and q[0] == z)
        m.loft(part, st[i : j + 1], name, **k)
        i = j
    m.loft(part, st[i:], name, **k)


def tube(c, z, r, axis=0.0):
    """black inside of a rear tube: everything behind z that is nearer the axis than r"""
    R = np.hypot(c.P[..., 0], c.P[..., 1] - axis)
    c.put(((c.Z < z) & (R < r)) * 1.0, VOID, 1, 0.25, 0)


# ---------------------------------------------------------------- CM-102
def cm102():
    m = Model()
    C = circle
    nose = (
        (2.001, 0.003), (1.99, 0.010), (1.97, 0.022), (1.945, 0.034), (1.90, 0.052), (1.83, 0.070), (1.75, 0.0885), (1.65, 0.106),
        (1.55, 0.119), (1.45, 0.1243), (1.38, 0.125), (0.0, 0.125), (-1.93, 0.125), (-1.985, 0.124),
    )  # fmt: skip
    st = [C(z, r) for z, r in nose]
    st += [
        C(-2.001, 0.119),
        "hard",
        C(-2.001, 0.109),
        "hard",
        C(-1.93, 0.100),
        C(-1.86, 0.070),
        "hard",
        C(-1.80, 0.072),
        "hard",
        C(-1.8005, 0.001),
    ]
    cut(m, "Body", st, 0.0)
    a = None
    for z in (-0.235, -0.592):
        a = strap(m, "Body", z, z - 0.052, 0.125, 0.0035, a)
    a = b = None
    for z in (-0.261, -0.618):
        a = bump(m, "Body", 0, 0.125, z + 0.030, z - 0.030, 0.019, 0.012, "lug", a, nose=0.006)
        b = m.loft(
            "Body",
            [box(z + 0.013, 0.007, 0.160, 0.12, 0.004), box(z + 0.007, 0.0075, 0.1665, 0.12, 0.004), box(z - 0.007, 0.0075, 0.1665, 0.12, 0.004), box(z - 0.013, 0.007, 0.160, 0.12, 0.004)],
            "lug",
            share=b,
            plain=True,
        )  # fmt: skip
    w = t = h = f = None
    for a in CROSS:
        w = m.fin(
            "Body",
            [(0.120, -0.060, -0.846, 0.014), (0.262, -0.176, -0.815, 0.008), (0.274, -0.196, -0.812, 0.005)],
            a,
            name="fin",
            share=w,
            le=0.05,
            te=0.05,
            cap=2,
        )
        t = m.fin(
            "Body",
            [(0.128, -1.786, -1.960, 0.017), (0.288, -1.862, -1.960, 0.009), (0.300, -1.875, -1.960, 0.005)],
            a,
            name="fin",
            share=t,
            le=0.16,
            te=0.12,
            cap=2,
        )
        h = bump(m, "Body", a - 90, 0.1245, -1.872, -1.922, 0.022, 0.007, "boss", h, nose=0.012, round_=0.9)
        for z in (-0.261, -0.618):
            f = bump(m, "Body", a - 90, 0.127, z + 0.024, z - 0.024, 0.022, 0.006, "boss", f, nose=0.006)

    def paint(i, cv):
        n = i.name
        if n == "body":
            c = cv(base=(0.50, 0.51, 0.52), smooth=0.48)
            c.zone(1.38, 9, (0.30, 0.31, 0.325), 0.55)
            c.zone(1.97, 9, (0.44, 0.43, 0.41), 0.5, 0.3)
            c.seam(1.38, 0.05, -1)
            c.band(1.24, 0.045)
            c.band(0.50, 0.035, BROWN)
            for z, b in ((1.29, 0), (0.80, 0.05), (0.56, 0), (-0.98, 0.06), (-1.69, 0.05)):
                c.seam(z, b, -1)
            c.zone(-1.69, -1.99, (0.40, 0.41, 0.42), 0.46)
            c.seam(-1.74)
            for a in (1, 0):
                S = lambda v: side(a, v)
                c.text("CM-102", 1.02, S(6), 0.044)
                c.text("CM12410040482", 0.23, S(4), 0.018, INK, 0.8, cut=False)
                c.panel(0.67, S(0), 0.13, 0.075, 0.01)
                c.label(0.67, S(0), 0.045, 0.026)
                c.triangle(0.43, S(2), 0.045)
                c.panel(0.96, S(-38), 0.17, 0.07, 0.01)
                c.crossbox(0.04, S(3), 0.032)
                c.crossbox(-1.05, S(0), 0.032)
                jack_z = -1.36
                c.lines(["NO STEP", "NO LIFT"], jack_z, S(0), 0.014)
                c.panel(jack_z, S(0), 0.16, 0.06, 0.005, "line")
                c.panel(-1.56, S(0), 0.11, 0.07, 0.008)
                c.arrow(-1.56, S(0), 0.03)
                c.panel(-0.43, S(0), 0.20, 0.08, 0.01)
            c.panel(0.98, 90, 0.16, 0.06, 0.008)
            c.panel(0.30, 90, 0.10, 0.05, 0.006, "plate", (0.40, 0.41, 0.42))
            c.text("LIFT", -0.36, 90, 0.018, INK, 0.7, cut=False)
            c.long(270, 0.75, -1.65, 0.08)
            c.panel(0.98, 270, 0.20, 0.07, 0.01)
            c.zone(-1.988, -9, STEEL, 0.5, 0.75)
            tube(c, -1.7, 0.1085)
        elif n == "fin":
            c = cv(base=(0.27, 0.28, 0.295), smooth=0.45)
            c.finedge(k=0.7)
            if i.w > 0.5:
                [c.panel(z, 0.195, 0.19, 0.075, 0.008) for z in (-0.42, -0.66)]
                [c.dot((slice(None), slice(None)), c.Z - z, c.A - 0.140, 0.004) for z in np.arange(-0.80, -0.10, 0.07)]
        elif n == "strap":
            c = cv(base=(0.40, 0.41, 0.42), smooth=0.5)
            c.wear += 0.2
        else:
            c = cv(base=(0.30, 0.305, 0.315), smooth=0.5)
            c.wear += 0.3
        return c.finish()

    return m, paint, {"Body": "cm102/Body"}


# ---------------------------------------------------------------- YJ-17
def yj17():
    m = Model()
    Y = -0.35
    C = lambda z, r, y=0.0: circle(z, r, Y + y, 0, 10)

    def dome(z, w, top, lip, bot):
        c = [(-w * 0.45, bot), (-w, lip), (-w, top), (w, top), (w, lip), (w * 0.45, bot)]
        return z, [(x, y + Y) for x, y in c], [w * 0.4, 0.004, w, w, 0.004, w * 0.4], 5

    def six(z, r):  # a circle with as many points as the dome
        t = np.radians([240, 180, 120, 60, 0, 300])
        R = r / np.cos(np.pi / 6)
        return z, [(np.cos(a) * R, np.sin(a) * R + Y + 0.006) for a in t], r, 5

    glider = [
        dome(5.207, 0.003, -0.088, -0.092, -0.094),
        dome(5.17, 0.024, -0.075, -0.092, -0.098),
        dome(5.10, 0.048, -0.056, -0.093, -0.101),
        dome(5.00, 0.059, -0.033, -0.093, -0.104),
        dome(4.80, 0.068, 0.000, -0.093, -0.107),
        dome(4.265, 0.095, 0.072, -0.093, -0.117),
        dome(3.60, 0.133, 0.130, -0.112, -0.142),
        dome(3.00, 0.164, 0.172, -0.128, -0.169),
        dome(2.40, 0.190, 0.208, -0.143, -0.198),
        dome(1.90, 0.212, 0.236, -0.155, -0.224),
        "hard",
        six(1.874, 0.2355),
        six(1.764, 0.2700),
        six(1.737, 0.2700),
        "hard",
        six(1.7365, 0.002),
    ]
    m.loft("Nose", glider, "glider")
    w = f = None
    for a in (180, 0):
        s = [(0.085, 4.265, 2.330, 0.024), (0.311, 3.553, 2.210, 0.018), (0.345, 3.000, 2.190, 0.016), (0.376, 2.230, 2.164, 0.010)]
        w = m.fin("Nose", s, a, at=(0, Y - 0.105), name="strake", share=w, le=0.03, te=0.05, cap=1)
    for a, top in ((180, 0.379), (0, 0.379), (90, 0.369), (270, 0.356)):
        y = Y - 0.112 if a in (0, 180) else Y
        f = m.fin(
            "Nose",
            [(0.170, 2.330, 1.876, 0.026), (top - 0.018, 1.995, 1.876, 0.016), (top, 1.960, 1.876, 0.010)],
            a,
            at=(0, y),
            name="glider fin",
            share=f,
            le=0.12,
            te=0.08,
            cap=2,
        )
    front = [
        C(1.734, 0.262, 0.006),
        C(1.734, 0.2705, 0.006),
        C(1.657, 0.2705, 0.003),
        "hard",
        C(1.655, 0.274),
        C(0.727, 0.406),
        C(-0.30, 0.406),
        C(-1.570, 0.406),
        C(-1.578, 0.400),
    ]
    front += [
        "hard",
        C(-1.578, 0.359),
        "hard",
        C(-1.40, 0.359),
        "hard",
        C(-1.402, 0.150),
        "hard",
        C(-1.44, 0.150),
        C(-1.562, 0.226),
        "hard",
        C(-1.562, 0.214),
        "hard",
        C(-1.43, 0.12),
        "hard",
        C(-1.4305, 0.001),
    ]
    cut(m, "Front", front, -0.30)
    rear = [
        C(-1.523, 0.002),
        "hard",
        C(-1.523, 0.340),
        "hard",
        C(-1.523, 0.357),
        C(-1.577, 0.357),
        "hard",
        C(-1.5785, 0.400),
        C(-1.586, 0.406),
        C(-2.6, 0.406),
        C(-3.645, 0.406),
        "hard",
        C(-3.660, 0.421),
        C(-3.675, 0.421),
    ]
    rear += [
        "hard",
        C(-3.675, 0.359),
        "hard",
        C(-3.50, 0.359),
        "hard",
        C(-3.502, 0.150),
        "hard",
        C(-3.54, 0.150),
        C(-3.659, 0.227),
        "hard",
        C(-3.659, 0.215),
        "hard",
        C(-3.53, 0.12),
        "hard",
        C(-3.5305, 0.001),
    ]
    m.loft("Rear", rear, "body")
    base = (0.44, 0.465, 0.46)
    grid = (0.085, 0.088, 0.095)

    def port(c, z, a, w, h):
        """one of the dark grids in the skin"""
        c.panel(z, a, w + 0.035, h + 0.035, 0.012, "cut")
        c.panel(z, a, w, h, 0.006, "sunk")
        for j in range(5):
            c.panel(z + (j - 2) * w / 5, a, w / 5 * 0.55, h * 0.92, 0.002, "plate", grid, bolts=False)

    def paint(i, cv):
        n = i.name
        if n == "body":
            c = cv(base=base, smooth=0.47)
            for z, b in (
                (1.655, 0.07),
                (0.727, 0.09),
                (0.33, 0),
                (-0.55, 0.12),
                (-1.16, 0.12),
                (-1.52, 0.09),
                (-1.64, 0.09),
                (-2.20, 0.12),
                (-3.33, 0.12),
            ):
                c.seam(z, b, -1 if z > -1.6 else 1)
            c.zone(1.655, 9, (0.30, 0.31, 0.315), 0.46)
            c.band(1.52, 0.07)
            c.band(-1.40, 0.055, BROWN)
            c.zone(-3.645, -9, (0.20, 0.205, 0.21), 0.5, 0.5)
            for a in (52, 128, 232, 308):
                port(c, 0.565, a, 0.19, 0.24)
                port(c, -0.93, a, 0.19, 0.24)
            for a in (0, 60, 120, 180, 240, 300):
                port(c, -1.99, a, 0.20, 0.24)
                port(c, -3.49, a, 0.15, 0.20)
            for a in (1, 0):
                S = lambda v: side(a, v)
                c.text("YJ-17", -0.18, S(4), 0.13)
                c.triangle(1.22, S(0), 0.10)
                c.panel(0.10, S(-34), 0.32, 0.18, 0.02)
                c.crossbox(0.10, S(-34), 0.07)
                c.panel(1.02, S(-28), 0.24, 0.16, 0.02)
                c.label(1.02, S(-28), 0.08, 0.05)
                c.panel(-0.62, S(-36), 0.30, 0.16, 0.02)
                c.panel(-2.62, S(18), 0.44, 0.24, 0.03)
                c.text("CLEAR", -2.62, S(18), 0.05, INK, 0.7)
                c.triangle(-3.10, S(-10), 0.10)
                c.panel(-3.08, S(22), 0.24, 0.16, 0.02)
                c.arrow(-3.08, S(22), 0.07)
                c.lines(["USE DESIGNATED", "JACK POINTS ONLY"], -2.62, S(-22), 0.032)
                c.panel(-2.62, S(-22), 0.66, 0.15, 0.01, "line")
                c.long(S(68), 0.30, -0.55, 0.12)
                c.long(S(68), -2.22, -3.30, 0.12)
            for z in (0.15, -0.40, -2.62):
                c.panel(z, 90, 0.34, 0.20, 0.02)
                c.panel(z, 270, 0.34, 0.22, 0.02)
            c.text("LIFT", 0.15, 90, 0.05, INK, 0.7, cut=False)
            c.text("LIFT", -2.62, 90, 0.05, INK, 0.7, cut=False)
            R = np.hypot(c.P[..., 0], c.P[..., 1] - Y)
            deep = (c.Z < -1.39) & (c.Z > -1.58) & (R < 0.3585) if c.Z.max() < 0 and c.Z.min() > -2 else (c.Z < -3.45) & (R < 0.3585)
            c.put(deep * 1.0, SOOT, 1, 0.4, 0.4)
            c.put((deep & (R < 0.213)) * 1.0, VOID, 1, 0.25, 0)
            if c.Z.min() < -2:
                c.zone(-1.50, -1.5775, (0.34, 0.33, 0.32), 0.5, 0.6)
        elif n == "glider":
            c = cv(base=base, smooth=0.48)
            c.zone(4.265, 9, (0.55, 0.545, 0.52), 0.46)
            c.zone(5.13, 9, (0.30, 0.295, 0.29), 0.5, 0.4)
            c.seam(4.265, 0.05, -1)
            c.seam(3.42)
            c.seam(2.42, 0.07, -1)
            c.seam(1.90, 0.06, 1)
            c.zone(1.764, -9, (0.30, 0.31, 0.315), 0.46)
            for a in (1, 0):
                S = lambda v: side(a, v)
                c.panel(3.05, S(28), 0.42, 0.14, 0.02)
                c.triangle(2.62, S(28), 0.075)
                c.panel(2.16, S(38), 0.22, 0.12, 0.015)
                c.label(2.16, S(38), 0.06, 0.036)
                c.text("NO STEP", 3.70, S(34), 0.032, INK, 0.7)
            for dz, da in ((0, 0), (0.10, 0), (0.20, 0), (0.05, 14), (0.05, -14)):
                c.panel(2.48 + dz, 90 + da, 0.045, 0.045, 0.022, "plate", (0.56, 0.57, 0.565), bolts=False)
            c.panel(3.05, 90, 0.30, 0.10, 0.012)
            for z in (3.6, 3.0, 2.2):
                c.panel(z, 270, 0.36, 0.13, 0.02)
        else:
            c = cv(base=(0.15, 0.155, 0.165), smooth=0.42)
            c.finedge(k=0.7)
            if n == "strake":
                [c.panel(z, 0.215, 0.36, 0.10, 0.01) for z in (3.25, 2.75)]
        return c.finish()

    R = "yj17_missile"
    return m, paint, {"Nose": R + "/YJ20_RV/YJ17_Nose", "Front": R + "/YJ17_Booster_Front", "Rear": R + "/YJ20_Booster/YJ17_Booster_Rear"}


# ---------------------------------------------------------------- YJ-19
def yj19():
    m = Model()
    C = circle

    def oval(z, w, top, bot):
        h = (top - bot) / 2
        return z, [(-w, bot), (-w, top), (w, top), (w, bot)], min(w, h) * 0.999, 7

    pre = (
        (3.802, 0.002, 0.036, 0.032), (3.772, 0.017, 0.051, 0.020), (3.711, 0.044, 0.076, -0.003), (3.604, 0.080, 0.112, -0.030),
        (3.452, 0.119, 0.153, -0.058), (3.277, 0.158, 0.186, -0.081), (3.095, 0.187, 0.212, -0.097), (2.897, 0.211, 0.230, -0.108),
        (2.684, 0.229, 0.244, -0.119), (2.56, 0.236, 0.250, -0.124),
    )  # fmt: skip
    fore = [oval(*q) for q in pre]
    fore += [
        oval(2.44, 0.240, 0.253, -0.112),
        oval(2.30, 0.238, 0.250, -0.080),
        oval(2.15, 0.235, 0.245, -0.055),
        oval(1.95, 0.23, 0.24, -0.044),
        oval(1.70, 0.22, 0.23, -0.044),
    ]
    m.loft("Fore", fore, "fore")

    def lean(z0, z1, y0=-0.222, y1=-0.160):  # the lip of the intake: far back below, forward at the sides
        def f(x, y):
            t = np.clip((y - y0) / (y1 - y0), 0, 1)
            return z0 + (z1 - z0) * (t * t * (3 - 2 * t))

        return f

    front, top = 1.80, 2.47
    skin = lambda z, w, t, b, e: (z, [(-w, b), (-w, t), (w, t), (w, b)], min(w, (t - b) / 2) * 0.999, 14, e)
    shut = lambda z, q: skin(z, *q, lambda x, y: 0 * x + z)
    cowl = [  # first the inside of the duct from its end to the lip, then the skin from the lip to the tail
        shut(1.5995, (0.001, 0.001, -0.001)),
        "hard",
        shut(1.60, (0.228, 0.236, -0.232)),
        "hard",
        skin(2.47, 0.2305, 0.2440, -0.2515, lean(front, top)),
        "hard",
        skin(2.47, 0.2410, 0.2545, -0.2620, lean(front, top)),
        circle(1.66, 0.265, 0, 0, 14),
        circle(0.60, 0.265, 0, 0, 14),
        circle(-0.061, 0.265, 0, 0, 14),
        "hard",
        circle(-0.061, 0.214, 0, 0, 14),
        "hard",
        circle(-0.035, 0.178, 0, 0, 14),
        circle(0.011, 0.147, 0, 0, 14),
        "hard",
        circle(0.0115, 0.001, 0, 0, 14),
    ]
    m.loft("Fore", cowl, "body")
    rear = [
        C(-0.076, 0.002),
        "hard",
        C(-0.076, 0.179),
        C(-0.071, 0.203),
        "hard",
        C(-0.0615, 0.240),
        "hard",
        C(-0.0615, 0.262),
        C(-0.066, 0.265),
        C(-1.9, 0.265),
        C(-3.795, 0.265),
        C(-3.802, 0.262),
    ]
    rear += ["hard", C(-3.802, 0.218), "hard", C(-3.778, 0.183), C(-3.724, 0.160), C(-3.68, 0.135), "hard", C(-3.6795, 0.002)]
    cut(m, "Rear", rear, -1.9, name="rear")
    f = None
    angle = {1: 225, 2: 315, 3: 45, 4: 135}
    for k, a in angle.items():  # folded against the body: hinged at this angle, lying across it
        o = np.radians(a)
        hinge = (0.2435 * np.cos(o), 0.2435 * np.sin(o))
        spans = [(0, 0.494, -0.048, 0.036), (0.030, 0.462, -0.042, 0.034), (0.240, 0.222, 0.004, 0.018), (0.256, 0.200, 0.018, 0.013)]
        f = m.fin(f"Fin{k}", spans, a + 90, at=hinge, name="fin", share=f, le=0.14, te=0.10, cap=2)
    base = (0.485, 0.50, 0.52)
    dark = (0.15, 0.165, 0.185)

    def paint(i, cv):
        n = i.name
        if n == "fore":
            c = cv(base=base, smooth=0.48)
            c.zone(3.12, 9, (0.27, 0.285, 0.305), 0.52)
            c.zone(3.74, 9, (0.36, 0.35, 0.34), 0.5, 0.5)
            c.seam(3.12, 0.06, -1)
            c.seam(2.60, 0.07, 1)
            c.seam(3.62)
            ramp = c.aa(c.P[..., 1] + 0.060 - (c.Z - 2.2) * -0.12) * np.clip((2.58 - c.Z) / 0.05, 0, 1)
            c.put(ramp, (0.20, 0.21, 0.225), 1, 0.5, 0.3)
            for a in (1, 0):
                S = lambda v: side(a, v)
                c.panel(2.86, S(10), 0.20, 0.11, 0.015)
                c.label(2.86, S(10), 0.055, 0.034)
            c.panel(2.86, 90, 0.26, 0.12, 0.015)
            c.panel(2.80, 270, 0.22, 0.13, 0.015)
            c.crossbox(2.80, 270, 0.045)
        elif n == "body":
            c = cv(base=base, smooth=0.48)
            Y = c.P[..., 1]
            c.zone(0.075, -0.062, (0.075, 0.08, 0.09), 0.42)
            c.seam(0.075, 0.07, 1)
            c.seam(1.62, 0.06, -1)
            c.seam(1.02)
            c.seam(0.53, 0.07, 1)
            c.band(1.50, 0.05)
            for a in (1, 0):
                S = lambda v: side(a, v)
                c.text("YJ-19", 1.26, S(8), 0.075)
                c.text("AKJ-19 XF014853512", 0.78, S(12), 0.020, INK, 0.8, cut=False)
                c.triangle(1.86, S(12), 0.06)
                c.text("INTAKE", 2.02, S(12), 0.026, INK, 0.75)
                c.panel(1.26, S(-34), 0.24, 0.13, 0.015)
                c.crossbox(1.26, S(-34), 0.05)
                c.panel(0.78, S(-22), 0.26, 0.13, 0.015)
                c.label(0.78, S(-22), 0.06, 0.036)
                c.panel(0.28, S(0), 0.18, 0.12, 0.015)
                c.long(S(52), 1.60, 0.55, 0.10)
            c.panel(1.22, 90, 0.24, 0.17, 0.02)
            c.text("LIFT", 1.22, 90, 0.034, INK, 0.7, cut=False)
            c.panel(0.72, 90, 0.20, 0.17, 0.02)
            c.panel(2.10, 90, 0.26, 0.14, 0.015)
            c.panel(1.05, 270, 0.40, 0.20, 0.02)
            c.panel(0.72, 270, 0.12, 0.12, 0.05, "plate", (0.42, 0.435, 0.455))
            c.slots(0.30, 270, 0.16, 0.10, 5)
            R = np.hypot(c.P[..., 0], Y)
            c.put(((c.Z < 0.05) & (R < 0.2135)) * 1.0, SOOT, 1, 0.4, 0.4)
            c.put(((c.Z < 0.05) & (R < 0.150)) * 1.0, VOID, 1, 0.25, 0)
            duct = (c.S < 4.02) * 1.0
            c.put(duct, (0.12, 0.125, 0.135), 1, 0.4, 0.2)
            c.put(duct * np.clip((1.85 - c.Z) / 0.2, 0, 1), VOID, 1, 0.2, 0)
        elif n == "rear":
            c = cv(base=base, smooth=0.48)
            R = np.hypot(c.P[..., 0], c.P[..., 1])
            c.zone(-0.05, -0.195, (0.075, 0.08, 0.09), 0.42)
            c.seam(-0.195, 0.07, -1)
            for z, b in ((-1.02, 0.09), (-2.87, 0.07), (-3.60, 0.08)):
                c.seam(z, b, -1)
            c.zone(-2.87, -3.80, (0.38, 0.39, 0.405), 0.46)
            c.band(-0.45, 0.045, BROWN)
            c.band(-2.78, 0.05)
            for a in (1, 0):
                S = lambda v: side(a, v)
                c.panel(-0.76, S(-6), 0.24, 0.13, 0.015)
                c.triangle(-0.76, S(-6), 0.06)
                jacket(c, -1.40, S(-8))
                c.panel(-2.10, S(6), 0.34, 0.16, 0.02)
                c.text("CLEAR", -2.10, S(6), 0.034, INK, 0.7)
                c.panel(-2.50, S(-26), 0.20, 0.12, 0.015)
                c.crossbox(-2.50, S(-26), 0.05)
                c.panel(-3.16, S(8), 0.22, 0.14, 0.015)
                c.arrow(-3.16, S(8), 0.05)
                c.text("NO STEP", -3.42, S(8), 0.024, INK, 0.7)
                c.long(S(56), -1.04, -2.74, 0.12)
            for z in (-1.32, -2.24, -3.24):
                c.panel(z, 90, 0.34, 0.16, 0.02)
                c.panel(z, 270, 0.30, 0.16, 0.02)
            c.text("LIFT", -1.32, 90, 0.034, INK, 0.7, cut=False)
            c.text("LIFT", -2.24, 90, 0.034, INK, 0.7, cut=False)
            c.put(((c.Z > -0.0785) & (R < 0.2395)) * 1.0, (0.30, 0.30, 0.31), 1, 0.5, 0.6)
            c.put(((c.Z < -3.6) & (R < 0.2175)) * 1.0, SOOT, 1, 0.4, 0.4)
            c.put(((c.Z < -3.6) & (R < 0.137)) * 1.0, VOID, 1, 0.25, 0)
        else:
            c = cv(base=dark, smooth=0.44)
            c.finedge(k=0.7)
            c.panel(0.13, 0.13, 0.17, 0.08, 0.008)
        return c.finish()

    R = "yj19_missile/YJ19_Forebody"
    fins = {f"Fin{k}": f"{R}/YJ19_FinRoot_{k}/YJ19_FinHinge_{k}/Mesh" for k in angle}
    return m, paint, {"Fore": R + "/Mesh", "Rear": "yj19_missile/YJ19_Booster/Mesh", **fins}


# ---------------------------------------------------------------- YJ-20 and YJ-20A
def yj20(mark="YJ-20", prefab="yj20_missile"):
    m = Model()
    Y = -0.35
    C = lambda z, r: circle(z, r, Y, 0, 10)
    st = [
        C(1.009, 0.002),
        "hard",
        C(1.009, 0.268),
        C(1.006, 0.273),
        C(0.988, 0.273),
        "hard",
        C(0.986, 0.300),
        C(0.980, 0.3055),
        C(0.64, 0.392),
        C(0.585, 0.400),
        C(-1.0, 0.400),
        C(-3.312, 0.400),
        C(-3.319, 0.396),
    ]
    st += ["hard", C(-3.319, 0.370), "hard", C(-3.193, 0.370), "hard", C(-3.195, 0.02)]
    cut(m, "Booster", st, -1.0, name="body")
    bell = [
        C(-3.19, 0.236),
        C(-3.25, 0.252),
        C(-3.445, 0.303),
        "hard",
        C(-3.445, 0.291),
        "hard",
        C(-3.25, 0.236),
        C(-3.08, 0.150),
        "hard",
        C(-3.0805, 0.002),
    ]
    m.loft("Booster", bell, "bell", plain=True)
    s = None
    for t in (90, -90):
        s = m.loft(
            "Booster",
            [
                box(z, w, q, p, 0.006)
                for z, w, q, p in (
                    (0.738, 0.030, 0.360, 0.30),
                    (0.715, 0.052, 0.380, 0.30),
                    (0.60, 0.0600, 0.4055, 0.33),
                    (-3.06, 0.0600, 0.4058, 0.33),
                    (-3.106, 0.035, 0.4045, 0.33),
                )
            ],
            "duct",
            share=s,
            move=turned(t, Y),
            plain=True,
        )
    rv = [
        C(z, r)
        for z, r in (
            (4.977, 0.003),
            (4.965, 0.011),
            (4.928, 0.0255),
            (4.776, 0.081),
            (4.60, 0.147),
            (4.460, 0.200),
            (4.435, 0.2055),
            (4.075, 0.215),
            (3.091, 0.244),
            (1.618, 0.287),
            (1.02, 0.3045),
            (0.992, 0.302),
        )
    ]
    rv += [
        "hard",
        C(0.990, 0.280),
        "hard",
        C(1.038, 0.280),
        "hard",
        C(1.040, 0.120),
        "hard",
        C(1.03, 0.115),
        C(0.954, 0.186),
        "hard",
        C(0.954, 0.166),
        "hard",
        C(1.03, 0.10),
        "hard",
        C(1.0305, 0.001),
    ]
    cut(m, "Head", rv, 3.091, name="head")
    f = None
    for a in CROSS:
        f = m.fin(
            "Head",
            [(0.275, 1.625, 1.014, 0.036), (0.53, 1.180, 1.014, 0.020), (0.554, 1.130, 1.016, 0.012)],
            a,
            at=(0, Y),
            name="fin",
            share=f,
            le=0.14,
            te=0.08,
            cap=2,
        )
    base = (0.46, 0.48, 0.475)
    earth = (0.255, 0.25, 0.235)

    def paint(i, cv):
        n = i.name
        if n == "body":
            c = cv(base=base, smooth=0.47)
            R = np.hypot(c.P[..., 0], c.P[..., 1] - Y)
            c.zone(0.16, 0.99, earth, 0.45)
            c.zone(-2.60, -3.33, earth, 0.45)
            for z, b in ((0.60, 0.09), (0.16, 0.09), (-0.44, 0.09), (-1.55, 0.12), (-2.60, 0.09), (-2.98, 0)):
                c.seam(z, b, -1 if z < -2 or z == 0.6 else 1)
            c.seam(0.945, 0.06, -1)
            c.band(0.045, 0.07)
            c.band(-2.50, 0.055, BROWN)
            for a in (45, 135, 225, 315):
                c.panel(-0.02 - 0.17, a, 0.12, 0.12, 0.06, "plate", (0.44, 0.12, 0.095), bolts=False)
                c.panel(-2.36, a, 0.12, 0.12, 0.06, "plate", (0.44, 0.12, 0.095), bolts=False)
                c.panel(-1.95, a, 0.58, 0.05, 0.025, "sunk")
                c.panel(0.76, a, 0.14, 0.12, 0.012, "sunk")
                c.long(a + 24, -0.46, -2.44, 0.10)
                c.long(a - 24, -0.46, -2.44, 0.10)
            for a in (1, 0):
                S = lambda v: side(a, v)
                c.text(mark, -0.90, S(33), 0.105)
                c.triangle(-1.32, S(33), 0.09)
                c.lines(["USE DESIGNATED", "JACK POINTS ONLY"], -0.72, S(-36), 0.028)
                c.panel(-0.72, S(-36), 0.52, 0.12, 0.01, "line")
                c.label(-0.30, S(18), 0.08, 0.05)
                c.panel(-2.80, S(34), 0.22, 0.20, 0.02)
                c.crossbox(-2.80, S(34), 0.07, (0.62, 0.62, 0.60))
                c.panel(0.38, S(34), 0.26, 0.20, 0.02)
                c.text("CLEAR", 0.38, S(34), 0.04, (0.62, 0.62, 0.60), 0.75)
            for z in (0.36, -0.75, -1.30, -2.20, -2.79):
                c.panel(z, 90, 0.30, 0.20, 0.02)
                c.panel(z, 270, 0.30, 0.20, 0.02)
            c.text("LIFT", -0.75, 90, 0.05, INK, 0.7, cut=False)
            c.text("LIFT", -2.20, 90, 0.05, INK, 0.7, cut=False)
            for a in range(0, 360, 30):
                c.long(a + 15, -3.0, -3.30, 0)
            c.put(((c.Z > 0.9) & (R < 0.2735)) * 1.0, (0.33, 0.33, 0.335), 1, 0.5, 0.6)
            c.put(((c.Z < -3.15) & (R < 0.3695)) * 1.0, SOOT, 1, 0.4, 0.5)
        elif n == "bell":
            c = cv(base=(0.23, 0.20, 0.18), smooth=0.5)
            c.me[:] = 0.75
            c.seam(-3.40)
            c.seam(-3.30)
            c.void(3.98)
        elif n == "duct":
            c = cv(base=(0.235, 0.23, 0.215), smooth=0.45)
            for z in np.arange(0.5, -3.05, -0.5):
                c.seam(z)
            for z in np.arange(0.55, -3.05, -0.25):
                for x in (-0.045, 0.045):
                    c.dot((slice(None), slice(None)), c.Z - z, np.hypot(c.P[..., 0] - x, c.P[..., 1] - 0.4057), 0.006)
        elif n == "head":
            c = cv(base=base, smooth=0.48)
            R = np.hypot(c.P[..., 0], c.P[..., 1] - Y)
            c.zone(4.447, 9, (0.56, 0.555, 0.53), 0.47)
            c.zone(4.90, 9, (0.33, 0.325, 0.32), 0.5, 0.4)
            c.zone(4.355, 4.447, (0.34, 0.345, 0.36), 0.52, 0.4)
            for z, b in ((4.355, 0.05), (4.0, 0), (3.40, 0.07), (2.98, 0.07), (2.85, 0), (1.70, 0.08), (1.02, 0.07)):
                c.seam(z, b, 1 if z in (1.02, 2.98) else -1)
            c.band(3.92, 0.055)
            for a in (1, 0):
                S = lambda v: side(a, v)
                c.text(mark, 2.40, S(4), 0.075)
                c.panel(3.68, S(0), 0.26, 0.13, 0.015)
                c.label(3.68, S(0), 0.07, 0.042)
                c.triangle(3.19, S(0), 0.08)
                c.panel(1.36, S(0), 0.44, 0.24, 0.02)
                c.text("NO STEP", 1.36, S(0), 0.032, INK, 0.7)
                c.panel(1.95, S(-22), 0.26, 0.12, 0.015)
                c.crossbox(1.95, S(-22), 0.05)
                c.long(S(42), 2.83, 1.72, 0.09)
                c.long(S(-42), 2.83, 1.72, 0.09)
            for z in (3.68, 2.35, 1.95, 1.36):
                c.panel(z, 90, 0.24, 0.15, 0.015)
                c.panel(z, 270, 0.24, 0.15, 0.015)
            back = (c.Z < 1.05) & (R < 0.2795)
            c.put(back * 1.0, SOOT, 1, 0.4, 0.5)
            c.put((back & (R < 0.165)) * 1.0, VOID, 1, 0.25, 0)
        else:
            c = cv(base=(0.24, 0.25, 0.255), smooth=0.45)
            c.finedge(k=0.7)
            c.panel(1.16, 0.42, 0.16, 0.12, 0.012)
            [c.dot((slice(None), slice(None)), c.Z - z, c.A - 0.31, 0.006) for z in np.arange(1.06, 1.55, 0.06)]
        return c.finish()

    return m, paint, {"Booster": prefab + "/YJ20_Booster", "Head": prefab + "/YJ20_RV"}


def yj20a():
    return yj20("YJ-20A", "yj20a_missile")


# ---------------------------------------------------------------- PL-16
def pl16():
    m = Model()
    C = circle
    nose = (
        (2.150, 0.003), (2.140, 0.014), (2.099, 0.035), (2.032, 0.058), (1.957, 0.077), (1.875, 0.091), (1.785, 0.103), (1.688, 0.110),
        (1.581, 0.114), (1.488, 0.115), (0.0, 0.115), (-2.050, 0.115),
    )  # fmt: skip
    st = [C(z, r) for z, r in nose]
    st += [
        "hard",
        C(-2.061, 0.114),
        C(-2.145, 0.080),
        C(-2.150, 0.077),
        "hard",
        C(-2.150, 0.066),
        "hard",
        C(-2.045, 0.050),
        "hard",
        C(-2.0455, 0.001),
    ]
    cut(m, "Body", st, 0.0)
    m.loft(
        "Body",
        [
            box(0.925, 0.016, 0.1155, 0.100, 0.002),
            box(0.860, 0.0195, 0.1335, 0.100, 0.004),
            box(-1.960, 0.0195, 0.1335, 0.100, 0.004),
            box(-2.004, 0.016, 0.1155, 0.100, 0.002),
        ],
        "keel",
        move=turned(180),
        plain=True,
    )
    bump(m, "Body", 0, 0.115, 1.366, 1.298, 0.015, 0.003, "lug", nose=0.004)
    a = None
    for z, w, h in ((0.905, 0.012, 0.0195), (0.016, 0.022, 0.0150), (-1.853, 0.022, 0.0150)):
        a = bump(m, "Body", 0, 0.1148, z + 0.019, z - 0.019, w, h, "lug", nose=0.007)
    f = g = None
    for q in CROSS:
        f = m.fin(
            "Body",
            [(0.112, -1.806, -2.030, 0.015), (0.238, -1.920, -2.030, 0.008), (0.249, -1.934, -2.028, 0.005)],
            q,
            name="fin",
            share=f,
            le=0.15,
            te=0.10,
            cap=2,
        )
        g = bump(m, "Body", q - 90, 0.1145, -1.898, -1.950, 0.017, 0.012, "lug", g, nose=0.012, round_=0.8)
    base = (0.50, 0.51, 0.525)

    def paint(i, cv):
        n = i.name
        if n == "body":
            c = cv(base=base, smooth=0.48)
            c.zone(1.581, 9, (0.27, 0.28, 0.285), 0.55)
            c.zone(2.11, 9, (0.42, 0.41, 0.39), 0.5, 0.3)
            c.zone(1.550, 1.581, (0.30, 0.32, 0.35), 0.55, 0.5)
            for z, b in ((1.550, 0.05), (0.93, 0.05), (0.38, 0), (0.09, 0.05), (-0.92, 0.05), (-1.82, 0.05)):
                c.seam(z, b, -1)
            c.band(1.34, 0.04)
            c.band(0.32, 0.035, BROWN)
            c.zone(-1.82, -2.06, (0.40, 0.41, 0.425), 0.46)
            for a in CROSS:  # where the folded wings lie
                c.panel(-0.19, a, 0.50, 0.030, 0.008, "cut", (0.36, 0.37, 0.385), bolts=False)
                c.panel(-0.19, a, 0.46, 0.012, 0.004, "sunk")
            for a in (1, 0):
                S = lambda v: side(a, v)
                c.text("PL-16", 1.14, S(8), 0.040)
                c.text("P160405191118", 0.735, S(8), 0.017, INK, 0.8, cut=False)
                c.panel(0.49, S(-4), 0.13, 0.07, 0.008)
                c.label(0.49, S(-4), 0.045, 0.026)
                c.triangle(0.22, S(0), 0.042)
                c.crossbox(-0.19, S(0), 0.032)
                c.panel(-0.62, S(6), 0.16, 0.062, 0.008)
                c.arrow(-0.62, S(6), 0.03)
                c.lines(["NO STEP", "NO LIFT"], -1.15, S(0), 0.014)
                c.panel(-1.15, S(0), 0.16, 0.06, 0.005, "line")
                c.crossbox(-1.55, S(0), 0.032)
                c.panel(-1.69, S(0), 0.09, 0.06, 0.008)
            for z in (0.62, 0.20, -0.62, -1.40):
                c.panel(z, 90, 0.15, 0.055, 0.008)
            c.text("LIFT", -0.40, 90, 0.018, INK, 0.7, cut=False)
            c.zone(-2.055, -9, STEEL, 0.5, 0.75)
            tube(c, -2.0, 0.0655)
        elif n == "keel":
            c = cv(base=(0.40, 0.41, 0.425), smooth=0.47)
            for z in np.arange(0.5, -1.9, -0.5):
                c.seam(z)
            for z in np.arange(0.80, -1.9, -0.10):
                c.dot((slice(None), slice(None)), c.Z - z, np.hypot(c.P[..., 0], c.P[..., 1] - 0.1335), 0.004)
        elif n == "fin":
            c = cv(base=(0.27, 0.28, 0.295), smooth=0.45)
            c.finedge(k=0.7)
        else:
            c = cv(base=(0.30, 0.305, 0.315), smooth=0.5)
            c.wear += 0.3
        return c.finish()

    return m, paint, {"Body": "pl16_missile/PL16_Visual"}


# ---------------------------------------------------------------- CM-401
def cm401():
    m = Model()
    C = lambda z, r: circle(z, r, 0, 0, 10)
    nose = (
        (3.500, 0.002), (3.479, 0.015), (3.437, 0.039), (3.374, 0.067), (3.269, 0.107), (3.136, 0.150), (2.982, 0.192), (2.828, 0.223),
        (2.667, 0.243), (2.555, 0.252), (2.009, 0.292), (1.218, 0.352), (0.690, 0.391), (0.595, 0.395), (0.0, 0.395), (-3.300, 0.395), (-3.425, 0.386),
    )  # fmt: skip
    st = [C(z, r) for z, r in nose]
    st += [
        "hard",
        C(-3.430, 0.383),
        "hard",
        C(-3.430, 0.300),
        "hard",
        C(-3.364, 0.256),
        C(-3.300, 0.211),
        C(-3.281, 0.153),
        "hard",
        C(-3.2805, 0.002),
    ]
    cut(m, "Body", st, 0.0)
    s = None
    for t in (90, -90):
        s = m.loft(
            "Body",
            [
                box(0.548, 0.040, 0.395, 0.34, 0.004),
                box(0.505, 0.0705, 0.4175, 0.34, 0.008),
                box(-3.277, 0.0705, 0.4175, 0.34, 0.008),
                box(-3.320, 0.040, 0.395, 0.34, 0.004),
            ],
            "duct",
            share=s,
            move=turned(t),
            plain=True,
        )
    a = None
    for x, z in ((0.0, 0.153), (-0.082, -2.471), (0.082, -2.520)):
        a = m.loft(
            "Body",
            [
                box(z + 0.030, 0.014, 0.434, 0.37, 0.004, x),
                box(z + 0.020, 0.0165, 0.4435, 0.37, 0.005, x),
                box(z - 0.020, 0.0165, 0.4435, 0.37, 0.005, x),
                box(z - 0.030, 0.014, 0.434, 0.37, 0.004, x),
            ],
            "lug",
            plain=True,
        )
    f = v = None
    for q in CROSS:
        f = m.fin(
            "Body",
            [(0.372, -2.700, -3.418, 0.050), (0.740, -3.218, -3.468, 0.026), (0.786, -3.300, -3.486, 0.014)],
            q,
            name="fin",
            share=f,
            le=0.12,
            te=0.08,
            cap=2,
        )
        v = m.fin("Body", [(0.306, -3.395, -3.500, 0.022), (0.374, -3.395, -3.500, 0.022)], q, name="vane", share=v, le=0.2, te=0.2, cap=2)
    base = (0.47, 0.485, 0.495)

    def paint(i, cv):
        n = i.name
        if n == "body":
            c = cv(base=base, smooth=0.47)
            c.zone(2.555, 9, (0.225, 0.24, 0.24), 0.54)
            c.zone(3.40, 9, (0.42, 0.41, 0.39), 0.5, 0.3)
            for z, b in ((2.555, 0.06), (1.58, 0.09), (0.66, 0.09), (-0.78, 0.10), (-2.20, 0.10), (-3.33, 0.08)):
                c.seam(z, b, -1)
            c.band(0.74, 0.07, (0.60, 0.26, 0.09))
            c.band(-0.68, 0.045, (0.60, 0.26, 0.09))
            c.band(-2.29, 0.09, (0.085, 0.09, 0.105))
            c.zone(-2.335, -3.42, (0.37, 0.38, 0.39), 0.46)
            for a in (1, 0):
                S = lambda v: side(a, v)
                c.text("CM-401", 2.06, S(6), 0.105)
                c.triangle(1.36, S(0), 0.10)
                c.panel(1.02, S(-20), 0.30, 0.18, 0.02)
                c.label(1.02, S(-20), 0.09, 0.055)
                c.panel(2.30, S(-30), 0.26, 0.14, 0.02)
                c.panel(-0.24, S(33), 0.62, 0.22, 0.03)
                c.panel(-0.24, S(-33), 0.62, 0.22, 0.03)
                c.crossbox(-0.24, S(-33), 0.075)
                c.text("CLEAR", -0.24, S(33), 0.045, INK, 0.7)
                c.panel(-1.42, S(33), 1.05, 0.24, 0.03)
                c.panel(-1.42, S(-33), 1.05, 0.24, 0.03)
                c.text("CM401-A / 07", -1.30, S(33), 0.036, INK, 0.75, cut=False)
                c.lines(["USE DESIGNATED", "JACK POINTS ONLY"], -1.42, S(-33), 0.030)
                c.triangle(-2.05, S(33), 0.08)
                c.panel(-2.55, S(24), 0.20, 0.14, 0.015)
                c.arrow(-2.55, S(24), 0.06)
            for z, w in ((0.15, 0.32), (-2.50, 0.30), (-2.86, 0.24)):
                c.panel(z, 90, w, 0.26, 0.02)
            for z in (1.45, -0.35, -1.10, -1.75):
                c.panel(z, 90, 0.36, 0.18, 0.02)
            for z in (1.45, 0.15, -1.10, -2.60):
                c.panel(z, 270, 0.46, 0.24, 0.03)
            c.text("LIFT", -0.35, 90, 0.05, INK, 0.7, cut=False)
            c.text("LIFT", -1.75, 90, 0.05, INK, 0.7, cut=False)
            c.zone(-3.426, -9, STEEL, 0.5, 0.7)
            R = np.hypot(c.P[..., 0], c.P[..., 1])
            c.put(((c.Z < -3.2) & (R < 0.299)) * 1.0, SOOT, 1, 0.4, 0.5)
            c.put(((c.Z < -3.2) & (R < 0.16)) * 1.0, VOID, 1, 0.25, 0)
        elif n == "duct":
            c = cv(base=(0.41, 0.425, 0.435), smooth=0.46)
            c.band(-0.68, 0.045, (0.60, 0.26, 0.09))
            c.band(-2.29, 0.09, (0.085, 0.09, 0.105))
            for z in (-0.20, -1.15, -1.75, -2.80):
                c.seam(z)
            for z in np.arange(0.42, -3.25, -0.18):
                for x in (-0.055, 0.055):
                    c.dot((slice(None), slice(None)), c.Z - z, np.hypot(c.P[..., 0] - x, c.P[..., 1] - 0.4175), 0.006)
        elif n in ("fin", "vane"):
            c = cv(base=(0.26, 0.27, 0.28) if n == "fin" else (0.30, 0.29, 0.28), smooth=0.45)
            c.finedge(k=0.7)
            if n == "fin":
                c.panel(-3.27, 0.53, 0.20, 0.16, 0.015)
                [c.dot((slice(None), slice(None)), c.Z - z, c.A - 0.425, 0.006) for z in np.arange(-3.36, -2.85, 0.07)]
        else:
            c = cv(base=(0.30, 0.29, 0.26), smooth=0.5)
            c.wear += 0.3
        return c.finish()

    return m, paint, {"Body": "cm401_missile/Visual/CM401"}


ALL = dict(
    cm102=cm102, yj17_missile=yj17, yj19_missile=yj19, yj20_missile=yj20, yj20a_missile=yj20a, pl16_missile=pl16, cm401_missile=cm401
)
