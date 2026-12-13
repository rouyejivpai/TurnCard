# -*- coding: utf-8 -*-
"""生成提交用的 1:1 作品 Logo（512x512，不透明底）。

提交要求：1:1、>=512x512、深色或纯色底、不要透明底（转 JPG 会变黑）。

素材只用项目里已有的东西，不额外造图：
  - 字标：Assets/Game/Resources/Art/UI/title_logo.png（220x65 像素字标）
  - 底色：从实际游戏截图里采样的主色，保证和游戏同一套配色
  - 底图（方案 C）：主菜单截图的一处裁切 + 压暗

输出：Submission/02-logo/logo_A_纯色.png 等三张，外加一张候选预览拼图。
"""

from __future__ import annotations

import os
from collections import Counter

from PIL import Image, ImageDraw

ROOT = r"D:\TurnCard"
WORDMARK = os.path.join(ROOT, r"Assets\Game\Resources\Art\UI\title_logo.png")
TITLE_SHOT = os.path.join(ROOT, r"Submission\_raw\r01_title.png")
OUT_DIR = os.path.join(ROOT, r"Submission\02-logo")

SIZE = 512
GOLD = (201, 162, 39, 255)


def trim_alpha(img: Image.Image) -> Image.Image:
    box = img.getbbox()
    return img.crop(box) if box else img


def dominant_dark(img: Image.Image, count: int = 8) -> list[tuple[int, int, int]]:
    small = img.convert("RGB").resize((128, 72), Image.NEAREST)
    colors = Counter(small.getdata())
    return [c for c, _ in colors.most_common(count)]


def paste_wordmark(canvas: Image.Image, mark: Image.Image, scale: int) -> None:
    w, h = mark.width * scale, mark.height * scale
    scaled = mark.resize((w, h), Image.NEAREST)
    canvas.alpha_composite(scaled, ((SIZE - w) // 2, (SIZE - h) // 2))


def make_solid(mark: Image.Image, bg: tuple[int, int, int], border: bool) -> Image.Image:
    canvas = Image.new("RGBA", (SIZE, SIZE), bg + (255,))
    paste_wordmark(canvas, mark, 2)

    if border:
        draw = ImageDraw.Draw(canvas)
        for i in range(4):
            draw.rectangle([i, i, SIZE - 1 - i, SIZE - 1 - i], outline=GOLD)

    return canvas.convert("RGB")


def make_scenic(mark: Image.Image, shot: Image.Image) -> Image.Image:
    # 从主菜单截图取中间偏上的一块做底（标题艺术所在的区域）
    crop_h = shot.height
    crop = shot.crop((0, 0, crop_h, crop_h)).convert("RGB").resize((SIZE, SIZE), Image.LANCZOS)
    dark = Image.eval(crop, lambda v: int(v * 0.55))
    canvas = dark.convert("RGBA")
    paste_wordmark(canvas, mark, 2)
    return canvas.convert("RGB")


def main() -> None:
    os.makedirs(OUT_DIR, exist_ok=True)

    mark = trim_alpha(Image.open(WORDMARK).convert("RGBA"))
    print(f"字标原始 {Image.open(WORDMARK).size} → 去空白后 {mark.size}")

    shot = Image.open(TITLE_SHOT).convert("RGB")
    palette = dominant_dark(shot)
    print(f"主菜单主色（前 8）：{palette}")

    # 取主色里最暗的一档做底，避免和金色字标撞色
    base = min(palette, key=lambda c: sum(c))
    base = tuple(max(0, int(v * 0.7)) for v in base)

    variants = {
        "logo_A_纯色底": make_solid(mark, base, border=False),
        "logo_B_纯色金边": make_solid(mark, base, border=True),
        "logo_C_场景压暗": make_scenic(mark, shot),
    }

    for name, img in variants.items():
        path = os.path.join(OUT_DIR, name + ".png")
        img.save(path, "PNG", optimize=True)
        print(f"写出 {path}  {img.size[0]}x{img.size[1]}  {os.path.getsize(path)/1024:.1f}KB")

    # 三合一预览，方便一眼比稿
    preview = Image.new("RGB", (SIZE * 3 + 40, SIZE), (24, 24, 24))
    for i, img in enumerate(variants.values()):
        preview.paste(img, (i * (SIZE + 20), 0))
    preview_path = os.path.join(OUT_DIR, "_预览_三方案.png")
    preview.save(preview_path, "PNG", optimize=True)
    print(f"写出 {preview_path}")


if __name__ == "__main__":
    main()
