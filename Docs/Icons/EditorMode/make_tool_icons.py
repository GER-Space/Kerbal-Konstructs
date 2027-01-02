"""
Builds the gizmo buttons of the Editor Mode toolbar (GameData/KerbalKonstructs/Assets/editorMode*.png, 96 x 96,
with _hover, _down and _disabled states; _disabled is the look of the active tool) from the SVG glyphs in this
folder. The symbols are those of the VAB / SPH tools (offset: a ring with three axes, rotate: a globe, angle snap:
a yellow hexagon or circle with a dot), drawn new in the style of the other Editor Mode buttons: the background of each state is the editorModeSave button's
(its glyph painted over with the state's fill color), the glyph is rendered at 76 px and placed at 10, 10.

Needs rsvg-convert and Pillow. Run from the repository root:  python3 Docs/Icons/EditorMode/make_tool_icons.py
"""
import os
import subprocess
import tempfile

from PIL import Image

ASSETS = "GameData/KerbalKonstructs/Assets"
HERE = os.path.dirname(os.path.abspath(__file__))
STATES = ["", "_hover", "_down", "_disabled"]
# name: (svg, tint of the glyph in the _disabled state = the active tool, like the VAB's green / pink "on" icons)
ICONS = {
    "editorModeMove": ("editorMode_move.svg", (150, 255, 120)),
    "editorModeRotate": ("editorMode_rotate.svg", (255, 175, 200)),
    "editorModeSnapOn": ("editorMode_snapOn.svg", None),
    "editorModeSnapOff": ("editorMode_snapOff.svg", None),
}
GLYPH_SIZE = 76
GLYPH_OFFSET = (10, 10)
INNER = (7, 7, 89, 89)


def background(state):
    image = Image.open(os.path.join(ASSETS, "editorModeSave" + state + ".png")).convert("RGBA")
    fill = image.getpixel((8, 48))
    pixels = image.load()
    for y in range(INNER[1], INNER[3]):
        for x in range(INNER[0], INNER[2]):
            pixels[x, y] = fill
    return image


def glyph(svg):
    with tempfile.TemporaryDirectory() as tmp:
        png = os.path.join(tmp, "glyph.png")
        subprocess.run(["rsvg-convert", "-w", str(GLYPH_SIZE), "-h", str(GLYPH_SIZE), "-o", png, os.path.join(HERE, svg)], check=True)
        return Image.open(png).convert("RGBA")


def tinted(image, color):
    """the glyph in a color: its brightness times the color"""
    r, g, b, a = image.split()
    gray = Image.merge("RGB", (r, g, b)).convert("L")
    out = Image.merge("RGB", tuple(gray.point(lambda v, c=c: v * c // 255) for c in color))
    out.putalpha(a)
    return out


def main():
    for name, (svg, activeTint) in ICONS.items():
        g = glyph(svg)
        for state in STATES:
            button = background(state)
            button.alpha_composite(tinted(g, activeTint) if (state == "_disabled" and activeTint) else g, GLYPH_OFFSET)
            button.save(os.path.join(ASSETS, name + state + ".png"))
            print("wrote", name + state + ".png")


if __name__ == "__main__":
    main()
