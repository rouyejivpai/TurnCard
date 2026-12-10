"""初始卡组选择界面用到的像素小件（程序化占位，之后可换 GPT 图）。

产出（Assets/Game/Resources/Art/UI/Flow/）：
  bg_pick_curtain.png  418x235  闭合红幕背景（选择时幕布关着）
  deck_box_1.png       150x190  牌盒 A
  deck_box_2.png       150x190  牌盒 B（配色不同）
  btn_green.png        240x64   绿色凹凸按钮
  btn_green_hover.png  240x64   同上 + 金色描边（悬停态）

用法：python Tools/ArtPipeline/ui/gen_starter_pick.py
"""
import os

from PIL import Image, ImageDraw

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
OUT = os.path.join(ROOT, "Assets", "Game", "Resources", "Art", "UI", "Flow")
PREVIEW = os.path.join(ROOT, "obj", "ui_preview")

INK = (24, 14, 20)
CRIMSON_D = (78, 18, 30)
CRIMSON = (126, 30, 40)
CRIMSON_HI = (170, 52, 56)
GOLD_D = (120, 84, 22)
GOLD = (196, 148, 44)
GOLD_HI = (246, 210, 110)
WOOD_D = (66, 40, 26)
WOOD = (104, 66, 40)
WOOD_HI = (138, 92, 54)


def save(im, name, scale=3):
    os.makedirs(OUT, exist_ok=True)
    im.save(os.path.join(OUT, name + ".png"))
    os.makedirs(PREVIEW, exist_ok=True)
    big = im.resize((im.width * scale, im.height * scale), Image.NEAREST)
    big.save(os.path.join(PREVIEW, name + ".png"))
    print("saved", name, im.size)


def bg_curtain():
    """闭合的红幕：竖向褶皱 + 顶部金杆 + 底部沿。"""
    w, h = 418, 235
    im = Image.new("RGB", (w, h), CRIMSON_D)
    d = ImageDraw.Draw(im)

    for x in range(w):
        phase = (x // 5) % 4
        col = CRIMSON_HI if phase == 0 else (CRIMSON if phase == 1 else (CRIMSON_D if phase == 2 else (70, 16, 26)))
        d.line([(x, 10), (x, h - 18)], fill=col)

    # 顶部金杆
    d.rectangle((0, 0, w, 9), fill=GOLD_D)
    d.rectangle((0, 2, w, 6), fill=GOLD)
    for ring in range(8, w, 26):
        d.rectangle((ring, 7, ring + 4, 12), fill=GOLD_HI)

    # 底部舞台地面
    d.rectangle((0, h - 18, w, h), fill=WOOD_D)
    d.rectangle((0, h - 18, w, h - 16), fill=WOOD_HI)
    for x in range(0, w, 22):
        d.line([(x, h - 16), (x, h)], fill=(52, 32, 22))

    # 中央压暗（牌盒与文字在上面）
    for y in range(10, h - 18):
        t = abs(y - h * 0.55) / (h * 0.55)
        if t < 0.6:
            d.line([(int(w * 0.18), y), (int(w * 0.82), y)], fill=(58, 14, 24))
    return im


def deck_box(accent):
    """牌盒：木箱正面 + 卡背图案 + 金色包角。accent 决定卡背主色。"""
    w, h = 150, 190
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)

    # 盒体
    d.rectangle((4, 18, w - 5, h - 5), fill=WOOD_D)
    d.rectangle((6, 20, w - 7, h - 7), fill=WOOD)
    d.rectangle((6, 20, w - 7, 30), fill=WOOD_HI)

    # 露出的卡背
    d.rectangle((18, 8, w - 19, 64), fill=(40, 24, 34))
    d.rectangle((20, 10, w - 21, 62), fill=accent)
    d.rectangle((26, 14, w - 27, 58), outline=GOLD, width=2)
    # 卡背上的菱形
    cx, cy = w // 2, 36
    d.polygon([(cx, cy - 12), (cx + 10, cy), (cx, cy + 12), (cx - 10, cy)], fill=GOLD_HI)

    # 金色包角
    for x0, y0, x1, y1 in ((4, 18, 16, 30), (w - 17, 18, w - 5, 30),
                           (4, h - 17, 16, h - 5), (w - 17, h - 17, w - 5, h - 5)):
        d.rectangle((x0, y0, x1, y1), fill=GOLD)
        d.rectangle((x0 + 1, y0 + 1, x1 - 1, y1 - 1), fill=GOLD_HI)

    # 提手
    d.arc((w // 2 - 22, 112, w // 2 + 22, 150), 180, 360, fill=GOLD, width=3)

    # 木纹
    for y in range(70, h - 10, 14):
        d.line([(8, y), (w - 9, y)], fill=(88, 56, 34))
    return im


def green_button(hover):
    """绿色凹凸按钮；hover=True 时加金色描边。"""
    w, h = 240, 64
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)

    body = (52, 132, 68)
    hi = (92, 186, 104)
    lo = (30, 88, 46)

    d.rectangle((2, 2, w - 3, h - 3), fill=body)
    d.rectangle((2, 2, w - 3, 10), fill=hi)          # 上高光
    d.rectangle((2, h - 12, w - 3, h - 3), fill=lo)  # 下阴影
    d.rectangle((2, 2, 8, h - 3), fill=hi)
    d.rectangle((w - 9, 2, w - 3, h - 3), fill=lo)

    if hover:
        d.rectangle((0, 0, w - 1, h - 1), outline=GOLD_HI, width=2)
        d.rectangle((3, 3, w - 4, h - 4), outline=GOLD, width=1)
    else:
        d.rectangle((0, 0, w - 1, h - 1), outline=(24, 60, 34), width=2)

    return im


def main():
    save(bg_curtain(), "bg_pick_curtain")
    save(deck_box((150, 46, 62)), "deck_box_1")
    save(deck_box((54, 92, 150)), "deck_box_2")
    save(green_button(False), "btn_green")
    save(green_button(True), "btn_green_hover")


if __name__ == "__main__":
    main()
