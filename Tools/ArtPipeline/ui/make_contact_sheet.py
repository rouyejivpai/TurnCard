"""把 obj/art_preview/ 下的一组 *_preview.png 拼成一张审阅用联络图。

用法：
  python make_contact_sheet.py <目录> <输出.png> [每行几张] [格子边长]

按文件名排序，每个格子等比塞进方格、下方写文件名。
"""
import sys
from pathlib import Path

from PIL import Image, ImageDraw

BG = (18, 14, 22, 255)
LABEL = (210, 200, 220, 255)


def main():
    src = Path(sys.argv[1])
    out = Path(sys.argv[2])
    cols = int(sys.argv[3]) if len(sys.argv) > 3 else 3
    cell = int(sys.argv[4]) if len(sys.argv) > 4 else 420

    files = sorted(p for p in src.glob("*_preview.png"))
    if not files:
        print("no *_preview.png found in", src)
        raise SystemExit(1)

    pad, label_h = 18, 26
    rows = (len(files) + cols - 1) // cols
    sheet = Image.new("RGBA", (cols * (cell + pad) + pad,
                              rows * (cell + pad + label_h) + pad), BG)
    draw = ImageDraw.Draw(sheet)

    for i, p in enumerate(files):
        im = Image.open(p).convert("RGBA")
        im.thumbnail((cell, cell), Image.NEAREST)
        r, c = divmod(i, cols)
        x = pad + c * (cell + pad) + (cell - im.width) // 2
        y = pad + r * (cell + pad + label_h) + (cell - im.height) // 2
        sheet.alpha_composite(im, (x, y))
        draw.text((pad + c * (cell + pad) + 4,
                   pad + r * (cell + pad + label_h) + cell + 4),
                  p.name.replace("_preview", ""), fill=LABEL)

    out.parent.mkdir(parents=True, exist_ok=True)
    sheet.convert("RGB").save(out)
    print(f"{len(files)} items -> {out} {sheet.width}x{sheet.height}")


if __name__ == "__main__":
    main()
