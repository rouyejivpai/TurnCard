# AGENTS.md

本仓库的开发约定。任何在本仓库工作的 Agent 都应先读这一页。

## 分支策略（2026-12 起）

| 分支 | 用途 | 谁能提交 |
| --- | --- | --- |
| `dev/hhb1210` | **当前开发分支**，本会话所有改动都在这里 | 我（Agent / hhb1210） |
| `main` | 伙伴的主干分支 | 伙伴 |
| `sync/collab-snapshot` | 2026-12-06 协作者快照，仅本地存档 | — |
| `archive/main-20261207-pre-collab-sync` | 远端历史存档 | — |

规则：

1. **日常开发一律在 `dev/hhb1210`**，不要直接在 `main` 上提交。
2. 本地 `main` 只作为远端镜像：`git fetch origin && git reset --hard origin/main`，不要在上面写代码。
3. 需要伙伴的新内容时：`git fetch origin && git merge origin/main`（在 `dev/hhb1210` 上合并，别反向操作）。
4. 推送用 SSH：`git push git@github.com:rouyejivpai/TurnCard.git dev/hhb1210`
   （本机 HTTPS 时通时断，SSH 更稳；`origin` 的 URL 仍是 HTTPS，直接用显式地址最省事）。

## 数据表纪律（重要）

`DataTables/*.xlsx` 是**二进制**，git 无法自动合并；`Assets/Resources/BattleContent.asset` 和
`DataTables/.generated.json` 是**全局聚合**，任何一方改过数据表都会冲突。

1. 并行开发期间，数据表尽量**单一所有者**或**按表分工**，避免双方同时改同一个 xlsx。
2. 提交时，`xlsx` + 重新生成的 `.asset` + `.generated.json` **必须在同一个提交里**，
   不要拆开，否则对方一 fetch 就是坏状态。
3. 合并冲突时的处理：xlsx 取需要的一边 → 跑一次 `Tools/TurnCard/数据表/生成 SO` →
   生成物全部采用重跑结果。**不要手工编辑 `.asset` 去解决冲突。**
4. 改了 C# 里的枚举/字段后，必须**先编译**，再跑「生成 SO」，否则导入器会按旧枚举写数据。

## 常用命令

| 用途 | 操作 |
| --- | --- |
| 生成数据资产 | 菜单 `Tools/TurnCard/数据表/生成 SO` |
| 怪物机制回归 | `TurnCard.EditorTools.MonsterMechanicsTest.Run()` |
| Buff 冒烟 | `TurnCard.EditorTools.BuffSmokeTest.Run()` |
| 敌人全量模拟战斗（46 场） | 菜单 `Tools/TurnCard/测试/敌人全量模拟战斗` |
| 美术：换界面背景 | `pwsh -File Tools/ArtPipeline/ui/gpt_screen_bg.ps1`（需 codex 登录） |

## 美术约定

- 像素图统一：`Filter Mode = Point`、`Texture Compression = None`、`Sprite (2D and UI)`。
- 全屏背景规格 **418×235**（`Resources/Art/UI/Flow/`），GPT 原图放 `ArtSource/`。
- 后处理脚本在 `Tools/ArtPipeline/ui/`，`prep_screen_bg.py` 负责裁 16:9 → 418×235 → 限色。
