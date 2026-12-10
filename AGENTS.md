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

## 数据纪律（2026-12 起：Excel 层已废弃）

**唯一数据源**：`Assets/Game/Data/Generated/**` 下的 ScriptableObject 资产。
运行时只读聚合文件 `Assets/Resources/BattleContent.asset`。

- 改数据：用**设计者模式**（`Tools/TurnCard/…` 或开发者模式里的入口）或直接在 Inspector 改资产，保存即生效。
- `DataTables/*.xlsx` 只是历史存档，**不要再拿它覆盖资产**；旧的「生成 SO」菜单与导入器已删除。
- 在 Inspector 里手工**新增/删除**过资产后，跑一次菜单 **Tools/TurnCard/数据/重建 BattleContent**
  重新聚合（设计者保存会自动刷新，不用手动跑）。
- `BattleContent.asset` 仍是全局聚合：并行开发时若双方都改了数据，合并后必须重跑一次重建。
- 提交数据改动时，资产与 `BattleContent.asset` 要放在**同一个提交**里，否则对方一 fetch 就是缺数据的坏状态。

## 常用命令

| 用途 | 操作 |
| --- | --- |
| 重建数据聚合 | 菜单 `Tools/TurnCard/数据/重建 BattleContent` |
| 怪物机制回归 | `TurnCard.EditorTools.MonsterMechanicsTest.Run()` |
| Buff 冒烟 | `TurnCard.EditorTools.BuffSmokeTest.Run()` |
| 敌人全量模拟战斗（46 场） | 菜单 `Tools/TurnCard/测试/敌人全量模拟战斗` |
| 美术：换界面背景 | `pwsh -File Tools/ArtPipeline/ui/gpt_screen_bg.ps1`（需 codex 登录） |

## 美术约定

- 像素图统一：`Filter Mode = Point`、`Texture Compression = None`、`Sprite (2D and UI)`。
- 全屏背景规格 **418×235**（`Resources/Art/UI/Flow/`），GPT 原图放 `ArtSource/`。
- 后处理脚本在 `Tools/ArtPipeline/ui/`，`prep_screen_bg.py` 负责裁 16:9 → 418×235 → 限色。
