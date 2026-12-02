# -*- coding: utf-8 -*-
"""批量生成卡面原画：调本机 ChatGPT（codex CLI 的内建 image_gen）。

用法：
    python gen_cards.py                 # 按 spec.json 全量补（已存在的跳过）
    python gen_cards.py 18 19 20        # 只做指定卡号
    python gen_cards.py --retry 18      # 删掉已有重出

产物落在 ../_build/cardart/raw/<id>_<front|back>.png（不进仓库）。
"""
import json
import os
import shutil
import subprocess
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
SPEC = os.path.join(HERE, "spec.json")
RAW = os.path.abspath(os.path.join(HERE, "..", "_build", "cardart", "raw"))
GEN_DIR = os.path.join(os.path.expanduser("~"), ".codex", "generated_images")

def find_codex():
    """定位 Codex CLI：环境变量 > PATH > 已安装的 MSIX 包（版本号会变，不能写死）。"""
    env = os.environ.get("CODEX_EXE")
    if env and os.path.isfile(env):
        return env
    which = shutil.which("codex")
    if which:
        return which
    try:
        out = subprocess.run(
            ["powershell", "-NoProfile", "-Command",
             "(Get-AppxPackage -Name OpenAI.Codex).InstallLocation"],
            capture_output=True, text=True, timeout=30).stdout.strip()
        if out:
            candidate = os.path.join(out, "app", "resources", "codex.exe")
            if os.path.isfile(candidate):
                return candidate
    except Exception:
        pass
    raise SystemExit("找不到 codex.exe：请设置环境变量 CODEX_EXE 指向它")


CODEX = find_codex()
PROJECT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))

TEMPLATE = """使用 image_gen 工具生成一张图片。不要修改任何项目文件，不要运行其他命令。

为卡牌《{name}》绘制一张 108 × 96 像素的低像素原画。采用复古像素画风格，用有限配色、大块像素和清晰剪影表现动作。沿用黑发、简洁服装、青色围巾的主角造型。{action}。背景用一至两块低对比色概括，保持画面简洁。{attack}无文字、无卡框。

画面是单幅横向略宽的方形插画，不要加边框、不要加文字。生成后请用一句话说明图片保存到了哪个文件。
"""

# 安全审核常拦的词，重试时替换
SOFTEN = [
    ("火炮", "青铜色圆筒装置"), ("短刃", "短小的工具"), ("匕首", "工具"),
    ("斩", "挥"), ("杀", "压制"), ("刺", "前冲"), ("血", "墨"),
]


def build_prompt(entry, softened=False):
    action = entry["action"]
    attack = entry.get("attack", "")
    if softened:
        for a, b in SOFTEN:
            action = action.replace(a, b)
            attack = attack.replace(a, b)
    return TEMPLATE.format(name=entry["name"], action=action, attack=attack)


def newest_since(t0):
    best = None
    for root, _, files in os.walk(GEN_DIR):
        for f in files:
            if not f.endswith(".png"):
                continue
            p = os.path.join(root, f)
            try:
                m = os.path.getmtime(p)
            except OSError:
                continue
            if m > t0 and (best is None or m > best[0]):
                best = (m, p)
    return best[1] if best else None


def run_one(key, entry, softened=False):
    target = os.path.join(RAW, "%s.png" % key)
    if os.path.exists(target):
        return "skip"

    # 复用：同一个名字的背面（疲惫 / 深度疲劳…）不需要重新出图，
    # 直接从已生成的同类面拷一份。spec 里写 "reuse": "18_back" 即可。
    reuse = entry.get("reuse")
    if reuse:
        source = os.path.join(RAW, "%s.png" % reuse)
        if os.path.exists(source):
            shutil.copy2(source, target)
            print("REUSE %s  <- %s" % (key, reuse), flush=True)
            return "ok"
        print("REUSE-MISS %s（%s 还不存在，改为单独生成）" % (key, reuse), flush=True)

    t0 = time.time()
    prompt = build_prompt(entry, softened)
    log = os.path.join(RAW, "..", "log_%s%s.txt" % (key, "_soft" if softened else ""))
    with open(log, "w", encoding="utf-8") as fh:
        subprocess.run([CODEX, "exec", "-s", "read-only", "--skip-git-repo-check",
                        "-C", PROJECT, "-"],
                       input=prompt.encode("utf-8"), stdout=fh, stderr=subprocess.STDOUT)
    img = newest_since(t0)
    if img:
        shutil.copy2(img, target)
        print("OK   %s  %ds" % (key, time.time() - t0), flush=True)
        return "ok"
    print("MISS %s" % key, flush=True)
    return "miss"


def main():
    argv = [a for a in sys.argv[1:] if not a.startswith("--")]
    retry = "--retry" in sys.argv
    os.makedirs(RAW, exist_ok=True)
    with open(SPEC, encoding="utf-8") as fh:
        spec = json.load(fh)

    only = set(argv)
    items = []
    for entry in spec:
        key = "%s_%s" % (entry["id"], entry["side"])
        if only and str(entry["id"]) not in only:
            continue
        items.append((key, entry))

    for key, entry in items:
        if retry:
            p = os.path.join(RAW, "%s.png" % key)
            if os.path.exists(p):
                os.remove(p)
        if run_one(key, entry) == "miss":
            run_one(key, entry, softened=True)
    print("done")


if __name__ == "__main__":
    main()
