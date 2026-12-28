"""How fast the Bustard gets, how slowly it flies and how much runway it needs, worked out with the game's own formulas: speeds.py
It reads the numbers in PartRules.cs, so run it after changing them. The game was not run for this: a point in level flight with the
wings' and hull's drag, without trim drag, and propellers whose blades always stand at the best angle."""
import math
import re
from pathlib import Path

RULES = (Path(__file__).resolve().parent.parent / 'PartRules.cs').read_text(encoding='utf-8')
# The game's air: height in km, density in kg/m³, slope.
AIR = [(0, 1.225, -.0982), (9.983, .4031, -.0589), (14.996, .1922, -.032), (19.99, .0833, -.0153), (34.99, 0, 0)]
# The CI-22's wing section up to its stall, as the game has it: angle in radians, lift, drag.
LIFT = [(0, 0.001), (0.03, 0.172), (0.06, 0.34), (0.09, 0.499), (0.12, 0.645), (0.15, 0.772), (0.18, 0.876), (0.21, 0.953), (0.24, 0.996), (0.27, 0.994), (0.3, 0.893), (0.35, 0.701), (0.4, 0.728)]
DRAG = [(0, 0.008), (0.03, 0.0115), (0.06, 0.0218), (0.09, 0.0386), (0.12, 0.0615), (0.15, 0.0901), (0.18, 0.1243), (0.21, 0.1633), (0.24, 0.2043), (0.27, 0.2464), (0.3, 0.2895), (0.35, 0.3633), (0.4, 0.439)]
UPRIGHT = 'vstab1', 'vstab2', 'rudder'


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


def push(speed, height, power, efficiency=.38, blade_drag=.0006):
    """What one propeller pushes with at the steepest angle that its engine can still turn."""
    reach, turn, density = rule('Reach'), rule('Turns') * .1047, air(height)
    along, best = turn * reach * .75, 0
    through = math.hypot(along, speed)
    past = max((through - 300) / 30, 1)
    for tenth in range(800):
        pitch = math.radians(tenth / 10)
        attack = math.degrees(pitch - math.atan2(speed, along))
        if not 0 <= attack <= 7:
            continue
        flat = -along * math.sin(pitch) + speed * math.cos(pitch)
        grip, slow = density * math.pi * reach**2 * through * efficiency / past, density * through * blade_drag * past * 4
        back, ahead = 2 * math.sin(pitch) * flat * grip - along * slow, -2 * math.cos(pitch) * flat * grip - speed * slow
        if -back * along > min(power, rule('Torque') * turn):
            break
        best = ahead
    return best


def top(mass, height=0):
    """The best level speed in km/h."""
    _, wing, drag = parts()
    power = rule('Power') * air(height) / air(0) * min(1, 1 - (height - 1500) / 9500)
    speed = 60
    while speed < 260:
        pressure = .5 * air(height) * speed * speed
        needed = mass * 9.81 / (pressure * wing)
        angle = next((a / 200 for a in range(54) if between(LIFT, a / 200) >= needed), .27)
        if 2 * push(speed, height, power) < pressure * (.5 * drag + between(DRAG, angle) * wing):
            break
        speed += 1
    return speed * 3.6


def ground(mass):
    """Stall and lift-off speed with the flaps down (km/h), and the run to get there (m)."""
    wing = parts()[1] + 2 * rule('FlapArea')
    slowest, off = (math.sqrt(mass * 9.81 / (.5 * air(0) * wing * lift)) for lift in (max(y for _, y in LIFT), between(LIFT, .18)))
    speed, way = .5, 0
    while speed < off:
        speed += .1 * ((2 * push(max(speed, 1), 0, rule('Power')) - .5 * air(0) * speed**2 * (1.5 + .02 * wing)) / mass - .3)
        way += .1 * speed
    return slowest * 3.6, off * 3.6, way


if __name__ == '__main__':
    empty, wing, drag = parts()
    print(f'{empty:.0f} kg empty, {wing:.1f} m² of wing, {drag:.2f} m² of drag')
    for what, mass in (('half its fuel', empty + rule('Fuel') / 2), ('all its fuel', empty + rule('Fuel')), ('all its fuel and 6 t', empty + rule('Fuel') + 6000)):
        slowest, off, way = ground(mass)
        print(f'{what}: {top(mass):.0f} km/h at sea level, {top(mass, 3000):.0f} at 3 km; stalls at {slowest:.0f}, lifts off at {off:.0f} after {way:.0f} m')
