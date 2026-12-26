"""The landing gear's movement, from the model's own animation: places of every piece from folded (0) to down (1), and what each
does when the ground pushes the wheel up. All as movements of the piece from where shapes.py has it, in the aircraft's axes."""
import numpy as np
from archive import load, poses

FOLD = 26       # moments from folded to down
RISE = 9        # moments from hanging free to the end of the spring
DOWN = 50       # the frame with the gear down; the wheels rise from here to TOP
TOP = 73


def quaternion(m):
    x, y, z = m[:, 0], m[:, 1], m[:, 2]
    k = np.array([[x[0] - y[1] - z[2], 0, 0, 0], [y[0] + x[1], y[1] - x[0] - z[2], 0, 0],
                  [z[0] + x[2], z[1] + y[2], z[2] - x[0] - y[1], 0], [y[2] - z[1], z[0] - x[2], x[1] - y[0], x[0] + y[1] + z[2]]]) / 3
    values, vectors = np.linalg.eigh(k)
    q = vectors[:, np.argmax(values)]
    return q * (1 if q[3] >= 0 else -1)


def moved(actor, i, frame):
    m = poses(actor, frame)[i] @ np.linalg.inv(poses(actor, DOWN)[i])
    q = quaternion(m[:3, :3])
    return np.r_[m[:3, 3], q]


def movement():
    """{piece: (fold [FOLD x 7], press [RISE x 7])}, how far up the wheel is in each press, and the wheels' middles."""
    actor = load()['GearOn']
    names = [p['name'] for p in actor['pivots']]
    # A tyre's own track also spins it, so it goes by the axle or strut it sits on.
    carried = {'Tire_01': 'F_Suspension_01', 'Tire_02': 'L_Suspension_04', 'Tire_03': 'R_Suspension_04'}
    out, frames = {}, np.linspace(DOWN, TOP, RISE)
    for part in actor['parts']:
        name = part['name']
        i = names.index(carried.get(name, name))
        out[name] = (np.array([moved(actor, i, f) for f in np.linspace(0, DOWN, FOLD)]), np.array([moved(actor, i, f) for f in frames]))
    middle = {t: poses(actor, DOWN)[names.index(t)][:3, 3] for t in carried}
    rise = {t: np.array([(poses(actor, f)[names.index(t)][:3, 3] - middle[t])[1] for f in frames]) for t in carried}
    return out, rise, middle


if __name__ == '__main__':
    out, rise, middle = movement()
    print({t: np.round(r, 3) for t, r in rise.items()})
    print({t: np.round(r, 3) for t, r in middle.items()})
