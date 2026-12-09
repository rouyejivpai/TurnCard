"""Generate the buff icon sheet: one 10x10 coloured glyph per visible buff.

Sheet layout: 7 columns, 16x16 cells, glyph centered (10x10 at +3/+3).
Style: chunky coloured pixel glyphs with 2-3 tones, matching the game's warm
palette (gold / red / green / blue / purple) on a transparent background.

Each glyph is a 10x10 character grid; letters index PALETTE:
    .  transparent      K dark ink        C cream
    Y  gold             y dark gold       O orange
    R  red              r dark red        G green
    g  dark green       B blue            b dark blue
    P  purple           p dark purple     S steel
    s  dark steel       W white

Also writes a manifest (cell -> buff) and a labelled preview on a dark background.
"""
from PIL import Image, ImageDraw, ImageFont
import json
import os

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
OUT_DIR = os.path.join(ROOT, "Assets", "Game", "Art", "UI")
PREVIEW_DIR = os.path.join(ROOT, "obj", "ui_preview")
ICON_DIR = os.path.join(ROOT, "Assets", "Game", "Resources", "Art", "UI", "buffs")

CELL = 16
ICON = 10
COLS = 7

# 运行时单图的放大倍数：10 美术像素 x3 = 30，和 BuffIconStrip.IconSize 对齐
RUNTIME_SCALE = 3

PALETTE = {
    "K": (36, 16, 24, 255),      # 241018
    "C": (254, 242, 209, 255),   # fef2d1
    "W": (255, 255, 255, 255),
    "Y": (251, 181, 83, 255),    # fbb553
    "y": (169, 116, 34, 255),    # a97422
    "O": (240, 142, 75, 255),    # f08e4b
    "R": (217, 74, 58, 255),     # d94a3a
    "r": (126, 42, 34, 255),     # 7e2a22
    "G": (126, 217, 87, 255),    # 7ed957
    "g": (46, 125, 50, 255),     # 2e7d32
    "B": (90, 176, 224, 255),    # 5ab0e0
    "b": (42, 111, 168, 255),    # 2a6fa8
    "P": (169, 123, 216, 255),   # a97bd8
    "p": (107, 74, 158, 255),    # 6b4a9e
    "S": (168, 176, 184, 255),   # a8b0b8
    "s": (90, 98, 104, 255),     # 5a6268
}

BUFFS = [
    # ---- 已有图标的四张，这次一并补彩色版 -------------------------------
    # 易伤（2026-12 重绘）：破碎的心 —— 左右两半、中缝裂开、底部共用一个尖。
    # 和「自愈」的完整红心（带奶油高光）靠剪影区分，不靠颜色。
    (1, "Vulnerable", "易伤", "buff_vulnerable", [
        ".RR...RR..",
        "RRRR..RRR.",
        "RRRRR.RRRR",
        "RRRR..RRRR",
        ".RRR..RRR.",
        "..RR..RR..",
        "...RR.RR..",
        "....RRR...",
        ".....R....",
        "..........",
    ]),
    (2, "Strength", "力量", "buff_strength", [
        "....YY....",
        "...YYYY...",
        "..YYYYYY..",
        "....YY....",
        "....YY....",
        "....YY....",
        "....YY....",
        "....YY....",
        "..........",
        "..........",
    ]),
    # 虚弱（2026-12 重绘）：枯掉的花 —— 花头下垂、茎弯、叶子蔫。
    # 原来是一把细钢叉，纯占位，读不出任何含义。
    (3, "Weak", "虚弱", "buff_weak", [
        "..........",
        "......OO..",
        ".....OOOO.",
        ".....OKOO.",
        "......OO..",
        ".....g....",
        "....g.....",
        "..ggG.....",
        ".g........",
        "g.........",
    ]),
    (4, "Thorns", "荆棘", "buff_thorns", [
        ".R..R..R..",
        "..G.G.G...",
        "...GGG....",
        "..GGGGG...",
        ".GGGGGGG..",
        "..GGGGG...",
        "...GGG....",
        "...GGG....",
        "....G.....",
        "..........",
    ]),
    # ---- 原来缺图的 24 张 ------------------------------------------------
    (5, "Bulwark", "壁垒", "buff_bulwark", [
        "SSSSssSSSS",
        "SSSSssSSSS",
        "ssssssssss",
        "SSssSSSSSS",
        "SSssSSSSSS",
        "ssssssssss",
        "SSSSSSssSS",
        "SSSSSSssSS",
        "ssssssssss",
        "KKKKKKKKKK",
    ]),
    (6, "Stun", "晕眩", "buff_stun", [
        "....YY....",
        "....YY....",
        ".Y..YY..Y.",
        "..Y.YY.Y..",
        "...YOOY...",
        "...YOOY...",
        "..Y.YY.Y..",
        ".Y..YY..Y.",
        "....YY....",
        "....YY....",
    ]),
    (7, "FlipOnHit3", "受击翻面", "buff_flip_hit", [
        ".YYYYYY...",
        ".YCCCCY...",
        ".YCRRCY...",
        ".YCCCCY...",
        ".YCRRCY...",
        ".YCCCCY...",
        ".YCRRCY...",
        ".YCCCCY...",
        ".YYYYYY...",
        "..........",
    ]),
    (8, "FlipOnArmorBreak", "破甲翻面", "buff_flip_armor", [
        ".SSSSSSSS.",
        "SSSSSSSSSS",
        "SSSSSSSSSS",
        "SSSSrSSSSS",
        "SSSrSSSSSS",
        "SSrSSSSSSs",
        ".SSSSSSSs.",
        "..SSSSSs..",
        "...SSSs...",
        "....Ss....",
    ]),
    (9, "FlipOnWhiff", "空挥翻面", "buff_flip_whiff", [
        ".......SS.",
        "......SS..",
        ".....SS...",
        "....SS....",
        "...SS.....",
        "..SS......",
        ".SS.......",
        "GSS.......",
        "GG........",
        "..........",
    ]),
    (10, "Absorb", "吸收", "buff_absorb", [
        "...PP.....",
        "..PPPP....",
        ".PPCCPP...",
        "PPCCCCPP..",
        "PPCCCCPP..",
        ".PPCCPP...",
        "..PPPP....",
        "...PP.....",
        "..........",
        "..........",
    ]),
    (11, "Enrage", "激怒", "buff_enrage", [
        "..RRRRRR..",
        ".RRRRRRRR.",
        ".RKKRRKKR.",
        ".RRWRRWRR.",
        ".RRRRRRRR.",
        ".RKKKKKKR.",
        ".RRRRRRRR.",
        "..RRRRRR..",
        "..........",
        "..........",
    ]),
    (12, "FlipOnDamaged", "受击惊醒", "buff_wake", [
        "..........",
        "..CCCCCC..",
        ".CCCCCCCC.",
        "CCCBBBBCCC",
        "CCCBKKBCCC",
        "CCCBKKBCCC",
        "CCCBBBBCCC",
        ".CCCCCCCC.",
        "..CCCCCC..",
        "..........",
    ]),
    (13, "FlipOnTurn2", "久睡翻面", "buff_sleep_flip", [
        "BBBBBB....",
        "....B.....",
        "...B......",
        "..B.......",
        "BBBBBB....",
        "..........",
        "..BBBB....",
        "....B.....",
        "...B......",
        "...BBBB...",
    ]),
    (20, "Frenzy", "疯狂", "buff_frenzy", [
        "....O.....",
        ".R..O..R..",
        "..R.O.R...",
        "...OOO....",
        "OOOOOOOOO.",
        "...OOO....",
        "..R.O.R...",
        ".R..O..R..",
        "....O.....",
        "..........",
    ]),
    (21, "Bloodthirst", "嗜血·兽", "buff_bloodthirst", [
        "rrrrrrrrrr",
        "rW......Wr",
        "rW......Wr",
        "rWW....WWr",
        "rWW....WWr",
        "rWWW..WWWr",
        "r.WW..WW.r",
        "r..W..W..r",
        "..........",
        "..........",
    ]),
    (22, "Bond", "羁绊", "buff_bond", [
        "..YYYY....",
        ".Y....Y...",
        ".Y....Y...",
        "..YYYY....",
        "...YYYY...",
        "..Y....Y..",
        "..Y....Y..",
        "...YYYY...",
        "..........",
        "..........",
    ]),
    (23, "Inspiration", "灵感", "buff_inspiration", [
        "....YY....",
        "..YYYYYY..",
        ".YYCCCCYY.",
        ".YYCCCCYY.",
        "..YYCCYY..",
        "...YYYY...",
        "....YY....",
        "...YYYY...",
        "..........",
        "..........",
    ]),
    (24, "WhiffStunFlip", "空挥晕眩翻面", "buff_whiff_stun", [
        "....YY....",
        ".Y..YY..Y.",
        "..Y.YY.Y..",
        "...YYYY...",
        "SSSSSSSSSS",
        "...YYYY...",
        "..Y.YY.Y..",
        ".Y..YY..Y.",
        "....YY....",
        "..........",
    ]),
    (25, "Regenerate", "自愈", "buff_regen", [
        "..RR.RR...",
        ".RCRRRRR..",
        "RRRRRRRRR.",
        "RRRRRRRRR.",
        ".RRRRRRR..",
        "..RRRRR...",
        "...RRR....",
        "....R.....",
        "..........",
        "..........",
    ]),
    (26, "BloodThirstRegen", "嗜血·再生", "buff_blood_regen", [
        "..RR.RR.G.",
        ".RRRRRRGGG",
        "RRRRRRR.G.",
        "RRRRRRRRR.",
        ".RRRRRRR..",
        "..RRRRR...",
        "...RRR....",
        "....R.....",
        "..........",
        "..........",
    ]),
    (27, "Greed", "贪婪", "buff_greed", [
        "..YYYY....",
        ".YYCYYY...",
        "YYCYYYYY..",
        "YYYYyyyy..",
        "YYYYyyyy..",
        "YYYYyyyy..",
        "YYYYYYYY..",
        ".YYYYYY...",
        "..YYYY....",
        "..........",
    ]),
    (28, "Price", "代价", "buff_price", [
        "CCCCCCCC..",
        "CCCCCCCC..",
        "CKKKKKKC..",
        "CCCCCCCC..",
        "CKKKKKKC..",
        "CCCCCCCC..",
        "CKKKKKKC..",
        "CCCCCCCC..",
        "......RR..",
        ".....RRRR.",
    ]),
    (29, "AbsorbBacklash", "吸收反噬", "buff_backlash", [
        "PPP.......",
        "PPPP......",
        ".PPPP.....",
        "..PPPP....",
        "...PPPP...",
        "....PPPP..",
        ".....PPPO.",
        "......PPO.",
        "..........",
        "..........",
    ]),
    (30, "StrengthDown", "力量流失", "buff_strength_down", [
        "....RR....",
        "....RR....",
        "....RR....",
        "....RR....",
        "....RR....",
        "..RRRRRR..",
        "...RRRR...",
        "....RR....",
        "..........",
        "..........",
    ]),
    (31, "FreeHand", "费用归零", "buff_free", [
        "..YYYY....",
        ".YYYYYY...",
        "YYYBBYYY..",
        "YYB..BYY..",
        "YYB..BYY..",
        "YYB..BYY..",
        "YYYBBYYY..",
        ".YYYYYY...",
        "..YYYY....",
        "..........",
    ]),
    (32, "TempStrength", "临时力量", "buff_temp_strength", [
        "YYYYYYYY..",
        "Y......Y..",
        ".YBBBBY...",
        "..YBBY....",
        "...YY.....",
        "...YY.....",
        "..YBBY....",
        ".YBBBBY...",
        "Y......Y..",
        "YYYYYYYY..",
    ]),
    (37, "Grief", "悲怆", "buff_grief", [
        "....BB....",
        "...BBBB...",
        "..BBCBBB..",
        "..BBBBBB..",
        "..BBBBBB..",
        "..BBBBBB..",
        "...BBBB...",
        "....BB....",
        "..........",
        "..........",
    ]),
    (39, "Loan", "放贷", "buff_loan", [
        "..YYYY..G.",
        ".YYYYYYGGG",
        "YYYYYYYYG.",
        "YYyyyyYY..",
        "YYyyyyYY..",
        "YYyyyyYY..",
        "YYYYYYYY..",
        ".YYYYYY...",
        "..YYYY....",
        "..........",
    ]),
]


def validate():
    problems = []
    for bid, name, _, _, rows in BUFFS:
        if len(rows) != ICON:
            problems.append((bid, name, "rows=" + str(len(rows))))
        for i, row in enumerate(rows):
            if len(row) != ICON:
                problems.append((bid, name, "row" + str(i) + "=" + str(len(row))))
            for ch in row:
                if ch != "." and ch not in PALETTE:
                    problems.append((bid, name, "char " + ch))
    return problems


def glyph_image(lines):
    im = Image.new("RGBA", (ICON, ICON), (0, 0, 0, 0))
    px = im.load()
    for y, row in enumerate(lines):
        for x, ch in enumerate(row):
            if ch in PALETTE:
                px[x, y] = PALETTE[ch]
    return im


def build_sheet():
    rows = (len(BUFFS) + COLS - 1) // COLS
    w, h = COLS * CELL, rows * CELL
    sheet = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    for i, (_, _, _, _, lines) in enumerate(BUFFS):
        col, row = i % COLS, i // COLS
        sheet.alpha_composite(glyph_image(lines), (col * CELL + (CELL - ICON) // 2,
                                                    row * CELL + (CELL - ICON) // 2))
    return sheet


def build_preview(font_path):
    rows = (len(BUFFS) + COLS - 1) // COLS
    scale = 8
    cell = CELL * scale
    pad = 24
    grid_w = COLS * cell
    grid_h = rows * cell
    canvas = Image.new("RGBA", (grid_w + 230 + pad * 2, grid_h + pad * 2), (22, 18, 26, 255))
    d = ImageDraw.Draw(canvas)
    small = ImageFont.truetype(font_path, 12)

    for i, (bid, name, disp, icon, lines) in enumerate(BUFFS):
        col, row = i % COLS, i // COLS
        x0, y0 = pad + col * cell, pad + row * cell
        d.rectangle([x0, y0, x0 + cell - 1, y0 + cell - 1], outline=(52, 46, 60, 255))
        g = glyph_image(lines).resize((ICON * scale, ICON * scale), Image.NEAREST)
        canvas.alpha_composite(g, (x0 + 3 * scale, y0 + 3 * scale))

        lx = pad + grid_w + 14
        ly = pad + i * 19
        if ly + 18 < canvas.height:
            d.text((lx, ly), f"{i + 1:02d} {disp}  ({icon})", font=small, fill=(214, 214, 222, 255))

    canvas.save(os.path.join(PREVIEW_DIR, "buff_sheet_preview.png"))


def slice_icons():
    """每个图标再切一张运行时单图，放到 Resources 目录。

    图集里是 16x16 格 + 10x10 图形（留 3px 透明边）。运行时 buff 条按 30px 显示，
    如果直接拿 16x16 原图，图形只占 10/16（约 16 像素），看起来会偏小。
    所以这里把 10x10 图形按 3 倍最近邻放大成 30x30，1:1 铺满 buff 条的图标格，
    像素还是整数倍、不会糊。
    """
    os.makedirs(ICON_DIR, exist_ok=True)
    size = ICON * RUNTIME_SCALE
    for _, _, _, icon, lines in BUFFS:
        art = glyph_image(lines).resize((size, size), Image.NEAREST)
        art.save(os.path.join(ICON_DIR, icon + ".png"))


def main():
    problems = validate()
    if problems:
        for p in problems:
            print("BAD", p)
        raise SystemExit(1)

    os.makedirs(OUT_DIR, exist_ok=True)
    os.makedirs(PREVIEW_DIR, exist_ok=True)

    build_sheet().save(os.path.join(OUT_DIR, "buff_icons_sheet.png"))
    slice_icons()

    manifest = []
    for i, (bid, name, disp, icon, _) in enumerate(BUFFS):
        manifest.append({
            "index": i + 1,
            "cell": {"col": i % COLS, "row": i // COLS},
            "buffId": bid,
            "buffName": name,
            "displayName": disp,
            "iconName": icon,
        })
    with open(os.path.join(OUT_DIR, "buff_icons_sheet.json"), "w", encoding="utf-8") as f:
        json.dump({"cell": CELL, "icon": ICON, "columns": COLS, "icons": manifest},
                  f, ensure_ascii=False, indent=1)

    build_preview(os.path.join(ROOT, "Assets", "Game", "Art", "Fonts", "SimHei.ttf"))
    print("wrote", len(BUFFS), "icons")
    print("sheet", build_sheet().size)


if __name__ == "__main__":
    main()
