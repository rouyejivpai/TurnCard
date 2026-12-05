"""把 GPT 出的品红底原片压成游戏用的低像素素材。

用法：
  python prep_gpt_asset.py <src.png> <out.png> <宽> <高> [选项]

选项：
  --colors N     限色数量，默认 32（0 = 不限色）
  --alpha T      alpha 二值化阈值，默认 110
  --no-trim      不按内容裁边（背景类整幅图用）
  --stretch      拉满目标尺寸（背景类）；默认是等比塞进去
  --anchor A     等比模式下的对齐：bottom(默认) / center / top
  --erode N      alpha 向内收 N 像素，默认 1（去掉品红混色留下的粉色描边）
  --preview N    额外出一张 N 倍最近邻预览，默认 6（0 = 不出）

做的事：去品红 -> （裁边）-> BOX 降采样 -> 限色 -> alpha 二值化。
降采样一律用 BOX（按格子求均值），不用 LANCZOS —— 像素画缩到设计网格时，
BOX 等于「一格一票」，边缘不会糊出过渡色。

默认**等比**：立绘从原片裁完通常比目标画布瘦，硬拉伸会把人物压扁，
所以按较小的一边缩放、再贴着画布底边居中放（脚踩地）。
"""
import sys
from pathlib import Path

from PIL import Image, ImageFilter


def is_magenta(px, tol=70):
    r, g, b = px[0], px[1], px[2]
    # 品红：红蓝高、绿低，且红蓝都比绿高出一截
    return r >= 120 and b >= 120 and g <= 140 and (min(r, b) - g) >= tol


def key_magenta(im, tol=70):
    px = im.load()
    w, h = im.size
    for y in range(h):
        for x in range(w):
            p = px[x, y]
            if is_magenta(p, tol):
                px[x, y] = (p[0], p[1], p[2], 0)
    return im


def despeckle_alpha(im, alpha_cut, erode=0):
    a = im.getchannel("A").point(lambda v: 255 if v >= alpha_cut else 0)
    if erode > 0:
        # 品红和主体混出来的过渡像素在二值化后会变成一圈粉边，
        # 把 alpha 向内收 1 像素直接切掉；比按颜色猜描边稳。
        for _ in range(erode):
            a = a.filter(ImageFilter.MinFilter(3))
    im.putalpha(a)
    return im


def main():
    args = sys.argv[1:]
    if len(args) < 4:
        print(__doc__)
        raise SystemExit(1)

    src, out = Path(args[0]), Path(args[1])
    tw, th = int(args[2]), int(args[3])

    colors, alpha_cut, trim, preview = 32, 110, True, 6
    stretch, anchor, erode = False, "bottom", 1
    i = 4
    while i < len(args):
        a = args[i]
        if a == "--colors":
            colors = int(args[i + 1]); i += 2
        elif a == "--alpha":
            alpha_cut = int(args[i + 1]); i += 2
        elif a == "--no-trim":
            trim = False; i += 1
        elif a == "--stretch":
            stretch = True; i += 1
        elif a == "--anchor":
            anchor = args[i + 1]; i += 2
        elif a == "--erode":
            erode = int(args[i + 1]); i += 2
        elif a == "--preview":
            preview = int(args[i + 1]); i += 2
        else:
            print(f"未知参数 {a}")
            raise SystemExit(1)

    im = Image.open(src).convert("RGBA")
    im = key_magenta(im)
    if trim:
        box = im.getbbox()
        if box:
            im = im.crop(box)

    sw, sh = im.size

    if stretch:
        im = im.resize((tw, th), Image.BOX)
    else:
        # 等比缩放：按较小的比例缩，缩完贴到目标画布的底边/中心，不拉变形
        scale = min(tw / sw, th / sh)
        nw, nh = max(1, round(sw * scale)), max(1, round(sh * scale))
        small = im.resize((nw, nh), Image.BOX)
        canvas = Image.new("RGBA", (tw, th), (0, 0, 0, 0))
        x = (tw - nw) // 2
        if anchor == "top":
            y = 0
        elif anchor == "center":
            y = (th - nh) // 2
        else:
            y = th - nh
        canvas.alpha_composite(small, (x, y))
        im = canvas

    im = despeckle_alpha(im, alpha_cut, erode)

    if colors > 0:
        rgb = im.convert("RGB").quantize(colors=colors, method=Image.MEDIANCUT)
        flat = rgb.convert("RGBA")
        flat.putalpha(im.getchannel("A"))
        im = flat

    out.parent.mkdir(parents=True, exist_ok=True)
    im.save(out)
    print(f"{src.name} {sw}x{sh} -> {out} {tw}x{th} (colors={colors}, alpha>={alpha_cut})")

    if preview > 0:
        big = im.resize((tw * preview, th * preview), Image.NEAREST)
        bg = Image.new("RGBA", big.size, (24, 18, 30, 255))
        bg.alpha_composite(big)
        pv = out.with_name(out.stem + "_preview.png")
        bg.convert("RGB").save(pv)
        print(f"  preview {preview}x -> {pv}")


if __name__ == "__main__":
    main()
