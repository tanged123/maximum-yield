"""How fast the Rosomakha gets and what it lifts straight up, worked out with the game's own formulas: speeds.py
It reads the numbers in SizeRules.cs, so run it after changing them. The game was not run for this: a point in level flight with the
wings' and hull's drag, without trim drag. For the FS-20 the same sum gives 1,520 km/h at sea level, where the game says 1,495."""
import re
from pathlib import Path

RULES = (Path(__file__).resolve().parent.parent / 'SizeRules.cs').read_text(encoding='utf-8')
# The FS-20: weight without fuel, fuel, drag area and wing area, thrust, afterburner and what its fan takes.
EMPTY, FUEL, DRAG_AREA, WING, DRY, BURNER, LOSS = 9580, 2950, 1.3324, 55.7, 100000, 35000, 25000
# How far the nozzle and the fans push from the middle of the weight in the hover (m).
FS20, KR37 = (3.2, 3.65), (5.28, 4.91)
# The game's air: height in km, density in kg/m³, slope.
AIR = [(0, 1.225, -.0982), (9.983, .4031, -.0589), (14.996, .1922, -.032), (19.99, .0833, -.0153), (34.99, 0, 0)]


def rule(name):
    return float(re.search(rf'\b{name} = (-?[\d.]+)f', RULES).group(1))


def air(height):
    km = height / 1000
    for (x0, y0, s0), (x1, y1, s1) in zip(AIR, AIR[1:]):
        if km <= x1:
            d, t = x1 - x0, (km - x0) / (x1 - x0)
            return (2 * t**3 - 3 * t * t + 1) * y0 + (t**3 - 2 * t * t + t) * d * s0 + (3 * t * t - 2 * t**3) * y1 + (t**3 - t * t) * d * s1
    return 0


def top(height, size, dry, burner, stores=0, load=0):
    """The best level speed in km/h."""
    push_of = lambda speed: .5 * air(height) * speed * speed
    thrust = dry * (1 - .88 * height / 19984) + burner * min(max(air(height), .4), 1)
    mass, speed = (EMPTY + FUEL / 2) * size + load, 150
    while speed < 1000:
        angle = min(mass * 9.81 / (push_of(speed) * WING * size), .9) / 2.69
        wing = .01 + (.04 * (angle / .12)**2 if angle < .12 else .05 + .4 * (angle - .12))
        if push_of(speed) * (.5 * (DRAG_AREA * size + stores) + wing * WING * size) > thrust:
            break
        speed += 1
    return speed * 3.6


def lifts(dry, loss, arms):
    """The weight that it holds in the hover, in kg. The game sets the fans so that they balance the nozzles."""
    return (dry - loss) * (1 + arms[0] / arms[1]) / 9.81


if __name__ == '__main__':
    size, dry, burner = rule('Weight'), rule('Thrust'), rule('Afterburner')
    for height in (0, 3000, 6000, 9000, 12000, 15000):
        print(f'{height / 1000:3.0f} km: {top(height, size, dry, burner):5.0f} km/h clean, {top(height, size, dry, burner, 2, 6000):5.0f} with 6 t of weapons; the FS-20 {top(height, 1, DRY, BURNER):5.0f}')
    hover = lifts(dry, rule('FanLoss'), KR37)
    print(f'hovers with up to {hover:.0f} kg: full of fuel, {hover - (EMPTY + FUEL) * size:.0f} kg of weapons; the FS-20 with {lifts(DRY, LOSS, FS20):.0f}, {lifts(DRY, LOSS, FS20) - EMPTY - FUEL:.0f} kg of weapons')
