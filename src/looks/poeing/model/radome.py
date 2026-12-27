"""Moves the two legs of the E-9's radome from the hull to the radome's hub, so that they come off together with the radome."""

import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

HULL, HUB = 'fuselage_R', 'radomeBearing'


def pieces(v, t):
    """for each face, the number of the connected piece it belongs to; points in the same place count as one"""
    _, same = np.unique(np.round(v[:, :3], 3), axis=0, return_inverse=True)
    e = same.ravel()[t]
    n = e.max() + 1
    edges = coo_matrix((np.ones(2 * len(e)), (np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 2]])), (n, n))
    return connected_components(edges, directed=False)[1][e[:, 0]]


def only(v, t):
    """a section with just these faces and the points they use"""
    used, t = np.unique(t, return_inverse=True)
    return v[used], t.reshape(-1, 3).astype('i4')


def move_legs(data):
    v, t, h, hi = data[HULL]
    piece = pieces(v, t)
    # the only pieces of the hull that reach up to the radome
    legs = np.isin(piece, [i for i in np.unique(piece) if v[t[piece == i], 1].max() > 5])
    assert len(np.unique(piece[legs])) == 2, 'the radome should stand on two legs'
    leg_v, leg_t = only(v, t[legs])
    places = {tuple(p) for p in np.round(leg_v[:, :3], 2)}
    out = dict(data)
    out[HULL] = (*only(v, t[~legs]), h, hi)
    hub_v, hub_t, hub_h, hub_hi = data[HUB]
    out[HUB] = (np.r_[hub_v, leg_v], np.r_[hub_t, leg_t + len(hub_v)].astype('i4'), hub_h, hub_hi)
    # The damaged versions of the hull have what is left of the legs, sometimes in several pieces.
    for name in [n for n in data if n.startswith('$d') and n.endswith('_' + HULL)]:
        v, t, h, hi = data[name]
        piece = pieces(v, t)
        keep = np.ones(len(t), bool)
        for i in np.unique(piece):
            points = np.round(v[np.unique(t[piece == i]), :3], 2)
            if np.mean([tuple(p) in places for p in points]) > 0.5 or points[:, 1].max() > 3:
                keep[piece == i] = False
        out[name] = (*only(v, t[keep]), h, hi)
    return out
