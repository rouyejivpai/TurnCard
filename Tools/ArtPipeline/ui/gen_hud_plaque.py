"""生成 HUD 用的小底板（九宫格）：暗木色面 + 金边 + 外圈深色。

和主菜单按钮 menu_btn 同一套色板，24×24 设计像素，九宫格边 6。
用法：python gen_hud_plaque.py <输出.png>
"""
import sys

from PIL import Image

# 取自 menu_btn.png 的实际色值
OUTER = (58, 38, 10, 255)
GOLD = (196, 150, 58, 255)
GOLD_HI = (214, 168, 74, 255)
FACE = (62, 30, 21, 255)
INNER = (40, 16, 14, 255)

SIZE = 24


def main(dst):
    im = Image.new("RGBA", (SIZE, SIZE), FACE)
    px = im.load()
    for i in range(SIZE):
        for edge in (
            (i, 0), (i, 1), (i, SIZE - 2), (i, SIZE - 1),
            (0, i), (1, i), (SIZE - 2, i), (SIZE - 1, i),
        ):
            px[edge] = GOLD
    # 外圈深色 + 内圈暗线
    for i in range(SIZE):
        for x, y in ((i, 0), (0, i), (SIZE - 1, i), (i, SIZE - 1)):
            px[x, y] = OUTER
        for x, y in ((i, 2), (2, i), (SIZE - 3, i), (i, SIZE - 3)):
            px[x, y] = INNER
    # 顶边金线提亮一档
    for i in range(1, SIZE - 1):
        px[i, 1] = GOLD_HI

    im.save(dst)
    print(f"{SIZE}x{SIZE} -> {dst}（九宫格边 6）")


if __name__ == "__main__":
    main(sys.argv[1])
