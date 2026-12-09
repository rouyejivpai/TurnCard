"""幕 / 场牌匾素材：左上角「第一幕 · 第 2 场」的底板与小菱形装饰。

和 HUD、主菜单按钮同一套色板（暗木面 + 双层金边 + 外圈深色）。
底板是**九宫格**用的：40×40，边 12，拉伸时四角与边线不会被拉变形。

输出（Resources/Art/UI/Act）：
    act_plaque.png    40×40  九宫格边 12（左/下/右/上）
    act_ornament.png  14×14  金色小菱形（左右各一颗）

用法：
    python Tools/ArtPipeline/ui/gen_act_badge.py
"""
import os

from PIL import Image, ImageDraw

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
OUT_DIR = os.path.join(ROOT, "Assets", "Game", "Resources", "Art", "UI", "Act")
PREVIEW_DIR = os.path.join(ROOT, "obj", "ui_preview")

SIZE = 40
BORDER = 12

# 取自 hud_plaque / menu_btn 的色板
OUTER = (38, 24, 14, 255)
GOLD_DK = (138, 90, 30, 255)
GOLD = (196, 150, 58, 255)
GOLD_HI = (226, 182, 92, 255)
FACE = (62, 30, 21, 255)
FACE_TOP = (78, 39, 27, 255)
FACE_BOTTOM = (48, 22, 16, 255)
INNER = (40, 16, 14, 255)
CREAM = (246, 231, 197, 255)


def draw_plaque():
    im = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    last = SIZE - 1

    # 面：上下略作明暗，拉伸时中间区域是纯色带，不会出现断面
    for y in range(SIZE):
        t = y / float(last)
        if t < 0.35:
            color = FACE_TOP
        elif t > 0.72:
            color = FACE_BOTTOM
        else:
            color = FACE
        d.line((0, y, last, y), fill=color)

    # 外圈深色 → 金边 → 内暗线
    d.rectangle((0, 0, last, last), outline=OUTER)
    d.rectangle((1, 1, last - 1, last - 1), outline=GOLD_DK)
    d.rectangle((2, 2, last - 2, last - 2), outline=GOLD)
    d.rectangle((3, 3, last - 3, last - 3), outline=INNER)

    # 金边受光：顶 / 左亮，底 / 右暗
    d.line((2, 2, last - 2, 2), fill=GOLD_HI)
    d.line((2, 2, 2, last - 2), fill=GOLD_HI)
    d.line((2, last - 2, last - 2, last - 2), fill=GOLD_DK)
    d.line((last - 2, 2, last - 2, last - 2), fill=GOLD_DK)

    # 内圈衬线，让面看起来是凹进去的
    d.line((4, 4, last - 4, 4), fill=(30, 12, 10, 255))
    d.line((4, 4, 4, last - 4), fill=(30, 12, 10, 255))
    d.line((4, last - 4, last - 4, last - 4), fill=(96, 58, 34, 255))
    d.line((last - 4, 4, last - 4, last - 4), fill=(96, 58, 34, 255))

    # 四角铆钉（落在九宫格的角块里，拉伸不会变形）
    studs = ((5, 5), (last - 7, 5), (5, last - 7), (last - 7, last - 7))
    for sx, sy in studs:
        d.rectangle((sx, sy, sx + 2, sy + 2), fill=GOLD_DK)
        d.rectangle((sx, sy, sx + 1, sy + 1), fill=GOLD_HI)
        d.point((sx + 2, sy + 2), fill=OUTER)

    return im


def draw_ornament():
    im = Image.new("RGBA", (14, 14), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)

    # 菱形：深色描边 + 金色面 + 左上高光
    d.polygon((7, 0, 13, 7, 7, 13, 1, 7), fill=OUTER)
    d.polygon((7, 1, 12, 7, 7, 12, 2, 7), fill=GOLD_DK)
    d.polygon((7, 2, 11, 7, 7, 11, 3, 7), fill=GOLD)
    d.polygon((7, 3, 9, 6, 7, 8, 5, 6), fill=GOLD_HI)
    im.putpixel((7, 7), CREAM)
    return im


def nine_slice(im, width, height, border=BORDER):
    """按九宫格规则拉到目标尺寸（中间与四边单向拉伸，四角不缩放）。"""
    b = border
    w, h = im.size
    out = Image.new("RGBA", (width, height), (0, 0, 0, 0))
    mid_w = max(1, width - b * 2)
    mid_h = max(1, height - b * 2)

    def piece(box):
        return im.crop(box)

    # 四角
    out.paste(piece((0, 0, b, b)), (0, 0))
    out.paste(piece((w - b, 0, w, b)), (width - b, 0))
    out.paste(piece((0, h - b, b, h)), (0, height - b))
    out.paste(piece((w - b, h - b, w, h)), (width - b, height - b))
    # 四边
    out.paste(piece((b, 0, w - b, b)).resize((mid_w, b), Image.NEAREST), (b, 0))
    out.paste(piece((b, h - b, w - b, h)).resize((mid_w, b), Image.NEAREST), (b, height - b))
    out.paste(piece((0, b, b, h - b)).resize((b, mid_h), Image.NEAREST), (0, b))
    out.paste(piece((w - b, b, w, h - b)).resize((b, mid_h), Image.NEAREST), (width - b, b))
    # 中心
    out.paste(piece((b, b, w - b, h - b)).resize((mid_w, mid_h), Image.NEAREST), (b, b))
    return out


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    os.makedirs(PREVIEW_DIR, exist_ok=True)

    plaque = draw_plaque()
    ornament = draw_ornament()
    plaque.save(os.path.join(OUT_DIR, "act_plaque.png"))
    ornament.save(os.path.join(OUT_DIR, "act_ornament.png"))

    # 预览：按实际尺寸 360×56 做真九宫格，左右各一颗菱形
    preview = Image.new("RGBA", (400, 96), (26, 22, 20, 255))
    badge = nine_slice(plaque, 360, 56)
    preview.alpha_composite(badge, (20, 20))
    preview.alpha_composite(ornament, (20 + 24 - 7, 20 + 28 - 7))
    preview.alpha_composite(ornament, (20 + 360 - 24 - 7, 20 + 28 - 7))
    preview.save(os.path.join(PREVIEW_DIR, "act_badge.png"))

    print("act badge art written to", OUT_DIR)
    print("preview -> obj/ui_preview/act_badge.png")


if __name__ == "__main__":
    main()
