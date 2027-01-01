"""How fast the Nightjar gets at each height, worked out with the game's own formulas: speeds.py
It reads the numbers in SpeedRules.cs and Handling.cs, so run it after changing them. The game was not run for this: a point in level flight with
the wings' and hull's drag, without trim drag."""
import re
from math import cos, radians, sin
from pathlib import Path

HERE = Path(__file__).resolve().parent
RULES = (HERE.parent / 'SpeedRules.cs').read_text(encoding='utf-8')
HANDLING = (HERE.parent / 'Handling.cs').read_text(encoding='utf-8')
MORE_THRUST, LIFT, CORNER, G_LIMIT = (float(re.search(rf'\b{name} = ([\d.]+)f', HANDLING).group(1)) for name in ('MoreThrust', 'Lift', 'CornerSpeed', 'GLimit'))
# The KR-67: weight without fuel, fuel, dry thrust and afterburner of both engines, drag area, wing area, afterburner fuel each second.
EMPTY, FUEL, DRY, BURNER, DRAG_AREA, WING, BURN = 17300, 8200, 200000, 74000, 1.8636, 102.5 * LIFT, 13
MACH_4 = 4170  # km/h, as the game counts it at 30 km
MILESTONES = (1000, 1500, 1800, 2500, 3500, MACH_4, 4500)
# The game's air: height in km, density in kg/m³, slope.
AIR = [(0, 1.225, -.0982), (9.983, .4031, -.0589), (14.996, .1922, -.032), (19.99, .0833, -.0153), (34.99, 0, 0)]


def table(name):
    row = re.search(rf'\b{name} = \{{(.*?)\}};', RULES).group(1)
    return [(float(a), float(b)) for a, b in re.findall(r'\(([\d.]+)f, ([\d.]+)f\)', row)]


def number(name):
    value = re.search(rf'\b{name} = ([\d.]+)f( / 3\.6f)?', RULES)
    return float(value.group(1)) / (3.6 if value.group(2) else 1)


TURBINE, SCRAM = table('Turbine'), table('Scram')
TURBINE_SPEED, SCRAM_SPEED, THINNEST = number('TurbineSpeed'), number('ScramSpeed'), number('ThinnestAir')
RIDE, RIDE_FROM, RIDE_FULL = table('Ride'), number('RideFrom'), number('RideFull')
LIGHT_SPEED, LIGHT_HEIGHT = number('LightSpeed'), number('LightHeight')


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


def wings(speed, height):
    """The wing area, with what the shock wave adds."""
    return WING * (1 + (at(RIDE, height) - 1) * min(1, max(0, (speed - RIDE_FROM) / (RIDE_FULL - RIDE_FROM))))


def nose_up(speed, height, mass):
    """Degrees that it needs to stay level."""
    return mass * 9.81 / (.5 * air(height) * speed * speed * wings(speed, height)) / 2.69 * 57.3


def drag(speed, height, mass):
    area = wings(speed, height)
    push = .5 * air(height) * speed * speed
    angle = min(mass * 9.81 / (push * area), .9) / 2.69
    wing = .01 + (.04 * (angle / .12)**2 if angle < .12 else .05 + .4 * (angle - .12))
    return push * (.5 * DRAG_AREA + wing * area)


def thrust(speed, height, lit=None, throttle=1.):
    """The afterburner needs more than 0.9 of the throttle."""
    if air(height) < THINNEST:
        return 0
    if lit is None:
        lit = speed >= LIGHT_SPEED and height >= LIGHT_HEIGHT
    most = SCRAM_SPEED if lit else TURBINE_SPEED
    fade = max(1 - 5 * (speed - most) / most, 0) if speed > most else 1
    return DRY * MORE_THRUST * at(SCRAM if lit else TURBINE, height) * fade * min(1, throttle + .075) + BURNER * min(max(air(height), .4), 1) * max(0, throttle * 10 - 9)


def top(height, mass=EMPTY + FUEL / 2):
    """The fastest it can hold at this height, however it got there."""
    for speed in range(2000, 100, -1):
        if thrust(speed, height) > drag(speed, height, mass):
            return speed
    return 0


def climb(height=22000):
    """From just after take-off to its best speed: seconds, metres flown, fuel left, when the scramjets lit, and when it passed the MILESTONES."""
    v, h, angle, t, x, fuel, lit = 150, 50, 0, 0, 0, FUEL, None
    passed = {}
    best = top(height)
    while fuel > 0 and not (h > height - 300 and v > .97 * best):
        mass = EMPTY + fuel
        if lit is None and h >= LIGHT_HEIGHT and v >= LIGHT_SPEED:
            lit = t
        # Up to 11.5 km on the turbines, level there until the scramjets light, then up as the speed grows.
        goal = 11500 if lit is None else min(height, 11500 + max(0, v - 700) * 17)
        steep = max(-5, min(14 if v > 250 else 4, (goal - h) / 60))
        angle += max(-.03, min(.03, radians(steep) - angle))
        v += (thrust(v, h, lit is not None) - drag(v, h, mass)) / mass - 9.81 * sin(angle)
        for speed in MILESTONES:
            if v * 3.6 >= speed:
                passed.setdefault(speed, t)
        h, x, fuel, t = h + v * sin(angle), x + v * cos(angle), fuel - BURN, t + 1
    return t, x, fuel, lit, passed


def cruise(speed, height, fuel=FUEL / 2):
    """The least throttle that holds this speed with this much fuel, how far up the nose is, and the minutes that the fuel lasts."""
    mass = EMPTY + fuel / 2
    for throttle in (step / 100 for step in range(50, 101)):
        if thrust(speed, height, True, throttle) >= drag(speed, height, mass):
            burn = 2 * (.05 + .45 * min(1, throttle + .075)) + 12 * max(0, throttle * 10 - 9)
            return throttle, nose_up(speed, height, mass), fuel / burn / 60
    return None, nose_up(speed, height, mass), 0


def dash(height, start, end, mass=EMPTY + .7 * FUEL):
    """Seconds from one speed to another in level flight (km/h)."""
    v, t = start / 3.6, 0
    while v < end / 3.6 and t < 1000:
        v += (thrust(v, height) - drag(v, height, mass)) / mass
        t += 1
    return t


def take_off(mass=EMPTY + FUEL + 3000, angle=12):
    """The run in metres until the wings carry it, nose up by this many degrees, and the speed then."""
    v = x = 0
    lift = lambda v: .5 * 1.225 * v * v * WING * min(angle / 57.3, .5) * 2.69 * 1.2
    while lift(v) < mass * 9.81 and x < 5000:
        v += .1 * ((thrust(v, 0) - .5 * 1.225 * v * v * (.5 * DRAG_AREA + .02 * WING)) / mass - .3)
        x += v * .1
    return x, v


if __name__ == '__main__':
    print('height     fastest   turbines only')
    for height in (0, 3000, 6000, 9000, 12000, 15000, 18000, 20000, 22000, 24000, 26000, 28000, 30000, 31000, 31500, 32000):
        turbines = next((v for v in range(2000, 100, -1) if thrust(v, height, False) > drag(v, height, EMPTY + FUEL / 2)), 0)
        print(f'{height / 1000:4.0f} km {top(height) * 3.6:6.0f} km/h {turbines * 3.6:6.0f} km/h')
    for goal in (22000, 25000, 30000):
        seconds, metres, left, lit, passed = climb(goal)
        print(f'to 97% of its best speed at {goal / 1000:.0f} km: {seconds} s, {metres / 1000:.0f} km, scramjets after {lit} s, {left} kg of {FUEL} left')
        print('   km/h after seconds:', ', '.join(f'{speed}: {after}' for speed, after in passed.items()))
    for height, start, end in ((500, 600, 1100), (3000, 900, 1500), (6000, 800, 1500), (12000, 900, 1800), (15000, 1900, 3600)):
        print(f'level at {height / 1000:g} km from {start} to {end} km/h: {dash(height, start, end)} s')
    for height in (22000, 25000, 28000, 30000, 31000, 32000):
        throttle, up, minutes = cruise(MACH_4 / 3.6, height)
        print(f'Mach 4 at {height / 1000:.0f} km: ' + (f'{throttle:.0%} throttle, {minutes:.0f} minutes on half the fuel' if throttle else 'too weak') + f', nose {up:.0f} degrees up')
    print(f'level at 30 km from 3500 to {MACH_4} km/h: {dash(30000, 3500, MACH_4)} s')
    for speed in (150, 250, 400, 800, 1400):
        g = min(G_LIMIT, G_LIMIT * max(.3, min(1, (speed / CORNER)**2)))
        print(f'{speed * 3.6:5.0f} km/h: at most {g:.1f} g, {g * 9.81 / speed * 57.3:.1f} degrees a second')
    print('take-off with full tanks and 3 t: {:.0f} m, at {:.0f} m/s'.format(*take_off()))
