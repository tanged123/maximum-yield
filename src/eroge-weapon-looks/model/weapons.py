"""The first eight weapons: shapes measured to the pack's own sizes, painted in the game's own style."""

import numpy as np
from forge import *  # noqa: F403 - the names of one small painting language


def ring(r0, z, r1, zin, y=0.0, x=0.0, k=6):
    """Rear of a tube: the rim, the inside, the end wall"""
    return [
        "hard",
        circle(z, r1, y, x, k),
        "hard",
        circle(zin, r1 * 0.93, y, x, k),
        "hard",
        circle(zin - 0.0005 if z > zin else zin + 0.0005, 0.002, y, x, k),
    ]


def hump(m, part, x, y, z0, z1, w, h, name, share=None, nose=0.25, r=0.4, turn=0.0, drop=0.03):
    """A small fairing that sits on the skin at height y; 'turn' swings it about the long axis"""
    L = z0 - z1
    a = np.radians(turn)
    M = np.eye(4)
    M[:2, :2] = [[np.cos(a), -np.sin(a)], [np.sin(a), np.cos(a)]]
    e = nose * L
    st = [
        box(z0, w * 0.35, y + 0.002, y - drop, w * 0.1, x),
        box(z0 - e * 0.45, w * 0.8, y + h * 0.6, y - drop, w * r * 0.8, x),
        box(z0 - e, w, y + h, y - drop, w * r, x),
        box(z1 + e, w, y + h, y - drop, w * r, x),
        box(z1 + e * 0.45, w * 0.8, y + h * 0.6, y - drop, w * r * 0.8, x),
        box(z1, w * 0.35, y + 0.002, y - drop, w * 0.1, x),
    ]
    return m.loft(part, st, name, share=share, move=M, plain=True)


def tilt(m, part, f):
    p = m.parts[part][-1]
    v = p["v"]
    e = 1e-3
    s = (f(v[:, 0], v[:, 2] + e) - f(v[:, 0], v[:, 2] - e)) / (2 * e)
    v[:, 1] += f(v[:, 0], v[:, 2])
    n = p["n"]
    n[:, 2] -= s * n[:, 1]
    n /= np.linalg.norm(n, axis=1, keepdims=True)


def nozzle(c, z, col=STEEL):
    """bare, sooty metal behind z, black inside"""
    c.zone(z, -99, col, 0.42, 0.75)


def inside(c, r, z, col=(0.035, 0.035, 0.04)):
    """everything nearer the axis than r behind z is the dark inside of a tube"""
    R = np.hypot(c.P[..., 0], c.P[..., 1])
    return R, z


def jack(c, z, a, size=0.017, col=INK):
    c.lines(["USE DESIGNATED", "JACK POINTS ONLY"], z, a, size, col, 0.65)


# ---------------------------------------------------------------- AGM-158
def agm158():
    m = Model()

    def s(z, bw, bot, cw, cy, tw, top, rb, rc, rt):
        return z, [(-bw, bot), (-cw, cy), (-tw, top), (tw, top), (cw, cy), (bw, bot)], [rb, rc, rt, rt, rc, rb], 3

    B = [
        s(1.905, 0.002, -0.003, 0.004, 0, 0.002, 0.003, 0.001, 0.001, 0.001),
        s(1.78, 0.040, -0.058, 0.080, -0.012, 0.036, 0.032, 0.008, 0.003, 0.02),
        s(1.60, 0.095, -0.150, 0.178, -0.040, 0.085, 0.088, 0.02, 0.006, 0.06),
        s(1.42, 0.150, -0.215, 0.248, -0.080, 0.132, 0.150, 0.03, 0.010, 0.10),
        s(1.22, 0.198, -0.247, 0.278, -0.120, 0.172, 0.208, 0.035, 0.02, 0.13),
        s(1.02, 0.225, -0.258, 0.290, -0.150, 0.195, 0.240, 0.035, 0.03, 0.15),
        s(0.86, 0.232, -0.258, 0.290, -0.160, 0.205, 0.252, 0.035, 0.04, 0.16),
    ]
    full = lambda z: s(z, 0.232, -0.258, 0.290, -0.160, 0.205, 0.252, 0.035, 0.04, 0.16)
    up = lambda z: s(z, 0.285, -0.2055, 0.290, -0.160, 0.205, 0.252, 0.006, 0.03, 0.16)
    B += [
        full(0.50),
        "hard",
        up(0.47),
        up(-1.20),
        s(-1.45, 0.280, -0.2055, 0.287, -0.158, 0.190, 0.246, 0.006, 0.03, 0.15),
        s(-1.70, 0.262, -0.196, 0.280, -0.150, 0.140, 0.218, 0.006, 0.02, 0.11),
        s(-1.90, 0.225, -0.168, 0.275, -0.135, 0.078, 0.150, 0.006, 0.012, 0.06),
        s(-2.05, 0.170, -0.138, 0.235, -0.118, 0.050, 0.070, 0.006, 0.008, 0.035),
        s(-2.15, 0.120, -0.118, 0.180, -0.105, 0.035, 0.025, 0.006, 0.006, 0.02),
        "hard",
        s(-2.1505, 0.002, -0.05, 0.004, -0.045, 0.002, -0.04, 0.001, 0.001, 0.001),
    ]
    m.loft("Body", B, "body")
    m.loft(
        "Body",
        [
            circle(-1.86, 0.058, -0.028, 0, 4),
            circle(-2.00, 0.066, -0.028, 0, 4),
            circle(-2.200, 0.062, -0.028, 0, 4),
            "hard",
            circle(-2.200, 0.051, -0.028, 0, 4),
            "hard",
            circle(-2.03, 0.048, -0.028, 0, 4),
            "hard",
            circle(-2.0305, 0.002, -0.028, 0, 4),
        ],
        "tube",
        plain=True,
    )
    m.fin(
        "Body", [(0.04, -1.56, -2.13, 0.030), (0.150, -1.62, -2.13, 0.030), (0.236, -1.68, -2.105, 0.026)], 90, at=(-0.004, 0), name="pylon"
    )  # the post the tail folds on
    w = m.fin(
        "WingL",
        [
            (0, 0.30, -1.780, 0.026),
            (0.05, 0.40, -1.755, 0.034),
            (0.12, 0.452, -1.72, 0.034),
            (0.215, 0.452, -1.67, 0.034),
            (0.289, 0.36, -1.60, 0.026),
        ],
        180,
        at=(-0.001, -0.231),
        name="wing",
        le=0.012,
        te=0.03,
        cap=2,
    )
    m.fin(
        "WingR",
        [
            (0, 0.30, -1.780, 0.026),
            (0.05, 0.40, -1.755, 0.034),
            (0.12, 0.452, -1.72, 0.034),
            (0.215, 0.452, -1.67, 0.034),
            (0.289, 0.36, -1.60, 0.026),
        ],
        0,
        at=(0.001, -0.231),
        share=w,
        le=0.012,
        te=0.03,
        cap=2,
    )
    h = None
    for x in (-0.163, 0.163):
        h = m.loft("Body", [], "") if 0 else h
    m.fin(
        "Tail",
        [(0.0, -1.672, -2.10, 0.022), (0.315, -1.80, -2.215, 0.017), (0.425, -2.08, -2.285, 0.010)],
        180,
        at=(-0.016, 0),
        name="tail",
        le=0.10,
        te=0.12,
        cap=2,
    )
    tilt(m, "Tail", lambda x, z: 0.262 + 0.170 * (z + 1.68))
    for z in (0.26, -0.44):  # hooks to hang it on
        g = m.loft(
            "Body",
            [
                box(z + 0.055, 0.030, 0.254, 0.236, 0.008),
                box(z + 0.038, 0.034, 0.262, 0.236, 0.01),
                box(z - 0.038, 0.034, 0.262, 0.236, 0.01),
                box(z - 0.055, 0.030, 0.254, 0.236, 0.008),
            ],
            "lug",
            share=None if z > 0 else g,
            plain=True,
        )

    def paint(i, cv):
        n = i.name
        top = (0.425, 0.445, 0.465)
        low = (0.30, 0.315, 0.335)
        if n == "body":
            c = cv(base=top, smooth=0.50)
            lowm = c.aa((c.P[..., 1] - np.interp(c.Z, [-2.2, -1.5, 0.4, 1.0, 1.6, 1.905], [-0.10, -0.135, -0.135, -0.115, -0.028, 0.0])))
            c.put(lowm, low)
            c.zone(1.80, 9, (0.33, 0.34, 0.355), 0.42)
            c.panel(1.555, 270, 0.23, 0.15, 0.03, "cut", (0.06, 0.055, 0.075), bolts=False)
            c.put(
                c.aa(c.rbox(*c.at(1.555, 270, 0.27, 0.19)[1:], 0.185, 0.105, 0.02)),
                (0.13, 0.10, 0.20),
                0.9,
                0.88,
                at=c.at(1.555, 270, 0.27, 0.19)[0],
            )
            c.band(0.93, 0.055)
            c.seam(0.965, 0.10, 1)
            c.seam(0.895, 0.10, -1)
            c.band(-0.98, 0.05, (0.16, 0.165, 0.175))
            c.seam(-1.01, 0.10, -1)
            c.seam(1.40)
            c.seam(-1.56, 0.09)
            c.seam(0.42, 0.10, -1)
            for a in (170, 10):
                c.text("AGM-158", 1.17, a - 6 if a > 90 else a + 6, 0.040, INK)
                c.text("CLEAR", -0.80, a, 0.026, WHITE, 0.75)
                c.panel(-0.80, a, 0.19, 0.12, 0.01, "dash")
                c.panel(0.73, a, 0.13, 0.13, 0.02)
                c.label(0.73, a, 0.055, 0.035)
                c.crossbox(0.55, a, 0.045)
                jack(c, -0.23, a)
                c.panel(-0.23, a, 0.33, 0.082, 0.006, "line")
                c.panel(0.22, a, 0.36, 0.16, 0.015)
                c.text("LIFT", 0.22, a, 0.022, INK, 0.7, cut=False)
                c.arrow(0.32, a, 0.04)
                c.panel(-0.60, a, 0.11, 0.16, 0.015)
                c.slots(-0.60, a, 0.08, 0.10, 4)
                c.panel(-1.27, a, 0.24, 0.17, 0.02)
                c.label(-1.33, a, 0.05, 0.03)
                c.triangle(-1.21, a, 0.05)
                c.panel(-1.70, a, 0.13, 0.10, 0.012)
            for x, a in ((0.62, 90), (-0.08, 90), (-0.68, 90)):
                c.panel(x, a, 0.26, 0.16, 0.015)
            for z in (0.26, -0.44):
                c.panel(z, 90, 0.17, 0.12, 0.012)
                c.stripes(z + 0.10, 90, 0.025, 0.10, 5)
            c.panel(-0.90, 90, 0.06, 0.06, 0.03, "plate")
            c.long(118, 0.86, -1.45)
            c.long(62, 0.86, -1.45)
            c.panel(0.70, 270, 0.25, 0.28, 0.02)
            c.crossbox(0.70, 270, 0.05)
            c.zone(-1.75, -9, (0.25, 0.26, 0.275), 0.42, only=0.75)
            for z in (0.25, -0.5, -1.2):
                c.panel(z, 270, 0.4, 0.3, 0.02)
        elif n == "wing":
            c = cv(base=(0.34, 0.355, 0.375), smooth=0.46)
            c.finedge(k=0.8)
            [c.panel(z, 0.150, 0.52, 0.17, 0.012, "cut", bolts=z > 0.1) for z in (-0.02, -0.58, -1.14)]
            c.panel(0.29, 0.163, 0.13, 0.13, 0.065, "plate")
            c.bolt(np.hypot(c.Z - 0.29, c.A - 0.163), 1, 0.02)
            c.text("NO STEP", -0.58, 0.150, 0.024, INK, 0.6)
            c.panel(-1.45, 0.19, 0.30, 0.03, 0.004, "line")
        elif n == "tail":
            c = cv(base=(0.36, 0.375, 0.395), smooth=0.46)
            c.finedge()
            c.panel(-1.80, 0.035, 0.15, 0.035, 0.004, "plate", (0.16, 0.165, 0.175))
            c.panel(-2.02, 0.035, 0.12, 0.035, 0.004, "plate", (0.16, 0.165, 0.175))
            [c.dot((slice(None), slice(None)), c.Z - z, c.A - 0.035, 0.006) for z in (-1.75, -1.85, -1.98, -2.06)]
            c.panel(-2.03, 0.19, 0.22, 0.14, 0.01)
        elif n == "pylon":
            c = cv(base=(0.36, 0.375, 0.395))
            c.finedge()
            c.panel(-1.86, 0.19, 0.30, 0.05, 0.008)
        elif n == "tube":
            c = cv(base=STEEL, smooth=0.55)
            c.me[:] = 0.8
            R = np.hypot(c.P[..., 0], c.P[..., 1] + 0.028)
            c.zone(-1.8, -2.06, (0.30, 0.30, 0.31), 0.45, 0.5)
            c.put((R < 0.0515) * 1.0, (0.035, 0.035, 0.04), 1, 0.2, 0.1)
            c.seam(-2.09)
        else:
            c = cv(base=(0.20, 0.205, 0.215), smooth=0.5)
            c.wear += 0.35
        return c.finish()

    return (
        m,
        paint,
        {"Body": "agm158/Body", "WingL": "agm158/WingL/Port", "WingR": "agm158/WingR/Starboard", "Tail": "agm158/TailAxis/Fin/Tail"},
    )


# ---------------------------------------------------------------- RBS-15
def rbs15():
    m = Model()
    C = lambda z, r: circle(z, r)
    R = "rbs15/RBS-15/RBS-15_Root/RBS15_Visual/RBS15"
    m.loft(
        "Body",
        [
            C(2.175, 0.003),
            C(2.165, 0.030),
            C(2.13, 0.064),
            C(2.05, 0.104),
            C(1.92, 0.141),
            C(1.70, 0.178),
            C(1.48, 0.203),
            C(1.20, 0.221),
            C(0.90, 0.235),
            C(0.55, 0.245),
            C(0.30, 0.25),
            C(-1.80, 0.25),
            C(-1.86, 0.247),
            C(-2.00, 0.216),
            C(-2.130, 0.178),
            "hard",
            C(-2.130, 0.128),
            "hard",
            C(-2.05, 0.118),
            "hard",
            C(-2.0505, 0.095),
            "hard",
            C(-2.145, 0.108),
            "hard",
            C(-2.145, 0.098),
            "hard",
            C(-1.98, 0.088),
            "hard",
            C(-1.9805, 0.002),
        ],
        "body",
    )
    sh = np.eye(4)
    sh[2, 1] = -0.12
    sh[2, 3] = -0.045
    b = lambda z, w, bot, r=0.05, top=-0.19: box(z, w, top, bot, [r, 0.03, 0.03, r], 0, 3)
    m.loft(
        "Body",
        [
            box(-0.62, 0.098, -0.285, -0.408, 0.035, 0, 3),
            box(-0.41, 0.112, -0.262, -0.416, 0.040, 0, 3),
            "hard",
            box(-0.405, 0.121, -0.253, -0.424, 0.046, 0, 3),
            "hard",
            box(-0.43, 0.124, -0.235, -0.424, 0.05, 0, 3),
            b(-0.62, 0.124, -0.424),
            b(-0.85, 0.118, -0.408),
            b(-1.05, 0.098, -0.375, 0.045),
            b(-1.25, 0.066, -0.315, 0.035),
            b(-1.42, 0.040, -0.252, 0.02),
            b(-1.50, 0.03, -0.235, 0.015),
        ],
        "pod",
        move=sh,
        plain=False,
    )
    m.loft(
        "Body",
        [box(-0.62, 0.098, -0.285, -0.408, 0.035, 0, 3), "hard", box(-0.6205, 0.001, -0.345, -0.347, 0.0005, 0, 3)],
        "dark",
        move=sh,
        plain=True,
    )
    a = None
    for x in (-0.098, 0.098):
        for z0, z1 in ((0.41, -0.05), (-1.06, -1.52)):
            a = hump(m, "Body", x, 0.226, z0, z1, 0.024, 0.074, "hook", a, 0.22)
    a = None
    for t in (-71, -109, 71, 109):
        a = hump(m, "Body", 0, 0.248, -1.54, -1.83, 0.015, 0.036, "rib", a, 0.2, turn=t)
    w = c = e = f = None
    for i, t in enumerate((135, 45, 225, 315)):
        e = m.fin(
            "Body", [(0.236, -0.850, -1.662, 0.034), (0.404, -1.090, -1.665, 0.026)], t, name="root", share=e, le=0.10, te=0.10, cap=1
        )
        w = m.fin(
            f"Wing_{i+1}",
            [(0.4045, -1.0905, -1.665, 0.0255), (0.700, -1.512, -1.668, 0.012), (0.713, -1.545, -1.668, 0.008)],
            t,
            name="wing",
            share=w,
            le=0.10,
            te=0.12,
            cap=2,
        )
    for i, t in enumerate((90, 180, 270, 0)):
        f = m.fin("Body", [(0.215, 1.345, 0.985, 0.022), (0.2465, 1.284, 0.985, 0.019)], t, name="stub", share=f, le=0.10)
        c = m.fin(
            f"Wing_{i+5}", [(0.247, 1.283, 0.985, 0.0185), (0.371, 1.020, 0.985, 0.008)], t, name="canard", share=c, le=0.10, te=0.12, cap=2
        )
    m.fin("Body", [(0.20, -1.85, -2.14, 0.012), (0.250, -1.90, -2.150, 0.012), (0.262, -2.12, -2.175, 0.012)], 90, name="aft", le=0.2)
    base = (0.40, 0.415, 0.435)
    dark = (0.215, 0.225, 0.24)

    def paint(i, cv):
        n = i.name
        if n == "body":
            c = cv(base=base, smooth=0.48)
            R = np.hypot(c.P[..., 0], c.P[..., 1])
            c.zone(1.48, 9, (0.20, 0.205, 0.215), 0.55)
            c.seam(1.48, 0.09, -1)
            c.seam(2.05, only=1)
            c.zone(2.10, 9, (0.44, 0.43, 0.40), 0.55, 0.3)
            c.band(0.58, 0.06)
            c.seam(0.63, 0.10, 1)
            c.seam(0.53, 0.10, -1)
            c.band(-0.32, 0.045, BROWN)
            c.seam(-0.56, 0.10, 1)
            c.seam(-1.16)
            c.seam(0.27)
            c.seam(-1.86, 0.09, -1)
            c.seam(1.40)
            for a in (180, 0):
                u = a + (12 if a else -12) * -1
                c.text("RBS-15", -0.02, u, 0.062)
                c.panel(1.24, a + (-28 if a else 28), 0.10, 0.08, 0.012)
                c.label(1.24, a + (-28 if a else 28), 0.05, 0.03)
                c.triangle(0.76, a, 0.065)
                c.crossbox(0.42, a, 0.05)
                c.panel(-0.44, u, 0.15, 0.12, 0.008, "dash")
                c.label(-0.44, u, 0.055, 0.035)
                jack(c, -0.80, a - 5 if a else 5)
                c.panel(-0.80, a - 5 if a else 5, 0.33, 0.082, 0.006, "line")
                c.panel(-1.31, a, 0.16, 0.13, 0.02)
                c.arrow(-1.31, a, 0.05)
                c.panel(0.09, a + (22 if a else -22), 0.18, 0.10, 0.012)
                c.panel(-1.68, a, 0.13, 0.10, 0.01)
                c.slots(-1.68, a, 0.09, 0.06, 4)
                c.long(a + (-52 if a else 52), 0.5, -1.1)
            for z in (0.18, -1.29):
                c.panel(z, 90, 0.30, 0.12, 0.01)
                c.text("CLEAR" if z > 0 else "LIFT", z, 90, 0.026, INK, 0.7)
            c.panel(-0.35, 90, 0.34, 0.20, 0.015)
            c.panel(-0.80, 90, 0.30, 0.16, 0.015)
            c.panel(0.90, 90, 0.26, 0.14, 0.012)
            c.panel(0.12, 270, 0.55, 0.24, 0.02)
            c.crossbox(0.12, 270, 0.06)
            c.zone(-2.128, -9, STEEL, 0.5, 0.75)
            c.put(c.aa(R - 0.1285) * (c.Z < -1.9), (0.12, 0.115, 0.11), 1, 0.35, 0.5)
            c.put(c.aa(R - 0.097) * (c.Z < -1.9), (0.035, 0.035, 0.04), 1, 0.2, 0.1)
        elif n == "pod":
            c = cv(base=(0.37, 0.385, 0.405), smooth=0.48)
            c.seam(-0.72, 0.06, -1)
            [c.panel(-0.86, a, 0.16, 0.08, 0.01) for a in (180, 0, 270)]
            c.seam(-1.08)
            c.put((np.arange(c.w) * c.px < 0.21)[None] * 1.0 * np.ones((c.h, 1)), (0.07, 0.07, 0.075), 1, 0.3)
            c.text("INTAKE", -0.60, 185, 0.024, INK, 0.7)
            c.text("INTAKE", -0.60, -5, 0.024, INK, 0.7)
        elif n == "dark":
            c = cv(base=(0.03, 0.03, 0.035), smooth=0.2)
        elif n in ("wing", "canard"):
            c = cv(base=dark, smooth=0.44)
            c.finedge()
        elif n in ("root", "stub", "aft"):
            c = cv(base=base, smooth=0.46)
            c.finedge(k=0.6)
        else:
            c = cv(base=(0.33, 0.345, 0.365), smooth=0.46)
            c.wear += 0.25
            c.seam((c.Z.max() + c.Z.min()) / 2, w=0.004)
        if n == "wing":
            c.panel(-1.47, 0.50, 0.17, 0.10, 0.01)
            c.panel(-1.30, 0.425, 0.20, 0.025, 0.004, "plate", base)
            [c.dot((slice(None), slice(None)), c.Z + z, c.A - 0.425, 0.005) for z in (1.22, 1.27, 1.33, 1.38)]
        if n == "root":
            c.panel(-1.40, 0.32, 0.30, 0.08, 0.01)
        return c.finish()

    return m, paint, {"Body": R, **{f"Wing_{k}": f"{R}/Wing_{k}" for k in range(1, 9)}}


def jacket(c, z, a):
    jack(c, z, a)
    c.panel(z, a, 0.33, 0.082, 0.006, "line")


def split(m, part, st, z, **k):
    """A long body on two strips of the sheet, cut at the station at z"""
    i = next(j for j, q in enumerate(st) if q != "hard" and q[0] == z)
    m.loft(part, st[: i + 1], "body", **k)
    m.loft(part, st[i:], "body", **k)


def bend(m, part, f, n=1):
    for p in m.parts[part][-n:]:
        p["v"] = f(p["v"].copy())


def side(a, up):
    return (180 - up) if a else up  # an angle a little above the middle, left (1) or right (0)


VOID = (0.035, 0.035, 0.04)


def last(c, n):
    """paints the inside of the rear tube: from the n-th cross-section before the end"""
    e = c.S.max()
    if c.Z.min() < -1.5:
        c.void(e - n + 0.02)


# ---------------------------------------------------------------- P-500
def p500():
    m = Model()
    C = circle
    R = "p500/P-500-Bazalt/P-500-Bazalt_Root/P500Bazalt_Visual/P-500-Bazalt"
    m.loft(
        "Body",
        [
            C(z, r)
            for z, r in (
                (5.85, 0.003),
                (5.80, 0.024),
                (5.62, 0.092),
                (5.378, 0.166),
                (5.14, 0.216),
                (4.911, 0.254),
                (4.68, 0.284),
                (4.443, 0.309),
                (3.975, 0.341),
                (3.70, 0.353),
                (3.45, 0.355),
                (0.85, 0.3545),
            )
        ],
        "body",
    )

    def T(z, bot, w=0.353, top=0.356):
        r = min(w, 0.353)
        return z, [(-w, bot), (-w, top), (w, top), (w, bot)], r, 6

    inn = lambda z, d=0.03: T(z, -0.745 + d, 0.353 - d, 0.356 - d)
    m.loft(
        "Body",
        [
            inn(0.62),
            inn(0.95, 0.022),
            "hard",
            inn(1.08, 0.008),
            "hard",
            T(1.08, -0.745, 0.357, 0.358),
            T(0.9, -0.745, 0.357, 0.357),
            T(0.2, -0.742),
            T(-0.7, -0.734),
            T(-1.2, -0.715),
            T(-2.1, -0.670),
            T(-2.6, -0.647),
            T(-3.1, -0.592),
            T(-3.7, -0.510),
            T(-4.2, -0.430),
            T(-4.64, -0.356),
            "hard",
            C(-4.66, 0.350),
            C(-5.10, 0.337),
            C(-5.56, 0.322),
            "hard",
            C(-5.56, 0.292),
            C(-5.65, 0.290),
            "hard",
            C(-5.65, 0.262),
            "hard",
            C(-5.30, 0.235),
            "hard",
            C(-5.3005, 0.002),
        ],
        "body",
    )
    m.islands[0].first = "nose"
    m.islands[1].first = ""
    m.loft(
        "Body",
        [inn(0.6205), "hard", (0.62, [(-0.002, -0.2), (-0.002, -0.19), (0.002, -0.19), (0.002, -0.2)], 0.001, 6)],
        "dark",
        plain=True,
    )
    m.loft(
        "Body",
        [C(1.60, 0.002, -0.375), C(1.35, 0.110, -0.375), C(1.08, 0.215, -0.375), C(0.85, 0.262, -0.385), C(0.62, 0.275, -0.39)],
        "ramp",
        plain=True,
    )
    m.loft(
        "Body",
        [
            C(-5.35, 0.150, 0, 0, 4),
            C(-5.62, 0.132, 0, 0, 4),
            "hard",
            C(-5.62, 0.108, 0, 0, 4),
            C(-5.848, 0.062, 0, 0, 4),
            "hard",
            C(-5.848, 0.044, 0, 0, 4),
            "hard",
            C(-5.70, 0.040, 0, 0, 4),
            "hard",
            C(-5.7005, 0.001, 0, 0, 4),
        ],
        "cone",
        plain=True,
    )
    a = None
    for t in (-71, 71):
        a = hump(m, "Body", 0, 0.354, 2.37, 2.13, 0.030, 0.046, "hook", a, 0.2, turn=t)
    a = None
    for x in (-0.075, 0.075):
        a = m.loft(
            "Body",
            [
                box(-4.86, 0.012, -0.352, -0.372, 0.004, x),
                box(-4.96, 0.020, -0.340, -0.395, 0.006, x),
                box(-5.68, 0.020, -0.300, -0.385, 0.006, x),
                box(-5.72, 0.012, -0.305, -0.375, 0.004, x),
            ],
            "rail",
            share=a,
            plain=True,
        )
    m.loft(
        "Body",
        [C(-4.95, 0.012, -0.468, 0, 2), C(-5.02, 0.030, -0.468, 0, 2), C(-5.70, 0.030, -0.468, 0, 2), C(-5.822, 0.018, -0.468, 0, 2)],
        "rail",
        plain=True,
    )
    le = lambda r: np.interp(r, [0.30, 0.53, 0.95, 0.990], [-3.20, -3.70, -4.55, -4.74])
    k = dict(le=0.08, te=0.10)
    m.fin("Body", [(0.30, le(0.30), -5.50, 0.046), (0.538, le(0.538), -5.502, 0.042)], 270, name="keel", **k, cap=1)
    m.fin("Body", [(0.538, le(0.538), -4.860, 0.042), (0.879, le(0.879), -5.064, 0.040)], 270, name="keel", le=0.1, te=0.02, cap=0)
    m.fin(
        "Body", [(0.879, le(0.879), -5.45, 0.040), (0.95, -4.55, -5.445, 0.038), (0.990, -4.74, -5.44, 0.020)], 270, name="keel", **k, cap=2
    )
    m.fin("Rudder", [(0.541, -4.866, -5.502, 0.040), (0.876, -5.068, -5.452, 0.036)], 270, name="rudder", le=0.02, te=0.2, cap=2)
    s1 = s2 = s3 = sf = st = sg = None
    q = 1 / np.cos(np.radians(8.5))
    L = lambda r: np.interp(r, [0, 0.97 * q], [0.72, -1.09])
    E = lambda r: np.interp(r, [0, 0.97 * q], [-1.722, -1.582])
    th = lambda r: np.interp(r, [0, 1.0], [0.056, 0.022])
    for n, (ang, x) in {1: (171.5, -0.30), 2: (8.5, 0.30)}.items():
        P = lambda rs, rear=None: [(r, L(r), E(r) if rear is None else rear, th(r)) for r in rs]
        K = dict(at=(x, 0.220))
        W = f"Wing_0{n}"
        up = lambda part: tilt(m, part, lambda X, z: -0.060 * (z + 1.4))
        s1 = m.fin(f"Wing_0{n}", P((0, 0.156)), ang, share=s1, name="wing", **K, le=0.06, te=0.10, cap=2)
        up(W)
        s2 = m.fin(f"Wing_0{n}", P((0.156, 0.945), -1.366), ang, share=s2, name="wing", **K, le=0.06, te=0.015, cap=0)
        up(W)
        r1 = 0.999 * q
        s3 = m.fin(
            f"Wing_0{n}",
            P((0.945, 0.985 * q)) + [(r1, L(r1) - 0.05, E(r1), 0.010)],
            ang,
            share=s3,
            name="wing",
            **K,
            le=0.10,
            te=0.12,
            cap=2,
        )
        up(W)
        sf = m.fin(
            f"Flap_0{n}",
            [(0.158, -1.369, E(0.158) + 0.001, 0.034), (0.943, -1.369, E(0.943) + 0.001, 0.026)],
            ang,
            share=sf,
            name="flap",
            **K,
            le=0.03,
            te=0.35,
            cap=2,
        )
        up(f"Flap_0{n}")
        sg = m.fin(
            "Body",
            [(0, 0.84, -1.95, 0.066), (0.045 * q + 0.04, 0.60, -1.80, 0.058)],
            ang,
            share=sg,
            at=(x * 1.02, 0.216),
            name="glove",
            le=0.10,
            te=0.08,
        )
        up("Body")
        st = m.fin(
            f"Wing_0{n + 2}",
            [(0, -4.05, -4.642, 0.040), (0.246, -4.40, -4.662, 0.018), (0.260, -4.44, -4.664, 0.010)],
            180 if n == 1 else 0,
            share=st,
            at=(-0.353 if n == 1 else 0.353, -0.261),
            name="tail",
            cap=2,
        )
    base = (0.43, 0.445, 0.46)
    dark = (0.215, 0.225, 0.24)

    def paint(i, cv):
        n = i.name
        if n == "body":
            c = cv(base=base, smooth=0.47)
            R = np.hypot(c.P[..., 0], c.P[..., 1])
            u = np.arange(c.w) * c.px
            c.zone(3.70, 9, (0.19, 0.195, 0.205), 0.52)
            c.zone(5.62, 9, (0.42, 0.41, 0.39), 0.5, 0.3)
            c.zone(-4.66, -9, (0.36, 0.365, 0.375), 0.46)
            c.band(3.35, 0.10)
            c.seam(3.45, 0.14, 1)
            c.seam(3.25, 0.14, -1)
            c.band(-2.28, 0.08, BROWN)
            c.seam(-2.14, 0.14, 1)
            c.seam(-2.42, 0.14, -1)
            c.seam(3.70, 0.12, -1)
            c.seam(5.62)
            for z in (2.62, 1.95, 0.35, -0.80, -1.85, -3.25, -4.02):
                c.seam(z, 0.14 if z in (1.95, -3.25) else 0)
            for a in (1, 0):
                S = lambda v: side(a, v)
                c.text("P-500", 2.80, S(8), 0.115)
                c.triangle(1.70, S(0), 0.11)
                c.crossbox(2.78, S(-22), 0.08)
                c.panel(2.25, S(-28), 0.36, 0.20, 0.02)
                c.label(2.25, S(-28), 0.09, 0.055)
                c.panel(1.35, S(18), 0.50, 0.20, 0.025)
                c.text("CLEAR", 1.35, S(18), 0.05, INK, 0.7)
                c.panel(-2.80, S(-20), 0.40, 0.28, 0.03)
                c.triangle(-2.80, S(-20), 0.10)
                c.panel(-3.60, S(10), 0.30, 0.20, 0.02)
                c.slots(-3.60, S(10), 0.20, 0.13, 5)
                c.panel(-2.80, S(18), 0.28, 0.16, 0.015, "dash")
                c.label(-2.80, S(18), 0.09, 0.055)
                c.lines(["USE DESIGNATED", "JACK POINTS ONLY"], -0.45, S(-38), 0.036)
                c.panel(-0.45, S(-38), 0.66, 0.16, 0.01, "line")
                c.panel(0.62, S(-42), 0.30, 0.30, 0.03)
                c.arrow(0.62, S(-42), 0.10)
                c.panel(-1.35, S(-40), 0.52, 0.26, 0.03)
                c.panel(-4.35, S(12), 0.30, 0.20, 0.02)
                c.crossbox(-4.35, S(12), 0.07)
                c.panel(-5.1, S(0), 0.36, 0.22, 0.02)
                c.stripes(-4.80, S(0), 0.12, 0.20, 4)
                c.long(S(52), 3.2, -4.5, 0.16)
            for z in (2.9, 1.2, 0, -1.2, -2.8, -3.7):
                c.panel(z, 90, 0.5, 0.22, 0.03)
            c.text("LIFT", 1.2, 90, 0.05, INK, 0.7, cut=False)
            c.text("LIFT", -2.8, 90, 0.05, INK, 0.7, cut=False)
            for z in (-0.2, -1.3, -2.8):
                c.panel(z, 270, 0.7, 0.34, 0.04)
            (c.void(-1, 3.02) if i.first != "nose" else 0)
            c.zone(-5.558, -9, (0.13, 0.13, 0.135), 0.45, 0.5)
            (c.void(23.98) if i.first != "nose" else 0)
        elif n == "dark":
            c = cv(base=VOID, smooth=0.2)
        elif n == "ramp":
            c = cv(base=(0.34, 0.35, 0.365), smooth=0.45)
            c.seam(1.22)
            c.dirt += 0.4
        elif n == "cone":
            c = cv(base=(0.24, 0.23, 0.22), smooth=0.45)
            c.me[:] = 0.75
            c.put((np.hypot(c.P[..., 0], c.P[..., 1]) < 0.0445) * 1.0, VOID, 1, 0.2, 0)
        elif n in ("wing", "flap", "rudder", "tail"):
            c = cv(base=dark if n in ("flap", "rudder", "tail") else (0.36, 0.375, 0.39), smooth=0.45)
            c.finedge(k=0.7)
            if n == "wing":
                c.panel(-0.62, 0.32, 0.55, 0.22, 0.02)
                c.panel(-0.85, 0.66, 0.42, 0.22, 0.02)
                c.text("NO STEP", -0.85, 0.66, 0.045, INK, 0.6)
                [c.panel(-1.33, r, 0.06, 0.10, 0.006, "plate", (0.16, 0.165, 0.175)) for r in (0.25, 0.55, 0.85)]
            if n == "flap":
                [c.seam(-1.55)]
        elif n in ("keel", "glove"):
            c = cv(base=(0.36, 0.375, 0.39), smooth=0.45)
            c.finedge(k=0.6)
            c.panel(-4.35, 0.42, 0.5, 0.12, 0.02)
            [c.panel(-4.83 - 0.06 * j, 0.60 + j * 0.20, 0.07, 0.05, 0.006, "plate", (0.16, 0.165, 0.175)) for j in (0, 1)]
        else:
            c = cv(base=(0.24, 0.245, 0.255), smooth=0.46)
            c.wear += 0.3
        return c.finish()

    return (
        m,
        paint,
        {
            "Body": R,
            "Rudder": R + "/Rudder",
            **{f"Wing_0{k}": f"{R}/Wing_0{k}" for k in (1, 2, 3, 4)},
            "Flap_01": R + "/Wing_01/Flap_01",
            "Flap_02": R + "/Wing_02/Flap_02",
        },
    )


# ---------------------------------------------------------------- YJ-15
def yj15e():
    m = Model()
    C = circle
    R = "yj15e/model/Weapon-yj15_Root_LOD0/YJ15_Projectile/YJ15_Visual/YJ15"
    st = [
        C(z, r)
        for z, r in (
            (3.25, 0.003),
            (3.23, 0.014),
            (3.12, 0.053),
            (2.986, 0.092),
            (2.85, 0.122),
            (2.727, 0.148),
            (2.467, 0.186),
            (2.35, 0.199),
            (2.207, 0.210),
            (1.95, 0.221),
            (1.70, 0.222),
            (0.0, 0.222),
            (-2.72, 0.222),
        )
    ] + [
        "hard",
        C(-2.735, 0.206),
        C(-2.785, 0.206),
        "hard",
        C(-2.80, 0.238),
        C(-3.25, 0.2415),
        "hard",
        C(-3.25, 0.214),
        "hard",
        C(-3.0, 0.190),
        "hard",
        C(-3.0005, 0.002),
    ]
    split(m, "Body", st, 0.0)
    A = (135, 45, 225, 315)
    q = None
    for a in A:
        t = np.radians(a)
        d = np.array([np.cos(t), np.sin(t)])
        M = np.eye(4)
        M[:2, :2] = [[d[1], d[0]], [-d[0], d[1]]]
        b = lambda z, w=0.070, top=0.381, lo=0.17, r=0.010: box(z, w, top, lo, [0.004, r, r, 0.004])
        q = m.loft(
            "Body",
            [
                b(0.50, 0.060, 0.371, 0.185),
                "hard",
                b(0.865, 0.062, 0.373, 0.18),
                "hard",
                b(0.87),
                "hard",
                b(0.8695),
                b(0.70),
                b(0),
                b(-2.55),
                b(-2.80, 0.050, 0.335, 0.18),
                b(-2.985, 0.006, 0.262, 0.20, 0.003),
            ],
            "duct",
            share=q,
            move=M,
        )

        def f(v):
            r = v[:, :2] @ d
            k = np.clip((v[:, 2] - 0.15) / 0.72, 0, 1)
            v[:, 2] += 2.0 * (r - 0.381) * k
            return v

        bend(m, "Body", f)
    w = s = e = None
    dk = None
    for a in A:
        w = m.fin("Body", [(0.372, 0.53, -1.892, 0.018), (0.514, 0.14, -1.820, 0.009)], a, share=w, name="wing", le=0.05, te=0.05, cap=2)
        s = m.fin("Body", [(0.372, -2.07, -2.476, 0.020), (0.600, -2.205, -2.450, 0.009)], a, share=s, name="fin", cap=2)
    for a in (0, 180, 270):
        e = m.fin("Body", [(0.23, -2.885, -3.245, 0.024), (0.4715, -2.985, -3.247, 0.010)], a, share=e, name="tail", cap=2)
    a = None
    for z in (0.21, -1.43):
        a = m.loft(
            "Body",
            [
                box(z + 0.075, 0.020, 0.243, 0.21, 0.006),
                box(z + 0.055, 0.030, 0.254, 0.21, 0.008),
                box(z - 0.055, 0.030, 0.254, 0.21, 0.008),
                box(z - 0.075, 0.020, 0.243, 0.21, 0.006),
            ],
            "lug",
            share=a,
            plain=True,
        )
    base = (0.55, 0.56, 0.565)
    dark = (0.20, 0.21, 0.225)

    def paint(i, cv):
        n = i.name
        if n == "body":
            c = cv(base=base, smooth=0.48)
            R = np.hypot(c.P[..., 0], c.P[..., 1])
            c.zone(2.37, 9, (0.17, 0.175, 0.185), 0.54)
            c.zone(3.12, 9, (0.44, 0.43, 0.40), 0.5, 0.3)
            c.seam(2.37, 0.09, -1)
            c.seam(3.12)
            c.band(2.18, 0.06)
            c.seam(2.08)
            c.band(1.02, 0.05, BROWN)
            c.seam(1.13, 0.09, 1)
            c.seam(0.93, 0.09, -1)
            c.zone(-2.73, -2.79, (0.06, 0.06, 0.065), 0.4)
            for z in (-0.62, -1.75, -2.62):
                c.seam(z, 0.08)
            c.seam(-2.93, 0.08, -1)
            c.zone(-3.10, -9, (0.36, 0.35, 0.335), 0.5, 0.6)
            for a in (1, 0):
                S = lambda v: side(a, v)
                c.text("YJ-15", 1.545, S(5), 0.085)
                c.panel(1.92, S(0), 0.13, 0.11, 0.012)
                c.label(1.92, S(0), 0.055, 0.035)
                c.triangle(1.90, S(-38), 0.055)
                c.crossbox(1.20, S(-8), 0.05)
                jacket(c, 1.52, S(-34))
                c.panel(0.74, S(0), 0.17, 0.13, 0.015)
                c.arrow(0.74, S(0), 0.05)
                c.panel(0.12, S(0), 0.40, 0.14, 0.015)
                c.text("CLEAR", 0.12, S(0), 0.028, INK, 0.7)
                c.panel(-1.05, S(0), 0.34, 0.14, 0.015)
                c.crossbox(-1.05, S(0), 0.05)
                c.panel(-2.2, S(0), 0.26, 0.14, 0.012)
                c.slots(-2.2, S(0), 0.16, 0.08, 5)
            for z in (1.6, 0.60, -0.25, -0.95, -2.1):
                c.panel(z, 90, 0.28, 0.14, 0.015)
                c.panel(z, 270, 0.30, 0.14, 0.015)
            for z in (0.21, -1.43):
                c.panel(z, 90, 0.22, 0.12, 0.01)
            last(c, 4)
        elif n == "duct":
            c = cv(base=(0.51, 0.52, 0.53), smooth=0.47)
            c.void(-1, 2.02)
            c.seam(0.55, 0.05, -1)
            [c.seam(z) for z in (-0.45, -1.35, -1.98, -2.55)]
            for a in (180, 0):
                c.panel(0.10, a, 0.34, 0.10, 0.01)
                c.panel(-0.92, a, 0.40, 0.10, 0.01)
                c.panel(-1.67, a, 0.22, 0.10, 0.01)
                c.crossbox(-1.67, a, 0.04)
                c.panel(-2.27, a, 0.24, 0.10, 0.01, "dash")
        elif n in ("wing", "fin", "tail"):
            c = cv(base=dark, smooth=0.45)
            c.finedge(k=0.7)
            c.panel(-0.85, 0.435, 0.7, 0.05, 0.006)
            c.panel(-3.12, 0.33, 0.12, 0.10, 0.01)
        else:
            c = cv(base=(0.26, 0.265, 0.275), smooth=0.5)
            c.wear += 0.3
        return c.finish()

    return m, paint, {"Body": R}


# ---------------------------------------------------------------- P-270
def p270():
    m = Model()
    C = circle
    R = "p270/P-270-Moskit/P-270-Moskit_Root/Moskit_Visual"
    st = [
        C(z, r)
        for z, r in (
            (4.693, 0.003),
            (4.66, 0.014),
            (4.56, 0.040),
            (4.313, 0.106),
            (4.12, 0.147),
            (3.938, 0.186),
            (3.75, 0.220),
            (3.563, 0.251),
            (3.188, 0.309),
            (3.0, 0.331),
            (2.813, 0.347),
            (2.55, 0.368),
            (2.30, 0.373),
            (0.0, 0.373),
            (-4.60, 0.373),
            (-4.693, 0.366),
        )
    ] + ["hard", C(-4.693, 0.330), "hard", C(-4.35, 0.295), "hard", C(-4.351, 0.19), C(-4.30, 0.16), C(-4.301, 0.002)]
    split(m, "Body", st, 0.0)
    q = s = f = None
    A = (135, 45, 225, 315)
    for a in A:
        t = np.radians(a)
        d = np.array([np.cos(t), np.sin(t)])
        P = lambda z, c, r, k=5: circle(z, r, d[1] * c, d[0] * c, k)
        M = np.eye(4)
        M[:2, :2] = [[d[1], d[0]], [-d[0], d[1]]]
        Q = lambda z, c, r, k=5: circle(z, r, c, 0, k)
        q = m.loft(
            "Body",
            [
                Q(0.02, 0.403, 0.150),
                "hard",
                Q(0.32, 0.403, 0.162),
                "hard",
                Q(0.325, 0.403, 0.171),
                "hard",
                Q(0.3245, 0.403, 0.1712),
                Q(0.25, 0.403, 0.173),
                Q(-1.2, 0.403, 0.173),
                Q(-2.45, 0.403, 0.173),
                Q(-2.813, 0.409, 0.160),
                Q(-3.188, 0.427, 0.126),
                Q(-3.563, 0.437, 0.107),
                Q(-4.55, 0.437, 0.105),
                "hard",
                Q(-4.615, 0.437, 0.098),
                "hard",
                Q(-4.615, 0.437, 0.078),
                "hard",
                Q(-4.45, 0.437, 0.070),
                "hard",
                Q(-4.4505, 0.437, 0.002),
            ],
            "pod",
            share=q,
            move=M,
        )
        s = m.loft(
            "Body",
            [
                Q(0.612, 0.403, 0.003),
                Q(0.52, 0.403, 0.026),
                Q(0.40, 0.403, 0.070),
                Q(0.31, 0.403, 0.118),
                Q(0.20, 0.403, 0.135),
                Q(0.02, 0.403, 0.140),
                "hard",
                Q(0.0195, 0.403, 0.150),
            ],
            "spike",
            share=s,
            move=M,
            plain=True,
        )
        f = m.loft(
            "Body",
            [
                box(0.30, 0.012, 0.40, 0.28, 0.004),
                box(0.12, 0.115, 0.42, 0.28, 0.004),
                box(-2.45, 0.115, 0.42, 0.28, 0.004),
                box(-3.1, 0.070, 0.42, 0.28, 0.004),
                box(-4.52, 0.055, 0.42, 0.28, 0.004),
                box(-4.60, 0.02, 0.40, 0.28, 0.004),
            ],
            "web",
            share=f,
            move=M,
            plain=True,
        )
    w = e = None
    for a in A:
        w = m.fin(
            "Body",
            [(0.560, -0.14, -1.302, 0.026), (1.052, -0.885, -1.302, 0.012), (1.074, -0.935, -1.302, 0.008)],
            a,
            share=w,
            name="wing",
            le=0.07,
            te=0.10,
            cap=2,
        )
        e = m.fin(
            "Body",
            [(0.525, -3.85, -4.556, 0.024), (1.015, -4.295, -4.558, 0.011), (1.034, -4.33, -4.558, 0.008)],
            a,
            share=e,
            name="tail",
            le=0.10,
            te=0.12,
            cap=2,
        )
    base = (0.485, 0.495, 0.505)
    dark = (0.225, 0.235, 0.25)

    def paint(i, cv):
        n = i.name
        if n == "body":
            c = cv(base=base, smooth=0.47)
            R = np.hypot(c.P[..., 0], c.P[..., 1])
            c.zone(3.02, 9, (0.185, 0.19, 0.20), 0.53)
            c.zone(4.56, 9, (0.46, 0.45, 0.42), 0.5, 0.3)
            c.seam(4.56)
            c.seam(3.02, 0.11, -1)
            c.band(2.72, 0.09)
            c.seam(2.83, 0.12, 1)
            c.seam(2.61, 0.12, -1)
            c.band(1.05, 0.07, BROWN)
            c.seam(1.18, 0.12, 1)
            c.seam(0.92, 0.12, -1)
            c.seam(1.92)
            c.seam(0.55)
            for z in (-0.7, -1.9, -2.9, -3.8):
                c.seam(z, 0.12)
            for a in (1, 0):
                S = lambda v: side(a, v)
                c.text("P-270", 2.18, S(6), 0.115)
                c.panel(1.50, S(22), 0.46, 0.24, 0.03)
                c.label(1.50, S(22), 0.10, 0.06)
                c.triangle(1.62, S(-20), 0.09)
                c.crossbox(1.36, S(-20), 0.07)
                c.panel(2.30, S(-34), 0.30, 0.16, 0.02)
                c.lines(["USE DESIGNATED", "JACK POINTS ONLY"], 0.55, S(4), 0.030)
                c.panel(0.55, S(4), 0.56, 0.14, 0.01, "line")
                for z in (-0.2, -1.3, -2.4, -3.35):
                    c.panel(z, S(0), 0.40, 0.18, 0.02)
                c.text("CLEAR", -1.3, S(0), 0.045, INK, 0.7)
                c.slots(-2.4, S(0), 0.24, 0.10, 6)
                c.arrow(-0.2, S(0), 0.08)
            for z in (2.25, 1.55, 0.72, -0.25, -1.3, -2.4, -3.4):
                c.panel(z, 90, 0.42, 0.20, 0.025)
                c.panel(z, 270, 0.42, 0.20, 0.025)
            c.text("LIFT", 1.55, 90, 0.045, INK, 0.7, cut=False)
            c.text("LIFT", -1.3, 90, 0.045, INK, 0.7, cut=False)
            c.zone(-4.50, -9, (0.34, 0.33, 0.32), 0.5, 0.55)
            last(c, 6)
        elif n == "pod":
            c = cv(base=(0.45, 0.46, 0.475), smooth=0.47)
            c.void(-1, 2.02)
            c.zone(0.33, 0.26, (0.50, 0.49, 0.47), 0.5, 0.5, only=(c.S > 2.02) * 1.0)
            c.seam(0.14, 0.07, -1)
            [c.seam(z, 0.09 if z in (-1.62, -2.45) else 0) for z in (-1.38, -1.62, -2.45, -3.3)]
            c.zone(-4.2, -9, (0.32, 0.31, 0.30), 0.5, 0.6)
            last(c, 4)
            for a in (175, 5, 90):
                c.panel(-0.55, a, 0.40, 0.13, 0.015)
                c.panel(-2.02, a, 0.36, 0.16, 0.015)
                c.panel(-2.85, a, 0.24, 0.10, 0.012)
            for a in (175, 5):
                c.text("INTAKE", -0.06, a, 0.035, INK, 0.7)
                c.crossbox(-2.02, a, 0.055)
                c.label(-0.55, a, 0.07, 0.045)
        elif n == "spike":
            c = cv(base=(0.36, 0.365, 0.375), smooth=0.5)
            c.seam(0.44)
        elif n in ("wing", "tail"):
            c = cv(base=dark, smooth=0.45)
            c.finedge(k=0.7)
            c.panel(-0.95, 0.72, 0.34, 0.16, 0.02)
            c.panel(-4.38, 0.72, 0.20, 0.18, 0.015)
            c.seam(-1.12) if n == "wing" else 0
        else:
            c = cv(base=(0.40, 0.41, 0.42), smooth=0.45)
            c.dirt += 0.3
        return c.finish()

    return m, paint, {"Body": R}


# ---------------------------------------------------------------- BrahMos
def brahmos():
    m = Model()
    C = circle
    R = "brahmos/model/PJ-10-BrahMos_Root/BrahMos_Visual"
    st = (
        [C(3.25, 0.175), "hard", C(3.60, 0.198), "hard", C(3.622, 0.212), "hard"]
        + [
            C(z, r)
            for z, r in (
                (3.6215, 0.213),
                (3.50, 0.245),
                (3.357, 0.279),
                (3.18, 0.309),
                (3.037, 0.325),
                (2.88, 0.3345),
                (2.70, 0.336),
                (0.2, 0.336),
                (0.02, 0.3345),
                (-0.16, 0.322),
                (-0.32, 0.309),
                (-0.50, 0.3065),
                (-3.88, 0.3065),
            )
        ]
        + [
            "hard",
            C(-3.885, 0.300),
            C(-3.905, 0.300),
            "hard",
            C(-3.91, 0.3075),
            C(-4.0, 0.3075),
            "hard",
            C(-4.0, 0.272),
            "hard",
            C(-3.62, 0.250),
            "hard",
            C(-3.621, 0.16),
            C(-3.57, 0.13),
            C(-3.571, 0.002),
        ]
    )
    split(m, "Body", st, 0.2)
    m.loft(
        "Body",
        [C(4.0, 0.003), C(3.97, 0.013), C(3.62, 0.139), "hard", C(3.52, 0.150), C(3.25, 0.150), "hard", C(3.2495, 0.176)],
        "spike",
        plain=True,
    )
    a = b = e = None
    for t in (-90, 90):
        a = hump(m, "Body", 0, 0.334, 3.02, 0.95, 0.034, 0.026, "race", a, 0.06, turn=t)
        b = hump(m, "Body", 0, 0.334, 0.32, 0.0, 0.034, 0.026, "race", b, 0.25, turn=t)
        e = hump(m, "Body", 0, 0.305, -2.42, -3.83, 0.055, 0.024, "race", e, 0.12, turn=t)
    w = f = None
    for t in (0, 90, 180, 270):
        w = m.fin(
            "Body",
            [(0.29, -0.262, -1.432, 0.040), (0.810, -1.185, -1.432, 0.020), (0.8325, -1.225, -1.432, 0.012)],
            t,
            share=w,
            name="wing",
            le=0.07,
            te=0.09,
            cap=2,
        )
        f = m.fin(
            "Body",
            [(0.29, -1.815, -2.285, 0.034), (0.585, -2.065, -2.228, 0.016), (0.5955, -2.085, -2.226, 0.010)],
            t,
            share=f,
            name="tail",
            cap=2,
        )
    base = (0.285, 0.315, 0.295)
    dark = (0.17, 0.185, 0.18)
    pale = (0.60, 0.61, 0.58)

    def paint(i, cv):
        n = i.name
        if n == "body":
            c = cv(base=base, smooth=0.46)
            R = np.hypot(c.P[..., 0], c.P[..., 1])
            c.zone(3.62, 3.55, (0.42, 0.42, 0.41), 0.5, 0.5)
            (c.void(-1, 2.02) if c.Z.max() > 3 else 0)
            c.seam(3.44, 0.10, -1)
            c.band(2.62, 0.08)
            c.seam(2.73, 0.12, 1)
            c.seam(2.51, 0.12, -1)
            c.band(0.62, 0.06, BROWN)
            c.seam(0.74, 0.12, 1)
            c.seam(0.50, 0.12, -1)
            c.seam(1.62)
            c.seam(-0.42, 0.12, -1)
            c.seam(-1.62, 0.12)
            c.seam(-2.36)
            c.seam(-3.10, 0.12)
            c.seam(3.02)
            for a in (1, 0):
                S = lambda v: side(a, v)
                c.text("PJ-10", 2.06, S(26), 0.12, pale, 0.75)
                c.panel(1.25, S(26), 0.42, 0.20, 0.025)
                c.label(1.25, S(26), 0.09, 0.055)
                c.triangle(2.24, S(-24), 0.085)
                c.crossbox(1.98, S(-24), 0.07, pale)
                c.lines(["USE DESIGNATED", "JACK POINTS ONLY"], 1.24, S(-26), 0.030, pale)
                c.panel(1.24, S(-26), 0.56, 0.14, 0.01, "line")
                c.panel(3.10, S(26), 0.20, 0.13, 0.015)
                c.panel(0.05, S(34), 0.34, 0.18, 0.02)
                c.text("CLEAR", 0.05, S(34), 0.042, pale, 0.7)
                c.panel(-1.98, S(40), 0.30, 0.18, 0.02)
                c.panel(-2.72, S(34), 0.36, 0.18, 0.02)
                c.arrow(-2.72, S(34), 0.08, pale)
                c.panel(-2.72, S(-34), 0.28, 0.18, 0.02)
                c.slots(-2.72, S(-34), 0.18, 0.11, 5)
                c.panel(-3.48, S(34), 0.30, 0.16, 0.015, "dash")
            for z in (2.08, 1.25, 0.06, -2.75, -3.5):
                c.panel(z, 90, 0.44, 0.20, 0.025)
                c.panel(z, 270, 0.44, 0.20, 0.025)
            for z in (1.25, -2.75):
                c.text("LIFT", z, 90, 0.045, pale, 0.7, cut=False)
            c.zone(-3.90, -9, STEEL, 0.5, 0.7)
            last(c, 6)
        elif n == "spike":
            c = cv(base=(0.23, 0.24, 0.24), smooth=0.55)
            c.zone(3.90, 9, (0.45, 0.44, 0.42), 0.5, 0.5)
            c.seam(3.74)
            c.zone(3.5, 0, VOID, 0.25)
        elif n in ("wing", "tail"):
            c = cv(base=dark, smooth=0.45)
            c.finedge(k=0.7)
            c.panel(-1.05, 0.48, 0.42, 0.18, 0.02)
            c.panel(-2.10, 0.43, 0.14, 0.12, 0.012)
            c.seam(-1.28) if n == "wing" else 0
        else:
            c = cv(base=(0.25, 0.275, 0.26), smooth=0.46)
            c.wear += 0.2
            [c.seam(z) for z in (2.4, 1.7, -2.9, -3.4)]
        return c.finish()

    return m, paint, {"Body": R}


# ---------------------------------------------------------------- Stratus
def stratus():
    m = Model()
    R = "stratus/model/Weapon-stratus_Root_LOD0/Stratus_Projectile/Stratus_Visual/Stratus"
    C = circle
    B = lambda z, w, top, bot, rb, rt: box(z, w, top, bot, [rb, rt, rt, rb], 0, 6)
    st = [
        C(z, r)
        for z, r in (
            (2.55, 0.003),
            (2.53, 0.018),
            (2.44, 0.054),
            (2.342, 0.093),
            (2.24, 0.125),
            (2.139, 0.151),
            (1.935, 0.183),
            (1.731, 0.203),
            (1.528, 0.217),
            (1.324, 0.227),
            (1.10, 0.235),
            (0.90, 0.2365),
        )
    ] + [
        B(0.70, 0.2375, 0.237, -0.235, 0.222, 0.222),
        B(0.50, 0.240, 0.238, -0.236, 0.12, 0.200),
        B(0.38, 0.243, 0.239, -0.238, 0.045, 0.18),
        B(-0.05, 0.2465, 0.239, -0.238, 0.040, 0.15),
        "hard",
        B(-0.0505, 0.247, 0.239, -0.378, 0.145, 0.15),
        B(-0.55, 0.249, 0.237, -0.378, 0.14, 0.125),
        B(-1.60, 0.249, 0.236, -0.378, 0.14, 0.12),
        B(-1.76, 0.249, 0.236, -0.359, 0.13, 0.12),
        B(-2.55, 0.249, 0.236, -0.358, 0.13, 0.12),
        "hard",
        C(-2.55, 0.218, -0.045),
        "hard",
        C(-2.30, 0.165, -0.045),
        "hard",
        C(-2.301, 0.002, -0.045),
    ]
    m.loft("Body", st, "body")
    d = lambda z, w=0.246, t=-0.247, b=-0.378, r=0.115: box(z, w, t, b, [r, 0.010, 0.010, r], 0, 4)
    m.loft(
        "Body",
        [
            d(-0.02, 0.222, -0.270, -0.362, 0.08),
            "hard",
            d(0.415, 0.238, -0.264, -0.371, 0.10),
            "hard",
            d(0.42),
            "hard",
            d(0.4195),
            d(0.25),
            d(0.0),
            d(-0.08),
        ],
        "duct",
    )

    def f(v):
        k = np.clip((v[:, 2] - 0.02) / 0.4, 0, 1)
        v[:, 2] += 1.35 * (v[:, 1] + 0.247) * k
        return v

    bend(m, "Body", f)
    m.loft(
        "Body",
        [box(-0.02, 0.224, -0.268, -0.364, 0.02, 0, 4), "hard", box(-0.0205, 0.001, -0.31, -0.312, 0.0004, 0, 4)],
        "dark",
        plain=True,
    )
    s = t = e = g = l = None
    for a, x in ((180, -1), (0, 1)):
        s = m.fin(
            "Body", [(0.225, 0.605, -0.838, 0.018), (0.356, 0.548, -0.838, 0.008)], a, share=s, name="strake", le=0.04, te=0.04, cap=2
        )
        t = m.fin(
            "Body", [(0.165, -2.030, -2.372, 0.024), (0.4475, -2.112, -2.372, 0.011)], 90, share=t, at=(x * 0.229, 0), name="tail", cap=2
        )
        e = m.fin("Body", [(0.235, -2.030, -2.330, 0.024), (0.565, -2.120, -2.330, 0.011)], a, share=e, at=(0, -0.176), name="tail", cap=2)
        g = m.fin(
            "Body",
            [(0.0, -1.750, -2.056, 0.024), (0.352, -1.848, -2.056, 0.011)],
            180 + 48 if a else -48,
            share=g,
            at=(x * 0.219, -0.298),
            name="tail",
            cap=2,
        )
        for z in (0.25, -0.42):
            l = m.loft(
                "Body",
                [
                    box(z + 0.045, 0.014, 0.246, 0.215, 0.004, x * 0.083),
                    box(z + 0.03, 0.022, 0.262, 0.215, 0.006, x * 0.083),
                    box(z - 0.03, 0.022, 0.262, 0.215, 0.006, x * 0.083),
                    box(z - 0.045, 0.014, 0.246, 0.215, 0.004, x * 0.083),
                ],
                "lug",
                share=l,
                plain=True,
            )
    base = (0.305, 0.315, 0.33)
    dark = (0.185, 0.19, 0.20)
    pale = (0.60, 0.61, 0.61)

    def paint(i, cv):
        n = i.name
        if n == "body":
            c = cv(base=base, smooth=0.48)
            c.zone(1.86, 9, (0.205, 0.21, 0.22), 0.52)
            c.zone(2.44, 9, (0.42, 0.41, 0.39), 0.5, 0.3)
            c.seam(2.44)
            c.seam(1.86, 0.08, -1)
            c.band(1.42, 0.055)
            c.seam(1.50, 0.09, 1)
            c.seam(1.34, 0.09, -1)
            c.band(-1.40, 0.05, BROWN)
            c.seam(-1.52, 0.09, -1)
            c.seam(-1.29, 0.09, 1)
            c.seam(0.70)
            c.seam(-0.42)
            c.seam(-1.70)
            c.zone(-2.46, -9, (0.36, 0.35, 0.34), 0.5, 0.6)
            c.seam(-2.44, 0.08, 1)
            for a in (1, 0):
                S = lambda v: side(a, v)
                c.text("STRATUS", 0.98, S(12), 0.058, pale, 0.75)
                c.triangle(1.62, S(0), 0.06)
                c.panel(1.20, S(-20), 0.13, 0.10, 0.012)
                c.label(1.20, S(-20), 0.055, 0.035)
                c.crossbox(0.86, S(-20), 0.05, pale)
                c.panel(0.42, S(24), 0.28, 0.10, 0.012)
                jack(c, 0.05, S(24), col=pale)
                c.panel(0.05, S(24), 0.33, 0.082, 0.006, "line")
                c.panel(-0.60, S(24), 0.30, 0.12, 0.015)
                c.text("CLEAR", -0.60, S(24), 0.028, pale, 0.7)
                c.panel(-1.05, S(18), 0.22, 0.15, 0.015)
                c.arrow(-1.05, S(18), 0.05, pale)
                c.panel(-0.65, S(-26), 0.42, 0.18, 0.02)
                c.crossbox(-0.65, S(-26), 0.05, pale)
                c.panel(-1.12, S(-26), 0.18, 0.15, 0.015)
                c.slots(-1.12, S(-26), 0.12, 0.09, 4)
                c.panel(-1.90, S(8), 0.22, 0.16, 0.015)
                c.label(-1.90, S(8), 0.055, 0.035)
                c.panel(-1.62, S(0), 0.10, 0.16, 0.01, "dash")
            for z in (0.62, -0.08, -0.80, -1.12, -1.95):
                c.panel(z, 90, 0.26, 0.16, 0.015)
            c.text("LIFT", -0.08, 90, 0.026, pale, 0.7, cut=False)
            [c.panel(z, 270, 0.40, 0.28, 0.02) for z in (-0.35, -0.95, -2.05)]
            c.panel(1.0, 270, 0.30, 0.14, 0.015)
            last(c, 4)
        elif n == "duct":
            c = cv(base=(0.29, 0.30, 0.315), smooth=0.47)
            c.seam(0.16, 0.06, -1)
            c.panel(0.04, 270, 0.16, 0.28, 0.015)
            c.void(-1, 2.02)
        elif n == "dark":
            c = cv(base=VOID, smooth=0.2)
        elif n in ("strake", "tail"):
            c = cv(base=dark, smooth=0.45)
            c.finedge(k=0.7)
            c.panel(-0.14, 0.29, 0.5, 0.05, 0.008)
            c.panel(-2.24, 0.35, 0.12, 0.14, 0.01)
        else:
            c = cv(base=(0.22, 0.225, 0.235), smooth=0.5)
            c.wear += 0.3
        return c.finish()

    return m, paint, {"Body": R}


# ---------------------------------------------------------------- ASN4G
def asn4g():
    m = Model()
    R = "asn4g/model/Weapon-asn4g_Root_LOD0/ASN4G_Projectile/ASN4G_Visual/ASN4G"

    def s(z, bw, bot, w, ey, tw, top, rb=0.03, re=0.004, rt=0.12):
        return z, [(-bw, bot), (-w, ey), (-tw, top), (tw, top), (w, ey), (bw, bot)], [rb, re, rt, rt, re, rb], 3

    T = [
        (2.70, 0.002, 0, 0.0015),
        (2.60, 0.032, 0.006, 0.011),
        (2.48, 0.066, 0.011, 0.024),
        (2.265, 0.112, 0.021, 0.045),
        (2.049, 0.153, 0.030, 0.068),
        (1.833, 0.185, 0.037, 0.089),
        (1.618, 0.213, 0.043, 0.107),
        (1.402, 0.241, 0.048, 0.123),
        (1.0, 0.292, 0.056, 0.141),
        (0.60, 0.338, 0.064, 0.157),
        (0.20, 0.375, 0.072, 0.170),
        (-0.20, 0.399, 0.080, 0.182),
        (-0.60, 0.4125, 0.086, 0.194),
    ]
    F = [
        s(z, w * 0.42, -np.interp(z, [1.6, 2.7], [0.020, 0.001]), w, e, w * 0.52, t, 0.02, 0.003, 0.12 * min(1, w / 0.3))
        for z, w, e, t in T
    ] + [
        s(-0.80, 0.20, -0.02, 0.4125, 0.086, 0.215, 0.199, 0.02, 0.004, 0.12),
        "hard",
        s(-0.8005, 0.394, -0.149, 0.4125, 0.083, 0.215, 0.199, 0.035, 0.006, 0.12),
        s(-1.12, 0.345, -0.150, 0.407, 0.068, 0.212, 0.202, 0.055, 0.03, 0.12),
        s(-1.4, 0.325, -0.133, 0.400, 0.060, 0.205, 0.200, 0.055, 0.035, 0.12),
        s(-1.83, 0.305, -0.107, 0.391, 0.050, 0.195, 0.195, 0.05, 0.03, 0.11),
        s(-2.10, 0.285, -0.085, 0.375, 0.050, 0.180, 0.188, 0.04, 0.02, 0.09),
        s(-2.50, 0.24, -0.030, 0.330, 0.055, 0.150, 0.160, 0.02, 0.008, 0.05),
        "hard",
        s(-2.5005, 0.002, 0.06, 0.003, 0.065, 0.002, 0.07, 0.001, 0.001, 0.001),
    ]
    m.loft("Body", F, "body")
    K = lambda z, w, b, r=0.03: box(z, w, 0.02, b, [r, 0.004, 0.004, r], 0, 4)
    m.loft(
        "Body",
        [
            K(2.62, 0.004, -0.012, 0.003),
            K(2.48, 0.022, -0.030, 0.014),
            K(2.265, 0.042, -0.056, 0.022),
            K(2.049, 0.056, -0.071, 0.03),
            K(1.833, 0.068, -0.087, 0.035),
            K(1.40, 0.088, -0.104, 0.04),
            K(0.97, 0.100, -0.113, 0.045),
            K(0.54, 0.108, -0.119, 0.045),
            K(0.10, 0.112, -0.134, 0.045),
            K(-0.40, 0.112, -0.141, 0.045),
            K(-0.88, 0.112, -0.150, 0.045),
        ],
        "keel",
    )
    q = None
    for x in (-1, 1):
        d = lambda z, a, b, t, bt, r=0.035: (
            z,
            [(-b, bt), (-b - 0.01, t), (-a, t), (-a, bt)],
            [r, 0.010, 0.010, 0.018],
            4,
        )  # the left one; its twin is mirrored
        M = np.diag([1.0 if x < 0 else -1.0, 1, 1, 1])
        q = m.loft(
            "Body",
            [
                d(-0.45, 0.152, 0.30, 0.040, -0.118),
                "hard",
                d(0.045, 0.143, 0.338, 0.052, -0.128),
                "hard",
                d(0.05, 0.136, 0.346, 0.060, -0.135),
                "hard",
                d(0.0495, 0.136, 0.346, 0.060, -0.135),
                d(-0.10, 0.135, 0.362, 0.063, -0.137),
                d(-0.45, 0.135, 0.385, 0.070, -0.142),
                d(-0.86, 0.135, 0.392, 0.078, -0.149),
            ],
            "duct",
            share=q,
            move=M,
        )

        def f(v):
            k = np.clip((v[:, 2] + 0.45) / 0.5, 0, 1)
            v[:, 2] += 2.25 * np.clip(np.abs(v[:, 0]) - 0.136, 0, 0.21) * k
            return v

        bend(m, "Body", f)
    m.loft("Body", [box(-0.45, 0.30, 0.05, -0.12, 0.01), "hard", box(-0.4505, 0.001, 0, -0.002, 0.0004)], "dark", plain=True)
    m.loft(
        "Body",
        [
            box(-2.30, 0.137, 0.172, -0.055, 0.03, 0, 3),
            box(-2.697, 0.137, 0.158, -0.052, 0.03, 0, 3),
            "hard",
            box(-2.697, 0.118, 0.140, -0.035, 0.04, 0, 3),
            "hard",
            box(-2.45, 0.095, 0.118, -0.012, 0.04, 0, 3),
            "hard",
            box(-2.4505, 0.001, 0.054, 0.052, 0.0004, 0, 3),
        ],
        "nozzle",
        plain=True,
    )
    m.loft(
        "Body",
        [circle(-2.45, 0.050, 0.053, 0, 3), circle(-2.62, 0.040, 0.053, 0, 3), "hard", circle(-2.675, 0.010, 0.053, 0, 3)],
        "plug",
        plain=True,
    )
    t = u = p = w = None
    for x in (-1, 1):
        t = m.fin(
            "Body",
            [(0, -1.885, -2.60, 0.024), (0.06, -1.965, -2.645, 0.022), (0.385, -2.245, -2.478, 0.010)],
            180 - 43 if x < 0 else 43,
            share=t,
            at=(x * 0.292, 0.180),
            name="tail",
            cap=2,
        )
        u = m.fin(
            "Body",
            [(0, -1.970, -2.610, 0.024), (0.05, -2.02, -2.645, 0.022), (0.285, -2.160, -2.400, 0.010)],
            180 + 44 if x < 0 else -44,
            share=u,
            at=(x * 0.372, -0.040),
            name="tail",
            cap=2,
        )
        p = m.fin(
            "Body",
            [
                (0.128, -2.35, -2.60, 0.040),
                (0.205, -2.35, -2.698, 0.030),
                (0.268, -2.35, -2.58, 0.028),
                (0.318, -2.35, -2.655, 0.022),
                (0.335, -2.35, -2.61, 0.018),
            ],
            180 if x < 0 else 0,
            share=p,
            at=(0, 0.062),
            name="teeth",
            le=0.05,
            te=0.3,
            cap=1,
        )
    base = (0.50, 0.51, 0.52)
    low = (0.34, 0.35, 0.365)
    dark = (0.225, 0.235, 0.25)

    def paint(i, cv):
        n = i.name
        if n == "body":
            c = cv(base=base, smooth=0.48)
            Y = c.P[..., 1]
            W = np.abs(c.P[..., 0])
            mx = np.maximum(W.max(0), 0.001)
            ed = np.interp(c.Z[0], [-2.5, -1.8, -0.8, 0.2, 1.4, 2.7], [0.055, 0.05, 0.08, 0.072, 0.048, 0])
            c.put(c.aa(Y - ed + 0.003), low)
            c.zone(2.20, 9, (0.21, 0.215, 0.225), 0.52)
            c.zone(2.60, 9, (0.44, 0.43, 0.41), 0.5, 0.3)
            c.seam(2.20)
            c.put(c.aa(mx - W - 0.022) * (Y > ed - 0.004) * (c.Z > -0.8) * (c.Z < 2.2), (0.27, 0.275, 0.29), 1)
            c.band(1.52, 0.06)
            c.seam(1.61, 0.09, 1)
            c.seam(1.43, 0.09, -1)
            c.band(-1.58, 0.05, (0.17, 0.175, 0.185))
            c.seam(-1.66, 0.09, -1)
            c.seam(-1.50, 0.09, 1)
            c.seam(-1.08, 0.09, -1)
            c.seam(0.70)
            c.seam(-0.18)
            for a in (1, 0):
                S = lambda v: side(a, v)
                c.text("ASN4G", 1.10, S(24), 0.060)
                c.triangle(0.84, S(24), 0.07)
                c.panel(0.42, S(22), 0.30, 0.16, 0.02)
                c.label(0.42, S(22), 0.06, 0.04)
                c.panel(-0.50, S(20), 0.34, 0.18, 0.02)
                c.text("NO STEP", -0.50, S(20), 0.028, INK, 0.7)
                c.panel(-1.28, S(24), 0.22, 0.18, 0.02)
                c.crossbox(-1.28, S(24), 0.05)
                c.panel(-1.80, S(28), 0.16, 0.14, 0.02)
                c.panel(-1.28, S(-12), 0.22, 0.10, 0.012)
                c.arrow(-1.28, S(-12), 0.05)
                c.panel(-1.30, S(-42), 0.26, 0.20, 0.02)
                c.panel(-1.95, S(-40), 0.30, 0.18, 0.02)
                c.crossbox(-1.30, S(-42), 0.05)
            for z in (0.36, -0.36):
                c.panel(z, 90, 0.16, 0.14, 0.012, "plate", (0.42, 0.43, 0.44))
                c.text("LIFT", z + 0.15, 90, 0.022, INK, 0.7, cut=False)
            for z in (1.15, -0.82, -1.30):
                c.panel(z, 90, 0.22, 0.13, 0.015)
        elif n == "keel":
            c = cv(base=low, smooth=0.47)
            c.zone(2.20, 9, (0.21, 0.215, 0.225), 0.52)
            c.band(1.52, 0.06)
            c.seam(2.20)
            c.seam(0.70, 0.06)
            c.seam(1.61)
            c.seam(1.43)
            c.panel(0.35, 270, 0.36, 0.12, 0.015)
            c.panel(1.05, 270, 0.30, 0.10, 0.012)
            c.crossbox(1.05, 270, 0.045)
            c.panel(-0.35, 270, 0.40, 0.13, 0.015)
            c.text("CLEAR", -0.35, 270, 0.026, (0.6, 0.6, 0.6), 0.7)
        elif n == "duct":
            c = cv(base=(0.44, 0.45, 0.465), smooth=0.47)
            c.put(c.aa(c.P[..., 1] + 0.115), low)
            c.void(-1, 2.02)
            c.seam(-0.12, 0.06, -1)
            c.slots(-0.36, 180, 0.15, 0.045, 5)
            c.panel(-0.36, 180, 0.20, 0.08, 0.01)
            c.panel(-0.66, 180, 0.20, 0.10, 0.012)
            c.crossbox(-0.66, 180, 0.04)
            c.panel(-0.45, 270, 0.46, 0.16, 0.02)
        elif n in ("dark",):
            c = cv(base=VOID, smooth=0.2)
        elif n == "nozzle":
            c = cv(base=(0.33, 0.325, 0.32), smooth=0.5)
            c.me[:] = 0.5
            c.seam(-2.56, 0.06, -1)
            c.void(2.98)
        elif n == "plug":
            c = cv(base=(0.26, 0.25, 0.24), smooth=0.5)
            c.me[:] = 0.7
        elif n == "teeth":
            c = cv(base=(0.36, 0.37, 0.385), smooth=0.47)
            c.finedge(k=0.6)
        else:
            c = cv(base=dark, smooth=0.45)
            c.finedge(k=0.7)
            c.panel(-2.30, 0.15, 0.24, 0.13, 0.015)
        return c.finish()

    return m, paint, {"Body": R}


ALL = dict(agm158=agm158, rbs15=rbs15, p500=p500, yj15e=yj15e, p270=p270, brahmos=brahmos, stratus=stratus, asn4g=asn4g)
