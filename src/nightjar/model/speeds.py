"""How fast the Nightjar gets at each height, worked out with the game's own formulas: speeds.py
It reads the numbers in SpeedRules.cs, so run it after changing them. The game was not run for this: a point in level flight with
the wings' and hull's drag, without trim drag."""
import re
from math import cos, radians, sin
from pathlib import Path

HERE = Path(__file__).resolve().parent
RULES = (HERE.parent / 'SpeedRules.cs').read_text(encoding='utf-8')
MORE_THRUST = float(re.search(r'MoreThrust = ([\d.]+)f', (HERE.parent / 'Handling.cs').read_text(encoding='utf-8')).group(1))
# The KR-67: weight without fuel, fuel, dry thrust and afterburner of both engines, drag area, wing area, afterburner fuel each second.
EMPTY, FUEL, DRY, BURNER, DRAG_AREA, WING, BURN = 17300, 8200, 200000, 74000, 1.8636, 102.5, 13
# The game's air: height in km, density in kg/m³, slope.
AIR = [(0, 1.225, -.0982), (9.983, .4031, -.0589), (14.996, .1922, -.032), (19.99, .0833, -.0153), (34.99, 0, 0)]


def table(name):
    row = re.search(rf'\b{name} = \{{(.*?)\}};', RULES).group(1)
    return [(float(a), float(b)) for a, b in re.findall(r'\(([\d.]+)f, ([\d.]+)f\)', row)]


SPEED, THRUST = table('EngineSpeed'), table('Thrust')
THINNEST = float(re.search(r'ThinnestAir = ([\d.]+)f', RULES).group(1))


def at(steps, height):
    for (h0, v0), (h1, v1) in zip(steps, steps[1:]):
        if height <= h1:
            return v0 + (v1 - v0) * max(0, height - h0) / (h1 - h0)
    return steps[-1][1]


def air(height):
    km = max(0, height / 1000)
    for (x0, y0, s0), (x1, y1, s1) in zip(AIR, AIR[1:]):
        if km <= x1:
            d, t = x1 - x0, (km - x0) / (x1 - x0)
            return (2 * t**3 - 3 * t * t + 1) * y0 + (t**3 - 2 * t * t + t) * d * s0 + (3 * t * t - 2 * t**3) * y1 + (t**3 - t * t) * d * s1
    return 0


def drag(speed, height, mass):
    push = .5 * air(height) * speed * speed
    angle = min(mass * 9.81 / (push * WING), .9) / 2.69
    wing = .01 + (.04 * (angle / .12)**2 if angle < .12 else .05 + .4 * (angle - .12))
    return push * (.5 * DRAG_AREA + wing * WING)


def thrust(speed, height):
    if air(height) < THINNEST:
        return 0
    most = at(SPEED, height)
    fade = max(1 - 5 * (speed - most) / most, 0) if speed > most else 1
    return DRY * MORE_THRUST * at(THRUST, height) * fade + BURNER * min(max(air(height), .4), 1)


def top(height, mass=EMPTY + FUEL / 2):
    speed = 200
    while speed < 2000 and thrust(speed, height) > drag(speed, height, mass):
        speed += 1
    return speed


def climb(height=20000):
    """From just after take-off to its best speed: seconds, metres flown, fuel left."""
    v, h, angle, t, x, fuel = 250, 50, 0, 0, 0, FUEL
    while fuel > 0 and not (h > height - 200 and v > .98 * top(height)):
        mass = EMPTY + fuel
        steep = 12 if h < height and (v > 400 or h < 8000 and v > 330) else 0
        angle += max(-.03, min(.03, radians(steep) - angle))
        v += (thrust(v, h) - drag(v, h, mass)) / mass - 9.81 * sin(angle)
        h, x, fuel, t = h + v * sin(angle), x + v * cos(angle), fuel - BURN, t + 1
    return t, x, fuel


if __name__ == '__main__':
    for height in (0, 3000, 6000, 9000, 12000, 15000, 18000, 20000, 22000, 25000):
        print(f'{height / 1000:4.0f} km {top(height) * 3.6:6.0f} km/h')
    seconds, metres, left = climb()
    print(f'to 98% of its best speed at 20 km: {seconds} s, {metres / 1000:.0f} km, {left} kg of {FUEL} left, enough for {left / BURN / 60:.0f} more minutes')
