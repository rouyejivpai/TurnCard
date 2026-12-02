# -*- coding: utf-8 -*-
"""把 AI 原图降到 108×96 并量化到 32 色（格心采样，不产生新颜色过渡）。

用法：python shrink_cards.py
输入：../_build/cardart/raw/<id>_<side>.png
输出：../_build/cardart/final/<id>_<side>.png
"""
import glob
import os

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
BUILD = os.path.abspath(os.path.join(HERE, "..", "_build", "cardart"))
RAW = os.path.join(BUILD, "raw")
FINAL = os.path.join(BUILD, "final")

W, H = 108, 96
COLORS = 32


def shrink(src, dst):
    im = Image.open(src).convert("RGBA")
    sw, sh = im.size

    # 先按 108:96 裁掉多余部分，避免拉伸
    target = W / H
    if sw / sh > target:
        nw = int(sh * target)
        im = im.crop(((sw - nw) // 2, 0, (sw - nw) // 2 + nw, sh))
    else:
        nh = int(sw / target)
        im = im.crop((0, (sh - nh) // 2, sw, (sh - nh) // 2 + nh))

    # 格心采样：每个输出像素取源格中心，颜色不插值
    out = Image.new("RGBA", (W, H))
    pin, pout = im.load(), out.load()
    iw, ih = im.size
    for y in range(H):
        sy = min(ih - 1, int((y + 0.5) * ih / H))
        for x in range(W):
            sx = min(iw - 1, int((x + 0.5) * iw / W))
            pout[x, y] = pin[sx, sy]

    if COLORS:
        q = out.convert("RGB").quantize(colors=COLORS, method=Image.MEDIANCUT, dither=Image.NONE)
        out = q.convert("RGBA")

    out.save(dst)
    return W, H


def main():
    os.makedirs(FINAL, exist_ok=True)
    srcs = sorted(glob.glob(os.path.join(RAW, "*.png")))
    for src in srcs:
        name = os.path.splitext(os.path.basename(src))[0]
        dst = os.path.join(FINAL, name + ".png")
        shrink(src, dst)
        print("shrunk", name)
    print("total", len(srcs))


if __name__ == "__main__":
    main()
