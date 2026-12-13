# -*- coding: utf-8 -*-
"""提交材料合规校验：把 Submission/ 下的产物逐项对着主办方指引过一遍。

指引要点（硬性）：
  作品标题   <= 20 字
  作品图集   1–9 张，16:9，单张 <= 2MB，首张为封面
  作品 Logo  1:1，>= 512x512，不透明底
  演示视频   MP4，<= 95MB
  作品介绍   <= 500 字
  团队介绍   <= 200 字
  开发者想说 <= 200 字（选填）

用法：
  python Tools/ArtPipeline/submission/check_submission.py
退出码 0 表示全部通过，1 表示有不合规项。
"""

from __future__ import annotations

import os
import re
import sys

from PIL import Image

ROOT = r"D:\TurnCard"
SUB = os.path.join(ROOT, "Submission")

MAX_IMAGE = 2 * 1024 * 1024
MAX_VIDEO = 95 * 1024 * 1024
COPY_LIMITS = {
    "01-作品介绍.md": 500,
    "02-团队介绍-待填.md": 200,
}


class Report:
    def __init__(self) -> None:
        self.fails: list[str] = []
        self.notes: list[str] = []

    def ok(self, msg: str) -> None:
        print(f"  [OK]   {msg}")

    def fail(self, msg: str) -> None:
        print(f"  [FAIL] {msg}")
        self.fails.append(msg)

    def note(self, msg: str) -> None:
        print(f"  [--]   {msg}")
        self.notes.append(msg)


def body_text(path: str) -> str:
    """取 markdown 里第一个 --- 之后的正文；没有就整篇算。"""
    with open(path, encoding="utf-8") as f:
        text = f.read()
    parts = re.split(r"^---$", text, flags=re.M)
    body = parts[1] if len(parts) > 1 else text
    return body


def count_chars(text: str) -> int:
    return len(re.sub(r"\s", "", text))


def check_gallery(rep: Report) -> None:
    folder = os.path.join(SUB, "01-gallery")
    print("\n[图集] 01-gallery")
    if not os.path.isdir(folder):
        rep.fail("目录不存在")
        return

    files = sorted(f for f in os.listdir(folder) if f.lower().endswith(".png") and not f.startswith("_"))
    if not 1 <= len(files) <= 9:
        rep.fail(f"数量 {len(files)} 张，要求 1–9 张")
    else:
        rep.ok(f"数量 {len(files)} 张（首张 {files[0]} 为封面）")

    for name in files:
        path = os.path.join(folder, name)
        with Image.open(path) as im:
            w, h = im.size
        size = os.path.getsize(path)
        ratio = w / h
        if abs(ratio - 16 / 9) > 0.005:
            rep.fail(f"{name} 比例 {w}x{h} 不是 16:9")
        elif size > MAX_IMAGE:
            rep.fail(f"{name} {size/1024:.0f}KB 超过 2MB")
        else:
            rep.ok(f"{name} {w}x{h} {size/1024:.0f}KB")


def check_logo(rep: Report) -> None:
    folder = os.path.join(SUB, "02-logo")
    print("\n[Logo] 02-logo")
    if not os.path.isdir(folder):
        rep.fail("目录不存在")
        return

    files = sorted(f for f in os.listdir(folder) if f.lower().endswith(".png") and not f.startswith("_"))
    if not files:
        rep.fail("没有 PNG")
        return

    for name in files:
        path = os.path.join(folder, name)
        with Image.open(path) as im:
            w, h = im.size
            has_alpha = im.mode in ("RGBA", "LA") and im.getextrema()[-1][0] < 255
        if w != h:
            rep.fail(f"{name} {w}x{h} 不是 1:1")
        elif w < 512:
            rep.fail(f"{name} {w}x{h} 小于 512")
        elif has_alpha:
            rep.fail(f"{name} 带透明底（转 JPG 会变黑）")
        else:
            rep.ok(f"{name} {w}x{h} 不透明")


def check_video(rep: Report) -> None:
    folder = os.path.join(SUB, "03-video")
    print("\n[视频] 03-video")
    if not os.path.isdir(folder):
        rep.fail("目录不存在")
        return

    files = [f for f in os.listdir(folder) if f.lower().endswith(".mp4")]
    if not files:
        rep.note("还没有视频——这是当前最大的缺口，见 README 的「缺口」一节")
        return

    for name in files:
        size = os.path.getsize(os.path.join(folder, name))
        if size > MAX_VIDEO:
            rep.fail(f"{name} {size/1048576:.1f}MB 超过 95MB")
        else:
            rep.ok(f"{name} {size/1048576:.1f}MB")


def check_copy(rep: Report) -> None:
    folder = os.path.join(SUB, "05-copy")
    print("\n[文字] 05-copy")
    if not os.path.isdir(folder):
        rep.fail("目录不存在")
        return

    for name, limit in COPY_LIMITS.items():
        path = os.path.join(folder, name)
        if not os.path.isfile(path):
            rep.fail(f"{name} 缺失")
            continue
        n = count_chars(body_text(path))
        if n > limit:
            rep.fail(f"{name} {n} 字，超过 {limit}")
        else:
            rep.ok(f"{name} {n} 字 / {limit}")

    # 开发者想说有两稿，单独按每稿算
    note = os.path.join(folder, "03-开发者想说.md")
    if os.path.isfile(note):
        with open(note, encoding="utf-8") as f:
            text = f.read()
        for m in re.finditer(r"^## 稿 ([AB])（[^）]*）\n(.*?)(?=^## |\Z)", text, flags=re.M | re.S):
            label, chunk = m.group(1), m.group(2)
            n = count_chars(chunk)
            if n > 200:
                rep.fail(f"开发者想说的话稿 {label} {n} 字，超过 200")
            else:
                rep.ok(f"开发者想说的话稿 {label} {n} 字 / 200")
    else:
        rep.fail("03-开发者想说.md 缺失")


def check_build(rep: Report) -> None:
    folder = os.path.join(SUB, "04-build")
    print("\n[包体] 04-build")
    if not os.path.isdir(folder):
        rep.fail("目录不存在")
        return

    entries = [f for f in os.listdir(folder)
               if not f.startswith(".") and not f.lower().endswith(".md")]
    if not entries:
        rep.note("还没有包体/链接——构建成功的话 zip 会在这里，网盘链接写进 link.md")
        return

    for name in entries:
        size = os.path.getsize(os.path.join(folder, name))
        if name.lower().endswith(".zip") and size > 5 * 1024**3:
            rep.fail(f"{name} 超过 5GB，需勾选体积确认项")
        else:
            rep.ok(f"{name} {size/1048576:.1f}MB")


def main() -> int:
    print("=" * 64)
    print("21天游戏开发挑战 · 提交材料合规校验")
    print(f"目录：{SUB}")
    print("=" * 64)

    rep = Report()
    for fn in (check_gallery, check_logo, check_video, check_build, check_copy):
        fn(rep)

    print("\n" + "=" * 64)
    if rep.fails:
        print(f"结果：{len(rep.fails)} 项不合规")
        for f in rep.fails:
            print("  - " + f)
        return 1

    print(f"结果：全部合规（{len(rep.notes)} 项提醒）")
    for n in rep.notes:
        print("  - " + n)
    return 0


if __name__ == "__main__":
    sys.exit(main())
