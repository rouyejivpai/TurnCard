"""把 GPT 出图的全屏背景处理成项目像素规格（418x235）。

流程（沿用 Docs/15、Docs/16 的约定）：
  裁剪到 16:9 → 最近邻缩到 418x235 → 限色量化（不抖动）→ 存到 Resources

用法：
    python Tools/ArtPipeline/ui/prep_screen_bg.py <输入png> <输出名> [--darken 0.25]

输出：Assets/Game/Resources/Art/UI/Flow/<输出名>.png
预览：obj/ui_preview/bg_<输出名>.png
"""
import os
import sys

from PIL import Image, ImageEnhance

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
OUT_DIR = os.path.join(ROOT, "Assets", "Game", "Resources", "Art", "UI", "Flow")
PREVIEW_DIR = os.path.join(ROOT, "obj", "ui_preview")

TARGET = (418, 235)
COLORS = 48


def crop_to_ratio(im, ratio):
    w, h = im.size
    target_ratio = ratio
    if w / h > target_ratio:
        new_w = int(round(h * target_ratio))
        left = (w - new_w) // 2
        return im.crop((left, 0, left + new_w, h))
    new_h = int(round(w / target_ratio))
    top = (h - new_h) // 2
    return im.crop((0, top, w, top + new_h))


def main():
    if len(sys.argv) < 3:
        print(__doc__)
        return 1

    src = sys.argv[1]
    name = sys.argv[2]

    def opt(flag, default):
        if flag in sys.argv:
            idx = sys.argv.index(flag)
            if idx + 1 < len(sys.argv):
                try:
                    return float(sys.argv[idx + 1])
                except ValueError:
                    return default
        return default

    darken = opt("--darken", 0.0)
    desat = opt("--desat", 0.0)
    cool = opt("--cool", 0.0)

    im = Image.open(src).convert("RGB")
    im = crop_to_ratio(im, TARGET[0] / TARGET[1])
    im = im.resize(TARGET, Image.NEAREST)

    # 限色：中位切分，不开抖动（像素画要块面干净）
    im = im.quantize(colors=COLORS, method=Image.MEDIANCUT, dither=Image.NONE).convert("RGB")

    if desat > 0:
        gray = im.convert("L").convert("RGB")
        im = Image.blend(im, gray, min(1.0, desat))

    if cool > 0:
        cold = Image.new("RGB", im.size, (42, 52, 82))
        im = Image.blend(im, cold, min(1.0, cool))

    if darken > 0:
        im = ImageEnhance.Brightness(im).enhance(max(0.0, 1.0 - darken))

    os.makedirs(OUT_DIR, exist_ok=True)
    out = os.path.join(OUT_DIR, name + ".png")
    im.save(out)

    os.makedirs(PREVIEW_DIR, exist_ok=True)
    big = im.resize((TARGET[0] * 4, TARGET[1] * 4), Image.NEAREST)
    big.save(os.path.join(PREVIEW_DIR, "bg_" + name + ".png"))

    print("saved", out, im.size)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
