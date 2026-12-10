# 牌盒 / 按钮 GPT 出图记录（2026-12-11）

codex（ChatGPT `image_gen`）当天的全部尝试，按时间顺序重命名，方便回溯。

原始文件在 `C:\Users\15335\.codex\generated_images\<session-guid>\exec-<guid>.png`，
这个目录是复制出来的归档（原目录是临时产物，随时可能被清理）。

| 文件 | 说明 | 原始 session | 原始文件名 |
| --- | --- | --- | --- |
| `01_测试_木箱_0020.png` | 第一张测试图（像素木箱，品红底） | `01a260c0-7600-76a3-a58e-9baec0bc0863` | `exec-63978466-9175-46ea-889b-e2cb91ed7cdf.png` |
| `02_测试_木箱_0028.png` | 第二次测试（木箱，品红底） | `01a260c6-6215-7190-817b-5160444b0a03` | `exec-03752ed4-5211-4bf5-b170-7a2e9fae1076.png` |
| `03_牌盒A_透视正确_0031.png` | ★ 最终采用：微俯视、箱内露出红色卡背 | `01a260c9-5e02-74a3-a2eb-c80305039cea` | `exec-267dbbd8-e843-4660-968f-4a740d0aeeac.png` |
| `04_牌盒B_蓝卡背_0035.png` | 蓝卡背版本（未采用，后改为换色派生） | `01a260cc-c2f1-7c42-a2e9-bb837a4cb1fe` | `exec-3384c462-c157-4bc7-9ede-8356b36b1893.png` |
| `05_绿色按钮_0038.png` | ★ 最终采用：绿色凹凸按钮 | `01a260cf-ddd3-7133-b41d-2d7264b07096` | `exec-b7db6791-0784-4490-a6a2-d7fd25470a35.png` |
| `06_敞口空箱_太斜_0054.png` | 敞口空箱，3/4 俯视（透视太斜，未采用） | `01a260de-441e-70f0-b02e-d98d9a53d8fb` | `exec-0154f727-edec-4516-a6f8-fdb8846eae53.png` |
| `07_敞口带牌_太斜_0112.png` | 敞口+卡牌，3/4 俯视（透视太斜，未采用） | `01a260ee-f02a-75b1-bfc3-2352c8b7dd65` | `exec-6b97cef0-b386-4853-bc32-54532d7b5181.png` |
| `08_正面平视_0124.png` | 纯正面平视（看不到箱内，未采用） | `01a260f9-98e6-7692-b0b3-d122b650b7bf` | `exec-bc577fd3-1ba3-4149-bd05-62253ac78d4f.png` |

文件名里的数字是生成时刻（HHmm）。

## 最终采用

- 牌盒：`03_牌盒A_透视正确_0031.png`
  → `Tools/ArtPipeline/ui/prep_keyed_asset.py` 抠品红 / 裁边 / 缩到高度 56 / 限 16 色
  → `Assets/Game/Resources/Art/UI/Flow/deck_box_1.png`（红卡背）
  → 换色派生（只改卡背红→蓝）→ `deck_box_2.png`（蓝卡背）
- 按钮：`05_绿色按钮_0038.png` → `btn_green.png`
  → 沿 alpha 边缘叠金色描边 → `btn_green_hover.png`
