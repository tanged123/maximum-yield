"""The FS-9B's own cockpit, from the mod's model: python3 cockpit.py <the mod's FS9Lawin.fs9-lawin bundle> <output folder>.

The hull around it is narrower here than the author's, and export.py squeezes the cabin that others see from outside. The crew sees
the author's at its full width, with the author's canopy, because the game hides the hull around a pilot's eye.

The author's instruments are drawings with drawn needles. The large ones are new here and work. The radar scope shows the T/A-30's map
or its targeting camera, and the telephone at the windscreen its weapons and countermeasures."""
import os, sys
import numpy as np
sys.path.append(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../shared/model'))
import bundle  # noqa: E402
from deck import Deck, corners, fitted, window  # noqa: E402
from dials import FEET, KNOTS, Dials  # noqa: E402

# Where the T/A-30's pilot looks from in our hull. The author's cockpit comes to them.
EYE = np.array([0, .699, 4.553])

# The pages of the T/A-30's screen picture. See Deck.screen.
MAP, CAMERA, WEAPONS = window(-430, -182, -72, 176), window(-371, -102, -19, 250), window(144, -256, 278, -72)

# The author's places for the middle of each face, and its radius. All look straight back.
FACE = 6.2334
SCOPE = (.106, .6985, FACE), .0325
DIALS = [((0, .63, FACE), .045, dict(drive='roll')), ((0, .524, FACE), .0415, dict(drive='heading')),
         ((-.106, .699, FACE), .033, dict(drive='speed', title='KM/H x100', values=(0, 14), high=1400 * KNOTS)),
         ((-.106, .6125, FACE), .033, dict(drive='mach', title='MACH', values=(0, 2), step=.5)),
         ((-.106, .526, FACE), .033, dict(drive='climb', title='M/S', values=(-60, 60), low=-3600 * FEET, high=3600 * FEET, step=20)),
         ((.106, .6125, FACE), .033, dict(drive='height', title='KM', values=(0, 12), high=12000 * FEET)),
         ((.106, .526, 6.2374), .036, dict(drive='fuel', title='FUEL %', values=(0, 100), high=1, step=20)),
         ((-.1835, .6075, FACE), .0255, dict(drive='ground', title='AGL x100 M', values=(0, 10), high=1000 * FEET)),
         ((-.1835, .67, FACE), .0195, dict(drive='clock', values=(0, 12), low=0, high=12, step=3, start=0, sweep=360, endless=True)),
         ((.1765, .627, 6.2368), .018, dict(drive='right engine', title='RPM', values=(0, 100), high=1, step=50)),
         ((.2285, .627, 6.2368), .018, dict(drive='load', title='G', values=(0, 9), step=3))]


def build(path):
    model = bundle.read(path)
    shift = EYE - model.places['CamPoint'][:3, 3]
    deck = Deck(EYE)
    bundle.wear(deck, 'cabin', model.materials['FS9_Cockpit'], 2048, 1024)
    deck.finishes['lid'] = deck.finishes['cabin']
    for name in ('cabin paint', 'lid paint'):
        deck.finish(name, tint=(.11, .135, .125, 1), smooth=.25)
    deck.finish('canopy', 'canopy')
    deck.finish('combiner', 'glass', tint=(.5, .7, .6, .08), smooth=.9)
    deck.picture('lamps', model.materials['FS9_Lamp'].picture('_BaseMap'))
    deck.picture('lamps-glow', model.materials['FS9_Lamp'].picture('_EmissionMap'))
    deck.finish('lamps', colour='lamps', glow='lamps-glow', light=(.35, .35, .35))

    place = lambda name: model.places[name][:3, 3] + shift
    deck.mover('Stick', 'stick', place('Stick'))
    deck.second_stick('Stick_WSO', place('Stick_WSO'))
    deck.mover('Throttle', 'throttle', place('Throttle'))

    def put(name, finishes, mover=''):
        part = model.parts[name]
        for material, t in part.faces:
            if material in finishes:
                deck.piece(finishes[material], part.v + shift, part.n, part.uv, t, mover)

    put('Cockpit_Interior', {'FS9_Cockpit': 'cabin', 'FS9_Lamp': 'lamps', 'FS9_Glass': 'combiner'})
    put('Windscreen', {'FS9_Cockpit': 'cabin', 'FS9_Skin': 'cabin paint', 'FS9_Glass': 'canopy'})
    for name in ('Canopy_F', 'Canopy_Arch', 'Canopy_R', 'Periscope_Mast', 'Periscope'):
        put(name, {'FS9_Cockpit': 'lid', 'FS9_Skin': 'lid paint', 'FS9_Glass': 'canopy'})
    for name in ('Stick', 'Stick_WSO', 'Throttle'):
        put(name, {'FS9_Cockpit': 'cabin'}, name)
    put('Throttle_WSO', {'FS9_Cockpit': 'cabin'})

    across, up = (1, 0, 0), (0, 1, 0)
    dials = Dials(deck, most=len(DIALS))
    for middle, radius, kind in DIALS:
        dials.add(middle + shift, across, up, radius, **kind)
    dials.done()

    (middle, radius) = SCOPE
    for part, page in ((MAP, 'without camera'), (CAMERA, 'with camera')):
        deck.round_screen(middle + shift - [0, 0, .002], across, up, radius, part, page)

    # The telephone's own screen is the only flat one of its size at the windscreen's left post.
    v = model.parts['Cockpit_Interior'].v
    near = v[(np.abs(v - (-.2131, .7339, 6.1505)) < (.0245, .0275, .0195)).all(1)]
    facing = np.array([.3535, .3969, -.8471])
    flat = near[np.abs((near - (-.2131, .7339, 6.1505)) @ facing) < .0004]
    assert len(np.unique(flat.round(4), axis=0)) == 4, len(flat)
    deck.screen(fitted(corners(flat, .0014), WEAPONS) + shift, WEAPONS)
    return deck


if __name__ == '__main__':
    build(sys.argv[1]).write(sys.argv[2])
