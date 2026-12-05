"""把主菜单背景里那块金框（含四角向外延伸的细金线）抹掉，留一块干净暗区。

用法：python remove_menu_frame.py <src.png> <dst.png> [L R T B]
不传坐标时用 1672×941 那张的实测值（404 1267 350 858）。

做法：
1. 只看舞台中部（x 280–1400、y 300–890）的暖金像素
2. 其中「长条」才算线条：行内连续 ≥25px 或列内连续 ≥25px —— 这样纸屑不会被误伤
3. 再加上框线本体附近的整条带子（框有软边和暗影，光靠颜色认不全）
4. 填充用大半径高斯模糊场：线条/边框面积占比极小，模糊后基本就是周围底色，
   而背景本身是缓变的渐变，所以抹完看不出补丁（试过按方向插值，在角上两个方向都太远）
"""
import sys

import numpy as np
from PIL import Image, ImageFilter

FRAME = (404, 1267, 350, 858)
ROI = (280, 1400, 300, 890)     # 1672×941 基准图上的舞台中部
MIN_RUN = 25
BLUR_RADIUS = 26


def _scan(flat, n, keep):
    out = flat.copy()
    for i in range(flat.shape[0]):
        row = flat[i]
        j = 0
        while j < n:
            if not row[j]:
                j += 1
                continue
            k = j
            while k < n and row[k]:
                k += 1
            out[i, j:k] = keep(k - j)
            j = k
    return out


def long_runs(mask, axis, min_run=MIN_RUN):
    """只保留该轴方向连续长度 >= min_run 的掩码像素。"""
    m = np.moveaxis(mask, axis, -1)
    flat = m.reshape(-1, m.shape[-1]).astype(bool)
    kept = _scan(flat, flat.shape[1], lambda n: n >= min_run)
    return np.moveaxis(kept.reshape(m.shape), -1, axis)


def dilate(mask, steps):
    m = mask.copy()
    for _ in range(steps):
        g = m.copy()
        g[1:, :] |= m[:-1, :]
        g[:-1, :] |= m[1:, :]
        g[:, 1:] |= m[:, :-1]
        g[:, :-1] |= m[:, 1:]
        m = g
    return m


def main(src, dst, frame=None):
    im = Image.open(src).convert("RGB")
    a = np.asarray(im).astype(np.float32)
    h, w, _ = a.shape

    L, R, T, B = frame or FRAME
    x0, x1, y0, y1 = ROI
    if frame is None:
        sx, sy = w / 1672, h / 941
        L, R, T, B = int(L * sx), int(R * sx), int(T * sy), int(B * sy)
        x0, x1, y0, y1 = int(x0 * sx), int(x1 * sx), int(y0 * sy), int(y1 * sy)

    r, g, b = a[:, :, 0], a[:, :, 1], a[:, :, 2]
    gold = (r > 140) & (g > 90) & (b < 145) & (g < r - 12)

    roi = np.zeros((h, w), bool)
    roi[y0:y1, x0:x1] = True

    lines = (long_runs(gold, 1) | long_runs(gold, 0)) & roi

    # 框线本体：整条带子（框有软边、暗影，颜色判不全）
    t = 10
    band = np.zeros((h, w), bool)
    band[max(0, T - t):B + t, max(0, L - t):L + t] = True
    band[max(0, T - t):B + t, R - t:R + t] = True
    band[max(0, T - t):T + t, L - t:R + t] = True
    band[B - t:B + t, L - t:R + t] = True

    # 四角向外延伸的细金线：靠颜色判会漏掉它变暗的左／右段，干脆把那段空带整条盖掉
    # （那里只有背景和这条线，没有任何画面内容）
    for yy in (T, B):
        band[max(0, yy - 7):yy + 8, max(0, L - 170):L + 14] = True
        band[max(0, yy - 7):yy + 8, R - 14:min(w, R + 170)] = True

    # 细金线自带一圈暗描边，只按金色判会留下暗线，所以线条多扩几像素
    mask = dilate(band, 3) | dilate(lines, 6)

    work = a.copy()
    work[mask] = _smooth_field(a, mask)[mask]

    Image.fromarray(work.clip(0, 255).astype(np.uint8)).save(dst)
    print(f"{w}x{h} frame {L},{T}..{R},{B}  masked {int(mask.sum())} px -> {dst}")


def _smooth_field(a, mask, block=8, passes=64):
    """金字塔填充：8×8 分块均值（只用未掩码像素）→ 补掉空块 → 双三次放大回全图。

    这样补出来的值在掩码边界上和原图连续，不会像直接模糊那样出现明显色块。
    """
    h, w, _ = a.shape
    bh, bw = (h + block - 1) // block, (w + block - 1) // block
    ph, pw = bh * block, bw * block

    pad_a = np.zeros((ph, pw, 3), np.float32)
    pad_a[:h, :w] = a
    pad_m = np.ones((ph, pw), bool)
    pad_m[:h, :w] = mask

    valid = ~pad_m
    sums = (pad_a * valid[:, :, None]).reshape(bh, block, bw, block, 3).sum(axis=(1, 3))
    counts = valid.reshape(bh, block, bw, block).sum(axis=(1, 3))

    field = np.zeros((bh, bw, 3), np.float32)
    have = counts > 0
    field[have] = sums[have] / counts[have][:, None]

    # 空块用邻居均值反复填平
    known = have.copy()
    for _ in range(passes):
        if known.all():
            break
        acc = np.zeros_like(field)
        cnt = np.zeros((bh, bw), np.float32)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            sh = np.roll(np.roll(field, dy, axis=0), dx, axis=1)
            shk = np.roll(np.roll(known, dy, axis=0), dx, axis=1)
            acc += sh * shk[:, :, None]
            cnt += shk
        fill = (~known) & (cnt > 0)
        field[fill] = acc[fill] / cnt[fill][:, None]
        known |= fill

    small = Image.fromarray(field.clip(0, 255).astype(np.uint8))
    return np.asarray(small.resize((w, h), Image.BICUBIC)).astype(np.float32)


if __name__ == "__main__":
    args = sys.argv[1:]
    box = tuple(int(v) for v in args[2:6]) if len(args) >= 6 else None
    main(args[0], args[1], box)
