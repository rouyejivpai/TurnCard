"""把品红底的 GPT 像素原图处理成项目用的小件（抠图 + 裁边 + 居中缩放）。

用法：
    python prep_keyed_asset.py <原图> <输出名> <宽> <高> [--pad 0]

处理：品红底抠成透明 → 裁到内容边界 → 等比缩放到目标框内（最近邻）
      → 居中贴到目标尺寸的透明画布上 → 输出到 Resources/Art/UI/Flow/
"""
import os
import sys

from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
OUT = os.path.join(ROOT, "Assets", "Game", "Resources", "Art", "UI", "Flow")
PREVIEW = os.path.join(ROOT, "obj", "ui_preview")

KEY_MIN = (200, 0, 200)
KEY_MAX = (255, 60, 255)


def is_key(px):
    r, g, b = px[0], px[1], px[2]
    return r >= KEY_MIN[0] and g <= KEY_MAX[1] and b >= KEY_MIN[2]


def main():
    if len(sys.argv) < 5:
        print(__doc__)
        return 1

    src, name = sys.argv[1], sys.argv[2]
    target_w, target_h = int(sys.argv[3]), int(sys.argv[4])
    pad = 0
    if "--pad" in sys.argv:
        pad = int(sys.argv[sys.argv.index("--pad") + 1])

    im = Image.open(src).convert("RGBA")
    w, h = im.size
    px = im.load()

    # 品红抠成透明
    for y in range(h):
        for x in range(w):
            if is_key(px[x, y]):
                px[x, y] = (0, 0, 0, 0)

    bbox = im.getbbox()
    if bbox is None:
        print("整张图都被抠掉了，检查键色阈值")
        return 2
    im = im.crop(bbox)

    box_w = max(1, target_w - pad * 2)
    box_h = max(1, target_h - pad * 2)
    scale = min(box_w / im.width, box_h / im.height)
    new_size = (max(1, round(im.width * scale)), max(1, round(im.height * scale)))
    im = im.resize(new_size, Image.NEAREST)

    canvas = Image.new("RGBA", (target_w, target_h), (0, 0, 0, 0))
    canvas.paste(im, ((target_w - new_size[0]) // 2, (target_h - new_size[1]) // 2), im)

    # 限色（保留 alpha 边缘）
    rgb = canvas.convert("RGB").quantize(colors=32, method=Image.MEDIANCUT,
                                         dither=Image.NONE).convert("RGB")
    out = Image.new("RGBA", canvas.size)
    out.paste(rgb, (0, 0), canvas.split()[3])

    os.makedirs(OUT, exist_ok=True)
    out_path = os.path.join(OUT, name + ".png")
    out.save(out_path)

    os.makedirs(PREVIEW, exist_ok=True)
    out.resize((target_w * 3, target_h * 3), Image.NEAREST).save(
        os.path.join(PREVIEW, name + ".png"))

    print("saved", out_path, out.size, "内容框", bbox)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
