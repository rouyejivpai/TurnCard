# -*- coding: utf-8 -*-
"""把处理好的原画拷进 Unity 工程。

用法：python install_cards.py
输出：Assets/Game/Art/Cards/Illustration/card_<id>_<side>.png
导入参数与绑定见 README.md 的「第 3 步」。
"""
import glob
import os
import re
import shutil

HERE = os.path.dirname(os.path.abspath(__file__))
BUILD = os.path.abspath(os.path.join(HERE, "..", "_build", "cardart", "final"))
PROJECT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
DST = os.path.join(PROJECT, "Assets", "Game", "Art", "Cards", "Illustration")

PATTERN = re.compile(r"^(\d+)_(front|back)$")


def main():
    os.makedirs(DST, exist_ok=True)
    count = 0
    for src in sorted(glob.glob(os.path.join(BUILD, "*.png"))):
        name = os.path.splitext(os.path.basename(src))[0]
        m = PATTERN.match(name)
        if not m:
            print("skip", name)
            continue
        target = os.path.join(DST, "card_%s_%s.png" % (m.group(1), m.group(2)))
        shutil.copy2(src, target)
        count += 1
        print("installed", os.path.basename(target))
    print("total", count)


if __name__ == "__main__":
    main()
