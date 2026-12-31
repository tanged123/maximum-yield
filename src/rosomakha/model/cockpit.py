"""The KR-37's own flight deck for two, from the mod's model: python3 cockpit.py <the mod's KR37Rosomakha.kr37-rosomakha bundle> <output folder>.

The author's screens and small instruments are drawings. Here the screens show pages of the FS-20's screen picture, and the four round
instruments are new, with needles that move."""
import os, sys
import numpy as np
sys.path.append(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../shared/model'))
import bundle  # noqa: E402
from deck import Deck, corners, fitted, window  # noqa: E402
from dials import FEET, KNOTS, Dials  # noqa: E402

# From the model to our aircraft, as in export.py.
SHIFT = np.array([0, 0, -2.1])

# The pages of the FS-20's screen picture: map with fuel and weight, targeting camera, weapons and engine, flight data beside the
# countermeasures, and the time. See Deck.screen.
MAP, CAMERA = window(-500, -187, 76, 197), window(-480, -102, 48, 250)
WEAPONS, FLIGHT, TIME = window(80, -98, 512, 256), window(-84, -256, 476, -96), window(-61, 213, 76, 251)

# How far below its place in the model a stick turns, and how far the throttle slides.
STICK_DROP, THROTTLE_BACK = .055, .07


def gauges(deck, part):
    """The four round instruments, two to each side of the middle screen."""
    dials = Dials(deck)
    kinds = {(-1, 1): dict(drive='roll'), (-1, -1): dict(drive='ground', title='AGL x100 M', values=(0, 10), high=1000 * FEET),
             (1, 1): dict(drive='speed', title='KM/H x100', values=(0, 16), high=1600 * KNOTS, step=4), (1, -1): dict(drive='right engine', title='RPM %', values=(0, 100), high=1, step=20)}
    v = part.v + SHIFT
    side, row = np.sign(v[:, 0]), np.sign(v[:, 1] - v[:, 1].mean())
    for (x, y), kind in kinds.items():
        rim = v[(side == x) & (row == y)]
        low, high = rim.min(0), rim.max(0)
        dials.add((low + high) / 2, (1, 0, 0), (high - low) * [0, 1, 1], (high - low)[0] / 2, **kind)
    dials.done()


def build(path):
    model = bundle.read(path)
    place = lambda name: model.places[name][:3, 3] + SHIFT
    deck = Deck(place('CamPoint'))
    bundle.wear(deck, 'deck', model.materials['KR37_Deck'], 2048, 1024)
    bundle.wear(deck, 'panels', model.materials['KR37_DeckPanels'], 2048, 1024)
    # The frame that opens with the canopy wears the same pictures. The plugin finds it by this name.
    deck.finishes['lid'] = deck.finishes['deck']
    deck.finish('combiner', 'glass', tint=(.22, .64, .53, .10), smooth=.96)
    deck.finish('canopy', 'canopy')
    deck.finish('blank', tint=(.01, .012, .014, 1), smooth=.6)

    for seat in ('Stick', 'Stick_WSO'):
        at = place(seat) - [0, STICK_DROP, 0]
        if seat == 'Stick':
            deck.mover(seat, 'stick', at)
        else:
            deck.second_stick(seat, at)
    deck.mover('Throttle', 'throttle', place('Throttle') - [0, 0, THROTTLE_BACK])

    def put(name, finish, mover='', shift=(0, 0, 0)):
        part = model.parts[name]
        for _, t in part.faces:
            deck.piece(finish, part.v + SHIFT + shift, part.n, part.uv, t, mover)

    put('Cockpit_Interior', 'deck')
    put('Cockpit_Switchgear', 'panels')
    put('Canopy_Frame_Int', 'lid')
    put('Canopy_InternalView', 'canopy')
    put('Cockpit_HUD_Glass', 'combiner')
    put('Stick', 'panels', 'Stick')
    put('Stick_WSO', 'panels', 'Stick_WSO')
    put('Throttle', 'panels', 'Throttle', (0, 0, -THROTTLE_BACK))
    gauges(deck, model.parts['Cockpit_Emit_Gauges'])

    left, right, middle, clock = (corners(model.parts[name].v + SHIFT) for name in ('Tacscreen', 'WsoDisplay', 'CenterSysDisplay', 'Cockpit_Clock'))
    for blank in ('Tacscreen', 'WsoDisplay', 'CenterSysDisplay', 'Cockpit_Clock', 'MissileWarning_Lamp'):
        put(blank, 'blank')
    deck.screen(fitted(left, MAP), MAP, 'without camera')
    deck.screen(fitted(left, CAMERA), CAMERA, 'with camera')
    deck.screen(fitted(middle, WEAPONS), WEAPONS)
    deck.screen(fitted(right, FLIGHT), FLIGHT)
    deck.screen(fitted(clock, TIME), TIME, 'without camera')
    return deck


if __name__ == '__main__':
    build(sys.argv[1]).write(sys.argv[2])
