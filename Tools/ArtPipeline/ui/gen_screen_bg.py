"""奖励 / 通关 / 失败三张全屏背景（418x235，项目像素规格）。

用途：`Resources/Art/UI/Flow/bg_reward|bg_victory|bg_defeat`
风格：像素风，块面干净，限色 ~32，硬边不插值（Docs/15、Docs/16）。

**这是程序化占位图**：等 codex（GPT image_gen）登录可用后，
用 `prep_screen_bg.py` 把 GPT 原图处理成同尺寸直接覆盖同名文件即可，代码不用改。

用法：
    python Tools/ArtPipeline/ui/gen_screen_bg.py
"""
import os

from PIL import Image, ImageDraw

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
OUT_DIR = os.path.join(ROOT, "Assets", "Game", "Resources", "Art", "UI", "Flow")
PREVIEW_DIR = os.path.join(ROOT, "obj", "ui_preview")

W, H = 418, 235
COLORS = 32

# 剧院配色（暖）
INK = (26, 16, 32)
CRIMSON_D = (74, 16, 32)
CRIMSON = (122, 26, 42)
CRIMSON_HI = (168, 48, 64)
GOLD_D = (107, 74, 18)
GOLD = (184, 134, 42)
GOLD_HI = (240, 200, 96)
WOOD_D = (58, 36, 24)
WOOD = (92, 58, 36)
WOOD_HI = (122, 82, 50)

# 失败用的冷色
COLD_D = (26, 30, 48)
COLD = (48, 56, 82)
COLD_HI = (86, 98, 132)

CONFETTI = [(240, 200, 96), (168, 48, 64), (120, 200, 190), (240, 240, 230), (184, 134, 42)]


def new_canvas():
    return Image.new("RGB", (W, H), INK)


def band_fill(im, y0, y1, c0, c1):
    """竖直渐变，按 1px 台阶硬切（像素画不插值）。"""
    for y in range(y0, y1):
        t = (y - y0) / max(1, (y1 - y0 - 1))
        col = tuple(int(round(c0[i] + (c1[i] - c0[i]) * t)) for i in range(3))
        for x in range(W):
            im.putpixel((x, y), col)


def blend_px(im, x, y, color, alpha):
    if not (0 <= x < W and 0 <= y < H) or alpha <= 0:
        return
    if alpha > 1:
        alpha = 1.0
    r, g, b = im.getpixel((x, y))
    nr = int(round(r + (color[0] - r) * alpha))
    ng = int(round(g + (color[1] - g) * alpha))
    nb = int(round(b + (color[2] - b) * alpha))
    im.putpixel((x, y), (nr, ng, nb))


def curtain(im, side, width, c0, c1, c2):
    """舞台幕布：竖条纹褶皱 + 底部扇形收边。side: 'left' / 'right'。"""
    d = ImageDraw.Draw(im)
    for i in range(width):
        x = i if side == "left" else W - 1 - i
        # 褶皱：每 9px 一个周期，亮-中-暗
        phase = (i // 3) % 3
        col = c1 if phase == 0 else (c2 if phase == 1 else c0)
        d.line([(x, 0), (x, H - 1)], fill=col)

    # 底部扇形（幕布下摆）
    for k in range(0, width, 16):
        cx = k + 8 if side == "left" else W - 1 - (k + 8)
        r = 14
        for dy in range(r):
            span = int((r * r - (r - dy) * (r - dy)) ** 0.5)
            for dx in range(-span, span + 1):
                x = cx + dx
                y = H - 1 - dy
                if 0 <= x < W and 0 <= y < H:
                    im.putpixel((x, y), c0)

    # 内侧边缘高光
    edge = width - 1
    ex = edge if side == "left" else W - 1 - edge
    d.line([(ex, 0), (ex, H - 1)], fill=c2)


def spotlight(im, cx, top_half, bottom_half, y0, y1, color, strength):
    """从上方打下的光柱（梯形渐变，越往下越暗）。"""
    for y in range(y0, y1):
        t = (y - y0) / max(1, (y1 - y0 - 1))
        half = int(round(top_half + (bottom_half - top_half) * t))
        a = strength * (1.0 - 0.55 * t)
        for dx in range(-half, half + 1):
            # 中间亮、边缘淡
            edge = 1.0 - abs(dx) / max(1, half + 1)
            blend_px(im, cx + dx, y, color, a * (0.35 + 0.65 * edge))


def glow(im, cx, cy, rx, ry, color, strength):
    """椭圆光晕。"""
    for y in range(cy - ry, cy + ry + 1):
        for x in range(cx - rx, cx + rx + 1):
            nx = (x - cx) / max(1, rx)
            ny = (y - cy) / max(1, ry)
            d2 = nx * nx + ny * ny
            if d2 >= 1.0:
                continue
            blend_px(im, x, y, color, strength * (1.0 - d2))


def stage_floor(im, y0, c_floor, c_seam, c_hi, glow_y=None):
    d = ImageDraw.Draw(im)
    band_fill(im, y0, H, c_floor, c_seam)
    # 台口横梁
    d.line([(0, y0), (W - 1, y0)], fill=c_hi)
    d.line([(0, y0 + 1), (W - 1, y0 + 1)], fill=c_seam)
    # 木地板缝：越靠下越疏
    y = y0 + 6
    step = 6
    while y < H:
        d.line([(0, y), (W - 1, y)], fill=c_seam)
        y += step
        step += 2
    # 竖向接缝
    for x in range(0, W, 34):
        d.line([(x, y0 + 2), (x, H - 1)], fill=c_seam)
    if glow_y is not None:
        for yy in range(y0, min(H, glow_y + 40)):
            t = (yy - y0) / max(1, 40)
            blend_px(im, W // 2, yy, c_hi, 0.0)  # no-op keep simple
    return d


def vignette(im, strength=0.55):
    cx, cy = W / 2, H / 2
    maxd = (cx * cx + cy * cy) ** 0.5
    for y in range(H):
        for x in range(W):
            d = ((x - cx) ** 2 + (y - cy) ** 2) ** 0.5 / maxd
            a = max(0.0, (d - 0.55) / 0.45) * strength
            blend_px(im, x, y, INK, a)


def scatter(im, count, palette, area, size=2):
    """彩带 / 尘屑：按固定伪随机散布。"""
    import random
    rng = random.Random(20261210)
    x0, y0, x1, y1 = area
    for _ in range(count):
        x = rng.randint(x0, x1)
        y = rng.randint(y0, y1)
        c = palette[rng.randrange(len(palette))]
        w = rng.randint(1, size)
        h = rng.randint(1, size)
        for dy in range(h):
            for dx in range(w):
                if 0 <= x + dx < W and 0 <= y + dy < H:
                    im.putpixel((x + dx, y + dy), c)


def make_reward():
    """奖励三选一：舞台中央偏暗（卡牌会盖住），两侧幕布 + 顶部聚光。"""
    im = new_canvas()
    band_fill(im, 0, H, (24, 14, 30), (46, 28, 40))
    curtain(im, "left", 74, CRIMSON_D, CRIMSON, CRIMSON_HI)
    curtain(im, "right", 74, CRIMSON_D, CRIMSON, CRIMSON_HI)
    spotlight(im, W // 2, 26, 100, 0, 196, GOLD_HI, 0.42)
    spotlight(im, W // 2 - 96, 14, 50, 0, 196, GOLD, 0.30)
    spotlight(im, W // 2 + 96, 14, 50, 0, 196, GOLD, 0.30)
    stage_floor(im, 196, WOOD_D, (40, 24, 16), WOOD_HI)
    # 地面光斑 + 台口两盏地灯
    glow(im, W // 2, 205, 88, 16, GOLD_HI, 0.40)
    for lx in (96, W - 96):
        glow(im, lx, 197, 15, 7, GOLD, 0.55)
    # 幕布束带（左右各一条深色斜线，压住褶皱的单调）
    d = ImageDraw.Draw(im)
    for sx in (0, W - 1):
        pass
    vignette(im, 0.40)
    # 中央压暗，保证卡牌文字可读
    glow(im, W // 2, 118, 150, 70, (12, 8, 16), 0.28)
    return im


def make_victory():
    """通关：明亮金色，红幕拉开，光柱 + 彩带。"""
    im = new_canvas()
    band_fill(im, 0, H, (52, 22, 28), (74, 34, 30))
    curtain(im, "left", 52, CRIMSON_D, CRIMSON, CRIMSON_HI)
    curtain(im, "right", 52, CRIMSON_D, CRIMSON, CRIMSON_HI)
    spotlight(im, W // 2, 34, 130, 0, 200, GOLD_HI, 0.55)
    spotlight(im, W // 2 - 110, 18, 60, 0, 190, GOLD, 0.35)
    spotlight(im, W // 2 + 110, 18, 60, 0, 190, GOLD, 0.35)
    stage_floor(im, 190, WOOD, WOOD_D, GOLD)
    glow(im, W // 2, 190, 120, 22, GOLD_HI, 0.45)
    scatter(im, 150, CONFETTI, (40, 8, W - 40, 176), 2)
    vignette(im, 0.35)
    return im


def make_defeat():
    """失败：落幕之后的空台，冷调、只剩一束冷光和一地散落道具。"""
    im = new_canvas()
    band_fill(im, 0, H, (18, 20, 34), (30, 32, 48))
    curtain(im, "left", 104, (22, 26, 44), COLD, (12, 14, 24))
    curtain(im, "right", 104, (22, 26, 44), COLD, (12, 14, 24))
    spotlight(im, W // 2, 8, 46, 0, 196, COLD_HI, 0.26)
    stage_floor(im, 198, (36, 32, 44), (18, 16, 24), COLD_HI)
    glow(im, W // 2, 206, 60, 12, COLD_HI, 0.22)

    # 散落道具：倒下的木箱 + 斜靠的木板 + 碎屑
    d = ImageDraw.Draw(im)
    box = (146, 178, 184, 200)
    d.rectangle(box, fill=(44, 40, 52))
    d.rectangle((box[0], box[1], box[2], box[1] + 3), fill=(64, 58, 74))
    d.line([(box[0], box[1] + 3), (box[2], box[1] + 3)], fill=(20, 18, 26))
    d.line([(160, 178), (160, 200)], fill=(20, 18, 26))

    plank = [(232, 200), (286, 186), (288, 192), (234, 206)]
    d.polygon(plank, fill=(52, 46, 60))
    d.line([(232, 201), (286, 187)], fill=(78, 70, 88))

    import random
    rng = random.Random(7)
    for _ in range(70):
        x = rng.randint(120, 300)
        y = rng.randint(196, 214)
        d.point((x, y), fill=(26, 24, 34))

    vignette(im, 0.60)
    return im


def save(im, name):
    os.makedirs(OUT_DIR, exist_ok=True)
    quant = im.quantize(colors=COLORS, method=Image.MEDIANCUT, dither=Image.NONE).convert("RGB")
    out = os.path.join(OUT_DIR, name + ".png")
    quant.save(out)

    os.makedirs(PREVIEW_DIR, exist_ok=True)
    big = quant.resize((W * 3, H * 3), Image.NEAREST)
    big.save(os.path.join(PREVIEW_DIR, name + ".png"))
    print("saved", out, quant.size)


def main():
    save(make_reward(), "bg_reward")
    save(make_victory(), "bg_victory")
    save(make_defeat(), "bg_defeat")


if __name__ == "__main__":
    main()
