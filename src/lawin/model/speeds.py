"""How fast the Lawin gets, how slowly it flies, how it turns and how much runway it needs, worked out with the game's own formulas:
speeds.py. It reads the numbers in PartRules.cs, so run it after changing them. The game was not run for this: a point in level flight
with the wings' and hull's drag, without trim drag. For the T/A-30 the same sum gives 1,177 km/h at sea level, where its card says 1,060."""
import math
import re
from pathlib import Path

RULES = (Path(__file__).resolve().parent.parent / 'PartRules.cs').read_text(encoding='utf-8')
# The game's air: height in km, density in kg/m³, slope.
AIR = [(0, 1.225, -.0982), (9.983, .4031, -.0589), (14.996, .1922, -.032), (19.99, .0833, -.0153), (34.99, 0, 0)]
# The T/A-30's wing section up to its stall, as the game has it: angle in radians, lift, drag.
LIFT = [(0, 0.0), (0.03, 0.15), (0.06, 0.297), (0.09, 0.437), (0.12, 0.569), (0.15, 0.688), (0.18, 0.793), (0.21, 0.879), (0.24, 0.944), (0.27, 0.986), (0.3, 1.0)]
DRAG = [(0, 0.0126), (0.03, 0.019), (0.06, 0.0346), (0.09, 0.0568), (0.12, 0.0828), (0.15, 0.1098), (0.18, 0.1353), (0.21, 0.1566), (0.24, 0.1764), (0.27, 0.1957), (0.3, 0.2146)]
UPRIGHT = 'vstab1', 'vstab2', 'rudder', 'cockpit_F'


def rule(name):
    return float(re.search(rf'\b{name} = (-?[\d.]+(?:e\d+)?)f', RULES).group(1))


def parts():
    """Weight, wing area and drag area of the whole aircraft. Only what lies flat holds it up."""
    mass = wing = drag = 0
    for name, text in re.findall(r'\["(.+?)"\] = new Entry\((.+?)\)', RULES):
        numbers = [float(n.rstrip('f')) for n in text.split(', ')]
        count = 2 if abs(numbers[3]) > .01 else 1
        mass += numbers[0] * count
        drag += numbers[2] * count
        if name not in UPRIGHT:
            wing += numbers[1] * count
    return mass, wing, drag


def between(table, x):
    for (x0, y0), (x1, y1) in zip(table, table[1:]):
        if x <= x1:
            return y0 + (y1 - y0) * max(x - x0, 0) / (x1 - x0)
    return table[-1][1]


def air(height):
    km = height / 1000
    for (x0, y0, s0), (x1, y1, s1) in zip(AIR, AIR[1:]):
        if km <= x1:
            d, t = x1 - x0, (km - x0) / (x1 - x0)
            return (2 * t**3 - 3 * t * t + 1) * y0 + (t**3 - 2 * t * t + t) * d * s0 + (3 * t * t - 2 * t**3) * y1 + (t**3 - t * t) * d * s1
    return 0


def angle_for(mass, pressure, wing):
    needed = mass * 9.81 / (pressure * wing)
    return next((a / 1000 for a in range(300) if between(LIFT, a / 1000) >= needed), .3)


def thrust(height):
    """The engine fades with height, down to nothing at 15 km."""
    share = min(max(height / 14988, 0), 1)
    return 2 * rule('Thrust') * (1 - 3 * share**2 + 2 * share**3)


def top(mass, height=0, stores=0., wing=None, drag=None, push=None):
    """The best level speed in km/h."""
    _, own_wing, own_drag = parts()
    wing, drag, push, speed = wing or own_wing, (drag or own_drag) + stores, push or thrust(height), 100
    while speed < 700:
        pressure = .5 * air(height) * speed * speed
        if push < pressure * (.5 * drag + between(DRAG, angle_for(mass, pressure, wing)) * wing):
            break
        speed += 1
    return speed * 3.6


def ground(mass):
    """Stall and lift-off speed with the flaps down (km/h), and the run to get there (m)."""
    wing = parts()[1] + 2 * rule('FlapArea')
    slowest, off = (math.sqrt(mass * 9.81 / (.5 * air(0) * wing * lift)) for lift in (1., between(LIFT, .2)))
    speed, way = .5, 0
    while speed < off:
        speed += .1 * ((thrust(0) - .5 * air(0) * speed**2 * (1. + .02 * wing)) / mass - .3)
        way += .1 * speed
    return slowest * 3.6, off * 3.6, way


def turn(mass, g):
    """The slowest speed for this many g (km/h), and the g it can hold without slowing down at 800 km/h."""
    wing = parts()[1]
    pressure = .5 * air(0) * (800 / 3.6)**2
    holds = next((n / 10 for n in range(120, 9, -1) if between(LIFT, .3) * pressure * wing > n / 10 * mass * 9.81
                  and thrust(0) > pressure * (.5 * parts()[2] + between(DRAG, angle_for(mass * n / 10, pressure, wing)) * wing)), 0)
    return math.sqrt(g * mass * 9.81 / (.5 * air(0) * wing)) * 3.6, holds


if __name__ == '__main__':
    empty, wing, drag = parts()
    print(f"{empty:.0f} kg empty, {wing:.1f} m² of wing, {drag:.2f} m² of drag; the T/A-30 by the same sum: {top(6111 + 1000, 0, 0, 57.4, .387, 63200):.0f} km/h")
    for what, mass, stores in (('half its fuel', empty + rule('Fuel') / 2, 0), ('all its fuel', empty + rule('Fuel'), 0), ('all its fuel and 2.5 t', empty + rule('Fuel') + 2500, 1.2)):
        slowest, off, way = ground(mass)
        corner, holds = turn(mass, 8)
        print(f'{what}: ' + ', '.join(f'{top(mass, km * 1000, stores):.0f} km/h at {km} km' for km in (0, 5, 9)) + f'; stalls at {slowest:.0f}, lifts off at {off:.0f} after {way:.0f} m; '
              f'8 g from {corner:.0f} km/h, holds {holds} g at 800')
