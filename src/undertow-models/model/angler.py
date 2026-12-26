"""The SH-52: which part of Undertow's shape lies on which tube."""
import numpy as np

import shape
from airframe import Airframe, Piece, sized
from shape import Body


class Angler(Airframe):
    NAME = "Angler"
    ROUND = {("Engine_L", 192), ("Engine_L", 76), ("Radome", 188), ("TailBoom", 96), ("TailBoom", 44), ("Turret", 76), ("Turret", 128), ("Turret", 80),
             ("Gear_Main_Wheel_L", 124), ("Gear_Main_Wheel_R", 124), ("Gear_Nose_Wheel1", 124), ("Gear_Nose_Wheel2", 124), ("Fuselage", 192), ("Fuselage", 208)}
    SHARED = ("Engine_", "Sponson_", "Stabilator_", "GearDoor_Main", "Gear_Main_L", "Gear_Main_R")
    MOVES = ("MainRotor", "Gear", "TailFan", "Dip")
    SHEETS = (("Stabilator", 1), ("StubWing", 1))
    HULL = ("Fuselage", "TailBoom")
    SCREEN = 4.54

    def bodies(self, parts):
        hull = parts["Fuselage"][0]
        shell = [sized(hull, 584), sized(hull, 180), sized(parts["TailBoom"][0], 92), parts["Canopy"][0]]
        flat = [t[np.abs(shape.face_normals(t)[:, 2]) < .97] for t in shell]     # without the bulkheads between the tubes
        found = {"hull": Body(np.concatenate(flat), 15, .3, .02, ends=(0, .12)),
                 "roof": Body(sized(hull, 172), 17, .22, .02, centre=(0, -.14), half=True, ends=(.25, .25))}
        for side in "LR":
            middle = (1 if side == "R" else -1) * .82, .2
            found["engine" + side] = Body(sized(parts["Engine_" + side][0], 188), 28, .12, .02, centre=middle, ends=(.1, 0), last=1.42)
            found["sponson" + side] = Body(sized(parts["Sponson_" + side][0], 340), 22, .22, .02, ends=(0, 0))
        return found

    def left_out(self, part, corners, count, material):
        plate = part == "Fuselage" and count == 12 and np.abs(corners[:, :, 2] - 2.825).max() < .54 and corners[:, :, 1].max() < -1.05
        return material == "Mark" or plate

    def owner(self, part, corners, count, material):
        if part == "Canopy":
            return "hull", True
        side = part[-1]
        mid = (corners.reshape(-1, 3).min(0) + corners.reshape(-1, 3).max(0)) / 2
        if part == "Fuselage":
            if count in (584, 180):
                return "hull", True
            if count == 172:
                return "roof", True
            if mid[1] > .55 and abs(mid[0]) < .1 or count in (192, 160, 240, 64, 208):
                return None, False                                   # the mast and the dipping sonar's funnel stay in line with what moves in them
            return ("roof" if mid[1] > .1 and mid[2] < 2 else "hull"), False
        if part == "TailBoom":
            return (None, False) if count == 384 else ("hull", True) if count == 92 else ("hull", False) if mid[2] > -7.1 and count < 90 else (None, False)
        if part in ("CabinDoor", "DipHatch", "Radome", "GearDoor_Nose_L", "GearDoor_Nose_R"):
            return "hull", part == "CabinDoor"
        if part.startswith("Engine_"):
            nozzle = mid[2] < -2.1 or count == 76
            return (None, False) if nozzle else ("engine" + side, count == 188)
        if part.startswith("Sponson_") or part.startswith("GearDoor_Main"):
            return "sponson" + side, count == 340
        return None, False

    def made(self, part, materials, corners, count, reach, level):
        if part[:4] in ("Stab", "Stub") and count == 12 and reach > 1:
            new = wings(part)
            low = shape.face_normals(new)[:, 1] < 0
            return Piece(part, np.where(low, "Lower", "Upper"), new, shape.smooth_normals(new, 50))
        if part == "TailBoom" and count == 384 and level == 0:       # the duct round the tail rotor
            c, who = shape.round_ring(corners, np.array([.5, -8.12]), 32, (.6, .8), .09)
            return Piece(part, materials[who], c, shape.smooth_normals(c, 42))
        return None


def wings(part):
    """The tail surfaces and stub wings are boxes with eight corners. They become wings with a round nose."""
    s = -1 if part.endswith("L") else 1
    if part.startswith("Stabilator"):
        return shape.foil(((s * .28, -.36, -5.9), (s * .28, -.36, -7.05)), ((s * 2.05, -1.0, -6.35), (s * 2.05, -1.0, -7.05)), .13, .11)
    return shape.foil(((s * 1.8, -1.62, -.44), (s * 1.8, -1.62, -1.72)), ((s * 2.79, -1.66, -.68), (s * 2.79, -1.66, -1.62)), .15, .13)
