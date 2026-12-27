"""How fast the Sparrowhawk gets, worked out with the game's own formulas: speeds.py
It reads the numbers in SpeedRules.cs, so run it after changing them. The game was not run for this: a point in level flight at sea
level at full power, with the wings' and hull's drag, without trim drag."""
import re
from pathlib import Path

RULES = (Path(__file__).resolve().parent.parent / 'SpeedRules.cs').read_text(encoding='utf-8')
THRUST = [(float(a), float(b)) for a, b in re.findall(r'\(([\d.]+)f, ([\d.]+)f\)', re.search(r'Thrust = \{(.*?)\};', RULES).group(1))]
TIP_DRAG = float(re.search(r'TipDrag = ([\d.]+)f', RULES).group(1))
# The VT-7: weight without fuel, fuel, drag area and wing area. The gun's weight and drag area come on top.
EMPTY, FUEL, DRAG_AREA, WING, GUN, GUN_DRAG = 5890, 3650, 1.10, 41.4, 450, .12
AIR, LIFT = 1.225, 2.69                                # density in kg/m³, and lift of the wing for each radian


def thrust(speed):
    for (v0, f0), (v1, f1) in zip(THRUST, THRUST[1:]):
        if speed <= v1:
            return f0 + (f1 - f0) * (speed - v0) / (v1 - v0)
    return 0


def drag(speed, mass, stores):
    push = .5 * AIR * speed * speed
    angle = mass * 9.81 / (push * WING) / LIFT
    wing = .0126 + (.15 - .0126) * (angle / .2)**2     # the VT-7's wing, between its values at 0 and at 0.2 rad
    return push * (.5 * (DRAG_AREA + 2 * TIP_DRAG + GUN_DRAG + stores) + wing * WING)


def top(mass, stores):
    speed = 260.
    while speed > 60 and thrust(speed) < drag(speed, mass, stores):
        speed -= .5
    return speed * 3.6


if __name__ == '__main__':
    print(f'hovers with up to {THRUST[0][1] / 9.81:.0f} kg; without weapons and with full fuel it weighs {EMPTY + FUEL + GUN} kg')
    for name, load, stores in (('clean', 0, 0), ('bays full', 610, 0), ('bays and pylons full', 1610, .5)):
        print(f'{name}: {top(EMPTY + FUEL / 2 + GUN + load, stores):.0f} km/h')
