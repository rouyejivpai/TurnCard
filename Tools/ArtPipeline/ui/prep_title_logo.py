"""把 GPT 出的标题图去掉品红底、裁掉留白、按 0.5 倍缩到像素基准。

用法：python prep_title_logo.py <src.png> <dst.png>
"""
import sys
from collections import deque

from PIL import Image

MAGENTA_MIN_RB = 140   # r、b 都要够亮
MAGENTA_MAX_G = 120    # g 要够暗
MAGENTA_LEAN = 80      # min(r,b) - g 超过它就算品红倾向


def is_magenta(px):
    r, g, b = px[0], px[1], px[2]
    return r >= MAGENTA_MIN_RB and b >= MAGENTA_MIN_RB and g <= MAGENTA_MAX_G and (min(r, b) - g) >= MAGENTA_LEAN


def main(src, dst):
    im = Image.open(src).convert("RGBA")
    w, h = im.size
    px = im.load()

    # 从四边所有品红像素做洪泛，只去掉与画面外相连的底，不误伤画面里的红色装饰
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

    keyed = 0
    for y in range(h):
        row = y * w
        for x in range(w):
            if outside[row + x]:
                r, g, b, _ = px[x, y]
                px[x, y] = (r, g, b, 0)
                keyed += 1

    # 边缘残留的品红半透明过渡：贴着透明区的品红倾向像素也抠掉
    fringe = 0
    for y in range(h):
        for x in range(w):
            if outside[y * w + x]:
                continue
            r, g, b, a = px[x, y]
            if (min(r, b) - g) >= 45:
                touching = False
                for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                    if 0 <= nx < w and 0 <= ny < h and outside[ny * w + nx]:
                        touching = True
                        break
                if touching:
                    px[x, y] = (r, g, b, 0)
                    outside[y * w + x] = 1
                    fringe += 1

    bbox = im.getbbox()
    trimmed = im.crop(bbox)
    tw, th = trimmed.size

    # 0.5 倍：2172x724 -> 1086x362，正好是整数倍，落回「2 倍像素基准」
    nw, nh = tw // 2, th // 2
    small = trimmed.resize((nw, nh), Image.LANCZOS)
    small.save(dst)

    print(f"src {w}x{h} keyed={keyed} fringe={fringe}")
    print(f"trim {tw}x{th} bbox={bbox}")
    print(f"out  {nw}x{nh} -> {dst}")


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
