"""What the B-1B's flight deck lacks: panels below the instruments, on the side consoles and ahead of the throttles, pedals, grips, wall fittings.

python3 lancer_cabin.py <what LOOKS_WORK's b1b_extract.py unpacked: acts.pkl> <folder of the .bin files> <work folder>
Nothing of the mod's is in the result; its flight deck only shades ours. The axes of the mod's flight deck, metres.
"""
import math, os, pickle, sys
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path += [os.path.join(HERE, '../../../shared/model'), os.path.join(HERE, '../../su25/model')]
import cabin_labels, cabin_painter, forms
from cabin_kit import Kit, beside, chain, grip, knob, lamp, place, plate, switch

SHEET, DETAIL = 2048, 2900              # the labels' sheet, and how many points a metre gets there
STICK = (.49, .88, 16.74)               # what the mod's sticks turn about, on the right; the left one is mirrored
# name: half width, half depth. The front of a panel is at the top of its picture.
PANELS = {'gear': (.082, .074), 'light': (.082, .074), 'hyd': (.082, .074), 'fuel': (.262, .074), 'trim': (.074, .042), 'oxygen': (.043, .072), 'intercom': (.058, .076), 'outside': (.07, .072),
          'ice': (.08, .082), 'breakers': (.088, .1), 'radio': (.1, .062), 'nav': (.1, .064)}


def layout():
    """Places on the sheet, in rows from the deepest panel to the flattest"""
    places, x, y, row = {}, 0, 0, 0
    for name, (w, d) in sorted(PANELS.items(), key=lambda p: -p[1][1]):
        a, b = round(2 * w * DETAIL), round(2 * d * DETAIL)
        if x + a > SHEET: x, y, row = 0, y + row + 8, 0
        assert y + b <= SHEET; places[name] = (x, y, a, b); x += a + 8; row = max(row, b)
    return places


PLACES = layout()
UV = {name: cabin_labels.corners(at, SHEET) for name, at in PLACES.items()}
ROWS = lambda n, step: [(i - (n - 1) / 2) * step for i in range(n)]


# Where the mod's own faces are.
def front(x, y): return place(x, y, 17.0525 + (y - 1.12) * .1058 - .0005, math.pi / 2 - .1054)
def side(s, x, z): return place(s * x, 1.2005, z)
def middle(x, z): return place(x, 1.034 + (z - 16.75) * .185 + .0005, z, .183)
def wall(z): return .955 - (z - 16.4) * .14


def dial(k, at, r=.026):
    """A round gauge; its face is on the sheet below"""
    n = 24; p = [(q * math.cos(2 * math.pi * j / n), h, q * math.sin(2 * math.pi * j / n)) for q, h in ((r * 1.16, 0), (r * 1.12, .005), (r, .005), (r, .0006)) for j in range(n)]
    k.add(p, [(i * n + j, (i + 1) * n + j, (i + 1) * n + (j + 1) % n, i * n + (j + 1) % n) for i in range(3) for j in range(n)], 'black', at=at)


def needle(k, at, r, turn):
    a = chain(at, place(0, .0012, 0, 0, 0, turn)); k.box((-.0009, 0, -.004), (.0009, .0012, r * .82), 'white', a); k.lathe([(.0032, 0), (.0028, .0022)], 'black', a, 10)


def build():
    k = Kit(); at = beside; panel = lambda where, name: plate(k, where, *PANELS[name], UV[name], .01)
    for s in (-1, 1):
        # below the instruments, from the wall to the middle
        f = panel(front(s * .738, 1.345), 'gear')
        k.box((-.012, 0, -.045), (.012, .006, .045), 'black', at(f, -.045, .002), .002); a = chain(at(f, -.045, .02), place(0, .004, 0, -.25)); k.box((-.0035, 0, -.0035), (.0035, .045, .0035), 'metal', a)
        k.lathe([(.013, -.007), (.0155, -.004), (.0155, .004), (.013, .007)], 'red', chain(a, place(0, .05, 0, 0, math.pi / 2)), 20)
        for x, z in ((.028, .03), (.012, .008), (.044, .008)): lamp(k, at(f, x, z), 'green')
        switch(k, at(f, .012, -.036), True, 'red'); switch(k, at(f, .044, -.036), False)
        f = panel(front(s * .556, 1.345), 'light')
        for z in (-.032, .02):
            for x in ROWS(3, .05): knob(k, at(f, x, z), .0105)
        f = panel(front(s * .374, 1.345), 'hyd')
        for i, x in enumerate((-.04, .04)): dial(k, at(f, x, .014)); needle(k, at(f, x, .014), .026, -.7 + .3 * i)
        for x in ROWS(4, .036): switch(k, at(f, x, -.048), tall=.013)
        f = panel(front(s * .4935, 1.186), 'trim')
        for i, x in enumerate((-.044, 0, .044)): switch(k, at(f, x, -.006), i == 1) if i == 1 else knob(k, at(f, x, -.006), .009)
        # side console, from the front
        f = panel(side(s, .82, 16.9), 'oxygen'); k.lathe([(.017, 0), (.017, .005), (.014, .008), (.019, .016), (.019, .021), (.013, .024)], 'green', at(f, 0, .012), 20); switch(k, at(f, -.018, -.038)); switch(k, at(f, .018, -.038))
        f = panel(side(s, .834, 16.744), 'intercom')
        for z in (.03, -.012):
            for x in ROWS(3, .034): knob(k, at(f, x, z), .008, .011)
        k.lathe([(.013, 0), (.013, .004), (.011, .012)], 'black', at(f, 0, -.05), 18)
        f = panel(side(s, .848, 16.588), 'outside')
        for z in (.026, -.03):
            for i, x in enumerate(ROWS(4, .032)): switch(k, at(f, x, z), (i + (z > 0)) % 3 > 0, tall=.014)
        f = panel(side(s, .862, 16.426), 'ice')
        for i, x in enumerate(ROWS(4, .036)): switch(k, at(f, x, -.036), i != 1, 'red' if i == 3 else None); lamp(k, at(f, x, .03), ('green', 'amber', 'green', 'red')[i])
        f = panel(side(s, .872, 16.236), 'breakers')
        for r in range(5):
            for i in range(6):
                if (r * 5 + i) % 11 != 7: k.lathe([(.0058, 0), (.0058, .003), (.0036, .0035), (.0036, .009), (.0026, .0105)], 'black', at(f, -.065 + .026 * i, -.07 + .037 * r), 10)
        # ahead of the throttles
        f = panel(middle(s * .108, 16.965), 'radio')
        k.box((-.05, 0, .013), (.05, .003, .036), 'black', f, .001)
        for x in (-.072, .072): knob(k, at(f, x, -.028), .0125, .016)
        for x in ROWS(4, .022): k.box((x - .008, 0, -.036), (x + .008, .005, -.02), 'grey', f, .0015)
        f = panel(middle(s * .108, 16.829), 'nav')
        for r in range(3):
            for i in range(4): k.box((-.076 + .019 * i, 0, -.036 + .02 * r), (-.0605 + .019 * i, .0045, -.0205 + .02 * r), 'grey', f, .0015)
        knob(k, at(f, .05, .016), .0145, .016); switch(k, at(f, .034, -.034)); switch(k, at(f, .068, -.034), False)
        # pedals, on arms from the bulkhead, and a rail on the floor between them
        for x in (.671, .316):
            a = chain(place(s * x, .9, 17.27), place(0, 0, 0, 1.05)); k.box((-.058, -.012, -.075), (.058, 0, .075), 'metal', a, .004)
            for i in range(6): k.box((-.05, 0, -.063 + .0215 * i), (.05, .004, -.055 + .0215 * i), 'black', a)
            k.tube([(s * x, .9, 17.285), (s * x, .84, 17.38), (s * x, .84, 17.52)], .012, 'metal'); k.box((s * x - .025, .7, 17.02), (s * x + .025, .708, 17.5), 'metal', bevel=.003)
        # wall: ribs, two cables in clips, a vent and a pocket for papers
        for z in (16.18, 16.46, 16.74): a = s * wall(z); b = a - s * .012; k.box((min(a, b), 1.2, z - .014), (max(a, b), 1.47, z + .014), 'slate')
        zz = np.linspace(16.05, 16.8, 12)
        for y, r, paint in ((1.452, .0075, 'black'), (1.433, .005, 'grey')): k.tube([(s * (wall(z) - .013), y + .002 * math.sin(11 * z), z) for z in zz], r, paint)
        for z in np.arange(16.11, 16.8, .13): a = s * (wall(z) - .002); b = a - s * .021; k.box((min(a, b), 1.424, z - .005), (max(a, b), 1.464, z + .005), 'dark')
        a = chain(place(s * (wall(16.86) - .004), 1.36, 16.86), place(0, 0, 0, 0, s * math.pi / 2)); k.lathe([(.034, 0), (.034, .006), (.027, .009), (.024, .02), (.015, .025)], 'black', a, 22); k.lathe([(.012, .0245), (.012, .0265)], 'dark', a, 16)
        a, b = s * (wall(16.33) - .004), s * (wall(16.33) - .036); k.box((min(a, b), 1.215, 16.23), (max(a, b), 1.35, 16.43), 'dark', bevel=.004); k.box((min(a, b) + .007, 1.33, 16.245), (max(a, b) - .007, 1.372, 16.415), 'paper')
        # grip on the mod's bare stick
        k.group = 'stick left' if s < 0 else 'stick right'; grip(k, place(s * .49, 1.285, 16.692, -.17)); k.lathe([(.0235, -.03), (.0235, .004), (.019, .008)], 'black', place(s * .49, 1.278, 16.693, -.17), 18); k.group = 'tub'
    f = panel(front(0, 1.345), 'fuel')
    for i, x in enumerate(ROWS(8, .054)): switch(k, at(f, x, -.036), i not in (2, 5), 'red' if i in (0, 7) else None); lamp(k, at(f, x, .004), ('green', 'green', 'amber', 'green', 'green', 'amber', 'green', 'green')[i])
    return k


def labels():
    D = {}
    def write(name): return lambda draw: D.setdefault(name, draw)
    @write('gear')
    def _(t, line, ring): t(-.045, .058, 'LDG GEAR', 4); t(-.066, .038, 'UP', 3.2); t(-.066, -.034, 'DN', 3.2); t(.028, .046, 'N', 3.2); t(.012, -.008, 'L', 3.2); t(.044, -.008, 'R', 3.2); t(.012, -.06, 'EMER', 3.2); t(.044, -.06, 'HORN', 3.2)
    @write('light')
    def _(t, line, ring):
        t(0, .06, 'INTERIOR LIGHTS', 4)
        for z, row in ((-.032, ('CONSOLE', 'FLOOD', 'STORM')), (.02, ('FLT INST', 'ENG INST', 'CAUTION'))):
            for x, w in zip(ROWS(3, .05), row): ring(x, z, .0145); t(x, z + .0255, w, 3.2)
    @write('hyd')
    def _(t, line, ring):
        for x, w in ((-.04, 'HYD 1-2'), (.04, 'HYD 3-4')): ring(x, .014, .0185, 12, 280); t(x, .055, w, 3.8); t(x, .0, 'PSI', 2.8)
        for x, w in zip(ROWS(4, .036), '1234'): t(x, -.0285, w, 3.4)
    @write('trim')
    def _(t, line, ring):
        for x, w in zip((-.044, 0, .044), ('YAW', 'TRIM', 'PEDALS')): t(x, .021, w, 3.4)
    @write('oxygen')
    def _(t, line, ring): t(0, .046, 'OXYGEN', 4); t(-.018, -.016, 'ON', 3.2); t(.018, -.016, '100%', 3.2)
    @write('intercom')
    def _(t, line, ring):
        t(0, .064, 'INTERCOM', 4)
        for z, row in ((.03, ('UHF1', 'UHF2', 'HF')), (-.012, ('INT', 'CALL', 'TONE'))):
            for x, w in zip(ROWS(3, .034), row): t(x, z + .0175, w, 3)
        ring(0, -.05, .0165, 5, 200)
    @write('outside')
    def _(t, line, ring):
        t(0, .06, 'EXTERIOR LIGHTS', 4); line((-.06, -.001), (.06, -.001), wide=.0005)
        for z, row in ((.026, ('NAV', 'STROBE', 'FORM', 'REFUEL')), (-.03, ('LDG', 'TAXI', 'WING', 'TAIL'))):
            for x, w in zip(ROWS(4, .032), row): t(x, z + .0195, w, 3); t(x, z - .0175, 'OFF', 2.6)
    @write('ice')
    def _(t, line, ring):
        t(0, .068, 'ANTI-ICE', 4.2)
        for x, w in zip(ROWS(4, .036), ('PITOT', 'ENG', 'WSHLD', 'EMER')): t(x, .012, w, 3.4); t(x, -.012, 'ON', 2.8); t(x, -.06, 'OFF', 2.8)
    @write('breakers')
    def _(t, line, ring):
        words = 'GEN 1,GEN 2,GEN 3,GEN 4,BATT,APU,TFR,INS,DOPP,RALT,ILS,TACAN,FLAPS,SLATS,SWEEP,SCAS,TRIM,STBY,BAY 1,BAY 2,BAY 3,DOORS,JETT,ARM,ECM,CHAFF,FLARE,RWR,IFF,UHF'.split(',')
        t(0, .0915, 'CIRCUIT BREAKERS', 3.6)
        for r in range(5):
            for i in range(6): t(-.065 + .026 * i, -.07 + .037 * r - .0125, words[r * 6 + i], 2.8); ring(-.065 + .026 * i, -.07 + .037 * r, .007, 1, 0)
    @write('radio')
    def _(t, line, ring): t(0, .048, 'UHF', 4); ring(-.072, -.028, .017); ring(.072, -.028, .017); t(-.072, .001, 'VOL', 3.4); t(.072, .001, 'MODE', 3.4); [t(x, -.0475, w, 3.2) for x, w in zip(ROWS(4, .022), ('100', '10', '1', '.1'))]
    @write('nav')
    def _(t, line, ring): t(-.04, .047, 'NAV COMPUTER', 3.8); t(.05, .047, 'TERRAIN', 3.8); ring(.05, .016, .0195, 6, 240); t(.034, -.0125, 'TFR', 3.2); t(.068, -.0125, 'STBY', 3.2)
    @write('fuel')
    def _(t, line, ring):
        t(0, .057, 'FUEL TRANSFER', 4.6); line((-.24, .044), (-.05, .044), wide=.0006); line((.05, .044), (.24, .044), wide=.0006)
        for x, w in zip(ROWS(8, .054), ('DUMP L', 'L WING', 'FWD', 'BAY 1', 'BAY 2', 'AFT', 'R WING', 'DUMP R')): t(x, .025, w, 3.8); t(x, -.0125, 'OPEN', 2.8); t(x, -.06, 'SHUT', 2.8)
    im = Image.new('RGB', (SHEET, SHEET), cabin_labels.GROUND)
    for name, (x, y, w, h) in PLACES.items(): im.paste(cabin_labels.face(w, h, *PANELS[name], D[name]), (x, y))
    return cabin_labels.worn(im, 1)


def deck(acts):
    """The mod's flight deck, for the shade on ours. Its windows would shade too."""
    points, faces = [], []; model = pickle.load(open(acts, 'rb'))['B1B_Cockpit']
    for part in model['parts']:
        if 'Glass' in part['name'] or 'Stick' in part['name']: continue
        o = len(points); points += (part['v'] + model['pivots'][part['parent']][2]).tolist(); faces += [[o + int(q) for q in t] for t in part['t'] if len(set(t.tolist())) == 3]
    return points, faces


def main(acts, out, work):
    left = (-STICK[0],) + STICK[1:]; made = list(cabin_painter.models(cabin_painter.bake(build(), work + '/deck.png', 1024, around=deck(acts)), {'stick left': left, 'stick right': STICK}))
    labels().save(work + '/deck_labels.png'); os.makedirs(out, exist_ok=True); to = lambda f: os.path.join(out, f); picture = lambda f: forms.picture(Image.open(os.path.join(work, f)).convert('RGBA'))
    forms.pack.write(to('b1b_deck.bin'), forms.models(made)); forms.pack.write(to('b1b_deck_paint.bin'), picture('deck.png')); forms.pack.write(to('b1b_deck_labels.bin'), picture('deck_labels.png'))


if __name__ == '__main__': main(*sys.argv[1:])
