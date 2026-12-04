using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using TurnCard.Game.Data;
using TurnCard.UIBind;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 设计者模式：左侧卡牌/敌人列表，右侧逐字段编辑。
    ///
    /// 只有编辑器里能打开（入口按钮在 DevModeScreen 里按 UNITY_EDITOR 显示）：
    /// 保存时直接改 <c>Assets/Game/Data/Generated</c> 下的 ScriptableObject 资产，
    /// 并调用 AssetDatabase.SaveAssets 落盘 —— 这就是「同步数据」。
    /// 修改伤害/护甲时，会同步这一面的效果串（damage:N / armor:N）与 params（dmg/damage/demage/armor），
    /// 否则卡面数字变了、实际结算仍按旧效果串。
    ///
    /// 编辑先记在内存（Pending），点「保存」才写资产；直接关闭不会落盘。
    /// </summary>
    public partial class DesignerScreen : UIBindWindow
    {
        /// <summary>预制体路径（Resources 下，无扩展名）。</summary>
        public const string ResourcePath = "UI/Flow/DesignerScreenWindow";

        private const float RowHeight = 52f;
        private const float RowGap = 6f;
        private const float ListItemHeight = 48f;
        private const float ListItemGap = 6f;

#if UNITY_EDITOR
        private enum FieldKind
        {
            Int,
            Float,
            Bool,
            Enum,
            Text,
        }

        private sealed class FieldDef
        {
            public FieldDef(string label, string path, FieldKind kind)
            {
                Label = label;
                Path = path;
                Kind = kind;
            }

            public string Label { get; }
            public string Path { get; }
            public FieldKind Kind { get; }
        }

        private sealed class Pending
        {
            public UnityEngine.Object Asset;
            public readonly Dictionary<string, object> Values = new Dictionary<string, object>();
            public readonly HashSet<string> DirtyNumbers = new HashSet<string>();
        }

        private sealed class Row
        {
            public FieldDef Def;
            public TMP_InputField Input;
            public TMP_Dropdown Dropdown;
            public GameObject Root;
        }

        private static readonly FieldDef[] CardFields =
        {
            new FieldDef("品质", "m_Quality", FieldKind.Enum),

            new FieldDef("正面 · 名称", "m_FrontName", FieldKind.Text),
            new FieldDef("正面 · 费用", "m_FrontCost", FieldKind.Int),
            new FieldDef("正面 · 类型", "m_FrontType", FieldKind.Enum),
            new FieldDef("正面 · 伤害", "m_FrontDamage", FieldKind.Int),
            new FieldDef("正面 · 护甲", "m_FrontArmor", FieldKind.Int),
            new FieldDef("正面 · 效果串", "m_FrontEffects", FieldKind.Text),
            new FieldDef("正面 · 参数", "m_FrontParams", FieldKind.Text),
            new FieldDef("正面 · 关键词", "m_FrontKeywords", FieldKind.Text),
            new FieldDef("正面 · 描述", "m_FrontDescription", FieldKind.Text),

            new FieldDef("背面 · 名称", "m_BackName", FieldKind.Text),
            new FieldDef("背面 · 费用", "m_BackCost", FieldKind.Int),
            new FieldDef("背面 · 类型", "m_BackType", FieldKind.Enum),
            new FieldDef("背面 · 伤害", "m_BackDamage", FieldKind.Int),
            new FieldDef("背面 · 护甲", "m_BackArmor", FieldKind.Int),
            new FieldDef("背面 · 效果串", "m_BackEffects", FieldKind.Text),
            new FieldDef("背面 · 参数", "m_BackParams", FieldKind.Text),
            new FieldDef("背面 · 关键词", "m_BackKeywords", FieldKind.Text),
            new FieldDef("背面 · 描述", "m_BackDescription", FieldKind.Text),
        };

        private static readonly FieldDef[] EnemyFields =
        {
            new FieldDef("敌人池", "m_Pool", FieldKind.Enum),
            new FieldDef("翻面血量", "m_FlipHpMode", FieldKind.Enum),
            new FieldDef("翻面比例", "m_FlipHpRatio", FieldKind.Float),
            new FieldDef("意图模式", "m_IntentMode", FieldKind.Enum),
            new FieldDef("双生", "m_Twin", FieldKind.Bool),
            new FieldDef("羁绊配对", "m_PairId", FieldKind.Int),
            new FieldDef("禁用/占位", "m_Disabled", FieldKind.Bool),
            new FieldDef("备注", "m_Note", FieldKind.Text),

            new FieldDef("正面 · 名称", "m_FrontName", FieldKind.Text),
            new FieldDef("正面 · HP", "m_FrontHp", FieldKind.Int),
            new FieldDef("正面 · 攻击", "m_FrontAttack", FieldKind.Int),
            new FieldDef("正面 · 护甲", "m_FrontArmor", FieldKind.Int),
            new FieldDef("正面 · 初始buff", "m_FrontBuffs", FieldKind.Text),
            new FieldDef("正面 · 描述", "m_FrontDescription", FieldKind.Text),

            new FieldDef("背面 · 名称", "m_BackName", FieldKind.Text),
            new FieldDef("背面 · HP", "m_BackHp", FieldKind.Int),
            new FieldDef("背面 · 攻击", "m_BackAttack", FieldKind.Int),
            new FieldDef("背面 · 护甲", "m_BackArmor", FieldKind.Int),
            new FieldDef("背面 · 初始buff", "m_BackBuffs", FieldKind.Text),
            new FieldDef("背面 · 描述", "m_BackDescription", FieldKind.Text),
        };

        private readonly List<CardDefinition> m_Cards = new List<CardDefinition>();
        private readonly List<EnemyDefinition> m_Enemies = new List<EnemyDefinition>();
        private readonly List<GameObject> m_ListItems = new List<GameObject>();
        private readonly List<Row> m_Rows = new List<Row>();
        private readonly Dictionary<int, Pending> m_Pending = new Dictionary<int, Pending>();

        private Action m_OnSaved;
        private Action m_OnClosed;
        private bool m_Wired;
        private bool m_ShowEnemies;
        private int m_SelectedCard = -1;
        private int m_SelectedEnemy = -1;

        private UnityEngine.Object m_CurrentAsset;
        private SerializedObject m_CurrentSo;

        protected override void OnShow()
        {
            UiFactory.EnsureFont(transform);
            WireStatic();
        }

        /// <summary>由流程在打开覆盖层后调用。</summary>
        public void Configure(Action onSaved, Action onClosed)
        {
            m_OnSaved = onSaved;
            m_OnClosed = onClosed;

            var content = Resources.Load<BattleContent>("BattleContent");
            m_Cards.Clear();
            m_Enemies.Clear();
            if (content != null)
            {
                foreach (CardDefinition card in content.Cards)
                {
                    if (card != null)
                    {
                        m_Cards.Add(card);
                    }
                }

                foreach (EnemyDefinition enemy in content.Enemies)
                {
                    if (enemy != null)
                    {
                        m_Enemies.Add(enemy);
                    }
                }
            }

            m_Cards.Sort((a, b) => a.Id.CompareTo(b.Id));
            m_Enemies.Sort((a, b) => a.Id.CompareTo(b.Id));

            WireStatic();
            ShowTab(false);
        }

        private void WireStatic()
        {
            if (m_Wired)
            {
                return;
            }

            m_Wired = true;

            if (btnTabCards != null)
            {
                btnTabCards.onClick.RemoveAllListeners();
                btnTabCards.onClick.AddListener(() => ShowTab(false));
            }

            if (btnTabEnemies != null)
            {
                btnTabEnemies.onClick.RemoveAllListeners();
                btnTabEnemies.onClick.AddListener(() => ShowTab(true));
            }

            if (btnSave != null)
            {
                btnSave.onClick.RemoveAllListeners();
                btnSave.onClick.AddListener(Save);
            }

            if (btnClose != null)
            {
                btnClose.onClick.RemoveAllListeners();
                btnClose.onClick.AddListener(Close);
            }

            if (btnItemTemplate != null)
            {
                btnItemTemplate.gameObject.SetActive(false);
            }

            if (goRowTemplate != null)
            {
                goRowTemplate.gameObject.SetActive(false);
            }
        }

        private void ShowTab(bool enemies)
        {
            FlushRows();
            m_ShowEnemies = enemies;

            if (btnTabCards != null)
            {
                SetButtonColor(btnTabCards, !enemies);
                SetButtonCaption(btnTabCards, "卡牌 " + m_Cards.Count);
            }

            if (btnTabEnemies != null)
            {
                SetButtonColor(btnTabEnemies, enemies);
                SetButtonCaption(btnTabEnemies, "敌人 " + m_Enemies.Count);
            }

            BuildList();
            Select(enemies ? m_SelectedEnemy : m_SelectedCard);
        }

        private void BuildList()
        {
            foreach (GameObject item in m_ListItems)
            {
                if (item != null)
                {
                    item.SetActive(false);
                    Destroy(item);
                }
            }

            m_ListItems.Clear();

            if (goListContent == null)
            {
                return;
            }

            Canvas.ForceUpdateCanvases();
            float width = Mathf.Max(220f, goListContent.rect.width - 16f);
            int count = m_ShowEnemies ? m_Enemies.Count : m_Cards.Count;

            for (int i = 0; i < count; i++)
            {
                int index = i;
                Button item = Instantiate(btnItemTemplate, goListContent, false);
                item.gameObject.SetActive(true);
                item.name = "Item_" + index;

                var rect = (RectTransform)item.transform;
                rect.sizeDelta = new Vector2(width, ListItemHeight);
                rect.anchoredPosition = new Vector2(0f, -4f - index * (ListItemHeight + ListItemGap));

                string caption = m_ShowEnemies ? DescribeEnemy(m_Enemies[i]) : DescribeCard(m_Cards[i]);
                SetButtonCaption(item, caption);

                item.onClick.RemoveAllListeners();
                item.onClick.AddListener(() =>
                {
                    if (m_ShowEnemies)
                    {
                        m_SelectedEnemy = index;
                    }
                    else
                    {
                        m_SelectedCard = index;
                    }

                    FlushRows();
                    BuildFields();
                    RefreshItemColors();
                });

                m_ListItems.Add(item.gameObject);
            }

            goListContent.sizeDelta = new Vector2(0f,
                8f + count * (ListItemHeight + ListItemGap));

            RefreshItemColors();
        }

        private void RefreshItemColors()
        {
            int selected = m_ShowEnemies ? m_SelectedEnemy : m_SelectedCard;
            for (int i = 0; i < m_ListItems.Count; i++)
            {
                if (m_ListItems[i] == null)
                {
                    continue;
                }

                var button = m_ListItems[i].GetComponent<Button>();
                if (button != null)
                {
                    SetButtonColor(button, i == selected);
                }
            }
        }

        private void Select(int index)
        {
            if (m_ShowEnemies)
            {
                if (index < 0 && m_Enemies.Count > 0)
                {
                    index = 0;
                }

                m_SelectedEnemy = index < m_Enemies.Count ? index : -1;
            }
            else
            {
                if (index < 0 && m_Cards.Count > 0)
                {
                    index = 0;
                }

                m_SelectedCard = index < m_Cards.Count ? index : -1;
            }

            RefreshItemColors();
            BuildFields();
        }

        private void BuildFields()
        {
            ClearRows();

            m_CurrentAsset = null;
            m_CurrentSo = null;

            if (m_ShowEnemies)
            {
                if (m_SelectedEnemy < 0 || m_SelectedEnemy >= m_Enemies.Count)
                {
                    SetStatus("左侧选择一个敌人");
                    return;
                }

                m_CurrentAsset = m_Enemies[m_SelectedEnemy];
            }
            else
            {
                if (m_SelectedCard < 0 || m_SelectedCard >= m_Cards.Count)
                {
                    SetStatus("左侧选择一张卡牌");
                    return;
                }

                m_CurrentAsset = m_Cards[m_SelectedCard];
            }

            m_CurrentSo = new SerializedObject(m_CurrentAsset);
            FieldDef[] fields = m_ShowEnemies ? EnemyFields : CardFields;

            for (int i = 0; i < fields.Length; i++)
            {
                CreateRow(fields[i], i);
            }

            if (goEditContent != null)
            {
                goEditContent.sizeDelta = new Vector2(0f, 8f + fields.Length * (RowHeight + RowGap));
            }

            SetStatus((m_ShowEnemies ? "敌人 " : "卡牌 ") +
                      (m_CurrentSo.FindProperty("m_Id") != null
                          ? m_CurrentSo.FindProperty("m_Id").intValue.ToString()
                          : "?") +
                      " · 修改后点「保存」写回 Generated 资产");
        }

        private void CreateRow(FieldDef def, int index)
        {
            GameObject go = Instantiate(goRowTemplate.gameObject, goEditContent, false);
            go.SetActive(true);
            go.name = "Row_" + index;

            var rect = (RectTransform)go.transform;
            rect.anchoredPosition = new Vector2(0f, -6f - index * (RowHeight + RowGap));

            var label = go.transform.Find("txtLabel") != null
                ? go.transform.Find("txtLabel").GetComponent<TextMeshProUGUI>()
                : null;
            var input = go.transform.Find("inputField") != null
                ? go.transform.Find("inputField").GetComponent<TMP_InputField>()
                : null;
            var dropdown = go.transform.Find("dropdown") != null
                ? go.transform.Find("dropdown").GetComponent<TMP_Dropdown>()
                : null;
            var minus = go.transform.Find("btnMinus") != null
                ? go.transform.Find("btnMinus").GetComponent<Button>()
                : null;
            var plus = go.transform.Find("btnPlus") != null
                ? go.transform.Find("btnPlus").GetComponent<Button>()
                : null;

            if (label != null)
            {
                label.text = def.Label;
            }

            SerializedProperty property = m_CurrentSo != null ? m_CurrentSo.FindProperty(def.Path) : null;
            var row = new Row { Def = def, Input = input, Dropdown = dropdown, Root = go };

            if (property == null)
            {
                if (label != null) label.text = def.Label + "（字段缺失）";
                if (input != null)
                {
                    input.text = string.Empty;
                    input.interactable = false;
                }

                if (dropdown != null) dropdown.gameObject.SetActive(false);
                if (minus != null) minus.gameObject.SetActive(false);
                if (plus != null) plus.gameObject.SetActive(false);
                m_Rows.Add(row);
                return;
            }

            if (def.Kind == FieldKind.Enum)
            {
                // 枚举：用下拉框，直接能看到全部可选值
                if (input != null) input.gameObject.SetActive(false);
                if (dropdown != null)
                {
                    dropdown.gameObject.SetActive(true);
                    dropdown.onValueChanged.RemoveAllListeners();
                    dropdown.ClearOptions();
                    var names = new List<string>(property.enumNames);
                    dropdown.AddOptions(names);
                    int current = GetPendingEnum(def, property);
                    dropdown.SetValueWithoutNotify(Mathf.Clamp(current, 0, Mathf.Max(0, names.Count - 1)));
                    dropdown.RefreshShownValue();
                    dropdown.onValueChanged.AddListener(value => SetPending(def.Path, value, false));
                }

                if (minus != null) minus.gameObject.SetActive(false);
                if (plus != null) plus.gameObject.SetActive(false);
                m_Rows.Add(row);
                return;
            }

            if (dropdown != null) dropdown.gameObject.SetActive(false);
            if (input != null)
            {
                input.gameObject.SetActive(true);
                input.text = FormatValue(property, def);
                input.readOnly = def.Kind == FieldKind.Bool;
                input.contentType = def.Kind == FieldKind.Int
                    ? TMP_InputField.ContentType.IntegerNumber
                    : def.Kind == FieldKind.Float
                        ? TMP_InputField.ContentType.DecimalNumber
                        : TMP_InputField.ContentType.Standard;
                input.onEndEdit.RemoveAllListeners();
                input.onEndEdit.AddListener(_ => CommitRow(row));
            }

            bool showStep = def.Kind != FieldKind.Text;
            if (minus != null)
            {
                minus.gameObject.SetActive(showStep);
                minus.onClick.RemoveAllListeners();
                minus.onClick.AddListener(() => Adjust(row, -1));
            }

            if (plus != null)
            {
                plus.gameObject.SetActive(showStep);
                plus.onClick.RemoveAllListeners();
                plus.onClick.AddListener(() => Adjust(row, 1));
            }

            m_Rows.Add(row);
        }

        /// <summary>枚举当前值：优先取还没保存的 Pending，其次读资产。</summary>
        private int GetPendingEnum(FieldDef def, SerializedProperty property)
        {
            Pending pending = GetPendingIfAny();
            if (pending != null && pending.Values.TryGetValue(def.Path, out object stored) &&
                stored is int index)
            {
                return index;
            }

            return property.enumValueIndex;
        }

        private string FormatValue(SerializedProperty property, FieldDef def)
        {
            Pending pending = GetPendingIfAny();
            if (pending != null && pending.Values.TryGetValue(def.Path, out object stored))
            {
                return FormatStored(stored, property);
            }

            switch (def.Kind)
            {
                case FieldKind.Int:
                    return property.intValue.ToString(CultureInfo.InvariantCulture);
                case FieldKind.Float:
                    return property.floatValue.ToString("0.###", CultureInfo.InvariantCulture);
                case FieldKind.Bool:
                    return property.boolValue ? "true" : "false";
                case FieldKind.Enum:
                    return EnumName(property);
                default:
                    return property.stringValue;
            }
        }

        private static string FormatStored(object value, SerializedProperty property)
        {
            if (value is float f)
            {
                return f.ToString("0.###", CultureInfo.InvariantCulture);
            }

            if (value is int i)
            {
                if (property.propertyType == SerializedPropertyType.Enum &&
                    i >= 0 && i < property.enumNames.Length)
                {
                    return property.enumNames[i];
                }

                return i.ToString(CultureInfo.InvariantCulture);
            }

            if (value is bool b)
            {
                return b ? "true" : "false";
            }

            return value != null ? value.ToString() : string.Empty;
        }

        private static string EnumName(SerializedProperty property)
        {
            if (property == null || property.enumNames == null || property.enumNames.Length == 0)
            {
                return string.Empty;
            }

            int index = Mathf.Clamp(property.enumValueIndex, 0, property.enumNames.Length - 1);
            return property.enumNames[index];
        }

        /// <summary>把当前行输入框里的文本记进 Pending（不写资产）。</summary>
        private void CommitRow(Row row)
        {
            if (row == null || row.Input == null || m_CurrentAsset == null)
            {
                return;
            }

            string text = row.Input.text ?? string.Empty;
            switch (row.Def.Kind)
            {
                case FieldKind.Text:
                    SetPending(row.Def.Path, text, false);
                    break;

                case FieldKind.Int:
                    if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture,
                            out int intValue))
                    {
                        SetPending(row.Def.Path, intValue, IsNumberPath(row.Def.Path));
                    }
                    else
                    {
                        RestoreRow(row);
                    }

                    break;

                case FieldKind.Float:
                    if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture,
                            out float floatValue))
                    {
                        SetPending(row.Def.Path, floatValue, IsNumberPath(row.Def.Path));
                    }
                    else
                    {
                        RestoreRow(row);
                    }

                    break;
            }
        }

        private void Adjust(Row row, int delta)
        {
            if (row == null || m_CurrentSo == null || m_CurrentAsset == null)
            {
                return;
            }

            SerializedProperty property = m_CurrentSo.FindProperty(row.Def.Path);
            if (property == null)
            {
                return;
            }

            Pending pending = GetPending();
            pending.Values.TryGetValue(row.Def.Path, out object stored);

            switch (row.Def.Kind)
            {
                case FieldKind.Int:
                {
                    int current = stored is int i ? i : property.intValue;
                    SetPending(row.Def.Path, current + delta, IsNumberPath(row.Def.Path));
                    break;
                }

                case FieldKind.Float:
                {
                    float current = stored is float f ? f : property.floatValue;
                    float next = Mathf.Round((current + delta * 0.1f) * 1000f) / 1000f;
                    SetPending(row.Def.Path, next, IsNumberPath(row.Def.Path));
                    break;
                }

                case FieldKind.Enum:
                {
                    int count = property.enumNames != null ? property.enumNames.Length : 0;
                    if (count <= 0)
                    {
                        return;
                    }

                    int current = stored is int i ? i : property.enumValueIndex;
                    int next = (current + delta + count) % count;
                    SetPending(row.Def.Path, next, false);
                    break;
                }

                case FieldKind.Bool:
                {
                    bool current = stored is bool b ? b : property.boolValue;
                    SetPending(row.Def.Path, !current, false);
                    break;
                }

                default:
                    return;
            }

            if (row.Input != null)
            {
                row.Input.text = FormatValue(property, row.Def);
            }
        }

        private void RestoreRow(Row row)
        {
            if (row == null || row.Input == null || m_CurrentSo == null)
            {
                return;
            }

            SerializedProperty property = m_CurrentSo.FindProperty(row.Def.Path);
            if (property != null)
            {
                row.Input.text = FormatValue(property, row.Def);
            }
        }

        private static bool IsNumberPath(string path)
        {
            return path == "m_FrontDamage" || path == "m_BackDamage" ||
                   path == "m_FrontArmor" || path == "m_BackArmor";
        }

        private Pending GetPending()
        {
            int key = m_CurrentAsset.GetInstanceID();
            if (!m_Pending.TryGetValue(key, out Pending pending))
            {
                pending = new Pending { Asset = m_CurrentAsset };
                m_Pending[key] = pending;
            }

            return pending;
        }

        private Pending GetPendingIfAny()
        {
            if (m_CurrentAsset == null)
            {
                return null;
            }

            m_Pending.TryGetValue(m_CurrentAsset.GetInstanceID(), out Pending pending);
            return pending;
        }

        private void SetPending(string path, object value, bool number)
        {
            Pending pending = GetPending();
            pending.Values[path] = value;
            if (number)
            {
                pending.DirtyNumbers.Add(path);
            }
        }

        /// <summary>
        /// 切选中 / 保存前把输入框里还没失焦的文本读出来。否则正在编辑的那一格会丢。
        /// </summary>
        private void FlushRows()
        {
            foreach (Row row in m_Rows)
            {
                if (row != null)
                {
                    CommitRow(row);
                }
            }
        }

        private void ClearRows()
        {
            foreach (Row row in m_Rows)
            {
                if (row.Root != null)
                {
                    row.Root.SetActive(false);
                    Destroy(row.Root);
                }
            }

            m_Rows.Clear();
        }

        // ---------------------------------------------------------------- 保存

        private void Save()
        {
            FlushRows();

            if (m_Pending.Count == 0)
            {
                SetStatus("没有需要保存的修改");
                return;
            }

            int changed = 0;
            foreach (Pending pending in m_Pending.Values)
            {
                if (pending.Asset == null)
                {
                    continue;
                }

                var serialized = new SerializedObject(pending.Asset);
                foreach (KeyValuePair<string, object> pair in pending.Values)
                {
                    WriteProperty(serialized, pair.Key, pair.Value);
                }

                if (pending.Asset is CardDefinition)
                {
                    SyncFace(serialized, "Front", pending);
                    SyncFace(serialized, "Back", pending);
                }

                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(pending.Asset);
                changed++;
            }

            m_Pending.Clear();
            AssetDatabase.SaveAssets();

            BuildList();
            BuildFields();
            SetStatus("已保存 " + changed + " 个对象；效果串/参数已同步到 Generated 资产");
            m_OnSaved?.Invoke();
        }

        private static void WriteProperty(SerializedObject serialized, string path, object value)
        {
            SerializedProperty property = serialized.FindProperty(path);
            if (property == null)
            {
                return;
            }

            switch (value)
            {
                case int intValue:
                    if (property.propertyType == SerializedPropertyType.Enum)
                    {
                        property.enumValueIndex = intValue;
                    }
                    else
                    {
                        property.intValue = intValue;
                    }

                    break;

                case float floatValue:
                    property.floatValue = floatValue;
                    break;

                case bool boolValue:
                    property.boolValue = boolValue;
                    break;

                case string text:
                    property.stringValue = text;
                    break;
            }
        }

        /// <summary>
        /// 改伤害/护甲后，把同一面的效果串与 params 里的对应数字一起改掉，
        /// 否则卡面数字变了、结算还是旧值。
        /// 只替换键名完全匹配的项：damage / armor（效果串），dmg / damage / demage / armor（params）。
        /// </summary>
        private static void SyncFace(SerializedObject serialized, string side, Pending pending)
        {
            string damagePath = "m_" + side + "Damage";
            string armorPath = "m_" + side + "Armor";
            bool damageDirty = pending.DirtyNumbers.Contains(damagePath);
            bool armorDirty = pending.DirtyNumbers.Contains(armorPath);
            if (!damageDirty && !armorDirty)
            {
                return;
            }

            SerializedProperty effects = serialized.FindProperty("m_" + side + "Effects");
            SerializedProperty parameters = serialized.FindProperty("m_" + side + "Params");
            SerializedProperty damage = serialized.FindProperty(damagePath);
            SerializedProperty armor = serialized.FindProperty(armorPath);

            if (damageDirty && effects != null)
            {
                effects.stringValue = ReplaceEffectNumber(effects.stringValue, "damage",
                    damage != null ? damage.intValue : 0);
            }

            if (armorDirty && effects != null)
            {
                effects.stringValue = ReplaceEffectNumber(effects.stringValue, "armor",
                    armor != null ? armor.intValue : 0);
            }

            if (damageDirty && parameters != null)
            {
                parameters.stringValue = ReplaceParamNumbers(parameters.stringValue,
                    new[] { "dmg", "damage", "demage" }, damage != null ? damage.intValue : 0);
            }

            if (armorDirty && parameters != null)
            {
                parameters.stringValue = ReplaceParamNumbers(parameters.stringValue,
                    new[] { "armor" }, armor != null ? armor.intValue : 0);
            }
        }

        private static string ReplaceEffectNumber(string effects, string key, int value)
        {
            if (string.IsNullOrWhiteSpace(effects))
            {
                return effects;
            }

            string[] entries = effects.Split(';');
            for (int i = 0; i < entries.Length; i++)
            {
                string entry = entries[i].Trim();
                int colon = entry.IndexOf(':');
                if (colon <= 0 ||
                    !string.Equals(entry.Substring(0, colon).Trim(), key,
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string[] args = entry.Substring(colon + 1).Split(',');
                if (args.Length == 0 ||
                    !int.TryParse(args[0].Trim(), NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out _))
                {
                    continue;
                }

                args[0] = value.ToString(CultureInfo.InvariantCulture);
                entries[i] = entry.Substring(0, colon + 1) + string.Join(",", args);
            }

            return string.Join(";", entries);
        }

        private static string ReplaceParamNumbers(string parameters, string[] keys, int value)
        {
            if (string.IsNullOrWhiteSpace(parameters))
            {
                return parameters;
            }

            string[] entries = parameters.Split(';');
            for (int i = 0; i < entries.Length; i++)
            {
                string entry = entries[i].Trim();
                int equals = entry.IndexOf('=');
                if (equals <= 0)
                {
                    continue;
                }

                string key = entry.Substring(0, equals).Trim();
                bool match = false;
                foreach (string candidate in keys)
                {
                    if (string.Equals(key, candidate, StringComparison.OrdinalIgnoreCase))
                    {
                        match = true;
                        break;
                    }
                }

                if (!match ||
                    !int.TryParse(entry.Substring(equals + 1).Trim(), NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out _))
                {
                    continue;
                }

                entries[i] = key + "=" + value.ToString(CultureInfo.InvariantCulture);
            }

            return string.Join(";", entries);
        }

        private void Close()
        {
            m_OnClosed?.Invoke();
        }

        private void SetStatus(string text)
        {
            if (txtStatus != null)
            {
                txtStatus.text = text ?? string.Empty;
            }
        }

        private static string DescribeCard(CardDefinition card)
        {
            string name = card.Front.DisplayName;
            return card.Id + "  " + (string.IsNullOrEmpty(name) ? "(无名)" : name);
        }

        private static string DescribeEnemy(EnemyDefinition enemy)
        {
            string name = enemy.Front.DisplayName;
            return enemy.Id + "  " + (string.IsNullOrEmpty(name) ? "(无名)" : name);
        }

        private static void SetButtonCaption(Button button, string caption)
        {
            if (button == null)
            {
                return;
            }

            TextMeshProUGUI text = button.GetComponentInChildren<TextMeshProUGUI>(true);
            if (text != null)
            {
                text.text = caption ?? string.Empty;
            }
        }

        private static void SetButtonColor(Button button, bool selected)
        {
            if (button == null)
            {
                return;
            }

            var image = button.GetComponent<Image>();
            if (image != null)
            {
                image.color = selected
                    ? new Color(0.20f, 0.32f, 0.45f)
                    : new Color(0.13f, 0.15f, 0.20f);
            }
        }
#else
        /// <summary>玩家构建里不存在设计者模式；保留这个类让预制体引用能正常解析。</summary>
        public void Configure(Action onSaved, Action onClosed)
        {
            onClosed?.Invoke();
        }

        private void Close()
        {
        }
#endif
    }
}
