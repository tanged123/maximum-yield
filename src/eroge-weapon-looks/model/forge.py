"""Shapes and paint for weapons: lofted bodies and plate fins, each with its own place on one sheet, painted in metres.

Axes are Unity's: x right, y up, z forward. Lengths are metres; heights of the relief are millimetres."""

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy.interpolate import PchipInterpolator

SS = 2  # the paint is drawn at twice the size of the sheet and then halved
FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"

# ---- cross-sections: a polygon with rounded corners, from the middle of the belly over the left side and the top ----


def section(corners, radii, k=6):
    c = np.array(corners, float)
    m = len(c)
    radii = np.broadcast_to(radii, m)
    P = []
    N = []
    for i in range(m):
        a, b, d = c[i - 1], c[i], c[(i + 1) % m]
        e1 = a - b
        e2 = d - b
        l1 = np.hypot(*e1)
        l2 = np.hypot(*e2)
        e1 = e1 / max(l1, 1e-9)
        e2 = e2 / max(l2, 1e-9)
        half = np.arccos(np.clip(e1 @ e2, -1, 1)) / 2
        r = max(min(radii[i], 0.5 * min(l1, l2) * np.tan(half) * 1.0), 1e-5)
        t = r / np.tan(half)
        mid = (e1 + e2) / max(np.hypot(*(e1 + e2)), 1e-9)
        o = b + mid * r / np.sin(half)
        s = b + e1 * t
        f = b + e2 * t
        a0 = np.arctan2(*(s - o)[::-1])
        a1 = np.arctan2(*(f - o)[::-1])
        da = (a1 - a0 + np.pi) % (2 * np.pi) - np.pi
        for q in np.linspace(0, 1, k + 1):
            u = np.array([np.cos(a0 + da * q), np.sin(a0 + da * q)])
            P.append(o + u * r)
            N.append(u)
    P = np.array(P)
    N = np.array(N)
    w = (P[0] + P[-1]) / 2
    n = N[0] + N[-1]
    n = n / np.hypot(*n)
    return np.vstack([w, P, w]), np.vstack([n, N, n])


def circle(z, r, y=0.0, x=0.0, k=6):
    return z, [(x - r, y - r), (x - r, y + r), (x + r, y + r), (x + r, y - r)], r, k


def box(z, w, top, bot, r, x=0.0, k=2):
    """A rounded box, w is half its width; r one radius or four: belly left, top left, top right, belly right."""
    return z, [(x - w, bot), (x - w, top), (x + w, top), (x + w, bot)], r, k


def fine(stations, n=3):
    """the same shape with n times as many cross-sections, on smooth curves, so that no corner shows in the outline"""
    z = np.array([q[0] for q in stations], float)
    at = np.unique(np.concatenate([np.linspace(a, b, n + 1) for a, b in zip(z, z[1:])]))[::-1]
    curve = lambda k: PchipInterpolator(z[::-1], np.array([q[k] for q in stations], float)[::-1])(at)
    return [(float(a), c.tolist(), r.tolist(), stations[0][3]) for a, c, r in zip(at, curve(1), curve(2))]


class Island:
    """One rectangle on the sheet. Z: metres forward, A: metres along the surface across, P: the place in space."""

    def __init__(s, w, h, make, dens=1.0):
        s.w, s.h, s.make, s.dens = w, h, make, dens
        s.kind = "body"
        s.name = ""


class Model:
    def __init__(s):
        s.parts = {}
        s.islands = []

    def add(s, part, V, N, uv, T, isl, first=True, one=False):
        """uv in metres on the island, y upward"""
        n = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]])
        L = np.linalg.norm(n, axis=1)
        ok = L > 1e-10
        T = T[ok]
        n = n[ok]
        side = (n * N[T].sum(1)).sum(1)
        flip = side < 0
        T = T.copy()
        if one:
            T = T[:, ::-1] if side.sum() < 0 else T  # a loft is one sheet: all of it faces the same way
        else:
            T[flip] = T[flip][:, ::-1]
        s.parts.setdefault(part, []).append(dict(v=V, n=N, uv=uv, t=T, isl=isl, first=first))

    def loft(s, part, stations, name="", dens=1.0, share=None, move=None, plain=False):
        """Skin over cross-sections, from the nose backwards. 'hard' between two of them starts a new face."""
        st = []
        hard = set()
        for q in stations:
            if q == "hard":
                hard.add(len(st))
                st.append(st[-1])
            else:
                st.append(q)
        S = [section(q[1], q[2], q[3]) for q in st]
        P = np.array([a for a, _ in S])
        n2 = np.array([b for _, b in S])
        z = np.array([q[0] for q in st], float)
        keep = np.r_[True, np.linalg.norm(np.diff(P, axis=1), axis=2).max(0) > 1e-5]
        keep[-1] = True
        if not keep[:-1].all():  # two points in one place: drop the first, but never the seam
            keep[0] = True
        P = P[:, keep]
        n2 = n2[:, keep]
        m = P.shape[1]
        V = np.dstack([P, np.repeat(z[:, None], m, 1)])
        for i, q in enumerate(st):  # a cross-section may lean: its fifth entry gives the z of each of its points
            if len(q) > 4:
                V[i, :, 2] = q[4](P[i, :, 0], P[i, :, 1])
        d = np.zeros_like(V)
        k = len(st)
        for i in range(k):
            a = i if (i in hard or i == 0) else i - 1
            b = i if (i + 1 in hard or i == k - 1) else i + 1
            if a != i and b != i:  # weigh by nearness, so that long flat stretches stay flat
                e1 = V[i] - V[a]
                e2 = V[b] - V[i]
                l1 = np.linalg.norm(e1, axis=1, keepdims=True).clip(1e-9)
                l2 = np.linalg.norm(e2, axis=1, keepdims=True).clip(1e-9)
                d[i] = e1 / l1 / l1 + e2 / l2 / l2
            else:
                d[i] = V[b] - V[a]
        Tr = np.dstack([-n2[..., 1], n2[..., 0], np.zeros(n2.shape[:2])])
        N = np.cross(d, Tr)
        N /= np.linalg.norm(N, axis=2, keepdims=True).clip(1e-12)
        bad = np.linalg.norm(N, axis=2) < 0.5
        N[bad] = np.dstack([n2, np.zeros(n2.shape[:2])])[bad]
        # the nose of the loft looks forward: a cylinder walked backwards has to look outward
        size = np.linalg.norm(P - P.mean(1, keepdims=True), axis=2).mean(1)
        if (N[..., :2] * n2).sum(2)[size > 0.97 * size.max()].sum() < 0:
            N = -N
        for h in hard:  # where a step fades out, the skin runs on smoothly
            if h + 1 < k:
                q = np.linalg.norm(V[h + 1] - V[h - 1], axis=1) < 0.012
                w = N[h - 1][q] + N[h + 1][q]
                w /= np.linalg.norm(w, axis=1, keepdims=True).clip(1e-9)
                ok = (N[h - 1][q] * N[h + 1][q]).sum(1) > 0.8
                i = np.where(q)[0][ok]
                N[h - 1][i] = N[h + 1][i] = w[ok]
        u = np.r_[0, np.cumsum(np.linalg.norm(np.diff(V, axis=0), axis=2).max(1))]
        seg = np.linalg.norm(np.diff(P, axis=1), axis=2)
        per = seg.sum(1)
        f = (seg[per > 1e-6] / per[per > 1e-6][:, None] * per[per > 1e-6][:, None]).sum(0)
        f = np.r_[0, np.cumsum(f) / f.sum()]
        H = per.max()
        arc = np.concatenate([np.zeros((k, 1)), np.cumsum(seg, 1)], 1)
        uv = np.dstack([np.repeat(u[:, None], m, 1), np.repeat(f[None] * H, k, 0)])
        i, j = np.meshgrid(np.arange(k - 1), np.arange(m - 1), indexing="ij")
        q = (i * m + j).ravel()
        T = np.vstack([np.c_[q, q + 1, q + m], np.c_[q + 1, q + m + 1, q + m]])
        W = V if move is None else V @ move[:3, :3].T + move[:3, 3]
        NW = N if move is None else N @ np.linalg.inv(move[:3, :3])
        if share is None:

            def make(X, Y):
                gi = np.interp(X, u + np.arange(k) * 1e-7, np.arange(k))
                gj = np.interp(Y, f * H, np.arange(m))
                a = np.floor(gi).astype(int).clip(0, k - 2)
                b = np.floor(gj).astype(int).clip(0, m - 2)
                r = (gi - a)[None, :]
                c = (gj - b)[:, None]

                def g(F):
                    F = F.reshape(k, m, -1)
                    return (
                        ((1 - r) * (1 - c))[..., None] * F[a][:, b].swapaxes(0, 1)
                        + (r * (1 - c))[..., None] * F[a + 1][:, b].swapaxes(0, 1)
                        + ((1 - r) * c)[..., None] * F[a][:, b + 1].swapaxes(0, 1)
                        + (r * c)[..., None] * F[a + 1][:, b + 1].swapaxes(0, 1)
                    )

                p = g(V).astype("f4")
                return p[..., 2], g(arc)[..., 0].astype("f4"), p, g(N).astype("f4")

            share = Island(u[-1], H, make, dens)
            share.sta = lambda X: np.interp(X, u + np.arange(k) * 1e-7, np.arange(k))
            share.kind = "plain" if plain else "body"
            share.name = name
            s.islands.append(share)
            first = True
        else:
            first = False
        s.add(part, W.reshape(-1, 3), NW.reshape(-1, 3), uv.reshape(-1, 2), T, share, first, True)
        return share

    def fin(s, part, spans, angle, at=(0.0, 0.0), name="fin", dens=1.0, share=None, le=0.13, te=0.2, cap=True):
        """A plate with bevelled edges. spans: (distance from 'at', front z, rear z, thickness), root first; angle in degrees, 0 is right, 90 up."""
        a = np.radians(angle)
        d = np.array([np.cos(a), np.sin(a), 0])
        t = np.array([-np.sin(a), np.cos(a), 0])
        o = np.array([*at, 0.0])
        sp = np.array(spans, float)
        c = np.abs(sp[:, 1] - sp[:, 2])
        cm = c.max()
        zs = np.stack([sp[:, 1], sp[:, 1] - np.minimum(le * cm, 0.4 * c), sp[:, 2] + np.minimum(te * cm, 0.4 * c), sp[:, 2]], 1)
        hz = np.stack([np.full(len(sp), 0.0012), sp[:, 3] / 2, sp[:, 3] / 2, np.full(len(sp), 0.0015)], 1)
        zmax = sp[:, 1].max()
        zmin = sp[:, 2].min()
        r0, r1 = sp[0, 0], sp[-1, 0]
        if share is None:
            out = np.array([(q[1], q[0]) for q in sp] + [(q[2], q[0]) for q in sp[::-1]])

            def make(X, Y):
                Z = np.repeat((zmax - X)[None], len(Y), 0)
                R = np.repeat((r0 + Y)[:, None], len(X), 1)
                return Z.astype("f4"), R.astype("f4"), None, None

            share = Island(zmax - zmin, r1 - r0, make, dens)
            share.kind = "fin"
            share.out = out
            share.name = name
            share.edges = (sp, zs)
            s.islands.append(share)
            first = True
        else:
            first = False
        V = []
        N = []
        UV = []
        T = []

        def quad(p):
            p = np.array(p)
            q = np.array([o + d * r + t * h + np.array([0, 0, z]) for z, r, h in p])
            n = np.cross(q[2] - q[0], q[3] - q[1])
            n = n / max(np.linalg.norm(n), 1e-12)
            b = len(V)
            sd = np.sign(p[:, 2].sum()) or 1
            n = n if (n @ t) * sd > 0 else -n
            V.extend(q)
            N.extend([n] * 4)
            UV.extend([(zmax - z, r - r0) for z, r, _ in p])
            T.extend([(b, b + 1, b + 2), (b, b + 2, b + 3)])

        for sd in (1, -1):
            for i in range(len(sp) - 1):
                for j in range(3):
                    quad(
                        [
                            (zs[i, j], sp[i, 0], sd * hz[i, j]),
                            (zs[i + 1, j], sp[i + 1, 0], sd * hz[i + 1, j]),
                            (zs[i + 1, j + 1], sp[i + 1, 0], sd * hz[i + 1, j + 1]),
                            (zs[i, j + 1], sp[i, 0], sd * hz[i, j + 1]),
                        ]
                    )
        for i, sgn in (((len(sp) - 1), 1),) + (((0, -1),) if cap == 2 else ()):
            for j in range(3):
                b = len(V)
                q = [(zs[i, j], hz[i, j]), (zs[i, j], -hz[i, j]), (zs[i, j + 1], -hz[i, j + 1]), (zs[i, j + 1], hz[i, j + 1])]
                V.extend([o + d * sp[i, 0] + t * h + np.array([0, 0, z]) for z, h in q])
                N.extend([d * sgn] * 4)
                UV.extend([(zmax - z, (sp[i, 0] - r0) * 0.985) for z, h in q])
                T.extend([(b, b + 1, b + 2), (b, b + 2, b + 3)])
        s.add(part, np.array(V), np.array(N), np.array(UV), np.array(T), share, first)
        return share

    def pack(s, W, H, pad=4):
        """Finds the largest scale (pixels a metre) at which everything fits"""

        def fit(p):
            I = sorted(s.islands, key=lambda i: -i.h * i.dens)
            free = [(0, 0, W, H)]
            out = {}
            for i in I:
                w = int(np.ceil(i.w * p * i.dens)) + 2 * pad
                h = int(np.ceil(i.h * p * i.dens)) + 2 * pad
                c = [(min(fw - w, fh - h), k) for k, (x, y, fw, fh) in enumerate(free) if fw >= w and fh >= h]
                if not c:
                    return None
                k = min(c)[1]
                x, y, fw, fh = free.pop(k)
                out[id(i)] = (x + pad, y + pad, w - 2 * pad, h - 2 * pad)
                if fw - w > fh - h:
                    free += [(x + w, y, fw - w, fh), (x, y + h, w, fh - h)]
                else:
                    free += [(x + w, y, fw - w, h), (x, y + h, fw, fh - h)]
            return out

        a, b = 20.0, 3000.0
        for _ in range(30):
            c = (a + b) / 2
            if fit(c):
                a = c
            else:
                b = c
        s.ppm = a
        s.W, s.H = W, H
        r = fit(a)
        for i in s.islands:
            i.rect = r[id(i)]

    def mesh(s, part, M=np.eye(4)):
        """Joined points of a part in the space of its own object, whose place in the weapon is M"""
        V = []
        N = []
        U = []
        T = []
        n = 0
        I = np.linalg.inv(M)
        for p in s.parts[part]:
            x, y, w, h = p["isl"].rect
            i = p["isl"]
            V.append(p["v"])
            q = p["n"] @ M[:3, :3]
            N.append(q / np.linalg.norm(q, axis=1, keepdims=True).clip(1e-9))
            U.append(np.c_[(x + p["uv"][:, 0] / i.w * w) / s.W, 1 - (y + h - p["uv"][:, 1] / i.h * h) / s.H])
            T.append(p["t"] + n)
            n += len(p["v"])
        V, N, U, T = map(np.concatenate, (V, N, U, T))
        if np.linalg.det(M[:3, :3]) < 0:
            T = T[:, ::-1]
        # points count as one when they are in the same place in the weapon, whatever scale the object has
        K = np.round(np.c_[V * 2e4, N * 200, U * 2e4]).astype(np.int64)
        _, a, inv = np.unique(K, axis=0, return_index=True, return_inverse=True)
        T = inv.reshape(-1)[T]
        T = T[(T[:, 0] != T[:, 1]) & (T[:, 1] != T[:, 2]) & (T[:, 0] != T[:, 2])]
        use = np.unique(T)
        back = np.zeros(len(a), int)
        back[use] = np.arange(len(use))
        a = a[use]
        return dict(v=(V[a] @ I[:3, :3].T + I[:3, 3]).astype("f4"), n=N[a].astype("f4"), uv=U[a].astype("f4"), t=[back[T]], name=part)


# ---- paint ----

GREY = (0.46, 0.465, 0.475)
DARK = (0.17, 0.175, 0.185)
YELLOW = (0.86, 0.64, 0.12)
BROWN = (0.43, 0.23, 0.13)
WHITE = (0.78, 0.78, 0.77)
INK = (0.16, 0.165, 0.17)
RED = (0.62, 0.13, 0.10)
STEEL = (0.46, 0.44, 0.42)


def noise(shape, cell, seed):
    """soft noise, -1 to 1; cell is (rows, columns) in pixels"""
    r = np.random.default_rng(seed)
    h, w = shape
    c = (max(2, int(h / cell[0]) + 2), max(2, int(w / cell[1]) + 2))
    im = Image.fromarray((r.random(c) * 255).astype("u1"))
    return np.asarray(im.resize((w, h), Image.BICUBIC), "f4") / 127.5 - 1


# How much shows on a stealthy skin: enough to look built, and never a bolt. The owner picked this level between a bare and a busy one.
LINE = 0.48  # how much darker a joint is
GROOVE = 0.70  # its depth
TAPE = 0.075  # how much lighter the strip of absorbent tape along it is
TONE = 1.6  # how far the sections of the body differ
WEAR = 0.70  # soft streaks and dust


def teeth(a, n):
    """a saw, 0 to 1, with n teeth on every unit of a"""
    return np.abs((a * n) % 1 * 2 - 1)


class Canvas:
    """One piece of the sheet, with the words to paint it. With stealth=True, for low-observable shapes, the same words give a skin
    without bolts, with the detail that LINE to WEAR set. Otherwise the age decides:
    "old" (Cold War) is bolted and worn, "modern" has bolts only at the seams and half the wear,
    "new" has faint seams, no bolts and hardly any wear."""

    def __init__(s, isl, ppm, seed, base=GREY, smooth=0.46, stealth=False, age="old"):
        s.stealth = stealth
        s.age = age
        s.line = 0.5 if age == "new" else 1  # how strong seams and hatches are
        x, y, w, h = isl.rect
        s.i = isl
        s.w, s.h = w * SS, h * SS
        s.px = 1 / (ppm * isl.dens * SS)
        s.seed = seed
        X = (np.arange(s.w) + 0.5) / s.w * isl.w
        Y = isl.h - (np.arange(s.h) + 0.5) / s.h * isl.h
        s.Z, s.A, s.P, s.N = isl.make(X, Y) if isl.kind == "fin" else isl.make(X, Y)
        sh = (s.h, s.w)
        s.c = np.empty(sh + (3,), "f4")
        s.c[:] = base
        s.ht = np.zeros(sh, "f4")
        s.me = np.zeros(sh, "f4")
        s.sm = np.full(sh, smooth, "f4")
        s.dirt = np.zeros(sh, "f4")
        s.wear = np.zeros(sh, "f4")
        s.S = np.ones((s.h, 1)) * isl.sta(X)[None] if isl.kind != "fin" else None  # which cross-section, for painting by place in the list
        if s.P is not None:
            s.ang = np.degrees(
                np.arctan2(
                    s.P[..., 1] - (s.P[..., 1].max(0) + s.P[..., 1].min(0)) / 2, s.P[..., 0] - (s.P[..., 0].max(0) + s.P[..., 0].min(0)) / 2
                )
            )

    def aa(s, d):
        return np.clip(0.5 - d / s.px, 0, 1)

    def void(s, a, b=99):
        """the black inside of a tube: everything between two cross-sections of the list ('hard' counts as one)"""
        s.put(((s.S > a) & (s.S < b)) * 1.0, (0.035, 0.035, 0.04), 1, 0.25, 0)

    def put(s, m, col=None, k=1.0, sm=None, me=None, ht=0.0, at=None):
        q = at or (slice(None), slice(None))
        mk = m * k
        if col is not None:
            s.c[q] += (np.array(col, "f4") - s.c[q]) * mk[..., None]
        if sm is not None:
            s.sm[q] += (sm - s.sm[q]) * mk
        if me is not None:
            s.me[q] += (me - s.me[q]) * mk
        if ht:
            s.ht[q] += m * ht

    # rings around the body
    def zone(s, z0, z1, col, sm=None, me=None, only=None):
        m = s.aa(np.maximum(s.Z - max(z0, z1), min(z0, z1) - s.Z))
        m = m if only is None else m * only
        s.put(m, col, 1, sm, me)

    def band(s, z, w=0.05, col=YELLOW, only=None):
        s.zone(z - w / 2, z + w / 2, col, 0.5, only=only)

    def seam(s, z, bolts=0, side=1, w=0.0035, depth=0.8, only=None, saw=0, amp=0.03):
        """a joint around the body; saw: its number of teeth, for stealthy skins"""
        o = 1 if only is None else only
        if saw:
            z = z + amp * (teeth(s.A / s.A.max(0).clip(1e-6), saw) - 0.5)
        m = s.aa(np.abs(s.Z - z) - max(w, s.px * 0.8) / 2) * o
        if s.stealth:
            s.joint(np.abs(s.Z - z), 0.018, o)
            s.dirt += np.exp(-np.clip(z - s.Z, 0, 9) / 0.10) * (s.Z < z) * 0.5 * o  # the airflow draws it backwards
            return
        s.put(m, [v * 0.35 for v in (0.3, 0.3, 0.3)], 0.8 * s.line, ht=-depth * s.line)
        s.dirt += np.exp(-np.abs(s.Z - z) / 0.02) * 0.5 * o
        s.wear += np.exp(-np.abs(s.Z - z) / 0.006) * 0.6 * o
        if bolts and s.age != "new":
            L = s.A.max(0)
            n = max(4, int(L.max() / bolts))
            a = (s.A / L.clip(1e-6) * n) % 1 - 0.5
            s.bolt(np.hypot(a * L / n, s.Z - (z + side * 0.018)), o)

    def joint(s, d, tape=0.0, only=1, at=None):
        """a joint in a stealthy skin, d metres away: a thin groove, with a strip of lighter tape on both sides"""
        q = at or (slice(None), slice(None))
        if tape:
            m = s.aa(d - tape) * only
            s.c[q] *= (1 + TAPE * m)[..., None]
            s.sm[q] -= 0.05 * m
            s.c[q] *= (1 - 0.35 * LINE * s.aa(np.abs(d - tape) - 0.5 * s.px) * only)[..., None]
        m = s.aa(d - max(0.003, s.px * 0.8) / 2) * only
        s.c[q] *= (1 - LINE * m)[..., None]
        s.ht[q] -= GROOVE * m

    def section(s, z0, z1, k, only=None):
        """a part of a stealthy body whose skin is k lighter (or darker) than the rest"""
        m = s.aa(np.maximum(s.Z - max(z0, z1), min(z0, z1) - s.Z)) * (1 if only is None else only)
        s.c *= (1 + k * TONE * m)[..., None]
        s.sm += k * 0.6 * TONE * m

    def hatch(s, z, ang, w, h, n=1, amp=0.028, tone=0.03):
        """a flush hatch in a stealthy skin, with n teeth on its front and rear ends"""
        t = s.at(z, ang, w + 0.08, h + 0.08)
        if t is None:
            return
        q, dx, dy = t
        d = np.maximum((np.abs(dx) - w / 2 + amp * teeth(dy / h + 0.5, n)) * 0.8, np.abs(dy) - h / 2)
        s.c[q] *= (1 + tone * TONE * s.aa(d))[..., None]
        s.sm[q] += 0.03 * s.aa(d)
        s.joint(np.abs(d), 0.010, 1, q)
        s.dirt[q] += np.exp(-np.abs(d) / 0.015) * 0.3

    def window(s, z, ang, w, h, col=(0.075, 0.08, 0.095)):
        """a sensor behind dark glass, or a flat aerial"""
        t = s.at(z, ang, w + 0.06, h + 0.06)
        if t is None:
            return
        q, dx, dy = t
        d = s.rbox(dx, dy, w, h, 0.4 * h)
        s.joint(np.abs(d - 0.012), 0, 1, q)
        s.put(s.aa(d), col, 0.92, 0.72, at=q)

    def slot(s, z, ang, w=0.11, h=0.022):
        """a narrow dark aerial, flush with the skin"""
        t = s.at(z, ang, w + 0.05, h + 0.05)
        if t is not None:
            q, dx, dy = t
            d = np.maximum((np.abs(dx) + np.abs(dy) - w / 2) * 0.7, np.abs(dy) - h / 2)
            s.put(s.aa(d - 0.004), [v * 0.7 for v in s.c.reshape(-1, 3).mean(0)], 0.8, at=q)
            s.put(s.aa(d), (0.07, 0.072, 0.08), 0.95, 0.65, at=q, ht=-0.8)

    def mark(s, z, ang, kind, col=None):
        """a small, pale technical marking"""
        col = col or [v * 0.62 for v in s.c.reshape(-1, 3).mean(0)]
        if kind == "label":
            s.label(z, ang, 0.034, 0.021, [v * 1.7 for v in s.c.reshape(-1, 3).mean(0)])
        elif kind == "box":
            s.crossbox(z, ang, 0.030, col)
        else:
            s.arrow(z, ang, 0.034, col)

    def bolt(s, d, o=1, r=0.0045):
        r = max(r, s.px * 1.6)
        s.put(s.aa(d - r) * o, (0.55, 0.55, 0.54), 0.55, 0.6, 0.6, ht=0.35)
        s.put(s.aa(np.abs(d - r) - s.px * 0.5) * o, (0.1, 0.1, 0.1), 0.45)

    # things at a place: z and an angle around the body (0 right, 90 top, 180 left); dx, dy as somebody looking at it sees them
    def at(s, z, ang, w, h):
        if s.i.kind == "fin":
            dx, dy = z - s.Z, s.A - ang
            right = False
        else:
            c = int(np.argmin(np.abs(s.Z[s.h // 2] - z)))
            e = np.abs((s.ang[:, c] - ang + 180) % 360 - 180)
            r = int(np.argmin(e))
            right = -89 < ang < 89
            sgn = -1 if right else 1
            dx = (z - s.Z) * sgn
            dy = (s.A - s.A[r : r + 1]) * sgn
        R = np.hypot(w, h) / 2 + 6 * s.px
        ok = (np.abs(dx) < R) & (np.abs(dy) < R)
        a = np.where(ok.any(1))[0]
        b = np.where(ok.any(0))[0]
        if not len(a) or not len(b):
            return None
        q = (slice(a[0], a[-1] + 1), slice(b[0], b[-1] + 1))
        return q, dx[q], dy[q]

    @staticmethod
    def rbox(dx, dy, w, h, r):
        r = min(r, w / 2, h / 2)
        a = np.abs(dx) - w / 2 + r
        b = np.abs(dy) - h / 2 + r
        return np.hypot(np.maximum(a, 0), np.maximum(b, 0)) + np.minimum(np.maximum(a, b), 0) - r

    def panel(s, z, ang, w, h, r=0.012, style="cut", col=None, bolts=True):
        t = s.at(z, ang, w + 0.06, h + 0.06)
        if t is None:
            return
        q, dx, dy = t
        d = s.rbox(dx, dy, w, h, r)
        lw = max(0.003, s.px * 0.9)
        if col is not None:
            s.put(s.aa(d), col, 1, at=q)
        if s.stealth:
            s.joint(np.abs(d), 0, 1, q)
        elif style == "cut":
            s.put(s.aa(np.abs(d) - lw / 2), (0.1, 0.1, 0.105), 0.75 * s.line, at=q, ht=-0.8 * s.line)
            s.dirt[q] += np.exp(-np.abs(d) / 0.012) * 0.35
            s.wear[q] += np.exp(-np.abs(d) / 0.005) * 0.5
            if bolts and s.age == "old" and min(w, h) > 0.045:
                e = 0.012
                for sx in (-1, 1):
                    for sy in (-1, 1):
                        s.dot(q, dx - sx * (w / 2 - e), dy - sy * (h / 2 - e))
                n = int(w / 0.07)
                for i in range(1, n):
                    for sy in (-1, 1):
                        s.dot(q, dx + w / 2 - e - i * (w - 2 * e) / n, dy - sy * (h / 2 - e))
        elif style == "plate":
            s.put(np.clip(0.5 - d / 0.004, 0, 1), None, ht=2.2, at=q)
            s.put(s.aa(np.abs(d) - lw / 2), (0.08, 0.08, 0.085), 0.6, at=q)
        elif style == "sunk":
            s.put(np.clip(0.5 - d / 0.004, 0, 1), (0.06, 0.06, 0.065), 0.85, 0.3, ht=-4, at=q)
        elif style == "line":
            s.put(s.aa(np.abs(d) - lw / 2), INK if np.mean(s.c[q]) > 0.3 else (0.5, 0.5, 0.5), 0.7, at=q)
        elif style == "dash":
            s.put(
                s.aa(np.abs(d) - lw / 2) * (((dx + dy) / 0.03) % 1 < 0.6), INK if np.mean(s.c[q]) > 0.3 else (0.55, 0.55, 0.55), 0.8, at=q
            )

    def dot(s, q, dx, dy, r=0.0035):
        if s.stealth or s.age == "new":
            return
        r = max(r, s.px * 1.4)
        d = np.hypot(dx, dy)
        s.put(s.aa(d - r), (0.52, 0.52, 0.51), 0.6, 0.6, 0.5, ht=0.3, at=q)
        s.put(s.aa(np.abs(d - r) - s.px * 0.4), (0.1, 0.1, 0.1), 0.4, at=q)

    def text(s, txt, z, ang, size, col=INK, k=0.9, gap=0.12, cut=True, wide=1.12):
        """size: height of a capital"""
        f = ImageFont.truetype(FONT, 160)
        X = 0
        g = []
        for ch in txt:
            w = f.getlength(ch)
            im = Image.new("L", (int(w) + 8, 200), 0)
            d = ImageDraw.Draw(im)
            d.text((4, 20), ch, 255, font=f)
            if cut and ch in "0689OQABDGPR4CS":
                m = im.width // 2 + (6 if ch in "BDPR" else 0)
                d.rectangle((m - 6, 0, m + 6, 200), 0)
            g.append((X, im))
            X += w + 160 * gap
        im = Image.new("L", (int(X) + 8, 200), 0)
        for x, i in g:
            im.paste(i, (int(x), 0), i)
        a = np.asarray(im, "f4") / 255
        top = 56
        cap = 117
        u = size / cap
        W = im.width * u * wide
        t = s.at(z, ang, W, size * 1.3)
        if t is None:
            return W
        q, dx, dy = t
        xi = dx / wide / u + im.width / 2 - 0.5
        yi = -dy / u + top + cap / 2 - 0.5
        ok = (xi >= 0) & (xi < im.width - 1) & (yi >= 0) & (yi < 199)
        lvl = max(1, int(s.px / u / 1.2))
        if lvl > 1:
            b = np.asarray(im.resize((max(1, im.width // lvl), max(1, 200 // lvl)), Image.BOX), "f4") / 255
            a = b
            xi = xi / lvl
            yi = yi / lvl
            ok &= (xi < a.shape[1] - 1) & (yi < a.shape[0] - 1)
        x0 = np.where(ok, xi, 0).astype(int)
        y0 = np.where(ok, yi, 0).astype(int)
        fx = np.where(ok, xi - x0, 0)
        fy = np.where(ok, yi - y0, 0)
        m = (
            (1 - fx) * (1 - fy) * a[y0, x0] + fx * (1 - fy) * a[y0, x0 + 1] + (1 - fx) * fy * a[y0 + 1, x0] + fx * fy * a[y0 + 1, x0 + 1]
        ) * ok
        s.put(m, col, k, at=q)
        return W

    def lines(s, txts, z, ang, size, col=INK, k=0.7, step=1.75):
        for i, x in enumerate(txts):
            t = s.at(z, ang, 0.01, 0.01)
            if t is None:
                return
            s.text(x, z, s.shift(z, ang, ((len(txts) - 1) / 2 - i) * size * step), size, col, k, cut=False)

    def shift(s, z, ang, up):
        """the angle a little higher, as seen by the onlooker"""
        if s.i.kind == "fin":
            return ang + up
        c = int(np.argmin(np.abs(s.Z[s.h // 2] - z)))
        e = np.abs((s.ang[:, c] - ang + 180) % 360 - 180)
        r = int(np.argmin(e))
        sg = -1 if -89 < ang < 89 else 1
        j = int(np.argmin(np.abs(s.A[:, c] - s.A[r, c] - up * sg)))
        return float(s.ang[j, c])

    def crossbox(s, z, ang, a=0.05, col=INK):
        t = s.at(z, ang, a * 1.5, a * 1.5)
        if t is None:
            return
        q, dx, dy = t
        lw = max(a * 0.08, s.px)
        d = s.rbox(dx, dy, a, a, 0.001)
        i = s.aa(d)
        s.put(np.maximum(s.aa(np.abs(d) - lw / 2), i * s.aa(np.minimum(np.abs(dx - dy), np.abs(dx + dy)) * 0.7 - lw / 2)), col, 0.85, at=q)

    def triangle(s, z, ang, a=0.05, col=YELLOW, ink=INK, up=1):
        t = s.at(z, ang, a * 1.6, a * 1.6)
        if t is None:
            return
        q, dx, dy = t
        dy = dy * up
        d = np.maximum(np.abs(dx) * 0.866 + dy * 0.5, -dy) - a * 0.29
        s.put(s.aa(d), col, 0.95, at=q)
        s.put(s.aa(np.abs(d + a * 0.05) - max(a * 0.03, s.px * 0.5)), ink, 0.9, at=q)
        s.put(s.aa(np.maximum(np.abs(dx) - a * 0.035, np.abs(dy - a * 0.02) - a * 0.12)), ink, 0.9, at=q)

    def label(s, z, ang, w=0.05, h=0.03, col=WHITE):
        t = s.at(z, ang, w * 1.4, h * 1.4)
        if t is None:
            return
        q, dx, dy = t
        s.put(s.aa(s.rbox(dx, dy, w, h, 0.002)), col, 0.9, 0.35, at=q)
        r = np.random.default_rng(int(abs(z * 1e4)) + s.seed)
        for i in range(3):
            e = r.uniform(0.45, 0.85)
            s.put(
                s.aa(np.maximum(np.abs(dx + w * (0.42 - e * 0.42)) - w * e * 0.42, np.abs(dy - h * (0.26 - 0.26 * i)) - h * 0.055)),
                INK,
                0.7,
                at=q,
            )

    def arrow(s, z, ang, a=0.04, col=INK, turn=0):
        t = s.at(z, ang, a * 1.6, a * 1.6)
        if t is None:
            return
        q, dx, dy = t
        b = np.radians(turn)
        x, y = dx * np.cos(b) + dy * np.sin(b), -dx * np.sin(b) + dy * np.cos(b)
        d1 = np.maximum(np.abs(x) - a * 0.09, np.abs(y + a * 0.2) - a * 0.3)
        d2 = np.maximum(np.abs(x) * 0.75 + (y - a * 0.1) * 0.66 - a * 0.3, -(y - a * 0.05))
        s.put(s.aa(np.minimum(d1, d2)), col, 0.85, at=q)

    def stripes(s, z, ang, w, h, n=5, col=INK):
        t = s.at(z, ang, w, h)
        if t is None:
            return
        q, dx, dy = t
        p = w / n
        m = s.aa(s.rbox(dx, dy, w, h, 0.001))
        s.put(m * (((dx + dy * 0.6) / p) % 1 < 0.5), col, 0.8, at=q)

    def slots(s, z, ang, w, h, n=5):
        for i in range(n):
            s.panel(z + (i - (n - 1) / 2) * w / n, ang, w / n * 0.5, h, 0.003, "sunk")

    def long(s, ang, z0, z1, bolts=0.09, depth=0.7):
        """a seam along the body"""
        z = (z0 + z1) / 2
        t = s.at(z, ang, abs(z1 - z0), 0.06)
        if t is None:
            return
        q, dx, dy = t
        L = abs(z1 - z0)
        i = np.abs(dx) < L / 2
        if s.stealth:
            s.joint(np.abs(dy), 0.014, i, q)
            return
        s.put(s.aa(np.abs(dy) - max(0.003, s.px * 0.9) / 2) * i, (0.1, 0.1, 0.105), 0.75 * s.line, at=q, ht=-depth * s.line)
        s.dirt[q] += np.exp(-np.abs(dy) / 0.012) * 0.3 * i
        if bolts and s.age != "new" and not s.stealth:
            d = np.hypot((dx / bolts % 1 - 0.5) * bolts, dy - 0.014)
            s.put(s.aa(d - max(0.0035, s.px * 1.4)) * i, (0.52, 0.52, 0.51), 0.55, 0.6, 0.5, ht=0.3, at=q)

    def finish(s, wear=1.0, grime=1.0, tone=1.0, chip=(0.60, 0.60, 0.58)):
        if s.stealth:
            wear, grime, tone = 0, 0.55 * WEAR, (0.4 + 0.6 * WEAR) * tone
        else:
            k = {"old": 1, "modern": 0.5, "new": 0.2}[s.age]
            wear, grime, tone = wear * k, grime * k, tone * (0.4 + 0.6 * k)
        sh = s.c.shape[:2]
        p = 1 / s.px
        S = s.seed
        n = (
            0.5 * noise(sh, (0.12 * p, 0.3 * p), S)
            + 0.3 * noise(sh, (0.03 * p, 0.07 * p), S + 1)
            + 0.2 * noise(sh, (0.008 * p, 0.02 * p), S + 2)
        )
        fine = noise(sh, (2.2, 2.2), S + 3)
        st = noise(sh, (0.012 * p, 0.5 * p), S + 4) * (WEAR if s.stealth else 1)
        s.c *= (1 + tone * (0.055 * n + 0.018 * fine + 0.03 * st))[..., None]
        s.sm += 0.05 * n + 0.03 * st - 0.02 * fine
        g = np.clip(s.dirt, 0, 1) * (0.5 + 0.5 * np.clip(0.5 + noise(sh, (0.02 * p, 0.05 * p), S + 5), 0, 1)) * 0.42 * grime
        s.c *= (1 - g)[..., None]
        s.sm -= g * 0.25
        e = np.clip(s.wear, 0, 1) * wear
        k = np.clip(
            (noise(sh, (0.006 * p, 0.010 * p), S + 6) * 0.6 + noise(sh, (0.02 * p, 0.04 * p), S + 7) * 0.5 + e * 0.95 - 1.02) * 5, 0, 1
        )
        if s.stealth or s.age == "new":
            return s
        s.put(k, chip, 0.8, 0.55, 0.7)
        k = np.clip((noise(sh, (3.0, 0.035 * p), S + 8) * noise(sh, (0.10 * p, 0.22 * p), S + 9) - 0.62) * 6, 0, 1) * wear
        s.put(k, [min(1, v * 1.18) for v in s.c.reshape(-1, 3).mean(0)], 0.5, 0.52)
        if s.i.kind == "fin":
            pass
        return s

    def finedge(s, lead=None, k=1.0):
        """bare edges and a frame on a fin"""
        o = s.i.out
        d = np.full(s.Z.shape, 9.0, "f4")
        n = len(o)
        half = len(s.i.edges[0])
        for i in range(n):
            if i == n - 1:
                continue  # the root
            a, b = o[i], o[(i + 1) % n]
            e = b - a
            t = np.clip(((s.Z - a[0]) * e[0] + (s.A - a[1]) * e[1]) / max(e @ e, 1e-9), 0, 1)
            d = np.minimum(d, np.hypot(s.Z - a[0] - t * e[0], s.A - a[1] - t * e[1]))
        s.ed = d
        s.wear += np.exp(-d / 0.004) * 0.75 * k
        sp, zs = s.i.edges
        r = s.A
        for j in (1, 2):
            z = np.interp(r[:, 0], sp[:, 0], zs[:, j])[:, None]
            m = s.aa(np.abs(s.Z - z) - max(0.003, s.px * 0.8) / 2)
            if not s.stealth:
                s.put(m, (0.12, 0.12, 0.12), 0.55 * s.line, ht=-0.4 * s.line)
            elif j == 2:  # only the hinge
                s.joint(np.abs(s.Z - z), 0)
        if s.stealth:  # absorbent edges
            e = s.aa(d - 0.022)
            s.c *= (1 - 0.10 * TONE * e)[..., None]
            s.joint(np.abs(d - 0.022), 0, 0.6)
        if lead:
            s.put(s.aa(s.Z * 0 + np.interp(r[:, 0], sp[:, 0], zs[:, 1])[:, None] - s.Z), lead, 1, 0.5)
        s.dirt += np.exp(-(r - r.min()) / 0.02) * 0.8

    def normal(s):
        k = s.px * 1000
        gx = np.gradient(s.ht, axis=1) / k
        gy = -np.gradient(s.ht, axis=0) / k
        n = np.dstack([-gx, -gy, np.ones_like(gx)])
        return n / np.linalg.norm(n, axis=2, keepdims=True)


def sheet(model, painter, seed=1):
    """Paints every island and gives back the four pictures, 0 to 1: colour, normal, metal and smoothness"""
    W, H = model.W, model.H
    C = np.full((H, W, 3), 0.3, "f4")
    Nn = np.zeros((H, W, 3), "f4")
    Nn[..., 2] = 1
    M = np.zeros((H, W, 2), "f4")
    M[..., 1] = 0.4
    half = lambda a: a.reshape(a.shape[0] // 2, 2, a.shape[1] // 2, 2, -1).mean((1, 3))
    for n, i in enumerate(model.islands):
        c = painter(i, lambda **k: Canvas(i, model.ppm, seed * 100 + n * 10, **k))
        x, y, w, h = i.rect
        p = 4
        x0, y0, x1, y1 = max(0, x - p), max(0, y - p), min(W, x + w + p), min(H, y + h + p)
        pad = ((y - y0, y1 - y - h), (x - x0, x1 - x - w), (0, 0))
        P = lambda a: np.pad(half(a), pad, mode="edge")
        C[y0:y1, x0:x1] = P(c.c.clip(0, 1))
        Nn[y0:y1, x0:x1] = P(c.normal())
        M[y0:y1, x0:x1] = P(np.dstack([c.me, c.sm]).clip(0, 1))
    return C, Nn / np.linalg.norm(Nn, axis=2, keepdims=True).clip(1e-6), M
