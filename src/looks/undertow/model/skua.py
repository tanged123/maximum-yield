"""The MR-7: which part of Undertow's shape lies on which tube or wing."""
import numpy as np

import shape
from airframe import Airframe, Piece, sized, tip
from shape import Body, Plane


class Skua(Airframe):
    NAME = "Skua"
    ROUND = {("Engine_L", 116), ("Engine_L", 160), ("Engine_L", 92), ("Engine_L", 128), ("Radome", 276), ("Fin", 140), ("Wing_L", 188),
             ("Fuselage", 196), ("MadBoom", 60), ("MadBoom", 92), ("MadBoom", 36), ("MadBoom", 44), ("Turret", 36),
             ("Gear_Main_Wheel1_L", 124), ("Gear_Main_Wheel1_R", 124), ("Gear_Main_Wheel2_L", 124), ("Gear_Main_Wheel2_R", 124),
             ("Gear_Nose_Wheel1", 124), ("Gear_Nose_Wheel2", 124)}
    SHARED = ("Engine_", "Wing_", "Tailplane_", "GearDoor_Main", "Gear_Main_L", "Gear_Main_R")
    MOVES = ("Gear", "EngineFan", "Turret")
    SHEETS = (("Wing", 1), ("Tailplane", 1), ("Fin", 0))
    HULL = ("Fuselage",)
    SCREEN = 8.1
    RIGID = .75
    KEPT = {("Engine_L", 668): "Dark"}                               # the duct behind the intake
    THIN = ("engineL", "engineR", "podL", "podR", "saddle")
    COARSE = {("Fuselage", 28): .4}                                  # the weapon bay's lining
    WHOLE = {("Fuselage", 196)}
    CREASE = {"MadBoom": 50}

    def bodies(self, parts):
        hull = parts["Fuselage"][0]
        shell = [sized(hull, 1624), parts["Canopy"][0], parts["CrewDoor"][0]]
        flat = [t[np.abs(shape.face_normals(t)[:, 2]) < .97] for t in shell]
        found = {"hull": Body(np.concatenate(flat), 17, .3, .02, ends=(0, 0)),
                 "saddle": Body(self.longer(sized(hull, 60)), 12, .3, .02, centre=(0, 1.2), half=True, ends=(.3, .3)),
                 "wing": Plane(0, 1, (2.8, -.4444), (-2.236, -.18), (1.799, -.0325), .117, .36),
                 "tail": Plane(0, 1, (-8.306, -.4403), (-10.842, -.1074), (3.287, .0378), .0957, .36),
                 "fin": Plane(1, 0, (-5.055, -.909), (-10.49, -.19), (0, 0), .084, .4)}
        which = shape.pieces(hull.reshape(-1, 3), np.arange(len(hull) * 3).reshape(-1, 3))
        pods = [hull[which == i] for i in np.flatnonzero(np.bincount(which) == 144)]
        for side, s in (("L", -1), ("R", 1)):
            pod = next(p for p in pods if np.sign(p[:, :, 0].mean()) == s)
            found["pod" + side] = Body(pod, 18, .25, .02, centre=(s * 1.6, -.64), ends=(0, 0))
            found["engine" + side] = Body(sized(parts["Engine_" + side][0], 668), 20, .15, .015, centre=(s * 3.5, .59), ends=(.25, .3))
        self.hull, self.wing = found["hull"], found["wing"]
        self.found = found
        for side in "LR":                                            # the front of the cowling stays as it is, inside the intake's lip
            cowl = found["engine" + side]
            cowl.new = np.where(cowl.zs[:, None] > 3.88, cowl.old, cowl.new)
        return found

    def left_out(self, part, corners, count, material):
        low, high = corners.reshape(-1, 3).min(0), corners.reshape(-1, 3).max(0)
        if part == "Fuselage" and count == 12:
            strip = material == "Metal" and low[2] > 8.1             # lightning strips along the edges of the old nose
            plate = low[2] > 4.3 and high[2] < 5.3 and high[1] < .5
            return strip or plate or material == "Mark"
        band = part.startswith("Engine_") and (count == 48 or count == 64 and high[2] < 1.3)
        return material == "Mark" or band

    def owner(self, part, corners, count, material):
        mid = (corners.reshape(-1, 3).min(0) + corners.reshape(-1, 3).max(0)) / 2
        side = "L" if mid[0] < 0 else "R"
        if part == "Canopy":
            return "hull", True
        if part == "Fuselage":
            if count in (1624, 28) and mid[2] > 6 and mid[1] > 1.5 or count == 1624:
                return "hull", True
            if count == -60:
                return "saddle", True
            if count == 196:
                return "saddle", False
            if count == 144:
                return "pod" + side, True
            if material == "Metal" and abs(mid[1] + .045) < .01 or count == 92 and (mid[2] > 8 or abs(mid[0]) > 1):
                return None, False                                   # rails in the weapon bay, the radar behind the nose, wheel wells
            return "hull", False
        if part in ("CrewDoor", "Radome") or part.startswith(("BayDoor", "GearDoor_Nose")):
            return "hull", part == "CrewDoor"
        if part.startswith("GearDoor_Main"):
            return "pod" + side, False
        if part.startswith("Engine_"):
            if abs(count) == 668:
                return "engine" + side, True
            return ("engine" + side, False) if count in (44, 12) and mid[1] > 1.2 else (None, False)
        if part.startswith("Wing"):
            return ("wing", count in (116, 12, 8) and mid[1] > 1.3 and material != "Metal") if count != 188 else (None, False)
        if part.startswith("Tailplane"):
            return "tail", count in (52, 12)
        if part.startswith("Fin"):
            return ("fin", count in (112, 12, 20)) if count != 140 else (None, False)
        return None, False

    @staticmethod
    def longer(saddle):
        """The hump over the wings reaches further forward, over the rounder noses of the wings, and
        deeper into the hull."""
        saddle = saddle.copy()
        saddle[:, :, 1] = np.where(saddle[:, :, 1] < 1.7, saddle[:, :, 1] - .35, saddle[:, :, 1])
        saddle[:, :, 2] = np.where(saddle[:, :, 2] > 0, saddle[:, :, 2] * 1.36, saddle[:, :, 2])
        return saddle

    def made(self, part, materials, corners, count, reach, level):
        if part == "Fuselage" and count == 60:
            return self._piece(part, materials, self.longer(corners), -60, reach, level, self.found)[0]
        if part == "Radome" and count == 276:                        # its rim reaches up into the hull, which curves away at the sides
            p = corners + self._shift(corners, self.hull)
            p[:, :, 1] += .3 * (corners[:, :, 1] > -1.05)
            return Piece(part, materials, p, shape.smooth_normals(p, 42), "hull")
        if part == "Engine_L" and count == 320:
            c = lip((-3.5, .59), 48 if level == 0 else 20)
            return Piece(part, np.full(len(c), "Metal"), c, shape.smooth_normals(c, 60))
        if part == "Wing_L" and count == 116:                        # the root reaches into the hull, whose shoulders are rounder now
            corners = corners.copy()
            corners[:, :, 0] = np.where(corners[:, :, 0] > -1, -.3, corners[:, :, 0])
            new, who, normals = self.wing.fit(corners, True, level)
            return Piece(part, materials[who], new, normals)
        if (materials == "Clear").all():                          # side windows lie almost flush in the skin
            hull = self.hull
            c, who = shape.split_long(corners, lambda a, b: np.linalg.norm(a - b, axis=1) > .3)
            p = c.reshape(-1, 3)
            r, a, mid = hull.polar(p)
            r = np.minimum(r + hull.push(p)[0], hull.at(hull.new, p[:, 2], a) + .006)
            p = np.concatenate([mid + np.stack([np.sin(a), np.cos(a)], 1) * r[:, None], p[:, 2:]], 1).reshape(-1, 3, 3)
            return Piece(part, materials[who], p, shape.smooth_normals(p, 35), "hull")
        return None

    def added(self, found, level):
        """Round ends for the nose and the wheel fairings, which end in flat faces."""
        sides, rows = (32, 7) if level == 0 else (16, 4)
        out = []
        for name, reach, front, material in (("hull", .24, True, "Radome"), ("podL", .26, True, "Upper"), ("podL", .26, False, "Upper"),
                                             ("podR", .26, True, "Upper"), ("podR", .26, False, "Upper")):
            c = tip(found[name], reach, front, sides, rows, 0. if name == "hull" else .06)
            out.append(Piece("Fuselage", np.full(len(c), material), c, shape.smooth_normals(c, 50), key=("Fuselage", name, front)))
        return out


def lip(middle, sides):
    """The bright ring round an engine's intake. Its upper edge lies further back, as on the old one."""
    turn = np.arange(sides) * shape.TURN / sides
    way = np.stack([np.sin(turn), np.cos(turn)], 1)
    front = 4.195 - .14 * .62 * way[:, 1]
    rings = [np.concatenate([middle + way * r, (front + z)[:, None]], 1) for r, z in
             ((.597, -.3), (.594, -.12), (.603, -.045), (.619, -.006), (.638, -.006), (.660, -.045), (.683, -.13), (.703, -.31))]
    out = []
    for a, b in zip(rings[:-1], rings[1:]):
        for i in range(sides):
            j = (i + 1) % sides
            out += [[a[i], a[j], b[j]], [a[i], b[j], b[i]]]
    out = np.array(out)
    ahead = shape.face_normals(out)[3 * 2 * sides:4 * 2 * sides, 2].mean() > 0
    return out if ahead else out[:, ::-1]
