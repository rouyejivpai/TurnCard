# 美术资源需求清单

## 已确认的整体规格

| 项 | 决定 |
| --- | --- |
| 画风 | 像素风，参考《吸血鬼幸存者》，**鲜亮复古**配色 |
| 卡牌尺寸 | **380×536**（高清像素基准，等比对应游戏内 190×268） |
| 卡牌模板 | **正反共用同一套**，结构仿杀戮尖塔（简洁清晰） |
| 卡牌插画 | **暂不做** |
| 角色美术 | **人工绘制**，标准 **48×64**；敌人目前只是测试占位，后续可能部分交给 AI |
| 背景 | 像素场景（战斗 / 地图 / 主菜单） |
| 出图方式 | GPT 生图 → **纯色键色底** → 抠图 → 缩放到目标像素尺寸 |

游戏基准分辨率 1920×1080。所有像素图放大时用**最近邻（Point）**，不允许插值模糊。

---

## 一、卡牌（P0）

| # | 资源 | 规格 | 说明 |
| --- | --- | --- | --- |
| 1 | **卡牌模板（通用）** | 380×536，PNG | 正反共用。结构自上而下：左上费用槽（圆/方槽，内空）、顶部名称条、中央插画窗、类型条、底部描述区。所有区域留空，不要预置文字 |
| 2 | 类型底纹 ×3 | 380×536，PNG | 攻击 / 技能 / 能力三种配色版本，不含边框（叠在模板下方） |
| 3 | 费用槽数值底 | 88×88，PNG | 可选的槽底高光，便于叠数字 |
| 4 | 边框色变体 ×3 | 380×536，PNG | 普通 / 稀有 / 传说（**预留**，当前无稀有度系统） |

> 卡牌尺寸固定，**不需要九宫格切片**。

## 二、敌人与角色（人工绘制，此处仅记录）

| # | 资源 | 规格 | 说明 |
| --- | --- | --- | --- |
| 5 | 角色立绘 | **48×64** | 人工绘制；放进卡面时按 2 倍放大显示 |
| 6 | 敌人立绘（石像鬼 / 裂石者） | 48×64 | **暂时用占位**，等正式美术 |

## 三、界面（P0 / P1）

| # | 资源 | 规格 | 优先级 |
| --- | --- | --- | --- |
| 7 | 按钮九宫格 ×4 态 | 240×80，九宫格边距 12 | P0 |
| 8 | 面板/窗口九宫格 | 720×480，九宫格边距 24 | P0 |
| 9 | 选关节点剪影 | 128×128 | P0（普通/精英用实际怪物原画 + shader；首领/火堆/商店用固定剪影） |
| 10 | 抽牌堆 / 弃牌堆图标 | 120×120 | P1 |
| 11 | 能量球 / 能量图标 | 96×96 | P1 |
| 12 | 图标集（金币/生命/护甲/攻击/抽牌/关闭/返回/跳过） | 48×48 | P1 |

> **已交付（2026-12）**：列表界面的「退出」像素按钮 —— `btn_exit.png` 58×18 美术像素
> （3× 显示 = 174×54，九宫格边 3）、按下态 `btn_exit_pressed.png`、叉号 `icon_exit_x.png` 10×10。
> 放在 `Assets/Game/Art/UI/buttons/`，由 `Tools/ArtPipeline/ui/gen_ui_buttons.py` 生成，
> 配色沿用主菜单按钮（`menu_btn.png`）的 橄榄边 / 金线 / 暗红面。
>
> **已交付（2026-12）**：buff 专属图标表 —— `Assets/Game/Art/UI/buff_icons_sheet.png`，
> 7 列 × 4 行（28 个：24 个原先缺图的 + 易伤/力量/虚弱/荆棘 的彩色版），每格 **16×16**、
> 图形 **10×10**（居中留 3px 边），**彩色**像素图标（暖金色系为主，2–3 个色阶 + 高光）。
> 格位 ↔ buff 对照见同目录 `buff_icons_sheet.json`；生成脚本 `Tools/ArtPipeline/ui/gen_buff_icons.py`，
> 每个图标就是一段 10×10 字符画，改颜色/形状直接改脚本重跑。
> 运行时单图在同脚本里切出：**10×10 图形 ×3 最近邻 = 30×30**，正好 1:1 铺满
> `BuffIconStrip` 的 30px 图标格（图集里的 3px 透明边不进 runtime，否则图标只有 16px 显得很小）。
> 单图放 `Resources/Art/UI/buffs/<icon>`，Buffs 表的 `icon` 列指向它们。
> 图标节点是预制体 `Resources/UI/Battle/BuffIcon.prefab`（图标 + 右下角层数，层数带深色描边），
> `BuffIconStrip` 克隆它，玩家 HUD 与敌人卡共用。
>
> **已交付（2026-12）**：选关选项「像素剧本」—— 280×330 羊皮纸页 + 红幕头 + 金框 + 舞台聚光；
> 普通/精英节点改为**首个怪的正面原画**，由 `TurnCard/UISilhouette` shader 压成墨色剪影；
> `sil_normal` / `sil_elite` / `sil_boss` / `sil_rest` / `sil_shop` **128×128** 保留为兜底和首领/火堆/商店图标。
> 素材在 `Assets/Game/Resources/Art/UI/Route/`，生成脚本 `Tools/ArtPipeline/ui/gen_route_options.py`，
> 预制体 `Resources/UI/Stage/RouteOption.prefab`，说明见 `24-舞台流程.md` §7。
>
> **已交付（2026-12）**：战斗 HUD 的能量牌底板 —— `Resources/Art/UI/battle/energy_bg.png`，
> 48×16 设计像素 ×3 = **144×48**（暗红底 + 金边 + 左侧闪电），
> 由 `Tools/ArtPipeline/ui/gen_energy_badge.py` 生成；数字是 TMP 文本用像素字
> `ArkPixel12 SDF` 叠在底板右半（见 `03-ui-and-interaction.md` §1）。
>
> **已交付（2026-12）**：敌人卡 UI 套件 —— 意图气泡 `enemy_intent.png`（29×15 → 116×60）、
> 血条底 `enemy_hp_base.png`（50×8 → 150×24）、血条填充 `enemy_hp_fill.png`（46×6 → 138×18）、
> 3 个意图图标 `intent_stun / intent_flip_self / intent_apply_buff`（35×35）。
> 生成脚本 `Tools/ArtPipeline/ui/gen_enemy_card_art.py`，导入 `Editor/EnemyArtImporter.cs`，
> 预制体/图标表接线 `Tools/TurnCard/应用敌人卡 UI 素材`（`Editor/EnemyCardArtWirer.cs`）。
> 敌人卡框不再是缺口：96×128 立绘自带卡面边框（见 `21-敌人卡面.md` §6）。

> **已交付（2026-12）**：主菜单整屏美术 ——
> `Art/UI/menu/menu_bg.png`（**1672×941**，16:9 全屏场景：夜舞台 + 两侧红丝绒幕 + 顶角破碎面具 +
> 底部脚灯）。**中间不留框**：出图时那块空面板的金框（连同四角向外延伸的细金线）已用
> `Tools/ArtPipeline/ui/remove_menu_frame.py` 抹平成干净暗区，按钮直接浮在舞台暗面上。
> 出图原片（带框）是 `ArtSource/ui/menu_bg_v1.png`，去框版是 `menu_bg_v2.png`；
> 上一代旧图备份在 `Docs/backup/menu-bg_20261205/`。
>
> 配套的**标题图** `Resources/Art/UI/title_logo.png`（**220×65**，第三版：**无边框、无底板**，
> 只有四个字，笔画带尖刺/崩口/滴落，字形歪斜不齐 —— 「癫狂」体）。
> 由 `ArtSource/ui/title_logo_v3.png`（2172×724）经 `Tools/ArtPipeline/ui/prep_title_logo_v2.py <源图> <输出> global`
> 全图去品红 → 裁边 → LANCZOS 缩到 220 宽 → 限色 6 色；按 Point 缩放到 960 显示，每个美术像素 ≈ 4.4px。
> （第二版带金框的 160×51 留在 `ArtSource/ui/title_logo_v2.png`，第一版繁复版在 `title_logo_v1.png`。）
> 运行时由 `MenuScreen.SetTitleImage("Art/UI/title_logo")` 显示，文字标题退化为兜底
> （图缺失时仍显示「癫狂剧院」）；标题图出现时副标题与按钮块会按 `menu_bg` 的空框位置下移。
> 版式常量在 `MenuScreen.cs`：标题框 960×324 @ y-178、副标题 y-366、按钮块 y-154。
>
> **已交付（2026-12）**：左上角金币 HUD —— `Resources/Art/UI/Hud/icon_gold.png`
> （**40×40** 设计像素，按 2 倍显示成 72px：束口钱袋 + 顶部/底部各两枚金币 + 一点高光，5 色平涂）。
> 由 `ArtSource/ui/icon_gold_v1.png`（1254×1254）经 `Tools/ArtPipeline/ui/prep_hud_icon.py <源图> <输出> 40` 处理：
> 全图去品红 → 裁边 → 补正方形 → LANCZOS 到 40 → **吸附回中位切分出来的 6 色调色板**（不然边缘是糊的）→
> alpha 二值化 → **强制 1px 外描边**（缩到 40px 时原描边只剩半像素，会被金色吃掉）。
>
> 底板 `Resources/Art/UI/Hud/hud_plaque.png`（24×24，九宫格边 6）由
> `Tools/ArtPipeline/ui/gen_hud_plaque.py` 生成，沿用 `menu_btn` 的暗木 + 金边色板；不垫板的话
> 图标和数字会压在那根金色帷幕柱子上，根本看不清。
>
> 运行时由 `GoldHud.Attach(m_FormRect)` 在 `BattleForm.BuildRuntime()` 里挂上（预制体是 UIBind 索引绑定，
> 手工加节点会打乱索引，所以走运行时创建）；数字用像素字，`LateUpdate` 里比对 `RunState.Current.Gold` 变化再改文本。

## 四、背景（P1）

| # | 资源 | 规格 | 说明 |
| --- | --- | --- | --- |
| 13 | 战斗背景 | 960×540（放大 2 倍使用） | 像素场景：地牢 / 城堡大厅，暗但要留出舞台中心 |
| 14 | 地图背景 | 960×540 | 爬塔路线底图，不要画路径线（路径由程序画） |
| 15 | 主菜单背景 | 960×540 | 可与战斗背景同源，氛围更浓 |

## 五、特效与字体

| # | 资源 | 规格 | 优先级 |
| --- | --- | --- | --- |
| 16 | 翻面闪光 | 8 帧，128×128 | P2 |
| 17 | 命中火花 | 32×32 | P2 |
| 18 | **中文字体** | TTF/OTF，**开源可商用** | **P0** |

> 字体目前是 Windows 自带黑体，**商用有风险**。建议换成「思源黑体 / Noto Sans SC」。
> 换字体：替换 `Assets/Game/Art/Fonts/` 里的 ttf → 重建 TMP 字体资产，代码不用改。

## 六、最小可玩集

按当前进度，这 7 项到位画面就能看：

1. 卡牌模板（通用，380×536）
2. 类型底纹 ×3
3. 按钮九宫格 ×4 态
4. 面板九宫格
5. 地图节点图标 ×5
6. 战斗背景
7. 开源中文字体

## 七、交付约定

- UI 元素 PNG + 透明；背景可用 PNG/JPG
- **纯色键色底**（如品红 #FF00FF）出图，方便抠图
- 像素图缩放到目标尺寸时用最近邻，不插值
- 命名：`类型_用途_状态`，如 `btn_normal.png`、`card_frame.png`、`icon_energy.png`
