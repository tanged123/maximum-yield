"""The faces of the Su-25's console units, 1024 x 1024: labels, rings and frames in worn white on dark grey."""
import os
import sys
from PIL import Image

sys.path.append(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../../shared/model'))
import cabin_labels

S = 1024
# name: (left, top, width, height) in points; the front of a unit is at the top
PLACES = {'breakers': (0, 0, 380, 420), 'breakers2': (390, 0, 380, 312), 'radio': (0, 430, 380, 300), 'start': (390, 322, 380, 280), 'nav': (390, 612, 380, 278),
          'supply': (0, 740, 380, 250), 'trim': (780, 0, 244, 146), 'oxygen': (780, 156, 244, 141), 'lights': (780, 307, 244, 145)}


def sheet():
    """Each unit's corners on the sheet, back left and front right, with v upwards"""
    return {n: cabin_labels.corners(place, S) for n, place in PLACES.items()}


def paint(sizes):
    """sizes: name -> (half width, half depth) in metres"""
    im = Image.new('RGB', (S, S), cabin_labels.GROUND); D = {}
    def breakers(rows, z0, dz, first):
        words = ('ГЕН', 'АКК', 'ПТО', 'НАСОС', 'РСБН', 'АРК', 'СПО', 'РВ', 'ОБОГР', 'КИСЛ', 'ФАРЫ', 'АНО', 'САУ', 'ДИСС', 'ШАССИ', 'ЗАКР', 'ПОЖ', 'ТОПЛ', 'СВЯЗЬ', 'СРО', 'АВАР', 'ГИДРО', 'ТРИМ', 'ОСВ')
        def f(t, line, ring):
            for r in range(rows):
                for i in range(6): t(-.0575 + .023 * i, z0 + dz * r + .0145, words[(first + r * 6 + i) % len(words)], 3)
                line((-.07, z0 + dz * r - .0125), (.07, z0 + dz * r - .0125), wide=.0004)
        return f
    D['breakers'] = breakers(4, -.058, .038, 0); D['breakers2'] = breakers(3, -.038, .036, 12)
    def radio(t, line, ring):
        for x, w in ((-.045, 'ГРОМК'), (0, 'КАНАЛ'), (.045, 'ШУМ')): ring(x, -.026, .0155); t(x, -.0035, w, 3.4)
        t(0, .042, 'РАДИО', 4.6); t(-.05, .046, 'ВКЛ', 3.4); t(.05, .046, 'РК', 3.4)
    D['radio'] = radio
    def trim(t, line, ring):
        for x, w in zip((-.05, -.025, 0, .025, .05), ('КРЕН', 'ТАНГ', 'КУРС', 'ДЕМПФ', 'ВЫКЛ')): t(x, .006, w, 3.6); t(x, -.031, 'ВКЛ', 2.8)
        t(0, .0375, 'САУ', 4)
    D['trim'] = trim
    def oxygen(t, line, ring): ring(-.03, 0, .029, 12, 300); t(.045, .034, 'КИСЛОРОД', 3.8); t(.045, .004, 'СМЕСЬ', 3.4); ring(.045, -.016, .0135, 6, 180)
    D['oxygen'] = oxygen
    def start(t, line, ring):
        for x, w in zip((-.052, -.018, .018, .052), ('СТОП Л', 'ЗАПУСК Л', 'ЗАПУСК П', 'СТОП П')): t(x, .002, w, 3.6)
        t(0, .046, 'ДВИГАТЕЛИ', 4.2); line((-.066, .012), (.066, .012), wide=.0005)
    D['start'] = start
    def supply(t, line, ring):
        for x, w in zip((-.05, -.017, .017, .05), ('АККУМ', 'ГЕН Л', 'ГЕН П', 'АВАР')): t(x, .003, w, 3.6); t(x, -.0405, 'ВЫКЛ', 2.8)
        t(0, .043, 'ПИТАНИЕ', 4.2)
    D['supply'] = supply
    def nav(t, line, ring): ring(-.045, -.022, .019, 12, 330); ring(.045, -.022, .019, 12, 330); t(-.045, .008, 'АЗИМУТ', 3.6); t(.045, .008, 'ДАЛЬН', 3.6); t(0, .008, 'АЭР', 3.6); t(0, .042, 'НАВИГАЦИЯ', 4.4); [t(x, -.037, w, 3.2) for x, w in ((-.016, '1'), (0, '2'), (.016, '3'))]
    D['nav'] = nav
    def lights(t, line, ring):
        for x, w in zip((-.05, -.017, .017, .05), ('ПРИБ', 'ПУЛЬТ', 'АНО', 'ФАРЫ')): ring(x, -.004, .0125, 8); t(x, .021, w, 3.6)
        t(0, .036, 'ОСВЕЩЕНИЕ', 4)
    D['lights'] = lights
    for n, (x, y, w, h) in PLACES.items(): im.paste(cabin_labels.face(w, h, *sizes[n], D[n]), (x, y))
    return cabin_labels.worn(im, 25)
