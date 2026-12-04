"""Choice / confirm UI art: pixel check button.

* btn_confirm.png        36x24 art -> 108x72 UI, 9-slice border 3
* btn_confirm_pressed    bevel pushed in
* icon_check.png         green pixel check, 20x16 art -> 60x48 UI

(选中的牌不再用贴图框，改成卡牌描边 shader 发光，见 CardView.SetChoiceGlow)

Live under Resources/Art/UI/battle so BattleForm can Resources.Load them.
Authored at "design pixels", shown at 3x (sprite PPU 100/3).
"""
from PIL import Image, ImageDraw, ImageFont
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gen_ui_buttons import (ROOT, OLIVE, DARKGOLD, GOLD, GOLD_HI, GOLD_LT, GOLD_DK,
                            BODY, BODY_PRESSED, SHADOW, LIGHT, CREAM)

OUT_DIR = os.path.join(ROOT, "Assets", "Game", "Resources", "Art", "UI", "battle")
PREVIEW_DIR = os.path.join(ROOT, "obj", "ui_preview")

CHECK = (124, 224, 90, 255)       # 7ce05a
CHECK_HI = (198, 250, 168, 255)   # c6faa8
CHECK_DK = (34, 92, 38, 255)      # 225c26
CHECK_OUT = (18, 44, 22, 255)     # 122c16

W, H = 36, 24
BORDER = 3


def plate(pressed=False):
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    px = im.load()
    body = BODY_PRESSED if pressed else BODY
    for y in range(H):
        for x in range(W):
            e = min(x, y, W - 1 - x, H - 1 - y)
            if e == 0:
                c = OLIVE
            elif e == 1:
                c = DARKGOLD
            elif e == 2:
                if pressed:
                    c = GOLD_DK if y == 2 else (GOLD_HI if y == H - 3 else GOLD)
                elif y == 2:
                    c = GOLD_HI
                elif y == H - 3:
                    c = GOLD_DK
                elif x == 2:
                    c = GOLD_LT
                elif x == W - 3:
                    c = GOLD_DK
                else:
                    c = GOLD
            else:
                c = body
            px[x, y] = c
    row = H - 1 - BORDER if pressed else BORDER
    for x in range(BORDER, W - BORDER):
        px[x, row] = LIGHT if pressed else SHADOW
    for x, y in ((2, 2), (W - 3, 2), (2, H - 3), (W - 3, H - 3)):
        px[x, y] = (GOLD_DK if y == 2 else GOLD_LT) if pressed else (GOLD_HI if y == 2 else GOLD_DK)
    return im


def _dist_to_segment(px, py, ax, ay, bx, by):
    vx, vy = bx - ax, by - ay
    wx, wy = px - ax, py - ay
    length2 = vx * vx + vy * vy
    t = 0.0 if length2 == 0 else max(0.0, min(1.0, (wx * vx + wy * vy) / length2))
    cx, cy = ax + t * vx, ay + t * vy
    return math.hypot(px - cx, py - cy)


def _line(x0, y0, x1, y1):
    """Bresenham line, integer endpoints."""
    points = []
    dx = abs(x1 - x0)
    dy = -abs(y1 - y0)
    sx = 1 if x0 < x1 else -1
    sy = 1 if y0 < y1 else -1
    err = dx + dy
    while True:
        points.append((x0, y0))
        if x0 == x1 and y0 == y1:
            break
        e2 = 2 * err
        if e2 >= dy:
            err += dy
            x0 += sx
        if e2 <= dx:
            err += dx
            y0 += sy
    return points


def check_icon(size=(20, 16)):
    """Chunky 45-degree check drawn with a square brush: uniform pixel strokes."""
    w, h = size
    mask = [[False] * w for _ in range(h)]

    # A -> B (short arm down-right), B -> C (long arm up-right), 3x3 brush
    a = (4, 8)
    b = (9, 13)
    c = (16, 3)
    for p, q in ((a, b), (b, c)):
        for (x, y) in _line(p[0], p[1], q[0], q[1]):
            for dx in (-1, 0, 1):
                for dy in (-1, 0, 1):
                    nx, ny = x + dx, y + dy
                    if 0 <= nx < w and 0 <= ny < h:
                        mask[ny][nx] = True

    def filled(x, y):
        return 0 <= x < w and 0 <= y < h and mask[y][x]

    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    px = im.load()
    for y in range(h):
        for x in range(w):
            if not mask[y][x]:
                continue
            if not (filled(x - 1, y) and filled(x + 1, y) and filled(x, y - 1) and filled(x, y + 1)):
                px[x, y] = CHECK_DK
            elif not (filled(x - 1, y) and filled(x, y - 1)):
                px[x, y] = CHECK_HI
            elif not (filled(x + 1, y) and filled(x, y + 1)):
                px[x, y] = CHECK_DK
            else:
                px[x, y] = CHECK

    # 1px dark outline around the mark
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    opx = out.load()
    for y in range(h):
        for x in range(w):
            if mask[y][x]:
                continue
            if filled(x - 1, y) or filled(x + 1, y) or filled(x, y - 1) or filled(x, y + 1):
                opx[x, y] = CHECK_OUT
    return Image.alpha_composite(out, im)


def preview(font_path):
    scale = 3
    canvas = Image.new("RGBA", (640, 420), (20, 16, 24, 255))
    d = ImageDraw.Draw(canvas)

    p = plate().resize((W * scale, H * scale), Image.NEAREST)
    canvas.alpha_composite(p, (40, 40))
    chk = check_icon().resize((20 * scale, 16 * scale), Image.NEAREST)
    canvas.alpha_composite(chk, (40 + (W * 3 - 20 * 3) // 2, 40 + (H * 3 - 16 * 3) // 2))
    d.text((40, 300), "confirm button 108x72", font=ImageFont.truetype(font_path, 18),
           fill=(180, 180, 190, 255))
    canvas.save(os.path.join(PREVIEW_DIR, "choice_art_preview.png"))


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    os.makedirs(PREVIEW_DIR, exist_ok=True)

    plate(False).save(os.path.join(OUT_DIR, "btn_confirm.png"))
    plate(True).save(os.path.join(OUT_DIR, "btn_confirm_pressed.png"))
    check_icon().save(os.path.join(OUT_DIR, "icon_check.png"))

    preview(os.path.join(ROOT, "Assets", "Game", "Art", "Fonts", "SimHei.ttf"))
    print("wrote", OUT_DIR)


if __name__ == "__main__":
    main()
