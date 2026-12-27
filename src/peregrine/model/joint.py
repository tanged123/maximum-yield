"""Where the swing wing joins the hull: the numbers that wings.py and paint.py share.

In plan views a point is (x, z) on the right side, in the aircraft's axes and metres (x right, z ahead)."""
import numpy as np

KINK = np.array([3.7353, -.1309])               # where the leading edges of hull and wing meet
PIVOT = np.array([3.0584, -.5572])
SWEEP = .37462                                  # how far the wing turns: 21.5 degrees
LEAN = .0085                                    # the swept wing climbs this much a metre towards the tail, to the middle of the hull
HULL_EDGE, WING_EDGE = .37475, .37475 + SWEEP   # angles of the leading edges against the direction of flight
CUT = np.array([[3.7553, -.1509], [5.40, -6.36]])                   # the line between hull and wing, from front to back
HULL_TAIL, WING_TAIL = (.62515, -9.57548), (-.49229, -3.57566)      # trailing edges: z = a x + b

along_cut = (CUT[1] - CUT[0]) / np.linalg.norm(CUT[1] - CUT[0])
off_cut = np.array([-along_cut[1], along_cut[0]])
along_tail = np.array([1, HULL_TAIL[0]]) / np.hypot(1, HULL_TAIL[0])
off_tail = np.array([along_tail[1], -along_tail[0]])


def smooth(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


def outside_cut(x, z):
    """Metres outside the line between hull and wing."""
    return (x - CUT[0, 0]) * off_cut[0] + (z - CUT[0, 1]) * off_cut[1]


def tail_of_hull(x):
    return np.polyval(HULL_TAIL, x)
