"""Route option art: pixel playbill cards + ink silhouettes.

Design pixels are authored at 2x-down scale and upscaled 2x with NEAREST,
so every design pixel becomes a crisp 2x2 block in the UI.

Outputs (Resources/Art/UI/Route):
    route_playbill.png   140x165 -> 280x330
    route_seal.png        16x16  -> 32x32   (white wax seal, tinted by accent)
    sil_normal.png        64x64  -> 128x128 (goblin)
    sil_elite.png         64x64  -> 128x128 (horned brute)
    sil_boss.png          64x64  -> 128x128 (crowned figure)
    sil_rest.png          64x64  -> 128x128 (campfire)
    sil_shop.png          64x64  -> 128x128 (merchant)

Run:
    python Tools/ArtPipeline/ui/gen_route_options.py
"""
from PIL import Image, ImageDraw
import os

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
OUT_DIR = os.path.join(ROOT, "Assets", "Game", "Resources", "Art", "UI", "Route")
PREVIEW_DIR = os.path.join(ROOT, "obj", "ui_preview")

SCALE = 2
BG_W, BG_H = 140, 165
SIL = 64

# ----------------------------------------------------------------- palette
PAPER = (233, 211, 160, 255)
PAPER_LIGHT = (246, 230, 190, 255)
PAPER_DARK = (205, 176, 124, 255)
PAPER_LINE = (218, 193, 143, 255)

INK = (43, 30, 22, 255)
INK_SOFT = (74, 52, 36, 255)
MAROON = (94, 30, 26, 255)
MAROON_DARK = (64, 19, 18, 255)
RED_LIGHT = (140, 53, 44, 255)
GOLD = (196, 150, 58, 255)
GOLD_HI = (251, 181, 83, 255)
GOLD_DK = (138, 90, 30, 255)
CREAM = (254, 242, 209, 255)
SEAL_SHADOW = (120, 36, 32, 255)

BAYER4 = (
    (0, 8, 2, 10),
    (12, 4, 14, 6),
    (3, 11, 1, 9),
    (15, 7, 13, 5),
)


def scaled(im):
    return im.resize((im.width * SCALE, im.height * SCALE), Image.NEAREST)


def save(im, name):
    os.makedirs(OUT_DIR, exist_ok=True)
    im.save(os.path.join(OUT_DIR, name))
    return im


# ----------------------------------------------------------------- playbill
CARD_EDGE = (58, 38, 26, 255)
CARD_EDGE_HI = (96, 64, 40, 255)
CARD_EDGE_DK = (30, 19, 13, 255)
PAGE_HI = (247, 226, 177, 255)
PAGE_DK = (176, 146, 96, 255)
FRAME_SHADOW = (150, 120, 76, 255)


def draw_playbill():
    # 背景透明：右侧/下侧留 3px 给「卡纸厚度 + 投影」，看起来像一张厚剧本卡
    im = Image.new("RGBA", (BG_W, BG_H), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)

    page_r, page_b = BG_W - 4, BG_H - 4          # 136, 161
    back_r, back_b = BG_W - 1, BG_H - 1          # 139, 164

    # --- 背后卡纸：先垫一层暗色厚卡，右/下露出 3px
    d.rectangle((3, 3, back_r, back_b), fill=CARD_EDGE)
    d.rectangle((3, 3, back_r, back_b), outline=CARD_EDGE_DK)
    # 纸边压在卡纸上的受光缝
    d.line((page_r + 1, 4, page_r + 1, back_b - 1), fill=CARD_EDGE_HI)
    d.line((4, page_b + 1, back_r - 1, page_b + 1), fill=CARD_EDGE_HI)

    # --- 纸面
    d.rectangle((0, 0, page_r, page_b), fill=PAPER)

    # 外缘斜角：上/左受光，下/右背光
    d.line((0, 0, page_r, 0), fill=PAGE_HI)
    d.line((0, 0, 0, page_b), fill=PAGE_HI)
    d.line((0, page_b, page_r, page_b), fill=PAGE_DK)
    d.line((page_r, 0, page_r, page_b), fill=PAGE_DK)

    # ink -> gold -> paper（金色线也做受光/背光）
    d.rectangle((1, 1, page_r - 1, page_b - 1), outline=INK)
    d.line((2, 2, page_r - 2, 2), fill=GOLD_HI)
    d.line((2, 2, 2, page_b - 2), fill=GOLD_HI)
    d.line((2, page_b - 2, page_r - 2, page_b - 2), fill=GOLD_DK)
    d.line((page_r - 2, 2, page_r - 2, page_b - 2), fill=GOLD_DK)

    # 纸面靠近边框的一圈暗边，避免纸和框黏在一起
    d.rectangle((3, 3, page_r - 3, page_b - 3), outline=(214, 186, 134, 255))

    # ruled script paper
    for y in range(38, page_b - 2, 5):
        d.line((4, y, page_r - 4, y), fill=PAPER_LINE)

    # corner studs
    for x, y in ((2, 2), (page_r - 2, 2), (2, page_b - 2), (page_r - 2, page_b - 2)):
        d.rectangle((x, y, x + 1, y + 1), fill=GOLD_HI)

    # --- red header band（顶部亮、底部暗，下面再压一道纸面阴影）
    d.rectangle((3, 3, page_r - 3, 33), fill=MAROON)
    d.line((3, 3, page_r - 3, 3), fill=MAROON_DARK)
    d.line((3, 4, page_r - 3, 4), fill=RED_LIGHT)
    d.line((3, 33, page_r - 3, 33), fill=MAROON_DARK)
    d.line((3, 34, page_r - 3, 34), fill=GOLD_DK)
    d.line((3, 35, page_r - 3, 35), fill=GOLD)
    d.line((4, 36, page_r - 4, 36), fill=FRAME_SHADOW)

    # header ornaments: small gold diamonds + hairline
    for cx in (8, page_r - 8):
        d.polygon((cx - 2, 18, cx, 16, cx + 2, 18, cx, 20), fill=GOLD)
    d.line((4, 29, 16, 29), fill=GOLD_DK)
    d.line((page_r - 17, 29, page_r - 5, 29), fill=GOLD_DK)

    # --- illustration window（内凹：外圈投影 + 内侧上/左暗、下/右亮）
    fx0, fy0, fx1, fy1 = 10, 40, page_r - 10, 128
    d.rectangle((fx0 + 1, fy0 + 1, fx1 + 1, fy1 + 1), fill=(196, 166, 116, 255))
    d.rectangle((fx0, fy0, fx1, fy1), fill=PAPER_DARK)
    d.rectangle((fx0, fy0, fx1, fy1), outline=INK)
    d.rectangle((fx0 + 1, fy0 + 1, fx1 - 1, fy1 - 1), outline=GOLD_DK)
    d.line((fx0 + 2, fy0 + 2, fx1 - 2, fy0 + 2), fill=(120, 90, 54, 255))
    d.line((fx0 + 2, fy0 + 2, fx0 + 2, fy1 - 2), fill=(120, 90, 54, 255))
    d.line((fx0 + 2, fy1 - 2, fx1 - 2, fy1 - 2), fill=GOLD_HI)
    d.line((fx1 - 2, fy0 + 2, fx1 - 2, fy1 - 2), fill=GOLD_HI)
    d.rectangle((fx0 + 3, fy0 + 3, fx1 - 3, fy1 - 3), outline=INK)

    # inner stage floor
    d.rectangle((fx0 + 4, fy1 - 8, fx1 - 4, fy1 - 4), fill=(188, 158, 108, 255))
    d.line((fx0 + 4, fy1 - 8, fx1 - 4, fy1 - 8), fill=(168, 138, 92, 255))

    # spotlight: dithered radial glow behind the silhouette
    cx, cy = (fx0 + fx1) // 2, 84
    for y in range(fy0 + 3, fy1 - 3):
        for x in range(fx0 + 3, fx1 - 3):
            dx = (x - cx) / 46.0
            dy = (y - cy) / 52.0
            dist = dx * dx + dy * dy
            if dist >= 1.0:
                continue
            t = 1.0 - dist
            threshold = BAYER4[y % 4][x % 4] / 16.0
            if threshold < t * 0.85:
                im.putpixel((x, y), PAPER_LIGHT)
            elif threshold < t * 0.94:
                im.putpixel((x, y), (238, 219, 172, 255))

    # re-frame the window after the glow
    d.rectangle((fx0, fy0, fx1, fy1), outline=INK)
    d.rectangle((fx0 + 1, fy0 + 1, fx1 - 1, fy1 - 1), outline=GOLD_DK)
    d.rectangle((fx0 + 2, fy0 + 2, fx1 - 2, fy1 - 2), outline=INK)

    # window corner nails
    for x, y in ((fx0 + 1, fy0 + 1), (fx1 - 1, fy0 + 1),
                 (fx0 + 1, fy1 - 1), (fx1 - 1, fy1 - 1)):
        im.putpixel((x, y), GOLD_HI)

    # --- footer（画框下的投影，再压一条金色细线）
    d.line((8, 129, page_r - 8, 129), fill=FRAME_SHADOW)
    d.line((8, 133, page_r - 8, 133), fill=GOLD_DK)
    d.line((8, 134, page_r - 8, 134), fill=GOLD)
    d.line((8, 135, page_r - 8, 135), fill=GOLD_DK)

    # 蜡封不烘焙阴影：运行时蜡封是独立的 Image，底色阴影会变成一个黑洞，
    # 厚度感已经由卡纸层 / 斜角 / 画框内阴影提供。

    # two ink flecks in the footer (script stains)
    im.putpixel((104, 151), INK_SOFT)
    im.putpixel((108, 154), INK_SOFT)
    im.putpixel((101, 156), INK_SOFT)

    return im


def draw_seal():
    im = Image.new("RGBA", (16, 16), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    # wax blob, kept white so Image.color tints it per node type
    d.ellipse((1, 1, 14, 14), fill=(255, 255, 255, 255))
    d.ellipse((1, 1, 14, 14), outline=(190, 190, 190, 255))
    # scalloped edge
    for x, y in ((2, 0), (7, 0), (11, 1), (15, 5), (15, 10),
                 (13, 14), (8, 15), (3, 14), (0, 10), (0, 5)):
        im.putpixel((x, y), (255, 255, 255, 255))
    # embossed star (transparent = paper shows through)
    d.polygon((8, 4, 9, 7, 12, 7, 10, 9, 11, 12, 8, 10,
               5, 12, 6, 9, 4, 7, 7, 7), fill=(0, 0, 0, 0))
    # inner shadow line
    d.arc((2, 2, 13, 13), 200, 330, fill=(170, 170, 170, 255))
    return im


# ----------------------------------------------------------------- silhouettes
def _rim(im):
    """Warm top edge / dark bottom edge, so the ink silhouette reads on paper."""
    src = im.copy()
    px = src.load()
    w, h = src.size
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            if a == 0:
                continue
            above = px[x, y - 1][3] if y > 0 else 0
            below = px[x, y + 1][3] if y < h - 1 else 0
            left = px[x - 1, y][3] if x > 0 else 0
            right = px[x + 1, y][3] if x < w - 1 else 0
            if above == 0 or left == 0:
                im.putpixel((x, y), (132, 92, 40, 255))
            elif below == 0 or right == 0:
                im.putpixel((x, y), (24, 16, 12, 255))
    return im


def _shadow(d, x0, x1, y):
    d.ellipse((x0, y, x1, y + 5), fill=(43, 30, 22, 60))


def sil_goblin():
    im = Image.new("RGBA", (SIL, SIL), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    _shadow(d, 10, 54, 56)

    # staff
    d.line((14, 58, 47, 10), fill=INK, width=2)
    # flame on the staff
    d.polygon((45, 12, 41, 18, 44, 17, 43, 22, 48, 17, 47, 20, 51, 15), fill=INK)

    # legs / feet
    d.rectangle((25, 48, 30, 59), fill=INK)
    d.rectangle((34, 48, 39, 59), fill=INK)
    d.rectangle((23, 57, 31, 60), fill=INK)
    d.rectangle((33, 57, 41, 60), fill=INK)

    # hunched body
    d.polygon((24, 31, 40, 31, 45, 47, 39, 55, 25, 55, 19, 47), fill=INK)

    # arms
    d.line((23, 35, 14, 44), fill=INK, width=3)
    d.line((41, 34, 47, 42), fill=INK, width=3)

    # head + big ears
    d.ellipse((23, 13, 41, 32), fill=INK)
    d.polygon((24, 19, 11, 24, 23, 29), fill=INK)
    d.polygon((40, 19, 53, 24, 41, 29), fill=INK)
    # nose
    d.polygon((30, 24, 34, 24, 36, 29, 33, 31, 29, 29), fill=INK)
    # hood point
    d.polygon((32, 3, 41, 14, 23, 14), fill=INK)
    return _rim(im)


def sil_elite():
    im = Image.new("RGBA", (SIL, SIL), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    _shadow(d, 8, 56, 56)

    # legs
    d.rectangle((20, 46, 29, 59), fill=INK)
    d.rectangle((35, 46, 44, 59), fill=INK)
    d.rectangle((17, 57, 31, 61), fill=INK)
    d.rectangle((33, 57, 47, 61), fill=INK)

    # torso + shoulders
    d.polygon((18, 28, 46, 28, 51, 43, 44, 51, 20, 51, 13, 43), fill=INK)
    d.ellipse((10, 26, 25, 41), fill=INK)
    d.ellipse((39, 26, 54, 41), fill=INK)

    # arms
    d.line((14, 33, 7, 47), fill=INK, width=4)
    d.line((50, 33, 57, 47), fill=INK, width=4)

    # head + horns
    d.ellipse((26, 14, 39, 30), fill=INK)
    d.polygon((27, 18, 19, 6, 24, 4, 31, 15), fill=INK)
    d.polygon((38, 18, 46, 6, 41, 4, 34, 15), fill=INK)

    # axe
    d.line((54, 44, 60, 18), fill=INK, width=2)
    d.polygon((52, 19, 61, 14, 63, 22, 55, 26), fill=INK)
    return _rim(im)


def sil_boss():
    im = Image.new("RGBA", (SIL, SIL), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    _shadow(d, 6, 58, 56)

    # cape / body
    d.polygon((16, 32, 48, 32, 55, 61, 9, 61), fill=INK)
    # shoulders
    d.ellipse((13, 30, 30, 43), fill=INK)
    d.ellipse((34, 30, 51, 43), fill=INK)

    # head
    d.ellipse((27, 17, 37, 30), fill=INK)

    # crown
    d.polygon((23, 18, 23, 8, 27, 13, 32, 5,
               37, 13, 41, 8, 41, 18), fill=INK)

    # sword
    d.line((50, 44, 59, 8), fill=INK, width=2)
    d.line((51, 30, 60, 33), fill=INK, width=2)
    d.polygon((59, 6, 62, 10, 58, 12), fill=INK)

    # arm holding sword
    d.line((44, 34, 51, 40), fill=INK, width=3)
    return _rim(im)


def sil_rest():
    im = Image.new("RGBA", (SIL, SIL), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    _shadow(d, 8, 56, 56)

    # crossed logs
    d.line((14, 54, 50, 46), fill=INK, width=5)
    d.line((14, 46, 50, 54), fill=INK, width=5)
    d.ellipse((11, 43, 21, 49), fill=INK)
    d.ellipse((43, 51, 53, 57), fill=INK)

    # flame (outer ink, inner paper cutout)
    d.polygon((32, 10, 25, 24, 29, 23, 23, 36, 29, 33,
               27, 43, 37, 43, 35, 33, 41, 36, 35, 23,
               39, 24), fill=INK)
    d.polygon((32, 20, 29, 29, 32, 27, 30, 35,
               34, 35, 33, 28, 35, 29), fill=(0, 0, 0, 0))

    # embers
    for x, y in ((20, 32), (44, 28), (46, 38), (17, 38)):
        im.putpixel((x, y), INK)
    return _rim(im)


def sil_shop():
    im = Image.new("RGBA", (SIL, SIL), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    _shadow(d, 8, 56, 56)

    # body / coat
    d.polygon((22, 33, 42, 33, 47, 58, 17, 58), fill=INK)

    # head
    d.ellipse((27, 22, 37, 34), fill=INK)

    # wide merchant hat
    d.ellipse((14, 20, 50, 27), fill=INK)
    d.polygon((25, 21, 27, 12, 37, 12, 39, 21), fill=INK)

    # arms
    d.line((22, 38, 14, 48), fill=INK, width=3)
    d.line((42, 38, 48, 47), fill=INK, width=3)

    # coin purse
    d.ellipse((45, 42, 56, 53), fill=INK)
    d.line((48, 42, 53, 42), fill=INK, width=2)
    d.polygon((49, 38, 51, 42, 47, 42), fill=INK)

    # coins
    for x, y in ((12, 55), (16, 57), (53, 56), (57, 54)):
        d.ellipse((x, y, x + 3, y + 2), fill=INK)
    return _rim(im)


def make_contact_sheet(images):
    os.makedirs(PREVIEW_DIR, exist_ok=True)
    pad = 12
    w = sum(im.width for im in images) + pad * (len(images) + 1)
    h = max(im.height for im in images) + pad * 2
    sheet = Image.new("RGBA", (w, h), (40, 32, 28, 255))
    x = pad
    for im in images:
        sheet.alpha_composite(im, (x, pad))
        x += im.width + pad
    sheet.save(os.path.join(PREVIEW_DIR, "route_options.png"))
    return sheet


def main():
    playbill = scaled(draw_playbill())
    seal = scaled(draw_seal())
    sils = {
        "sil_normal": scaled(sil_goblin()),
        "sil_elite": scaled(sil_elite()),
        "sil_boss": scaled(sil_boss()),
        "sil_rest": scaled(sil_rest()),
        "sil_shop": scaled(sil_shop()),
    }

    save(playbill, "route_playbill.png")
    save(seal, "route_seal.png")
    for name, im in sils.items():
        save(im, name + ".png")

    # preview: playbill with each silhouette composited into its window
    previews = []
    for name, sil in sils.items():
        card = playbill.copy()
        card.alpha_composite(sil, (76, 104))
        previews.append(card)
    make_contact_sheet(previews)
    print("route option art written to", OUT_DIR)


if __name__ == "__main__":
    main()
