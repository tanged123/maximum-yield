"""Puts the Mk.1's new shapes together: thins the hull out, cuts it into the mod's parts, and lays everything on two paint sheets.

assemble.py <out.npz>. Needs numpy, scipy, scikit-image, shapely, trimesh, pymeshlab (with libopengl0) and Blender's bpy (for the unwrapping).
"""
import sys
from concurrent.futures import ProcessPoolExecutor

import numpy as np
import trimesh
from scipy.ndimage import map_coordinates
from scipy.signal import fftconvolve

import hull
import mechanics
import wings
from thin import thin

STEP = .016
NOSE = 8.3              # where the nose, a part of its own, joins the hull
HULL_FACES = 26000      # of the right half
SHEET = 4096            # pixels of the paint sheet; the right side lies in its lower half, the left one mirrored above it
# The plain finishes of everything that isn't painted: colour, metal, roughness. Each has a cell of its own on the second sheet.
SOLID = {
    'white': ((0.8, 0.81, 0.82), 0, 0.5),
    'metal': ((0.55, 0.56, 0.58), 0.9, 0.38),
    'chrome': ((0.85, 0.86, 0.88), 1, 0.12),
    'dark': ((0.1, 0.105, 0.115), 0.2, 0.6),
    'rubber': ((0.07, 0.07, 0.075), 0, 0.85),
    'rim': ((0.42, 0.44, 0.46), 0.7, 0.45),
    'hole': ((0.02, 0.02, 0.022), 0, 0.95),
    'lamp': ((0.95, 0.96, 1.0), 0, 0.2),
    'glow': ((1.0, 0.42, 0.1), 0, 0.6),
    'accent': ((0.86, 0.4, 0.06), 0, 0.5),
    'blue': ((0.36, 0.38, 0.42), 0.9, 0.42),
    'steel': ((0.36, 0.36, 0.38), 0.95, 0.42),
    'black': ((0.035, 0.037, 0.042), 0, 0.6),
}
FINISHES = list(SOLID)

# Where the glass ends, seen from the side: (z, y), from its front point along the sill to the back.
SILL = np.array([(8.14, .60), (7.4, .765), (6.5, .83), (5.6, .965), (5.1, 1.075), (4.75, 1.17), (4.5, 1.25), (4.08, 1.62)])
BOW = 5.02, 5.13        # the metal hoop across the glass


def creased(points, faces, angle=38):
    """Corner normals: smooth across shallow edges only."""
    mesh = trimesh.Trimesh(points, faces, process=False)
    flat, area = mesh.face_normals if len(mesh.face_normals) == len(faces) else None, mesh.area_faces
    c = points[faces]
    flat = np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0]); area = np.linalg.norm(flat, axis=1); flat = flat / np.maximum(area, 1e-12)[:, None]
    key = np.unique(points.round(5), axis=0, return_inverse=True)[1].ravel()[faces]
    order = np.argsort(key.ravel(), kind='stable')
    owner = np.repeat(np.arange(len(faces)), 3)[order]
    starts = np.flatnonzero(np.r_[True, np.diff(key.ravel()[order]) > 0, True])
    out = np.zeros((len(faces) * 3, 3))
    limit = np.cos(np.radians(angle))
    for a, b in zip(starts[:-1], starts[1:]):
        f = owner[a:b]
        near = flat[f] @ flat[f].T > limit
        out[order[a:b]] = (near * area[f]) @ flat[f]
    out /= np.maximum(np.linalg.norm(out, axis=1, keepdims=True), 1e-12)
    return out.reshape(-1, 3, 3)


def split(corners, normals, side):
    """Cuts triangles along the line where side(points) is zero. Returns the pieces with side above and below it."""
    results = []
    for sign in (1, -1):
        c, n, d = corners, normals, side(corners.reshape(-1, 3)).reshape(-1, 3) * sign
        d = np.where(np.abs(d) < 1e-5, 0, d)
        inside = d >= 0
        whole = inside.all(1)
        out_c, out_n = [c[whole]], [n[whole]]
        for count in (1, 2):
            some = np.flatnonzero((inside.sum(1) == count) & ~((d > 0).sum(1) == 0))
            if not len(some):
                continue
            # Turn each triangle so that the odd corner comes first.
            odd = np.argmax(inside[some] == (count == 1), axis=1)
            turn = (odd[:, None] + np.arange(3)) % 3
            row = some[:, None]
            cc, nn, dd = c[row, turn], n[row, turn], d[row, turn]
            t1, t2 = (dd[:, 0] / (dd[:, 0] - dd[:, 1]))[:, None], (dd[:, 0] / (dd[:, 0] - dd[:, 2]))[:, None]
            p1, p2 = cc[:, 0] + (cc[:, 1] - cc[:, 0]) * t1, cc[:, 0] + (cc[:, 2] - cc[:, 0]) * t2
            n1, n2 = nn[:, 0] + (nn[:, 1] - nn[:, 0]) * t1, nn[:, 0] + (nn[:, 2] - nn[:, 0]) * t2
            if count == 1:
                out_c.append(np.stack([cc[:, 0], p1, p2], 1)); out_n.append(np.stack([nn[:, 0], n1, n2], 1))
            else:
                out_c += [np.stack([p1, cc[:, 1], cc[:, 2]], 1), np.stack([p1, cc[:, 2], p2], 1)]
                out_n += [np.stack([n1, nn[:, 1], nn[:, 2]], 1), np.stack([n1, nn[:, 2], n2], 1)]
        c, n = np.concatenate(out_c), np.concatenate(out_n)
        keep = np.linalg.norm(np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0]), axis=1) > 1e-8
        n = n / np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-9)
        results.append((c[keep], n[keep]))
    return results


def shell(bays):
    points, faces, f = hull.build(STEP, bays)
    axes = hull.grids(STEP)
    gradient = np.gradient(f, STEP)
    del f
    with ProcessPoolExecutor(1) as other:
        p, t = other.submit(thin, points, faces, HULL_FACES).result()
    p[p[:, 0] < 1e-3, 0] = 0
    # The grid cuts the sharp edge in front of the cockpit off in steps. Its points go onto the line where the upper and the lower side meet.
    x, y, z = p.T
    line_x, line_y = hull.BODY_WIDE(z), hull.BODY_MID(z)
    near = (z > 7.7) & (np.abs(x - line_x) < 2 * STEP) & (np.abs(y - line_y) < 2 * STEP)
    p[near, 0], p[near, 1] = line_x[near], line_y[near]
    t = t[(t[:, 0] != t[:, 1]) & (np.ptp(p[t], axis=1).max(1) > 1e-6)]
    c = p[t]
    flat = np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0])
    # The faces have to look outwards, along the slope of the field.
    sure = map_coordinates(gradient[1], ((np.abs(c.mean(1)) * [1, 0, 0] + c.mean(1) * [0, 1, 1] - [a[0] for a in axes]) / STEP).T, order=1, mode='nearest')
    if (flat[:, 1] * sure).sum() < 0:
        t = t[:, ::-1]
    right = p[t]
    flat_points = right.reshape(-1, 3)
    n = creased(flat_points, np.arange(len(flat_points)).reshape(-1, 3), 20)
    middle = flat_points[:, 0].reshape(-1, 3) < 1e-4
    n[..., 0][middle & (np.abs(n[..., 0]) < .6)] = 0
    return right, n / np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-9)


def above_sill(q):
    """Above zero where the canopy is."""
    z, y = q[:, 2], q[:, 1]
    sill = np.interp(z, SILL[:-1, 0][::-1], SILL[:-1, 1][::-1])
    a, b = SILL[-2], SILL[-1]
    d = b - a
    back = ((z - a[0]) * d[1] - (y - a[1]) * d[0]) / np.hypot(*d)
    return np.minimum(np.minimum(y - sill, back), 8.13 - z)


def pieces():
    """The right half, as (part, corners, normals, sheet, finish). Parts carry the mod's names without the R of paired ones."""
    out = []
    add = lambda part, c, n, sheet='skin', finish=0: out.append((part, c, n, sheet, np.full(len(c), finish) if np.isscalar(finish) else finish))
    with ProcessPoolExecutor(2) as pool:
        (c, n), closed = pool.map(shell, (True, False))
    # The insides of the intakes and bays are plain dark, and need no room on the paint sheet.
    inside = hollow(c.mean(1)) | (np.stack([hull.in_duct(c[:, k], n.mean(1)) for k in range(3)]).min(0) > .10)
    for part, some in (('fuselage_tail', inside & (c[..., 2].max(1) < -5)), ('fuselage_center', inside & (c[..., 2].max(1) >= -5) & (c[..., 2].max(1) < 3.55)), ('fuselage_forward', inside & (c[..., 2].max(1) >= 3.55))):
        add(part, c[some], n[some], 'metal', FINISHES.index('white' if part.endswith('forward') else 'black'))
    c, n = c[~inside], n[~inside]
    (glass, glass_n), (c, n) = split(c, n, above_sill)
    # Nothing else is that high there, but the ramps are.
    _, (c, n) = split(c, n, lambda q: q[:, 2] - NOSE)
    nose = hull.nose(NOSE)
    nose_n = creased(nose.reshape(-1, 3), np.arange(nose.size // 3).reshape(-1, 3), 20)
    nose_n[..., 0][nose[..., 0] < 1e-4] = 0
    nose_n /= np.maximum(np.linalg.norm(nose_n, axis=2, keepdims=True), 1e-9)
    (front, front_n), (c, n) = split(c, n, lambda q: q[:, 2] - 3.6)
    (middle, middle_n), (tail, tail_n) = split(c, n, lambda q: q[:, 2] + 5.0)
    add('nose', nose, nose_n); add('fuselage_forward', front, front_n); add('fuselage_center', middle, middle_n); add('fuselage_tail', tail, tail_n)
    # Two pieces of glass with a painted hoop between them.
    (ahead, ahead_n), (rest, rest_n) = split(glass, glass_n, lambda q: q[:, 2] - BOW[1])
    (hoop, hoop_n), (behind, behind_n) = split(rest, rest_n, lambda q: q[:, 2] - BOW[0])
    add('canopyGlass', ahead, ahead_n, 'glass'); add('canopyGlassR', behind, behind_n, 'glass'); add('canopyGlassR', hoop, hoop_n)
    rim(add, glass)

    # The doors are the hull's own surface over the bays, with a thin gap around them, and an inner side.
    c, n = closed
    low = (c[..., 1].max(1) < .0) & (n[..., 1].mean(1) < .1)
    c, n = c[low], n[low]
    for name, (x0, wide, z0, z1, _) in zip(('door_F', 'door_R', 'door_J', 'door_K'), hull.BAYS):
        d, m = c, n
        for cut in (lambda q: z1 - .008 - q[:, 2], lambda q: q[:, 2] - z0 - .008, lambda q: x0 + wide - .008 - q[:, 0], lambda q: q[:, 0] - x0 - (.005 if x0 == 0 else -wide + .008)):
            (d, m), _ = split(d, m, cut)
        halves = split(d, m, lambda q: q[:, 0] - x0 - .004) if x0 else [(d, m)]
        for label, (e, k) in zip(('Out', 'In'), halves):
            if label == 'In':
                (e, k), _ = split(e, k, lambda q: x0 - .004 - q[:, 0])
            part = f'{name}_{label}'
            add(part, e, k)
            add(part, (e - k * .028)[:, ::-1], -k[:, ::-1], 'metal', FINISHES.index('white'))
    for part, (p, t) in wings.right_side().items():
        q = p[t]
        add('fuselage_tail' if part == 'ventral' else part, q, creased(p, t))
    machines = [('engine', mechanics.engine()), ('nozzle', mechanics.nozzle()),
                ('fuselage_center', mechanics.intake_face()), *((f'fuselage_{part}', mechanics.lift_jet(*jet)) for part, jet in zip(('center', 'tail'), mechanics.LIFT_JETS)),
                *mechanics.main_gear().items()]
    for part, (p, t, finish) in machines:
        add(part, p[t], creased(p, t), 'metal', np.array([FINISHES.index(f) for f in finish]))
    return out


def hollow(q):
    x, y, z = q.T
    inside = (np.hypot(x - 1.78, y - .105) < .612) & (z < -9.08) & ~((x < 1.4) & (np.abs(y - .13) < .2) & (np.hypot(x - 1.78, y - .105) > .595))
    for x0, wide, z0, z1, roof in hull.BAYS:
        inside |= (np.abs(x - x0) < wide + .004) & (z > z0 - .004) & (z < z1 + .004) & (y < roof + .01) & (y > -1.2)
    return inside


def rim(add, glass):
    """The dark edge between the glass and the cockpit, so that no gap shows below the glass."""
    line = np.array([(q, np.interp(q, SILL[:-1, 0][::-1], SILL[:-1, 1][::-1])) for q in np.linspace(4.42, 8.13, 40)])
    points = glass.reshape(-1, 3)
    low = points[np.abs(above_sill(points)) < 2e-4]
    wide = np.array([low[np.argmin(np.abs(low[:, 2] - z)), 0] for z, _ in line])
    outer = np.stack([wide, line[:, 1], line[:, 0]], 1)
    inner = np.stack([np.maximum(wide - .07, 0), line[:, 1] - .005, np.minimum(line[:, 0], 8.02)], 1)
    deep = inner + [0, -.16, 0]
    faces = []
    for a, b in ((outer, inner), (inner, deep)):
        faces += [np.stack([a[:-1], a[1:], b[1:]], 1), np.stack([a[:-1], b[1:], b[:-1]], 1)]
    c = np.concatenate(faces)
    n = np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0])
    flip = (n[:, 1] < -1e-9) | ((np.abs(n[:, 1]) <= 1e-9) & (n[:, 0] > 0))
    c[flip] = c[flip][:, ::-1]
    n[flip] = -n[flip]
    n = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
    add('fuselage_forward', c, np.repeat(n[:, None], 3, 1), 'metal', FINISHES.index('black'))


def middle_pieces():
    """What stands in the middle and is not mirrored."""
    out = []
    for part, (p, t, finish) in mechanics.nose_gear().items():
        out.append((part, p[t], creased(p, t), 'metal', np.array([FINISHES.index(f) for f in finish])))
    return out


def unwrap(corners):
    """Charts for the painted triangles: Blender cuts them, and they are packed here into a sheet twice as wide as high, all at one scale."""
    import bpy
    key, index = np.unique(corners.reshape(-1, 3).round(5), axis=0, return_inverse=True)
    index = index.reshape(-1, 3)
    good = (index[:, 0] != index[:, 1]) & (index[:, 1] != index[:, 2]) & (index[:, 0] != index[:, 2])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    mesh = bpy.data.meshes.new('skin')
    mesh.from_pydata(key.tolist(), [], index[good].tolist())
    thing = bpy.data.objects.new('skin', mesh)
    bpy.context.collection.objects.link(thing)
    bpy.context.view_layer.objects.active = thing
    thing.select_set(True)
    mesh.uv_layers.new(name='uv')
    if len(mesh.polygons) != good.sum():
        raise ValueError('Blender dropped faces')
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=np.radians(62), island_margin=.0, area_weight=.6, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode='OBJECT')
    flat = np.zeros(len(mesh.loops) * 2, np.float32)
    mesh.uv_layers[0].data.foreach_get('uv', flat)
    uv = np.zeros((len(corners), 3, 2))
    uv[good] = flat.reshape(-1, 3, 2)
    # Charts: triangles that share an edge at the same places on the sheet.
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    ident = np.unique(np.concatenate([uv.reshape(-1, 2).round(6), index.reshape(-1, 1)], 1), axis=0, return_inverse=True)[1].reshape(-1, 3)
    n = ident.max() + 1
    graph = coo_matrix((np.ones(len(ident) * 2), (np.r_[ident[:, 0], ident[:, 1]], np.r_[ident[:, 1], ident[:, 2]])), (n, n))
    chart = connected_components(graph, False)[1][ident[:, 0]]
    area3 = np.linalg.norm(np.cross(corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0]), axis=1) / 2
    e1, e2 = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]
    area2 = np.abs(e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0]) / 2
    print('charts', chart.max() + 1, 'square metres', area3.sum().round(1))
    metres = uv.copy()
    for k in range(chart.max() + 1):
        q = chart == k
        scale = np.sqrt(area3[q].sum() / max(area2[q].sum(), 1e-12))
        metres[q] = uv[q] * scale
        low = metres[q].reshape(-1, 2).min(0)
        metres[q] -= low
        size = metres[q].reshape(-1, 2).max(0)
        if size[1] > size[0]:
            metres[q] = np.stack([metres[q][..., 1], size[0] - metres[q][..., 0]], -1)
    return pack(metres, chart, area3.sum())


def pack(metres, chart, area):
    """Places the charts where they fit, largest first, on a coarse grid. Lowers the scale until all of them fit."""
    from PIL import Image, ImageDraw
    cell = 4
    grid_wide, grid_high = SHEET // cell, SHEET // 2 // cell
    count = chart.max() + 1
    sizes = [metres[chart == k].reshape(-1, 2).max(0) for k in range(count)]
    order = np.argsort([-s[0] * s[1] for s in sizes])
    scale = np.sqrt(.80 * SHEET * SHEET / 2 / area)
    while True:
        taken = np.zeros((grid_high, grid_wide), np.float32)
        where = {}
        for k in order:
            w, h = (sizes[k] * scale / cell).astype(int) + 3
            picture = Image.new('L', (w, h))
            draw = ImageDraw.Draw(picture)
            for t in metres[chart == k] * scale / cell + 1:
                draw.polygon([tuple(q) for q in t], fill=1, outline=1)
            mask = np.asarray(picture, np.float32)
            grown = mask.copy()
            grown[1:] = np.maximum(grown[1:], mask[:-1]); grown[:-1] = np.maximum(grown[:-1], mask[1:])
            wide = grown.copy()
            grown[:, 1:] = np.maximum(grown[:, 1:], wide[:, :-1]); grown[:, :-1] = np.maximum(grown[:, :-1], wide[:, 1:])
            if h > grid_high or w > grid_wide:
                break
            clash = fftconvolve(taken, grown[::-1, ::-1], mode='valid')
            free = np.argwhere(clash < .5)
            if not len(free):
                break
            y, x = free[np.argmin(free[:, 1] * 4 + free[:, 0])]
            taken[y:y + h, x:x + w] = np.maximum(taken[y:y + h, x:x + w], mask)
            where[k] = (x + 1) * cell, (y + 1) * cell
        if len(where) == count:
            break
        scale *= .97
    out = metres * scale
    for k, place in where.items():
        out[chart == k] += place
    print('pixels a metre', round(scale), 'filled', taken.mean().round(3))
    return out / SHEET


def metal_places(corners, finish):
    """Each finish has a square of its own on the second sheet. Nozzle petals are laid along it, front to back."""
    row, column = finish // 4, finish % 4
    u = np.full(corners.shape[:2], .5)
    v = np.clip((-9.9 - corners[..., 2]) / 1.2, .04, .96)
    along = np.isin(finish, [FINISHES.index('blue'), FINISHES.index('steel')])
    v = np.where(along[:, None], v, .5)
    # A little of the picture's grain, so that nothing is a single flat pixel.
    u = u + np.clip(corners[..., 0] * .1, -.3, .3)
    return np.stack([(column[:, None] + u) / 4, (row[:, None] + v) / 4], -1)


def main(target):
    right, centre = pieces(), middle_pieces()
    skin = [k for k, p in enumerate(right) if p[3] == 'skin']
    places = unwrap(np.concatenate([right[k][1] for k in skin]))
    parts = {}
    done = 0

    def put(name, sheet, c, n, uv):
        parts.setdefault((name, sheet), []).append((c, n, uv))

    paired = lambda name, side: name if name in ('nose', 'fuselage_forward', 'fuselage_center', 'fuselage_tail', 'canopyGlass', 'canopyGlassR') else \
        (name[:-1] + side if name.startswith('VTOL') else name + side)
    for part, c, n, sheet, finish in right:
        if sheet == 'skin':
            uv = places[done:done + len(c)]
            done += len(c)
        elif sheet == 'metal':
            uv = metal_places(c, finish)
        else:
            uv = np.zeros((len(c), 3, 2))
        put(paired(part, 'R'), sheet, c, n, uv)
        mirror = [-1, 1, 1]
        put(paired(part, 'L'), sheet, (c * mirror)[:, ::-1], (n * mirror)[:, ::-1], (uv + ([0, .5] if sheet == 'skin' else 0))[:, ::-1])
    for part, c, n, sheet, finish in centre:
        put(part, sheet, c, n, metal_places(c, finish))
    saved = {}
    total = 0
    for (name, sheet), many in parts.items():
        c, n, uv = (np.concatenate([m[k] for m in many]) for k in range(3))
        rows = np.concatenate([c.reshape(-1, 3), n.reshape(-1, 3), uv.reshape(-1, 2)], 1)
        _, first, back = np.unique(rows.round(4), axis=0, return_index=True, return_inverse=True)
        saved[f'{name}|{sheet}|v'] = rows[first].astype(np.float32)
        saved[f'{name}|{sheet}|t'] = back.reshape(-1, 3).astype(np.int32)
        total += len(c)
        print(f'{name:18} {sheet:6} {len(first):6} corners {len(c):6} triangles')
    print('triangles', total)
    np.savez(target, **saved)


if __name__ == '__main__':
    main(sys.argv[1])
