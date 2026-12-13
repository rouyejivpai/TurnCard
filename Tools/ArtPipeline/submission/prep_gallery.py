# -*- coding: utf-8 -*-
"""把 Submission/_raw 里的原始截图整理成提交图集。

规则（来自主办方指引）：
  - 1–9 张，16:9，单张 <= 2MB
  - 第 1 张即封面

做法：
  - 原始截图是 2560x1440，正好 16:9，默认不动分辨率（像素图不做缩放，避免发糊）；
  - 只有超过体积上限的才退到 1920x1080（仍然是精确 16:9）；
  - 按 ORDER 重命名成 01-xx 前缀，上传顺序可控。
"""

from __future__ import annotations

import os
import shutil

from PIL import Image

ROOT = r"D:\TurnCard"
RAW_DIR = os.path.join(ROOT, r"Submission\_raw")
OUT_DIR = os.path.join(ROOT, r"Submission\01-gallery")

LIMIT_BYTES = 2 * 1024 * 1024        # 主办方上限 2MB
SAFE_BYTES = 1_900_000               # 留 5% 余量，避免按十进制 MB 判超
FALLBACK = (1920, 1080)

# 上传顺序：序号 → (原始文件名, 成品文件名, 画面说明)
ORDER = [
    ("r05_battle_boss", "01-首领战-麦克白", "首领战：手牌 + 双形态首领 + 意图"),
    ("r04_battle_elite", "02-双精英战斗", "双精英战：多敌人布局"),
    ("r06_shop", "03-商店", "商店：货架 + 金币 + 卡牌价格"),
    ("r03_route", "04-选关", "选关：普通 / 精英 / 剧本卡三选一"),
    ("r08_reward", "05-胜利奖励", "战斗胜利后的三选一卡牌奖励"),
    ("r07_rest", "06-火堆", "火堆：休息 / 升级二选一"),
    ("r02_codex", "07-卡牌图鉴", "卡牌图鉴：全部卡面一览"),
    ("r09_victory", "08-通关结算", "通关结算页"),
    ("r01_title", "09-标题", "主菜单标题画面"),
]


def ratio_ok(w: int, h: int) -> bool:
    return abs(w / h - 16 / 9) < 0.005


def main() -> None:
    if not os.path.isdir(RAW_DIR):
        raise SystemExit(f"找不到原始截图目录：{RAW_DIR}")

    os.makedirs(OUT_DIR, exist_ok=True)
    for old in os.listdir(OUT_DIR):
        if old.lower().endswith(".png") and not old.startswith("_"):
            os.remove(os.path.join(OUT_DIR, old))

    rows = []
    for index, (raw_name, final_name, note) in enumerate(ORDER, start=1):
        src = os.path.join(RAW_DIR, raw_name + ".png")
        if not os.path.isfile(src):
            rows.append((final_name, "MISSING", "-", "-", "-", note))
            continue

        dst = os.path.join(OUT_DIR, final_name + ".png")
        size = os.path.getsize(src)

        if size > SAFE_BYTES:
            img = Image.open(src).convert("RGB")
            img = img.resize(FALLBACK, Image.LANCZOS)
            img.save(dst, "PNG", optimize=True)
            action = f"缩到 {FALLBACK[0]}x{FALLBACK[1]}"
        else:
            shutil.copyfile(src, dst)
            action = "原样"

        img = Image.open(dst)
        w, h = img.size
        b = os.path.getsize(dst)
        ok = ratio_ok(w, h) and b <= LIMIT_BYTES
        rows.append((os.path.basename(dst), f"{w}x{h}", f"{b/1024:.1f}KB",
                     "16:9" if ratio_ok(w, h) else "BAD-RATIO",
                     "OK" if ok else "FAIL", action))

    print(f"{'文件':42s} {'尺寸':12s} {'体积':>10s} {'比例':9s} {'判定':5s} 处理")
    print("-" * 108)
    for r in rows:
        print(f"{r[0]:42s} {r[1]:12s} {r[2]:>10s} {r[3]:9s} {r[4]:5s} {r[5]}")

    bad = [r for r in rows if r[4] != "OK"]
    print("-" * 108)
    print(f"共 {len(rows)} 张，不合规 {len(bad)} 张")
    if bad:
        raise SystemExit(1)


if __name__ == "__main__":
    main()
