"""战斗界面能量牌：背景板（48x16 设计像素，导出 3x = 144x48）。

结构：深色圆角板 + 金色描边 + 左侧闪电；数字文本由 TMP 单独叠在右侧。
配色沿用 HUD：暗红 #2e1512 / 金 #8a5a1e·#fbb553 / 奶油 #fef2d1。
"""
from PIL import Image, ImageDraw
import os

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
OUT = os.path.join(ROOT, "Assets", "Game", "Resources", "Art", "UI", "battle", "energy_bg.png")
PREVIEW = os.path.join(ROOT, "obj", "ui_preview", "energy_badge_preview.png")

W, H = 48, 16
SCALE = 3

INK = (36, 16, 24, 255)        # 241018
GOLD_DARK = (138, 90, 30, 255)  # 8a5a1e
GOLD = (251, 181, 83, 255)      # fbb553
CREAM = (254, 242, 209, 255)    # fef2d1
PLATE = (46, 21, 18, 255)       # 2e1512
PLATE_TOP = (74, 34, 26, 255)   # 4a221a

BOLT = [
    "....BBBB...",
    "...BBBB....",
    "..BBBB.....",
    ".BBBBBB....",
    "BBBBBBB....",
    "BBBBBBBBB..",
    "....BBBBB..",
    "...BBBB....",
    "..BBBB.....",
    ".BBBB......",
    "BBBB.......",
]


def plate():
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)

    # 圆角外框：1px 墨色 -> 1px 金边 -> 内部
    d.rounded_rectangle([0, 0, W - 1, H - 1], radius=3, fill=INK)
    d.rounded_rectangle([1, 1, W - 2, H - 2], radius=2, fill=GOLD_DARK)
    d.rounded_rectangle([2, 2, W - 3, H - 3], radius=2, fill=PLATE)

    # 闪电：金色实心，左上受光的一圈提亮成奶油色
    bolt = set()
    ox, oy = 5, 2
    for y, row in enumerate(BOLT):
        for x, ch in enumerate(row):
            if ch == "B":
                bolt.add((ox + x, oy + y))

    for (px, py) in bolt:
        lit = (px - 1, py) not in bolt or (px, py - 1) not in bolt
        if 0 <= px < W and 0 <= py < H:
            im.putpixel((px, py), CREAM if lit else GOLD)
    return im


def main():
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    os.makedirs(os.path.dirname(PREVIEW), exist_ok=True)

    art = plate()
    art.resize((W * SCALE, H * SCALE), Image.NEAREST).save(OUT)

    bg = Image.new("RGBA", (W * SCALE * 4 + 40, H * SCALE * 4 + 40), (26, 18, 22, 255))
    bg.alpha_composite(art.resize((W * SCALE * 4, H * SCALE * 4), Image.NEAREST), (20, 20))
    bg.save(PREVIEW)
    print("wrote", OUT, (W * SCALE, H * SCALE))


if __name__ == "__main__":
    main()
