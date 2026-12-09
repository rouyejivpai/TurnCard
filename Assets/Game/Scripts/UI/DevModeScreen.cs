using System;
using System.Collections.Generic;
using TMPro;
using TurnCard.Game.Battle;
using TurnCard.Game.Data;
using TurnCard.UIBind;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 开发者模式界面（两阶段）：
    /// <list type="number">
    /// <item>卡组构建：左侧全牌池，右侧卡组；</item>
    /// <item>敌人选择：左侧全部敌人，右侧已选（最多 3 个）。</item>
    /// </list>
    ///
    /// 结构与坐标来自预制体 <c>Resources/UI/Flow/DevModeScreenWindow</c>（UIBind 绑定）。
    /// 卡牌/敌人本身按数量在运行时摆放（和牌堆、奖励界面一样）。
    ///
    /// 交互同时支持点击与拖拽：
    /// <list type="bullet">
    /// <item>点左侧：加入右侧；点右侧：移除一份；</item>
    /// <item>拖左 → 右：加入；拖右 → 左：移除；</item>
    /// <item>在右侧内部拖动：调整顺序（重复卡按一组处理，显示 ×N）。</item>
    /// </list>
    /// </summary>
    public partial class DevModeScreen : UIBindWindow
    {
        /// <summary>预制体路径（Resources 下，无扩展名）。</summary>
        public const string ResourcePath = "UI/Flow/DevModeScreenWindow";

        /// <summary>网格间距与内边距（卡牌尺寸直接取预制体）。</summary>
        private const float CellGap = 20f;
        private const float GridPadding = 20f;

        /// <summary>一场战斗最多几个敌人（战斗界面按 3 个站位设计）。</summary>
        public const int MaxEnemies = 3;

        private sealed class CardEntry
        {
            public CardDefinition Def;
            public int Count;
        }

        private sealed class EnemyEntry
        {
            public EnemyDefinition Def;
            public int Count;
        }

        /// <summary>Encounters 表里的一个阵容（同 group 的多行）。</summary>
        private sealed class EnemyGroupInfo
        {
            public int Group;
            public EnemyPool Pool;
            public readonly List<int> Members = new List<int>();
        }

        // ---- 数据 ----
        private readonly List<CardDefinition> m_Pool = new List<CardDefinition>();
        private readonly List<EnemyDefinition> m_EnemyPool = new List<EnemyDefinition>();
        private readonly List<CardEntry> m_Deck = new List<CardEntry>();
        private readonly List<EnemyEntry> m_Enemies = new List<EnemyEntry>();
        private readonly Dictionary<int, CardDefinition> m_CardById =
            new Dictionary<int, CardDefinition>();
        private readonly Dictionary<int, EnemyDefinition> m_EnemyById =
            new Dictionary<int, EnemyDefinition>();

        // 敌人选择页的「怪物组合」视图（来自 Encounters 表）
        private readonly List<EnemyGroupInfo> m_EnemyGroups = new List<EnemyGroupInfo>();
        private readonly List<GameObject> m_GroupCells = new List<GameObject>();
        private Button m_BtnGroupMode;
        private bool m_ShowGroups;

        // ---- 视图 ----
        private readonly List<GameObject> m_PoolCells = new List<GameObject>();
        private readonly List<GameObject> m_DeckCells = new List<GameObject>();
        private readonly List<GameObject> m_EnemyCells = new List<GameObject>();
        private readonly List<GameObject> m_PickCells = new List<GameObject>();

        // ---- 回调与阶段 ----
        private Action<int[], int[]> m_Confirm;
        private Action m_Back;
        private Action m_OnDesigner;
        private int m_Stage;

        // ---- 拖拽状态 ----
        private GameObject m_Ghost;
        private GameObject m_DragSourceCell;
        private bool m_Dragging;
        private bool m_DragEnemy;
        private bool m_DragFromRight;
        private int m_DragIndex;

        protected override void OnShow()
        {
            // 预制体里的字体是生成当时写进去的，这里统一成当前全局字体
            UiFactory.EnsureFont(transform);
            WireButtons();
        }

        private void WireButtons()
        {
            if (btnBack != null)
            {
                btnBack.onClick.RemoveAllListeners();
                btnBack.onClick.AddListener(() => m_Back?.Invoke());
            }

            if (btnPrev != null)
            {
                btnPrev.onClick.RemoveAllListeners();
                btnPrev.onClick.AddListener(() => ShowStage(0));
            }

            if (btnNext != null)
            {
                btnNext.onClick.RemoveAllListeners();
                btnNext.onClick.AddListener(OnNextClicked);
            }

#if UNITY_EDITOR
            // 设计者模式只在编辑器里开放：保存要写 Generated 资产
            if (btnDesigner != null)
            {
                btnDesigner.gameObject.SetActive(true);
                btnDesigner.onClick.RemoveAllListeners();
                btnDesigner.onClick.AddListener(() => m_OnDesigner?.Invoke());
            }
#else
            if (btnDesigner != null)
            {
                btnDesigner.gameObject.SetActive(false);
            }
#endif
        }

        // ---------------------------------------------------------------- 打开 / 恢复

        /// <summary>
        /// 打开界面后由流程调用：恢复选择（从战斗回来时）或从空卡组开始。
        /// </summary>
        public void Configure(int[] deckIds, int[] enemyIds, int stage,
            Action<int[], int[]> onConfirm, Action onBack, Action onOpenDesigner)
        {
            m_Confirm = onConfirm;
            m_Back = onBack;
            m_OnDesigner = onOpenDesigner;

            LoadContent();

            m_Deck.Clear();
            m_Enemies.Clear();
            if (deckIds != null)
            {
                foreach (int id in deckIds)
                {
                    AddDeckId(id);
                }
            }

            if (enemyIds != null)
            {
                foreach (int id in enemyIds)
                {
                    AddEnemyId(id);
                }
            }

            BuildPool();
            BuildDeck();
            BuildEnemyPool();
            BuildPickedEnemies();
            ShowStage(stage);
        }

        /// <summary>
        /// 设计者模式保存后刷新：池子/卡组/敌人都是同一批 SO 引用，
        /// 重建视图就能拿到新数值与新名字，不需要重新进入界面。
        /// </summary>
        public void ReloadContent()
        {
            BuildPool();
            BuildDeck();
            BuildEnemyPool();
            BuildPickedEnemies();
            ShowStage(m_Stage);
        }

        private void LoadContent()
        {
            m_Pool.Clear();
            m_EnemyPool.Clear();
            m_CardById.Clear();
            m_EnemyById.Clear();

            var content = Resources.Load<BattleContent>("BattleContent");
            if (content == null)
            {
                Debug.LogError("[开发者模式] 读不到 Resources/BattleContent");
                return;
            }

            if (content.Cards != null)
            {
                foreach (CardDefinition card in content.Cards)
                {
                    if (card == null)
                    {
                        continue;
                    }

                    m_Pool.Add(card);
                    m_CardById[card.Id] = card;
                }
            }

            if (content.Enemies != null)
            {
                foreach (EnemyDefinition enemy in content.Enemies)
                {
                    if (enemy == null)
                    {
                        continue;
                    }

                    m_EnemyPool.Add(enemy);
                    m_EnemyById[enemy.Id] = enemy;
                }
            }

            m_Pool.Sort((a, b) => a.Id.CompareTo(b.Id));
            m_EnemyPool.Sort((a, b) => a.Id.CompareTo(b.Id));

            LoadEnemyGroups(content);
        }

        /// <summary>把 Encounters 表按 group 归并成「怪物组合」，成员按 order 排。</summary>
        private void LoadEnemyGroups(BattleContent content)
        {
            m_EnemyGroups.Clear();
            if (content.Encounters == null)
            {
                return;
            }

            var byGroup = new Dictionary<int, EnemyGroupInfo>();
            var orders = new Dictionary<int, List<KeyValuePair<int, int>>>();

            foreach (EncounterEntry enc in content.Encounters)
            {
                if (enc == null)
                {
                    continue;
                }

                if (!byGroup.TryGetValue(enc.Group, out EnemyGroupInfo info))
                {
                    info = new EnemyGroupInfo { Group = enc.Group, Pool = enc.Pool };
                    byGroup[enc.Group] = info;
                    orders[enc.Group] = new List<KeyValuePair<int, int>>();
                }

                orders[enc.Group].Add(new KeyValuePair<int, int>(enc.Order, enc.EnemyId));
            }

            foreach (KeyValuePair<int, EnemyGroupInfo> pair in byGroup)
            {
                List<KeyValuePair<int, int>> list = orders[pair.Key];
                list.Sort((a, b) => a.Key.CompareTo(b.Key));
                foreach (KeyValuePair<int, int> member in list)
                {
                    pair.Value.Members.Add(member.Value);
                }

                m_EnemyGroups.Add(pair.Value);
            }

            m_EnemyGroups.Sort((a, b) => a.Group.CompareTo(b.Group));
        }

        private void AddDeckId(int id)
        {
            if (!m_CardById.TryGetValue(id, out CardDefinition def))
            {
                return;
            }

            CardEntry entry = FindDeckEntry(def);
            if (entry != null)
            {
                entry.Count++;
            }
            else
            {
                m_Deck.Add(new CardEntry { Def = def, Count = 1 });
            }
        }

        private void AddEnemyId(int id)
        {
            if (!m_EnemyById.TryGetValue(id, out EnemyDefinition def))
            {
                return;
            }

            EnemyEntry entry = FindEnemyEntry(def);
            if (entry != null)
            {
                entry.Count++;
            }
            else
            {
                m_Enemies.Add(new EnemyEntry { Def = def, Count = 1 });
            }
        }

        // ---------------------------------------------------------------- 阶段与底部

        private void ShowStage(int stage)
        {
            m_Stage = Mathf.Clamp(stage, 0, 1);

            if (goStageDeck != null)
            {
                goStageDeck.gameObject.SetActive(m_Stage == 0);
            }

            if (goStageEnemy != null)
            {
                goStageEnemy.gameObject.SetActive(m_Stage == 1);
            }

            if (txtStepDeck != null)
            {
                txtStepDeck.color = m_Stage == 0
                    ? Color.white
                    : new Color(0.48f, 0.51f, 0.58f);
            }

            if (txtStepEnemy != null)
            {
                txtStepEnemy.color = m_Stage == 1
                    ? Color.white
                    : new Color(0.48f, 0.51f, 0.58f);
            }

            if (btnPrev != null)
            {
                btnPrev.gameObject.SetActive(m_Stage == 1);
            }

            if (m_Stage == 0)
            {
                ScrollToTop(scrollPool);
            }
            else
            {
                ScrollToTop(scrollEnemy);
            }

            RefreshFooter();
        }

        private void OnNextClicked()
        {
            if (m_Stage == 0)
            {
                if (TotalDeck <= 0)
                {
                    SetHint("卡组至少要有 1 张牌才能进入下一步");
                    return;
                }

                ShowStage(1);
                return;
            }

            if (TotalDeck <= 0 || TotalEnemies <= 0)
            {
                RefreshFooter();
                return;
            }

            m_Confirm?.Invoke(FlattenDeck(), FlattenEnemies());
        }

        /// <summary>按钮可点状态、主按钮文案、提示语，统一在这里刷新。</summary>
        private void RefreshFooter()
        {
            bool deckOk = TotalDeck > 0;
            bool enemyOk = TotalEnemies > 0;

            if (btnNext != null)
            {
                btnNext.interactable = m_Stage == 0 ? deckOk : (deckOk && enemyOk);
                SetButtonCaption(btnNext, m_Stage == 0 ? "下一步：选择敌人" : "确认进入战斗");
            }

            if (m_Stage == 0)
            {
                if (!deckOk)
                {
                    SetHint("点击左侧卡牌，或把它拖到右侧，加入卡组（至少 1 张）");
                }
                else
                {
                    SetHint("点击/拖动加入；点击右侧卡牌或拖回左侧移除；右侧拖动可排序");
                }
            }
            else
            {
                if (!enemyOk)
                {
                    SetHint("点击左侧敌人，或把它拖到右侧（至少 1 个，最多 " + MaxEnemies + " 个）");
                }
                else
                {
                    SetHint("确认后立即进入战斗；可以返回上一步继续改卡组");
                }
            }
        }

        private void SetHint(string text)
        {
            if (txtHint != null)
            {
                txtHint.text = text ?? string.Empty;
            }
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
                text.text = caption;
            }
        }

        // ---------------------------------------------------------------- 卡组增删改

        private int TotalDeck
        {
            get
            {
                int total = 0;
                foreach (CardEntry entry in m_Deck)
                {
                    total += entry.Count;
                }

                return total;
            }
        }

        private int TotalEnemies
        {
            get
            {
                int total = 0;
                foreach (EnemyEntry entry in m_Enemies)
                {
                    total += entry.Count;
                }

                return total;
            }
        }

        private CardEntry FindDeckEntry(CardDefinition def)
        {
            foreach (CardEntry entry in m_Deck)
            {
                if (ReferenceEquals(entry.Def, def))
                {
                    return entry;
                }
            }

            return null;
        }

        private EnemyEntry FindEnemyEntry(EnemyDefinition def)
        {
            foreach (EnemyEntry entry in m_Enemies)
            {
                if (ReferenceEquals(entry.Def, def))
                {
                    return entry;
                }
            }

            return null;
        }

        private void AddDeckCard(CardDefinition def)
        {
            if (def == null)
            {
                return;
            }

            CardEntry entry = FindDeckEntry(def);
            if (entry != null)
            {
                entry.Count++;
            }
            else
            {
                m_Deck.Add(new CardEntry { Def = def, Count = 1 });
            }

            BuildDeck();
            RefreshFooter();
        }

        private void RemoveDeckCard(CardDefinition def)
        {
            RemoveDeckEntry(FindDeckEntry(def));
        }

        private void RemoveDeckEntry(CardEntry entry)
        {
            if (entry == null)
            {
                return;
            }

            entry.Count--;
            if (entry.Count <= 0)
            {
                m_Deck.Remove(entry);
            }

            BuildDeck();
            RefreshFooter();
        }

        /// <summary>把第 from 个卡组条目移动到插入位 insertAt（0..Count）。</summary>
        private void MoveDeckEntry(int from, int insertAt)
        {
            if (from < 0 || from >= m_Deck.Count)
            {
                return;
            }

            CardEntry entry = m_Deck[from];
            m_Deck.RemoveAt(from);
            m_Deck.Insert(Mathf.Clamp(insertAt, 0, m_Deck.Count), entry);
            BuildDeck();
        }

        private void AddEnemy(EnemyDefinition def)
        {
            if (def == null)
            {
                return;
            }

            if (TotalEnemies >= MaxEnemies)
            {
                SetHint("最多选择 " + MaxEnemies + " 个敌人");
                return;
            }

            EnemyEntry entry = FindEnemyEntry(def);
            if (entry != null)
            {
                entry.Count++;
            }
            else
            {
                m_Enemies.Add(new EnemyEntry { Def = def, Count = 1 });
            }

            BuildPickedEnemies();
            RefreshFooter();
        }

        private void RemoveEnemyEntry(EnemyEntry entry)
        {
            if (entry == null)
            {
                return;
            }

            entry.Count--;
            if (entry.Count <= 0)
            {
                m_Enemies.Remove(entry);
            }

            BuildPickedEnemies();
            RefreshFooter();
        }

        private void MoveEnemyEntry(int from, int insertAt)
        {
            if (from < 0 || from >= m_Enemies.Count)
            {
                return;
            }

            EnemyEntry entry = m_Enemies[from];
            m_Enemies.RemoveAt(from);
            m_Enemies.Insert(Mathf.Clamp(insertAt, 0, m_Enemies.Count), entry);
            BuildPickedEnemies();
        }

        private int[] FlattenDeck()
        {
            var ids = new List<int>(TotalDeck);
            foreach (CardEntry entry in m_Deck)
            {
                for (int i = 0; i < entry.Count; i++)
                {
                    ids.Add(entry.Def.Id);
                }
            }

            return ids.ToArray();
        }

        private int[] FlattenEnemies()
        {
            var ids = new List<int>(TotalEnemies);
            foreach (EnemyEntry entry in m_Enemies)
            {
                for (int i = 0; i < entry.Count; i++)
                {
                    ids.Add(entry.Def.Id);
                }
            }

            return ids.ToArray();
        }

        // ---------------------------------------------------------------- 点击

        private void OnCardClicked(CardDefinition def, bool fromRight)
        {
            if (m_Dragging)
            {
                return;
            }

            if (fromRight)
            {
                RemoveDeckCard(def);
            }
            else
            {
                AddDeckCard(def);
            }
        }

        /// <summary>敌人卡没有自己的点击事件，由 DevModeClickHandle 转发到这里。</summary>
        public void EnemyClicked(EnemyDefinition def, bool fromRight)
        {
            if (m_Dragging)
            {
                return;
            }

            if (fromRight)
            {
                RemoveEnemyEntry(FindEnemyEntry(def));
            }
            else
            {
                AddEnemy(def);
            }
        }

        // ---------------------------------------------------------------- 拖拽

        public void BeginDrag(DevModeDragHandle handle, PointerEventData eventData)
        {
            if (handle == null || m_Dragging)
            {
                return;
            }

            m_Dragging = true;
            m_DragEnemy = handle.IsEnemy;
            m_DragFromRight = handle.FromRight;
            m_DragIndex = handle.Index;
            m_DragSourceCell = handle.Cell != null ? handle.Cell.gameObject : null;

            if (m_DragSourceCell != null)
            {
                SetAlpha(m_DragSourceCell, 0.3f, true);
            }

            if (m_DragSourceCell != null && goDragLayer != null)
            {
                m_Ghost = Instantiate(m_DragSourceCell, goDragLayer, false);
                m_Ghost.name = "DragGhost";

                var group = m_Ghost.GetComponent<CanvasGroup>();
                if (group == null)
                {
                    group = m_Ghost.AddComponent<CanvasGroup>();
                }

                group.blocksRaycasts = false;
                group.interactable = false;
                group.alpha = 0.92f;

                var ghostRect = (RectTransform)m_Ghost.transform;
                ghostRect.SetAsLastSibling();
                MoveGhost(eventData);
            }
        }

        public void UpdateDrag(PointerEventData eventData)
        {
            if (!m_Dragging)
            {
                return;
            }

            MoveGhost(eventData);
        }

        public void EndDrag(DevModeDragHandle handle, PointerEventData eventData)
        {
            if (!m_Dragging)
            {
                return;
            }

            m_Dragging = false;

            if (m_Ghost != null)
            {
                Destroy(m_Ghost);
                m_Ghost = null;
            }

            if (m_DragSourceCell != null)
            {
                SetAlpha(m_DragSourceCell, 1f);
                m_DragSourceCell = null;
            }

            if (m_DragEnemy)
            {
                EndDragEnemy(eventData);
            }
            else
            {
                EndDragCard(eventData);
            }
        }

        private void EndDragCard(PointerEventData eventData)
        {
            bool overDeck = Contains(goDeckPanel, eventData.position);
            bool overPool = Contains(goPoolPanel, eventData.position);

            if (!m_DragFromRight)
            {
                if (overDeck && m_DragIndex >= 0 && m_DragIndex < m_Pool.Count)
                {
                    AddDeckCard(m_Pool[m_DragIndex]);
                }

                return;
            }

            if (m_DragIndex < 0 || m_DragIndex >= m_Deck.Count)
            {
                return;
            }

            if (overPool)
            {
                RemoveDeckEntry(m_Deck[m_DragIndex]);
                return;
            }

            if (overDeck)
            {
                int target = IndexAt(goDeckContent, scrollDeck, m_Deck.Count,
                    CardView.CardWidth, CardView.CardHeight, eventData.position);
                if (target > m_DragIndex)
                {
                    target--;
                }

                if (target != m_DragIndex)
                {
                    MoveDeckEntry(m_DragIndex, target);
                }
            }
        }

        private void EndDragEnemy(PointerEventData eventData)
        {
            bool overPick = Contains(goPickPanel, eventData.position);
            bool overPool = Contains(goEnemyPanel, eventData.position);

            if (!m_DragFromRight)
            {
                if (overPick && m_DragIndex >= 0 && m_DragIndex < m_EnemyPool.Count)
                {
                    AddEnemy(m_EnemyPool[m_DragIndex]);
                }

                return;
            }

            if (m_DragIndex < 0 || m_DragIndex >= m_Enemies.Count)
            {
                return;
            }

            if (overPool)
            {
                RemoveEnemyEntry(m_Enemies[m_DragIndex]);
                return;
            }

            if (overPick)
            {
                int target = IndexAt(goPickContent, scrollPick, m_Enemies.Count,
                    EnemyCardView.DefaultSize.x, EnemyCardView.DefaultSize.y, eventData.position);
                if (target > m_DragIndex)
                {
                    target--;
                }

                if (target != m_DragIndex)
                {
                    MoveEnemyEntry(m_DragIndex, target);
                }
            }
        }

        private void MoveGhost(PointerEventData eventData)
        {
            if (m_Ghost == null || goDragLayer == null)
            {
                return;
            }

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(goDragLayer,
                    eventData.position, eventData.pressEventCamera, out Vector2 local))
            {
                ((RectTransform)m_Ghost.transform).anchoredPosition = local;
            }
        }

        private static bool Contains(RectTransform rect, Vector2 screenPosition)
        {
            return rect != null &&
                   RectTransformUtility.RectangleContainsScreenPoint(rect, screenPosition, null);
        }

        private static void SetAlpha(GameObject go, float alpha, bool addIfMissing = false)
        {
            if (go == null)
            {
                return;
            }

            var group = go.GetComponent<CanvasGroup>();
            if (group == null && addIfMissing)
            {
                group = go.AddComponent<CanvasGroup>();
            }

            if (group != null)
            {
                group.alpha = alpha;
            }
        }

        private void OnDisable()
        {
            // 界面关闭 / 被打断时，别把拖拽中的幽灵留在屏幕上
            if (m_Ghost != null)
            {
                Destroy(m_Ghost);
                m_Ghost = null;
            }

            m_Dragging = false;
            m_DragSourceCell = null;
        }

        // ---------------------------------------------------------------- 视图构建

        private void BuildPool()
        {
            if (goPoolContent == null)
            {
                return;
            }

            ClearCells(m_PoolCells, goPoolContent);

            for (int i = 0; i < m_Pool.Count; i++)
            {
                m_PoolCells.Add(CreateCardCell(goPoolContent, m_Pool[i], false, i, 0));
            }

            LayoutGrid(goPoolContent, scrollPool, m_PoolCells,
                CardView.CardWidth, CardView.CardHeight);

            if (txtPoolHeader != null)
            {
                txtPoolHeader.text = "全牌池 · " + m_Pool.Count + " 张";
            }
        }

        private void BuildDeck()
        {
            if (goDeckContent == null)
            {
                return;
            }

            ClearCells(m_DeckCells, goDeckContent);

            for (int i = 0; i < m_Deck.Count; i++)
            {
                m_DeckCells.Add(CreateCardCell(goDeckContent, m_Deck[i].Def, true, i,
                    m_Deck[i].Count));
            }

            LayoutGrid(goDeckContent, scrollDeck, m_DeckCells,
                CardView.CardWidth, CardView.CardHeight);

            if (txtDeckHeader != null)
            {
                txtDeckHeader.text = "卡组 · " + TotalDeck + " 张";
            }
        }

        private void BuildEnemyPool()
        {
            if (goEnemyContent == null)
            {
                return;
            }

            ClearCells(m_EnemyCells, goEnemyContent);
            ClearCells(m_GroupCells, goEnemyContent);
            Vector2 size = EnemyCardView.DefaultSize;

            // 切换按钮无条件建好（之前只在组合视图里建，导致永远看不见）
            EnsureGroupModeButton();

            if (m_ShowGroups)
            {
                for (int i = 0; i < m_EnemyGroups.Count; i++)
                {
                    m_GroupCells.Add(CreateGroupCell(m_EnemyGroups[i], i));
                }

                LayoutGrid(goEnemyContent, scrollEnemy, m_GroupCells, size.x, size.y);

                if (txtEnemyHeader != null)
                {
                    txtEnemyHeader.text = "怪物组合 · " + m_EnemyGroups.Count + " 组";
                }

                return;
            }

            for (int i = 0; i < m_EnemyPool.Count; i++)
            {
                m_EnemyCells.Add(CreateEnemyCell(goEnemyContent, m_EnemyPool[i], false, i, 0));
            }

            LayoutGrid(goEnemyContent, scrollEnemy, m_EnemyCells, size.x, size.y);

            if (txtEnemyHeader != null)
            {
                txtEnemyHeader.text = "全部敌人 · " + m_EnemyPool.Count + " 个";
            }
        }

        /// <summary>「全部敌人 / 怪物组合」切换按钮（运行时建在敌人面板右上角）。</summary>
        private void EnsureGroupModeButton()
        {
            if (m_BtnGroupMode != null || goEnemyPanel == null)
            {
                return;
            }

            Button button = UiFactory.CreateButton(goEnemyPanel, "btnGroupMode", GroupModeCaption(),
                new Color(0.16f, 0.19f, 0.26f), new Vector2(300f, 46f),
                new Vector2(1f, 1f), new Vector2(-170f, -26f), new Color(0.92f, 0.94f, 1f));
            button.onClick.AddListener(ToggleGroupMode);
            m_BtnGroupMode = button;
        }

        /// <summary>按钮文案写「点它会发生什么」：当前是组合视图，就提示能切回全部敌人。</summary>
        private string GroupModeCaption()
        {
            return m_ShowGroups ? "查看全部敌人" : "查看怪物组合";
        }

        private void ToggleGroupMode()
        {
            m_ShowGroups = !m_ShowGroups;
            if (m_BtnGroupMode != null)
            {
                Transform caption = m_BtnGroupMode.transform.Find("Caption");
                if (caption != null)
                {
                    var text = caption.GetComponent<TMPro.TextMeshProUGUI>();
                    if (text != null)
                    {
                        text.text = GroupModeCaption();
                    }
                }
            }

            BuildEnemyPool();
            ScrollToTop(scrollEnemy);
        }

        /// <summary>组合卡：点一下把整组敌人放进右侧已选列表。</summary>
        private GameObject CreateGroupCell(EnemyGroupInfo group, int index)
        {
            Vector2 size = EnemyCardView.DefaultSize;
            RectTransform cell = CreateCell(goEnemyContent,
                "Group_" + group.Group + "_" + index, size);

            var background = cell.gameObject.AddComponent<Image>();
            background.color = new Color(0.13f, 0.15f, 0.20f, 0.96f);

            var button = cell.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.onClick.AddListener(() => SelectGroup(group));

            UiFactory.CreateLabel(cell, "txtGroupTitle", "组合 #" + group.Group, 30f,
                new Color(0.98f, 0.87f, 0.58f), new Vector2(size.x - 20f, 40f),
                new Vector2(0.5f, 1f), new Vector2(0f, -28f));

            string names = DescribeGroupMembers(group);
            UiFactory.CreateLabel(cell, "txtGroupMembers", names, 22f,
                new Color(0.88f, 0.91f, 0.97f), new Vector2(size.x - 24f, size.y - 130f),
                new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), TextAlignmentOptions.Top);

            UiFactory.CreateLabel(cell, "txtGroupPool", PoolDisplayName(group.Pool), 20f,
                new Color(0.62f, 0.68f, 0.78f), new Vector2(size.x - 20f, 28f),
                new Vector2(0.5f, 0f), new Vector2(0f, 22f));

            UiFactory.CreateLabel(cell, "txtGroupHint", "点击选用整组", 20f,
                new Color(0.55f, 0.62f, 0.72f), new Vector2(size.x - 20f, 26f),
                new Vector2(0.5f, 0f), new Vector2(0f, 46f));

            return cell.gameObject;
        }

        private string DescribeGroupMembers(EnemyGroupInfo group)
        {
            var names = new List<string>();
            foreach (int id in group.Members)
            {
                if (m_EnemyById.TryGetValue(id, out EnemyDefinition def))
                {
                    names.Add(def.Front.DisplayName);
                }
                else
                {
                    names.Add("#" + id);
                }
            }

            return string.Join(" + ", names);
        }

        private static string PoolDisplayName(EnemyPool pool)
        {
            switch (pool)
            {
                case EnemyPool.Elite: return "精英";
                case EnemyPool.Boss: return "首领";
                default: return "普通";
            }
        }

        /// <summary>点组合：清空已选，按组合成员重新填（最多 <see cref="MaxEnemies"/> 个）。</summary>
        private void SelectGroup(EnemyGroupInfo group)
        {
            if (group == null)
            {
                return;
            }

            m_Enemies.Clear();
            foreach (int id in group.Members)
            {
                if (TotalEnemies >= MaxEnemies)
                {
                    break;
                }

                if (!m_EnemyById.TryGetValue(id, out EnemyDefinition def))
                {
                    continue;
                }

                EnemyEntry entry = FindEnemyEntry(def);
                if (entry != null)
                {
                    entry.Count++;
                }
                else
                {
                    m_Enemies.Add(new EnemyEntry { Def = def, Count = 1 });
                }
            }

            BuildPickedEnemies();
            RefreshFooter();
            SetHint("已选组合 #" + group.Group + "：" + DescribeGroupMembers(group));
        }

        private void BuildPickedEnemies()
        {
            if (goPickContent == null)
            {
                return;
            }

            ClearCells(m_PickCells, goPickContent);
            Vector2 size = EnemyCardView.DefaultSize;

            for (int i = 0; i < m_Enemies.Count; i++)
            {
                m_PickCells.Add(CreateEnemyCell(goPickContent, m_Enemies[i].Def, true, i,
                    m_Enemies[i].Count));
            }

            LayoutGrid(goPickContent, scrollPick, m_PickCells, size.x, size.y);

            if (txtPickHeader != null)
            {
                txtPickHeader.text = "已选敌人 · " + TotalEnemies + "/" + MaxEnemies;
            }
        }

        private GameObject CreateCardCell(RectTransform content, CardDefinition def,
            bool fromRight, int index, int count)
        {
            RectTransform cell = CreateCell(content, "Card_" + def.Id + "_" + index,
                new Vector2(CardView.CardWidth, CardView.CardHeight));

            CardView view = CardView.Create(cell, new CardInstance(def));
            if (view != null)
            {
                view.Rect.anchoredPosition = Vector2.zero;
                view.ChoiceMode = true;
                view.Interactable = true;
                view.Clicked += _ => OnCardClicked(def, fromRight);

                var drag = view.gameObject.AddComponent<DevModeDragHandle>();
                drag.Bind(this, cell, false, fromRight, index);
            }

            if (count > 1)
            {
                AddBadge(cell, "×" + count, new Vector2(1f, 0f), new Vector2(-8f, 8f),
                    new Color(0f, 0f, 0f, 0.78f));
            }

            return cell.gameObject;
        }

        private GameObject CreateEnemyCell(RectTransform content, EnemyDefinition def,
            bool fromRight, int index, int count)
        {
            Vector2 size = EnemyCardView.DefaultSize;
            RectTransform cell = CreateCell(content,
                "Enemy_" + def.Id + "_" + index + "_" + (fromRight ? "R" : "L"), size);

            // 敌人卡本身没有可射线的图形（战斗里是按矩形判定的），
            // 不给 cell 垫一层命中层的话，点击/拖拽的射线会直接穿过卡牌打到背景面板上。
            AddHitArea(cell, size);

            EnemyCardView view = EnemyCardView.Create(cell, new EnemyInstance(def));
            if (view != null)
            {
                view.Rect.anchoredPosition = Vector2.zero;
                view.Rect.sizeDelta = size;

                // 占位怪也列出来，但压暗并打标签
                if (def.Disabled)
                {
                    SetAlpha(view.gameObject, 0.55f, true);
                    AddBadge(cell, "占位", new Vector2(0f, 1f), new Vector2(8f, -8f),
                        new Color(0.55f, 0.30f, 0.12f, 0.95f));
                }
            }

            var click = cell.gameObject.AddComponent<DevModeClickHandle>();
            click.Bind(this, def, fromRight);

            var drag = cell.gameObject.AddComponent<DevModeDragHandle>();
            drag.Bind(this, cell, true, fromRight, index);

            if (count > 1)
            {
                AddBadge(cell, "×" + count, new Vector2(1f, 0f), new Vector2(-8f, 8f),
                    new Color(0f, 0f, 0f, 0.78f));
            }

            return cell.gameObject;
        }

        private static RectTransform CreateCell(RectTransform content, string name, Vector2 size)
        {
            RectTransform cell = UiFactory.CreateRect(content, name);
            cell.anchorMin = new Vector2(0.5f, 0.5f);
            cell.anchorMax = new Vector2(0.5f, 0.5f);
            cell.pivot = new Vector2(0.5f, 0.5f);
            cell.sizeDelta = size;
            return cell;
        }

        /// <summary>
        /// 透明命中层：敌人卡内部没有 raycastTarget，点击/拖拽要有一个可射线的图形作为事件落点。
        /// 放在第一个子节点（卡面之下），不会挡住卡面自己的悬停/按钮，也仍然小于整个 cell。
        /// </summary>
        private static void AddHitArea(RectTransform cell, Vector2 size)
        {
            RectTransform hit = UiFactory.CreateRect(cell, "goHitArea");
            hit.anchorMin = new Vector2(0.5f, 0.5f);
            hit.anchorMax = new Vector2(0.5f, 0.5f);
            hit.pivot = new Vector2(0.5f, 0.5f);
            hit.sizeDelta = size;
            hit.anchoredPosition = Vector2.zero;
            hit.SetAsFirstSibling();

            var image = hit.gameObject.AddComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0f);
            image.raycastTarget = true;
        }

        private static void AddBadge(RectTransform cell, string text, Vector2 anchor, Vector2 position,
            Color background)
        {
            RectTransform badge = UiFactory.CreateRect(cell, "goBadge_" + text);
            badge.anchorMin = anchor;
            badge.anchorMax = anchor;
            badge.pivot = anchor;
            badge.anchoredPosition = position;
            badge.sizeDelta = new Vector2(text == "占位" ? 64f : 58f, 30f);

            var image = badge.gameObject.AddComponent<Image>();
            image.color = background;
            image.raycastTarget = false;

            TextMeshProUGUI label = UiFactory.CreateLabel(badge, "txtBadge", text, 20f,
                Color.white, badge.sizeDelta, new Vector2(0.5f, 0.5f), Vector2.zero);
            label.raycastTarget = false;
        }

        private void LayoutGrid(RectTransform content, ScrollRect scroll, List<GameObject> cells,
            float cellWidth, float cellHeight)
        {
            if (content == null || cells == null || cells.Count == 0)
            {
                if (content != null)
                {
                    content.sizeDelta = new Vector2(0f, GridPadding * 2f);
                }

                return;
            }

            RectTransform viewport = scroll != null ? scroll.viewport : null;
            if (viewport != null)
            {
                Canvas.ForceUpdateCanvases();
            }

            int columns = ColumnsFor(viewport, cellWidth, cells.Count);
            int rows = Mathf.CeilToInt(cells.Count / (float)columns);
            float contentHeight = GridPadding * 2f + rows * cellHeight +
                                  Mathf.Max(0, rows - 1) * CellGap;

            // 横向撑满可视区，纵向按行数撑开，ScrollRect 才能正确滚动
            content.sizeDelta = new Vector2(0f, contentHeight);

            // 卡牌单元格是「中心锚点」，所以纵向位置要从内容中心往下算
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
                float rowWidth = inRow * cellWidth + (inRow - 1) * CellGap;
                float left = -rowWidth * 0.5f + cellWidth * 0.5f;

                var cell = (RectTransform)cells[i].transform;
                cell.anchoredPosition = new Vector2(
                    left + column * (cellWidth + CellGap),
                    centerY - GridPadding - cellHeight * 0.5f - row * (cellHeight + CellGap));
            }
        }

        private static int ColumnsFor(RectTransform viewport, float cellWidth, int count)
        {
            float width = 0f;
            if (viewport != null)
            {
                Canvas.ForceUpdateCanvases();
                width = viewport.rect.width;
            }

            if (width < cellWidth)
            {
                width = 640f;
            }

            int columns = Mathf.FloorToInt((width + CellGap) / (cellWidth + CellGap));
            return Mathf.Clamp(columns, 1, Mathf.Max(1, count));
        }

        /// <summary>
        /// 指针落在网格的第几个插入位（0..count）。只按坐标算，
        /// 不依赖卡牌节点的兄弟顺序（悬停会把卡牌提到最后，顺序会变）。
        /// </summary>
        private static int IndexAt(RectTransform content, ScrollRect scroll, int count,
            float cellWidth, float cellHeight, Vector2 screenPosition)
        {
            if (content == null || count <= 0)
            {
                return 0;
            }

            RectTransform viewport = scroll != null ? scroll.viewport : null;
            int columns = ColumnsFor(viewport, cellWidth, count);

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(content, screenPosition,
                    null, out Vector2 local))
            {
                return count;
            }

            float x = local.x + content.rect.width * 0.5f - GridPadding;
            float y = -local.y - GridPadding;

            int row = Mathf.FloorToInt((y + CellGap * 0.5f) / (cellHeight + CellGap));
            int column = Mathf.FloorToInt((x + CellGap * 0.5f) / (cellWidth + CellGap));

            int rows = Mathf.CeilToInt(count / (float)columns);
            if (row < 0)
            {
                row = 0;
            }

            if (row >= rows)
            {
                return count;
            }

            column = Mathf.Clamp(column, 0, columns - 1);
            return Mathf.Clamp(row * columns + column, 0, count);
        }

        private static void ClearCells(List<GameObject> cells, RectTransform content)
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

            // 兜底：上一次异常中断可能留下没登记的节点
            if (content != null)
            {
                for (int i = content.childCount - 1; i >= 0; i--)
                {
                    Transform child = content.GetChild(i);
                    child.gameObject.SetActive(false);
                    Destroy(child.gameObject);
                }
            }
        }

        private static void ScrollToTop(ScrollRect scroll)
        {
            if (scroll != null)
            {
                scroll.verticalNormalizedPosition = 1f;
            }
        }
    }
}
