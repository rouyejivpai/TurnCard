"""Enemy card UI kit: intent bubble, HP bar, 3 missing intent icons.

Sizes follow Docs/21 / the current EnemyCard prefab:
    enemy_intent.png      29x15  -> shown 116x60  (x4)
    enemy_hp_base.png     50x8   -> shown 150x24  (x3, matches current prefab)
    enemy_hp_fill.png     46x6   -> shown 138x18  (x3)
    intent_stun.png       35x35  -> shown 40x40
    intent_flip_self.png  35x35
    intent_apply_buff.png 35x35

The enemy portrait art (96x128) already has its own card background/border,
so there is no separate enemy card frame asset.

Run:
    python Tools/ArtPipeline/ui/gen_enemy_card_art.py
"""
from PIL import Image, ImageDraw
import os

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
ART_DIR = os.path.join(ROOT, "Assets", "Game", "Art", "UI", "Enemy")
ICON_DIR = os.path.join(ROOT, "Assets", "Game", "Resources", "Art", "UI", "enemy")
PREVIEW_DIR = os.path.join(ROOT, "obj", "ui_preview")

# ----------------------------------------------------------------- palette
INK = (28, 17, 14, 255)
INK_SOFT = (56, 32, 26, 255)
DARK_RED = (92, 30, 30, 255)
RED = (142, 48, 42, 255)
RED_HI = (196, 78, 58, 255)
RED_DK = (62, 20, 22, 255)
BRONZE = (196, 132, 58, 255)
BRONZE_HI = (248, 190, 92, 255)
BRONZE_DK = (122, 72, 28, 255)
CREAM = (255, 240, 205, 255)
GOLD = (245, 196, 72, 255)
GOLD_DK = (150, 96, 26, 255)

# ----------------------------------------------------------------- helpers
def save(im, folder, name):
    os.makedirs(folder, exist_ok=True)
    im.save(os.path.join(folder, name))
    return im


def transparent(w, h):
    return Image.new("RGBA", (w, h), (0, 0, 0, 0))


def px(im, x, y, color):
    if 0 <= x < im.width and 0 <= y < im.height:
        im.putpixel((x, y), color)


# ----------------------------------------------------------------- frame
# ----------------------------------------------------------------- intent bubble
def make_intent():
    w, h = 29, 15
    im = transparent(w, h)
    d = ImageDraw.Draw(im)
    d.rectangle((0, 0, w - 1, h - 2), fill=RED_DK, outline=INK)
    d.line((1, 1, w - 2, 1), fill=(120, 48, 42, 255))
    d.line((1, h - 2, w - 2, h - 2), fill=(24, 12, 12, 255))
    # rivets
    for x in (2, w - 3):
        px(im, x, 2, BRONZE)
    # bottom tail (points down into the card)
    d.polygon((12, h - 2, 16, h - 2, 14, h - 1), fill=RED_DK, outline=INK)
    return im


# ----------------------------------------------------------------- hp bar
def make_hp_base():
    w, h = 50, 8
    im = transparent(w, h)
    d = ImageDraw.Draw(im)
    d.rectangle((0, 0, w - 1, h - 1), fill=RED_DK, outline=INK)
    d.line((1, 1, w - 2, 1), fill=(104, 34, 36, 255))
    d.line((1, h - 2, w - 2, h - 2), fill=(36, 12, 14, 255))
    # bronze end caps
    for y in range(1, h - 1):
        px(im, 1, y, BRONZE_DK)
        px(im, w - 2, y, BRONZE_DK)
    return im


def make_hp_fill():
    w, h = 46, 6
    im = transparent(w, h)
    d = ImageDraw.Draw(im)
    d.rectangle((0, 0, w - 1, h - 1), fill=RED)
    d.line((0, 0, w - 1, 0), fill=RED_HI)
    d.line((0, h - 1, w - 1, h - 1), fill=(128, 30, 30, 255))
    # 1px inner highlight band
    d.line((1, 1, w - 2, 1), fill=(236, 112, 86, 255))
    return im


# ----------------------------------------------------------------- icons
def icon_canvas():
    return transparent(35, 35)


def outline_poly(d, points, fill):
    d.polygon(points, fill=INK)
    # inset by 1 px roughly: draw the same polygon with a smaller fill
    xs = [p[0] for p in points]
    ys = [p[1] for p in points]
    cx = sum(xs) / len(xs)
    cy = sum(ys) / len(ys)
    inner = [(int(round(cx + (x - cx) * 0.66)), int(round(cy + (y - cy) * 0.66)))
             for x, y in points]
    d.polygon(inner, fill=fill)


def make_stun():
    im = icon_canvas()
    d = ImageDraw.Draw(im)
    # three dizzy stars orbiting a small center
    for cx, cy, r in ((17, 17, 6), (7, 9, 4), (27, 8, 4), (26, 27, 3), (8, 27, 3)):
        pts = []
        for i in range(10):
            angle = -3.14159 / 2 + i * 3.14159 / 5
            rad = r if i % 2 == 0 else max(1, r // 2)
            pts.append((cx + int(round(rad * __import__("math").cos(angle))),
                        cy + int(round(rad * __import__("math").sin(angle)))))
        d.polygon(pts, fill=INK)
        inner = [(int(round(cx + (x - cx) * 0.62)), int(round(cy + (y - cy) * 0.62)))
                 for x, y in pts]
        d.polygon(inner, fill=GOLD)
    return im


def make_flip():
    im = icon_canvas()
    d = ImageDraw.Draw(im)
    # card silhouette
    d.rectangle((11, 8, 24, 27), fill=INK)
    d.rectangle((12, 9, 23, 26), fill=(86, 156, 190, 255))
    d.line((14, 12, 21, 12), fill=(190, 240, 255, 255))
    # circular arrows (two arcs with arrow heads)
    d.arc((3, 5, 32, 30), 120, 330, fill=INK, width=4)
    d.arc((3, 5, 32, 30), 120, 330, fill=(120, 220, 240, 255), width=2)
    d.polygon((25, 3, 33, 6, 27, 11), fill=INK)
    d.polygon((26, 5, 31, 7, 27, 9), fill=(120, 220, 240, 255))
    # second arrow head at the other end
    d.polygon((9, 32, 2, 29, 8, 24), fill=INK)
    d.polygon((8, 30, 4, 28, 8, 26), fill=(120, 220, 240, 255))
    return im


def make_apply_buff():
    im = icon_canvas()
    d = ImageDraw.Draw(im)
    # upward arrow with a plus, green
    d.polygon((17, 3, 27, 15, 21, 15, 21, 30, 13, 30, 13, 15, 7, 15), fill=INK)
    d.polygon((17, 6, 24, 15, 19, 15, 19, 28, 15, 28, 15, 15, 10, 15),
              fill=(110, 216, 120, 255))
    # plus at the top-left
    d.rectangle((3, 4, 11, 8), fill=INK)
    d.rectangle((5, 2, 9, 10), fill=INK)
    d.rectangle((4, 4, 10, 8), fill=(190, 250, 170, 255))
    d.rectangle((6, 3, 8, 9), fill=(190, 250, 170, 255))
    # sparkles
    for x, y in ((29, 8), (30, 13), (5, 16)):
        px(im, x, y, CREAM)
        px(im, x + 1, y, CREAM)
        px(im, x, y + 1, CREAM)
    return im


# ----------------------------------------------------------------- preview
def contact_sheet():
    items = [
        ("intent x4", make_intent().resize((116, 60), Image.NEAREST)),
        ("hp x3", make_hp_base().resize((150, 24), Image.NEAREST)),
        ("fill x3", make_hp_fill().resize((138, 18), Image.NEAREST)),
        ("stun", make_stun().resize((140, 140), Image.NEAREST)),
        ("flip", make_flip().resize((140, 140), Image.NEAREST)),
        ("apply", make_apply_buff().resize((140, 140), Image.NEAREST)),
    ]
    pad = 14
    w = sum(im.width for _, im in items) + pad * (len(items) + 1)
    h = max(im.height for _, im in items) + pad * 2
    sheet = Image.new("RGBA", (w, h), (28, 22, 20, 255))
    x = pad
    for _, im in items:
        sheet.alpha_composite(im, (x, pad + (h - pad * 2 - im.height) // 2))
        x += im.width + pad
    os.makedirs(PREVIEW_DIR, exist_ok=True)
    sheet.save(os.path.join(PREVIEW_DIR, "enemy_card_art.png"))


def main():
    intent = make_intent()
    base = make_hp_base()
    fill = make_hp_fill()

    save(intent, ART_DIR, "enemy_intent.png")
    save(base, ART_DIR, "enemy_hp_base.png")
    save(fill, ART_DIR, "enemy_hp_fill.png")

    save(make_stun(), ICON_DIR, "intent_stun.png")
    save(make_flip(), ICON_DIR, "intent_flip_self.png")
    save(make_apply_buff(), ICON_DIR, "intent_apply_buff.png")

    contact_sheet()
    print("enemy card art written")


if __name__ == "__main__":
    main()
