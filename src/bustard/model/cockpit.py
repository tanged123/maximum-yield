"""The UC-48's own cockpit, from the mod's model: python3 cockpit.py <the mod's UC48Bustard.uc48-bustard bundle> <output folder>.

Two seats side by side with a yoke each. The author's instruments are drawings with needles that only the author's own plugin can turn.
The faces are new here and work, on both sides. The screen between them shows the CI-22's map and weapons, or its targeting camera."""
import os, sys
import numpy as np
sys.path.append(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../shared/model'))
import bundle  # noqa: E402
from deck import Deck, corners, fitted, window  # noqa: E402
from dials import FEET, KNOTS, Dials  # noqa: E402

# export.py moves the whole model by this much.
SHIFT = np.array([0, 0, .2])

# The pages of the CI-22's screen picture. See Deck.screen.
MAP, CAMERA, WEAPONS = window(-508, -257, 4, 255), window(-512, -256, 297, 256), window(292, -60, 487, 105)

# The panel leans back a little.
RIGHT, UP = np.array([1., 0, 0]), np.array([0, .9903, .1392])

# What stands around the author's needles.
FLIGHT = {'Needle_ASI_{s}': (.036, dict(drive='speed', title='KM/H x100', values=(0, 6), high=600 * KNOTS, step=1)),
          'Ball_{s}': (.031, dict(drive='roll')), 'Card_{s}': (.038, dict(drive='heading')),
          'Needle_ALT_{s}': (.029, dict(drive='height', title='KM', values=(0, 10), high=10000 * FEET)),
          'Needle_VSI_{s}': (.029, dict(drive='climb', title='M/S', values=(-20, 20), low=-1200 * FEET, high=1200 * FEET, step=10))}
ENGINES = {'Needle_TQ_1': (.027, dict(drive='load', title='G', values=(0, 4), step=1)),
           'Needle_TQ_2': (.027, dict(drive='clock', values=(0, 12), low=0, high=12, step=3, start=0, sweep=360, endless=True)),
           'Needle_NP_1': (.027, dict(drive='left engine', title='RPM 1', values=(0, 100), high=1, step=50)),
           'Needle_NP_2': (.027, dict(drive='right engine', title='RPM 2', values=(0, 100), high=1, step=50)),
           'Needle_FUEL': (.027, dict(drive='fuel', title='FUEL', values=(0, 100), high=1, step=50))}
# These two faces stay the author's: the temperature follows the engine, and the flaps are the game's business.
FOLLOWS = {'Needle_ITT_1': 'left engine', 'Needle_ITT_2': 'right engine'}


def build(path):
    model = bundle.read(path)
    place = lambda name: model.places[name][:3, 3] + SHIFT
    deck = Deck(place('CamPoint'))
    bundle.wear(deck, 'cabin', model.materials['UC48_Cockpit'], 2048, 1024)
    deck.finish('canopy', 'canopy')
    deck.picture('lamps', model.materials['UC48_Lamp'].picture('_BaseMap'))
    deck.picture('lamps-glow', model.materials['UC48_Lamp'].picture('_EmissionMap'))
    deck.finish('lamps', colour='lamps', glow='lamps-glow', light=(.35, .35, .35))
    # The hull's seals and hinges close the gaps around the doors.
    deck.finish('seals', tint=(.03, .032, .034, 1), smooth=.2)
    worn = {'UC48_Cockpit': 'cabin', 'UC48_Mech': 'seals', 'UC48_Lamp': 'lamps', 'UC48_GlassIn': 'canopy'}

    def put(name, mover=''):
        part = model.parts[name]
        for material, t in part.faces:
            if material in worn:
                deck.piece(worn[material], part.v + SHIFT, part.n, part.uv, t, mover)

    # A glass dome with a painted line stands before each of the author's horizons.
    room = model.parts['Cockpit_Interior']
    for i, (material, t) in enumerate(room.faces):
        for s in 'LR':
            off = room.v[t].mean(1) - [model.places['Ball_' + s][0, 3], -.353, 3.7425]
            t = t[~((np.hypot(off[:, 0], off @ UP) < .036) & (np.abs(off @ np.cross(UP, RIGHT) - .015) < .014))]
        room.faces[i] = material, t
    for name in ('Cockpit_Interior', 'Fuselage_Cockpit', 'CrewDoor_L', 'CrewDoor_R', 'Needle_FLAP'):
        put(name)
    for s in 'LR':
        # The column goes back and forth, and the wheel on it turns.
        deck.mover('Column_' + s, 'stick pitch', place('Column_' + s), (1, 0, 0), (-1, 1, -7, 7))
        deck.mover('Yoke_' + s, 'stick roll', place('Yoke_' + s), model.places['Yoke_' + s][:3, 2], (-1, 1, 50, -50), parent='Column_' + s)
        put('Column_' + s, 'Column_' + s)
        put('Yoke_' + s, 'Yoke_' + s)
    for name, way in (('Pedal_1', -.04), ('Pedal_2', .04)):
        deck.mover(name, 'pedals', place(name), (0, 0, 1), (-1, 1, -way, way), slides=True)
        put(name, name)
    deck.mover('Throttles', 'lever', place('Throttles'), (1, 0, 0), (0, 1, 0, 45))
    put('Throttles', 'Throttles')
    for name, drive in FOLLOWS.items():
        deck.mover(name, drive, place(name), np.cross(RIGHT, UP), (0, 1, 135, -80))
        put(name, name)

    dials = Dials(deck, most=16)
    out = np.cross(UP, RIGHT)
    for names, sides in ((FLIGHT, 'LR'), (ENGINES, ' ')):
        for s in sides:
            for name, (radius, kind) in names.items():
                middle = place(name.format(s=s))
                if name == 'Ball_{s}':                             # the ball's own middle lies behind the panel
                    middle[2] = place('Needle_ASI_L')[2]
                dials.add(middle + out * .002, RIGHT, UP, radius, **kind)
    # Only the pilot has the height above the ground.
    dials.add(np.array([-.526, -.451, 3.729]) + SHIFT + out * .002, RIGHT, UP, .033, drive='ground', title='AGL x100 M', values=(0, 10), high=1000 * FEET)
    dials.done()

    glass = corners(model.parts['TacScreen'].v) + SHIFT
    # The map is square and the screen is wider, so the weapons stand beside it.
    across, tall = np.linalg.norm(glass[3] - glass[0]), np.linalg.norm(glass[1] - glass[0])
    cut = (glass[3] - glass[0]) * tall / across
    deck.screen(fitted(np.array([glass[0], glass[1], glass[1] + cut, glass[0] + cut]), MAP), MAP, 'without camera')
    deck.screen(fitted(np.array([glass[0] + cut, glass[1] + cut, glass[2], glass[3]]), WEAPONS), WEAPONS, 'without camera')
    deck.screen(fitted(glass, CAMERA), CAMERA, 'with camera')
    deck.finish('dark', tint=(.004, .005, .006, 1), smooth=.7)
    back = glass - out * .0008
    deck.piece('dark', back, np.tile(out, (4, 1)), np.zeros((4, 2)), np.array([[0, 1, 2], [0, 2, 3]]))
    return deck


if __name__ == '__main__':
    build(sys.argv[1]).write(sys.argv[2])
