"""What each mission's map shows. Kilometres from the middle of the map, x to the east and z to the north.

at            centre x, centre z, width; without it the view fits the units
arrows        (side, point, point, ...): a curve through the points
bases         extra bases or places to name: (name, side, x, z), with side "" for a place nobody holds
targets       bases to win, drawn in gold
skip_bases    the mission's own bases that shouldn't be shown
names         write only these bases' names, where a map has too many
units         False leaves out ground units and aircraft, where a war has hundreds
surprises     kinds of units to draw even if they only appear later in the mission: "vehicles", "ships", ...
search        an area (x0, z0, x1, z1) that stands in for the submarines' real places
streets       draws the streets and bridges that New Maps adds to a city: its file src/new-maps/<this>.streets.txt
dots          True draws every ship and vehicle as a dot
"""
B, P = "Boscali", "Primeva"
ALL = ("aircraft", "vehicles", "ships", "buildings")

DUSTBOWL, K92, MARIS = ("Dustbowl Highway Strip", 13.4, -7.5), ("K92 Highway Strip", 18.9, 12.5), ("Maris Airport", 13.2, 19.8)
SOUTH_BOSCALI, NORTH_BOSCALI = ("South Boscali General Aviation", -10.3, -6.4), ("North Boscali Airbase", -18.8, 32.0)
VIGIL_CAY, AGRAPOL, SANDRIFT = ("Vigil Cay Naval Airbase", -33.9, -11.9), ("Agrapol Airbase", -1.2, -26.6), ("Sandrift Airbase", 27.9, -18.8)


def base(place, side):
    name, x, z = place
    return name, side, x, z


VIEWS = {
    # The game's own missions. "Co-op as" versions share the view of the mission they are made from.
    "01. Convoy Attack": {"at": (14, -4, 46), "arrows": [(P, (12.4, -12.4), (10.6, -7), (12.6, -1.7))]},
    "02. Round Up": {"at": (15, -2, 40), "arrows": [(P, (13.4, -6.2), (12.6, -3), (14.7, -0.8))], "bases": [base(DUSTBOWL, P)], "surprises": ("vehicles",)},
    "03. Point Blank": {"at": (-3, -13, 36), "bases": [base(SOUTH_BOSCALI, B)],
                        "arrows": [(B, (-7.9, -9), (-5.8, -12.2), (-4.9, -16.4), (-2.3, -17.6), (0.2, -15.6))]},
    "04. Cruise Missile Interception": {"at": (-2, 11, 98), "bases": [base(NORTH_BOSCALI, B)],
                                        "arrows": [(B, (-17, 29.5), (0.5, 8)), (P, (14, -7.5), (4.5, 3.5))]},
    "05. Furball": {"at": (14, 0, 66), "bases": [base(K92, B), base(DUSTBOWL, P)],
                    "arrows": [(B, (18.7, 10), (17, 1.5)), (P, (11.2, -13), (9.5, -5), (14.6, 0.5))]},
    "06. Bridge Defense": {"at": (-6, -16.5, 44), "bases": [base(SOUTH_BOSCALI, B), base(AGRAPOL, P)],
                           "arrows": [(P, (-6.9, -12.6), (-8.9, -8.6)), (B, (-11, -8), (-11.5, -14), (-3.6, -19.2))]},
    "07. Blackout": {"at": (10, 4, 82), "bases": [base(MARIS, B), base(DUSTBOWL, P)], "arrows": [(B, (12.3, 17.8), (7, 6), (12.6, -5.3))]},
    "08. Infiltration": {"at": (9, -26, 38), "arrows": [(B, (10.4, -18.8), (10.9, -19.9), (9.1, -23.6), (8.6, -28.5), (7.7, -32.6))]},
    "09. Depot Strike": {"at": (-18, -19, 52), "bases": [base(VIGIL_CAY, B), base(AGRAPOL, P)],
                         "arrows": [(B, (-33, -10.6), (-18, -13), (-2.7, -25))]},
    "10. Dustbowl": {"at": (26, -1, 50), "arrows": [(B, (37.8, 3.3), (34.1, 0.1), (29.5, 0), (15.3, -6.6))]},
    "11. Expedition": {"at": (-4, -10, 42), "arrows": [(B, (-9.3, -7.2), (-3, -9), (0.6, -13.8))]},
    "12. Shifting Tide": {"at": (-18, -11.5, 40), "skip_bases": ["Landing Site 1", "Landing Site 2", "EnemyLandingSpot"],
                          "bases": [("Sea mining platform", "", -21.8, -13)], "arrows": [(P, (-26.6, -12.5), (-22.8, -13)), (B, (-5, -9.5), (-20.7, -12.6))]},
    "13. Reprisal": {"at": (16, 6, 62), "arrows": [(P, (24.2, 16.2), (23, 18.6), (18.6, 18)), (P, (17.6, 1.5), (18.7, 10.7)),
                                                   (B, (11.5, 18), (10, 11), (15.6, 6.8))]},
    "14. To Sink a Carrier": {"at": (-46, 9, 116), "arrows": [(P, (-75.2, 31.5), (-62, 8), (-42.4, -10.4))]},
    "15. Breaking the Atoll": {"at": (-57, -32, 88), "arrows": [(B, (-42.8, -52), (-47.3, -52.3), (-54.8, -47.6), (-58.4, -40.9), (-61.3, -34.8), (-64.8, -25))]},
    "16. Palace Arrest": {"at": (46, -57, 56), "skip_bases": ["Airport1", "Royalist controlled airbase"], "bases": [("Pathara Airport", "", 51.2, -51.8)],
                          "arrows": [(P, (41.2, -65.6), (42, -58), (45.3, -52.2))]},
    "17. Deluge": {"at": (-24, -5, 104), "arrows": [(B, (-34.5, 15), (-31, 4), (-28.8, -2)), (P, (-12.5, -27), (-15, -13.5))]},
    "Altercation": {"at": (16, 2.5, 58), "arrows": [(B, (21.5, 10.5), (24, 1), (16, -7)), (P, (10.8, -6), (8.5, 4), (16.4, 11.6))]},
    "Breakout": {"at": (-20, -4, 62), "arrows": [(P, (-32, -11.2), (-19, -11.5))]},
    "Carrier Duel": {"at": (-2, -36, 108), "arrows": [(B, (36, -36), (6, -36)), (P, (-40, -36.5), (-10, -36.5))]},
    "Cold Front": {"at": (0, -1, 262), "units": False, "arrows": [(B, (12, 42), (-12, 24), (-19, -14)), (P, (22, -46), (32, -12), (14, 18))],
                   "names": ["Larix Airbase", "Borealis International Airport", "Lahar Airbase", "Karst Airbase", "Murani Airbase", "Olis airbase",
                             "Kuria Airbase", "Turowicz Spaceport", "Pathara Airport", "Durgha Mountain Complex", "Achernar fields, N5"]},
    "Confrontation": {"at": (15, -1, 104), "arrows": [(B, (22, 10), (26.5, 0), (27.6, -15)), (P, (10.5, -6), (6, 6), (10.6, 17.5))]},
    "Domination": {"at": (-26, 10, 94), "arrows": [(B, (-20, 28.5), (-24, 8), (-31.6, -8.6)), (P, (-36, -8), (-37, 14), (-22.5, 31))]},
    "Escalation": {"at": (0, -1, 158), "units": False, "skip_bases": ["Hyperion Class Carrier"],
                   "arrows": [(B, (23, 12), (31, 0), (29, -14.5)), (P, (-4, -25), (-14, -22), (-12.5, -13)), (B, (-23, 29), (-42, 14), (-41, -8)), (P, (10, -9), (3, 0), (6, 7))]},
    "Free Flight - Heartland": {"at": (0, 0, 150)},
    "Free Flight - Ignus Archipelago": {"at": (0, 3, 182)},
    "Free Flight - Inverno Highlands": {"at": (0, 0, 262), "units": False,
                                        "bases": [("Larix Airbase", "", -36, 62), ("Borealis International Airport", "", -16, 51), ("Lahar Airbase", "", 57, 64),
                                                  ("Karst Airbase", "", -38, 18), ("Murani Airbase", "", -49, 6), ("Bayer Airbase", "", 23, 11), ("Tyrzo Airbase", "", -3, 7),
                                                  ("Olis Airbase", "", 50, 3), ("Badlands Airbase", "", 15, -16), ("Kuria Airbase", "", 66, -22), ("Baftan Airbase", "", -11, -30),
                                                  ("Kramenka Airport", "", 3, -50), ("Turowicz Spaceport", "", -52, -64), ("Pathara Airport", "", 51, -52)]},
    "Permafrost": {"at": (-4, 1, 204), "units": False, "arrows": [(B, (4, 15), (8, 4), (6, -7)), (P, (-21, -28), (-24, -16), (-20, -4))],
                   "names": ["Borealis International Airport", "Karst Airbase", "Murani Airbase", "Midnight station, F7", "Bayer Airbase",
                             "Baftan Airbase", "Badlands Airbase", "Red Belt Opencut, K4", "Helibase J11", "Helibase Fissure Point, I4"]},
    "Supremacy": {"at": (14, 0, 224), "arrows": [(B, (-9, 45), (26, 18), (47, -44)), (P, (43, -50), (0, -24), (-17, 43))]},
    "Terminal Control": {"at": (0, 0, 184), "units": False, "arrows": [(B, (46, 33), (24, 24), (5, 9)), (B, (48, -42), (26, -20), (6, -1)),
                                                                       (P, (-57, 31), (-30, 24), (-3, 10)), (P, (-54, -33), (-28, -27), (-5, -8))]},
    "Tutorial 1 - Taxi and Takeoff": {"at": (28, -17, 24), "arrows": [(P, (27.9, -18.2), (28.6, -13.2))]},
    "Tutorial 2 - Landing": {"at": (28, -22.5, 32), "arrows": [(P, (27.3, -25.4), (27.8, -20.4))]},
    "Tutorial 3 - Targeting and Weapons": {"at": (-22, -18, 50), "arrows": [(B, (-31.5, -26.6), (-23.9, -22.1), (-20, -19.8))]},
    "Tutorial 4 - Infrared Countermeasures": {"at": (28, -18.5, 32), "bases": [base(SANDRIFT, P)], "arrows": [(P, (29.4, -21.8), (30.2, -18), (28.1, -15.4))]},
    "Tutorial 5 - Radar Countermeasures": {"at": (-29, 3.5, 46), "arrows": [(B, (-32.2, -4.2), (-24, 1.4))]},

    # The modpack's missions. Their units are all part of the briefing.
    "Modpack Airlift": {"at": (0, 8, 100), "surprises": ALL, "targets": ["South Boscali General Aviation", "Dustbowl Highway Strip"],
                        "arrows": [(B, (-18, 30), (-10.5, -3)), (B, (-7, -9), (10.4, -9.8)), (P, (25, -11), (17, -10.4)), (P, (24, -21), (17.2, -12.2))]},
    "Modpack Bomber Intercept": {"at": (28, -34, 115), "surprises": ALL, "arrows": [(P, (-8, -29), (48, -29)), (P, (20, -69), (50, -34))]},
    "Modpack Cold Front": {"at": (0, -1, 262), "units": False, "bases": [("Stonehenge", P, 17, -47.4), ("Stonehenge", B, 37.4, 47.3),
                           ("Launch pad", P, -54, -63.6), ("Launch pad", B, 55.7, 62.1)],
                           "arrows": [(B, (26, 70), (14, 42), (6, 19)), (P, (-8, -70), (-12, -42), (-6, -19)),
                                      (B, (-51, 33), (-46, 12), (-40, -8)), (P, (33, -33), (44, -14), (46, 1))]},
    "Modpack Before the Storm": {"at": (-1, -5, 106), "units": False, "targets": ["Breen"],
                                 "arrows": [(B, (-11, -18.5), (-19, -13), (-17.4, -8)), (B, (-17.5, -5), (-22, 2), (-21.4, 9.6)), (B, (-20, 12), (-16, 16), (-12.6, 19.6)),
                                            (P, (7.6, -18.4), (0, -18), (-7.6, -19.6)), (B, (-9, -32), (-9.2, -27), (-9.4, -22))]},
    "Modpack Countdown": {"at": (0, 4.5, 134), "units": False, "targets": ["Maris Airport"], "bases": [("Unknown site", P, 28, 37)],
                          "arrows": [(B, (-1.5, -24.5), (3, -18.3), (10.8, -16.5), (13, -9.5)), (P, (18.2, 10.5), (17.2, 4), (13.6, 1), (13.7, -5)),
                                     (P, (-22.7, 7), (-20, 2.4), (-12.6, -0.6), (-10.4, -4.4)), (B, (14.5, -5.2), (22, 1.5), (19.4, 9.8))]},
    "Modpack Counterweight": {"at": (0, 5, 56), "units": False, "targets": ["Kaizen International"],
                              "arrows": [(B, (-14, 1), (-10, 9), (-2.8, 10)), (P, (14, 1), (10, 9), (2.8, 10))]},
    "Modpack Escalation": {"at": (0, 0, 158), "units": False, "bases": [("Stonehenge", P, -34.7, -30.8), ("Stonehenge", B, -35.6, 35.4),
                           ("Launch pad", P, 35.6, -36.5), ("Launch pad", B, 28, 37.1)],
                           "arrows": [(B, (23, 12), (31, 0), (29, -14.5)), (P, (-4, -25), (-14, -22), (-12.5, -13)), (B, (-4, 66), (-22, 44), (-26, 14), (-7, 4)), (P, (-52, -45), (-48, -14), (-26, -4), (-7, -6))]},
    "Modpack Feldspar Holds": {"at": (3, 6, 56), "units": False,
                               "arrows": [(P, (-14, 14), (-2.5, 3.8)), (P, (-6, 22), (-4.9, 6.9)), (P, (16, 14), (4.9, 4.4)), (B, (26, 20), (14, 9.5), (6.5, 5.4))]},
    "Modpack Fleet Duel": {"at": (0, -37, 115), "surprises": ALL, "arrows": [(B, (24, -38), (6, -37)), (P, (-29, -37), (-10, -37))]},
    "Modpack Fleet Strike": {"at": (38, -31, 95), "surprises": ALL, "arrows": [(B, (70, -31), (41, -44)), (B, (70, -29), (36, -19)), (B, (69, -27), (12, -27))]},
    "Modpack Head Start 1 - Ferry Escort": {"at": (0, -7, 165), "surprises": ALL,
                                         "arrows": [(B, (-14, -40), (-15, 0), (-18, 28)), (P, (22, -15), (6, -10), (-10, -6))]},
    "Modpack Head Start 2 - Defend Resolute": {"at": (18, -50, 142), "surprises": ALL,
                                                   "arrows": [(B, (38, -34), (26, -35)), (P, (-26, -31), (22, -34)), (P, (13, -84), (36, -42))]},
    "Modpack Head Start 3 - Listening Posts": {"at": (34, 13, 195), "surprises": ("vehicles", "buildings"),
                                           "arrows": [(B, (55, 60), (46, 44), (33, 25)), (B, (31, 16), (44, -5)), (B, (45, -14), (34, -31))]},
    "Modpack Head Start 4 - Night Hunt": {"at": (-6, 3, 124),
                                              "arrows": [(B, (-17, 29), (-7, 13)), (P, (-2, -24), (2, -4), (-4, 9))]},
    "Modpack Fjord Run": {"at": (21, -4.5, 124), "surprises": ("vehicles", "ships"),
                          "arrows": [(B, (37.2, -30), (37, -17), (35.1, -15.1), (36.5, -9.8), (32.1, -7), (28.7, -3.2), (24.8, 0.5),
                                          (22.9, 5.5), (26.4, 9.5), (29.9, 14), (28.2, 19.5))]},
    "Modpack Ignus War": {"at": (-3, 24, 155), "surprises": ALL, "arrows": [(B, (46, 36), (-6, 33)), (B, (44, 33), (8, 9)), (B, (-8, 30), (-32, 15))]},
    "Modpack Iron Curtain": {"at": (-16, -39, 130), "surprises": ALL, "arrows": [(B, (-8, -2), (-23, -66))]},
    "Modpack Landfall": {"at": (-20, -9, 98), "surprises": ("ships", "buildings"),
                         "arrows": [(B, (-8, -28), (-19, -15), (-27, -6.5)), (B, (-31, -3), (-35, 3), (-37, 9)), (P, (-27, 5), (-26.8, -1))]},
    "Modpack Last Flight Out": {"at": (0, 6, 80), "arrows": [(B, (-36, 10.6), (-6, 10.6)), (P, (36, 13), (5, 11.5)), (P, (4, -14), (2, 7))]},
    "Modpack Low and Slow": {"at": (12, 0, 46), "surprises": ALL, "arrows": [(P, (13, -1), (8, 8)), (B, (8.5, 9), (12, -6))]},
    "Modpack Sky Carrier": {"at": (34, -20, 110), "surprises": ("aircraft",), "arrows": [(B, (72, -28), (44, -28)), (P, (14, -27), (44, -29))]},
    "Modpack Street by Street": {"at": (0, 0, 10.4), "units": False, "streets": "kaizen",
                                 "arrows": [(side, (4.75 * x, 0.66 * z), (3.49 * x, 0.46 * z), (1.98 * x, 0.26 * z), (1.1 * x, 0.2 * z))
                                            for side, x in ((B, -1), (P, 1)) for z in (1, -1)]},
    "Modpack Sub Hunt": {"at": (60, -46, 86), "surprises": ALL, "search": (48, -44, 74, -68), "arrows": [(B, (47, -48), (71, -33))]},
    "Modpack Superweapon": {"at": (48, -6, 95), "surprises": ALL, "arrows": [(B, (69, 23), (56, -25)), (P, (30, -24), (50, -27))]},
    "Modpack The Long Haul": {"at": (41, -34, 96), "units": False, "targets": ["Pathara Airport"], "bases": [("Convoy", B, 26.8, -39.8)],
                              "arrows": [(B, (27.5, -40.5), (34, -43), (41, -49.5), (50, -51.3)), (B, (16, -17.5), (17.5, -29), (25.5, -37.8)),
                                         (P, (64, -24), (57, -34), (52.5, -50)), (P, (62, -21.5), (40, -13), (17.5, -15.2))]},
    "Modpack The Strait": {"at": (1, 5, 122), "units": False, "targets": ["Isla Brava"],
                           "arrows": [(B, (33, -10), (0, -16), (-28, -6.5)), (B, (-31, -3.5), (-37, 9.5)), (P, (45, 22), (41, 8)),
                                      (P, (8, -12), (18, -8), (29.5, -8.2)), (P, (-60, 34), (-42, 17))]},
    "Modpack Terminal Control": {"at": (0, 0, 184), "units": False, "bases": [("Stonehenge", P, -23.6, -8.7), ("Stonehenge", B, 32.9, 0.4),
                                                                              ("Launch pad", P, -59.7, -30.8), ("Launch pad", B, 72.9, 35.7)],
                                 "arrows": [(B, (56, 41), (34, 36), (17, 25)), (B, (62, -47), (32, -34), (3, -13)),
                                            (P, (-67, 33), (-42, 34), (-17, 25)), (P, (-66, -38), (-40, -36), (-17, -25))]},
    "Modpack Test Range": {"at": (56, -27, 70), "surprises": ALL, "dots": True},
    "Modpack Test Range Kaizen": {"at": (0, 5, 120), "surprises": ALL, "dots": True, "skip_bases": ["Kaizen Tower"]},
    "Modpack Test RTS Kaizen": {"at": (0, 4, 62), "units": False, "targets": ["Kaizen International"],
                                "skip_bases": ["Republic Float", "PALA Float", "Kaizen Tower"],
                                "arrows": [(B, (-15, 2), (-11, 9), (-2.8, 10)), (P, (15, 2), (11, 9), (2.8, 10))]},
    "Modpack Marisol War": {"at": (0, 4, 112), "arrows": [(B, (31, 4), (8, 12), (-29, 8)), (P, (-30, -3), (-4, -12), (30, -10))]},
    "Modpack Slippery Slope": {"at": (0, -6.5, 114), "arrows": [(B, (20, -31), (13, -26), (9.5, -20.5)), (B, (3, -4), (-3, 9), (-10, 19))],
                               "targets": ["Breen"]},
    "Modpack Kaizen War": {"at": (0, 4, 66), "targets": ["Kaizen International"], "skip_bases": ["Kaizen Tower"],
                           "arrows": [(B, (-22, 9), (-12, 14), (-3.5, 11.5)), (P, (22, 13), (12, 15), (3.5, 11.5))]},
}
