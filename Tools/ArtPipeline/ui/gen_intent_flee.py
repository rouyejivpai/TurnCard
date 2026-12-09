"""逃跑意图图标：35x35，和 intent_stun / intent_summon 同一规格。

风格沿用 `gen_intent_summon.py`：平涂剪影 + 1px 深色描边（INK），
一个主色 + 一个高光色，透明背景。内容为「侧身奔跑的小人 + 身后速度线」。

输出：Resources/Art/UI/enemy/intent_flee.png（35x35，Point 过滤）
预览：obj/ui_preview/intent_flee.png

用法：
    python Tools/ArtPipeline/ui/gen_intent_flee.py
"""
import os
import shutil

from PIL import Image, ImageDraw

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
ICON_DIR = os.path.join(ROOT, "Assets", "Game", "Resources", "Art", "UI", "enemy")
PREVIEW_DIR = os.path.join(ROOT, "obj", "ui_preview")
TEMPLATE_META = os.path.join(ICON_DIR, "intent_stun.png.meta")

SIZE = 35

INK = (28, 17, 14, 255)
AMBER = (240, 176, 80, 255)
AMBER_HI = (255, 226, 168, 255)
AMBER_DK = (176, 108, 36, 255)


def transparent(w, h):
    return Image.new("RGBA", (w, h), (0, 0, 0, 0))


def draw_limb(d, points, width, color):
    """画一条粗线（肢体）；先深色描边再由调用方描细一档的主色。"""
    d.line(points, fill=color, width=width, joint="curve")


def make_flee():
    im = transparent(SIZE, SIZE)
    d = ImageDraw.Draw(im)

    # 速度线（左侧三根短横线，越靠左越淡）
    for y, x0, x1 in ((12, 3, 9), (18, 1, 8), (24, 4, 10)):
        d.line([(x0, y), (x1, y)], fill=INK, width=3)
        d.line([(x0, y), (x1, y)], fill=AMBER_DK, width=1)

    # 躯干（前倾）
    torso = [(19, 13), (22, 19)]
    # 头（小一号，和躯干留出脖子）
    head = [(24, 7), (27, 7), (27, 10), (24, 10)]
    # 前臂 / 后臂
    arm_front = [(22, 15), (27, 12)]
    arm_back = [(19, 16), (14, 19)]
    # 前腿 / 后腿（迈步，两条腿分开）
    leg_front = [(22, 20), (26, 25), (26, 30)]
    leg_back = [(20, 20), (15, 24), (11, 27)]

    limbs = [torso, arm_front, arm_back, leg_front, leg_back]

    # 先整体描边（INK，宽 4），再填主色（AMBER，宽 2）
    for pts in limbs:
        draw_limb(d, pts, 4, INK)

    d.rectangle((head[0][0] - 1, head[0][1] - 1, head[2][0] + 1, head[2][1] + 1), fill=INK)

    for pts in limbs:
        draw_limb(d, pts, 2, AMBER)

    d.rectangle((head[0][0], head[0][1], head[2][0], head[2][1]), fill=AMBER)

    # 高光：躯干上沿 + 头部左上角
    d.line([(20, 14), (21, 17)], fill=AMBER_HI, width=1)
    d.point((25, 8), fill=AMBER_HI)
    d.point((26, 8), fill=AMBER_HI)

    return im


def main():
    im = make_flee()
    out = os.path.join(ICON_DIR, "intent_flee.png")
    im.save(out)

    meta = out + ".meta"
    if not os.path.exists(meta) and os.path.exists(TEMPLATE_META):
        shutil.copyfile(TEMPLATE_META, meta)

    os.makedirs(PREVIEW_DIR, exist_ok=True)
    big = im.resize((SIZE * 8, SIZE * 8), Image.NEAREST)
    big.save(os.path.join(PREVIEW_DIR, "intent_flee.png"))
    print("saved", out)


if __name__ == "__main__":
    main()
