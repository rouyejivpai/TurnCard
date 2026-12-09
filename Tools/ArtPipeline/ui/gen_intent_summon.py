"""召唤意图图标：35×35，和 intent_stun / intent_flip_self / intent_apply_buff 同一规格。

风格沿用 `gen_enemy_card_art.py`：平涂剪影 + 1px 深色描边（INK），
一个主色 + 一个高光色，透明背景。内容为「魔法阵里伸出的爪」——
底部一圈召唤阵，中间一只爪子破阵而出。

输出：Resources/Art/UI/enemy/intent_summon.png（35×35，Point 过滤）
预览：obj/ui_preview/intent_summon.png

用法：
    python Tools/ArtPipeline/ui/gen_intent_summon.py
"""
import os
import random
import shutil

from PIL import Image, ImageDraw

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
ICON_DIR = os.path.join(ROOT, "Assets", "Game", "Resources", "Art", "UI", "enemy")
PREVIEW_DIR = os.path.join(ROOT, "obj", "ui_preview")
TEMPLATE_META = os.path.join(ICON_DIR, "intent_stun.png.meta")

SIZE = 35

INK = (28, 17, 14, 255)
PURPLE = (150, 104, 208, 255)
PURPLE_HI = (206, 176, 244, 255)
PURPLE_DK = (84, 50, 130, 255)
CREAM = (255, 240, 205, 255)


def transparent(w, h):
    return Image.new("RGBA", (w, h), (0, 0, 0, 0))


def px(im, x, y, color):
    if 0 <= x < im.width and 0 <= y < im.height:
        im.putpixel((x, y), color)


def outline_poly(d, points, fill):
    """先用深色画整块，再缩 66% 填主色 —— 和敌人卡那套图标同一手法。"""
    d.polygon(points, fill=INK)
    xs = [p[0] for p in points]
    ys = [p[1] for p in points]
    cx = sum(xs) / len(xs)
    cy = sum(ys) / len(ys)
    inner = [(int(round(cx + (x - cx) * 0.66)), int(round(cy + (y - cy) * 0.66)))
             for x, y in points]
    d.polygon(inner, fill=fill)


def draw_arch(d, l, t, r, b, fill, inset=0):
    """门形：上半圆 + 下半方，底边不缩进（门立在地上）。"""
    l2, t2, r2 = l + inset, t + inset, r - inset
    w = r2 - l2
    d.ellipse((l2, t2, r2, t2 + w), fill=fill)
    d.rectangle((l2, t2 + w // 2, r2, b), fill=fill)


def make_summon():
    """召唤门：立在地上的一扇拱门，门里是亮的紫光，门口溅出火星。"""
    im = transparent(SIZE, SIZE)
    d = ImageDraw.Draw(im)

    # ---- 门：外深色 -> 紫环 -> 深紫 -> 亮芯（由外向内四层）
    draw_arch(d, 7, 3, 28, 32, INK)
    draw_arch(d, 8, 4, 27, 32, PURPLE, 0)
    draw_arch(d, 10, 6, 25, 32, PURPLE_DK, 0)
    draw_arch(d, 12, 8, 23, 32, (116, 74, 170, 255), 0)
    draw_arch(d, 14, 11, 21, 32, PURPLE_HI, 0)

    # ---- 门框受光：左上打亮
    d.arc((8, 4, 27, 23), 160, 260, fill=PURPLE_HI, width=1)
    d.arc((8, 4, 27, 23), 340, 40, fill=INK, width=1)

    # ---- 地面：一道压暗的横线，让门「立」在地上
    d.line((6, 33, 29, 33), fill=INK)

    # ---- 门口溅起的火星
    for x, y in ((12, 1), (18, 0), (23, 2)):
        px(im, x, y, CREAM)
        px(im, x + 1, y, PURPLE_HI)

    return im


def preview():
    os.makedirs(PREVIEW_DIR, exist_ok=True)
    names = ["intent_attack", "intent_defend", "intent_apply_buff", "intent_stun",
             "intent_flip_self"]
    scale = 6
    pad = 12
    cell = SIZE * scale
    icons = [make_summon()]
    for n in names:
        path = os.path.join(ICON_DIR, n + ".png")
        if os.path.exists(path):
            icons.append(Image.open(path).convert("RGBA"))
    canvas = Image.new("RGBA", (len(icons) * (cell + pad) + pad, cell + 2 * pad), (28, 22, 20, 255))
    x = pad
    for icon in icons:
        big = icon.resize((icon.width * scale, icon.height * scale), Image.NEAREST)
        canvas.alpha_composite(big, (x, pad + (cell - big.height) // 2))
        x += cell + pad
    out = os.path.join(PREVIEW_DIR, "intent_summon.png")
    canvas.save(out)
    return out


def write_meta(png_path):
    """复用 intent_stun 的导入设置（Sprite / Point / 不压缩），只换 guid。"""
    meta_path = png_path + ".meta"
    guid = None
    if os.path.exists(meta_path):
        for line in open(meta_path, encoding="utf-8"):
            if line.startswith("guid: "):
                guid = line[6:].strip()
                break
    if not guid:
        guid = "%032x" % random.getrandbits(128)

    text = open(TEMPLATE_META, encoding="utf-8").read()
    old_guid = None
    for line in text.splitlines():
        if line.startswith("guid: "):
            old_guid = line[6:].strip()
            break
    if old_guid:
        text = text.replace("guid: " + old_guid, "guid: " + guid)
    with open(meta_path, "w", encoding="utf-8") as handle:
        handle.write(text)


def main():
    os.makedirs(ICON_DIR, exist_ok=True)
    icon = make_summon()
    png_path = os.path.join(ICON_DIR, "intent_summon.png")
    icon.save(png_path)
    write_meta(png_path)

    print("wrote", png_path)
    print("preview", preview())


if __name__ == "__main__":
    main()
