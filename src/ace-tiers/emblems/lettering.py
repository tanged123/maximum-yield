"""The fonts of the patches. patches.json names one for each squadron; the plugin picks one of PACKED for the others."""
from pathlib import Path

from PIL import ImageFont

HERE = Path(__file__).parent
FONTS = {
    "college": "Graduate-Regular.ttf",
    "stencil": "SairaStencilOne-Regular.ttf",
    "army": "BlackOpsOne-Regular.ttf",
    "narrow": "Anton-Regular.ttf",
    "slab": "AlfaSlabOne-Regular.ttf",
    "square": "RussoOne-Regular.ttf",
    "roman": "Cinzel-Variable.ttf",
    "uncial": "UncialAntiqua-Regular.ttf",
    "western": "Rye-Regular.ttf",
    "deco": "Limelight-Regular.ttf",
    "serif": "PlayfairDisplaySC-Black.ttf",
}
WEIGHTS = {"roman": 900}  # Fonts whose file has all weights.
# These stay readable at the size of a card. A new order gives the squadrons other fonts.
PACKED = ["college", "stencil", "narrow", "slab", "square", "roman", "uncial", "western"]


def load(name, size):
    font = ImageFont.truetype(str(HERE / FONTS[name]), size)
    if name in WEIGHTS:
        font.set_variation_by_axes([WEIGHTS[name]])
    return font


def capital(name):
    """Height of a capital E in a font of size 1. The H of the uncial letters has a longer stem."""
    return -load(name, 1000).getbbox("E", anchor="ls")[1] / 1000
