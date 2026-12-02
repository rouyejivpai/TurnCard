# 卡面原画管线（GPT 出图）

把 `DataTables/Cards.xlsx` 里还没有原画的卡，按统一规格补成 108×96 的像素原画，并绑进
`CardDefinition.m_FrontArt / m_BackArt`。

提示词框架与美术规范见 `Docs/37-卡牌原画提示词.md`，这里只讲怎么跑。

## 依赖

| 项 | 说明 |
| --- | --- |
| ChatGPT 账号 | 通过本机 Codex CLI 的 `codex exec` 调用内建 `image_gen`，**不需要 OPENAI_API_KEY** |
| Python 3 | 需要 `Pillow`；路径可用环境变量 `CODEX_EXE` 覆盖 |
| Unity 编辑器 | 导入与绑定需要开着编辑器（走 MCP） |

## 三步

```bash
# 1) 出图：按 spec.json 全量补，已存在的自动跳过
python Tools/ArtPipeline/cardart/gen_cards.py

# 只补指定卡
python Tools/ArtPipeline/cardart/gen_cards.py 18 19 20

# 重出某张（删掉已有再跑）
python Tools/ArtPipeline/cardart/gen_cards.py --retry 18

# 2) 降到 108×96 + 量化 32 色
python Tools/ArtPipeline/cardart/shrink_cards.py

# 3) 拷进工程
python Tools/ArtPipeline/cardart/install_cards.py
```

产物目录（**不进仓库**，`.gitignore` 已忽略 `_build/`）：

```
Tools/ArtPipeline/_build/cardart/
  raw/<id>_<front|back>.png      ← AI 原图（1330×1182 左右）
  final/<id>_<front|back>.png    ← 108×96 成品
  log_<id>_<side>.txt            ← 每次生成的 codex 日志
```

## 第 4 步：导入与绑定（Unity）

`install_cards.py` 只负责放文件；导入参数和 SO 引用要在 Unity 里做。用 MCP 的
`execute_code` 跑下面这段即可（它对目录里所有 `card_<id>_<side>.png` 生效）：

```csharp
string folder = "Assets/Game/Art/Cards/Illustration";
foreach (string file in System.IO.Directory.GetFiles(folder, "*.png"))
{
    string name = System.IO.Path.GetFileNameWithoutExtension(file);
    string[] parts = name.Split('_');
    if (parts.Length != 3 || parts[0] != "card") continue;
    int id = int.Parse(parts[1]);
    bool front = parts[2] == "front";

    string assetPath = folder + "/" + name + ".png";
    UnityEditor.AssetDatabase.ImportAsset(assetPath, UnityEditor.ImportAssetOptions.ForceUpdate);
    var ti = (UnityEditor.TextureImporter)UnityEditor.AssetImporter.GetAtPath(assetPath);
    ti.textureType = UnityEditor.TextureImporterType.Sprite;
    ti.spriteImportMode = UnityEditor.SpriteImportMode.Single;
    ti.filterMode = UnityEngine.FilterMode.Point;
    ti.textureCompression = UnityEditor.TextureImporterCompression.Uncompressed;
    ti.mipmapEnabled = false;
    ti.spritePixelsPerUnit = 100f;
    ti.maxTextureSize = 256;
    ti.SaveAndReimport();

    var sp = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Sprite>(assetPath);
    var so = UnityEditor.AssetDatabase.LoadAssetAtPath<TurnCard.Game.Data.CardDefinition>(
        "Assets/Game/Data/Generated/Cards/" + id + ".asset");
    var ser = new UnityEditor.SerializedObject(so);
    ser.FindProperty(front ? "m_FrontArt" : "m_BackArt").objectReferenceValue = sp;
    ser.ApplyModifiedPropertiesWithoutUndo();
    UnityEditor.EditorUtility.SetDirty(so);
}
UnityEditor.AssetDatabase.SaveAssets();
```

> `m_FrontArt` / `m_BackArt` 在 `DataTableImporter.PreserveWhenBlank` 白名单里：表里没有 art 列，
> 所以**重跑「生成 SO」不会清掉这里绑的图**。

## spec.json

每一条对应**一个面**（一张卡正反两面各一条）：

```json
{ "id": 18, "side": "front", "name": "直刺",
  "action": "从侧面描绘主角向前突刺", "attack": "用小面积亮色和短尾迹表现刺击从画面中央射向左下，让主角动作始终是视觉重点。" }
```

- `action`：镜头视角 + 一个动作，**不要写多个动作**
- `attack`：只有攻击面才写；技能面留空字符串
- 名字只用于让模型理解语境，**不会出现在画面里**

## 复用同一张原画

有些面**内容完全一样**——最典型的是状态牌背面：「疲惫」在 18/19/20 号都出现，
「深度疲劳」在 23/28 号都出现。这些**不要各生成一遍**，白白消耗额度。

在 `spec.json` 里给后来那条加 `reuse`：

```json
{ "id": 40, "side": "back", "name": "疲惫", "reuse": "18_back" }
```

`gen_cards.py` 会直接从 `raw/18_back.png` 拷一份，跳过 `image_gen`。

> 教训：第一批出图时 5 张状态牌背面各画了一次，等于浪费了 5 张额度。
> 加新卡时先看一遍这张表里有没有同名或同义的面。

## 踩过的坑

| 现象 | 原因 | 处理 |
| --- | --- | --- |
| `moderation_blocked / violence` | 提示词里有「装填弹药」「火炮开火」这类措辞 | 换成中性说法（`青铜色圆筒装置`、`推进圆形铁球`）。脚本会自动用 `SOFTEN` 表重试一次 |
| 连续 MISS | Plus 账号额度耗尽 | 提示里会给恢复时间，等额度重置后**再跑同一条命令**，已生成的会跳过 |
| 整张偏暗看不清主体 | 「冷静/暗藏」类描述 | 提示词补一句「整体偏亮：主角有清楚的高光，背景用一块明亮的低对比色」 |
| 每张主色不一样 | 模型自选配色 | 要求整组统一时，得在提示词里逐条写死颜色 |
