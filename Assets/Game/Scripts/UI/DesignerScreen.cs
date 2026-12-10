using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using TurnCard.Game.Battle;
using TurnCard.Game.Data;
using TurnCard.Game.Run;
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
        private const float ListItemHeight = 84f;
        private const float ListItemGap = 6f;

        /// <summary>多行文本字段的行高（卡面能力这种要写一整段话的）。</summary>
        private const float TallRowHeight = 132f;

#if UNITY_EDITOR
        private enum FieldKind
        {
            Int,
            Float,
            Bool,
            Enum,
            Text,

            /// <summary>勾选框：值写回 int 字段（1 = 勾选），<see cref="FieldDef.Invert"/> 可反相。</summary>
            Toggle,
        }

        private sealed class FieldDef
        {
            public FieldDef(string label, string path, FieldKind kind, float height = RowHeight)
            {
                Label = label;
                Path = path;
                Kind = kind;
                Height = height;
            }

            public string Label { get; }
            public string Path { get; }
            public FieldKind Kind { get; }

            /// <summary>Toggle 专用：勾选状态与字段值相反（勾上 = 字段 0）。</summary>
            public bool Invert { get; set; }

            /// <summary>这一行的高度；多行文本字段传 <see cref="TallRowHeight"/>。</summary>
            public float Height { get; }

            /// <summary>行高超过默认值 → 输入框改成多行并可换行。</summary>
            public bool Multiline => Height > RowHeight + 1f;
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

            /// <summary>FieldKind.Toggle 时才有的勾选框。</summary>
            public Toggle Toggle;
        }

        /// <summary>一个怪物组合：同池同 group 的 EncounterEntry 行 + 当前编辑中的成员。</summary>
        private sealed class PoolGroup
        {
            public EnemyPool Pool;
            public int Group;
            public bool IsNew;
            public readonly List<EncounterEntry> Rows = new List<EncounterEntry>();
            public readonly List<int> Members = new List<int>();
        }

        private sealed class MemberRow
        {
            public GameObject Root;
            public TMP_Dropdown Dropdown;
            public int Index;
        }

        /// <summary>初始卡组里的一条：卡牌 id + 张数 + 属于第几套预设。保存时对应一个 StarterDeckEntry 资产。</summary>
        private sealed class StarterEntryEdit
        {
            public StarterDeckEntry Asset;
            public int CardId;
            public int Count;
            public int Preset = 1;
            public string DeckName;
        }

        /// <summary>一条怪物意图。资产可能还没落盘（新增时用内存对象，保存时才 CreateAsset）。</summary>
        private sealed class IntentEntryEdit
        {
            public EnemyIntentDefinition Asset;
            public bool IsNew;
        }

        private static readonly FieldDef[] CardFields =
        {
            // 勾上 = 会出现在战斗奖励里；不勾 = 只作为初始牌 / 诅咒 / 特殊牌存在
            new FieldDef("出现在奖励", "m_RewardExcluded", FieldKind.Toggle) { Invert = true },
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
            new FieldDef("死亡机制", "m_DeathRule", FieldKind.Enum),
            new FieldDef("意图模式", "m_IntentMode", FieldKind.Enum),
            new FieldDef("双生", "m_Twin", FieldKind.Bool),
            new FieldDef("羁绊配对", "m_PairId", FieldKind.Int),
            // 勾上 = 会被抽到；不勾 = 禁用（内部仍写 m_Disabled，1 表示禁用）
            new FieldDef("可被抽取", "m_Disabled", FieldKind.Toggle) { Invert = true },
            new FieldDef("备注", "m_Note", FieldKind.Text),

            new FieldDef("正面 · 名称", "m_FrontName", FieldKind.Text),
            new FieldDef("正面 · HP", "m_FrontHp", FieldKind.Int),
            new FieldDef("正面 · 攻击", "m_FrontAttack", FieldKind.Int),
            new FieldDef("正面 · 护甲", "m_FrontArmor", FieldKind.Int),
            new FieldDef("正面 · 初始buff", "m_FrontBuffs", FieldKind.Text),
            new FieldDef("正面 · 描述", "m_FrontDescription", FieldKind.Text),
            new FieldDef("正面 · 卡面能力", "m_FrontAbility", FieldKind.Text, TallRowHeight),

            new FieldDef("背面 · 名称", "m_BackName", FieldKind.Text),
            new FieldDef("背面 · HP", "m_BackHp", FieldKind.Int),
            new FieldDef("背面 · 攻击", "m_BackAttack", FieldKind.Int),
            new FieldDef("背面 · 护甲", "m_BackArmor", FieldKind.Int),
            new FieldDef("背面 · 初始buff", "m_BackBuffs", FieldKind.Text),
            new FieldDef("背面 · 描述", "m_BackDescription", FieldKind.Text),
            new FieldDef("背面 · 卡面能力", "m_BackAbility", FieldKind.Text, TallRowHeight),
        };

        private static readonly FieldDef[] IntentFields =
        {
            new FieldDef("类型", "m_Intent", FieldKind.Enum),
            new FieldDef("数值", "m_Value", FieldKind.Int),
            new FieldDef("攻击段数", "m_Hits", FieldKind.Int),
            new FieldDef("buff id", "m_BuffId", FieldKind.Int),
            new FieldDef("buff 层数", "m_BuffStacks", FieldKind.Int),
            new FieldDef("buff 目标", "m_BuffTarget", FieldKind.Enum),
            new FieldDef("持续回合", "m_Turns", FieldKind.Int),
            new FieldDef("召唤数量", "m_SummonCount", FieldKind.Int),
            new FieldDef("候选不重复", "m_SummonDistinct", FieldKind.Bool),
            new FieldDef("附加效果", "m_Effects", FieldKind.Text),
            new FieldDef("图标", "m_Icon", FieldKind.Text),
        };

        private readonly List<CardDefinition> m_Cards = new List<CardDefinition>();
        private readonly List<EnemyDefinition> m_Enemies = new List<EnemyDefinition>();
        private readonly List<BuffDefinition> m_DesignerBuffs = new List<BuffDefinition>();
        private bool m_DesignerBuffsLoaded;
        private readonly List<GameObject> m_ListItems = new List<GameObject>();
        private readonly List<Row> m_Rows = new List<Row>();
        private readonly List<MemberRow> m_MemberRows = new List<MemberRow>();
        private readonly List<GameObject> m_PoolFieldRows = new List<GameObject>();
        private readonly Dictionary<int, Pending> m_Pending = new Dictionary<int, Pending>();

        private readonly List<PoolGroup> m_PoolGroups = new List<PoolGroup>();
        private readonly List<EncounterEntry> m_DeletedRows = new List<EncounterEntry>();
        private readonly List<StarterEntryEdit> m_StarterEntries = new List<StarterEntryEdit>();
        private readonly List<StarterDeckEntry> m_DeletedStarter = new List<StarterDeckEntry>();
        private readonly List<IntentEntryEdit> m_IntentEntries = new List<IntentEntryEdit>();
        private readonly List<EnemyIntentDefinition> m_DeletedIntents = new List<EnemyIntentDefinition>();
        private readonly List<GameObject> m_StarterPoolCells = new List<GameObject>();
        private readonly List<GameObject> m_StarterDeckCells = new List<GameObject>();

        /// <summary>意图列表当前显示的下标（筛选后 = m_IntentEntries 的下标子集）。</summary>
        private readonly List<int> m_IntentView = new List<int>();

        /// <summary>敌人页里列出来的「该敌人的意图」快捷按钮。</summary>
        private readonly List<GameObject> m_EnemyIntentRows = new List<GameObject>();

        /// <summary>意图页的敌人筛选；0 = 显示全部。</summary>
        private int m_IntentFilterEnemy;
        private RectTransform m_ListPanel;
        private RectTransform m_EditPanel;

        private Action m_OnSaved;
        private Action m_OnClosed;
        private bool m_Wired;
        private bool m_ShowEnemies;
        private bool m_ShowPools;
        private bool m_ShowStarter;
        private bool m_ShowIntents;
        private int m_SelectedCard = -1;
        private int m_SelectedEnemy = -1;
        private int m_SelectedGroup = -1;
        private int m_SelectedStarter = -1;
        private int m_SelectedIntent = -1;
        private bool m_PoolsLoaded;
        private bool m_PoolDirty;
        private bool m_StarterLoaded;
        private bool m_StarterDirty;
        private bool m_IntentsLoaded;
        private bool m_IntentDirty;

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

            // 先把怪物池/初始卡组读进来，页签计数不会显示 0
            LoadPoolGroups();
            LoadStarterEntries();
            LoadIntentEntries();

            WireStatic();
            ShowTab(false, false, false, false);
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
                btnTabCards.onClick.AddListener(() => ShowTab(false, false, false));
            }

            if (btnTabEnemies != null)
            {
                btnTabEnemies.onClick.RemoveAllListeners();
                btnTabEnemies.onClick.AddListener(() => ShowTab(true, false, false));
            }

            if (btnTabPools != null)
            {
                btnTabPools.onClick.RemoveAllListeners();
                btnTabPools.onClick.AddListener(() => ShowTab(false, true, false));
            }

            if (btnTabDeck != null)
            {
                btnTabDeck.onClick.RemoveAllListeners();
                btnTabDeck.onClick.AddListener(() => ShowTab(false, false, true));
            }

            if (btnTabIntent != null)
            {
                btnTabIntent.onClick.RemoveAllListeners();
                btnTabIntent.onClick.AddListener(OnIntentTabClicked);
            }

            if (btnAddIntent != null)
            {
                btnAddIntent.onClick.RemoveAllListeners();
                btnAddIntent.onClick.AddListener(AddIntentEntry);
            }

            if (btnDeleteIntent != null)
            {
                btnDeleteIntent.onClick.RemoveAllListeners();
                btnDeleteIntent.onClick.AddListener(DeleteIntentEntry);
            }

            if (btnIntentUp != null)
            {
                btnIntentUp.onClick.RemoveAllListeners();
                btnIntentUp.onClick.AddListener(() => MoveIntentEntry(-1));
            }

            if (btnIntentDown != null)
            {
                btnIntentDown.onClick.RemoveAllListeners();
                btnIntentDown.onClick.AddListener(() => MoveIntentEntry(1));
            }

            if (btnAddStarter != null)
            {
                btnAddStarter.onClick.RemoveAllListeners();
                btnAddStarter.onClick.AddListener(AddStarterEntry);
            }

            if (btnDeleteStarter != null)
            {
                btnDeleteStarter.onClick.RemoveAllListeners();
                btnDeleteStarter.onClick.AddListener(DeleteStarterEntry);
            }

            if (btnAddGroup != null)
            {
                btnAddGroup.onClick.RemoveAllListeners();
                btnAddGroup.onClick.AddListener(AddPoolGroup);
            }

            if (btnAddMember != null)
            {
                btnAddMember.onClick.RemoveAllListeners();
                btnAddMember.onClick.AddListener(AddPoolMember);
            }

            if (btnDeleteGroup != null)
            {
                btnDeleteGroup.onClick.RemoveAllListeners();
                btnDeleteGroup.onClick.AddListener(DeletePoolGroup);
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

        /// <summary>
        /// 「怪物意图」页签。已经在意图页且正筛着某个敌人时，再点一次 = 取消筛选看全部，
        /// 否则（从敌人页跳过来）保持筛选。
        /// </summary>
        private void OnIntentTabClicked()
        {
            // 已经在意图页且正筛着某个敌人：再点一次 = 取消筛选
            if (m_ShowIntents && m_IntentFilterEnemy > 0)
            {
                m_IntentFilterEnemy = 0;
                BuildList();
                SetStatus("已显示全部 " + m_IntentEntries.Count + " 条怪物意图");
                UpdateIntentTabCaption();
                return;
            }

            // 从别的页签点进来：不继承上一次的筛选，从全量开始
            m_IntentFilterEnemy = 0;
            ShowTab(false, false, false, true);
        }

        private void ShowTab(bool enemies, bool pools, bool starter, bool intents = false)
        {
            FlushRows();
            m_ShowEnemies = enemies;
            m_ShowPools = pools;
            m_ShowStarter = starter;
            m_ShowIntents = intents;

            bool starterPage = starter && goStarterPanel != null;
            if (goPanel != null)
            {
                if (m_ListPanel == null)
                {
                    m_ListPanel = goPanel.Find("goListPanel") as RectTransform;
                }

                if (m_EditPanel == null)
                {
                    m_EditPanel = goPanel.Find("goEditPanel") as RectTransform;
                }
            }

            if (m_ListPanel != null) m_ListPanel.gameObject.SetActive(!starterPage);
            if (m_EditPanel != null) m_EditPanel.gameObject.SetActive(!starterPage);
            if (goStarterPanel != null) goStarterPanel.gameObject.SetActive(starterPage);

            if (pools && !m_PoolsLoaded)
            {
                LoadPoolGroups();
            }

            if (starter && !m_StarterLoaded)
            {
                LoadStarterEntries();
            }

            if (intents && !m_IntentsLoaded)
            {
                LoadIntentEntries();
            }

            if (btnTabCards != null)
            {
                SetButtonColor(btnTabCards, !enemies && !pools && !starter && !intents);
                SetButtonCaption(btnTabCards, "卡牌 " + m_Cards.Count);
            }

            if (btnTabEnemies != null)
            {
                SetButtonColor(btnTabEnemies, enemies);
                SetButtonCaption(btnTabEnemies, "敌人 " + m_Enemies.Count);
            }

            if (btnTabPools != null)
            {
                SetButtonColor(btnTabPools, pools);
                SetButtonCaption(btnTabPools, "怪物池 " + m_PoolGroups.Count);
            }

            if (btnTabDeck != null)
            {
                SetButtonColor(btnTabDeck, starter);
                SetButtonCaption(btnTabDeck, "初始卡组 " + StarterTotalCount());
            }

            if (btnTabIntent != null)
            {
                SetButtonColor(btnTabIntent, intents);
                UpdateIntentTabCaption();
            }

            if (btnAddGroup != null)
            {
                btnAddGroup.gameObject.SetActive(pools);
            }

            if (btnAddMember != null)
            {
                btnAddMember.gameObject.SetActive(pools);
            }

            if (btnDeleteGroup != null)
            {
                btnDeleteGroup.gameObject.SetActive(pools);
            }

            if (btnAddStarter != null)
            {
                btnAddStarter.gameObject.SetActive(false);
            }

            if (btnDeleteStarter != null)
            {
                btnDeleteStarter.gameObject.SetActive(false);
            }

            if (btnAddIntent != null)
            {
                btnAddIntent.gameObject.SetActive(intents);
            }

            if (btnDeleteIntent != null)
            {
                btnDeleteIntent.gameObject.SetActive(intents);
            }

            if (btnIntentUp != null)
            {
                btnIntentUp.gameObject.SetActive(intents);
            }

            if (btnIntentDown != null)
            {
                btnIntentDown.gameObject.SetActive(intents);
            }

            BuildList();
            Select(intents
                ? m_SelectedIntent
                : starter
                    ? m_SelectedStarter
                    : pools ? m_SelectedGroup : enemies ? m_SelectedEnemy : m_SelectedCard);
        }

        private void BuildList()
        {
            if (m_ShowPools)
            {
                BuildPoolList();
                return;
            }

            if (m_ShowStarter)
            {
                // 初始卡组页自带左右两个网格，不走通用列表
                return;
            }

            if (m_ShowIntents)
            {
                BuildIntentList();
                return;
            }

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
                if (m_ShowEnemies)
                {
                    SetButtonCaptionDimmed(item, m_Enemies[i] != null && m_Enemies[i].Disabled);
                }
                else
                {
                    // 不进奖励的卡（初始牌 / 诅咒）在列表里同样淡化
                    SetButtonCaptionDimmed(item, m_Cards[i] != null && m_Cards[i].RewardExcluded);
                }

                SetListItemArt(item, m_ShowEnemies ? m_Enemies[i].Front.Art : m_Cards[i].Front.Art);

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
            int selected = m_ShowIntents
                ? m_SelectedIntent
                : m_ShowStarter
                    ? m_SelectedStarter
                    : m_ShowPools
                        ? m_SelectedGroup
                        : m_ShowEnemies ? m_SelectedEnemy : m_SelectedCard;
            for (int i = 0; i < m_ListItems.Count; i++)
            {
                if (m_ListItems[i] == null)
                {
                    continue;
                }

                var button = m_ListItems[i].GetComponent<Button>();
                if (button != null)
                {
                    bool isSelected = m_ShowIntents
                        ? i < m_IntentView.Count && m_IntentView[i] == m_SelectedIntent
                        : i == selected;
                    SetButtonColor(button, isSelected);
                }
            }
        }

        private void Select(int index)
        {
            if (m_ShowIntents)
            {
                if (index < 0 && m_IntentEntries.Count > 0)
                {
                    index = 0;
                }

                m_SelectedIntent = index >= 0 && index < m_IntentEntries.Count ? index : -1;
                RefreshItemColors();
                BuildFields();
                return;
            }

            if (m_ShowStarter)
            {
                BuildStarterPage();
                return;
            }

            if (m_ShowPools)
            {
                if (index < 0 && m_PoolGroups.Count > 0)
                {
                    index = 0;
                }

                m_SelectedGroup = index >= 0 && index < m_PoolGroups.Count ? index : -1;
                RefreshItemColors();
                BuildFields();
                return;
            }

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
            ClearMemberRows();
            ClearPoolFieldRows();

            if (m_ShowPools)
            {
                BuildPoolFields();
                return;
            }

            if (m_ShowStarter)
            {
                BuildStarterPage();
                return;
            }

            if (m_ShowIntents)
            {
                BuildIntentFields();
                return;
            }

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

            BeginRowLayout();
            for (int i = 0; i < fields.Length; i++)
            {
                CreateRow(fields[i], i);
            }

            if (goEditContent != null)
            {
                float height = RowsHeight;
                EndRowLayout();
                if (m_ShowEnemies)
                {
                    height = BuildEnemyIntentRows(fields.Length, height);
                }

                goEditContent.sizeDelta = new Vector2(0f, height);
            }
            else
            {
                EndRowLayout();
            }

            SetStatus((m_ShowEnemies ? "敌人 " : "卡牌 ") +
                      (m_CurrentSo.FindProperty("m_Id") != null
                          ? m_CurrentSo.FindProperty("m_Id").intValue.ToString()
                          : "?") +
                      " · 修改后点「保存」写回 Generated 资产");
        }

        /// <summary>
        /// 敌人页底部列出这个敌人的意图，点一条直接跳到意图页并筛到该敌人。
        /// 返回编辑面板内容应该有的总高度。
        /// </summary>
        private float BuildEnemyIntentRows(int startRow, float topHeight)
        {
            if (!m_IntentsLoaded)
            {
                LoadIntentEntries();
            }

            if (goEditContent == null || btnItemTemplate == null)
            {
                return topHeight;
            }

            EnemyDefinition enemy = m_Enemies[m_SelectedEnemy];
            var intents = new List<IntentEntryEdit>();
            foreach (IntentEntryEdit entry in m_IntentEntries)
            {
                if (entry.Asset != null && entry.Asset.EnemyId == enemy.Id)
                {
                    intents.Add(entry);
                }
            }

            Canvas.ForceUpdateCanvases();
            float width = Mathf.Max(220f, goEditContent.rect.width - 16f);
            float y = topHeight + 6f;

            // 标题按钮：一次打开该敌人的全部意图；没有意图时点它就是新增
            Button header = Instantiate(btnItemTemplate, goEditContent, false);
            header.gameObject.SetActive(true);
            header.name = "IntentHeader";
            var headerRect = (RectTransform)header.transform;
            headerRect.sizeDelta = new Vector2(width, ListItemHeight);
            headerRect.anchoredPosition = new Vector2(0f, -y);
            SetButtonCaption(header, intents.Count > 0
                ? "怪物意图 " + intents.Count + " 条 · 点这里编辑"
                : "怪物意图：还没有 · 点这里新增");
            SetListItemArt(header, EnemyArt(enemy.Id));
            int enemyId = enemy.Id;
            header.onClick.RemoveAllListeners();
            header.onClick.AddListener(() =>
            {
                if (intents.Count > 0)
                {
                    JumpToIntents(enemyId, -1);
                }
                else
                {
                    AddEnemyIntent(enemyId);
                }
            });
            m_EnemyIntentRows.Add(header.gameObject);
            y += ListItemHeight + ListItemGap;

            for (int i = 0; i < intents.Count; i++)
            {
                IntentEntryEdit entry = intents[i];
                int entryIndex = m_IntentEntries.IndexOf(entry);
                Button item = Instantiate(btnItemTemplate, goEditContent, false);
                item.gameObject.SetActive(true);
                item.name = "IntentRow_" + i;
                var rect = (RectTransform)item.transform;
                rect.sizeDelta = new Vector2(width, ListItemHeight);
                rect.anchoredPosition = new Vector2(0f, -y);
                SetButtonCaption(item, "· " + DescribeIntent(entry.Asset));
                SetListItemArt(item, null);
                int captured = entryIndex;
                item.onClick.RemoveAllListeners();
                item.onClick.AddListener(() => JumpToIntents(enemyId, captured));
                m_EnemyIntentRows.Add(item.gameObject);
                y += ListItemHeight + ListItemGap;
            }

            return y + 4f;
        }

        /// <summary>从敌人页跳到意图页，并只显示这个敌人的意图。</summary>
        private void JumpToIntents(int enemyId, int entryIndex)
        {
            FlushRows();
            if (!m_IntentsLoaded)
            {
                LoadIntentEntries();
            }

            m_IntentFilterEnemy = enemyId;
            m_SelectedIntent = entryIndex >= 0 ? entryIndex : FirstIntentIndexFor(enemyId);
            ShowTab(false, false, false, true);
        }

        private int FirstIntentIndexFor(int enemyId)
        {
            for (int i = 0; i < m_IntentEntries.Count; i++)
            {
                if (m_IntentEntries[i].Asset != null && m_IntentEntries[i].Asset.EnemyId == enemyId)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>给指定敌人新增一条意图，并停在筛选后的意图页。</summary>
        private void AddEnemyIntent(int enemyId)
        {
            FlushRows();
            m_IntentFilterEnemy = enemyId;
            ShowTab(false, false, false, true);
            AddIntentEntryFor(enemyId);
        }

        /// <summary>开始按「可变行高」排列编辑行（结束用 <see cref="EndRowLayout"/>）。</summary>
        private void BeginRowLayout()
        {
            m_RowLayoutActive = true;
            m_RowCursorY = 6f;
        }

        private void EndRowLayout()
        {
            m_RowLayoutActive = false;
        }

        /// <summary>当前编辑面板内容应有的高度（含顶部留白）。</summary>
        private float RowsHeight => m_RowCursorY + 2f;

        /// <summary>可变行高布局的游标：已经排到哪了（从内容顶部往下算）。</summary>
        private float m_RowCursorY;
        private bool m_RowLayoutActive;

        /// <summary>
        /// 在字段行里放一个勾选框（替换掉输入框的位置）。
        /// 值由调用方决定怎么写回（<see cref="FieldKind.Toggle"/> 走 int 字段）。
        /// </summary>
        private Toggle CreateRowToggle(Transform row, bool value, Action<bool> onChange)
        {
            RectTransform rect = UiFactory.CreateRect(row, "toggle");
            var inputRect = row.Find("inputField") as RectTransform;
            if (inputRect != null)
            {
                rect.anchorMin = inputRect.anchorMin;
                rect.anchorMax = inputRect.anchorMax;
                rect.pivot = inputRect.pivot;
                rect.sizeDelta = new Vector2(Mathf.Min(48f, inputRect.sizeDelta.x), 34f);
                rect.anchoredPosition = inputRect.anchoredPosition;
            }
            else
            {
                rect.anchorMin = new Vector2(1f, 0.5f);
                rect.anchorMax = new Vector2(1f, 0.5f);
                rect.pivot = new Vector2(1f, 0.5f);
                rect.sizeDelta = new Vector2(40f, 34f);
                rect.anchoredPosition = new Vector2(-14f, 0f);
            }

            var background = rect.gameObject.AddComponent<Image>();
            background.color = new Color(0.12f, 0.13f, 0.16f, 1f);

            RectTransform check = UiFactory.CreateRect(rect, "checkmark");
            check.anchorMin = Vector2.zero;
            check.anchorMax = Vector2.one;
            check.offsetMin = new Vector2(7f, 7f);
            check.offsetMax = new Vector2(-7f, -7f);
            var mark = check.gameObject.AddComponent<Image>();
            mark.color = new Color(0.86f, 0.72f, 0.36f, 1f);

            var toggle = rect.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = background;
            toggle.graphic = mark;
            toggle.toggleTransition = Toggle.ToggleTransition.None;
            toggle.SetIsOnWithoutNotify(value);
            toggle.onValueChanged.AddListener(v => onChange(v));
            return toggle;
        }

        private void CreateRow(FieldDef def, int index)
        {
            GameObject go = Instantiate(goRowTemplate.gameObject, goEditContent, false);
            go.SetActive(true);
            go.name = "Row_" + index;

            var rect = (RectTransform)go.transform;
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, def.Height);

            // 有游标就按实际行高往下排（卡面能力这类多行字段会把后续行推下去）；
            // 没游标的旧面板仍按固定行高按序号排，互不影响。
            float top = m_RowLayoutActive
                ? m_RowCursorY
                : 6f + index * (RowHeight + RowGap);
            rect.anchoredPosition = new Vector2(0f, -top);
            if (m_RowLayoutActive)
            {
                m_RowCursorY += def.Height + RowGap;
            }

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
                    var names = new List<string>(property.enumNames.Length);
                    foreach (string enumName in property.enumNames)
                    {
                        names.Add(EnumLabel(def.Path, enumName));
                    }

                    dropdown.AddOptions(names);
                    int current = GetPendingEnum(def, property);
                    dropdown.SetValueWithoutNotify(Mathf.Clamp(current, 0, Mathf.Max(0, names.Count - 1)));
                    dropdown.RefreshShownValue();
                    dropdown.onValueChanged.AddListener(value =>
                    {
                        SetPending(def.Path, value, false);

                        // 意图类型决定下面显示哪些字段：改完类型要重排
                        if (def.Path == "m_Intent")
                        {
                            RefreshIntentRowsDeferred();
                        }
                    });
                }

                if (minus != null) minus.gameObject.SetActive(false);
                if (plus != null) plus.gameObject.SetActive(false);
                m_Rows.Add(row);
                return;
            }

            if (dropdown != null) dropdown.gameObject.SetActive(false);

            // 勾选框：值写在 int 字段里（1 = 勾选），Invert 时勾选代表 0
            if (def.Kind == FieldKind.Toggle)
            {
                if (input != null) input.gameObject.SetActive(false);
                if (minus != null) minus.gameObject.SetActive(false);
                if (plus != null) plus.gameObject.SetActive(false);

                bool inverted = def.Invert;
                bool current = inverted ? property.intValue == 0 : property.intValue != 0;
                Toggle toggle = CreateRowToggle(go.transform, current, value =>
                {
                    int fieldValue = inverted ? (value ? 0 : 1) : (value ? 1 : 0);
                    SetPending(def.Path, fieldValue, false);

                    // 勾选状态要立刻反映到左侧列表的淡化上，所以这里直接写回资产，
                    // 不等「保存」（其余字段仍然走保存按钮）。
                    SerializedProperty live = m_CurrentSo.FindProperty(def.Path);
                    if (live != null)
                    {
                        live.intValue = fieldValue;
                        m_CurrentSo.ApplyModifiedPropertiesWithoutUndo();
                    }

                    EditorUtility.SetDirty(m_CurrentAsset);
                    AssetDatabase.SaveAssets();
                    BuildList();
                    RefreshItemColors();
                });
                row.Toggle = toggle;
                m_Rows.Add(row);
                return;
            }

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

                // 多行字段（卡面能力）：输入框跟行一起加高，允许换行、从顶部开始排
                var inputRect = (RectTransform)input.transform;
                inputRect.sizeDelta = new Vector2(inputRect.sizeDelta.x, def.Height - 12f);
                input.lineType = def.Multiline
                    ? TMP_InputField.LineType.MultiLineNewline
                    : TMP_InputField.LineType.SingleLine;
                if (input.textComponent != null)
                {
                    input.textComponent.enableWordWrapping = def.Multiline;
                    input.textComponent.alignment = def.Multiline
                        ? TextAlignmentOptions.TopLeft
                        : TextAlignmentOptions.MidlineLeft;
                }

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
            if (m_CurrentAsset is EnemyIntentDefinition)
            {
                m_IntentDirty = true;
            }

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

            foreach (GameObject row in m_EnemyIntentRows)
            {
                if (row != null)
                {
                    row.SetActive(false);
                    Destroy(row);
                }
            }

            m_EnemyIntentRows.Clear();
        }

        private void ClearMemberRows()
        {
            foreach (MemberRow row in m_MemberRows)
            {
                if (row.Root != null)
                {
                    row.Root.SetActive(false);
                    Destroy(row.Root);
                }
            }

            m_MemberRows.Clear();
        }

        private void ClearPoolFieldRows()
        {
            foreach (GameObject row in m_PoolFieldRows)
            {
                if (row != null)
                {
                    row.SetActive(false);
                    Destroy(row);
                }
            }

            m_PoolFieldRows.Clear();
        }

        // ---------------------------------------------------------------- 怪物池

        private void LoadPoolGroups()
        {
            m_PoolGroups.Clear();
            m_DeletedRows.Clear();
            m_PoolsLoaded = true;
            m_PoolDirty = false;
            m_SelectedGroup = -1;

            var content = Resources.Load<BattleContent>("BattleContent");
            if (content == null || content.Encounters == null)
            {
                return;
            }

            var map = new Dictionary<string, PoolGroup>();
            foreach (EncounterEntry entry in content.Encounters)
            {
                if (entry == null)
                {
                    continue;
                }

                string key = (int)entry.Pool + ":" + entry.Group;
                if (!map.TryGetValue(key, out PoolGroup group))
                {
                    group = new PoolGroup { Pool = entry.Pool, Group = entry.Group };
                    map[key] = group;
                }

                group.Rows.Add(entry);
            }

            foreach (PoolGroup group in map.Values)
            {
                group.Rows.Sort((a, b) => a.Order.CompareTo(b.Order));
                foreach (EncounterEntry row in group.Rows)
                {
                    group.Members.Add(row.EnemyId);
                }

                m_PoolGroups.Add(group);
            }

            SortPoolGroups();
            m_SelectedGroup = m_PoolGroups.Count > 0 ? 0 : -1;

            if (btnTabPools != null)
            {
                SetButtonCaption(btnTabPools, "怪物池 " + m_PoolGroups.Count);
            }
        }

        private void SortPoolGroups()
        {
            m_PoolGroups.Sort((a, b) =>
            {
                int poolCompare = ((int)a.Pool).CompareTo((int)b.Pool);
                return poolCompare != 0 ? poolCompare : a.Group.CompareTo(b.Group);
            });
        }

        private void BuildPoolList()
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
            int count = m_PoolGroups.Count;

            for (int i = 0; i < count; i++)
            {
                int index = i;
                Button item = Instantiate(btnItemTemplate, goListContent, false);
                item.gameObject.SetActive(true);
                item.name = "Item_" + index;

                var rect = (RectTransform)item.transform;
                rect.sizeDelta = new Vector2(width, ListItemHeight);
                rect.anchoredPosition = new Vector2(0f, -4f - index * (ListItemHeight + ListItemGap));

                SetButtonCaption(item, DescribePoolGroup(m_PoolGroups[i]));
                SetButtonCaptionDimmed(item, IsGroupDisabled(m_PoolGroups[i]));
                SetListItemArt(item, FirstMemberArt(m_PoolGroups[i]));

                item.onClick.RemoveAllListeners();
                item.onClick.AddListener(() =>
                {
                    m_SelectedGroup = index;
                    BuildFields();
                    RefreshItemColors();
                });

                m_ListItems.Add(item.gameObject);
            }

            goListContent.sizeDelta = new Vector2(0f,
                8f + count * (ListItemHeight + ListItemGap));
            RefreshItemColors();
        }

        private string DescribePoolGroup(PoolGroup group)
        {
            var members = new System.Text.StringBuilder();
            for (int i = 0; i < group.Members.Count; i++)
            {
                if (i > 0)
                {
                    members.Append(" + ");
                }

                members.Append(EnemyName(group.Members[i]));
            }

            return PoolName(group.Pool) + " #" + group.Group + "  " +
                   (members.Length > 0 ? members.ToString() : "(空)");
        }

        private string EnemyName(int id)
        {
            foreach (EnemyDefinition enemy in m_Enemies)
            {
                if (enemy.Id == id)
                {
                    return enemy.Front.DisplayName;
                }
            }

            return "?" + id;
        }

        private int EnemyIndex(int id)
        {
            for (int i = 0; i < m_Enemies.Count; i++)
            {
                if (m_Enemies[i].Id == id)
                {
                    return i;
                }
            }

            return -1;
        }

        private static string PoolName(EnemyPool pool)
        {
            return pool == EnemyPool.Elite ? "精英" :
                pool == EnemyPool.Boss ? "首领" : "普通";
        }

        private void BuildPoolFields()
        {
            if (m_SelectedGroup < 0 || m_SelectedGroup >= m_PoolGroups.Count)
            {
                SetStatus("左侧选择一个怪物组合");
                if (btnAddMember != null) btnAddMember.interactable = false;
                if (btnDeleteGroup != null) btnDeleteGroup.interactable = false;
                return;
            }

            PoolGroup group = m_PoolGroups[m_SelectedGroup];

            CreatePoolEnumRow(group, 0);
            CreatePoolToggleRow(group, 1);
            CreatePoolInfoRow("#" + group.Group, 2);

            for (int i = 0; i < group.Members.Count; i++)
            {
                CreatePoolMemberRow(group, i, 3 + i);
            }

            int rows = 3 + group.Members.Count;
            if (goEditContent != null)
            {
                goEditContent.sizeDelta = new Vector2(0f, 8f + rows * (RowHeight + RowGap));
            }

            int poolCount = 0;
            foreach (PoolGroup item in m_PoolGroups)
            {
                if (item.Pool == group.Pool)
                {
                    poolCount++;
                }
            }

            SetStatus(PoolName(group.Pool) + "池 · " + poolCount + " 个组合 · 点「保存」写回 Encounters");
            if (btnAddMember != null) btnAddMember.interactable = group.Members.Count < 3;
            if (btnDeleteGroup != null) btnDeleteGroup.interactable = true;
        }

        private void CreatePoolEnumRow(PoolGroup group, int index)
        {
            GameObject go = Instantiate(goRowTemplate.gameObject, goEditContent, false);
            go.SetActive(true);
            go.name = "Row_" + index;
            ((RectTransform)go.transform).anchoredPosition =
                new Vector2(0f, -6f - index * (RowHeight + RowGap));

            var label = go.transform.Find("txtLabel") != null
                ? go.transform.Find("txtLabel").GetComponent<TextMeshProUGUI>() : null;
            var input = go.transform.Find("inputField") != null
                ? go.transform.Find("inputField").GetComponent<TMP_InputField>() : null;
            var dropdown = go.transform.Find("dropdown") != null
                ? go.transform.Find("dropdown").GetComponent<TMP_Dropdown>() : null;
            var minus = go.transform.Find("btnMinus") != null
                ? go.transform.Find("btnMinus").GetComponent<Button>() : null;
            var plus = go.transform.Find("btnPlus") != null
                ? go.transform.Find("btnPlus").GetComponent<Button>() : null;

            if (label != null) label.text = "所属池子";
            if (input != null) input.gameObject.SetActive(false);
            if (minus != null) minus.gameObject.SetActive(false);
            if (plus != null) plus.gameObject.SetActive(false);

            m_PoolFieldRows.Add(go);

            if (dropdown == null)
            {
                return;
            }

            dropdown.gameObject.SetActive(true);
            dropdown.onValueChanged.RemoveAllListeners();
            dropdown.ClearOptions();
            dropdown.AddOptions(new List<string>
            {
                PoolName(EnemyPool.Normal),
                PoolName(EnemyPool.Elite),
                PoolName(EnemyPool.Boss),
            });
            dropdown.SetValueWithoutNotify((int)group.Pool);
            dropdown.RefreshShownValue();
            dropdown.onValueChanged.AddListener(value =>
            {
                group.Pool = (EnemyPool)value;
                group.Group = NextGroupNumber(group.Pool, group);
                m_PoolDirty = true;
                SortPoolGroups();
                m_SelectedGroup = m_PoolGroups.IndexOf(group);
                // 销毁当前下拉框会打断 TMP 的事件，推迟到下一帧重建
                Invoke(nameof(RebuildPoolView), 0f);
            });
        }

        /// <summary>
        /// 组合的「可被抽取」勾选框：勾上 = 参与抽取，取消 = 整组禁用。
        /// 组合是若干 EncounterEntry 行，这里把勾选状态同步写到每一行。
        /// </summary>
        private void CreatePoolToggleRow(PoolGroup group, int index)
        {
            GameObject go = Instantiate(goRowTemplate.gameObject, goEditContent, false);
            go.SetActive(true);
            go.name = "Row_" + index;
            ((RectTransform)go.transform).anchoredPosition =
                new Vector2(0f, -6f - index * (RowHeight + RowGap));

            var label = go.transform.Find("txtLabel") != null
                ? go.transform.Find("txtLabel").GetComponent<TextMeshProUGUI>() : null;
            var input = go.transform.Find("inputField") != null
                ? go.transform.Find("inputField").GetComponent<TMP_InputField>() : null;
            var dropdown = go.transform.Find("dropdown") != null
                ? go.transform.Find("dropdown").GetComponent<TMP_Dropdown>() : null;
            var minus = go.transform.Find("btnMinus") != null
                ? go.transform.Find("btnMinus").GetComponent<Button>() : null;
            var plus = go.transform.Find("btnPlus") != null
                ? go.transform.Find("btnPlus").GetComponent<Button>() : null;

            if (label != null) label.text = "可被抽取";
            if (input != null) input.gameObject.SetActive(false);
            if (dropdown != null) dropdown.gameObject.SetActive(false);
            if (minus != null) minus.gameObject.SetActive(false);
            if (plus != null) plus.gameObject.SetActive(false);

            m_PoolFieldRows.Add(go);

            bool enabled = !IsGroupDisabled(group);
            CreateRowToggle(go.transform, enabled, value =>
            {
                SetGroupDisabled(group, !value);
                BuildPoolList();
                RefreshItemColors();
            });
        }

        /// <summary>组合里任何一行被禁用，就算整组被禁用。</summary>
        private static bool IsGroupDisabled(PoolGroup group)
        {
            if (group == null)
            {
                return false;
            }

            foreach (EncounterEntry row in group.Rows)
            {
                if (row != null && row.Disabled)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>把「可被抽取」写进这组的所有 EncounterEntry 行并落盘。</summary>
        private void SetGroupDisabled(PoolGroup group, bool disabled)
        {
            if (group == null)
            {
                return;
            }

            foreach (EncounterEntry row in group.Rows)
            {
                if (row == null)
                {
                    continue;
                }

                var so = new SerializedObject(row);
                SerializedProperty prop = so.FindProperty("m_Disabled");
                if (prop != null)
                {
                    prop.intValue = disabled ? 1 : 0;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                EditorUtility.SetDirty(row);
            }

            AssetDatabase.SaveAssets();
        }

        private void CreatePoolInfoRow(string text, int index)
        {
            GameObject go = Instantiate(goRowTemplate.gameObject, goEditContent, false);
            go.SetActive(true);
            go.name = "Row_" + index;
            ((RectTransform)go.transform).anchoredPosition =
                new Vector2(0f, -6f - index * (RowHeight + RowGap));

            var label = go.transform.Find("txtLabel") != null
                ? go.transform.Find("txtLabel").GetComponent<TextMeshProUGUI>() : null;
            var input = go.transform.Find("inputField") != null
                ? go.transform.Find("inputField").GetComponent<TMP_InputField>() : null;
            var dropdown = go.transform.Find("dropdown");
            var minus = go.transform.Find("btnMinus");
            var plus = go.transform.Find("btnPlus");

            if (label != null) label.text = "组合编号";
            if (dropdown != null) dropdown.gameObject.SetActive(false);
            if (minus != null) minus.gameObject.SetActive(false);
            if (plus != null) plus.gameObject.SetActive(false);

            m_PoolFieldRows.Add(go);

            if (input != null)
            {
                input.gameObject.SetActive(true);
                input.text = text;
                input.readOnly = true;
                input.contentType = TMP_InputField.ContentType.Standard;
                input.onEndEdit.RemoveAllListeners();
            }
        }

        private void CreatePoolMemberRow(PoolGroup group, int index, int rowIndex)
        {
            GameObject go = Instantiate(goMemberTemplate.gameObject, goEditContent, false);
            go.SetActive(true);
            go.name = "Member_" + index;
            ((RectTransform)go.transform).anchoredPosition =
                new Vector2(0f, -6f - rowIndex * (RowHeight + RowGap));

            var label = go.transform.Find("txtLabel") != null
                ? go.transform.Find("txtLabel").GetComponent<TextMeshProUGUI>() : null;
            var dropdown = go.transform.Find("dropdown") != null
                ? go.transform.Find("dropdown").GetComponent<TMP_Dropdown>() : null;
            var up = go.transform.Find("btnUp") != null
                ? go.transform.Find("btnUp").GetComponent<Button>() : null;
            var down = go.transform.Find("btnDown") != null
                ? go.transform.Find("btnDown").GetComponent<Button>() : null;
            var remove = go.transform.Find("btnRemove") != null
                ? go.transform.Find("btnRemove").GetComponent<Button>() : null;

            if (label != null) label.text = "成员 " + (index + 1);

            if (dropdown != null)
            {
                dropdown.onValueChanged.RemoveAllListeners();
                dropdown.ClearOptions();
                var options = new List<string>(m_Enemies.Count);
                foreach (EnemyDefinition enemy in m_Enemies)
                {
                    options.Add(enemy.Id + "  " + enemy.Front.DisplayName);
                }

                dropdown.AddOptions(options);
                int enemyIndex = EnemyIndex(group.Members[index]);
                if (enemyIndex < 0 && m_Enemies.Count > 0)
                {
                    enemyIndex = 0;
                    group.Members[index] = m_Enemies[0].Id;
                }

                dropdown.SetValueWithoutNotify(Mathf.Max(0, enemyIndex));
                dropdown.RefreshShownValue();
                dropdown.onValueChanged.AddListener(value =>
                {
                    if (value >= 0 && value < m_Enemies.Count)
                    {
                        group.Members[index] = m_Enemies[value].Id;
                        m_PoolDirty = true;
                    }
                });
            }

            int captured = index;
            if (up != null)
            {
                up.interactable = index > 0;
                up.onClick.RemoveAllListeners();
                up.onClick.AddListener(() => MovePoolMember(group, captured, -1));
            }

            if (down != null)
            {
                down.interactable = index < group.Members.Count - 1;
                down.onClick.RemoveAllListeners();
                down.onClick.AddListener(() => MovePoolMember(group, captured, 1));
            }

            if (remove != null)
            {
                remove.interactable = group.Members.Count > 1;
                remove.onClick.RemoveAllListeners();
                remove.onClick.AddListener(() => RemovePoolMember(group, captured));
            }

            m_MemberRows.Add(new MemberRow { Root = go, Dropdown = dropdown, Index = index });
        }

        private void RebuildPoolView()
        {
            if (!m_ShowPools)
            {
                return;
            }

            BuildList();
            BuildFields();
        }

        private int NextGroupNumber(EnemyPool pool, PoolGroup except)
        {
            int max = 0;
            foreach (PoolGroup group in m_PoolGroups)
            {
                if (ReferenceEquals(group, except) || group.Pool != pool)
                {
                    continue;
                }

                max = Mathf.Max(max, group.Group);
            }

            return max + 1;
        }

        private void AddPoolGroup()
        {
            PoolGroup current = m_SelectedGroup >= 0 && m_SelectedGroup < m_PoolGroups.Count
                ? m_PoolGroups[m_SelectedGroup]
                : null;
            EnemyPool pool = current != null ? current.Pool : EnemyPool.Normal;

            var group = new PoolGroup
            {
                Pool = pool,
                Group = NextGroupNumber(pool, null),
                IsNew = true,
            };

            if (m_Enemies.Count > 0)
            {
                group.Members.Add(m_Enemies[0].Id);
            }

            m_PoolGroups.Add(group);
            SortPoolGroups();
            m_SelectedGroup = m_PoolGroups.IndexOf(group);
            m_PoolDirty = true;
            BuildList();
            BuildFields();
        }

        private void DeletePoolGroup()
        {
            if (m_SelectedGroup < 0 || m_SelectedGroup >= m_PoolGroups.Count)
            {
                return;
            }

            PoolGroup group = m_PoolGroups[m_SelectedGroup];
            if (!group.IsNew)
            {
                m_DeletedRows.AddRange(group.Rows);
            }

            m_PoolGroups.RemoveAt(m_SelectedGroup);
            m_SelectedGroup = m_PoolGroups.Count == 0
                ? -1
                : Mathf.Min(m_SelectedGroup, m_PoolGroups.Count - 1);
            m_PoolDirty = true;
            BuildList();
            BuildFields();
        }

        private void AddPoolMember()
        {
            if (m_SelectedGroup < 0 || m_SelectedGroup >= m_PoolGroups.Count || m_Enemies.Count == 0)
            {
                return;
            }

            PoolGroup group = m_PoolGroups[m_SelectedGroup];
            if (group.Members.Count >= 3)
            {
                SetStatus("一个组合最多 3 个敌人");
                return;
            }

            group.Members.Add(m_Enemies[0].Id);
            m_PoolDirty = true;
            BuildFields();
        }

        private void RemovePoolMember(PoolGroup group, int index)
        {
            if (index < 0 || index >= group.Members.Count || group.Members.Count <= 1)
            {
                return;
            }

            group.Members.RemoveAt(index);
            m_PoolDirty = true;
            BuildFields();
        }

        private void MovePoolMember(PoolGroup group, int index, int delta)
        {
            int target = index + delta;
            if (index < 0 || index >= group.Members.Count ||
                target < 0 || target >= group.Members.Count)
            {
                return;
            }

            int temp = group.Members[index];
            group.Members[index] = group.Members[target];
            group.Members[target] = temp;
            m_PoolDirty = true;
            BuildFields();
        }

        // ---------------------------------------------------------------- 保存

        /// <summary>
        /// 局部重建 BattleContent：设计者模式可能新增/删除了 EncounterEntry 资产，
        /// 内容索引必须重新收集，否则战斗中还是旧阵容。
        /// 这里不能调用 Editor 目录下的 DataTableImporter：运行时程序集引用不到编辑器程序集。
        /// </summary>
        private static void RefreshContentIndex()
        {
            var content = Resources.Load<BattleContent>("BattleContent");
            if (content == null)
            {
                return;
            }

            // 只重收怪物池；卡牌/敌人等数组沿用原引用与原顺序。
            // 怪物池也尽量沿用原顺序，只把被删的剔掉、新增的接在末尾，
            // 避免每次保存都把 BattleContent 洗一遍。
            var encounters = new List<EncounterEntry>();
            var seen = new HashSet<EncounterEntry>();
            if (content.Encounters != null)
            {
                foreach (EncounterEntry existing in content.Encounters)
                {
                    if (existing != null)
                    {
                        encounters.Add(existing);
                        seen.Add(existing);
                    }
                }
            }

            EncounterEntry[] all = LoadAll<EncounterEntry>(
                "Assets/Game/Data/Generated/Encounters");
            Array.Sort(all, (a, b) =>
            {
                int compare = ((int)a.Pool).CompareTo((int)b.Pool);
                if (compare != 0)
                {
                    return compare;
                }

                compare = a.Group.CompareTo(b.Group);
                if (compare != 0)
                {
                    return compare;
                }

                compare = a.Order.CompareTo(b.Order);
                return compare != 0
                    ? compare
                    : string.CompareOrdinal(AssetDatabase.GetAssetPath(a),
                        AssetDatabase.GetAssetPath(b));
            });

            foreach (EncounterEntry entry in all)
            {
                if (!seen.Contains(entry))
                {
                    encounters.Add(entry);
                }
            }

            content.SetContent(content.Cards, content.Enemies, content.Keywords,
                content.StarterDeck, content.EnemyIntents, encounters.ToArray(), content.Buffs);

            EditorUtility.SetDirty(content);
            AssetDatabase.SaveAssets();
        }

        private static T[] LoadAll<T>(string folder) where T : ScriptableObject
        {
            var result = new List<T>();
            foreach (string guid in AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { folder }))
            {
                T asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null)
                {
                    result.Add(asset);
                }
            }

            return result.ToArray();
        }

        // ---------------------------------------------------------------- 怪物意图

        private void LoadIntentEntries()
        {
            m_IntentEntries.Clear();
            m_DeletedIntents.Clear();
            m_IntentsLoaded = true;
            m_IntentDirty = false;
            m_SelectedIntent = -1;

            var content = Resources.Load<BattleContent>("BattleContent");
            if (content != null && content.EnemyIntents != null)
            {
                foreach (EnemyIntentDefinition intent in content.EnemyIntents)
                {
                    if (intent != null)
                    {
                        m_IntentEntries.Add(new IntentEntryEdit { Asset = intent });
                    }
                }
            }

            SortIntentEntries();
            m_SelectedIntent = m_IntentEntries.Count > 0 ? 0 : -1;

            if (btnTabIntent != null)
            {
                SetButtonCaption(btnTabIntent, "怪物意图 " + m_IntentEntries.Count);
            }
        }

        private void SortIntentEntries()
        {
            m_IntentEntries.Sort((a, b) =>
            {
                int compare = a.Asset.EnemyId.CompareTo(b.Asset.EnemyId);
                if (compare != 0)
                {
                    return compare;
                }

                compare = ((int)a.Asset.Form).CompareTo((int)b.Asset.Form);
                return compare != 0
                    ? compare
                    : GetIntentId(a.Asset).CompareTo(GetIntentId(b.Asset));
            });
        }

        /// <summary>顺序 id 可能还没保存（上移/下移先记 Pending），显示和排序都走这里。</summary>
        private int GetIntentId(EnemyIntentDefinition intent)
        {
            if (intent == null)
            {
                return 0;
            }

            if (m_Pending.TryGetValue(intent.GetInstanceID(), out Pending pending) &&
                pending.Values.TryGetValue("m_Id", out object value) && value is int id)
            {
                return id;
            }

            return intent.Id;
        }

        private void SetIntentIdPending(EnemyIntentDefinition intent, int id)
        {
            int key = intent.GetInstanceID();
            if (!m_Pending.TryGetValue(key, out Pending pending))
            {
                pending = new Pending { Asset = intent };
                m_Pending[key] = pending;
            }

            pending.Values["m_Id"] = id;
            m_IntentDirty = true;
        }

        private void BuildIntentList()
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
            BuildIntentView();
            int count = m_IntentView.Count;

            for (int i = 0; i < count; i++)
            {
                int slot = i;
                int index = m_IntentView[i];
                EnemyIntentDefinition intent = m_IntentEntries[index].Asset;
                Button item = Instantiate(btnItemTemplate, goListContent, false);
                item.gameObject.SetActive(true);
                item.name = "Item_" + slot;

                var rect = (RectTransform)item.transform;
                rect.sizeDelta = new Vector2(width, ListItemHeight);
                rect.anchoredPosition = new Vector2(0f, -4f - slot * (ListItemHeight + ListItemGap));

                SetButtonCaption(item, DescribeIntent(intent));
                SetListItemArt(item, EnemyArt(intent.EnemyId));

                item.onClick.RemoveAllListeners();
                item.onClick.AddListener(() =>
                {
                    m_SelectedIntent = index;
                    BuildFields();
                    RefreshItemColors();
                });

                m_ListItems.Add(item.gameObject);
            }

            goListContent.sizeDelta = new Vector2(0f,
                8f + count * (ListItemHeight + ListItemGap));

            // 筛选后选中项可能被滤掉了：退到该敌人的第一条（没有就清空选择）
            if (m_IntentFilterEnemy > 0 &&
                (m_SelectedIntent < 0 || !m_IntentView.Contains(m_SelectedIntent)))
            {
                m_SelectedIntent = count > 0 ? m_IntentView[0] : -1;
            }

            RefreshItemColors();
        }

        /// <summary>按当前筛选生成「列表位置 → m_IntentEntries 下标」的映射。</summary>
        private void BuildIntentView()
        {
            m_IntentView.Clear();
            for (int i = 0; i < m_IntentEntries.Count; i++)
            {
                if (m_IntentFilterEnemy <= 0 ||
                    (m_IntentEntries[i].Asset != null && m_IntentEntries[i].Asset.EnemyId == m_IntentFilterEnemy))
                {
                    m_IntentView.Add(i);
                }
            }
        }

        private string DescribeIntent(EnemyIntentDefinition intent)
        {
            string name = EnemyName(intent.EnemyId);
            string form = intent.Form == CardFaceSide.Back ? "背面" : "正面";
            string type = IntentLabel(intent.Intent);
            string detail;
            if (intent.Intent == EnemyIntentType.Attack)
            {
                detail = type + " " + intent.Value + "×" + intent.Hits;
            }
            else if (intent.Intent == EnemyIntentType.Summon)
            {
                List<int> ids = ParseEnemyIds(intent.SummonEnemyIds);
                string names = ids.Count == 0 ? "未配置" : string.Join("/", ids.ConvertAll(EnemyName));
                detail = type + " " + names + "×" + intent.SummonCount;
            }
            else
            {
                detail = type + " " + intent.Value;
            }

            return name + " · " + form + " #" + GetIntentId(intent) + "  " + detail;
        }

        private static string IntentLabel(EnemyIntentType intent)
        {
            switch (intent)
            {
                case EnemyIntentType.Attack: return "攻击";
                case EnemyIntentType.Defend: return "防御";
                case EnemyIntentType.Buff: return "强化";
                case EnemyIntentType.Debuff: return "易伤";
                case EnemyIntentType.ApplyBuff: return "施buff";
                case EnemyIntentType.Stun: return "眩晕";
                case EnemyIntentType.FlipSelf: return "翻面";
                case EnemyIntentType.Heal: return "治疗";
                case EnemyIntentType.BuffAllies: return "全体buff";
                case EnemyIntentType.Summon: return "召唤";
                default: return "特殊";
            }
        }

        /// <summary>
        /// 设计者模式里的枚举显示名：英文枚举值 → 中文。
        /// 只影响下拉框上显示的字，存进资产的还是原来的枚举下标；
        /// 没登记的字段/枚举值原样显示，方便以后加字段时不至于看不见。
        /// </summary>
        private static string EnumLabel(string path, string name)
        {
            switch (path)
            {
                case "m_Quality":
                    switch (name)
                    {
                        case "Common": return "普通";
                        case "Uncommon": return "精良";
                        case "Rare": return "稀有";
                        case "Legendary": return "传说";
                    }

                    break;

                case "m_FrontType":
                case "m_BackType":
                    switch (name)
                    {
                        case "Attack": return "攻击";
                        case "Skill": return "技能";
                        case "Power": return "能力";
                        case "Status": return "状态";
                    }

                    break;

                case "m_Pool":
                    switch (name)
                    {
                        case "Normal": return "普通";
                        case "Elite": return "精英";
                        case "Boss": return "首领";
                    }

                    break;

                case "m_FlipHpMode":
                    switch (name)
                    {
                        case "Own": return "各自满血";
                        case "Inherit": return "继承当前血量";
                        case "Ratio": return "按比例";
                    }

                    break;

                case "m_DeathRule":
                    switch (name)
                    {
                        case "Unset": return "未配置（按双生）";
                        case "SingleForm": return "一面死";
                        case "BothForms": return "双面死";
                        case "SharedHp": return "共享血条";
                    }

                    break;

                case "m_IntentMode":
                    switch (name)
                    {
                        case "Sequence": return "顺序";
                        case "Shuffle": return "随机";
                    }

                    break;

                case "m_Intent":
                    switch (name)
                    {
                        case "Attack": return "攻击";
                        case "Defend": return "防御";
                        case "Buff": return "强化";
                        case "Debuff": return "易伤";
                        case "ApplyBuff": return "施加buff";
                        case "Stun": return "眩晕";
                        case "FlipSelf": return "翻面";
                        case "Heal": return "治疗";
                        case "BuffAllies": return "全体buff";
                        case "Summon": return "召唤";
                        case "Special": return "特殊";
                    }

                    break;

                case "m_BuffTarget":
                    switch (name)
                    {
                        case "Player": return "玩家";
                        case "Self": return "自己";
                        case "AllAllies": return "全体友方";
                    }

                    break;
            }

            return name;
        }

        private Sprite EnemyArt(int id)
        {
            foreach (EnemyDefinition enemy in m_Enemies)
            {
                if (enemy.Id == id)
                {
                    return enemy.Front.Art;
                }
            }

            return null;
        }

        private void BuildIntentFields()
        {
            if (m_SelectedIntent < 0 || m_SelectedIntent >= m_IntentEntries.Count)
            {
                SetStatus("左侧选择一条怪物意图；点「新增意图」补一条");
                if (btnDeleteIntent != null) btnDeleteIntent.interactable = false;
                if (btnIntentUp != null) btnIntentUp.interactable = false;
                if (btnIntentDown != null) btnIntentDown.interactable = false;
                return;
            }

            EnemyIntentDefinition intent = m_IntentEntries[m_SelectedIntent].Asset;
            m_CurrentAsset = intent;
            m_CurrentSo = new SerializedObject(intent);

            EnemyIntentType visualType = CurrentIntentType(intent);
            int row = 2;
            CreateIntentEnemyRow(intent, 0);
            CreateIntentFormRow(intent, 1);
            for (int i = 0; i < IntentFields.Length; i++)
            {
                FieldDef def = IntentFields[i];
                if (!IntentFieldApplies(visualType, def.Path))
                {
                    continue;
                }

                if (def.Path == "m_BuffId")
                {
                    CreateBuffRow(intent, row++);
                }
                else
                {
                    CreateRow(def, row++);
                }
            }

            if (visualType == EnemyIntentType.Summon)
            {
                List<int> candidates = ParseEnemyIds(CurrentSummonIds(intent));
                for (int i = 0; i < candidates.Count; i++)
                {
                    CreateSummonCandidateRow(intent, i, row++);
                }

                CreateSummonAddRow(intent, row++);
            }

            if (goEditContent != null)
            {
                goEditContent.sizeDelta = new Vector2(0f, 8f + row * (RowHeight + RowGap));
            }

            SetStatus("意图 #" + GetIntentId(intent) + " · 保存后下一场战斗生效");
            if (btnDeleteIntent != null) btnDeleteIntent.interactable = true;
            UpdateIntentMoveButtons();
        }

        /// <summary>取当前编辑中的意图类型（优先用还没保存的待写值）。</summary>
        private EnemyIntentType CurrentIntentType(EnemyIntentDefinition intent)
        {
            if (m_Pending.TryGetValue(intent.GetInstanceID(), out Pending pending) &&
                pending.Values.TryGetValue("m_Intent", out object value) &&
                value is int index)
            {
                return (EnemyIntentType)index;
            }

            return intent.Intent;
        }

        /// <summary>
        /// 这个字段在该意图类型下有没有意义。没意义的字段直接不显示，
        /// 免得配一条「眩晕」还要看 buff id / 召唤数量这些用不到的数字。
        /// </summary>
        private static bool IntentFieldApplies(EnemyIntentType type, string path)
        {
            switch (path)
            {
                case "m_Value":
                    return type == EnemyIntentType.Attack ||
                           type == EnemyIntentType.Defend ||
                           type == EnemyIntentType.Buff ||
                           type == EnemyIntentType.Debuff ||
                           type == EnemyIntentType.Heal ||
                           type == EnemyIntentType.Special;

                case "m_Hits":
                    return type == EnemyIntentType.Attack;

                case "m_BuffId":
                case "m_BuffStacks":
                    return type == EnemyIntentType.Attack ||
                           type == EnemyIntentType.ApplyBuff ||
                           type == EnemyIntentType.BuffAllies;

                case "m_BuffTarget":
                    // BuffAllies 固定给全体友方，目标列没有意义
                    return type == EnemyIntentType.Attack ||
                           type == EnemyIntentType.ApplyBuff ||
                           type == EnemyIntentType.Heal;

                case "m_Turns":
                    return type == EnemyIntentType.ApplyBuff ||
                           type == EnemyIntentType.BuffAllies;

                case "m_SummonCount":
                case "m_SummonDistinct":
                    return type == EnemyIntentType.Summon;

                default:
                    // 图标这类所有意图都通用的字段
                    return true;
            }
        }

        private void CreateIntentEnemyRow(EnemyIntentDefinition intent, int index)
        {
            GameObject go = Instantiate(goRowTemplate.gameObject, goEditContent, false);
            go.SetActive(true);
            go.name = "Row_" + index;
            ((RectTransform)go.transform).anchoredPosition =
                new Vector2(0f, -6f - index * (RowHeight + RowGap));
            m_PoolFieldRows.Add(go);

            var label = go.transform.Find("txtLabel") != null
                ? go.transform.Find("txtLabel").GetComponent<TextMeshProUGUI>() : null;
            var input = go.transform.Find("inputField");
            var dropdown = go.transform.Find("dropdown") != null
                ? go.transform.Find("dropdown").GetComponent<TMP_Dropdown>() : null;
            var minus = go.transform.Find("btnMinus");
            var plus = go.transform.Find("btnPlus");

            if (label != null) label.text = "敌人";
            if (input != null) input.gameObject.SetActive(false);
            if (minus != null) minus.gameObject.SetActive(false);
            if (plus != null) plus.gameObject.SetActive(false);

            if (dropdown == null)
            {
                return;
            }

            dropdown.gameObject.SetActive(true);
            dropdown.onValueChanged.RemoveAllListeners();
            dropdown.ClearOptions();
            var options = new List<string>(m_Enemies.Count);
            foreach (EnemyDefinition enemy in m_Enemies)
            {
                options.Add(enemy.Id + "  " + enemy.Front.DisplayName);
            }

            dropdown.AddOptions(options);
            dropdown.SetValueWithoutNotify(Mathf.Max(0, EnemyIndex(intent.EnemyId)));
            dropdown.RefreshShownValue();
            dropdown.onValueChanged.AddListener(value =>
            {
                if (value >= 0 && value < m_Enemies.Count)
                {
                    SetPending("m_EnemyId", m_Enemies[value].Id, false);
                }
            });
        }

        private void CreateIntentFormRow(EnemyIntentDefinition intent, int index)
        {
            GameObject go = Instantiate(goRowTemplate.gameObject, goEditContent, false);
            go.SetActive(true);
            go.name = "Row_" + index;
            ((RectTransform)go.transform).anchoredPosition =
                new Vector2(0f, -6f - index * (RowHeight + RowGap));
            m_PoolFieldRows.Add(go);

            var label = go.transform.Find("txtLabel") != null
                ? go.transform.Find("txtLabel").GetComponent<TextMeshProUGUI>() : null;
            var input = go.transform.Find("inputField");
            var dropdown = go.transform.Find("dropdown") != null
                ? go.transform.Find("dropdown").GetComponent<TMP_Dropdown>() : null;
            var minus = go.transform.Find("btnMinus");
            var plus = go.transform.Find("btnPlus");

            if (label != null) label.text = "形态";
            if (input != null) input.gameObject.SetActive(false);
            if (minus != null) minus.gameObject.SetActive(false);
            if (plus != null) plus.gameObject.SetActive(false);

            if (dropdown == null)
            {
                return;
            }

            dropdown.gameObject.SetActive(true);
            dropdown.onValueChanged.RemoveAllListeners();
            dropdown.ClearOptions();
            dropdown.AddOptions(new List<string> { "正面", "背面" });
            dropdown.SetValueWithoutNotify(intent.Form == CardFaceSide.Back ? 1 : 0);
            dropdown.RefreshShownValue();
            dropdown.onValueChanged.AddListener(value =>
            {
                SetPending("m_Form", value == 1 ? "back" : "front", false);
            });
        }

        /// <summary>
        /// 「buff」行：下拉框列全部 buff（显示名字 + id），选「无」就是 0。
        /// 值仍写进 m_BuffId，运行时按 id 查表。
        /// </summary>
        private void CreateBuffRow(EnemyIntentDefinition intent, int rowIndex)
        {
            GameObject go = Instantiate(goRowTemplate.gameObject, goEditContent, false);
            go.SetActive(true);
            go.name = "Row_" + rowIndex;
            ((RectTransform)go.transform).anchoredPosition =
                new Vector2(0f, -6f - rowIndex * (RowHeight + RowGap));
            m_PoolFieldRows.Add(go);

            var label = go.transform.Find("txtLabel") != null
                ? go.transform.Find("txtLabel").GetComponent<TextMeshProUGUI>() : null;
            var input = go.transform.Find("inputField");
            var dropdown = go.transform.Find("dropdown") != null
                ? go.transform.Find("dropdown").GetComponent<TMP_Dropdown>() : null;
            var minus = go.transform.Find("btnMinus");
            var plus = go.transform.Find("btnPlus");

            if (label != null) label.text = "buff";
            if (input != null) input.gameObject.SetActive(false);
            if (minus != null) minus.gameObject.SetActive(false);
            if (plus != null) plus.gameObject.SetActive(false);

            if (dropdown == null)
            {
                return;
            }

            EnsureDesignerBuffs();

            dropdown.gameObject.SetActive(true);
            dropdown.onValueChanged.RemoveAllListeners();
            dropdown.ClearOptions();
            var options = new List<string> { "无" };
            foreach (BuffDefinition buff in m_DesignerBuffs)
            {
                options.Add(buff.DisplayName + "（" + buff.Id + "）");
            }

            dropdown.AddOptions(options);
            int current = CurrentBuffId(intent);
            int selected = 0;
            for (int i = 0; i < m_DesignerBuffs.Count; i++)
            {
                if (m_DesignerBuffs[i].Id == current)
                {
                    selected = i + 1;
                    break;
                }
            }

            dropdown.SetValueWithoutNotify(selected);
            dropdown.RefreshShownValue();
            dropdown.onValueChanged.AddListener(value =>
            {
                int buffId = value > 0 && value <= m_DesignerBuffs.Count
                    ? m_DesignerBuffs[value - 1].Id
                    : 0;
                SetPending("m_BuffId", buffId, false);
            });
        }

        private void EnsureDesignerBuffs()
        {
            if (m_DesignerBuffsLoaded)
            {
                return;
            }

            m_DesignerBuffsLoaded = true;
            m_DesignerBuffs.Clear();
            BattleContent content = Resources.Load<BattleContent>("BattleContent");
            if (content != null && content.Buffs != null)
            {
                m_DesignerBuffs.AddRange(content.Buffs);
            }

            m_DesignerBuffs.Sort((a, b) => a.Id.CompareTo(b.Id));
        }

        private int CurrentBuffId(EnemyIntentDefinition intent)
        {
            if (m_Pending.TryGetValue(intent.GetInstanceID(), out Pending pending) &&
                pending.Values.TryGetValue("m_BuffId", out object value) &&
                value is int id)
            {
                return id;
            }

            return intent.BuffId;
        }

        /// <summary>
        /// 「召唤候选」的第 N 行：一个下拉框选这一位候选，行上的「-」删掉这一位。
        /// 候选按顺序存进 m_SummonEnemyIds（; 分隔），运行时从中抽取。
        /// </summary>
        private void CreateSummonCandidateRow(EnemyIntentDefinition intent, int candidateIndex, int rowIndex)
        {
            List<int> ids = ParseEnemyIds(CurrentSummonIds(intent));
            if (candidateIndex < 0 || candidateIndex >= ids.Count)
            {
                return;
            }

            GameObject go = Instantiate(goRowTemplate.gameObject, goEditContent, false);
            go.SetActive(true);
            go.name = "Row_" + rowIndex;
            ((RectTransform)go.transform).anchoredPosition =
                new Vector2(0f, -6f - rowIndex * (RowHeight + RowGap));
            m_PoolFieldRows.Add(go);

            var label = go.transform.Find("txtLabel") != null
                ? go.transform.Find("txtLabel").GetComponent<TextMeshProUGUI>() : null;
            var input = go.transform.Find("inputField");
            var dropdown = go.transform.Find("dropdown") != null
                ? go.transform.Find("dropdown").GetComponent<TMP_Dropdown>() : null;
            var minus = go.transform.Find("btnMinus") != null
                ? go.transform.Find("btnMinus").GetComponent<Button>() : null;
            var plus = go.transform.Find("btnPlus");

            if (label != null) label.text = "候选 " + (candidateIndex + 1);
            if (input != null) input.gameObject.SetActive(false);
            if (plus != null) plus.gameObject.SetActive(false);

            if (dropdown == null)
            {
                return;
            }

            dropdown.gameObject.SetActive(true);
            dropdown.onValueChanged.RemoveAllListeners();
            dropdown.ClearOptions();
            var options = new List<string>(m_Enemies.Count);
            foreach (EnemyDefinition enemy in m_Enemies)
            {
                options.Add(enemy.Front.DisplayName + "（" + enemy.Id + "）");
            }

            dropdown.AddOptions(options);
            dropdown.SetValueWithoutNotify(Mathf.Max(0, EnemyIndex(ids[candidateIndex])));
            dropdown.RefreshShownValue();
            dropdown.onValueChanged.AddListener(value =>
            {
                if (value < 0 || value >= m_Enemies.Count)
                {
                    return;
                }

                SetSummonCandidate(intent, candidateIndex, m_Enemies[value].Id);
            });

            if (minus != null)
            {
                minus.gameObject.SetActive(true);
                minus.onClick.RemoveAllListeners();
                minus.onClick.AddListener(() => RemoveSummonCandidate(intent, candidateIndex));
            }
        }

        /// <summary>「＋」行：加一位候选（先填第一个敌人，再用上面的下拉改）。</summary>
        private void CreateSummonAddRow(EnemyIntentDefinition intent, int rowIndex)
        {
            GameObject go = Instantiate(goRowTemplate.gameObject, goEditContent, false);
            go.SetActive(true);
            go.name = "Row_" + rowIndex;
            ((RectTransform)go.transform).anchoredPosition =
                new Vector2(0f, -6f - rowIndex * (RowHeight + RowGap));
            m_PoolFieldRows.Add(go);

            var label = go.transform.Find("txtLabel") != null
                ? go.transform.Find("txtLabel").GetComponent<TextMeshProUGUI>() : null;
            var input = go.transform.Find("inputField");
            var dropdown = go.transform.Find("dropdown");
            var minus = go.transform.Find("btnMinus");
            var plus = go.transform.Find("btnPlus") != null
                ? go.transform.Find("btnPlus").GetComponent<Button>() : null;

            if (label != null) label.text = "召唤候选";
            if (input != null) input.gameObject.SetActive(false);
            if (dropdown != null) dropdown.gameObject.SetActive(false);
            if (minus != null) minus.gameObject.SetActive(false);

            if (plus != null)
            {
                plus.gameObject.SetActive(true);
                plus.onClick.RemoveAllListeners();
                plus.onClick.AddListener(() => AddSummonCandidate(intent));
            }
        }

        private void AddSummonCandidate(EnemyIntentDefinition intent)
        {
            if (m_Enemies.Count == 0)
            {
                SetStatus("没有可召唤的敌人");
                return;
            }

            List<int> ids = ParseEnemyIds(CurrentSummonIds(intent));
            ids.Add(m_Enemies[0].Id);
            WriteSummonIds(intent, ids);
            RefreshIntentRowsDeferred();
        }

        private void SetSummonCandidate(EnemyIntentDefinition intent, int candidateIndex, int enemyId)
        {
            List<int> ids = ParseEnemyIds(CurrentSummonIds(intent));
            if (candidateIndex < 0 || candidateIndex >= ids.Count)
            {
                return;
            }

            ids[candidateIndex] = enemyId;
            WriteSummonIds(intent, ids);

            // 选到已有候选时会被去重，行数要跟着变，所以延迟重建一次
            RefreshIntentRowsDeferred();
        }

        private void RemoveSummonCandidate(EnemyIntentDefinition intent, int candidateIndex)
        {
            List<int> ids = ParseEnemyIds(CurrentSummonIds(intent));
            if (candidateIndex < 0 || candidateIndex >= ids.Count)
            {
                return;
            }

            ids.RemoveAt(candidateIndex);
            WriteSummonIds(intent, ids);
            RefreshIntentRowsDeferred();
        }

        private static List<int> ParseEnemyIds(string raw)
        {
            var ids = new List<int>();
            if (string.IsNullOrEmpty(raw))
            {
                return ids;
            }

            foreach (string part in raw.Split(';', ',', '|', ' ', '\t'))
            {
                if (int.TryParse(part.Trim(), out int id) && id > 0 && !ids.Contains(id))
                {
                    ids.Add(id);
                }
            }

            return ids;
        }

        private string CurrentSummonIds(EnemyIntentDefinition intent)
        {
            if (m_Pending.TryGetValue(intent.GetInstanceID(), out Pending pending) &&
                pending.Values.TryGetValue("m_SummonEnemyIds", out object value) &&
                value is string text)
            {
                return text;
            }

            return intent.SummonEnemyIds ?? string.Empty;
        }

        private void WriteSummonIds(EnemyIntentDefinition intent, List<int> ids)
        {
            SetPending("m_SummonEnemyIds", string.Join(";", ids), false);
        }

        /// <summary>延迟一帧重建意图编辑区：正在关闭的下拉框不能当场销毁。</summary>
        private void RefreshIntentRowsDeferred()
        {
            Invoke(nameof(BuildFields), 0f);
        }

        private int NextIntentId()
        {
            int max = 0;
            foreach (IntentEntryEdit entry in m_IntentEntries)
            {
                max = Mathf.Max(max, GetIntentId(entry.Asset));
            }

            return max + 1;
        }

        private void AddIntentEntry()
        {
            AddIntentEntryFor(0);
        }

        /// <summary>新增一条意图；preferredEnemyId &gt; 0 时用它（敌人页跳过来新增）。</summary>
        private void AddIntentEntryFor(int preferredEnemyId)
        {
            IntentEntryEdit selected = m_SelectedIntent >= 0 && m_SelectedIntent < m_IntentEntries.Count
                ? m_IntentEntries[m_SelectedIntent]
                : null;
            int enemyId = selected != null
                ? selected.Asset.EnemyId
                : preferredEnemyId > 0
                    ? preferredEnemyId
                    : m_IntentFilterEnemy > 0
                        ? m_IntentFilterEnemy
                        : m_Enemies.Count > 0 ? m_Enemies[0].Id : 0;
            string form = selected != null && selected.Asset.Form == CardFaceSide.Back ? "back" : "front";

            var intent = ScriptableObject.CreateInstance<EnemyIntentDefinition>();
            var serialized = new SerializedObject(intent);
            SetIntProperty(serialized, "m_Id", NextIntentId());
            SetIntProperty(serialized, "m_EnemyId", enemyId);
            SetStringProperty(serialized, "m_Form", form);
            SetEnumProperty(serialized, "m_Intent", (int)EnemyIntentType.Attack);
            SetIntProperty(serialized, "m_Value", 1);
            SetIntProperty(serialized, "m_Hits", 1);
            SetIntProperty(serialized, "m_BuffId", 0);
            SetIntProperty(serialized, "m_BuffStacks", 1);
            SetEnumProperty(serialized, "m_BuffTarget", (int)BuffTarget.Player);
            SetIntProperty(serialized, "m_Turns", -1);
            SetStringProperty(serialized, "m_Icon", string.Empty);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var entry = new IntentEntryEdit { Asset = intent, IsNew = true };
            m_IntentEntries.Add(entry);
            SortIntentEntries();
            m_SelectedIntent = m_IntentEntries.IndexOf(entry);
            m_IntentDirty = true;
            BuildList();
            BuildFields();
            UpdateIntentTabCaption();
        }

        private void DeleteIntentEntry()
        {
            if (m_SelectedIntent < 0 || m_SelectedIntent >= m_IntentEntries.Count)
            {
                return;
            }

            IntentEntryEdit entry = m_IntentEntries[m_SelectedIntent];
            if (entry.IsNew)
            {
                DestroyImmediate(entry.Asset);
            }
            else if (entry.Asset != null)
            {
                m_DeletedIntents.Add(entry.Asset);
            }

            m_IntentEntries.RemoveAt(m_SelectedIntent);
            m_SelectedIntent = m_IntentEntries.Count == 0
                ? -1
                : Mathf.Min(m_SelectedIntent, m_IntentEntries.Count - 1);
            m_IntentDirty = true;
            BuildList();
            BuildFields();
            UpdateIntentTabCaption();
        }

        private void MoveIntentEntry(int delta)
        {
            if (m_SelectedIntent < 0 || m_SelectedIntent >= m_IntentEntries.Count)
            {
                return;
            }

            IntentEntryEdit current = m_IntentEntries[m_SelectedIntent];
            var siblings = new List<IntentEntryEdit>();
            foreach (IntentEntryEdit entry in m_IntentEntries)
            {
                if (entry.Asset.EnemyId == current.Asset.EnemyId &&
                    entry.Asset.Form == current.Asset.Form)
                {
                    siblings.Add(entry);
                }
            }

            int index = siblings.IndexOf(current);
            int target = index + delta;
            if (index < 0 || target < 0 || target >= siblings.Count)
            {
                return;
            }

            IntentEntryEdit other = siblings[target];
            int currentId = GetIntentId(current.Asset);
            int otherId = GetIntentId(other.Asset);
            SetIntentIdPending(current.Asset, otherId);
            SetIntentIdPending(other.Asset, currentId);
            m_IntentDirty = true;
            SortIntentEntries();
            m_SelectedIntent = m_IntentEntries.IndexOf(current);
            BuildList();
            BuildFields();
        }

        private void UpdateIntentMoveButtons()
        {
            if (m_SelectedIntent < 0 || m_SelectedIntent >= m_IntentEntries.Count)
            {
                return;
            }

            IntentEntryEdit current = m_IntentEntries[m_SelectedIntent];
            int index = -1;
            int total = 0;
            foreach (IntentEntryEdit entry in m_IntentEntries)
            {
                if (entry.Asset.EnemyId != current.Asset.EnemyId ||
                    entry.Asset.Form != current.Asset.Form)
                {
                    continue;
                }

                if (ReferenceEquals(entry, current))
                {
                    index = total;
                }

                total++;
            }

            if (btnIntentUp != null) btnIntentUp.interactable = index > 0;
            if (btnIntentDown != null) btnIntentDown.interactable = index >= 0 && index < total - 1;
        }

        private static void SetIntentId(EnemyIntentDefinition intent, int id)
        {
            var serialized = new SerializedObject(intent);
            SetIntProperty(serialized, "m_Id", id);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(intent);
        }

        private static void SetStringProperty(SerializedObject serialized, string path, string value)
        {
            SerializedProperty property = serialized.FindProperty(path);
            if (property != null)
            {
                property.stringValue = value;
            }
        }

        private void UpdateIntentTabCaption()
        {
            if (btnTabIntent == null)
            {
                return;
            }

            if (m_IntentFilterEnemy > 0)
            {
                int visible = 0;
                foreach (IntentEntryEdit entry in m_IntentEntries)
                {
                    if (entry.Asset != null && entry.Asset.EnemyId == m_IntentFilterEnemy)
                    {
                        visible++;
                    }
                }

                SetButtonCaption(btnTabIntent,
                    "怪物意图 " + visible + "/" + m_IntentEntries.Count +
                    " · " + EnemyName(m_IntentFilterEnemy));
                return;
            }

            SetButtonCaption(btnTabIntent, "怪物意图 " + m_IntentEntries.Count);
        }

        private int ApplyIntentChanges()
        {
            int changed = 0;
            foreach (EnemyIntentDefinition intent in m_DeletedIntents)
            {
                if (intent != null)
                {
                    string path = AssetDatabase.GetAssetPath(intent);
                    if (!string.IsNullOrEmpty(path))
                    {
                        AssetDatabase.DeleteAsset(path);
                        changed++;
                    }
                }
            }

            m_DeletedIntents.Clear();

            int nextAssetId = NextIntentAssetId();
            foreach (IntentEntryEdit entry in m_IntentEntries)
            {
                if (!entry.IsNew)
                {
                    continue;
                }

                string path = "Assets/Game/Data/Generated/EnemyIntents/" + nextAssetId + ".asset";
                nextAssetId++;
                AssetDatabase.CreateAsset(entry.Asset, path);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                entry.IsNew = false;
                changed++;
            }

            m_IntentDirty = false;
            return changed;
        }

        private static int NextIntentAssetId()
        {
            int max = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:EnemyIntentDefinition",
                         new[] { "Assets/Game/Data/Generated/EnemyIntents" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                int slash = path.LastIndexOf('/');
                string name = slash >= 0 ? path.Substring(slash + 1) : path;
                if (name.EndsWith(".asset", StringComparison.Ordinal))
                {
                    name = name.Substring(0, name.Length - 6);
                }

                if (int.TryParse(name, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
                {
                    max = Mathf.Max(max, id);
                }
            }

            return max + 1;
        }

        /// <summary>只重收怪物意图数组；其余数组沿用原引用与原顺序。</summary>
        private static void RefreshIntentContent()
        {
            var content = Resources.Load<BattleContent>("BattleContent");
            if (content == null)
            {
                return;
            }

            var intents = new List<EnemyIntentDefinition>();
            var seen = new HashSet<EnemyIntentDefinition>();
            if (content.EnemyIntents != null)
            {
                foreach (EnemyIntentDefinition existing in content.EnemyIntents)
                {
                    if (existing != null)
                    {
                        intents.Add(existing);
                        seen.Add(existing);
                    }
                }
            }

            foreach (EnemyIntentDefinition intent in LoadAll<EnemyIntentDefinition>(
                         "Assets/Game/Data/Generated/EnemyIntents"))
            {
                if (!seen.Contains(intent))
                {
                    intents.Add(intent);
                }
            }

            content.SetContent(content.Cards, content.Enemies, content.Keywords,
                content.StarterDeck, intents.ToArray(), content.Encounters, content.Buffs);

            EditorUtility.SetDirty(content);
            AssetDatabase.SaveAssets();
        }

        // ---------------------------------------------------------------- 初始卡组

        private void LoadStarterEntries()
        {
            m_StarterEntries.Clear();
            m_DeletedStarter.Clear();
            m_StarterLoaded = true;
            m_StarterDirty = false;
            m_SelectedStarter = -1;

            var content = Resources.Load<BattleContent>("BattleContent");
            if (content != null && content.StarterDeck != null)
            {
                foreach (StarterDeckEntry entry in content.StarterDeck)
                {
                    if (entry == null || entry.Preset != m_StarterPreset)
                    {
                        continue;
                    }

                    m_StarterEntries.Add(new StarterEntryEdit
                    {
                        Asset = entry,
                        CardId = entry.CardId,
                        Count = Mathf.Max(1, entry.Count),
                        Preset = entry.Preset,
                        DeckName = entry.DeckName,
                    });
                }
            }

            m_StarterEntries.Sort((a, b) => a.CardId.CompareTo(b.CardId));
            m_SelectedStarter = m_StarterEntries.Count > 0 ? 0 : -1;
            UpdateStarterTabCaption();
        }

        private int StarterTotalCount()
        {
            int total = 0;
            foreach (StarterEntryEdit entry in m_StarterEntries)
            {
                total += Mathf.Max(0, entry.Count);
            }

            return total;
        }

        private void UpdateStarterTabCaption()
        {
            if (btnTabDeck != null)
            {
                SetButtonCaption(btnTabDeck, "初始卡组 " + StarterTotalCount());
            }
        }

        private void BuildStarterPage()
        {
            if (goStarterPanel == null)
            {
                return;
            }

            BuildStarterPresetTabs();
            BuildStarterPool();
            BuildStarterDeck();
            SetStatus("点左侧卡牌加入一张，点右侧卡牌移出一张 · 保存后下一局新游戏生效");
        }

        /// <summary>当前正在编辑第几套初始预设（1 起）。</summary>
        private int m_StarterPreset = 1;

        /// <summary>两套预设的显示名（从数据里读，缺省时用「预设 N」）。</summary>
        private string StarterPresetName(int preset)
        {
            foreach (StarterEntryEdit entry in m_StarterEntries)
            {
                if (entry.Preset == preset && !string.IsNullOrEmpty(entry.DeckName))
                {
                    return entry.DeckName;
                }
            }

            // 当前这套还没加载（比如刚切过去）时，从数据表里查一次
            var content = Resources.Load<BattleContent>("BattleContent");
            if (content != null && content.StarterDeck != null)
            {
                foreach (StarterDeckEntry entry in content.StarterDeck)
                {
                    if (entry != null && entry.Preset == preset && !string.IsNullOrEmpty(entry.DeckName))
                    {
                        return entry.DeckName;
                    }
                }
            }

            return "预设 " + preset;
        }

        private readonly List<GameObject> m_StarterPresetTabs = new List<GameObject>();

        /// <summary>初始卡组顶部的分页：预设 1 / 预设 2。</summary>
        private void BuildStarterPresetTabs()
        {
            foreach (GameObject go in m_StarterPresetTabs)
            {
                if (go != null)
                {
                    Destroy(go);
                }
            }

            m_StarterPresetTabs.Clear();

            Transform parent = txtStarterPoolHeader != null
                ? txtStarterPoolHeader.transform.parent
                : goStarterPanel;

            for (int preset = 1; preset <= StarterPresetCount; preset++)
            {
                int captured = preset;
                bool active = preset == m_StarterPreset;
                var button = UiFactory.CreateButton(parent, "btnStarterPreset" + preset,
                    StarterPresetName(preset),
                    active ? new Color(0.85f, 0.68f, 0.28f) : new Color(0.28f, 0.25f, 0.32f),
                    new Vector2(180f, 44f), new Vector2(0f, 1f),
                    new Vector2(20f + (preset - 1) * 196f, -30f),
                    active ? new Color(0.1f, 0.08f, 0.06f) : new Color(0.85f, 0.85f, 0.9f));

                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => SwitchStarterPreset(captured));
                m_StarterPresetTabs.Add(button.gameObject);
            }
        }

        /// <summary>可配置的预设套数（分页数量）。</summary>
        private const int StarterPresetCount = 2;

        /// <summary>
        /// 切到另一套预设。
        ///
        /// 当前这套有未保存改动时，走**完整的 Save()** 而不是只调 ApplyStarterChanges：
        /// 后者不会刷新 BattleContent、也不会处理其它页签的待保存改动，
        /// 以前就因此出现过「切了预设之后两套数据对不上」的问题。
        /// </summary>
        private void SwitchStarterPreset(int preset)
        {
            if (preset == m_StarterPreset)
            {
                return;
            }

            if (m_StarterDirty || m_DeletedStarter.Count > 0)
            {
                Save();
            }

            m_StarterPreset = preset;
            m_StarterLoaded = false;
            LoadStarterEntries();
            BuildStarterPage();
            SetStatus("已切到「" + StarterPresetName(preset) + "」，改完记得点保存");
        }

        private void BuildStarterPool()
        {
            if (goStarterPoolContent == null)
            {
                return;
            }

            ClearStarterCells(m_StarterPoolCells, goStarterPoolContent);
            foreach (CardDefinition card in m_Cards)
            {
                m_StarterPoolCells.Add(CreateStarterCardCell(goStarterPoolContent, card, false, 0));
            }

            LayoutStarterGrid(goStarterPoolContent, scrollStarterPool, m_StarterPoolCells);
            if (txtStarterPoolHeader != null)
            {
                txtStarterPoolHeader.text = "全牌池 · " + m_Cards.Count + " 张";
            }
        }

        private void BuildStarterDeck()
        {
            if (goStarterDeckContent == null)
            {
                return;
            }

            ClearStarterCells(m_StarterDeckCells, goStarterDeckContent);
            foreach (StarterEntryEdit entry in m_StarterEntries)
            {
                CardDefinition card = FindCard(entry.CardId);
                if (card != null)
                {
                    m_StarterDeckCells.Add(CreateStarterCardCell(goStarterDeckContent, card, true, entry.Count));
                }
            }

            LayoutStarterGrid(goStarterDeckContent, scrollStarterDeck, m_StarterDeckCells);
            if (txtStarterDeckHeader != null)
            {
                txtStarterDeckHeader.text = "初始卡组 · " + StarterTotalCount() + " 张";
            }

            UpdateStarterTabCaption();
        }

        private CardDefinition FindCard(int cardId)
        {
            foreach (CardDefinition card in m_Cards)
            {
                if (card.Id == cardId)
                {
                    return card;
                }
            }

            return null;
        }

        private GameObject CreateStarterCardCell(RectTransform content, CardDefinition def,
            bool inDeck, int count)
        {
            RectTransform cell = UiFactory.CreateRect(content,
                "StarterCard_" + def.Id + "_" + (inDeck ? "D" : "P"));
            cell.anchorMin = new Vector2(0.5f, 0.5f);
            cell.anchorMax = new Vector2(0.5f, 0.5f);
            cell.pivot = new Vector2(0.5f, 0.5f);
            cell.sizeDelta = new Vector2(CardView.CardWidth, CardView.CardHeight);

            CardView view = CardView.Create(cell, new CardInstance(def));
            if (view != null)
            {
                view.Rect.anchoredPosition = Vector2.zero;
                view.ChoiceMode = true;
                view.Interactable = true;
                view.Clicked += _ => OnStarterCardClicked(def.Id, inDeck);
            }

            if (count > 1)
            {
                AddStarterBadge(cell, "×" + count);
            }

            return cell.gameObject;
        }

        private void OnStarterCardClicked(int cardId, bool inDeck)
        {
            if (inDeck)
            {
                RemoveStarterCopy(cardId);
            }
            else
            {
                AddStarterCopy(cardId);
            }
        }

        private void AddStarterCopy(int cardId)
        {
            StarterEntryEdit entry = FindStarterEntry(cardId);
            if (entry != null && entry.Count >= 99)
            {
                SetStatus("单张卡最多 99 张");
                return;
            }

            if (entry == null)
            {
                // 必须带上当前预设：漏了 Preset 就会默认成 1，导致「在预设 2 里加牌却存到预设 1」
                entry = new StarterEntryEdit
                {
                    CardId = cardId,
                    Count = 1,
                    Preset = m_StarterPreset,
                    DeckName = StarterPresetName(m_StarterPreset),
                };
                m_StarterEntries.Add(entry);
                m_StarterEntries.Sort((a, b) => a.CardId.CompareTo(b.CardId));
            }
            else
            {
                entry.Count++;
            }

            m_StarterDirty = true;
            BuildStarterDeck();
            SetStatus("共 " + StarterTotalCount() + " 张 · 保存后下一局新游戏生效");
        }

        private void RemoveStarterCopy(int cardId)
        {
            StarterEntryEdit entry = FindStarterEntry(cardId);
            if (entry == null)
            {
                return;
            }

            entry.Count--;
            if (entry.Count <= 0)
            {
                m_StarterEntries.Remove(entry);
                if (entry.Asset != null)
                {
                    m_DeletedStarter.Add(entry.Asset);
                }
            }

            m_StarterDirty = true;
            BuildStarterDeck();
            SetStatus("共 " + StarterTotalCount() + " 张 · 保存后下一局新游戏生效");
        }

        private StarterEntryEdit FindStarterEntry(int cardId)
        {
            foreach (StarterEntryEdit entry in m_StarterEntries)
            {
                if (entry.CardId == cardId)
                {
                    return entry;
                }
            }

            return null;
        }

        private static void AddStarterBadge(RectTransform cell, string text)
        {
            RectTransform badge = UiFactory.CreateRect(cell, "goBadge_" + text);
            badge.anchorMin = new Vector2(1f, 0f);
            badge.anchorMax = new Vector2(1f, 0f);
            badge.pivot = new Vector2(1f, 0f);
            badge.anchoredPosition = new Vector2(-8f, 8f);
            badge.sizeDelta = new Vector2(58f, 30f);

            var image = badge.gameObject.AddComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0.78f);
            image.raycastTarget = false;

            TextMeshProUGUI label = UiFactory.CreateLabel(badge, "txtBadge", text, 20f,
                Color.white, badge.sizeDelta, new Vector2(0.5f, 0.5f), Vector2.zero);
            label.raycastTarget = false;
        }

        private void LayoutStarterGrid(RectTransform content, ScrollRect scroll,
            List<GameObject> cells)
        {
            const float padding = 20f;
            const float gap = 20f;
            if (content == null)
            {
                return;
            }

            if (cells.Count == 0)
            {
                content.sizeDelta = new Vector2(0f, padding * 2f);
                return;
            }

            Canvas.ForceUpdateCanvases();
            float width = scroll != null && scroll.viewport != null
                ? scroll.viewport.rect.width
                : 792f;
            float cellWidth = CardView.CardWidth;
            float cellHeight = CardView.CardHeight;
            int columns = Mathf.FloorToInt((width + gap) / (cellWidth + gap));
            columns = Mathf.Clamp(columns, 1, cells.Count);

            int rows = Mathf.CeilToInt(cells.Count / (float)columns);
            float contentHeight = padding * 2f + rows * cellHeight +
                                  Mathf.Max(0, rows - 1) * gap;
            content.sizeDelta = new Vector2(0f, contentHeight);

            float centerY = contentHeight * 0.5f;
            for (int i = 0; i < cells.Count; i++)
            {
                if (cells[i] == null)
                {
                    continue;
                }

                int row = i / columns;
                int column = i % columns;
                int inRow = Mathf.Min(columns, cells.Count - row * columns);
                float rowWidth = inRow * cellWidth + (inRow - 1) * gap;
                float left = -rowWidth * 0.5f + cellWidth * 0.5f;

                ((RectTransform)cells[i].transform).anchoredPosition = new Vector2(
                    left + column * (cellWidth + gap),
                    centerY - padding - cellHeight * 0.5f - row * (cellHeight + gap));
            }
        }

        private static void ClearStarterCells(List<GameObject> cells, RectTransform content)
        {
            foreach (GameObject cell in cells)
            {
                if (cell != null)
                {
                    cell.SetActive(false);
                    Destroy(cell);
                }
            }

            cells.Clear();
        }

        private void BuildStarterList()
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
            int count = m_StarterEntries.Count;

            for (int i = 0; i < count; i++)
            {
                int index = i;
                StarterEntryEdit entry = m_StarterEntries[i];
                Button item = Instantiate(btnItemTemplate, goListContent, false);
                item.gameObject.SetActive(true);
                item.name = "Item_" + index;

                var rect = (RectTransform)item.transform;
                rect.sizeDelta = new Vector2(width, ListItemHeight);
                rect.anchoredPosition = new Vector2(0f, -4f - index * (ListItemHeight + ListItemGap));

                SetButtonCaption(item, CardName(entry.CardId) + "  ×" + entry.Count);
                SetListItemArt(item, CardArt(entry.CardId));

                item.onClick.RemoveAllListeners();
                item.onClick.AddListener(() =>
                {
                    m_SelectedStarter = index;
                    BuildFields();
                    RefreshItemColors();
                });

                m_ListItems.Add(item.gameObject);
            }

            goListContent.sizeDelta = new Vector2(0f,
                8f + count * (ListItemHeight + ListItemGap));
            RefreshItemColors();
        }

        private string CardName(int id)
        {
            foreach (CardDefinition card in m_Cards)
            {
                if (card.Id == id)
                {
                    return card.Front.DisplayName;
                }
            }

            return "?" + id;
        }

        private Sprite CardArt(int id)
        {
            foreach (CardDefinition card in m_Cards)
            {
                if (card.Id == id)
                {
                    return card.Front.Art;
                }
            }

            return null;
        }

        private int CardIndex(int id)
        {
            for (int i = 0; i < m_Cards.Count; i++)
            {
                if (m_Cards[i].Id == id)
                {
                    return i;
                }
            }

            return -1;
        }

        private void BuildStarterFields()
        {
            if (m_SelectedStarter < 0 || m_SelectedStarter >= m_StarterEntries.Count)
            {
                SetStatus("左侧选择一条初始卡牌；点「添加卡牌」新增");
                if (btnDeleteStarter != null) btnDeleteStarter.interactable = false;
                return;
            }

            StarterEntryEdit entry = m_StarterEntries[m_SelectedStarter];
            CreateStarterCardRow(entry, 0);
            CreateStarterCountRow(entry, 1);

            if (goEditContent != null)
            {
                goEditContent.sizeDelta = new Vector2(0f, 8f + 2 * (RowHeight + RowGap));
            }

            SetStatus("共 " + StarterTotalCount() + " 张 · 保存后下一局新游戏生效");
            if (btnDeleteStarter != null) btnDeleteStarter.interactable = true;
        }

        private void CreateStarterCardRow(StarterEntryEdit entry, int index)
        {
            GameObject go = Instantiate(goRowTemplate.gameObject, goEditContent, false);
            go.SetActive(true);
            go.name = "Row_" + index;
            ((RectTransform)go.transform).anchoredPosition =
                new Vector2(0f, -6f - index * (RowHeight + RowGap));
            m_PoolFieldRows.Add(go);

            var label = go.transform.Find("txtLabel") != null
                ? go.transform.Find("txtLabel").GetComponent<TextMeshProUGUI>() : null;
            var input = go.transform.Find("inputField") != null
                ? go.transform.Find("inputField").GetComponent<TMP_InputField>() : null;
            var dropdown = go.transform.Find("dropdown") != null
                ? go.transform.Find("dropdown").GetComponent<TMP_Dropdown>() : null;
            var minus = go.transform.Find("btnMinus");
            var plus = go.transform.Find("btnPlus");

            if (label != null) label.text = "卡牌";
            if (input != null) input.gameObject.SetActive(false);
            if (minus != null) minus.gameObject.SetActive(false);
            if (plus != null) plus.gameObject.SetActive(false);

            if (dropdown == null)
            {
                return;
            }

            dropdown.gameObject.SetActive(true);
            dropdown.onValueChanged.RemoveAllListeners();
            dropdown.ClearOptions();
            var options = new List<string>(m_Cards.Count);
            foreach (CardDefinition card in m_Cards)
            {
                options.Add(card.Id + "  " + card.Front.DisplayName);
            }

            dropdown.AddOptions(options);
            dropdown.SetValueWithoutNotify(Mathf.Max(0, CardIndex(entry.CardId)));
            dropdown.RefreshShownValue();
            dropdown.onValueChanged.AddListener(value =>
            {
                if (value >= 0 && value < m_Cards.Count)
                {
                    entry.CardId = m_Cards[value].Id;
                    m_StarterDirty = true;
                    BuildList();
                    UpdateStarterTabCaption();
                }
            });
        }

        private void CreateStarterCountRow(StarterEntryEdit entry, int index)
        {
            GameObject go = Instantiate(goRowTemplate.gameObject, goEditContent, false);
            go.SetActive(true);
            go.name = "Row_" + index;
            ((RectTransform)go.transform).anchoredPosition =
                new Vector2(0f, -6f - index * (RowHeight + RowGap));
            m_PoolFieldRows.Add(go);

            var label = go.transform.Find("txtLabel") != null
                ? go.transform.Find("txtLabel").GetComponent<TextMeshProUGUI>() : null;
            var input = go.transform.Find("inputField") != null
                ? go.transform.Find("inputField").GetComponent<TMP_InputField>() : null;
            var dropdown = go.transform.Find("dropdown");
            var minus = go.transform.Find("btnMinus") != null
                ? go.transform.Find("btnMinus").GetComponent<Button>() : null;
            var plus = go.transform.Find("btnPlus") != null
                ? go.transform.Find("btnPlus").GetComponent<Button>() : null;

            if (label != null) label.text = "数量";
            if (dropdown != null) dropdown.gameObject.SetActive(false);

            if (input != null)
            {
                input.gameObject.SetActive(true);
                input.contentType = TMP_InputField.ContentType.IntegerNumber;
                input.characterLimit = 2;
                input.SetTextWithoutNotify(entry.Count.ToString());
                input.onValueChanged.RemoveAllListeners();
                input.onValueChanged.AddListener(text =>
                {
                    if (int.TryParse(text, out int value) && value >= 1 && value <= 99)
                    {
                        entry.Count = value;
                        m_StarterDirty = true;
                        BuildList();
                        UpdateStarterTabCaption();
                        SetStatus("共 " + StarterTotalCount() + " 张 · 保存后下一局新游戏生效");
                    }
                });
            }

            if (minus != null)
            {
                minus.gameObject.SetActive(true);
                minus.onClick.RemoveAllListeners();
                minus.onClick.AddListener(() => SetStarterCount(entry, entry.Count - 1, input));
            }

            if (plus != null)
            {
                plus.gameObject.SetActive(true);
                plus.onClick.RemoveAllListeners();
                plus.onClick.AddListener(() => SetStarterCount(entry, entry.Count + 1, input));
            }
        }

        private void SetStarterCount(StarterEntryEdit entry, int value, TMP_InputField input)
        {
            int clamped = Mathf.Clamp(value, 1, 99);
            entry.Count = clamped;
            m_StarterDirty = true;
            if (input != null)
            {
                input.SetTextWithoutNotify(clamped.ToString());
            }

            BuildList();
            UpdateStarterTabCaption();
            SetStatus("共 " + StarterTotalCount() + " 张 · 保存后下一局新游戏生效");
        }

        private void AddStarterEntry()
        {
            if (m_Cards.Count == 0)
            {
                SetStatus("没有可用的卡牌");
                return;
            }

            int cardId = m_Cards[0].Id;
            foreach (CardDefinition card in m_Cards)
            {
                bool used = false;
                foreach (StarterEntryEdit edit in m_StarterEntries)
                {
                    if (edit.CardId == card.Id)
                    {
                        used = true;
                        break;
                    }
                }

                if (!used)
                {
                    cardId = card.Id;
                    break;
                }
            }

            var entry = new StarterEntryEdit
            {
                CardId = cardId,
                Count = 1,
                Preset = m_StarterPreset,
                DeckName = StarterPresetName(m_StarterPreset),
            };
            m_StarterEntries.Add(entry);
            m_StarterEntries.Sort((a, b) => a.CardId.CompareTo(b.CardId));
            m_SelectedStarter = m_StarterEntries.IndexOf(entry);
            m_StarterDirty = true;
            BuildList();
            BuildFields();
            UpdateStarterTabCaption();
        }

        private void DeleteStarterEntry()
        {
            if (m_SelectedStarter < 0 || m_SelectedStarter >= m_StarterEntries.Count)
            {
                return;
            }

            StarterEntryEdit entry = m_StarterEntries[m_SelectedStarter];
            if (entry.Asset != null)
            {
                m_DeletedStarter.Add(entry.Asset);
            }

            m_StarterEntries.RemoveAt(m_SelectedStarter);
            m_SelectedStarter = m_StarterEntries.Count == 0
                ? -1
                : Mathf.Min(m_SelectedStarter, m_StarterEntries.Count - 1);
            m_StarterDirty = true;
            BuildList();
            BuildFields();
            UpdateStarterTabCaption();
        }

        private int ApplyStarterChanges()
        {
            int changed = 0;
            foreach (StarterDeckEntry entry in m_DeletedStarter)
            {
                if (entry != null)
                {
                    string path = AssetDatabase.GetAssetPath(entry);
                    if (!string.IsNullOrEmpty(path))
                    {
                        AssetDatabase.DeleteAsset(path);
                        changed++;
                    }
                }
            }

            m_DeletedStarter.Clear();

            int nextAssetId = NextStarterAssetId();
            foreach (StarterEntryEdit edit in m_StarterEntries)
            {
                bool isNew = edit.Asset == null;
                if (isNew)
                {
                    edit.Asset = ScriptableObject.CreateInstance<StarterDeckEntry>();
                    string path = "Assets/Game/Data/Generated/StarterDeck/" + nextAssetId + ".asset";
                    AssetDatabase.CreateAsset(edit.Asset, path);
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                }

                var serialized = new SerializedObject(edit.Asset);
                if (isNew)
                {
                    // 主键 = 资产文件名；已有资产保持原主键不动
                    SetIntProperty(serialized, "m_Id", nextAssetId);
                }

                if (isNew)
                {
                    nextAssetId++;
                }

                SetIntProperty(serialized, "m_CardId", edit.CardId);
                SetIntProperty(serialized, "m_Count", Mathf.Max(1, edit.Count));
                SetIntProperty(serialized, "m_Preset", edit.Preset <= 0 ? 1 : edit.Preset);
                // 名字不能写空：写空的话这套牌在界面里就会显示成「预设 N」
                string deckName = string.IsNullOrEmpty(edit.DeckName)
                    ? StarterPresetName(edit.Preset <= 0 ? 1 : edit.Preset)
                    : edit.DeckName;
                SetStringProperty(serialized, "m_DeckName", deckName);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(edit.Asset);
                changed++;
            }

            m_StarterDirty = false;
            return changed;
        }

        private static int NextStarterAssetId()
        {
            int max = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:StarterDeckEntry",
                         new[] { "Assets/Game/Data/Generated/StarterDeck" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                int slash = path.LastIndexOf('/');
                string name = slash >= 0 ? path.Substring(slash + 1) : path;
                if (name.EndsWith(".asset", StringComparison.Ordinal))
                {
                    name = name.Substring(0, name.Length - 6);
                }

                if (int.TryParse(name, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
                {
                    max = Mathf.Max(max, id);
                }
            }

            return max + 1;
        }

        /// <summary>只重收初始卡组数组；卡牌/敌人等数组沿用原引用与原顺序。</summary>
        private static void RefreshStarterContent()
        {
            var content = Resources.Load<BattleContent>("BattleContent");
            if (content == null)
            {
                return;
            }

            var entries = new List<StarterDeckEntry>();
            var seen = new HashSet<StarterDeckEntry>();
            if (content.StarterDeck != null)
            {
                foreach (StarterDeckEntry existing in content.StarterDeck)
                {
                    if (existing != null)
                    {
                        entries.Add(existing);
                        seen.Add(existing);
                    }
                }
            }

            foreach (StarterDeckEntry entry in LoadAll<StarterDeckEntry>(
                         "Assets/Game/Data/Generated/StarterDeck"))
            {
                if (!seen.Contains(entry))
                {
                    entries.Add(entry);
                }
            }

            content.SetContent(content.Cards, content.Enemies, content.Keywords,
                entries.ToArray(), content.EnemyIntents, content.Encounters, content.Buffs);

            EditorUtility.SetDirty(content);
            AssetDatabase.SaveAssets();
        }

        private void Save()
        {
            FlushRows();

            bool poolsTouched = m_PoolDirty || m_DeletedRows.Count > 0;
            bool starterTouched = m_StarterDirty || m_DeletedStarter.Count > 0;
            bool intentsTouched = m_IntentDirty || m_DeletedIntents.Count > 0;
            int fieldChanges = ApplyPending();
            int poolChanges = poolsTouched ? ApplyPoolChanges() : 0;
            int starterChanges = starterTouched ? ApplyStarterChanges() : 0;
            int intentChanges = intentsTouched ? ApplyIntentChanges() : 0;

            if (fieldChanges == 0 && poolChanges == 0 && starterChanges == 0 &&
                intentChanges == 0)
            {
                SetStatus("没有需要保存的修改");
                return;
            }

            AssetDatabase.SaveAssets();

            if (poolsTouched)
            {
                // EncounterEntry 有新增/删除，内容索引必须重收一遍
                RefreshContentIndex();
                EncounterDraw.ResetAll();
                m_PoolsLoaded = false;
                LoadPoolGroups();
            }

            if (starterTouched)
            {
                RefreshStarterContent();
                m_StarterLoaded = false;
                LoadStarterEntries();
            }

            if (intentsTouched)
            {
                RefreshIntentContent();
                m_IntentsLoaded = false;
                LoadIntentEntries();
            }

            BuildList();
            BuildFields();

            if (poolsTouched || starterTouched || intentsTouched)
            {
                m_OnSaved?.Invoke();
            }

            string message = "已保存 " + fieldChanges + " 个对象";
            if (poolChanges > 0)
            {
                message += " / " + poolChanges + " 条怪物池记录";
            }

            if (starterChanges > 0)
            {
                message += " / " + starterChanges + " 条初始卡组";
            }

            if (intentChanges > 0)
            {
                message += " / " + intentChanges + " 条怪物意图";
            }

            // 数据源就是这些 SO 资产（xlsx 那一层已废弃），保存即生效
            SetStatus(message + "；立即生效");
        }

        /// <summary>把字段编辑写进对应资产，返回改动的对象数。</summary>
        private int ApplyPending()
        {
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
            return changed;
        }

        /// <summary>
        /// 怪物池改动落盘：删掉被删组合的行，按成员顺序更新/新建 EncounterEntry，
        /// 多余的旧行删掉。返回写入的记录数。
        /// </summary>
        private int ApplyPoolChanges()
        {
            NormalizeGroupNumbers();

            int changed = 0;
            foreach (EncounterEntry row in m_DeletedRows)
            {
                if (row != null)
                {
                    string path = AssetDatabase.GetAssetPath(row);
                    if (!string.IsNullOrEmpty(path))
                    {
                        AssetDatabase.DeleteAsset(path);
                        changed++;
                    }
                }
            }

            m_DeletedRows.Clear();

            int nextAssetId = NextEncounterAssetId();
            foreach (PoolGroup group in m_PoolGroups)
            {
                if (group.Members.Count == 0)
                {
                    continue;
                }

                for (int i = group.Rows.Count - 1; i >= group.Members.Count; i--)
                {
                    EncounterEntry extra = group.Rows[i];
                    group.Rows.RemoveAt(i);
                    if (extra != null)
                    {
                        string path = AssetDatabase.GetAssetPath(extra);
                        if (!string.IsNullOrEmpty(path))
                        {
                            AssetDatabase.DeleteAsset(path);
                            changed++;
                        }
                    }
                }

                for (int i = 0; i < group.Members.Count; i++)
                {
                    EncounterEntry row;
                    if (i < group.Rows.Count)
                    {
                        row = group.Rows[i];
                    }
                    else
                    {
                        row = ScriptableObject.CreateInstance<EncounterEntry>();
                        string path = "Assets/Game/Data/Generated/Encounters/" + nextAssetId + ".asset";
                        nextAssetId++;
                        AssetDatabase.CreateAsset(row, path);
                        // 新资产要先进资产库，否则紧接着的 SerializedObject 写入可能落空（字段全是 0）
                        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                        group.Rows.Add(row);
                    }

                    var serialized = new SerializedObject(row);
                    SetEnumProperty(serialized, "m_Pool", (int)group.Pool);
                    SetIntProperty(serialized, "m_Group", group.Group);
                    SetIntProperty(serialized, "m_Order", i);
                    SetIntProperty(serialized, "m_EnemyId", group.Members[i]);
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(row);
                    changed++;
                }

                group.IsNew = false;
            }

            m_PoolDirty = false;
            return changed;
        }

        /// <summary>同池的组合编号去重/补号，避免保存后两个组合并成一组。</summary>
        private void NormalizeGroupNumbers()
        {
            foreach (EnemyPool pool in (EnemyPool[])Enum.GetValues(typeof(EnemyPool)))
            {
                var used = new HashSet<int>();
                int next = 1;
                foreach (PoolGroup group in m_PoolGroups)
                {
                    if (group.Pool != pool)
                    {
                        continue;
                    }

                    if (group.Group <= 0 || used.Contains(group.Group))
                    {
                        while (used.Contains(next))
                        {
                            next++;
                        }

                        group.Group = next;
                    }

                    used.Add(group.Group);
                    next = Mathf.Max(next, group.Group + 1);
                }
            }
        }

        private static int NextEncounterAssetId()
        {
            int max = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:EncounterEntry",
                         new[] { "Assets/Game/Data/Generated/Encounters" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                int slash = path.LastIndexOf('/');
                string name = slash >= 0 ? path.Substring(slash + 1) : path;
                if (name.EndsWith(".asset", StringComparison.Ordinal))
                {
                    name = name.Substring(0, name.Length - 6);
                }

                if (int.TryParse(name, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
                {
                    max = Mathf.Max(max, id);
                }
            }

            return max + 1;
        }

        private static void SetIntProperty(SerializedObject serialized, string path, int value)
        {
            SerializedProperty property = serialized.FindProperty(path);
            if (property != null)
            {
                property.intValue = value;
            }
        }

        private static void SetEnumProperty(SerializedObject serialized, string path, int value)
        {
            SerializedProperty property = serialized.FindProperty(path);
            if (property != null)
            {
                property.enumValueIndex = value;
            }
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
            // 新增但没保存的意图只是内存对象，关闭时清掉
            foreach (IntentEntryEdit entry in m_IntentEntries)
            {
                if (entry.IsNew && entry.Asset != null)
                {
                    DestroyImmediate(entry.Asset);
                }
            }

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
            return string.IsNullOrEmpty(name) ? "(无名卡 " + card.Id + ")" : name;
        }

        private static string DescribeEnemy(EnemyDefinition enemy)
        {
            string name = enemy.Front.DisplayName;
            return string.IsNullOrEmpty(name) ? "(无名敌人 " + enemy.Id + ")" : name;
        }

        private Sprite FirstMemberArt(PoolGroup group)
        {
            if (group.Members.Count == 0)
            {
                return null;
            }

            foreach (EnemyDefinition enemy in m_Enemies)
            {
                if (enemy.Id == group.Members[0])
                {
                    return enemy.Front.Art;
                }
            }

            return null;
        }

        private static void SetListItemArt(Button button, Sprite art)
        {
            if (button == null)
            {
                return;
            }

            Transform thumb = button.transform.Find("imgThumb");
            var image = thumb != null ? thumb.GetComponent<Image>() : null;
            if (image == null)
            {
                return;
            }

            image.sprite = art;
            image.color = art != null
                ? Color.white
                : new Color(0.18f, 0.20f, 0.24f, 1f);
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

        /// <summary>被禁用的条目在列表里名字淡化，一眼能看出不会被抽到。</summary>
        private static void SetButtonCaptionDimmed(Button button, bool dimmed)
        {
            if (button == null)
            {
                return;
            }

            TextMeshProUGUI text = button.GetComponentInChildren<TextMeshProUGUI>(true);
            if (text != null)
            {
                text.color = dimmed
                    ? new Color(0.62f, 0.62f, 0.62f, 0.45f)
                    : Color.white;
            }

            var image = button.GetComponent<Image>();
            if (image != null)
            {
                image.color = dimmed
                    ? new Color(0.10f, 0.11f, 0.14f, 0.55f)
                    : image.color;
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
