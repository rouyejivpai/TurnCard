# 美术生成提示词（GPT 出图）

工作流：**GPT 生图 → 纯色键色底 → 抠图 → 最近邻缩放到目标尺寸 → Unity 里 Point 过滤**。

---

## 0. 通用风格段（每条提示词都要带上）

### 正向

```
pixel art, crisp hard pixel edges, no anti-aliasing, no blur,
bright retro palette (limited to ~32 colors), strong saturation,
high contrast highlights, clean readable silhouette,
front-facing flat composition, centered, no perspective distortion,
game UI asset, isolated on solid pure magenta background (#FF00FF),
no text, no letters, no numbers, no watermark
```

### 负向

```
blurry, smooth gradient, 3d render, photorealistic, painterly,
anti-aliased edges, soft shadows, glow bloom, noise, film grain,
text, letters, numbers, watermark, signature, busy background, perspective, tilt
```

> **为什么用品红底**：品红在像素画里几乎不会被用到，抠图时一条 `Color Key` 就能干净去掉，边缘不会吃掉深色描边。

### 通用后处理

1. 出图后裁成目标**宽高比**（不要用缩放，先裁）
2. 魔棒/Color Key 去掉品红，容差 10–20
3. 缩放到目标像素尺寸：**最近邻（Nearest Neighbour）**，不要用双三次
4. Unity 导入：`Filter Mode = Point`、`Compression = None`、`Sprite (2D and UI)`

---

## 1. 卡牌模板（P0，最重要）

裁成 **380×536**（宽高比约 1:1.41，竖版卡）。

```
A single empty pixel art trading card frame, vertical portrait card, aspect ratio 5:7.

Layout, top to bottom:
- a round cost slot in the TOP-LEFT corner (empty circle socket, no number)
- a horizontal name banner across the top (empty, no text)
- a large empty rectangular illustration window in the center (plain dark panel, no picture)
- a thin horizontal type strip below the illustration window (empty)
- a large empty description panel at the bottom (plain parchment/dark panel, no text)

Fast pixel-art style frame: 4 pixel thick outer border, 2 pixel inner bevel highlight,
subtle corner ornaments (small triangles or studs), clean and readable like Slay the Spire card frame.
Bright retro palette: warm gold border, deep blue-violet card body, bright cyan rim light.
All inner areas empty and flat so text can be drawn on top later.
Isolated on solid pure magenta background.
```

**变体（正反共用同一模板，只换配色）**：

```
same card frame layout, but the body is deep crimson red with bronze border
same card frame layout, but the body is teal green with silver border
```

> 不建议让 AI 一次出 3 种配色，容易跑偏；**一次一张，只改配色关键词**最稳。

---

## 2. 类型底纹 ×3（P0）

目标 **380×536**，只画底纹、**不要边框**，用来叠在模板下面区分卡牌类型。

```
pixel art card background only, no frame, no border,
full-bleed flat panel, aspect ratio 5:7,
subtle repeating pixel pattern (diagonal stripes / small diamond lattice),
bright retro palette, low contrast so白字可读,
[攻击] deep red base with darker red diagonal stripes
[技能] deep blue base with darker blue diamond lattice
[能力] purple base with subtle arcane rune dots
isolated on solid pure magenta background
```

三条分别把方括号里的配色替换掉。

---

## 3. 按钮九宫格 ×4 态（P0）

目标 **240×80**，九宫格边距 12。

```
pixel art UI button, horizontal, aspect ratio 3:1,
rounded rectangle with 3 pixel outer border and 2 pixel inner bevel,
[状态] version, bright retro palette, gold border, deep blue body,
no text, no icon, centered empty face,
isolated on solid pure magenta background
```

状态依次替换：

| 状态 | 追加描述 |
| --- | --- |
| normal | muted saturation, normal brightness |
| hover | brighter rim light, slight glow on border |
| pressed | darker body, border looks pushed in (inverted bevel) |
| disabled | desaturated, grey-blue body, dim border |

---

## 4. 面板 / 窗口九宫格（P0）

目标 **720×480**，九宫格边距 **24**（四角必须完全对称，否则拉伸会歪）。

```
pixel art UI panel window frame, aspect ratio 3:2,
rectangular, 4 pixel thick bright gold border, 2 pixel inner dark line,
four identical decorative corners (small pixel studs), no title bar,
empty dark blue-violet interior filling the whole center,
perfectly symmetrical so it can be sliced into 9 pieces,
isolated on solid pure magenta background
```

---

## 5. 地图节点图标 ×5（P0）

目标 **96×96**，方形，主体居中，占画面 80%。

```
pixel art game map node icon, square, centered, bold silhouette,
[图标描述],
bright retro palette, thick dark outline, 2 pixel rim light,
flat front view, no background, isolated on solid pure magenta background
```

| 节点 | 图标描述 |
| --- | --- |
| 战斗 | a crossed swords emblem |
| 精英 | a skull with a small crown |
| 营地 | a campfire with two logs |
| 商店 | a coin purse with a gold coin |
| 首领 | a horned demon head, larger and menacing |

---

## 6. 抽牌堆 / 弃牌堆（P1）

目标 **120×120**。

```
pixel art card pile icon, square, [正面朝下的牌堆 / 散乱的牌堆],
drawn as a small stack of cards with visible thickness,
bright retro palette, thick outline, centered,
isolated on solid pure magenta background
```

- 抽牌堆：`a neat stack of face-down cards`
- 弃牌堆：`a messy scattered pile of cards`

---

## 7. 能量球（P1）

目标 **96×96**。

```
pixel art energy orb icon, circular, glowing blue-white核心,
bright cyan rim, small sparkles, bright retro palette, thick dark outline,
centered, isolated on solid pure magenta background
```

---

## 8. 图标集（P1）

目标 **48×48**，每条一次出**一个**图标（AI 一次出多个容易糊）。

```
pixel art game UI icon, 48x48, single centered symbol, bold readable silhouette,
[图标描述], bright retro palette, thick dark outline,
no text, isolated on solid pure magenta background
```

| 图标 | 描述 |
| --- | --- |
| 金币 | a stack of three gold coins |
| 生命 | a red heart with a small cross |
| 护甲 | a kite shield |
| 能量 | a small lightning bolt |
| 攻击 | a single sword pointing up |
| 抽牌 | two cards with an upward arrow |
| 关闭 | a thick X |
| 返回 | a left-pointing arrow with a small curve |

---

## 9. 背景（P1）

目标 **960×540**（游戏内放大 2 倍铺满 1920×1080）。

### 战斗背景

```
pixel art game background, wide 16:9,
dark castle dungeon hall, stone pillars on both sides,
faint torch light, deep shadows in the corners,
BRIGHT retro palette accents, empty clear center stage for characters,
no characters, no text, no UI,
pixel art, hard edges, no anti-aliasing
```

> 注意：背景**不要**要求品红底、也不抠图，直接出图后缩放。

### 地图背景

```
pixel art game background, wide 16:9,
vertical mountain path seen from afar, distant castle at the top,
muted but saturated colors, empty mid-space for a path overlay,
no path lines drawn, no characters, no text, no UI
```

### 主菜单背景

```
pixel art game background, wide 16:9,
a single floating card silhouette glowing in the dark,
magical particles, dramatic vignette,
empty center for the game title, no text, no characters
```

---

## 10. 特效（P2，可选）

### 翻面闪光（8 帧）

```
pixel art effect sprite sheet, 8 frames in a 4x2 grid,
a bright white-blue card flip flash, expanding ring then fading sparks,
each frame isolated on solid pure magenta background, no text
```

### 命中火花

```
pixel art hit spark effect, single frame, 32x32,
star-shaped burst, bright yellow-white center with orange rim,
isolated on solid pure magenta background
```

---

## 11. 实际生成时的小技巧

1. **一次只出一个资源**，不要试图让 AI 一图多物
2. 尺寸说「aspect ratio」而不是像素值，AI 对比例更敏感
3. 结果不满意时**只改一个关键词**（比如把 `gold border` 换成 `bronze border`），一次改太多会失控
4. 出图偏「顺滑」时，在提示词里加强：`8-bit style, pixel grid visible, dithering`
5. 出图偏「脏」时，减细节：`minimal detail, flat colors, only 3 shades per material`
6. 需要**完全对称**的资源（面板、按钮），可在提示词里加 `perfectly symmetrical, mirrored left and right`

---

## 12. 到手之后我这边要做的

1. 抠图 → 缩放到目标尺寸 → Point 过滤
2. 卡牌模板分区域切出费用槽/名称条/插画窗/描述区的锚点
3. 按钮和面板设九宫格边距
4. 图标打进 Sprite Atlas
5. 按新模板重排卡面文字（现在名称偏右、美术区是灰块）

---

## 13. 主菜单标题图（2026-12 已用）

游戏名定为**癫狂剧院**，标题图前后出过三版，都走 Codex 内建 `image_gen`（ChatGPT 账号，
不需要 OPENAI_API_KEY）。

> **当前采用第三版（无边框「癫狂」字）**：成品 `title_logo.png` **220×65**，源图
> `ArtSource/ui/title_logo_v3.png`。第二版（带金框，160×51）、第一版（带幕布面具，1073×362）
> 都留作备选，见 13.1 / 13.2。

### 13.0 无边框「癫狂」字（现行）

成品 `title_logo.png` 只有 **220×65**，源图 `ArtSource/ui/title_logo_v3.png`（2172×724）。
**没有底板、没有边框**，纯字母压在小尺寸上。

```
low-resolution pixel-art title LETTERING, letters only,
NO plaque, NO background panel, NO frame, NO border, NO ornament, NO drop shadow,
exactly four simplified Chinese characters 癫狂剧院 left to right,
MAD unhinged sign-painter lettering: each character a different height and baseline,
each tilted a different small angle, uneven spacing, uneven stroke weights,
sharp aggressive cut corners, spiky claw-like stroke ends, hairline cracks,
chipped corners, a snapped stroke, two or three small drips running down,
the last character (院) clearly the most crooked — escalating into chaos left to right,
design grid about 160 x 55, every design pixel one hard-edged square block,
only 4 colors: bright antique gold, pale gold highlight, deep blood red shadow, near-black outline,
no gradients, bevels, dithering, glow or antialiasing,
wide ~3:1 banner, centered, isolated on flat solid pure #FF00FF,
glyphs must stay structurally correct: 癫 keeps 疒 + 真, 狂 keeps 犭 + 王,
剧 keeps 居 + 刂, 院 keeps 阝 + 完 — do not invent or merge strokes
```

要点：

- **"没有底板"必须逐项列**（no plaque / no frame / no ornament / no shadow），否则模型一定会给个牌子
- 无底板时字里的封闭白（counter）也是品红，所以改用 `global` 模式全图去品红，
  不能用只从四边洪泛的 `flood`（那会留下一堆品红洞）
- 后处理：`python Tools/ArtPipeline/ui/prep_title_logo_v2.py <源图> <输出目录> global`，
  脚本出 108/132/160 三档；本版实际手跑 180/200/220/240/260 对比，**220 宽**时「癫」还认得出，180 已糊
- 注意：让 Codex 自己缩到 160 会糊成一团（它用的是直接重采样），**一定拿 2172 的原图自己缩**

### 13.1 低像素简洁版（第二版，备选）

```
very low-resolution pixel-art title logo, designed as if drawn on a 160 x 54 pixel grid,
every design pixel a crisp hard square block of identical size, only 5 flat colors
(dark blood red, antique gold, pale gold, near-black outline, magenta key),
NO gradients, bevels, dithering, glow or antialiasing,
exactly the four simplified Chinese characters 癫狂剧院 left to right filling the banner,
bright gold with a 1px near-black outline and a single pale-gold highlight row,
one flat dark blood red plaque behind them, a simple 2px gold border with 1px near-black
outer edge, square corners, nothing else — no curtains, masks, footlights, confetti,
roses, filigree, tassels or sparkles,
3:1 wide banner, centered, symmetrical, isolated on solid pure #FF00FF,
no other text, all four glyphs correct (癫 keeps 疒 and the 真 inside)
```

要点：

- **"按 160×54 画布设计"要直说**，否则模型会给高分辨率细节；再配 `only 5 flat colors` / `no gradients`
- 后处理：`python Tools/ArtPipeline/ui/prep_title_logo_v2.py <源图> <输出目录>` —— 洪泛去品红 →
  裁边 → LANCZOS 缩到 **160 宽** → 限色 6 色 → alpha 二值化。脚本会同时出 108/132/160 三档预览，
  挑字还认得出的最大粗糙度（实测 132 的「癫」已经糊，160 刚好）
- 显示尺寸仍是 960 宽，一个美术像素≈6px

### 13.1 第一版（繁复版，备选）

成品 1073×362，原片 `ArtSource/ui/title_logo_v1.png`（2172×724）。

```
Create one finished pixel-art main-menu logo for a Chinese roguelike deckbuilder.
Render exactly "癫狂剧院" left to right in four equally large, bold, legible simplified
Chinese glyphs with chunky strokes, thick dark outlines and antique-gold top-lit bevels.
Preserve every component, especially 疒 enclosing 真 in 癫. No other writing, signature
or watermark. Center the words in a symmetrical front-facing 3:1 theatre banner isolated
on uniform pure #FF00FF. Frame them with heavy parted crimson velvet curtains, tattered
swagged gold valance, thin filigree, two flanking cracked comedy and tragedy masks,
footlights and sparse confetti. Decadent, festive and eerie retro game key art.
Crisp hard square pixel edges, roughly 32 saturated colors, blood reds, antique gold,
bone white, near-black purple shadows and one tiny cyan accent. No antialiasing, blur,
smoothing or gradients. Keep the complete silhouette visible and the lettering dominant
at small size.
```

要点：

- **中文四字必须单独点名**（`especially 疒 enclosing 真 in 癫`），否则笔画容易缺件；出图后一定人眼过一遍每个字
- 3:1 横幅 + 品红底，与卡牌模板同一套抠图流程
- 后处理：`python Tools/ArtPipeline/ui/prep_title_logo.py <原图> <输出>` —— 洪泛去品红（只从四边扩散，
  避免误伤画面里的红绸）→ 裁掉透明边 → 0.5 倍 LANCZOS 落到 1073×362

### 13.2 主菜单整屏背景（同日）
同一套 Codex `image_gen`，出 16:9 全屏，成品 `Art/Game/Art/UI/menu/menu_bg.png`，原片 `ArtSource/ui/menu_bg_v1.png`。

```
full-screen pixel-art main menu background, 16:9 full bleed, no border frame,
deranged theatre proscenium viewed straight on, symmetrical, flat front-facing,
heavy crimson velvet curtains gathered at the outer ~12% each side only,
top: ornate arched valance of tattered gold swagging, filigree, rope pulleys,
two small cracked plaster masks at the upper corners,
bottom: dark wooden stage boards, warm footlights, brass lanterns, gold newel posts,
dusty amber spotlight beams, sparse dust motes and confetti,
reserved empty zone 1 — upper band 2%–36% height, 62% width, clean dark near-black
purple, no cartouche or ornament (a separate logo goes here),
reserved empty zone 2 — centre band 38%–92% height, 46% width, one large EMPTY flat
dark panel with a thin antique-gold frame, nothing inside (buttons go here),
no text, no letters, no numbers, no watermark, no logo marks
```

要点：

- **留白要写进提示词**（percentage + "EMPTY flat panel"），不能指望后期从图里"抠"出空位
- 金色框的实测像素：404–1267 × 350–858（1672×941 原图）→ 换算到 1920×1080 就是
  464–1455 × 402–985，按钮块按这个框居中放
- 这张**不去背**：整屏铺满，直接替换 `menu_bg.png`（同 GUID，预制体不用改）

### 13.3 把背景中间的金框去掉（同日）

后来要求「背景中间的框去掉」，就没有重出图，而是直接改图：
`python Tools/ArtPipeline/ui/remove_menu_frame.py <源图> <输出>`（坐标默认 404 1267 350 858）。

三步：

1. **认线条**：只看舞台中部（x 280–1400、y 300–890）的暖金像素，且要求「行内连续 ≥25px 或列内连续 ≥25px」
   —— 这样满地纸屑不会被当成线条
2. **补漏**：框有四角向外延伸的细金线，越往外越暗（(89,37,32) 已经不算「金」），
   所以额外把框上下沿外侧那条空带整条盖掉；线自带的暗描边再向外扩 6px 一起吃掉
3. **填充**：8×8 分块均值（只统计未掩码像素）→ 补掉空块 → 双三次放大回全图。
   试过两种更朴素的做法都翻车：按方向取两侧像素插值（角上两个方向都太远，取不到色）、
   直接高斯模糊（边界处和原图不连续，会留一块硬边暗斑）。金字塔填充在边界上天然连续。

---

## 14. 金币 HUD 图标（2026-12 已用）

左上角「钱袋 + 金币数」用的图标，走 Codex `image_gen`。成品 `Resources/Art/UI/Hud/icon_gold.png`（40×40），
原片 `ArtSource/ui/icon_gold_v1.png`（1254×1254）。

```
single pixel-art icon of a drawstring money bag, HUD icon for a roguelike deckbuilder,
read at ~64x64 on screen so the silhouette must be instantly legible,
rounded sack body, cinched neck with cord and two tied ends, lumpy and heavy,
two or three round coins spilling from the top opening, one tilted on the rim,
a couple of coins at the base, ONE small shine mark on the belly only,
low-resolution pixel art designed on a ~32x32 grid, every design pixel one hard square block,
only 5 colors: bright gold, pale gold highlight, dark amber shadow, deep brown, near-black outline,
thick 1px near-black outline, flat fill, no gradients, no bevels, no dithering, no glow,
front-facing, centered, no cast shadow, square composition, small even margin,
isolated on flat solid pure magenta #FF00FF,
no text, no numbers, no watermark
```

要点：

- **`32x32 设计网格` 要写死**。实测模型其实画在 ~230 格上（块长 5–6px），
  所以不要指望整数倍缩小——直接 LANCZOS 到目标尺寸再吸附调色板
- **调色板要用中位切分拿**，不能数出现次数：原图金色有几十个相近变体，
  按次数取前 6 个会全是金色，黑色描边直接被漏掉，吸附完整张图糊成一坨金
- **缩完要补 1px 外描边**：1100→40 时原本 1px 的黑边只剩半像素，会被金色吃掉，
  图标压到红幕上就散了
- 后处理：`python Tools/ArtPipeline/ui/prep_hud_icon.py <源图> <输出> 40`

### 14.1 改成「放在台面上的物件」（同日，现行）

第一版是正视角贴片，看着像 UI 图标。第二版要求它像**搁在台面上的实物**，成品
`Resources/Art/UI/Hud/icon_gold.png`（48×48 设计像素，2 倍显示），原片 `ArtSource/ui/icon_gold_v2.png`。

```
pixel-art coin purse that looks like a real object RESTING ON A SURFACE,
three-quarter view seen slightly from above (camera looks down ~20 degrees) so the
top of the sack and its open mouth are visible and the base squashes onto the surface,
soft dark contact shadow painted UNDER the sack hugging its base — a short elliptical
pool of dark plum, stepped pixels not a blur, part of the artwork, must survive keying,
warm key light from upper left, thin warm rim light on the top-right edge,
darker core shadow at the lower left of the sack body,
drawstring bag already untied, mouth sagging open, cord hanging down one side,
2-3 coins spilled out lying on the surface beside it, each with its own tiny shadow,
one coin leaning against the base,
design grid ~56x56, every design pixel one hard square block,
6 colors: bright gold / pale gold / dark amber / deep brown / near-black plum / magenta key,
flat fills, thick 1px outline, no gradients, no dithering, no glow, no antialiasing,
square frame, sack base sits LOW in the frame, isolated on pure #FF00FF
```

要点：

- **「俯视 20 度 + 袋底压扁 + 接地阴影」三件套**才除得掉贴片感；只说 "resting on a table" 不够
- 阴影要用**像素阶梯**画，不能是模糊：模糊阴影在抠掉品红后会变成一圈半透明灰边
- 处理时**不能再补强制描边**（`prep_hud_icon.py ... nooutline`）——描边会把阴影一起圈起来
- HUD 那边同步**撤掉金边底板**：底板是 UI 语言，接地阴影是场景语言，两个一起上互相打脸