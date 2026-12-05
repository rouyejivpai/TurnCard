"""生成商店的展示货架（卡牌摆在上面用）。

为什么是脚本画的而不是 AI 出的：
  货架全是水平/垂直的矩形，脚本画能做到像素级对齐（正好撑住卡牌底边到柜台面的距离），
  颜色直接从 shop_bg.png 里采样，和背景是同一套木色，不会出现"两种木头"。
  重跑 `python gen_shop_shelf.py` 即可，不消耗出图额度。

用法：
  python gen_shop_shelf.py [输出路径]
  默认输出 ArtSource/ui/final/shop_shelf.png（366×64，显示 3× = 1098×192）

几何对位（1920×1080 画布）：
  卡牌底边      y = -192
  背景柜台面    y ≈ -379（shop_bg.png 第 200/235 行）
  货架显示高 192px（3× 后的 64 美术像素），顶边压在 -186、腿脚落在 -378，
  正好把这段空白填成"卡牌立在货架上"。
"""
import sys
from pathlib import Path

from PIL import Image

W, H = 366, 64

BG_PATH = Path("Assets/Game/Resources/Art/UI/Shop/shop_bg.png")

# 兜底色（背景图缺失时用）；正常情况下会被 _sample_palette() 覆盖
OUTLINE = (26, 14, 12)
WOOD_HI = (156, 100, 54)     # 台面受光
WOOD_MID = (112, 66, 37)     # 木板正面
WOOD_DARK = (78, 44, 27)     # 背光面
WOOD_DEEP = (52, 30, 20)     # 立柱暗部
GOLD = (198, 148, 64)        # 金色描线
SHADOW = (18, 10, 14)


def _percentile(colors, q):
    """按亮度取分位色，避免被高光/阴影极值带偏。"""
    ordered = sorted(colors, key=lambda c: c[0] * 0.299 + c[1] * 0.587 + c[2] * 0.114)
    return ordered[min(len(ordered) - 1, int(len(ordered) * q))]


def sample_palette():
    """从 shop_bg.png 的柜台上采样木色，保证货架和背景是同一种木头。"""
    global WOOD_HI, WOOD_MID, WOOD_DARK, WOOD_DEEP, GOLD, OUTLINE, SHADOW
    if not BG_PATH.exists():
        print("背景图不在，用兜底色：" + str(BG_PATH))
        return

    im = Image.open(BG_PATH).convert("RGB")
    w, h = im.size
    px = im.load()

    # 柜台亮面（第 182~198 行）与正面围板（第 208~232 行）
    surface = [px[x, y] for y in range(182, 199, 2) for x in range(20, w - 20, 3)]
    apron = [px[x, y] for y in range(208, min(h, 233), 2) for x in range(20, w - 20, 3)]

    WOOD_HI = _percentile(surface, 0.85)
    WOOD_MID = _percentile(surface, 0.45)
    WOOD_DARK = _percentile(apron, 0.60)
    WOOD_DEEP = _percentile(apron, 0.20)
    OUTLINE = tuple(max(0, int(c * 0.42)) for c in WOOD_DEEP)
    SHADOW = tuple(max(0, int(c * 0.30)) for c in WOOD_DEEP)
    # 金色包边沿用背景灯笼/包边的暖金，稍微提亮一档免得糊在木头里
    GOLD = tuple(min(255, int(c * 1.18) + 18) for c in WOOD_HI)
    print(f"采样配色 hi={WOOD_HI} mid={WOOD_MID} dark={WOOD_DARK} deep={WOOD_DEEP} gold={GOLD}")

PLANK_TOP = 1
PLANK_BOT = 17
LEG_TOP = PLANK_BOT + 1
LEG_BOT = 58
LEG_W = 22
LEG_L = 8
LEG_R = W - 8 - LEG_W
BRACE_TOP = 44
BRACE_BOT = 52


def rect(px, x0, y0, x1, y1, color):
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            px[x, y] = color


def hline(px, x0, x1, y, color):
    rect(px, x0, y, x1, y, color)


def vline(px, x, y0, y1, color):
    rect(px, x, y0, x, y1, color)


def build():
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    px = im.load()

    # 1) 落地阴影
    for y in range(LEG_BOT - 3, H):
        a = 130 - (y - (LEG_BOT - 3)) * 34
        if a > 0:
            for x in range(LEG_L - 5, LEG_R + LEG_W + 6):
                px[x, y] = SHADOW + (int(a),)

    # 2) 立柱（从台板下沿开始，不穿过台板）
    for lx in (LEG_L, LEG_R):
        rect(px, lx, LEG_TOP, lx + LEG_W - 1, LEG_BOT, WOOD_DARK)
        vline(px, lx + 1, LEG_TOP, LEG_BOT, WOOD_MID)        # 左缘受光
        vline(px, lx + LEG_W - 2, LEG_TOP, LEG_BOT, WOOD_DEEP)
        vline(px, lx - 1, LEG_TOP, LEG_BOT, OUTLINE)
        vline(px, lx + LEG_W, LEG_TOP, LEG_BOT, OUTLINE)

    # 3) 横撑
    rect(px, LEG_L, BRACE_TOP, LEG_R + LEG_W - 1, BRACE_BOT, WOOD_MID)
    hline(px, LEG_L, LEG_R + LEG_W - 1, BRACE_TOP, WOOD_HI)
    hline(px, LEG_L, LEG_R + LEG_W - 1, BRACE_BOT, WOOD_DEEP)
    hline(px, LEG_L, LEG_R + LEG_W - 1, BRACE_TOP - 1, OUTLINE)
    hline(px, LEG_L, LEG_R + LEG_W - 1, BRACE_BOT + 1, OUTLINE)

    # 4) 顶部台板（比立柱宽，左右出头）
    rect(px, 2, PLANK_TOP, W - 3, PLANK_BOT, WOOD_MID)
    hline(px, 2, W - 3, PLANK_TOP, WOOD_HI)                 # 受光顶边
    hline(px, 2, W - 3, PLANK_TOP - 1 + 1, WOOD_HI)
    hline(px, 2, W - 3, PLANK_TOP - 1 + 1, WOOD_HI)
    hline(px, 2, W - 3, PLANK_BOT - 1, GOLD)                # 金色包边
    hline(px, 2, W - 3, PLANK_BOT + 1, OUTLINE)
    vline(px, 2, PLANK_TOP, PLANK_BOT, OUTLINE)
    vline(px, W - 3, PLANK_TOP, PLANK_BOT, OUTLINE)

    # 顶面一道略深的"槽"，卡牌压上去像插在槽里
    hline(px, 4, W - 5, PLANK_TOP + 2, WOOD_DARK)

    # 5) 木纹：台板正面几条短横线
    for i, y in enumerate(range(PLANK_TOP + 4, PLANK_BOT - 2, 3)):
        start = 18 + i * 53
        for x in range(start, min(start + 26, W - 6)):
            if px[x, y][3] > 0:
                px[x, y] = WOOD_DARK

    # 6) 台板与立柱的接缝：4px 见方的角块，比锯齿稳
    for lx in (LEG_L, LEG_R + LEG_W - 4):
        rect(px, lx - 2, PLANK_BOT + 2, lx + 3, PLANK_BOT + 5, WOOD_DEEP)

    return im


def main():
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(
        "ArtSource/ui/final/shop_shelf.png")

    sample_palette()
    im = build()
    out.parent.mkdir(parents=True, exist_ok=True)
    im.save(out)
    preview = im.resize((W * 3, H * 3), Image.NEAREST)
    bg = Image.new("RGBA", preview.size, (24, 18, 30, 255))
    bg.alpha_composite(preview)
    prev_path = out.with_name(out.stem + "_preview.png")
    bg.convert("RGB").save(prev_path)
    print(f"{out} {W}x{H}  preview -> {prev_path}")


if __name__ == "__main__":
    main()
