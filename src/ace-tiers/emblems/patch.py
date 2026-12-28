"""Sews a squadron's artwork into a finished patch: frame, stitched border, name, and a motto or a few signs.

Usage: patch.py <artwork.png> <name in patches.json> <out.png>
"font" in patches.json is one of lettering.py. The result is 1024 x 1024 with a clear background, as NO Aces High wants it. Needs Chromium; name its program in
CHROMIUM if it isn't called that.
"""
import base64
import html
import json
import math
import os
import subprocess
import sys
import tempfile
from pathlib import Path

from lettering import FONTS, WEIGHTS, capital, load

HERE = Path(__file__).parent


def star_circle(radius, depth, points):
    """A circle whose edge waves in and out, for the sun."""
    steps = points * 12
    spots = []
    for i in range(steps):
        turn = 2 * math.pi * i / steps
        r = radius - depth * (0.5 - 0.5 * math.cos(points * turn))
        spots.append(f"{512 + r * math.sin(turn):.1f} {512 - r * math.cos(turn):.1f}")
    return "M" + " L".join(spots) + " Z"


def circle(radius):
    return f"M{512 - radius} 512 a{radius} {radius} 0 1 1 {2 * radius} 0 a{radius} {radius} 0 1 1 {-2 * radius} 0 Z"


SHAPES = {
    "circle": circle(496),
    "sun": star_circle(502, 30, 24),
    "octagon": "M316 16 H708 L1008 316 V708 L708 1008 H316 L16 708 V316 Z",
    "square": "M92 20 H932 Q1004 20 1004 92 V932 Q1004 1004 932 1004 H92 Q20 1004 20 932 V92 Q20 20 92 20 Z",
    "shield": "M512 14 C640 74 800 92 960 78 C972 250 984 420 950 560 C900 770 720 920 512 1012 C304 920 124 770 74 560 C40 420 52 250 64 78 C224 92 384 74 512 14 Z",
    "arch": "M512 10 C740 130 916 300 930 560 V1006 H94 V560 C108 300 284 130 512 10 Z",
}
ROUND = {"circle", "sun"}


def fitted(spec, text, high, wide, spacing):
    """Font size and height of the capitals for a line that is at most this high and wide. Spacing counts in font sizes."""
    if not text:
        return 0, 0
    tall = capital(spec["font"])
    size = min(high / tall, wide / (load(spec["font"], 1000).getlength(text) / 1000 + spacing * len(text)))
    return size, size * tall


def sign(kind, x, y, size, turn=0):
    """One of the small signs that a patch without a motto has in its place. PatchSewer.cs has the same ones."""
    star = " ".join(f"{(r := 1 if i % 2 == 0 else 0.42) * math.sin(i * math.pi / 5):.3f},{-r * math.cos(i * math.pi / 5):.3f}" for i in range(10))
    path = {
        "star": f"M{star} Z",
        "bars": "M-.75 -.9 H-.25 V.9 H-.75 Z M.25 -.9 H.75 V.9 H.25 Z",
        "dots": "M-.62 0 a.62 .62 0 1 1 1.24 0 a.62 .62 0 1 1 -1.24 0 Z",
        "crescent": "M.45 -.84 A.95 .95 0 1 0 .93 .2 A.78 .78 0 1 1 .45 -.84 Z",
        "chevron": "M-.95 .1 L0 -.7 L.95 .1 V.75 L0 -.05 L-.95 .75 Z",
        "diamond": "M0 -1 L.77 0 L0 1 L-.77 0 Z",
    }[kind]
    return f'<path d="{path}" class="sign" transform="translate({x:.1f} {y:.1f}) rotate({turn:.1f}) scale({size})"/>'


def ring(spec, art):
    """The name on a band round the picture, and the motto or signs below."""
    inner = 356
    name, motto = html.escape(spec["name"]), html.escape(spec.get("motto", ""))
    high, scale = 57, 1
    if spec["shape"] == "sun":  # The waves take room from the band.
        inner, high, scale = 334, 46, 0.85
    size, tall = fitted(spec, spec["name"], high, 860 * scale, 0.06)
    small, low = fitted(spec, motto, 38 * scale, 680 * scale, 0.08)
    top, low = inner + 28 + (high - tall) / 2, inner + 28 + (high + low) / 2
    signs = ""
    if not motto:
        far = inner + 28 + high / 2
        signs = "".join(sign(spec["sign"], 512 + far * math.sin(a), 512 + far * math.cos(a), 24 * scale, -math.degrees(a)) for a in (-0.24, 0, 0.24))
    return f"""
    <path d="{SHAPES[spec['shape']]}" fill="{spec['ground']}"/>
    <clipPath id="hole"><circle cx="512" cy="512" r="{inner}"/></clipPath>
    <image href="{art}" x="{512 - inner - 6}" y="{512 - inner - 6}" width="{2 * inner + 12}" height="{2 * inner + 12}" clip-path="url(#hole)" preserveAspectRatio="xMidYMid slice"/>
    <circle cx="512" cy="512" r="{inner + 6}" class="dark" stroke-width="26"/>
    <circle cx="512" cy="512" r="{inner + 6}" class="thread" stroke-width="14"/>
    <circle cx="512" cy="512" r="{inner + 6}" class="stitch" stroke-width="14"/>
    <path id="up" d="M{512 - top} 512 A{top} {top} 0 0 1 {512 + top} 512" fill="none"/>
    <path id="down" d="M{512 - low} 512 A{low} {low} 0 0 0 {512 + low} 512" fill="none"/>
    <text class="name" font-size="{size:.0f}" letter-spacing="{size * 0.06:.1f}"><textPath href="#up" startOffset="50%" text-anchor="middle">{name}</textPath></text>
    <text class="name motto" font-size="{small:.0f}" letter-spacing="{small * 0.08:.1f}"><textPath href="#down" startOffset="50%" text-anchor="middle">{motto}</textPath></text>
    <path d="M122 484 l14 28 -14 28 -14 -28Z M902 484 l14 28 -14 28 -14 -28Z" fill="{spec['thread']}"/>
    {signs}"""


def scroll(spec, art):
    """The picture fills the shape, with the name on a ribbon across the lower part."""
    shape = spec["shape"]
    middle, half, y = {"shield": (512, 470, 716), "octagon": (512, 480, 730), "square": (512, 494, 716), "arch": (512, 484, 734)}[shape]
    name, motto = html.escape(spec["name"]), html.escape(spec.get("motto", ""))
    size, tall = fitted(spec, spec["name"], 84, 760, 0.04)
    if shape == "shield":  # Its tip has room for the squadron's number only.
        motto = spec["number"]
        small, low = fitted(spec, motto, 46, 200, 0.06)
    else:
        small, low = fitted(spec, motto, 34, {"octagon": 400, "square": 780, "arch": 740}[shape], 0.06)
    high, bend = 132, 34
    left, right = middle - half, middle + half
    box = {"shield": (76, 16, 872), "octagon": (40, -10, 944), "square": (40, -30, 944), "arch": (76, 40, 872)}[shape]
    ribbon = (f"M{left + 60} {y} Q{middle} {y + 2 * bend} {right - 60} {y} V{y + high} Q{middle} {y + high + 2 * bend} {left + 60} {y + high} Z")
    tails = (f"M{left + 78} {y + 34} L{left} {y + 22} L{left + 34} {y + 88} L{left} {y + high + 22} L{left + 110} {y + high + 36} Z "
             f"M{right - 78} {y + 34} L{right} {y + 22} L{right - 34} {y + 88} L{right} {y + high + 22} L{right - 110} {y + high + 36} Z")
    base = y + high / 2 + tall * 0.48
    signs = ""
    if not motto:
        count, place = {"octagon": (1, 934), "square": (3, 936), "arch": (2, 940)}[shape]
        signs = "".join(sign(spec["sign"], 512 + 74 * i, place, 24) for i in range(-count, count + 1))
    under = 946 if shape == "shield" else y + high + bend + 26 + low
    return f"""
    <clipPath id="hole"><path d="{SHAPES[shape]}"/></clipPath>
    <g clip-path="url(#hole)"><rect width="1024" height="1024" fill="{spec['ground']}"/>
    <image href="{art}" x="{box[0]}" y="{box[1]}" width="{box[2]}" height="{box[2]}" preserveAspectRatio="xMidYMid slice"/>
    <path d="M0 {y + 50} Q512 {y + 50 + 2 * bend} 1024 {y + 50} V1024 H0 Z" fill="{spec['ground']}"/></g>
    BORDER
    <path d="{tails}" fill="{spec['thread']}" stroke="{spec['edge']}" stroke-width="12" stroke-linejoin="round"/>
    <path d="{tails}" fill="#000" opacity=".35"/>
    <path d="{ribbon}" fill="{spec['ground']}" stroke="{spec['edge']}" stroke-width="30" stroke-linejoin="round"/>
    <path d="{ribbon}" fill="none" class="thread" stroke-width="14" stroke-linejoin="round"/>
    <path d="{ribbon}" fill="none" class="stitch" stroke-width="14"/>
    <path id="up" d="M{left + 60} {base} Q{middle} {base + 2 * bend} {right - 60} {base}" fill="none"/>
    <text class="name" font-size="{size:.0f}" letter-spacing="{size * 0.04:.1f}"><textPath href="#up" startOffset="50%" text-anchor="middle">{name}</textPath></text>
    <text class="name motto" x="512" y="{under:.0f}" font-size="{small:.0f}" letter-spacing="{small * 0.06:.1f}" text-anchor="middle">{motto}</text>
    {signs}"""


def page(spec, artwork):
    art = "data:image/png;base64," + base64.b64encode(Path(artwork).read_bytes()).decode()
    letters = base64.b64encode((HERE / FONTS[spec["font"]]).read_bytes()).decode()
    path = SHAPES[spec["shape"]]
    # Strokes lie half outside the shape. The clip cuts that half off, so each is given at twice its width.
    border = f"""<g clip-path="url(#edge)"><path d="{path}" class="dark" stroke-width="104"/><path d="{path}" class="thread" stroke-width="84"/>
    <path d="{path}" class="stitch" stroke-width="84"/><path d="{path}" class="shade" stroke-width="84"/><path d="{path}" class="dark" stroke-width="12"/></g>"""
    body = ring(spec, art) + border if spec["shape"] in ROUND else scroll(spec, art).replace("BORDER", border)
    return f"""<style>@font-face{{font-family:Sewn;font-weight:100 900;src:url(data:font/ttf;base64,{letters})}}
    body{{margin:0}} .dark{{fill:none;stroke:{spec['edge']}}} .thread{{fill:none;stroke:{spec['thread']}}}
    .stitch{{fill:none;stroke:#000;opacity:.3;stroke-dasharray:2.2 4.6}} .shade{{fill:none;stroke:url(#light)}}
    .name{{font-family:Sewn;font-weight:{WEIGHTS.get(spec["font"], 400)};fill:{spec['ink']};stroke:{spec['edge']};stroke-width:7px;paint-order:stroke}} .motto{{fill:{spec['thread']};stroke-width:4px}}
    .sign{{fill:{spec['thread']};stroke:{spec['edge']};stroke-width:4px;vector-effect:non-scaling-stroke;paint-order:stroke}}
    #cloth{{mix-blend-mode:overlay}}</style>
    <svg width="1024" height="1024" viewBox="0 0 1024 1024" xmlns="http://www.w3.org/2000/svg">
    <defs><clipPath id="edge"><path d="{path}"/></clipPath>
    <linearGradient id="light" x2="1" y2="1"><stop stop-color="#fff" stop-opacity=".28"/><stop offset=".5" stop-color="#fff" stop-opacity="0"/><stop offset="1" stop-color="#000" stop-opacity=".35"/></linearGradient>
    <pattern id="weave" width="6" height="6" patternUnits="userSpaceOnUse" patternTransform="rotate(38)"><path d="M0 1.5H6" stroke="#fff" stroke-width="1.6" opacity=".22"/><path d="M0 4.5H6" stroke="#000" stroke-width="1.6" opacity=".3"/></pattern></defs>
    {body}
    <g id="cloth" clip-path="url(#edge)"><path d="{path}" fill="url(#weave)"/></g></svg>"""


def main():
    artwork, name, out = sys.argv[1:4]
    spec = json.loads((HERE / "patches.json").read_text())[name]
    with tempfile.TemporaryDirectory() as folder:
        sheet = Path(folder) / "patch.html"
        sheet.write_text(page(spec, artwork), encoding="utf-8")
        subprocess.run([os.environ.get("CHROMIUM", "chromium"), "--headless", "--no-sandbox", "--hide-scrollbars", "--default-background-color=00000000",
                        "--window-size=1024,1024", f"--screenshot={Path(out).resolve()}", sheet.as_uri()], check=True, capture_output=True)


if __name__ == "__main__":
    main()
