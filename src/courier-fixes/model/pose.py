"""Where every part stands at a moment of the retraction. The plugin's GearPose.cs does the same sums; check/gear compares
the two: run `python pose.py ../check/gear/poses.txt` after a change here."""
import math

import bpy  # noqa: F401  (mathutils comes with it)
from mathutils import Matrix, Vector

from gear import LAYOUT as L, nose_axis, smooth


def window(p, a, b):
    return smooth((p - a) / (b - a))


def aim(a, b, side=(1, 0, 0)):
    """A frame at a whose z axis points to b and whose x axis stays near side."""
    a, b, side = Vector(a), Vector(b), Vector(side)
    z = (b - a).normalized()
    y = z.cross(side).normalized()
    x = y.cross(z)
    m = Matrix((x, y, z)).transposed().to_4x4()
    m.translation = a
    return m


def stretch(a, b, side=(1, 0, 0)):
    m = aim(a, b, side)
    return m @ Matrix.Diagonal((1, 1, (Vector(b) - Vector(a)).length, 1))


def knee(a, b, upper, lower, out):
    """The knee of two links from a and b, bent towards out."""
    a, b, out = Vector(a), Vector(b), Vector(out)
    d = b - a
    n = min(d.length, (upper + lower) * .999)
    along = (upper * upper - lower * lower + n * n) / (2 * n)
    height = math.sqrt(max(0, upper * upper - along * along))
    u = d.normalized()
    return a + u * along + (out - u * out.dot(u)).normalized() * height


def bogie(p, press=(0., 0., 0.)):
    """Parts of one bogie around its own ground point. press: how far each axle, front to rear, is pushed up."""
    rise = window(p, .10, .80)
    middle = min(sum(press) / 3, .45) * (1 - rise)
    pitch = math.atan2(press[0] - press[2], 4.2) * (1 - rise)
    axle = L["wheelRadius"] + (L["axleStowed"] - L["wheelRadius"]) * rise + middle
    low = L["cylinderDown"] + (L["cylinderStowed"] - L["cylinderDown"]) * rise
    pivot = Matrix.Translation((0, 0, axle))
    tilt = pivot @ Matrix.Rotation(pitch, 4, "X")
    out = [("Truck", tilt), ("Foot", pivot), ("Cylinder", Matrix.Translation((0, 0, low))), ("Jacks", Matrix())]
    for y in (-L["axlePitch"], 0, L["axlePitch"]):
        for s in (1, -1):
            out.append(("Wheel", tilt @ Matrix.Translation((s * L["wheelOffset"], y, 0)) @ Matrix.Rotation(0 if s > 0 else math.pi, 4, "Z")))
    top, foot = Vector((0, L["linkY"], low + L["linkTop"])), Vector((0, L["linkY"], axle + L["linkFoot"]))
    k = knee(top, foot, L["linkUpper"], L["linkLower"], (0, -1, 0))
    out += [("Link", aim(top, k)), ("Link", aim(foot, k) @ Matrix.Diagonal((.8, 1, 1, 1)))]
    a, b = Vector((0, L["trimY"], low + L["trimZ"])), tilt @ Vector((0, L["trimBeamY"], L["trimBeamZ"]))
    out += [("TrimBody", aim(a, b)), ("TrimRod", aim(b, a))]
    return out


def doors(p, side_out):
    """The outer (side_out) or inner pair of leaves of one bay, for the starboard side, around the bay's middle."""
    shut = window(p, .80, 1.)
    s = -1 if side_out else 1                    # which way the leaves reach when shut
    hinge = Vector((L["doorOuter"] if side_out else L["doorInner"], 0, L["doorZ"] + .025))
    turn = math.radians((90 + (L["doorOpen"] if side_out else 8)) * (1 - shut))
    flip = Matrix.Rotation(math.pi, 4, "Z") if s < 0 else Matrix()
    upper = Matrix.Translation(hinge) @ flip @ Matrix.Rotation(turn, 4, "Y")
    fold = 1 - shut
    lower = upper @ Matrix.Translation((L["doorUpper"] - .035 * fold, 0, .15 * math.sqrt(fold))) @ Matrix.Rotation(-math.radians(178) * fold, 4, "Y")
    a = upper @ Vector((L["doorUpper"] * .45, 0, .06))
    b = hinge + Vector((s * (.30 if side_out else .12), 0, .62))
    out = [("DoorUpper", upper), ("DoorLower", lower)]
    for y in (-1.2, 1.2):
        o = Vector((0, y, 0))
        out += [("RamBody", stretch(b + o, b.lerp(a, .5) + o, (0, 1, 0))), ("RamRod", stretch(b.lerp(a, .3) + o, a + o, (0, 1, 0)))]
    return out


def nose(p, press=0., steer=0.):
    """The nose gear, in the aircraft's frame."""
    a, b, up, length = nose_axis()
    swing = window(p, .14, .80)
    rake = math.atan2(b.y - a.y, b.z - a.z)      # the strut leans back towards the top
    full = math.radians(90) + rake + math.radians(2)
    turn = Matrix.Translation(b) @ Matrix.Rotation(-rake + full * swing, 4, "X")
    slide = min(press, .5) * (1 - swing)
    steer *= 1 - swing
    fork = turn @ Matrix.Translation((0, 0, -length + slide)) @ Matrix.Rotation(-math.radians(steer), 4, "Z")
    out = [("NoseStrut", turn), ("NoseFork", fork)]
    for x in (L["noseInner"], L["noseOuter"]):
        for s in (1, -1):
            out.append(("NoseWheel", fork @ Matrix.Translation((s * x, 0, 0)) @ Matrix.Rotation(0 if s > 0 else math.pi, 4, "Z")))
    top, foot = turn @ Vector((0, -.24, -length + 1.22)), turn @ Vector((0, -.24, -length + slide + .57))
    side = turn.to_3x3() @ Vector((1, 0, 0))
    k = knee(top, foot, L["noseLink"], L["noseLink"], turn.to_3x3() @ Vector((0, -1, 0)))
    out += [("NoseLink", aim(top, k, side)), ("NoseLink", aim(foot, k, side) @ Matrix.Diagonal((.8, 1, 1, 1)))]
    for s in (1, -1):
        a, b2 = Vector((s * .42, b.y - 1.6, 4.35)), turn @ Vector((s * .20, 0, -1.15))
        out += [("RamBody", stretch(a, a.lerp(b2, .55))), ("RamRod", stretch(a.lerp(b2, .3), b2))]
    back = 1 - window(p, .82, 1.)
    front = window(p, 0., .14) * (1 - window(p, .82, 1.))
    for name, open_ in (("NoseDoorBack", back), ("NoseDoorFront", front)):
        for s in (1, -1):
            h = Matrix.Translation((s * L["noseDoorX"], 0, L["noseDoorZ"])) @ Matrix.Rotation(-s * math.radians(L["noseDoorOpen"]) * open_, 4, "Y")
            out.append((name, h @ Matrix.Diagonal((s, 1, 1, 1))))
    return out


def whole(p):
    """All parts of the aircraft's gear with the wheels unloaded."""
    out = nose(p)
    for side in (1, -1):
        mirror = Matrix.Diagonal((side, 1, 1, 1))
        out.append(("Underside", mirror))
        for y in (L["bogieFront"], L["bogieRear"]):
            out += [(n, Matrix.Translation((side * L["bogieX"], y, 0)) @ m) for n, m in bogie(p)]
            for o in (True, False):
                out += [(n, mirror @ Matrix.Translation((0, y, 0)) @ m) for n, m in doors(p, o)]
    return out


def write(path):
    """The poses that the plugin's own sums are checked against (check/gear)."""
    with open(path, "w") as f:
        for p in (0., .07, .3, .55, .85, 1.):
            groups = {"nose": nose(p, .1, 20.), "bogie": bogie(p, (.1, .05, -.02)), "outer": doors(p, True), "inner": doors(p, False)}
            for g, parts in groups.items():
                for n, m in parts:
                    f.write(" ".join([str(p), g, n] + [f"{m[r][c]:.4f}" for c in (3, 0, 1, 2) for r in range(3)]) + "\n")


if __name__ == "__main__":
    import sys
    write(sys.argv[1])
