"""The RH-68's own cockpit, from the mod's model: python3 cockpit.py <the mod's RH68Sparrowhawk.rh68 bundle> <output folder>.

It has no windows. The author draws the outside on the inner faces of the canopy, between thin frames. Here they are clear, because the
game draws a cockpit over what lies outside, and the plugin hides the hull around the crew. The four screens show the VT-7's pages."""
import os, sys
import numpy as np
sys.path.append(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../shared/model'))
import bundle  # noqa: E402
from deck import Deck, corners, fitted, window  # noqa: E402

# From the model to our aircraft, as in export.py.
SHIFT = np.array([0, 1.3, -.6])

# The pages of the VT-7's screen picture: the map, the targeting camera, engines and fuel, weapons, and flight data. See Deck.screen.
MAP, CAMERA = window(-438, -182, -64, 176), window(-459, -102, 69, 250)
ENGINES, WEAPONS, FLIGHT = window(119, -102, 507, 251), window(144, -256, 278, -90), window(335, -256, 475, -92)

# How far below its place in the model the stick turns, and how far the throttle slides.
STICK_DROP, THROTTLE_WAY = .045, .06


def build(path):
    model = bundle.read(path)
    place = lambda name: model.places[name][:3, 3] + SHIFT
    deck = Deck(place('CamPoint'))
    cockpit = model.materials['RH68_Cockpit']
    bundle.wear(deck, 'cabin', cockpit, 1024, 1024, glow='cabin-glow', light=cockpit.colours['_EmissionColor'][:3])
    deck.picture('cabin-glow', cockpit.picture('_EmissionMap'), 512)
    deck.picture('labels', model.materials['RH68_Displays_Emit'].picture('_EmissionMap'), 2048)
    deck.finish('labels', glow='labels', tint=(.004, .005, .006, 1), light=(1.1, 1.1, 1.1), smooth=.6)
    deck.finish('blank', tint=(.004, .005, .006, 1), smooth=.6)
    # Four plain colours.
    deck.picture('lamps', model.materials['RH68_Lights_Emit'].picture('_EmissionMap'), 64)
    deck.finish('lamps', glow='lamps', tint=(.01, .01, .01, 1), light=(.8, .8, .8))
    deck.finish('view', 'glass', tint=(.012, .016, .022, .12), smooth=.4)

    deck.mover('Stick', 'stick', place('Stick') - [0, STICK_DROP, 0])
    deck.mover('Throttle', 'lever', place('Throttle'), (0, 0, 1), (0, 1, -THROTTLE_WAY, THROTTLE_WAY), slides=True)

    def put(name, finish, mover=''):
        part = model.parts[name]
        for _, t in part.faces:
            deck.piece(finish, part.v + SHIFT, part.n, part.uv, t, mover)

    for name in ('Cockpit_Interior', 'Canopy_Frame_Int', 'Cockpit_EvSwitch', 'Cockpit_GearLever'):
        put(name, 'cabin')
    for name in ('Stick', 'Throttle'):
        put(name, 'cabin', name)
    put('Cockpit_Emit_Gauges', 'labels')
    for name in ('Cockpit_Emit_Lamps', 'XVS_GlowRim'):
        put(name, 'lamps')
    put('Canopy_Int', 'view')

    for name, pages in (('Tacscreen', ((MAP, 'without camera'), (CAMERA, 'with camera'))), ('CenterSysDisplay', ((ENGINES, 'always'),)),
                        ('XVS_SidePanel_L', ((WEAPONS, 'always'),)), ('XVS_SidePanel_R', ((FLIGHT, 'always'),))):
        # The author's picture for the first one was the game's own.
        put(name, 'blank' if name == 'Tacscreen' else 'labels')
        glass = corners(model.parts[name].v + SHIFT)
        for part, page in pages:
            deck.screen(fitted(glass, part), part, page)
    return deck


if __name__ == '__main__':
    build(sys.argv[1]).write(sys.argv[2])
