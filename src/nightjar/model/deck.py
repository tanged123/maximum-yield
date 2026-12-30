"""Writes the cockpit's files: python3 deck.py <the mod's BoscaliSummer.Nightjar.Cockpit resource> <a folder with its nightjar-deck-* and
nightjar-screen-* pictures> <output folder>.

deck.bin holds the shapes, joined by material so that there is less to draw, deck-*.bin the pictures and plates.bin the small screens
without their values. Places are in metres from the pilot's eye."""
import collections, gzip, io, os, struct, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from source import normals

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.append(os.path.join(HERE, '../../shared/model'))
from meshes import picture, shape, text, tidy  # noqa: E402

# Which picture covers which material. The others are plain colours.
FAMILIES = {
    'coat': 'Pressure blue|Canopy liner|Satin graphite|Cap carbon|Milled graphite|BDF blue|Hazard yellow|O2 olive|Frame composite',
    'metal': 'Dark alloy|Titanium|Sill titanium|Lined edge|Muted brass', 'rubber': 'Glare felt|Seal rubber',
    'weave': 'Seat fabric|Harness weave|Seat olive webbing', 'hide': 'Seat hide', 'lining': 'Cabin lining', 'faceplates': 'Engraved faceplate',
    'glazing': 'Pressure glazing', 'vsi': 'Dial VSI ink', 'height': 'Dial reserve ink', 'bus': 'Dial bus ink'}
FAMILY = {name: family for family, names in FAMILIES.items() for name in names.split('|')}
# How wide the pictures are, colour and relief. The lining is one drawing for the whole cabin and the faceplates carry small print.
SIZES = {'coat': (1024, 1024), 'metal': (1024, 1024), 'rubber': (512, 512), 'weave': (512, 512), 'hide': (512, 512), 'lining': (2048, 1024),
         'faceplates': (2048, None), 'glazing': (256, None), 'vsi': (512, None), 'height': (512, None), 'bus': (512, None)}

# What moves or shows something of its own. The rest is one group.
GROUPS = {'Stick': 'stick', 'Throttle': 'throttle', 'StandbyNeedle': 'needle_vsi', 'ReserveNeedle': 'needle_height', 'BusNeedle': 'needle_bus',
          'MainDisplay': 'main', 'MainFlightDisplay': 'flight', 'PortDisplay': 'left', 'StarboardDisplay': 'right'}
# The parts of the game's own cockpit screen that the two large ones show.
WINDOWS = {'main': ((0, .25), (.75, 1)), 'flight': ((.75834, .01757), (.99733, .42519))}

WHITE, CYAN, BRIGHT, DARK, AMBER, BLACK = (231, 242, 239), (116, 225, 217), (90, 250, 242), (44, 96, 104), (255, 182, 99), (5, 8, 13)
# The signs that values are written with, and the size of each.
SIGNS, WIDE, HIGH = '0123456789.+-', 28, 42


def read(path):
    """The materials (name, linear colour, metal, roughness, glow) and the pieces (name, material, points, normals, places in the picture, triangles)."""
    take = io.BytesIO(gzip.open(path).read()).read
    whole = lambda: struct.unpack('<i', take(4))[0]
    numbers = lambda n: struct.unpack(f'<{n}f', take(4 * n))

    def running():
        value = shift = 0
        while True:
            byte = take(1)[0]
            value |= (byte & 127) << shift
            shift += 7
            if byte < 128:
                return value

    if take(4) != b'NJC2':
        raise ValueError('this is not the cockpit of this version of the mod')
    materials = [(take(running()).decode(), numbers(3), *numbers(3)) for _ in range(whole())]
    pieces = []
    for _ in range(whole()):
        name, material, corners, count, bounds = take(running()).decode(), take(1)[0], whole(), whole(), numbers(6)
        points = np.stack([np.frombuffer(take(2 * corners), '<u2') for _ in range(3)], 1) / 65535 * bounds[3:] + bounds[:3]
        n = normals(np.frombuffer(take(2 * corners), 'i1'))
        uv = np.stack([np.frombuffer(take(2 * corners), '<f2') for _ in range(2)], 1).astype('f8')
        steps = np.array([running() for _ in range(count)])
        pieces.append((name, material, points, n, uv, np.cumsum((steps >> 1) ^ -(steps & 1)).reshape(-1, 3)))
    return materials, pieces


def join(pieces):
    """One shape for everything of one group and material."""
    joined = collections.defaultdict(list)
    for name, material, v, n, uv, t in pieces:
        group = GROUPS.get(name, '')
        if group in WINDOWS:
            low, high = map(np.array, WINDOWS[group])
            uv = low + uv * (high - low)
        joined[group, material].append((v, n, uv, t))
    for key, parts in sorted(joined.items()):
        starts = np.cumsum([0] + [len(part[0]) for part in parts])
        yield key, tidy(*(np.concatenate([part[k] for part in parts]) for k in range(3)), np.concatenate([part[3] + start for part, start in zip(parts, starts)]))


def small(image, size):
    return image if image.size == (size, size) else image.resize((size, size), Image.LANCZOS)


def relief(image, size):
    """The author's reliefs keep x in red times alpha. Here it is red alone."""
    a = np.asarray(image.convert('RGBA')).astype('f4')
    x = a[..., 0] * a[..., 3] / 255
    out = np.stack([x, a[..., 1], np.full_like(x, 255), np.full_like(x, 255)], -1)
    return small(Image.fromarray(out.round().astype('u1')), size)


def font(size):
    return ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSansMono-Bold.ttf', size)


def height_dial(image):
    """The author's dial counts the seconds of a rocket that this aircraft doesn't have. The same scale reads height in thousands of feet."""
    image = image.convert('RGBA')
    k = image.width / 256
    draw = ImageDraw.Draw(image)
    middle = 128 * k
    draw.rectangle((middle - 28 * k, 157 * k, middle + 28 * k, 190 * k), fill=image.getpixel((int(middle), int(150 * k))))
    draw.text((middle, 165 * k), 'HEIGHT', font=font(int(10 * k)), fill=CYAN, anchor='mm')
    draw.text((middle, 181 * k), '1000 ft', font=font(int(9 * k)), fill=WHITE, anchor='mm')
    return image


def relabel(faceplates):
    """The same dial's name on the panel below it. A row of names shares one corner of this picture."""
    image = faceplates.convert('RGBA')
    box = (1258, 1356, 1355, 1386)
    ground, ink = image.getpixel((1254, 1371)), max((image.getpixel((x, y)) for x in range(*box[::2]) for y in range(box[1], box[3])), key=sum)
    draw = ImageDraw.Draw(image)
    draw.rectangle(box, fill=ground)
    draw.text((1306, 1372), 'HEIGHT', font=font(23), fill=ink, anchor='mm')
    return image


def drive_plate(author):
    plate = author.convert('RGB').crop((0, 0, 512, 512))
    draw = ImageDraw.Draw(plate)
    draw.rectangle((4, 242, 506, 507), fill=BLACK)
    for y in (242, 330, 418):
        draw.line((14, y, 494, y), fill=DARK, width=2)
    for y, label in ((286, 'FUEL'), (374, 'WEAPONS'), (462, 'SKIN HEAT')):
        draw.text((20, y), label, font=font(29), fill=WHITE, anchor='lm')
    draw.rectangle((196, 270, 396, 302), outline=CYAN, width=2)
    draw.text((490, 286), '%', font=font(28), fill=CYAN, anchor='rm')
    draw.rectangle((196, 446, 490, 478), outline=CYAN, width=2)
    draw.line((426, 446, 426, 478), fill=AMBER, width=2)
    return plate


def flight_plate(author, feet):
    plate = author.convert('RGB')
    if feet:
        draw = ImageDraw.Draw(plate)
        for box, at, unit in (((410, 8, 450, 36), (424, 24), 'ft'), ((144, 106, 212, 134), (176, 123), 'fpm'), ((410, 106, 450, 134), (424, 123), 'ft')):
            draw.rectangle(box, fill=BLACK)
            draw.text(at, unit, font=font(29), fill=BRIGHT, anchor='mm')
    return plate


def signs(author):
    """A sheet with the signs for values above and the two words for the weapons below, white on clear."""
    sheet = Image.new('L', (408, HIGH + 44))
    for i in range(len(SIGNS)):
        sheet.paste(author.convert('L').crop((i * 64, 0, i * 64 + 64, 96)).resize((WIDE, HIGH), Image.LANCZOS), (i * WIDE, 0))
    draw = ImageDraw.Draw(sheet)
    for x, word in ((0, 'READY'), (204, 'LOCKED')):
        draw.rectangle((x, HIGH, x + 203, HIGH + 43), outline=255, width=3)
        draw.text((x + 102, HIGH + 22), word, font=font(30), fill=255, anchor='mm')
    return sheet


def plate(image):
    """Width, height and the dots from the lowest line up."""
    if image.mode == 'L':
        image = Image.merge('RGBA', [Image.new('L', image.size, 255)] * 3 + [image])
    return struct.pack('<HH', *image.size) + image.convert('RGBA').transpose(Image.FLIP_TOP_BOTTOM).tobytes()


def write(folder, name, data):
    with open(os.path.join(folder, name + '.bin'), 'wb') as file:
        file.write(gzip.compress(data, 9, mtime=0))


def main(resource, pictures, out):
    load = lambda name: Image.open(os.path.join(pictures, f'nightjar-{name}.png'))
    os.makedirs(out, exist_ok=True)
    materials, pieces = read(resource)
    data = b'ND72' + struct.pack('<i', len(materials))
    for name, colour, metal, rough, glow in materials:
        data += text(name) + text(FAMILY.get(name, '')) + struct.pack('<6f', *colour, metal, 1 - rough, glow)
    joined = list(join(pieces))
    data += struct.pack('<i', len(joined))
    for (group, material), corners in joined:
        data += text(group) + struct.pack('<i', material) + shape(*corners)
    write(out, 'deck', data)
    print(len(joined), 'pieces,', sum(len(corners[3]) for _, corners in joined), 'triangles')

    memory = 0
    for family, (wide, bumps) in SIZES.items():
        if family in ('vsi', 'height', 'bus'):
            image = load('screen-dial-' + ('reserve' if family == 'height' else family))
            image = height_dial(image) if family == 'height' else image
        else:
            image = load('deck-' + family)
            image = relabel(image) if family == 'faceplates' else image
        packed = picture(small(image.convert('RGBA'), wide))
        write(out, 'deck-' + family, packed)
        memory += len(packed)
        if bumps:
            packed = picture(relief(load(f'deck-{family}-normal'), bumps))
            write(out, f'deck-{family}-relief', packed)
            memory += len(packed)
    packed = picture(small(relabel(load('deck-faceplates-emit')), 1024))
    write(out, 'deck-faceplates-glow', packed)
    print(f'{(memory + len(packed)) / 1e6:.1f} MB of pictures')
    write(out, 'plates', b''.join(plate(image) for image in (flight_plate(load('screen-profile'), False), flight_plate(load('screen-profile'), True),
                                                              drive_plate(load('screen-drive')), signs(load('screen-glyphs')))))


if __name__ == '__main__':
    main(*sys.argv[1:4])
