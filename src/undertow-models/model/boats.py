"""Undertow's four submarines."""
from boat import Boat


class Red(Boat):
    """The colours of Maelstrom and Scylla: a red-brown bottom, a pale band and a nearly black top."""
    TOP, DECK, LOW, BAND, ACCENT = (60, 63, 64), (47, 50, 51), (88, 52, 47), (136, 134, 128), (128, 44, 34)
    CROSS = True                                                     # an upright rudder


class Grey(Boat):
    """The colours of Warden and Murmur: dark grey all over, bleached at the waterline."""
    TOP, DECK, LOW, BAND, ACCENT = (64, 70, 76), (50, 54, 58), (43, 47, 51), (74, 80, 83), (58, 92, 130)
    CROSS = False
    RUDDER = 0.


class Maelstrom(Red):
    NAME = "Maelstrom"
    LINE, FLOOD, DRAIN, STRIPE, RUDDER = (8.25, 7.85), 9.15, 11.3, (14.55, 14.9), 12.4
    NUMBER, NUMBER_AT, TITLE_AT = "609", (19.4, 12.7, 1.8), (36.5, 9.35, .95)
    DRAUGHT, ESCAPE, PANELS, SEED = (45., -36.), (), (), 5
    BANDS = -27., 3., 33.
    FRONT = 60.5
    BADGE = 14.3, 24.
    SAIL = (29.6, 7., 2.25), (27.3, 14.6, 1.3), 15.72, .8
    BLADES = 9, .95


class Scylla(Red):
    NAME = "Scylla"
    LINE, FLOOD, DRAIN, STRIPE, RUDDER = (6.29, 5.99), 6.8, 8.1, (11.1, 11.4), 8.2
    NUMBER, NUMBER_AT, TITLE_AT = "446", (12.3, 9.3, 1.4), (22.6, 6.85, .7)
    DRAUGHT, ESCAPE, PANELS, SEED = (26., -20.), (), (), 6
    BANDS = -11., 13.
    FRONT = 36.2
    NOSE = 4.
    BADGE = 10.9, 15.8
    SAIL = (19.5, 5.2, 1.5), (17.8, 9.3, .95), 12.2, .8
    BLADES = 7, 1.05


class Warden(Grey):
    NAME = "Warden"
    LINE, FLOOD, DRAIN, STRIPE = (9.54, 8.64), 10.4, 13.4, (17.45, 17.75)
    NUMBER, NUMBER_AT, TITLE_AT = "023", (9.4, 16.65, 1.1), (44.6, 10.2, .8)
    DRAUGHT, ESCAPE, PANELS, SEED = (40., -33.), (), (), 7
    BANDS = -24., 3., 30.
    FRONT = 50.
    BADGE = 16.9, 11.9
    ROUNDING = 20., 4.5, .5
    SAIL = (17.6, 1.6, 1.7), (13.9, 3.9, 1.05), 18.6, 1.1
    BLADES = 9, 1.3


class Murmur(Grey):
    NAME = "Murmur"
    LINE, FLOOD, DRAIN, STRIPE = (6.72, 5.97), 7.3, 9.4, (13., 13.25)
    NUMBER, NUMBER_AT, TITLE_AT = "071", (5.4, 12.25, .95), (27.2, 7.1, .6)
    DRAUGHT, ESCAPE, PANELS, SEED = (24., -19.), (), (), 8
    BANDS = -11., 13.
    FRONT = 31.5
    BADGE = 12.7, 7.7
    SAIL = (11.2, -.6, 1.12), (9.2, 1.3, .78), 13.88, .7
    BLADES = 7, 1.05


BOATS = Maelstrom(), Scylla(), Warden(), Murmur()
