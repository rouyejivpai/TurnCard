"""把 GPT 出的标题图压成低像素版：去品红 -> 裁边 -> 缩到指定像素宽 -> 限色 -> 出候选。

用法：python prep_title_logo_v2.py <src.png> <outdir> [global]
  默认 flood：从四边洪泛，只去与画面外相连的品红（图里有红绸/红底时用这个）
  global：全图去品红，连字里的封闭白（counter）一起抠干净（只有字、没有底板时用这个）

产出 outdir/cand_<w>.png（真·低像素素材）和 outdir/prev_<w>.png（放大到 960 宽的预览）
"""
import sys
from collections import deque
from pathlib import Path

from PIL import Image

WIDTHS = (108, 132, 160)
DISPLAY_WIDTH = 960
PALETTE_COLORS = 6


def is_magenta(px):
    r, g, b = px[0], px[1], px[2]
    return r >= 140 and b >= 140 and g <= 120 and (min(r, b) - g) >= 80


def key_global(im):
    """无双色底时用：所有品红像素一刀切，封闭笔画里的洞也能掏空。"""
    px = im.load()
    w, h = im.size
    for y in range(h):
        for x in range(w):
            if is_magenta(px[x, y]):
                r, g, b, _ = px[x, y]
                px[x, y] = (r, g, b, 0)
    return im


def key_out(im):
    w, h = im.size
    px = im.load()
    outside = bytearray(w * h)
    queue = deque()
    for x in range(w):
        for y in (0, h - 1):
            if not outside[y * w + x] and is_magenta(px[x, y]):
                outside[y * w + x] = 1
                queue.append((x, y))
    for y in range(h):
        for x in (0, w - 1):
            if not outside[y * w + x] and is_magenta(px[x, y]):
                outside[y * w + x] = 1
                queue.append((x, y))
    while queue:
        x, y = queue.popleft()
        for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
            if 0 <= nx < w and 0 <= ny < h:
                i = ny * w + nx
                if not outside[i] and is_magenta(px[nx, ny]):
                    outside[i] = 1
                    queue.append((nx, ny))
    for y in range(h):
        row = y * w
        for x in range(w):
            if outside[row + x]:
                r, g, b, _ = px[x, y]
                px[x, y] = (r, g, b, 0)
    return im


def main(src, outdir, mode="flood"):
    out = Path(outdir)
    out.mkdir(parents=True, exist_ok=True)

    im = Image.open(src).convert("RGBA")
    im = key_global(im) if mode == "global" else key_out(im)
    im = im.crop(im.getbbox())
    sw, sh = im.size
    print(f"source {sw}x{sh} after key({mode})+trim")

    for width in WIDTHS:
        height = max(1, round(sh * width / sw))
        small = im.resize((width, height), Image.LANCZOS)

        # 限色：保留 alpha，颜色只取 PALETTE_COLORS 个，去掉过渡色
        rgb = small.convert("RGB").quantize(colors=PALETTE_COLORS, method=Image.MEDIANCUT)
        flat = rgb.convert("RGBA")
        flat.putalpha(small.getchannel("A").point(lambda a: 0 if a < 110 else 255))
        flat.save(out / f"cand_{width}.png")

        preview = flat.resize((DISPLAY_WIDTH, round(DISPLAY_WIDTH * height / width)), Image.NEAREST)
        bg = Image.new("RGBA", preview.size, (20, 14, 22, 255))
        bg.alpha_composite(preview)
        bg.convert("RGB").save(out / f"prev_{width}.png")
        print(f"  {width}x{height} -> cand_{width}.png  preview {preview.size}")


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2], sys.argv[3] if len(sys.argv) > 3 else "flood")
