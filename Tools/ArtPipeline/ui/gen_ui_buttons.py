"""Generate the pixel-art exit (退出) button + X mark for TurnCard.

The frame is a compact riff on the project's main-menu button
(`Assets/Game/Art/UI/menu/menu_btn.png`): olive rim -> dark keyline ->
gold line with a lit top edge -> maroon face. So the top-left exit control
on the card-list window reads as one of the game's own buttons instead of
the flat blue-grey box it replaces.

Two hand-made touches: tiny corner nails on the gold line, and a pressed
plate with the bevel pushed in (wired through Button SpriteState).

Authored at "design pixels", shown at 3x in the UI
(sprite PPU 33.3333 => 1 art px = 3 canvas units at the 1920x1080 reference):

    btn_exit.png          58x18 art -> 174x54 UI, 9-slice border 3
    btn_exit_pressed.png  same, bevel pushed in
    icon_exit_x.png       10x10 art -> 30x30 UI (9x9 X + 1px drop shadow)
"""
from PIL import Image, ImageDraw, ImageFont
import os

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
ART_DIR = os.path.join(ROOT, "Assets", "Game", "Art", "UI", "buttons")
PREVIEW_DIR = os.path.join(ROOT, "obj", "ui_preview")

# ----------------------------------------------------------------- palette
OLIVE = (94, 64, 18, 255)        # 5e4012  outer rim
DARKGOLD = (58, 38, 10, 255)     # 3a260a  keyline
GOLD = (196, 150, 58, 255)       # c4963a  gold line
GOLD_HI = (251, 181, 83, 255)    # fbb553  lit top edge
GOLD_LT = (214, 168, 74, 255)    # d6a84a  lit left edge
GOLD_DK = (138, 90, 30, 255)     # 8a5a1e  shaded bottom/right edge
BODY = (62, 30, 21, 255)         # 3e1e15  maroon face (same as menu_btn)
BODY_PRESSED = (50, 24, 17, 255)
SHADOW = (42, 22, 16, 255)       # 2a1610  recess under the top lip
LIGHT = (110, 60, 40, 255)       # 6e3c28  catch-light when pressed

CREAM = (254, 242, 209, 255)     # fef2d1  label + X
X_SHADOW = (42, 22, 16, 255)

WIDTH, HEIGHT = 58, 18
BORDER = 3


def plate(pressed=False):
    im = Image.new("RGBA", (WIDTH, HEIGHT), (0, 0, 0, 0))
    px = im.load()
    body = BODY_PRESSED if pressed else BODY
    for y in range(HEIGHT):
        for x in range(WIDTH):
            e = min(x, y, WIDTH - 1 - x, HEIGHT - 1 - y)
            if e == 0:
                c = OLIVE
            elif e == 1:
                c = DARKGOLD
            elif e == 2:
                if pressed:
                    if y == 2:
                        c = GOLD_DK
                    elif y == HEIGHT - 3:
                        c = GOLD_HI
                    else:
                        c = GOLD
                else:
                    if y == 2:
                        c = GOLD_HI
                    elif y == HEIGHT - 3:
                        c = GOLD_DK
                    elif x == 2:
                        c = GOLD_LT
                    elif x == WIDTH - 3:
                        c = GOLD_DK
                    else:
                        c = GOLD
            else:
                c = body
            px[x, y] = c

    # recess along the top inner lip (bottom when pressed)
    row = HEIGHT - 1 - BORDER if pressed else BORDER
    for x in range(BORDER, WIDTH - BORDER):
        px[x, row] = LIGHT if pressed else SHADOW

    # corner nails on the gold line
    for x, y in ((2, 2), (WIDTH - 3, 2), (2, HEIGHT - 3), (WIDTH - 3, HEIGHT - 3)):
        if pressed:
            px[x, y] = GOLD_DK if y == 2 else GOLD_LT
        else:
            px[x, y] = GOLD_HI if y == 2 else GOLD_DK
    return im


def x_mark(size=9, thick=2):
    """9x9 X with 2px strokes + 1px drop shadow on a 10x10 canvas."""
    im = Image.new("RGBA", (size + 1, size + 1), (0, 0, 0, 0))
    px = im.load()
    for dx, dy, color in ((1, 1, X_SHADOW), (0, 0, CREAM)):
        for y in range(size):
            for x in range(size):
                if (0 <= x - y < thick) or (0 <= size - 1 - x - y < thick):
                    px[x + dx, y + dy] = color
    return im


def preview(font_path):
    bw, bh = WIDTH * 3, HEIGHT * 3
    canvas = Image.new("RGBA", (1920, 200), (15, 17, 26, 255))
    canvas.alpha_composite(plate().resize((bw, bh), Image.NEAREST), (56, 28))
    icon = x_mark().resize((30, 30), Image.NEAREST)
    canvas.alpha_composite(icon, (56 + 42, 28 + (bh - 30) // 2))
    draw = ImageDraw.Draw(canvas)
    draw.text((56 + 42 + 30 + 15, 28 + bh // 2), "退出",
              font=ImageFont.truetype(font_path, 24), fill=CREAM, anchor="lm")
    draw.text((56 + bw + 26, 24), "卡牌图鉴",
              font=ImageFont.truetype(font_path, 42), fill=(255, 255, 255, 255), anchor="lt")
    draw.text((56 + bw + 28, 88), "共 38 张",
              font=ImageFont.truetype(font_path, 22), fill=(184, 191, 209, 255), anchor="lt")
    canvas.crop((0, 0, 1000, 190)).resize((2000, 380), Image.NEAREST).save(
        os.path.join(PREVIEW_DIR, "exit_preview_2x.png"))


def main():
    os.makedirs(ART_DIR, exist_ok=True)
    os.makedirs(PREVIEW_DIR, exist_ok=True)
    normal = plate(False)
    normal.save(os.path.join(ART_DIR, "btn_exit.png"))
    plate(True).save(os.path.join(ART_DIR, "btn_exit_pressed.png"))
    x_mark().save(os.path.join(ART_DIR, "icon_exit_x.png"))

    zoom = 8
    sheet = Image.new("RGBA", (WIDTH * zoom * 2 + 60, HEIGHT * zoom + 20), (15, 16, 25, 255))
    sheet.alpha_composite(normal.resize((WIDTH * zoom, HEIGHT * zoom), Image.NEAREST), (10, 10))
    sheet.alpha_composite(plate(True).resize((WIDTH * zoom, HEIGHT * zoom), Image.NEAREST),
                          (WIDTH * zoom + 40, 10))
    sheet.save(os.path.join(PREVIEW_DIR, "plate_8x.png"))

    preview(os.path.join(ROOT, "Assets", "Game", "Art", "Fonts", "SimHei.ttf"))
    print("wrote", ART_DIR)


if __name__ == "__main__":
    main()
