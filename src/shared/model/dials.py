"""Round instruments that a cockpit's author only drew, made anew with needles that move: Dials(deck).add(...), then done()."""
import math
import numpy as np
from PIL import Image, ImageDraw, ImageFont

# The game's metres and km/h as the feet and knots that the plugin reads.
FEET, KNOTS = 3.28084, 1 / 1.852
CELL, WHITE, DARK = 256, (232, 236, 230), (12, 13, 15)
FONT = '/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf'


class Dials:
    """All faces share one picture, so they are drawn at once."""
    def __init__(self, deck, name='dials', most=4):
        self.deck, self.name, self.most, self.count = deck, name, most, 0
        self.across = math.ceil(math.sqrt(most))
        self.sheet = Image.new('RGB', (self.across * CELL,) * 2, DARK)
        deck.finish(name, colour=name, glow=name, light=(.45, .45, .45), smooth=.5)
        deck.finish(name + '-needle', tint=(.9, .9, .86, 1), light=(.4, .4, .38), smooth=.3)

    def add(self, middle, right, up, radius, drive, title='', values=(0, 10), low=0, high=None, endless=False, step=2, start=-135, sweep=270):
        """right and up lie in the face, as the pilot sees it. values are the numbers at both ends of the scale, low and high what the
        drive reads there. An angle is measured clockwise from the top. The drive 'roll' gives an artificial horizon and 'heading' a compass,
        whose cards turn as a whole."""
        assert self.count < self.most
        cell = self.count
        self.count += 1
        middle, right, up = (np.asarray(a, float) for a in (middle, right, up))
        right, up = right / np.linalg.norm(right), up / np.linalg.norm(up)
        out = np.cross(up, right)                                  # towards the pilot, in the game's left-handed axes
        card = drive in ('roll', 'heading')
        face = self._horizon() if drive == 'roll' else self._compass() if card else self._scale(title, values, step, start, sweep)
        x, y = cell % self.across, cell // self.across
        self.sheet.paste(face, (x * CELL, y * CELL))
        angles = np.radians(np.arange(33) * 360 / 32)
        ring = np.c_[np.sin(angles), np.cos(angles)]
        disc = np.r_[[[0, 0]], ring]
        uv = np.c_[(x + .5 + .49 * disc[:, 0]) / self.across, 1 - (y + .5 - .49 * disc[:, 1]) / self.across]
        name = f'{self.name}_{cell}'
        if card:
            # A turn to the left counts up: the horizon leans left when the aircraft banks right, and the compass turns left in a right turn.
            self.deck.mover(name, drive, middle, -out, (0, 360, 0, 360), endless=True)
        else:
            self.deck.mover(name, drive, middle, -out, (low, high if high is not None else values[1], -start, -start - sweep), endless)
        self._piece(self.name, middle + out * .001, right, up, disc * radius, uv, [(0, i, i + 1) for i in range(1, 33)], name if card else '')
        if drive == 'heading':
            mark = np.array([[0, .62], [-.07, .98], [.07, .98]]) * radius
            self._piece(self.name + '-needle', middle + out * .0018, right, up, mark, np.zeros((3, 2)), [(0, 1, 2)])
        elif card:                                                 # a small aircraft that stays level with ours
            bar = np.array([[-.55, -.035], [-.55, .035], [.55, .035], [.55, -.035]]) * radius
            self._piece(self.name + '-needle', middle + out * .0018, right, up, bar, np.zeros((4, 2)), [(0, 1, 2), (0, 2, 3)])
        else:
            tip = np.array([[-.05, -.18], [-.03, .74], [.03, .74], [.05, -.18]]) * radius
            self._piece(self.name + '-needle', middle + out * .0018, right, up, tip, np.zeros((4, 2)), [(0, 1, 2), (0, 2, 3)], name)

    def _piece(self, finish, middle, right, up, flat, uv, t, mover=''):
        v = middle + flat[:, :1] * right + flat[:, 1:] * up
        self.deck.piece(finish, v, np.tile(np.cross(up, right), (len(v), 1)), uv, np.array(t), mover)

    @staticmethod
    def _scale(title, values, step, start, sweep):
        big = Image.new('RGB', (CELL * 2,) * 2, DARK)
        d, c = ImageDraw.Draw(big), CELL
        low, high = values
        font = lambda size: ImageFont.truetype(FONT, size)
        at = lambda value, r: (c + r * math.sin(a := math.radians(start + sweep * (value - low) / (high - low))), c - r * math.cos(a))
        ticks = round((high - low) / step)
        for i in range(ticks * 2 + 1):
            value = low + i * step / 2
            d.line([at(value, c * .93), at(value, c * (.78 if i % 2 == 0 else .85))], fill=WHITE, width=9 if i % 2 == 0 else 5)
            if i % 2 == 0:
                d.text(at(value, c * .6), f'{value:g}', font=font(58), fill=WHITE, anchor='mm')
        d.text((c, c * 1.72), title, font=font(46), fill=(190, 200, 190), anchor='mm')
        return big.resize((CELL,) * 2, Image.LANCZOS)

    @staticmethod
    def _compass():
        big = Image.new('RGB', (CELL * 2,) * 2, DARK)
        d, c = ImageDraw.Draw(big), CELL
        for angle in range(0, 360, 10):
            a, r = math.radians(angle), .84 if angle % 30 else .78
            d.line([c + c * .95 * math.sin(a), c - c * .95 * math.cos(a), c + c * r * math.sin(a), c - c * r * math.cos(a)], fill=WHITE, width=7)
            if angle % 30 == 0:
                sign = Image.new('L', (120, 120))
                ImageDraw.Draw(sign).text((60, 60), {0: 'N', 90: 'E', 180: 'S', 270: 'W'}.get(angle, str(angle // 10)), font=ImageFont.truetype(FONT, 62), fill=255, anchor='mm')
                sign = sign.rotate(-angle, Image.BICUBIC)
                big.paste(WHITE, (round(c + c * .6 * math.sin(a)) - 60, round(c - c * .6 * math.cos(a)) - 60), sign)
        return big.resize((CELL,) * 2, Image.LANCZOS)

    @staticmethod
    def _horizon():
        big = Image.new('RGB', (CELL * 2,) * 2, (52, 104, 158))
        d, c = ImageDraw.Draw(big), CELL
        d.rectangle([0, c, 2 * c, 2 * c], fill=(96, 62, 34))
        d.line([0, c, 2 * c, c], fill=WHITE, width=8)
        for i, wide in ((-2, .34), (-1, .2), (1, .2), (2, .34)):
            d.line([c - wide * c, c + i * c * .22, c + wide * c, c + i * c * .22], fill=WHITE, width=5)
        for angle in range(-60, 61, 30):
            a = math.radians(angle)
            d.line([c + c * .95 * math.sin(a), c - c * .95 * math.cos(a), c + c * .8 * math.sin(a), c - c * .8 * math.cos(a)], fill=WHITE, width=8)
        return big.resize((CELL,) * 2, Image.LANCZOS)

    def done(self):
        self.deck.picture(self.name, self.sheet)
