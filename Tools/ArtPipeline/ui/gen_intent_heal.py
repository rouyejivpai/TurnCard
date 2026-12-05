"""Generate the missing heal intent icon.

Spec (project UI icon grid): 16x16 canvas, content inside a centred 10x10 area
(3 px transparent margin). Runtime uses point filtering and the icon is shown
scaled in the enemy intent bubble.

Run:
    python Tools/ArtPipeline/ui/gen_intent_heal.py
"""
import os
import random

from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
ICON_DIR = os.path.join(ROOT, "Assets", "Game", "Resources", "Art", "UI", "enemy")
STUN_META = os.path.join(ICON_DIR, "intent_stun.png.meta")

INK = (22, 30, 24, 255)
GREEN = (92, 210, 122, 255)
GREEN_HI = (196, 255, 206, 255)
GREEN_DK = (44, 132, 74, 255)

# 10x10 design, drawn at (3,3) on the 16x16 canvas.
PATTERN = [
    "...##.....",
    "...#++#...",
    "...#*+#...",
    "###++++###",
    "#*+++++++#",
    "#+++++++*#",
    "##++++++##",
    "...#++#...",
    "...#++#...",
    "...##.....",
]


def main():
    icon = Image.new("RGBA", (16, 16), (0, 0, 0, 0))
    colors = {"#": INK, "+": GREEN, "*": GREEN_HI}
    for y, row in enumerate(PATTERN):
        for x, ch in enumerate(row):
            if ch == ".":
                continue
            icon.putpixel((3 + x, 3 + y), colors[ch])

    # a darker lower edge keeps the plus readable at 3x
    for x in range(4, 12):
        if icon.getpixel((x, 12))[3] > 0:
            icon.putpixel((x, 12), GREEN_DK)

    os.makedirs(ICON_DIR, exist_ok=True)
    png_path = os.path.join(ICON_DIR, "intent_heal.png")
    icon.save(png_path)

    meta = open(STUN_META, encoding="utf-8").read()
    meta_path = png_path + ".meta"
    if os.path.exists(meta_path):
        old = open(meta_path, encoding="utf-8").read()
        for line in old.splitlines():
            if line.startswith("guid: "):
                guid = line[6:].strip()
                break
        else:
            guid = "%032x" % random.getrandbits(128)
    else:
        guid = "%032x" % random.getrandbits(128)
    meta = meta.replace("guid: 8cf43c67f4639644496b99f1d76fd4dd", "guid: " + guid)
    with open(meta_path, "w", encoding="utf-8") as handle:
        handle.write(meta)

    print("wrote", png_path)
    print("guid", guid)


if __name__ == "__main__":
    main()
