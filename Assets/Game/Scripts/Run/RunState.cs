using System.Collections.Generic;
using TurnCard.Game.Data;

namespace TurnCard.Game.Run
{
    public enum MapNodeType
    {
        Battle = 0,
        Elite = 1,
        Rest = 2,
        Shop = 3,
        Boss = 4,
    }

    public sealed class MapNode
    {
        public MapNode(MapNodeType type, string label)
        {
            Type = type;
            Label = label;
        }

        public MapNodeType Type { get; }
        public string Label { get; }
        public bool Cleared { get; set; }

        /// <summary>本节点预先抽好的遭遇池（普通 / 精英）。</summary>
        public EnemyPool Pool { get; private set; } = EnemyPool.Normal;

        /// <summary>
        /// 本节点预先抽好的敌人 id（按 order 排好）。
        /// 选关卡片用它显示首个怪的正面剪影，进战斗也用它，保证两边一致。
        /// </summary>
        public int[] EnemyIds { get; private set; }

        public bool HasEncounter => EnemyIds != null && EnemyIds.Length > 0;

        public void SetEncounter(EnemyPool pool, int[] enemyIds)
        {
            Pool = pool;
            EnemyIds = enemyIds;
        }
    }

    /// <summary>
    /// 一局游戏（一次爬塔）的全局状态。程序流程之间靠它传递数据，
    /// 界面只读不写，改状态一律走这里的方法。
    /// </summary>
    public sealed class RunState
    {
        public const int StartingHp = 80;
        public const int StartingGold = 100;

        private static RunState s_Current;

        public static RunState Current
        {
            get
            {
                if (s_Current == null)
                {
                    s_Current = NewRun();
                }

                return s_Current;
            }
        }

        /// <summary>是否有正在进行的一局（存在且没结束）。设置界面按它决定要不要显示「保存」。</summary>
        public static bool HasRun => s_Current != null && !s_Current.IsOver;

        /// <summary>把当前局从内存里丢掉（回主菜单后靠磁盘存档继续）。</summary>
        public static void ClearCurrent()
        {
            s_Current = null;
        }

        public int MaxHp { get; private set; } = StartingHp;
        public int Hp { get; private set; } = StartingHp;
        public int Gold { get; private set; } = StartingGold;

        /// <summary>牌组（卡牌 id 列表）。</summary>
        public List<int> Deck { get; } = new List<int>();

        /// <summary>地图节点，线性推进。</summary>
        public List<MapNode> Map { get; } = new List<MapNode>();

        /// <summary>当前所在节点下标；-1 表示还没开始。（旧线性地图用，新流程走 Act / Floor）</summary>
        public int NodeIndex { get; private set; } = -1;

        // ---------------- 幕 / 场（新流程的进度单位） ----------------
        // 一幕 = 6 场：场 1~3 打怪（普通 / 精英）、场 4 商店、场 5 火堆、场 6 首领。
        // 当前设定：一局就一幕 —— 打完第 1 幕首领即通关。
        // 想恢复三幕流程，把 ActCount 改回 3 即可（其余逻辑都按这个常量走）。

        /// <summary>一幕的场数。</summary>
        public const int FloorsPerAct = 6;

        /// <summary>一局的幕数。1 = 打完第一幕首领就通关。</summary>
        public const int ActCount = 1;

        /// <summary>每一幕里「只刷普通 / 精英」的战斗场数（场 1~3）。</summary>
        public const int BattleFloorsPerAct = 3;

        public const int ShopFloor = 4;
        public const int RestFloor = 5;
        public const int BossFloor = 6;

        /// <summary>当前幕（1 起）。</summary>
        public int Act { get; private set; } = 1;

        /// <summary>当前场（1 起）。选关时它就是「下一步要打的场」，打完由 <see cref="SettleNode"/> 推进。</summary>
        public int Floor { get; private set; } = 1;

        /// <summary>已经打过、但还没结算的这一场。</summary>
        private MapNode m_PlayedNode;

        private bool m_NodeSettled;

        /// <summary>左上角幕/场牌匾用的文本，例如「第一幕 · 第 2 场」。</summary>
        public string ActFloorText => "第" + ActName(Act) + "幕 · 第 " + Floor + " 场";

        private static string ActName(int act)
        {
            switch (act)
            {
                case 1: return "一";
                case 2: return "二";
                case 3: return "三";
                default: return act.ToString();
            }
        }

        public bool IsVictory { get; private set; }
        public bool IsDefeat { get; private set; }
        public bool IsOver => IsVictory || IsDefeat;

        /// <summary>生命变化（当前值）。</summary>
        public event System.Action<int> HpChanged;

        /// <summary>金币变化（当前值）。</summary>
        public event System.Action<int> GoldChanged;

        /// <summary>牌组变化（增删牌）。</summary>
        public event System.Action DeckChanged;

        public MapNode CurrentNode =>
            NodeIndex >= 0 && NodeIndex < Map.Count ? Map[NodeIndex] : null;

        /// <summary>开一局新的，返回新状态。</summary>
        /// <param name="starterPreset">用第几套初始牌组（StarterDeck.preset，1 起）。</param>
        public static RunState NewRun(int starterPreset = 1)
        {
            EncounterDraw.ResetAll();
            var state = new RunState();
            state.StarterPreset = starterPreset <= 0 ? 1 : starterPreset;
            state.BuildStarterDeck(state.StarterPreset);
            state.BuildMap();
            s_Current = state;
            return state;
        }

        /// <summary>本局选的是第几套初始牌组（1 起），检查存档/读档时用得上。</summary>
        public int StarterPreset { get; private set; } = 1;

        private void BuildStarterDeck(int preset)
        {
            Deck.Clear();

            // 初始牌组来自 DataTables/StarterDeck.xlsx（cardId=卡牌 id，count=张数，preset=第几套）
            var content = UnityEngine.Resources.Load<BattleContent>("BattleContent");
            if (content != null && content.StarterDeck != null)
            {
                foreach (StarterDeckEntry entry in content.StarterDeck)
                {
                    if (entry == null || entry.Count <= 0 || entry.Preset != preset)
                    {
                        continue;
                    }

                    for (int i = 0; i < entry.Count; i++)
                    {
                        Deck.Add(entry.CardId);
                    }
                }
            }

            // 选中的这套是空的（数据没填）时退回第一套，再不行用保底牌组，保证游戏能开起来
            if (Deck.Count == 0 && preset != 1)
            {
                UnityEngine.Debug.LogWarning("[牌组] 预设 " + preset + " 没有配置，退回预设 1");
                StarterPreset = 1;
                BuildStarterDeck(1);
                return;
            }

            if (Deck.Count == 0)
            {
                int[] fallback = { 1, 1, 1, 2, 2, 5, 5, 7, 7, 9 };
                foreach (int id in fallback)
                {
                    Deck.Add(id);
                }
            }
        }

        private void BuildMap()
        {
            Map.Clear();
            Map.Add(new MapNode(MapNodeType.Battle, "第 1 战"));
            Map.Add(new MapNode(MapNodeType.Battle, "第 2 战"));
            Map.Add(new MapNode(MapNodeType.Rest, "营地"));
            Map.Add(new MapNode(MapNodeType.Battle, "第 3 战"));
            Map.Add(new MapNode(MapNodeType.Shop, "商店"));
            Map.Add(new MapNode(MapNodeType.Boss, "首领"));
            NodeIndex = -1;
        }

        // ---------------- 路线：每步随机抽 1~3 个节点 ----------------

        private readonly List<MapNode> m_RouteOptions = new List<MapNode>();

        /// <summary>当前这一步可以选的节点（1~3 个）。</summary>
        public IReadOnlyList<MapNode> RouteOptions => m_RouteOptions;

        /// <summary>已经走过的节点数。</summary>
        public int RouteStep { get; private set; }

        /// <summary>
        /// 按「幕 / 场」规则刷新这一步的候选：
        ///
        ///   场 1~3  三张候选，至少 1 张普通 + 至少 1 张精英，第三张随机
        ///   场 4    唯一节点：商店
        ///   场 5    唯一节点：火堆
        ///   场 6    唯一节点：首领
        ///
        /// 战斗 / 首领节点会在这里就把遭遇抽好（存 enemy id），卡片剪影和进战斗共用同一组怪；
        /// <paramref name="content"/> 为空时自己从 Resources 取。
        /// </summary>
        public void RollRouteOptions(BattleContent content = null)
        {
            if (content == null)
            {
                content = UnityEngine.Resources.Load<BattleContent>("BattleContent");
            }

            m_RouteOptions.Clear();

            // 场 4~6：唯一节点，没有选择余地
            MapNodeType fixedType = FixedTypeForFloor(Floor);
            if (fixedType != MapNodeType.Battle)
            {
                m_RouteOptions.Add(CreateNode(fixedType, content));
                return;
            }

            // 场 1~3：普通、精英各占一张（场次级保底），第三张随机
            var types = new List<MapNodeType>
            {
                MapNodeType.Battle,
                MapNodeType.Elite,
                UnityEngine.Random.Range(0, 2) == 0 ? MapNodeType.Battle : MapNodeType.Elite,
            };

            // 洗牌，避免「普通永远在第一张」这种可预测的排布
            for (int i = types.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                MapNodeType temp = types[i];
                types[i] = types[j];
                types[j] = temp;
            }

            foreach (MapNodeType type in types)
            {
                m_RouteOptions.Add(CreateNode(type, content));
            }
        }

        /// <summary>该场次固定成什么节点；返回 <see cref="MapNodeType.Battle"/> 表示「按刷怪场处理」。</summary>
        public static MapNodeType FixedTypeForFloor(int floor)
        {
            switch (floor)
            {
                case ShopFloor:
                    return MapNodeType.Shop;
                case RestFloor:
                    return MapNodeType.Rest;
                case BossFloor:
                    return MapNodeType.Boss;
                default:
                    return MapNodeType.Battle;
            }
        }

        private static MapNode CreateNode(MapNodeType type, BattleContent content)
        {
            var node = new MapNode(type, LabelFor(type));
            if (type != MapNodeType.Battle && type != MapNodeType.Elite && type != MapNodeType.Boss)
            {
                return node;
            }

            EnemyPool enemyPool = PoolFor(type);
            if (EncounterResolver.TryDraw(content, enemyPool, out int[] enemyIds))
            {
                node.SetEncounter(enemyPool, enemyIds);
            }

            return node;
        }

        private static EnemyPool PoolFor(MapNodeType type)
        {
            switch (type)
            {
                case MapNodeType.Elite:
                    return EnemyPool.Elite;
                case MapNodeType.Boss:
                    return EnemyPool.Boss;
                default:
                    return EnemyPool.Normal;
            }
        }

        /// <summary>选定第 index 个节点，返回它并进入下一步。</summary>
        public MapNode ChooseRoute(int index)
        {
            if (index < 0 || index >= m_RouteOptions.Count)
            {
                return null;
            }

            MapNode node = m_RouteOptions[index];
            m_RouteOptions.Clear();
            RouteStep++;

            // 记下这一场，等它打完 / 逛完再结算推进
            m_PlayedNode = node;
            m_NodeSettled = false;
            return node;
        }

        /// <summary>
        /// 结算刚打完的这一场，把进度推到下一场。
        /// 打完第 3 幕首领时直接标记通关，返回 true；其余情况返回 false。
        /// </summary>
        /// <param name="actHealPercent">进下一幕时按最大生命的百分之几回血（0 表示不回）。</param>
        public bool SettleNode(int actHealPercent = 30)
        {
            if (m_PlayedNode == null || m_NodeSettled)
            {
                return IsOver;
            }

            m_NodeSettled = true;
            m_PlayedNode.Cleared = true;

            if (m_PlayedNode.Type == MapNodeType.Boss)
            {
                // 最后一幕的首领：这一局结束
                if (Act >= ActCount)
                {
                    MarkVictory();
                    return true;
                }

                Act++;
                Floor = 1;
                HealActTransition(actHealPercent);
                return false;
            }

            Floor = System.Math.Min(FloorsPerAct, Floor + 1);
            return false;
        }

        /// <summary>幕间回血：按最大生命的百分比回复，满血时不发事件。</summary>
        private void HealActTransition(int percent)
        {
            percent = System.Math.Max(0, System.Math.Min(100, percent));
            int amount = MaxHp * percent / 100;
            if (amount <= 0)
            {
                return;
            }

            int before = Hp;
            Hp = System.Math.Min(MaxHp, Hp + amount);
            if (Hp != before)
            {
                HpChanged?.Invoke(Hp);
            }
        }

        /// <summary>
        /// 调试台用：直接跳到某一幕某一场（不写进度以外的状态）。
        /// 幕 1~3、场 1~6 之外返回 false。
        /// </summary>
        public bool DebugSetProgress(int act, int floor)
        {
            if (act < 1 || act > ActCount || floor < 1 || floor > FloorsPerAct)
            {
                return false;
            }

            Act = act;
            Floor = floor;
            m_PlayedNode = null;
            m_NodeSettled = false;
            m_RouteOptions.Clear();
            IsVictory = false;
            return true;
        }

        public static string LabelFor(MapNodeType type)
        {
            switch (type)
            {
                case MapNodeType.Elite:
                    return "精英战斗";
                case MapNodeType.Rest:
                    return "火堆";
                case MapNodeType.Shop:
                    return "商店";
                case MapNodeType.Boss:
                    return "首领";
                default:
                    return "普通战斗";
            }
        }

        /// <summary>火堆回血：回复上限的 30%。</summary>
        public int RestHeal()
        {
            int amount = System.Math.Max(1, MaxHp * 3 / 10);
            int before = Hp;
            Hp = System.Math.Min(MaxHp, Hp + amount);
            int healed = Hp - before;
            if (healed > 0)
            {
                HpChanged?.Invoke(Hp);
            }

            return healed;
        }

        /// <summary>推进到下一个节点，返回该节点；没有更多节点时返回 null。</summary>
        public MapNode Advance()
        {
            if (NodeIndex + 1 >= Map.Count)
            {
                return null;
            }

            NodeIndex++;
            return Map[NodeIndex];
        }

        public void MarkCleared()
        {
            if (CurrentNode != null)
            {
                CurrentNode.Cleared = true;
            }
        }

        public void TakeDamage(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            Hp = System.Math.Max(0, Hp - amount);
            HpChanged?.Invoke(Hp);
            if (Hp <= 0)
            {
                IsDefeat = true;
            }
        }

        /// <summary>直接设定生命（战斗结算后回写用）。</summary>
        public void SetHp(int value)
        {
            Hp = System.Math.Max(0, System.Math.Min(MaxHp, value));
            HpChanged?.Invoke(Hp);
            if (Hp <= 0)
            {
                IsDefeat = true;
            }
        }

        public void Heal(int amount)
        {
            if (amount > 0)
            {
                Hp = System.Math.Min(MaxHp, Hp + amount);
            }

            HpChanged?.Invoke(Hp);
        }

        public void AddGold(int amount)
        {
            if (amount > 0)
            {
                Gold += amount;
            }

            GoldChanged?.Invoke(Gold);
        }

        public bool SpendGold(int amount)
        {
            if (amount <= 0 || Gold < amount)
            {
                return false;
            }

            Gold -= amount;
            GoldChanged?.Invoke(Gold);
            return true;
        }

        /// <summary>
        /// 整副替换牌组（开发者模式用）。会发一次 DeckChanged，
        /// 不走「一张张 AddCard」——那会把事件发成牌组张数次。
        /// </summary>
        public void SetDeck(IEnumerable<int> cardIds)
        {
            Deck.Clear();
            if (cardIds != null)
            {
                foreach (int id in cardIds)
                {
                    Deck.Add(id);
                }
            }

            DeckChanged?.Invoke();
        }

        /// <summary>
        /// 开发者模式开战前复位：满血，并清掉上一场留下的胜负标记。
        /// 正常的 NewRun 仍然走 BuildStarterDeck，不受影响。
        /// </summary>
        public void ResetForDeveloperMode()
        {
            Hp = MaxHp;
            IsDefeat = false;
            IsVictory = false;
            HpChanged?.Invoke(Hp);
        }

        public void AddCard(int cardId)
        {
            Deck.Add(cardId);
            DeckChanged?.Invoke();
        }

        public bool RemoveCard(int cardId)
        {
            bool removed = Deck.Remove(cardId);
            if (removed)
            {
                DeckChanged?.Invoke();
            }

            return removed;
        }

        public void MarkVictory()
        {
            IsVictory = true;
        }

        /// <summary>导出成存档数据。</summary>
        public RunSaveData ExportSave()
        {
            return new RunSaveData
            {
                MaxHp = MaxHp,
                Hp = Hp,
                Gold = Gold,
                Deck = Deck.ToArray(),
                NodeIndex = NodeIndex,
                RouteStep = RouteStep,
                Act = Act,
                Floor = Floor,
            };
        }

        /// <summary>从存档恢复一局（不重建牌组/地图），并设为当前局。</summary>
        public static RunState Restore(RunSaveData data)
        {
            var state = new RunState
            {
                MaxHp = System.Math.Max(1, data.MaxHp),
                Gold = System.Math.Max(0, data.Gold),
                NodeIndex = data.NodeIndex,
                RouteStep = data.RouteStep,

                // 老存档没有这两列（默认 0），退回第 1 幕第 1 场
                Act = System.Math.Max(1, System.Math.Min(ActCount, data.Act)),
                Floor = System.Math.Max(1, System.Math.Min(FloorsPerAct, data.Floor)),
            };

            state.Hp = System.Math.Max(0, System.Math.Min(state.MaxHp, data.Hp));

            state.Deck.Clear();
            if (data.Deck != null)
            {
                foreach (int id in data.Deck)
                {
                    state.Deck.Add(id);
                }
            }

            state.IsVictory = false;
            state.IsDefeat = false;
            s_Current = state;
            return state;
        }

        /// <summary>把牌组 id 列表换成定义（找不到的 id 会被跳过）。</summary>
        public CardDefinition[] ResolveDeck(BattleContent content)
        {
            var lookup = new Dictionary<int, CardDefinition>();
            foreach (CardDefinition card in content.Cards)
            {
                lookup[card.Id] = card;
            }

            var result = new List<CardDefinition>(Deck.Count);
            foreach (int id in Deck)
            {
                if (lookup.TryGetValue(id, out CardDefinition definition))
                {
                    result.Add(definition);
                }
            }

            return result.ToArray();
        }
    }
}
