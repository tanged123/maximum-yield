"""Finds what each texel of a plane's sheet covers, with the wings' and tail's outlines, and saves it for paint.py. prep.py <plane> <size>"""

import sys
import re
import pickle
import numpy as np
from load import WORK
from bake import bake, OUT
from atlas import DECK, base
from covers import PANEL, gear_up

K = [
    ('hull', r'^(nose|cockpit|fuselage_.*|tail|tailcone|Darkreach|FastBomber1|cheek_..|nozzles_.|B52|bayDoor_.|gearDoorPanel_..|\$bailDoor.|\$bay .*|crewDoor.)$'),
    ('fin', r'^(hstab|\$rudder|\$rudderUpper|fin|finTip|rudder_.|rudder)$'),
    ('stab', r'^(vstab1|stabilizer|elevator|hstab)_[LR]$|^\$elevator[LR]$'),
    ('wing', r'^(wing1a|wing1b|wing1|wing2|wingtip|wingroot|aileron|flap|flap1|flap2|spoilers)_[LR]$|^spoilerPanels|^\$(flap|aileron)[LR]$|^\$lift|^\$spoiler'),
    ('cowl', r'^(engine|engines|intake|pod1|pod2)_[LR]$'),
    ('pylon', r'^(nacelle|pylonInner|pylonOuter)_[LR]$|^\$pylon'),
    ('door', r'^\$(nose|main)Door|^\$door|^\$(fixed surround|strut cover)|^plate|^leaf|^nose(Long|Short)'),
    ('dome', r'^radome$'),
    ('strut', r'^radomeBearing$'),
    ('laser', r'^\$(carrier|turret|socket)$'),
    ('glass', r'glass'),
    ('other', ''),
]


def kind(n):
    return next(i for i, (_, r) in enumerate(K) if re.search(r, n))


def load_plane(k):
    if k in ('e9', 'b52'):  # these keep the places on the mod's sheet
        return pickle.load(open(f'{WORK}/{k}.pkl', 'rb')), {}, None
    return pickle.load(open(f'{WORK}/{k}_atlas.pkl', 'rb'))


if __name__ == '__main__':
    k, N = sys.argv[1], int(sys.argv[2])
    data, ex, info = load_plane(k)
    skin = {n: x for n, x in data.items() if not DECK.search(n)}
    if k in PANEL:  # doors and panels of the gear, where they are in flight
        skin |= {n: x for n, x in ex.items() if PANEL[k].match(n)}
        skin = {n: (x[0] if (p := gear_up(k, n, x[0])) is None else p.astype('f4'), *x[1:]) for n, x in skin.items()}
    names, pos, nor, own, rim = bake(k, N, skin, PANEL.get(k))
    kinds = np.array([kind(n) for n in names] + [0] * (65536 - len(names)), 'u1')
    r, c = np.nonzero(own < 65535)
    print(k, 'texels', len(r) / 1e6, 'M')
    np.savez(
        f'{WORK}/{k}_map.npz', r=r.astype('u2'), c=c.astype('u2'), p=pos[r, c], n=nor[r, c], o=own[r, c], rim=rim[r, c], names=names, kinds=kinds[: len(names)], N=N
    )
    # outlines: where wing, stabilizer and fin begin and end
    out = {}
    for q, ax, hi in (('wing', 0, 34), ('stab', 0, 13), ('fin', 1, 14)):
        P = np.concatenate([data[n][0][:, :3][data[n][1]].reshape(-1, 3, 3) for n in names if K[kind(n)][0] == q and n in data])
        s = np.abs(P[..., ax]) if ax == 0 else P[..., 1]
        g = np.arange(0, hi, 0.05)
        lo = np.full(len(g), 1e9)
        up = -lo
        for a, b in ((0, 1), (1, 2), (2, 0)):
            for t in np.linspace(0, 1, 12):
                i = np.clip(((s[:, a] * (1 - t) + s[:, b] * t) / 0.05).astype(int), 0, len(g) - 1)
                z = P[:, a, 2] * (1 - t) + P[:, b, 2] * t
                np.minimum.at(lo, i, z)
                np.maximum.at(up, i, z)
        ok = up > -1e8
        out[q] = (g[ok], lo[ok], up[ok])
        print(q, [(round(a, 1), round(b, 1), round(c_, 1)) for a, b, c_ in zip(*[x[ok][::20] for x in (g, lo, up)])])
    pickle.dump(out, open(f'{WORK}/{k}_edge.pkl', 'wb'))
