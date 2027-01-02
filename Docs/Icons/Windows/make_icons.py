"""
Renders the pictures of KK's windows and of the landing guide (GameData/KerbalKonstructs/Assets/<name>.png) from the
SVG files in this folder, at the size given in each SVG.

Needs rsvg-convert. Run from the repository root:  python3 Docs/Icons/Windows/make_icons.py
"""
import glob
import os
import subprocess

ASSETS = "GameData/KerbalKonstructs/Assets"
HERE = os.path.dirname(os.path.abspath(__file__))

for svg in sorted(glob.glob(os.path.join(HERE, "*.svg"))):
    png = os.path.join(ASSETS, os.path.splitext(os.path.basename(svg))[0] + ".png")
    subprocess.run(["rsvg-convert", "-o", png, svg], check=True)
    print("wrote", png)
