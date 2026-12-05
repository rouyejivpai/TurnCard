"""把 GPT 出的图标压成 HUD 用的低像素方块图：去品红 -> 裁边 -> 补成正方形 -> 缩到 N×N -> 限色。

用法：python prep_hud_icon.py <src.png> <dst.png> [size]
默认 size=32（设计像素），游戏里按 2 倍显示。
"""
import sys
from collections import Counter
from pathlib import Path

import numpy as np
from PIL import Image


def _is_magenta(px):
    r, g, b = px[0], px[1], px[2]
    return r >= 140 and b >= 140 and g <= 120 and (min(r, b) - g) >= 80


def key_global(im):
    px = im.load()
    w, h = im.size
    for y in range(h):
        for x in range(w):
            if _is_magenta(px[x, y]):
                r, g, b, _ = px[x, y]
                px[x, y] = (r, g, b, 0)
    return im


def source_palette(im, count=6):
    """先对原图做一次中位切分，拿它的调色板（比直接数出现次数准：
    原图里金色有很多相近的细微变体，按次数取会全是金色、漏掉描边）。"""
    q = im.convert("RGB").quantize(colors=count, method=Image.MEDIANCUT).convert("RGB")
    palette = []
    for _, color in q.getcolors(256) or []:
        # 品红是键色，别让它参与吸附
        if _is_magenta(color):
            continue
        palette.append(np.array(color, np.float32))
    return palette or [np.zeros(3, np.float32)]


def snap_to_palette(im, palette):
    """把缩小后的过渡色吸附回最近的调色板颜色，保证边缘是硬的。"""
    a = np.asarray(im).astype(np.float32)
    flat = a[:, :, :3].reshape(-1, 3)
    pal = np.stack(palette)
    d = ((flat[:, None, :] - pal[None, :, :]) ** 2).sum(axis=2)
    idx = d.argmin(axis=1)
    a[:, :, :3] = pal[idx].reshape(a.shape[0], a.shape[1], 3)
    return Image.fromarray(a.clip(0, 255).astype(np.uint8))


def add_outline(im, color=(10, 6, 8)):
    """把不透明区域的外轮廓压成 1px 深色描边。

    缩到 40px 时原来那条黑描边只有半像素宽，会被金色吃掉；
    强制描边能保证图标压在任何背景上都立得住，也和工程里其它像素图标一致。
    """
    a = np.asarray(im).astype(np.uint8).copy()
    alpha = a[:, :, 3] > 0
    empty = np.pad(~alpha, 1, constant_values=True)   # 画面外算透明
    near_empty = (
        empty[:-2, 1:-1] | empty[2:, 1:-1] | empty[1:-1, :-2] | empty[1:-1, 2:]
    )
    border = alpha & near_empty
    a[border, 0], a[border, 1], a[border, 2] = color
    return Image.fromarray(a)


def main(src, dst, size=32, outline=True):
    raw = Image.open(src).convert("RGBA")
    keyed = key_global(raw)
    im = keyed.crop(keyed.getbbox())

    # 补成正方形（透明边），避免 HUD 里图标被拉变形
    side = max(im.size)
    square = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    square.paste(im, ((side - im.width) // 2, (side - im.height) // 2))

    palette = source_palette(im)
    small = square.resize((size, size), Image.LANCZOS)
    out = snap_to_palette(small, palette)

    # alpha 二值化：低像素图标不该有半透明边
    out.putalpha(small.getchannel("A").point(lambda a: 0 if a < 120 else 255))

    # 自带接地阴影的图不要补描边：会把阴影也圈上一圈硬线
    if outline:
        out = add_outline(out)

    Path(dst).parent.mkdir(parents=True, exist_ok=True)
    out.save(dst)
    print(f"{raw.size} -> trim {im.size} -> square {side} -> {size}x{size}  outline={outline}  {dst}")


if __name__ == "__main__":
    args = sys.argv[1:]
    main(
        args[0],
        args[1],
        int(args[2]) if len(args) > 2 else 32,
        (args[3].lower() != "nooutline") if len(args) > 3 else True,
    )
