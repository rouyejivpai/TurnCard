using System;
using System.Collections.Generic;
using TurnCard.Game.Data;

namespace TurnCard.Game.Battle
{
    /// <summary>一张卡牌在战斗中的运行时状态。翻面状态跟随这张卡（Q16）。</summary>
    public sealed class CardInstance
    {
        public CardInstance(CardDefinition definition)
        {
            Definition = definition;
        }

        public CardDefinition Definition { get; }

        /// <summary>本回合结束时不进弃牌堆（「保留」效果临时打上的标记）。</summary>
        public bool RetainedThisTurn { get; set; }

        /// <summary>「保留」直到这张牌再次被打出（深吸 / 剑盾 给状态牌的保留）。</summary>
        public bool RetainUntilPlayed { get; set; }

        /// <summary>当前这一面是否带某个机制关键词（不含手牌光环提供的临时关键词）。</summary>
        public bool HasKeyword(string keyword)
        {
            return Face.HasKeyword(keyword);
        }

        /// <summary>
        /// 「免费打出过」标记：贪婪让你 0 费打出这张牌时打上，
        /// 之后再打出它（以及翻面结算时）由「代价」读取。
        /// </summary>
        public bool FreePlayed { get; set; }
        public CardFaceSide Side { get; private set; } = CardFaceSide.Front;
        public CardFace Face => Definition.GetFace(Side);
        public bool IsFront => Side == CardFaceSide.Front;

        public void Flip()
        {
            SetSide(Side == CardFaceSide.Front ? CardFaceSide.Back : CardFaceSide.Front);
        }

        /// <summary>直接摆到指定面（同面则没有变化）。</summary>
        public void SetSide(CardFaceSide side)
        {
            if (Side == side)
            {
                return;
            }

            Side = side;
            Flipped?.Invoke(this);
        }

        /// <summary>
        /// 翻面完成时触发。机制（如「瞬发」）通过监听这个事件生效，
        /// 而不是在出牌流程里硬编码调用——这样任何来源的翻面都会正确触发。
        /// </summary>

        public event System.Action<CardInstance> Flipped;
    }

    /// <summary>一个敌人在战斗中的运行时状态。敌人是角色卡，两形态各自独立的血量与攻击（Q14、Q18、Q21）。</summary>
    public sealed class EnemyInstance
    {
        public EnemyInstance(EnemyDefinition definition)
        {
            Definition = definition;
            Side = CardFaceSide.Front;
            Hp = definition.Front.MaxHp;
        }

        public EnemyDefinition Definition { get; }
        public CardFaceSide Side { get; private set; }
        public EnemyForm Form => Definition.GetForm(Side);
        public bool IsDead { get; private set; }

        /// <summary>召唤它上场的敌人 id（0 = 开局就在场）。献祭/逃跑要靠这个区分爪牙。</summary>
        public int SummonedBy { get; set; }

        /// <summary>持剑贤者：从「一棵树」翻回正面后的第二阶段（意图改为 8×3 / 翻面）。</summary>
        public bool SageSecondPhase { get; set; }

        /// <summary>持剑贤者：半血自动翻面只触发一次。</summary>
        public bool SageHalfFlipped { get; set; }

        /// <summary>「两面都死才死」用：记录哪一面已经死过一次。</summary>
        private bool m_FrontKilled;
        private bool m_BackKilled;

        /// <summary>正面是否已经被打空过（BothForms 机制下会翻面继续）。</summary>
        public bool FrontKilled => m_FrontKilled;

        /// <summary>背面是否已经被打空过。</summary>
        public bool BackKilled => m_BackKilled;

        private readonly struct SavedBuff
        {
            public SavedBuff(Data.BuffDefinition definition, int stacks, int turns)
            {
                Definition = definition;
                Stacks = stacks;
                Turns = turns;
            }

            public Data.BuffDefinition Definition { get; }
            public int Stacks { get; }
            public int Turns { get; }
        }

        // 每一面自己的 buff 区：翻面时把当前面的普通 buff 收进暂存区，
        // 再把另一面的暂存区放回 Buffs，于是「只是不显示」而不是清除。
        private readonly Dictionary<CardFaceSide, List<SavedBuff>> m_BuffStash =
            new Dictionary<CardFaceSide, List<SavedBuff>>();

        /// <summary>
        /// 把某一面的普通 buff 收进暂存区并清空当前容器（能力不存）。
        ///
        /// **形态 buff（FormBound）不暂存**：它们是这一面能力的产物（开幕给的壁垒/虚弱、
        /// 嗜血给的自愈…），翻面就该消失；回到这个面时由 ApplyFormBuffs 重新挂一份。
        /// 如果连它们一起暂存，翻回来会「存档恢复 + 重新施加」叠两层。
        /// </summary>
        public void StashBuffs(CardFaceSide side)
        {
            var keep = new List<SavedBuff>();
            foreach (BuffInstance buff in Buffs.Buffs)
            {
                if (buff == null || buff.Definition == null || buff.Definition.IsAbility ||
                    buff.FormBound)
                {
                    continue;
                }

                keep.Add(new SavedBuff(buff.Definition, buff.Stacks, buff.Remaining));
            }

            m_BuffStash[side] = keep;
            Buffs.Clear();
        }

        /// <summary>把某一面暂存的 buff 放回当前容器。</summary>
        public void RestoreBuffs(CardFaceSide side)
        {
            if (!m_BuffStash.TryGetValue(side, out List<SavedBuff> saved) || saved == null)
            {
                return;
            }

            foreach (SavedBuff buff in saved)
            {
                if (buff.Definition != null)
                {
                    Buffs.Add(buff.Definition, buff.Stacks, buff.Turns);
                }
            }
        }

        /// <summary>死亡时清空两面的暂存。</summary>
        public void ClearBuffStash()
        {
            m_BuffStash.Clear();
        }

        /// <summary>预览用：直接摆到指定面并写入血量/护甲（纯显示，不参与战斗逻辑）。</summary>
        public void SetPreviewState(CardFaceSide side, int hp, int armor)
        {
            Side = side;
            Hp = Math.Max(0, hp);
            Armor = Math.Max(0, armor);
        }

        /// <summary>直接死亡（献祭、离场等非伤害来源用；不经过翻面）。</summary>
        public void Kill()
        {
            Hp = 0;
            IsDead = true;
        }

        private int m_Hp;
        private int m_Armor;

        /// <summary>生命变化（受伤 / 回血 / 翻面重置都会触发）。UI 订阅这个做响应式刷新。</summary>
        public event System.Action<EnemyInstance> HpChanged;

        /// <summary>护甲变化。</summary>
        public event System.Action<EnemyInstance> ArmorChanged;

        /// <summary>意图队列变化（选定/推进/重洗）。</summary>
        public event System.Action<EnemyInstance> IntentChanged;

        private void RaiseIntentChanged()
        {
            IntentChanged?.Invoke(this);
        }

        /// <summary>生命。任何写入都会触发 <see cref="HpChanged"/>。</summary>
        public int Hp
        {
            get => m_Hp;
            private set
            {
                if (m_Hp == value)
                {
                    return;
                }

                m_Hp = value;
                HpChanged?.Invoke(this);
            }
        }

        /// <summary>护甲，每回合开始清零（壁垒 buff 可以拦住这次清零）。</summary>
        public int Armor
        {
            get => m_Armor;
            set
            {
                if (m_Armor == value)
                {
                    return;
                }

                m_Armor = value;
                ArmorChanged?.Invoke(this);
            }
        }

        /// <summary>羁绊配对 id（0 = 无配对），同 id 的敌人互为羁绊对象。</summary>
        public int PairId => Definition.PairId;

        /// <summary>下一次攻击额外增加的段数（嗜血类 buff 累积，执行后清零）。</summary>
        public int BonusHits { get; set; }

        /// <summary>本回合「吸收」吃掉的伤害总量（贤者的吸收反噬据此换算力量损失）。</summary>
        public int AbsorbedThisTurn { get; set; }

        /// <summary>
        /// 最近一次实际吃到的伤害（扣完护甲后的净伤害）。
        /// 「护甲等于上次受到的伤害」这类特殊意图用它。
        /// </summary>
        public int LastDamageTaken { get; set; }

        public int ConsumeBonusHits()
        {
            int bonus = BonusHits;
            BonusHits = 0;
            return bonus;
        }

        /// <summary>回血（不超过当前形态的满血）。</summary>
        public void Heal(int amount)
        {
            if (amount <= 0 || IsDead)
            {
                return;
            }

            Hp = Math.Min(Form.MaxHp, Hp + amount);
        }

        /// <summary>直接扣血：不经过护甲、不吃「受到的伤害」修正（自伤用）。</summary>
        public void LoseHpDirect(int amount)
        {
            if (amount <= 0 || IsDead)
            {
                return;
            }

            Hp -= amount;
            if (Hp > 0)
            {
                return;
            }

            HandleLethalFormDeath();
        }

        /// <summary>晕眩：本回合跳过行动。</summary>
        public bool Stunned { get; set; }

        /// <summary>本回合有没有对玩家造成过伤害（「未造成伤害」类特性用）。</summary>
        public bool DealtDamageThisTurn { get; set; }

        /// <summary>
        /// 按配置的策略算出**非致命**翻面后的血量（buff 强制翻面走这里，此时血量仍大于 0）。
        /// 死亡翻面不走这里，见 <see cref="ResolveDeathFlipHp"/>。
        /// </summary>
        private int ResolveFlipHp(int current)
        {
            switch (Definition.FlipHpMode)
            {
                case EnemyFlipHpMode.Own:
                    return Form.MaxHp;

                case EnemyFlipHpMode.Inherit:
                    return Math.Max(1, current);

                default:
                    return Math.Max(1, (int)Math.Round(Form.MaxHp * Definition.FlipHpRatio));
            }
        }

        /// <summary>强制翻面（由 buff / 翻面意图触发，不经过血量归零）。</summary>
        public bool ForceFlip()
        {
            if (IsDead)
            {
                return false;
            }

            int current = Hp;
            Side = Side == CardFaceSide.Front ? CardFaceSide.Back : CardFaceSide.Front;

            // 共享血量：翻面只是换面，血条保持不动
            Hp = EffectiveDeathRule == EnemyDeathRule.SharedHp
                ? current
                : ResolveFlipHp(current);
            return true;
        }

        /// <summary>
        /// 当前形态被打空后的统一处理（按死亡机制）。返回是否翻面。
        /// </summary>
        private bool HandleLethalFormDeath()
        {
            EnemyDeathRule rule = EffectiveDeathRule;

            if (Side == CardFaceSide.Front)
            {
                switch (rule)
                {
                    // 一面死 / 共享血条：正面归零即整只死亡，不翻面
                    case EnemyDeathRule.SingleForm:
                    case EnemyDeathRule.SharedHp:
                        Hp = 0;
                        IsDead = true;
                        return false;

                    // 双面死：记下正面已死，换背面继续
                    case EnemyDeathRule.BothForms:
                        m_FrontKilled = true;
                        if (m_BackKilled)
                        {
                            Hp = 0;
                            IsDead = true;
                            return false;
                        }

                        Side = CardFaceSide.Back;
                        Hp = ResolveDeathFlipHp();
                        return true;

                    default:
                        Hp = 0;
                        IsDead = true;
                        return false;
                }
            }

            // 背面被打空
            switch (rule)
            {
                // 双面死：背面死了但正面没死过 → 翻回正面继续打
                case EnemyDeathRule.BothForms:
                    m_BackKilled = true;
                    if (m_FrontKilled)
                    {
                        Hp = 0;
                        IsDead = true;
                        return false;
                    }

                    Side = CardFaceSide.Front;
                    Hp = ResolveDeathFlipHp();
                    return true;

                default:
                    Hp = 0;
                    IsDead = true;
                    return false;
            }
        }

        /// <summary>实际生效的死亡机制：没配置时按 twin 回退（共享血条 / 双面死）。</summary>
        public EnemyDeathRule EffectiveDeathRule
        {
            get
            {
                if (Definition == null)
                {
                    return EnemyDeathRule.SingleForm;
                }

                if (Definition.DeathRule != EnemyDeathRule.Unset)
                {
                    return Definition.DeathRule;
                }

                return Definition.Twin ? EnemyDeathRule.SharedHp : EnemyDeathRule.BothForms;
            }
        }

        /// <summary>
        /// 死亡翻面时的入场血量。调用时 <see cref="Side"/> 已经是背面，
        /// 所以 <see cref="Form"/> 的 MaxHp 就是背面自己的上限。
        /// inherit 的含义是「继承翻面时的当前血量」，但死亡翻面时血量已经归零，
        /// 没有可继承的值，因此同样退回背面满血（否则会退化成一滴血）。
        /// </summary>
        private int ResolveDeathFlipHp()
        {
            switch (Definition.FlipHpMode)
            {
                case EnemyFlipHpMode.Own:
                case EnemyFlipHpMode.Inherit:
                    return Form.MaxHp;

                default:
                    return Math.Max(1, (int)Math.Round(Form.MaxHp * Definition.FlipHpRatio));
            }
        }

        /// <summary>身上的 buff（加攻、易伤、护盾等）。</summary>
        public BuffContainer Buffs { get; } = new BuffContainer();

        /// <summary>攻击加成来自 buff（Strength 的 attack 修饰器）。</summary>
        public int AttackBonus => (int)Buffs.Flat("attack");

        /// <summary>当前形态这一轮洗好的招式队列。</summary>
        private readonly List<Data.EnemyIntentDefinition> m_Intents =
            new List<Data.EnemyIntentDefinition>();

        /// <summary>队列里下一个要执行的招式。</summary>
        public Data.EnemyIntentDefinition CurrentIntent =>
            m_Intents.Count > 0 ? m_Intents[0] : null;

        /// <summary>当前队列（[0] 是正在执行的这条，后面是接下来的）。UI 用来预览多个意图图标。</summary>
        public IReadOnlyList<Data.EnemyIntentDefinition> Intents => m_Intents;

        /// <summary>
        /// 用当前形态的招式池洗牌生成队列（一轮内不重复）。
        /// </summary>
        public void RefillIntents(IEnumerable<Data.EnemyIntentDefinition> pool)
        {
            m_Intents.Clear();
            if (pool != null)
            {
                m_Intents.AddRange(pool);
            }

            // 先按表里的行 id 排好，保证顺序模式的节奏稳定
            m_Intents.Sort((a, b) => a.Id.CompareTo(b.Id));

            bool sequence = Definition != null &&
                            Definition.IntentMode == Data.EnemyIntentMode.Sequence;
            if (sequence)
            {
                RaiseIntentChanged();
                return;
            }

            // Fisher-Yates 洗牌
            for (int i = m_Intents.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                Data.EnemyIntentDefinition swap = m_Intents[i];
                m_Intents[i] = m_Intents[j];
                m_Intents[j] = swap;
            }

            RaiseIntentChanged();
        }

        /// <summary>取走队首招式（执行完之后调用）。</summary>
        public void PopIntent()
        {
            if (m_Intents.Count > 0)
            {
                m_Intents.RemoveAt(0);
                RaiseIntentChanged();
            }
        }

        /// <summary>扣除生命。返回本次是否发生了翻面（用于播放翻转动画）。</summary>
        public bool TakeDamage(int amount)
        {
            if (IsDead || amount <= 0)
            {
                return false;
            }

            // 护甲先吸收伤害
            int absorbed = Math.Min(Armor, amount);
            if (absorbed > 0)
            {
                Armor -= absorbed;
                amount -= absorbed;
                if (amount <= 0)
                {
                    return false;
                }
            }

            Hp -= amount;
            if (Hp > 0)
            {
                return false;
            }

            return HandleLethalFormDeath();
        }
    }

    /// <summary>伤害来源，表现层据此决定播放时机。</summary>
    public enum HitOrigin
    {
        /// <summary>出牌本身造成的伤害：与翻面动画同时播。</summary>
        Play,

        /// <summary>翻面触发的瞬发伤害：等翻面与自身效果播完再播。</summary>
        Instant,
    }

    /// <summary>需要玩家做选择的类型。</summary>
    public enum ChoiceKind
    {
        None,

        /// <summary>选一张手牌翻面（条件反射的背面 / 旧正面）。</summary>
        FlipHandCard,

        /// <summary>选一张手牌丢弃（本能反应）。</summary>
        DiscardHandCard,

        /// <summary>选一张手牌（状态牌）获得「保留到打出为止」（深吸 / 剑盾）。</summary>
        RetainHandCard,

        /// <summary>从抽牌堆选一张置入手牌（协议）。</summary>
        PickFromDrawPile,

        /// <summary>从弃牌堆选一张置入手牌（追悔）。</summary>
        PickFromDiscardPile,
    }

    public enum PlayResult
    {
        Ok,
        NotPlayerTurn,
        NotEnoughEnergy,
        NeedsTarget,
        InvalidTarget,
        BattleOver,
        Busy,       // 上一手还在播放结算动画，拒绝新的操作

        /// <summary>这次出牌需要玩家先选一张牌（表现层进入选牌流程后再调 CompletePlay）。</summary>
        NeedsChoice,

        /// <summary>卡面的打出条件不满足（如围困要求手牌状态牌 > 3）。</summary>
        ConditionNotMet,
    }

    /// <summary>
    /// 战斗的纯逻辑部分，不依赖任何 UI。表现层只读取状态并播放动画。
    /// 数值全部来自占位配置（Q5）与数据表。
    /// </summary>
    public sealed class BattleState
    {
        /// <summary>规则参数都在 Resources/Config/BattleRules.asset 里配（见 <see cref="BattleRules"/>）。</summary>
        public static int MaxEnergy => BattleRules.Current.EnergyPerTurn;

        /// <summary>每回合抽牌数（抽 N 张，不是补到 N 张）。</summary>
        public static int DrawPerTurn => BattleRules.Current.DrawPerTurn;

        public static int PlayerMaxHp => BattleRules.Current.PlayerMaxHp;

        /// <summary>翻面请求的来源，仅用于调试与表现层区分。</summary>
        public enum FlipSource
        {
            Play,
            Effect,
            Keyword,
        }

        /// <summary>交给表现层的一次翻面：明确的起止面。</summary>
        public readonly struct FlipStep
        {
            public FlipStep(CardInstance card, CardFaceSide from, CardFaceSide to)
            {
                Card = card;
                From = from;
                To = to;
            }

            public CardInstance Card { get; }
            public CardFaceSide From { get; }
            public CardFaceSide To { get; }
        }

        /// <summary>排队中的一次翻面。</summary>
        public readonly struct PendingFlip
        {
            public PendingFlip(CardInstance card, FlipSource source, EnemyInstance target,
                CardFaceSide? targetSide = null)
            {
                Card = card;
                Source = source;
                Target = target;
                TargetSide = targetSide;
            }

            /// <summary>指定的目标面（null = 直接翻到另一面）。</summary>
            public CardFaceSide? TargetSide { get; }

            public CardInstance Card { get; }
            public FlipSource Source { get; }

            /// <summary>本次出牌选中的目标，「瞬发」结算时用。</summary>
            public EnemyInstance Target { get; }
        }

        private readonly List<PendingFlip> m_PendingFlips = new List<PendingFlip>();

        private readonly struct PendingInstant
        {
            public PendingInstant(CardInstance card, EnemyInstance target)
            {
                Card = card;
                Target = target;
            }

            public CardInstance Card { get; }
            public EnemyInstance Target { get; }
        }

        private readonly List<PendingInstant> m_PendingInstants = new List<PendingInstant>();

        /// <summary>翻面已经把瞬发收集起来，等动画播完再执行。</summary>
        public bool HasPendingInstants => m_PendingInstants.Count > 0;

        private bool m_InstantPhase;

        /// <summary>排队中的翻面，表现层按顺序播放。</summary>
        public IReadOnlyList<PendingFlip> PendingFlips => m_PendingFlips;

        /// <summary>还有翻面没落地。</summary>
        public bool IsResolvingFlips => m_PendingFlips.Count > 0;

        /// <summary>当前正在结算的翻面来源。</summary>
        public FlipSource CurrentFlipSource => m_FlipSource;

        private FlipSource m_FlipSource = FlipSource.Effect;

        /// <summary>
        /// 请求翻面：唯一入口。效果、关键词、出牌都走这里，
        /// 真正的翻面由表现层在动画落地时 Commit 触发。
        /// </summary>
        public void RequestFlip(CardInstance card, FlipSource source, EnemyInstance target = null)
        {
            if (card == null || IsBattleOver)
            {
                return;
            }

            m_PendingFlips.Add(new PendingFlip(card, source, target));
        }

        /// <summary>
        /// 请求翻到**指定面**（已经是那一面就什么都不做）。
        /// 电光火石用这个：即使「双重瞬发」连续触发两次，也只会收敛到目标面，不会来回翻。
        /// </summary>
        public void RequestFlipTo(CardInstance card, CardFaceSide side, FlipSource source,
            EnemyInstance target = null)
        {
            if (card == null || IsBattleOver)
            {
                return;
            }

            if (card.Side == side)
            {
                return;
            }

            // 同样走事件流：先发事件，再翻，再结算翻面派生。
            m_PendingFlips.Add(new PendingFlip(card, source, target, side));
        }

        /// <summary>
        /// 请求翻到指定面，但同一张牌已经排了同方向的翻面就不再重复排队。
        /// 用来处理「一次出牌打出多段伤害」：每一段都触发「伤害后翻面」，
        /// 但自动装填只应该翻一次。
        /// </summary>
        private void RequestFlipOnceTo(CardInstance card, CardFaceSide side)
        {
            if (card == null || IsBattleOver || card.Side == side)
            {
                return;
            }

            foreach (PendingFlip pending in m_PendingFlips)
            {
                if (!ReferenceEquals(pending.Card, card))
                {
                    continue;
                }

                CardFaceSide queued = pending.TargetSide ??
                                      (card.Side == CardFaceSide.Front
                                          ? CardFaceSide.Back
                                          : CardFaceSide.Front);
                if (queued == side)
                {
                    return;
                }
            }

            RequestFlipTo(card, side, FlipSource.Keyword);
        }

        private static CardFaceSide Opposite(CardFaceSide side)
        {
            return side == CardFaceSide.Front ? CardFaceSide.Back : CardFaceSide.Front;
        }

        /// <summary>
        /// 表现层处理翻面队列期间开启延迟结算：
        /// 翻面触发的「瞬发」伤害先入队，等弹道命中再扣血。
        /// </summary>
        public void BeginDeferDamage()
        {
            m_DeferDamage = true;
        }

        public void EndDeferDamage()
        {
            m_DeferDamage = false;
        }

        /// <summary>把指定的一张手牌丢进弃牌堆。不在手里就什么也不做。</summary>
        public void DiscardCard(CardInstance card)
        {
            if (card == null)
            {
                return;
            }

            for (int i = 0; i < m_Hand.Count; i++)
            {
                if (!ReferenceEquals(m_Hand[i], card))
                {
                    continue;
                }

                HandRemoveAt(i);
                m_DiscardPile.Add(card);
                CardDiscarded?.Invoke(card);
                RaiseChanged();
                RefreshPowerCards();
                return;
            }
        }

        /// <summary>失去护甲，最多扣到 0（不会转为扣血）。</summary>
        public void LosePlayerArmor(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            PlayerArmor = Math.Max(0, PlayerArmor - amount);
        }

        /// <summary>
        /// 手牌里指定类型的张数（用于「协同攻击」这类按张数结算的牌）。
        /// <paramref name="exclude"/> 用来排除「正在打出的这张牌」自己：
        /// 本作打出只是翻面、牌还在手里，不排除的话「手牌中每有一张攻击牌」会把自己算进去。
        /// </summary>
        public int CountHandOfType(CardType type, CardInstance exclude = null)
        {
            int count = 0;
            foreach (CardInstance card in m_Hand)
            {
                if (card == null || ReferenceEquals(card, exclude))
                {
                    continue;
                }

                if (card.Face.Type == type)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>把手牌全部丢进弃牌堆（不抽新牌）。</summary>
        public void DiscardHand()
        {
            while (m_Hand.Count > 0)
            {
                CardInstance card = m_Hand[0];
                HandRemoveAt(0);
                m_DiscardPile.Add(card);
                CardDiscarded?.Invoke(card);
            }
        }

        /// <summary>
        /// 提交队首翻面，返回这次翻面的起止面（没有请求时返回 null）。
        /// 翻面触发的瞬发只收集，由 <see cref="ResolvePendingInstants"/> 在动画播完后执行。
        /// </summary>
        public FlipStep? CommitNextFlip()
        {
            if (m_PendingFlips.Count == 0)
            {
                return null;
            }

            PendingFlip flip = m_PendingFlips[0];
            m_PendingFlips.RemoveAt(0);

            if (flip.Card == null)
            {
                return null;
            }

            CardFaceSide from = flip.Card.Side;

            // 指定了目标面就摆到那一面（同面则视为无效翻面）
            if (flip.TargetSide.HasValue && from == flip.TargetSide.Value)
            {
                return null;
            }

            m_FlipSource = flip.Source;
            m_PlayTarget = flip.Target;
            m_LastInstantFlip = null;
            try
            {
                if (flip.TargetSide.HasValue)
                {
                    flip.Card.SetSide(flip.TargetSide.Value);
                }
                else
                {
                    flip.Card.Flip();
                }
            }
            finally
            {
                m_PlayTarget = null;
                m_FlipSource = FlipSource.Effect;
            }

            // 相邻「自动火炮」的伤害不在这里触发：
            // 它是这次翻面的派生效果，必须等翻面动画播完再结算，
            // 由表现层在动画结束后调用 ResolveFlipDerived。
            return new FlipStep(flip.Card, from, flip.Card.Side);
        }

        /// <summary>
        /// 一次翻面的「派生结算」：翻面动画播完后由表现层调用。
        /// 目前只有相邻的自动火炮——它要排在翻面动画之后。
        /// </summary>
        public void ResolveFlipDerived(CardInstance flipped)
        {
            if (flipped == null || IsBattleOver || !IsInHand(flipped))
            {
                return;
            }

            TriggerAdjacentFlipDamage(flipped);
        }

        /// <summary>
        /// 执行翻面收集到的瞬发：表现层在翻面动画与自身效果都播完之后调用，
        /// 保证「瞬发在这两者之后」。
        /// </summary>
        public void ResolvePendingInstants()
        {
            if (m_PendingInstants.Count == 0)
            {
                return;
            }

            var batch = new List<PendingInstant>(m_PendingInstants);
            m_PendingInstants.Clear();

            m_InstantPhase = true;
            try
            {
                foreach (PendingInstant pending in batch)
                {
                    if (pending.Card == null)
                    {
                        continue;
                    }

                    RunTriggers(PlayerBuffs, Data.BuffTrigger.Flip, pending.Target);
                    InstantTriggered?.Invoke(pending.Card);

                    EnemyInstance flipped = TriggerInstant(pending.Card, pending.Target);
                    if (flipped != null)
                    {
                        LastInstantFlipEnemy = flipped;
                    }
                }
            }
            finally
            {
                m_InstantPhase = false;
            }
        }

        /// <summary>
        /// 执行一条 buff 的「触发动作 + 触发效果」。不关心这个 buff 是不是常驻在容器里，
        /// 所以开幕效果（一次性，不挂 buff）也复用它。
        /// </summary>
        /// <summary>触发式能力真正生效时抛一下，表现层据此让对应的能力牌弹一下。</summary>
        public event Action PowerTriggered;

        private void ExecuteBuffTrigger(Data.BuffDefinition definition, int stacks,
            EnemyInstance enemyOwner, CardInstance self, EnemyInstance target,
            bool formBound = false)
        {
            if (definition == null)
            {
                return;
            }

            if (formBound)
            {
                m_FormBoundDepth++;
            }

            // 触发式能力（triggerEffect 有内容）真正生效时通知表现层，让它把能力牌弹一下
            bool firedAbility = definition.TriggerAction == Data.BuffTriggerAction.Effect &&
                                !string.IsNullOrWhiteSpace(definition.TriggerEffect);
            if (firedAbility)
            {
                PowerTriggered?.Invoke();
            }

            switch (definition.TriggerAction)
            {
                case Data.BuffTriggerAction.FlipSelf:
                    if (enemyOwner != null)
                    {
                        FlipEnemy(enemyOwner);
                    }
                    else if (self != null)
                    {
                        RequestFlip(self, FlipSource.Effect);
                    }

                    break;

                case Data.BuffTriggerAction.Stun:
                    if (enemyOwner != null)
                    {
                        enemyOwner.Stunned = true;
                    }

                    break;

                case Data.BuffTriggerAction.StunAndFlip:
                    if (enemyOwner != null)
                    {
                        enemyOwner.Stunned = true;
                        FlipEnemy(enemyOwner);
                    }

                    break;
            }

            string spec = definition.TriggerEffect;
            if (string.IsNullOrWhiteSpace(spec))
            {
                return;
            }

            var context = new CardEffectContext
            {
                State = this,
                Card = null,
                Target = target,
                SelfEnemy = enemyOwner,
                Stacks = Math.Max(1, stacks),
                Face = new CardFace(definition.DisplayName, 0, CardType.Skill, 0, 0,
                    definition.Description, spec, null, null),
            };

            m_DeferDamage = true;
            try
            {
                CardEffects.ExecuteAll(context);
            }
            finally
            {
                m_DeferDamage = false;
                if (formBound)
                {
                    m_FormBoundDepth--;
                }
            }
        }

        /// <summary>
        /// 一条「能力牌贡献的 buff」。只记 (容器, buffId, 层数)，不记 BuffInstance：
        /// 同一 id 的 buff 会和其它来源合并成同一条实例（BuffContainer.Add），
        /// 直接删实例会把别的来源（撕毁、另一张能力牌…）的层数一起清掉。
        /// </summary>
        private readonly struct PowerBuffContribution
        {
            public PowerBuffContribution(BuffContainer target, int buffId, int stacks)
            {
                Target = target;
                BuffId = buffId;
                Stacks = stacks;
            }

            public BuffContainer Target { get; }

            public int BuffId { get; }

            public int Stacks { get; }
        }

        /// <summary>能力牌（面朝上、在手牌里）当前提供的 buff 贡献，按牌记录，失效时只收回自己的层数。</summary>
        private readonly Dictionary<CardInstance, List<PowerBuffContribution>> m_PowerBuffs =
            new Dictionary<CardInstance, List<PowerBuffContribution>>();

        /// <summary>执行能力牌效果时，把「这次加了多少层」收集到这里。</summary>
        private List<PowerBuffContribution> m_PowerRecording;

        /// <summary>
        /// 重算「手牌里正面朝上的能力牌」：
        /// 生效的牌执行一次它的效果并记住产生的 buff；不再生效的牌把那些 buff 摘掉。
        /// 能力牌没有能力区——它只要正面朝上躺在手牌里就一直生效。
        /// </summary>
        public void RefreshPowerCards()
        {
            var active = new List<CardInstance>();
            foreach (CardInstance card in m_Hand)
            {
                // 当前面是能力牌（Power）就生效；能力面可能长在背面
                if (card != null && card.Face.Type == CardType.Power)
                {
                    active.Add(card);
                }
            }

            // 失效：牌被翻到背面 / 打出 / 弃掉
            if (m_PowerBuffs.Count > 0)
            {
                var stale = new List<CardInstance>();
                foreach (KeyValuePair<CardInstance, List<PowerBuffContribution>> pair in m_PowerBuffs)
                {
                    if (!active.Contains(pair.Key))
                    {
                        stale.Add(pair.Key);
                    }
                }

                foreach (CardInstance card in stale)
                {
                    foreach (PowerBuffContribution contribution in m_PowerBuffs[card])
                    {
                        contribution.Target.RemoveStacks(contribution.BuffId, contribution.Stacks);
                    }

                    m_PowerBuffs.Remove(card);
                }
            }

            // 新生效：执行这一面的效果
            foreach (CardInstance card in active)
            {
                if (m_PowerBuffs.ContainsKey(card))
                {
                    continue;
                }

                var recorded = new List<PowerBuffContribution>();
                m_PowerRecording = recorded;
                try
                {
                    var context = new CardEffectContext
                    {
                        State = this,
                        Card = card,
                        Target = PickRandomAliveEnemy(),
                        Face = card.Face,
                    };

                    CardEffects.ExecuteAll(context);
                }
                finally
                {
                    m_PowerRecording = null;
                }

                m_PowerBuffs[card] = recorded;
            }
        }

        /// <summary>这张牌是不是某种手牌光环的提供者（当前面是 Power 且带该 tag）。</summary>
        private static bool IsHandAuraProvider(CardInstance card, string keyword)
        {
            return card != null && card.Face.Type == CardType.Power &&
                   card.Face.HasKeyword(keyword);
        }

        /// <summary>手牌里除 <paramref name="target"/> 外，是否有其他牌提供该光环。</summary>
        private bool HasOtherHandAura(CardInstance target, string keyword)
        {
            foreach (CardInstance card in m_Hand)
            {
                if (ReferenceEquals(card, target))
                {
                    continue;
                }

                if (IsHandAuraProvider(card, keyword))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>手牌里除 <paramref name="target"/> 外，有几张牌提供该光环。</summary>
        private int CountOtherHandAura(CardInstance target, string keyword)
        {
            int count = 0;
            foreach (CardInstance card in m_Hand)
            {
                if (ReferenceEquals(card, target))
                {
                    continue;
                }

                if (IsHandAuraProvider(card, keyword))
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>
        /// 这张牌实际生效的机制关键词：卡面自带 + 手牌光环授予。
        /// 例如倾泻面朝上时，其他手牌都视为带「自弃」。
        /// </summary>
        public bool CardHasKeyword(CardInstance card, string keyword)
        {
            if (card == null || string.IsNullOrEmpty(keyword))
            {
                return false;
            }

            if (card.HasKeyword(keyword))
            {
                return true;
            }

            if (keyword == KeywordMechanics.SelfDiscard &&
                HasOtherHandAura(card, KeywordMechanics.HandSelfDiscard))
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// 这张牌使用后额外获得的能量：每张其他「手牌回能」光环提供 1 点。
        /// 光环提供者自己不享受自己这一份。
        /// </summary>
        public int EnergyOnPlayBonus(CardInstance card)
        {
            if (card == null)
            {
                return 0;
            }

            return CountOtherHandAura(card, KeywordMechanics.HandEnergyOnUse);
        }

        /// <summary>
        /// 相邻牌效果（use_adjacent_*）的嵌套深度。
        /// 两张「暗藏杀意」相邻时会互相使用对方的背面/正面，形成无限递归，
        /// 所以同一条结算链里只允许最外层那一张生效。
        /// </summary>
        private int m_AdjacentUseDepth;

        /// <summary>当前是否允许执行「使用相邻牌」的效果（嵌套层不生效）。</summary>
        public bool CanUseAdjacent => m_AdjacentUseDepth == 0;

        public void BeginAdjacentUse()
        {
            m_AdjacentUseDepth++;
        }

        public void EndAdjacentUse()
        {
            m_AdjacentUseDepth = Math.Max(0, m_AdjacentUseDepth - 1);
        }

        /// <summary>这张牌现在还在手牌里吗（防止效果执行期间被弃掉/挪走）。</summary>
        public bool IsInHand(CardInstance card)
        {
            return card != null && m_Hand.Contains(card);
        }

        /// <summary>这张牌在手牌里的位置（不在手牌返回 -1）。相邻效果按这个顺序判定。</summary>
        public int HandIndexOf(CardInstance card)
        {
            if (card == null)
            {
                return -1;
            }

            for (int i = 0; i < m_Hand.Count; i++)
            {
                if (ReferenceEquals(m_Hand[i], card))
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>手牌第 <paramref name="index"/> 张的左右邻里，是否有一张当前面带着关键词。</summary>
        private bool HasAdjacentHandKeyword(int index, string keyword)
        {
            if (index < 0 || index >= m_Hand.Count || string.IsNullOrEmpty(keyword))
            {
                return false;
            }

            if (index > 0 && m_Hand[index - 1] != null && m_Hand[index - 1].HasKeyword(keyword))
            {
                return true;
            }

            return index + 1 < m_Hand.Count && m_Hand[index + 1] != null &&
                   m_Hand[index + 1].HasKeyword(keyword);
        }

        /// <summary>
        /// 形态能力作用域深度 > 0 时，期间新加的 buff 一律算「形态能力」
        /// （开幕壁垒、嗜血给的自愈…都归属于那一面，翻面要一起消失）。
        /// </summary>
        private int m_FormBoundDepth;

        /// <summary>
        /// 当前正在执行效果的卡：出牌 / 翻面瞬发 / 相邻牌效果都会设置。
        /// 伤害入队时记录它，表现层才知道特效该从哪张牌出发。
        /// </summary>
        private CardInstance m_ExecutingCard;

        /// <summary>当前效果来源卡（没有则为 null）。</summary>
        public CardInstance ExecutingCard => m_ExecutingCard;

        /// <summary>进入某张卡的效果上下文，返回上一张（配合 <see cref="ExitCardContext"/>）。</summary>
        public CardInstance EnterCardContext(CardInstance card)
        {
            CardInstance previous = m_ExecutingCard;
            m_ExecutingCard = card;
            return previous;
        }

        /// <summary>恢复上一层效果上下文。</summary>
        public void ExitCardContext(CardInstance previous)
        {
            m_ExecutingCard = previous;
        }

        /// <summary>
        /// 战斗开始时把玩家血量摆到整局进度里的值（RunState.Hp），
        /// 而不是每场都满血——这样离开战斗后的血量才不会被重置掉。
        /// </summary>
        public void BeginPlayerHp(int hp)
        {
            PlayerHp = Math.Min(PlayerMaxHp, Math.Max(1, hp));
        }

        /// <summary>
        /// 整场战斗的清理：牌堆/手牌/敌人/buff/各种队列全部清空，并把所有事件摘掉。
        /// 战斗界面关闭时调用，避免战斗状态（手牌、buff、待结算伤害…）泄露到下一场或别的界面。
        /// </summary>
        public void Clear()
        {
            HandClear();
            m_DrawPile.Clear();
            m_DiscardPile.Clear();
            m_ExhaustPile.Clear();
            ClearExileQueue();
            m_Enemies.Clear();
            m_MoonsFrozen.Clear();
            m_Pending.Clear();
            m_PendingFlips.Clear();
            m_PendingInstants.Clear();
            m_LastDamages.Clear();

            PlayerBuffs.Clear();
            m_PowerBuffs.Clear();
            m_PowerRecording = null;

            // 结算上下文与开关全部归位
            m_DeferDamage = false;
            m_InstantPhase = false;
            m_InstantDepth = 0;
            m_ExecutingCard = null;
            m_PlayTarget = null;
            m_FlipSource = FlipSource.Effect;
            m_LastInstantFlip = null;
            PendingChoice = ChoiceKind.None;
            SelectedForChoice = null;
            ChoiceSource = null;
            m_PlaysThisTurn = 0;
            InstantCountThisTurn = 0;
            TurnNumber = 0;
            IsPlayerTurn = false;

            // 摘掉所有订阅（UI 的 lambda 也是订阅者，不清会一直吊着界面对象）
            Changed = null;
            PlayerHpChanged = null;
            PlayerArmorChanged = null;
            EnergyChanged = null;
            DamageApplied = null;
            EnemyHealed = null;
            EnemyHpLost = null;
            PlayerHpLost = null;
            EnemyFlipped = null;
            EnemyDied = null;
            EnemyFled = null;
            BattleEnded = null;
            TurnStarted = null;
            TurnEnded = null;
            CardDrawn = null;
            CardDiscarded = null;
            InstantTriggered = null;
        }

        /// <summary>
        /// 战斗结束（胜/负）时的自我清理：把「只在战斗中成立」的东西清掉。
        /// 放在状态层而不是界面层，保证无论哪条路径结束战斗，
        /// 奖励 / 路线界面都拿不到力量、虚弱这些残留数值。
        /// 不摘事件（界面还要收 BattleEnded 继续走流程），彻底回收交给 Clear()。
        /// </summary>
        /// <summary>结束战斗的唯一入口：置胜负 → 清理战斗态 → 通知界面。</summary>
        private void FinishBattle(bool victory)
        {
            if (IsBattleOver)
            {
                return;
            }

            if (victory)
            {
                IsVictory = true;
            }
            else
            {
                IsDefeat = true;
            }

            ResetOnBattleEnd();
            BattleEnded?.Invoke(victory);
        }

        private void ResetOnBattleEnd()
        {
            PlayerBuffs.Clear();
            PlayerArmor = 0;
            Energy = 0;

            m_Pending.Clear();
            m_PendingInstants.Clear();
            m_PendingFlips.Clear();
            m_ExhaustPile.Clear();
            ClearExileQueue();
            m_ForcedPlayDepth = 0;
            m_DrawReleaseDepth = 0;
            m_PowerBuffs.Clear();
            m_PowerRecording = null;

            HandClear();
            m_DrawPile.Clear();
            m_DiscardPile.Clear();

            m_DeferDamage = false;
            m_InstantPhase = false;
            m_InstantDepth = 0;
            m_ExecutingCard = null;
            m_PlayTarget = null;
            PendingChoice = ChoiceKind.None;
            SelectedForChoice = null;
            ChoiceSource = null;

            RaiseChanged();
        }

        /// <summary>战斗结束时丢掉没执行的瞬发。</summary>
        public void ClearPendingInstants()
        {
            m_PendingInstants.Clear();
        }

        /// <summary>消耗堆：本场战斗内不再回到抽牌堆。</summary>
        private readonly List<CardInstance> m_ExhaustPile = new List<CardInstance>();

        public IReadOnlyList<CardInstance> ExhaustPile => m_ExhaustPile;

        /// <summary>把一张牌移出战斗（进消耗堆）。</summary>
        public void ExhaustCard(CardInstance card)
        {
            if (card == null)
            {
                return;
            }

            HandRemove(card);
            m_DrawPile.Remove(card);
            m_DiscardPile.Remove(card);

            if (!m_ExhaustPile.Contains(card))
            {
                m_ExhaustPile.Add(card);
            }

            CardExhausted?.Invoke(card);
            RaiseChanged();
        }

        private readonly List<CardInstance> m_DrawPile = new List<CardInstance>();
        private readonly List<CardInstance> m_Hand = new List<CardInstance>();
        private readonly List<CardInstance> m_DiscardPile = new List<CardInstance>();
        private readonly List<EnemyInstance> m_Enemies = new List<EnemyInstance>();

        /// <summary>
        /// 本回合已经冻结过「双月」手牌特性的敌人。
        /// 冻结前预览按当前手牌实时投影；冻结后只认已经加到 buff 上的数值，避免重复计算。
        /// </summary>
        private readonly HashSet<EnemyInstance> m_MoonsFrozen = new HashSet<EnemyInstance>();

        /// <summary>敌人回合开始特性的日志缓冲（目前只用于内部记录，不直接上界面）。</summary>
        private readonly List<string> m_EnemyTurnTraitsLog = new List<string>();
        private readonly System.Random m_Random = new System.Random();

        public IReadOnlyList<CardInstance> DrawPile => m_DrawPile;
        public IReadOnlyList<CardInstance> Hand => m_Hand;
        public IReadOnlyList<CardInstance> DiscardPile => m_DiscardPile;
        public IReadOnlyList<EnemyInstance> Enemies => m_Enemies;

        // ---------------------------------------------------------------
        // 表现事件流
        //
        // 手牌的所有增删都走下面的 HandAdd / HandRemove / HandRemoveAt / HandClear，
        // 由它们往 m_Events 压事件；表现层按顺序消费。
        //
        // 这里只是「手牌」这一段的骨架：其它演出（翻面、伤害、瞬发）仍走原有的
        // PendingFlips / PendingHits / PendingInstants 队列，后续再逐步并进来。
        //
        // 不变量：除了这四个方法，任何地方都不许直接改 m_Hand。
        // 违反它 = 事件流缺口 = 表现层会与状态不一致。
        // ---------------------------------------------------------------

        /// <summary>手牌相关的事件类型。</summary>
        public enum PresentKind
        {
            /// <summary>一张牌进入手牌（发牌 / 抽牌）。</summary>
            CardDrawn,

            /// <summary>一张牌离开手牌（打出翻面后仍留在手上，不算离开；弃牌 / 消耗才算）。</summary>
            CardLeftHand,

            /// <summary>整手清空（回合结束弃牌等批量操作）。</summary>
            HandCleared,

            /// <summary>一张牌翻面（逻辑已翻好，表现层补播 from → to 的动画）。</summary>
            CardFlipped,
        }

        /// <summary>一条表现事件。顺序即逻辑发生的顺序。</summary>
        public readonly struct PresentEvent
        {
            public PresentEvent(PresentKind kind, CardInstance card, int count,
                CardFaceSide side = CardFaceSide.Front)
            {
                Kind = kind;
                Card = card;
                Count = count;
                Side = side;
            }

            public PresentKind Kind { get; }

            /// <summary>涉及的牌；<see cref="PresentKind.HandCleared"/> 时为 null。</summary>
            public CardInstance Card { get; }

            /// <summary>数量（批量事件用）。</summary>
            public int Count { get; }

            /// <summary>翻面事件的目标面。</summary>
            public CardFaceSide Side { get; }
        }

        private readonly List<PresentEvent> m_Events = new List<PresentEvent>();

        /// <summary>待表现的事件（按发生顺序）。表现层消费后调用 <see cref="ClearEvents"/>。</summary>
        public IReadOnlyList<PresentEvent> Events => m_Events;

        /// <summary>手牌版本号：每次增删自增。开发期用它断言「视图与状态一致」。</summary>
        public int HandVersion { get; private set; }

        public void ClearEvents()
        {
            m_Events.Clear();
        }

        private void Emit(PresentKind kind, CardInstance card, int count = 1,
            CardFaceSide side = CardFaceSide.Front)
        {
            m_Events.Add(new PresentEvent(kind, card, count, side));
            m_EventSeq++;
            if (TraceEvents)
            {
                UnityEngine.Debug.Log($"[事件流] 发出 #{m_EventSeq} {kind}"
                    + $" card={(card != null ? card.Definition.Id.ToString() : "-")}"
                    + $" side={side} count={count}");
            }
        }

        /// <summary>事件流调试日志开关。</summary>
        public const bool TraceEvents = true;

        private int m_EventSeq;

        /// <summary>把手牌加进手里并发出事件。**唯一**的加牌入口。</summary>
        private void HandAdd(CardInstance card)
        {
            if (card == null)
            {
                return;
            }

            m_Hand.Add(card);
            HandVersion++;
            Emit(PresentKind.CardDrawn, card);
        }

        /// <summary>把指定牌移出手牌并发出事件。牌不在手里时什么也不做。</summary>
        private void HandRemove(CardInstance card)
        {
            int index = m_Hand.IndexOf(card);
            if (index < 0)
            {
                return;
            }

            // 「保留到打出为止」只在手牌里有效：一旦离手（弃掉/消耗/打出）就清掉，
            // 否则标记会跟着牌实例回到牌库，下一轮抽到还是永久保留。
            card.RetainUntilPlayed = false;
            m_Hand.RemoveAt(index);
            HandVersion++;
            Emit(PresentKind.CardLeftHand, card);
        }

        /// <summary>按下标移出手牌并发出事件。</summary>
        private void HandRemoveAt(int index)
        {
            if (index < 0 || index >= m_Hand.Count)
            {
                return;
            }

            CardInstance card = m_Hand[index];
            if (card != null)
            {
                card.RetainUntilPlayed = false;
            }

            m_Hand.RemoveAt(index);
            HandVersion++;
            Emit(PresentKind.CardLeftHand, card);
        }

        /// <summary>清空手牌并发出事件（批量）。</summary>
        private void HandClear()
        {
            int count = m_Hand.Count;
            m_Hand.Clear();
            HandVersion++;
            if (count > 0)
            {
                Emit(PresentKind.HandCleared, null, count);
            }
        }

        // ==== 事件流骨架结束（以下代码不得直接改 m_Hand）====


        /// <summary>调试台用：往抽牌堆塞一张牌（放最上面，下一次抽牌就能摸到）。</summary>
        public void DebugAddToDrawPile(Data.CardDefinition definition)
        {
            if (definition == null)
            {
                return;
            }

            var instance = new CardInstance(definition);
            instance.Flipped += OnCardFlipped;
            m_DrawPile.Insert(0, instance);
        }

        /// <summary>调试台用：直接往手牌里塞一张（不经过抽牌堆）。</summary>
        public void DebugAddToHand(Data.CardDefinition definition)
        {
            if (definition == null)
            {
                return;
            }

            var instance = new CardInstance(definition);
            instance.Flipped += OnCardFlipped;
            HandAdd(instance);
            CardDrawn?.Invoke(instance);
            RefreshPowerCards();
            RaiseChanged();
        }

        /// <summary>
        /// 调试台用：把当前手牌换成指定的一组牌（原来的手牌进弃牌堆）。
        /// 用来快速测试新卡，不影响抽牌堆和牌组。
        /// </summary>
        public void DebugReplaceHand(IEnumerable<Data.CardDefinition> definitions)
        {
            DiscardHand();

            if (definitions == null)
            {
                RaiseChanged();
                return;
            }

            foreach (Data.CardDefinition definition in definitions)
            {
                DebugAddToHand(definition);
            }
        }

        /// <summary>调试台用：直接改当前能量。</summary>
        public void DebugSetEnergy(int value)
        {
            Energy = System.Math.Max(0, value);
        }

        /// <summary>
        /// 任何会影响界面的数值变化都会触发这个事件（玩家/敌人生命、护甲、能量、buff、意图、手牌）。
        /// UI 侧收到后只置脏位、帧末合并刷新，所以这里可以放心地"多抛"。
        /// </summary>
        public event System.Action Changed;

        private void RaiseChanged()
        {
            Changed?.Invoke();
        }

        private int m_PlayerHp;

        /// <summary>本回合已经结算过多少次「瞬发」（闪电破击这类牌要用）。</summary>
        public int InstantCountThisTurn { get; private set; }

        /// <summary>等待玩家选一张手牌（条件反射）。</summary>
        public bool HasPendingChoice => PendingChoice != ChoiceKind.None;

        public ChoiceKind PendingChoice { get; private set; }

        /// <summary>进入「选一张手牌」状态；<paramref name="source"/> 是发起这次选择的牌，选它时会被排除。</summary>
        public void BeginChoice(ChoiceKind kind, CardInstance source = null)
        {
            PendingChoice = kind;
            ChoiceSource = source;
        }

        /// <summary>发起这次选择的牌（正在结算的那张，不能选它自己）。</summary>
        public CardInstance ChoiceSource { get; private set; }

        /// <summary>当前被选中的那张手牌（还没确认）。</summary>
        public CardInstance SelectedForChoice { get; private set; }

        /// <summary>选一张手牌（只记录，等确认）。</summary>
        public bool SelectForChoice(CardInstance card)
        {
            if (PendingChoice == ChoiceKind.None || card == null)
            {
                return false;
            }

            if (!CanSelectForChoice(card))
            {
                return false;
            }

            SelectedForChoice = card;
            return true;
        }

        /// <summary>这张牌现在能不能被选（选牌 UI 用它决定亮/暗）。</summary>
        public bool CanSelectForChoice(CardInstance card)
        {
            if (card == null)
            {
                return false;
            }

            switch (PendingChoice)
            {
                case ChoiceKind.FlipHandCard:
                    // 手牌里任意一张（翻面它）
                    return m_Hand.Contains(card) && !ReferenceEquals(card, ChoiceSource);

                case ChoiceKind.DiscardHandCard:
                    // 手牌里任意一张，但不能把正在结算的这张自己丢掉
                    return m_Hand.Contains(card) && !ReferenceEquals(card, ChoiceSource);

                case ChoiceKind.RetainHandCard:
                    // 只能是状态牌
                    return m_Hand.Contains(card) && card.Face.Type == CardType.Status;

                case ChoiceKind.PickFromDrawPile:
                    return m_DrawPile.Contains(card);

                case ChoiceKind.PickFromDiscardPile:
                    return m_DiscardPile.Contains(card);

                default:
                    return false;
            }
        }

        /// <summary>确认选择，真正执行。</summary>
        public bool ConfirmChoice()
        {
            if (PendingChoice == ChoiceKind.None || SelectedForChoice == null)
            {
                return false;
            }

            ChoiceKind kind = PendingChoice;
            CardInstance card = SelectedForChoice;

            PendingChoice = ChoiceKind.None;
            SelectedForChoice = null;
            ChoiceSource = null;

            switch (kind)
            {
                case ChoiceKind.FlipHandCard:
                    RequestFlip(card, FlipSource.Effect);
                    break;

                case ChoiceKind.DiscardHandCard:
                    DiscardCard(card);
                    break;

                case ChoiceKind.RetainHandCard:
                    card.RetainUntilPlayed = true;
                    break;

                case ChoiceKind.PickFromDrawPile:
                    if (m_DrawPile.Remove(card))
                    {
                        HandAdd(card);
                        // 和普通抽牌同一条链路：界面据此重建手牌并播抽牌动画
                        CardDrawn?.Invoke(card);
                    }

                    break;

                case ChoiceKind.PickFromDiscardPile:
                    if (m_DiscardPile.Remove(card))
                    {
                        HandAdd(card);
                        CardRecovered?.Invoke(card);
                    }

                    break;
            }

            RaiseChanged();
            return true;
        }

        public void ClearChoice()
        {
            PendingChoice = ChoiceKind.None;
            SelectedForChoice = null;
            ChoiceSource = null;
        }

        /// <summary>玩家身上的 buff。</summary>
        public BuffContainer PlayerBuffs { get; } = new BuffContainer();

        private BuffDefinition[] m_BuffPool;

        /// <summary>按 id 找 buff 定义。</summary>
        public BuffDefinition FindBuff(int id)
        {
            if (m_BuffPool == null)
            {
                BattleContent content = UnityEngine.Resources.Load<BattleContent>("BattleContent");
                m_BuffPool = content != null ? content.Buffs : null;
            }

            if (m_BuffPool == null)
            {
                return null;
            }

            foreach (BuffDefinition buff in m_BuffPool)
            {
                if (buff != null && buff.Id == id)
                {
                    return buff;
                }
            }

            return null;
        }

        /// <summary>按内部名找 buff 定义（意图表里用名字更直观）。</summary>
        public BuffDefinition FindBuffByName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }

            if (m_BuffPool == null)
            {
                FindBuff(0);
            }

            if (m_BuffPool == null)
            {
                return null;
            }

            foreach (BuffDefinition buff in m_BuffPool)
            {
                if (buff != null && string.Equals(buff.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return buff;
                }
            }

            return null;
        }

        /// <summary>给玩家或敌人施加 buff（卡牌效果、意图、脚本都走这里）。</summary>
        /// <param name="formBound">
        /// 是否是「形态能力」：只在当前这一面朝上时存在，翻面时会被换成新面的能力。
        /// </param>
        public void ApplyBuff(BuffContainer target, int buffId, int stacks, int turns,
            bool formBound = false)
        {
            BuffDefinition def = FindBuff(buffId);
            if (def == null || target == null)
            {
                return;
            }

            // 记录「这次加了多少层」——同一 id 的 buff 会与其它来源合并成一条实例，
            // 能力牌失效时只能收回自己贡献的层数，不能整条删。
            BuffInstance beforeAdd = target.Find(buffId);
            int stacksBefore = beforeAdd != null ? beforeAdd.Stacks : 0;

            target.Add(def, Math.Max(1, stacks), turns);

            if (formBound || m_FormBoundDepth > 0)
            {
                BuffInstance bound = target.Find(buffId);
                if (bound != null)
                {
                    bound.FormBound = true;
                }
            }

            // 能力牌施加的 buff 要记来源，牌离开「正面朝上」时按贡献层数收回
            if (m_PowerRecording != null)
            {
                BuffInstance afterAdd = target.Find(buffId);
                int added = (afterAdd != null ? afterAdd.Stacks : 0) - stacksBefore;
                if (added > 0)
                {
                    m_PowerRecording.Add(new PowerBuffContribution(target, buffId, added));
                }
            }
        }

        /// <summary>
        /// 数值预览：把「这张牌现在打出去会是多少」算出来给界面显示。
        /// 和结算走同一套 <see cref="ApplyBuffModifiers"/>，所以显示值和实际值不会打架。
        /// </summary>
        public readonly struct ValuePreview
        {
            public ValuePreview(int value, int baseValue)
            {
                Value = value;
                BaseValue = baseValue;
            }

            public int Value { get; }
            public int BaseValue { get; }

            /// <summary>和卡面原值不同（界面据此标红）。</summary>
            public bool Modified => Value != BaseValue;
        }

        /// <summary>当前出牌结算中的 X 值（X 费 / {X} 占位用）。</summary>
        public int CurrentX { get; private set; }

        /// <summary>
        /// 这一面的 X 来源：energy（剩余能量）/ status（手牌状态牌数）/ hand（手牌数）。
        /// 没配 x 参数返回 null。
        /// </summary>
        public string XSource(Data.CardFace face)
        {
            if (face.Params != null && face.Params.TryGetValue("x", out string src))
            {
                return src == null ? null : src.Trim().ToLowerInvariant();
            }

            return null;
        }

        /// <summary>
        /// 这一面是不是「X 费」：params 里写 <c>xcost=energy/status/hand</c>。
        /// 只写 <c>x=…</c> 的是「数值用 X」，费用仍按 cost 列（全力一击 / 自愈这类）。
        /// </summary>
        public bool HasXCost(Data.CardFace face)
        {
            return face.Params != null && face.Params.ContainsKey("xcost");
        }

        /// <summary>按 xcost 的来源算这一面的费用。</summary>
        public int EvaluateXCost(Data.CardFace face)
        {
            if (!HasXCost(face))
            {
                return 0;
            }

            string src = face.Params["xcost"];
            src = src == null ? string.Empty : src.Trim().ToLowerInvariant();
            switch (src)
            {
                case "energy":
                    return Math.Max(0, Energy);
                case "status":
                    return CountHandOfType(CardType.Status);
                case "hand":
                    return m_Hand.Count;
                default:
                    return 0;
            }
        }

        /// <summary>
        /// 按来源算这一面的 X 值。
        /// <paramref name="exclude"/> 用来排除「正在打出的这张牌」自己（见 CountHandOfType）：
        /// 本作打出＝翻面、牌还留在手里，不排除会把「手牌中每有一张牌」算多一张。
        /// </summary>
        public int EvaluateX(Data.CardFace face, CardInstance exclude = null)
        {
            string src = XSource(face);
            if (string.IsNullOrEmpty(src))
            {
                return 0;
            }

            switch (src)
            {
                case "energy":
                    return Math.Max(0, Energy);
                case "status":
                    return CountHandOfType(CardType.Status, exclude);
                case "hand":
                    int handCount = m_Hand.Count;
                    if (exclude != null && IsInHand(exclude))
                    {
                        handCount--;
                    }

                    return Math.Max(0, handCount);
                default:
                    return 0;
            }
        }

        /// <summary>
        /// 卡面能不能打：目前支持 <c>params.require = status&gt;N</c>（围困：手牌状态牌多于 N 张）。
        /// </summary>
        public bool CanPlayFace(Data.CardFace face)
        {
            if (face.Params == null || !face.Params.TryGetValue("require", out string rule) ||
                string.IsNullOrWhiteSpace(rule))
            {
                return true;
            }

            rule = rule.Trim().ToLowerInvariant();
            if (rule.StartsWith("status>"))
            {
                if (int.TryParse(rule.Substring("status>".Length), out int limit))
                {
                    return CountHandOfType(CardType.Status) > limit;
                }
            }

            return true;
        }

        /// <summary>给表现层用的费用查询（含 X 费与 buff 修饰）。</summary>
        public int EffectiveCostFor(Data.CardFace face)
        {
            return EffectiveCost(face);
        }

        /// <summary>这张牌打出去的实际伤害；给了 target 就把目标的易伤也算进去。</summary>
        public ValuePreview PreviewPlayerDamage(Data.CardFace face, EnemyInstance target)
        {
            int baseValue = face.Damage;

            // 力量（attack 修饰器）先加到基础伤害上，和 DamageEnemy 的算法保持一致
            int value = baseValue + (int)PlayerBuffs.Flat("attack");
            value = ApplyBuffModifiers(value, "damage_dealt", PlayerBuffs);

            if (target != null && !target.IsDead)
            {
                // 目标侧的减伤/易伤（预览不能消耗层数）
                value = ApplyBuffModifiers(value, "damage_taken", target.Buffs);
            }

            return new ValuePreview(value, baseValue);
        }

        /// <summary>这张牌打出去的护甲（目前没有护甲类 buff，预留同样的接口）。</summary>
        public ValuePreview PreviewPlayerArmor(Data.CardFace face)
        {
            int baseValue = face.Armor;
            int value = ApplyBuffModifiers(baseValue, "armor_dealt", PlayerBuffs);
            return new ValuePreview(value, baseValue);
        }

        /// <summary>敌人这一招打在玩家身上的实际伤害（含敌人攻击加成与玩家易伤/减伤）。</summary>
        public ValuePreview PreviewEnemyAttack(EnemyInstance enemy)
        {
            if (enemy == null || enemy.CurrentIntent == null)
            {
                return new ValuePreview(0, 0);
            }

            int baseValue = enemy.CurrentIntent.Value;

            // 冻结前，双月的「背面手牌 → 力量」还没有加到 buff 上，预览要实时投影出来
            int value = baseValue + enemy.AttackBonus + PendingMoonsStrength(enemy);
            value = ApplyBuffModifiers(value, "damage_dealt", enemy.Buffs);
            value = ApplyBuffModifiers(value, "damage_taken", PlayerBuffs);
            return new ValuePreview(value, baseValue);
        }

        /// <summary>敌人这一招会获得多少护甲（含敏捷 / armor_gain 修饰）。</summary>
        public ValuePreview PreviewEnemyArmor(EnemyInstance enemy)
        {
            if (enemy == null || enemy.CurrentIntent == null)
            {
                return new ValuePreview(0, 0);
            }

            int baseValue = enemy.CurrentIntent.Value;

            // 冻结前，双月的「正面手牌 → 敏捷」同样要实时投影
            int value = baseValue + (int)enemy.Buffs.Flat("armor_gain") +
                        PendingMoonsDexterity(enemy);
            return new ValuePreview(value, baseValue);
        }

        /// <summary>
        /// 收集这张牌这一面的「显示用 token」（如 {demage} 的实时值、协同攻击的总伤害）。
        /// 结果已经过玩家 buff 修正（给了 target 还会算目标易伤）。
        /// </summary>
        public void CollectPreviewTokens(Data.CardFace face, EnemyInstance target,
            System.Collections.Generic.IDictionary<string, int> tokens)
        {
            if (tokens == null)
            {
                return;
            }

            CardEffects.CollectPreviewTokens(face, this, target, tokens);

            // {x}：描述里显示当前 X 值（X 费牌 X = 当前能量，其余按来源算）
            int x = EvaluateX(face);
            if (!string.IsNullOrEmpty(XSource(face)))
            {
                tokens["x"] = x;
            }

            // 伤害类 token 统一过一遍 buff，保证和实际结算一致
            if (tokens.ContainsKey("total_damage"))
            {
                int value = ApplyBuffModifiers(tokens["total_damage"], "damage_dealt", PlayerBuffs);
                if (target != null && !target.IsDead)
                {
                    value = ApplyBuffModifiers(value, "damage_taken", target.Buffs);
                }

                tokens["total_damage"] = value;
            }

            if (tokens.ContainsKey("demage"))
            {
                int value = ApplyBuffModifiers(tokens["demage"], "damage_dealt", PlayerBuffs);
                if (target != null && !target.IsDead)
                {
                    value = ApplyBuffModifiers(value, "damage_taken", target.Buffs);
                }

                tokens["demage"] = value;
            }

            if (tokens.ContainsKey("total_armor"))
            {
                tokens["total_armor"] = ApplyBuffModifiers(tokens["total_armor"], "armor_dealt", PlayerBuffs);
            }
        }

        /// <summary>
        /// 按某个 stat 的修饰器修正数值：先叠加 + / -，再乘以 * 系数。
        /// <paramref name="consume"/> 为真时，参与结算的按次数消耗 buff 会掉一层。
        /// </summary>
        public static int ApplyBuffModifiers(int amount, string stat, BuffContainer source,
            bool consume = false)
        {
            if (source == null || source.Buffs.Count == 0)
            {
                return amount;
            }

            float value = (amount + source.Flat(stat)) * source.Factor(stat);
            // 四舍五入而不是银行家舍入：易伤 50% 时 7 点要变 11，不能因为 .5 被舍成 10
            int result = System.Math.Max(0,
                (int)System.Math.Round(value, System.MidpointRounding.AwayFromZero));

            if (consume)
            {
                source.ConsumeByStat(stat);
            }

            return result;
        }

        /// <summary>
        /// 随机挑一个活着的敌人。
        /// 设计规则：任何「自动使用/间接释放」的卡牌，若它需要目标，
        /// 一律随机选一个敌人，而不是让目标为空导致效果静默不生效。
        /// </summary>
        public EnemyInstance PickRandomAliveEnemy()
        {
            int alive = 0;
            foreach (EnemyInstance enemy in m_Enemies)
            {
                if (enemy != null && !enemy.IsDead)
                {
                    alive++;
                }
            }

            if (alive == 0)
            {
                return null;
            }

            int pick = UnityEngine.Random.Range(0, alive);
            foreach (EnemyInstance enemy in m_Enemies)
            {
                if (enemy == null || enemy.IsDead)
                {
                    continue;
                }

                if (pick == 0)
                {
                    return enemy;
                }

                pick--;
            }

            return null;
        }

        /// <summary>
        /// 自动使用时决定目标：优先用已有目标，失效或没有就随机一个。
        /// 只对「需要目标」的面做这个处理，不需要目标的保持原样。
        /// </summary>
        public EnemyInstance ResolveAutoTarget(CardFace face, EnemyInstance preferred)
        {
            if (!face.NeedsTarget)
            {
                return preferred;
            }

            if (preferred != null && !preferred.IsDead)
            {
                return preferred;
            }

            return PickRandomAliveEnemy();
        }

        /// <summary>第一个活着的敌人（触发型 buff 需要一个默认目标）。</summary>
        public EnemyInstance FirstAliveEnemy()
        {
            foreach (EnemyInstance enemy in m_Enemies)
            {
                if (enemy != null && !enemy.IsDead)
                {
                    return enemy;
                }
            }

            return null;
        }

        /// <summary>跑某个容器上指定触发时机的 buff 效果。</summary>
        private void RunTriggers(BuffContainer owner, Data.BuffTrigger trigger, EnemyInstance target,
            EnemyInstance enemyOwner = null, CardInstance self = null)
        {
            if (owner == null)
            {
                return;
            }

            foreach (BuffInstance buff in owner.WithTrigger(trigger))
            {
                // 有阈值就累计，没到就等下回
                if (!owner.TickCounter(buff))
                {
                    continue;
                }

                owner.ResetCounter(buff);

                // 「下回合力量流失」这类延迟 buff：回合结束时按层数转成目标 buff，然后自己消失
                if (enemyOwner != null && buff.Definition.TriggerEffect != null &&
                    buff.Definition.TriggerEffect.StartsWith("convert_stacks:", StringComparison.OrdinalIgnoreCase))
                {
                    string idText = buff.Definition.TriggerEffect.Substring("convert_stacks:".Length).Trim();
                    if (int.TryParse(idText, out int targetId) && buff.Stacks > 0)
                    {
                        Data.BuffDefinition converted = FindBuff(targetId);
                        if (converted != null)
                        {
                            enemyOwner.Buffs.Add(converted, buff.Stacks, -1);
                        }
                    }

                    owner.Consume(buff, buff.Stacks);
                    continue;
                }

                // 「自愈」要按层数回血并清零，单独处理
                if (enemyOwner != null &&
                    string.Equals(buff.Definition.TriggerEffect, "heal_by_stacks",
                        StringComparison.OrdinalIgnoreCase))
                {
                    int healAmount = buff.Stacks;
                    if (healAmount > 0)
                    {
                        HealEnemy(enemyOwner, healAmount);
                    }

                    owner.Consume(buff, buff.Stacks);
                    continue;
                }

                ExecuteBuffTrigger(buff.Definition, buff.Stacks, enemyOwner, self, target, buff.FormBound);

                if (buff.Definition.Consume == Data.BuffConsume.Count)
                {
                    owner.Consume(buff);
                }
            }

            // 触发跑完之后按数据配置衰减（decayTrigger == 当前时机就掉层）
            owner.DecayByTrigger(trigger);
        }

        private int m_PlayerArmor;
        private int m_Energy;

        public int PlayerHp
        {
            get => m_PlayerHp;
            private set
            {
                if (m_PlayerHp == value) return;
                m_PlayerHp = value;
                PlayerHpChanged?.Invoke(value);
                RaiseChanged();
            }
        }


        public int PlayerArmor
        {
            get => m_PlayerArmor;
            private set
            {
                if (m_PlayerArmor == value) return;
                m_PlayerArmor = value;
                PlayerArmorChanged?.Invoke(value);
                RaiseChanged();
            }
        }

        public int Energy
        {
            get => m_Energy;
            private set
            {
                if (m_Energy == value) return;
                m_Energy = value;
                EnergyChanged?.Invoke(value);
                RaiseChanged();
            }
        }
        public bool IsPlayerTurn { get; private set; }

        /// <summary>当前是第几个玩家回合（从 1 开始）。</summary>
        public int TurnNumber { get; private set; }
        public bool IsVictory { get; private set; }
        public bool IsDefeat { get; private set; }
        public bool IsBattleOver => IsVictory || IsDefeat;

        /// <summary>敌人被翻面时触发，参数为该敌人。</summary>
        public event Action<EnemyInstance> EnemyFlipped;

        /// <summary>敌人被召唤上场（界面据此重建敌人区）。</summary>
        public event Action<EnemyInstance> EnemySummoned;

        /// <summary>场上敌人上限（敌人区 900 宽，4 张 192 宽的卡放得下，再多就溢出）。</summary>
        public const int MaxEnemiesOnField = 4;

        /// <summary>战斗结束（胜利或失败）时触发。</summary>
        public event Action<bool> BattleEnded;

        /// <summary>一次伤害真正落地时触发（延迟扣血后的提交点）。</summary>
        public event Action<EnemyInstance, int> DamageApplied;

        /// <summary>
        /// 敌人**实际**回了多少血（超出当前形态上限的部分不算）。
        /// 界面据此弹「+N」跳字；所有回血都必须走 <see cref="HealEnemy"/> 才会触发。
        /// </summary>
        public event Action<EnemyInstance, int> EnemyHealed;

        /// <summary>
        /// 敌人**失去生命**（不是伤害）：不走护甲、不吃易伤/减伤、不触发受击与破甲。
        /// 和 <see cref="DamageApplied"/> 分开，界面据此弹「-N」但不播受击抖动/弹道。
        /// </summary>
        public event Action<EnemyInstance, int> EnemyHpLost;

        /// <summary>
        /// 玩家**失去生命**（不是伤害）：走 <c>losehp</c> 这类效果时触发，
        /// 和「被敌人打掉血」区分开。
        /// </summary>
        public event Action<int> PlayerHpLost;

        /// <summary>敌人死亡。</summary>
        public event Action<EnemyInstance> EnemyDied;

        /// <summary>
        /// 敌人逃跑离场（不是死亡）：界面要播「渐隐」而不是斩杀动画。
        /// </summary>
        public event Action<EnemyInstance> EnemyFled;

        /// <summary>玩家数值变化。</summary>
        public event Action<int> PlayerHpChanged;
        public event Action<int> PlayerArmorChanged;
        public event Action<int> EnergyChanged;

        /// <summary>手牌增减。</summary>
        public event Action<CardInstance> CardDrawn;
        public event Action<CardInstance> CardDiscarded;

        /// <summary>一张牌被消耗（进消耗堆）。</summary>
        public event Action<CardInstance> CardExhausted;

        /// <summary>从弃牌堆捡回手牌（追悔）：界面用弃牌堆作为飞入起点。</summary>
        public event Action<CardInstance> CardRecovered;

        /// <summary>回合开始 / 结束。</summary>
        public event Action<int> TurnStarted;
        public event Action TurnEnded;

        /// <summary>「瞬发」被触发。</summary>
        public event Action<CardInstance> InstantTriggered;

        private EnemyIntentDefinition[] m_IntentPool;

        public void Setup(IEnumerable<CardDefinition> cards, IEnumerable<EnemyDefinition> enemies)
        {
            m_DrawPile.Clear();
            HandClear();
            m_DiscardPile.Clear();
            m_Enemies.Clear();
            m_MoonsFrozen.Clear();

            // 新一场：贪婪计数器归零（卡牌标记跟着 CardInstance 一起重建，天然清空）
            m_PlaysThisTurn = 0;

            foreach (CardDefinition card in cards)
            {
                var instance = new CardInstance(card);
                instance.Flipped += OnCardFlipped;
                m_DrawPile.Add(instance);
            }

            // 招式池来自数据表，一次读入并缓存
            BattleContent content = UnityEngine.Resources.Load<BattleContent>("BattleContent");
            m_IntentPool = content != null ? content.EnemyIntents : null;

            foreach (EnemyDefinition enemy in enemies)
            {
                var instance = new EnemyInstance(enemy);
                instance.Armor = enemy.FrontArmor;
                ApplyFormBuffs(instance);            // 怪物特性 = 初始 buff
                instance.RefillIntents(IntentsFor(instance));
                m_Enemies.Add(instance);

                // 敌人身上的任何数值变化都上抛给 UI（响应式刷新的数据源）
                instance.HpChanged += _ => RaiseChanged();
                instance.ArmorChanged += _ => RaiseChanged();
                instance.IntentChanged += _ => RaiseChanged();
                instance.Buffs.Changed += _ => RaiseChanged();
            }

            PlayerBuffs.Changed += _ => RaiseChanged();

            // 开幕特性：初始 buff 挂完之后跑一次（给玩家虚弱、给自己力量/荆棘等）
            foreach (EnemyInstance enemy in m_Enemies)
            {
                RunTriggers(enemy.Buffs, Data.BuffTrigger.BattleStart, null, enemy);
            }

            Shuffle(m_DrawPile);
            PlayerHp = PlayerMaxHp;
            PlayerArmor = 0;
            Energy = 0;
            IsVictory = false;
            IsDefeat = false;
            IsPlayerTurn = false;
            TurnEnded?.Invoke();

        }

        public void StartPlayerTurn()
        {
            if (IsBattleOver)
            {
                return;
            }

            IsPlayerTurn = true;
            EnemyActionPhase = false;
            InstantCountThisTurn = 0;
            PendingChoice = ChoiceKind.None;
            SelectedForChoice = null;
            ChoiceSource = null;
            m_PlaysThisTurn = 0;
            m_MoonsFrozen.Clear();
            TurnNumber++;
            TurnStarted?.Invoke(TurnNumber);
            Energy = MaxEnergy;
            // 护甲清零是一条可被 buff 拦住的规则（壁垒 buff 就是拦它）
            if (!PlayerBuffs.BlocksRule("armor_clear"))
            {
                PlayerArmor = 0;
            }

            // 玩家自己的回合开始触发（含按回合衰减）。敌人的同类触发在敌人阶段，见 BeginEnemyTurn
            RunTriggers(PlayerBuffs, Data.BuffTrigger.TurnStart, PickRandomAliveEnemy());

            // 敌人招式补齐（护甲清零与回合开始触发在敌人阶段处理）
            foreach (EnemyInstance enemy in m_Enemies)
            {
                if (enemy.IsDead)
                {
                    continue;
                }

                if (enemy.CurrentIntent == null)
                {
                    enemy.RefillIntents(IntentsFor(enemy));
                }
            }

            ResolveAbsorbBacklash();
            GrantFreePlays();
            DrawCards(DrawPerTurn);
            RefreshPowerCards();
        }

        /// <summary>护甲/生命类 buff id（表里约定，改表时要同步）。</summary>
        private const int BuffAbsorb = 10;
        private const int BuffGreed = 27;
        private const int BuffPrice = 28;
        private const int BuffAbsorbBacklash = 29;
        private const int BuffStrengthDown = 30;
        private const int BuffFreeHand = 31;

        // 持剑贤者第二阶段的专用意图 id（数据表里固定用这两个）
        private const int SageSecondPhaseAttackId = 120;
        private const int SageSecondPhaseFlipId = 121;

        /// <summary>本回合已经打出过几张牌（贪婪的计数器，每回合清零）。</summary>
        private int m_PlaysThisTurn;

        /// <summary>场上是否还有活着的敌人带着某个 buff。</summary>
        public bool AnyAliveEnemyHasBuff(int buffId)
        {
            foreach (EnemyInstance enemy in m_Enemies)
            {
                if (enemy != null && !enemy.IsDead && enemy.Buffs.Has(buffId))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>场上活着的敌人身上「贪婪」的总层数 = 每回合的免费牌张数。</summary>
        public int GreedStacks
        {
            get
            {
                int total = 0;
                foreach (EnemyInstance enemy in m_Enemies)
                {
                    if (enemy == null || enemy.IsDead)
                    {
                        continue;
                    }

                    foreach (BuffInstance buff in enemy.Buffs.Buffs)
                    {
                        if (buff.Definition != null && buff.Definition.Id == BuffGreed)
                        {
                            total += buff.Stacks;
                        }
                    }
                }

                return total;
            }
        }

        /// <summary>
        /// 这一回合还有没有「免费打出」的光环：玩家身上挂着 31 号 buff（层数 = 剩余免费张数）。
        /// </summary>
        public bool FreeCardAvailable => PlayerBuffs.Has(BuffFreeHand);

        /// <summary>
        /// 实际要付的费用：卡面费用 + 玩家身上所有 cost 修饰（下限 0）。
        /// 「免费打出」buff 的 cost:-99 光环会把它压到 0，和 VM 显示走同一条路径。
        /// </summary>
        public int EffectiveCost(CardFace face)
        {
            // X 费牌：费用等于按来源算出来的 X（energy 来源就是当前全部能量）
            if (HasXCost(face))
            {
                int x = Math.Max(0, EvaluateXCost(face));
                return PlayerBuffs.Has(BuffFreeHand) ? 0 : x;
            }

            float raw = face.Cost + PlayerBuffs.Flat("cost");
            int cost = (int)System.Math.Round(raw);
            return cost < 0 ? 0 : cost;
        }

        /// <summary>
        /// 玩家回合开始：按场上活着的浮士德身上的「贪婪」层数，
        /// 给玩家挂一层「免费打出」buff（层数 = 免费张数，光环 = 手牌费用归零）。
        /// </summary>
        private void GrantFreePlays()
        {
            int allowance = GreedStacks;
            PlayerBuffs.Remove(BuffFreeHand);
            if (allowance <= 0)
            {
                return;
            }

            BuffDefinition freeHand = FindBuff(BuffFreeHand);
            if (freeHand != null)
            {
                PlayerBuffs.Add(freeHand, allowance, -1);
            }
        }

        /// <summary>打出一张手牌后消耗一层免费额度；归零时 buff 移除、光环随之销毁。</summary>
        private void ConsumeFreePlay()
        {
            BuffInstance buff = PlayerBuffs.Find(BuffFreeHand);
            if (buff == null)
            {
                return;
            }

            buff.Stacks -= 1;
            if (buff.Stacks <= 0)
            {
                PlayerBuffs.Remove(BuffFreeHand);
                return;
            }

            PlayerBuffs.Raise();
        }

        /// <summary>「代价」触发（吸血）：参数为回血的敌人与触发它的那张牌。表现层据此播特效。</summary>
        public event System.Action<EnemyInstance, CardInstance> LifestealTriggered;

        /// <summary>场上是否有活着的敌人带「代价」buff（吸血被动）。</summary>
        public bool HasPriceBuff => AnyAliveEnemyHasBuff(BuffPrice);

        /// <summary>「代价」：梅菲斯特回 3 点血，玩家吃 3 点伤害（先扣护甲）。</summary>
        private void ApplyPriceOnce(CardInstance card)
        {
            foreach (EnemyInstance enemy in m_Enemies)
            {
                if (enemy == null || enemy.IsDead)
                {
                    continue;
                }

                BuffInstance price = enemy.Buffs.Find(BuffPrice);
                if (price == null)
                {
                    continue;
                }

                // 「代价」的层数就是吸血数值：回多少、打多少都按层数来
                int amount = Math.Max(1, price.Stacks);

                HealEnemy(enemy, amount);

                int absorbed = Math.Min(PlayerArmor, amount);
                PlayerArmor -= absorbed;
                int toHp = amount - absorbed;
                if (toHp > 0)
                {
                    PlayerHp = Math.Max(0, PlayerHp - toHp);
                }

                LifestealTriggered?.Invoke(enemy, card);

                if (PlayerHp <= 0)
                {
                    FinishBattle(false);
                }

                return;
            }
        }

        /// <summary>
        /// 吸收反噬：把本回合吸收的伤害按 4:1 换算成下回合的力量损失。
        /// 在玩家回合开始时结算（此时敌人在上一回合攒的吸收量已经确定）。
        /// </summary>
        private void ResolveAbsorbBacklash()
        {
            BuffDefinition strengthDown = FindBuff(BuffStrengthDown);
            foreach (EnemyInstance enemy in m_Enemies)
            {
                if (enemy == null || enemy.IsDead)
                {
                    continue;
                }

                // 层数就是本回合吸收的总伤害（每次受击时累加）
                BuffInstance backlash = enemy.Buffs.Find(BuffAbsorbBacklash);
                int absorbed = backlash != null ? backlash.Stacks : enemy.AbsorbedThisTurn;

                if (backlash != null)
                {
                    enemy.Buffs.Remove(backlash);
                }

                enemy.AbsorbedThisTurn = 0;

                if (absorbed <= 0 || strengthDown == null)
                {
                    continue;
                }

                int loss = absorbed / 4;
                if (loss <= 0)
                {
                    continue;
                }

                enemy.Buffs.Add(strengthDown, loss, 1);
            }
        }

        /// <summary>结束玩家回合：手牌全部进弃牌堆（Q2），然后敌人行动。</summary>
        public void EndPlayerTurn()
        {
            BeginEndTurn();
            FinishEndTurn();
        }

        /// <summary>
        /// 结束回合第一段：锁输入 + 跑玩家的「回合结束」触发。
        /// 表现层可以在这之后播能力牌的触发动画，再调 <see cref="FinishEndTurn"/>。
        /// </summary>
        public void BeginEndTurn()
        {
            if (!IsPlayerTurn || IsBattleOver || IsResolving)
            {
                return;
            }

            IsPlayerTurn = false;
            TurnEnded?.Invoke();

            // 回合制 buff 先退场，再跑「回合结束」触发（触发里新挂的 buff 要留到下个回合）
            PlayerBuffs.TickTurnBuffs();
            // 玩家回合结束的被动要按「弃牌之前的手牌」结算（佯攻、损伤都数手牌里的状态牌）
            RunTriggers(PlayerBuffs, Data.BuffTrigger.TurnEnd, PickRandomAliveEnemy());

            // 双月这类「数手牌」的特性必须在弃牌前冻结：弃牌后手牌就没了，
            // 等到敌人回合再数只能数到保留牌，意图/实际伤害都会少算。
            FreezeMoonsTraits();
        }

        /// <summary>结束回合第二段：弃手牌 → 进敌人回合。</summary>
        public void FinishEndTurn()
        {
            if (IsPlayerTurn || IsBattleOver)
            {
                return;
            }

            // 「保留」的牌回合结束时不进弃牌堆，留在手上（关键词机制，见 keywords 列）。
            // 先按「完整手牌」算出保留名单，再统一弃牌：
            // 相邻保留（以逸待劳）依赖左右邻，边弃边算会看不到已经被弃掉的邻牌。
            var keep = new HashSet<CardInstance>();
            for (int i = 0; i < m_Hand.Count; i++)
            {
                CardInstance card = m_Hand[i];
                if (card == null)
                {
                    continue;
                }

                if (card.RetainedThisTurn || card.RetainUntilPlayed ||
                    card.HasKeyword(KeywordMechanics.Keep) ||
                    HasAdjacentHandKeyword(i, KeywordMechanics.AdjacentKeep))
                {
                    keep.Add(card);
                }
            }

            for (int i = m_Hand.Count - 1; i >= 0; i--)
            {
                CardInstance card = m_Hand[i];
                if (card == null || keep.Contains(card))
                {
                    continue;
                }

                HandRemoveAt(i);
                m_DiscardPile.Add(card);
                CardDiscarded?.Invoke(card);
            }

            // 一次性「保留」标记只对这一回合有效（关键词「保留」每回合都生效）
            foreach (CardInstance kept in m_Hand)
            {
                kept.RetainedThisTurn = false;
            }

            // 敌人阶段开始：敌人自己的「回合开始」触发（自愈、久睡翻面…）与按回合衰减
            BeginEnemyTurn();
        }

        /// <summary>
        /// 敌人阶段开始：只处理敌人自己的回合开始。
        /// 敌人护甲也在这里清零 —— 它在上个敌人回合获得的护甲要能挡住玩家这个回合。
        /// </summary>
        private void BeginEnemyTurn()
        {
            m_EnemyTurnTraitsLog.Clear();

            foreach (EnemyInstance enemy in m_Enemies)
            {
                if (enemy == null || enemy.IsDead)
                {
                    continue;
                }

                enemy.DealtDamageThisTurn = false;
                RunTriggers(enemy.Buffs, Data.BuffTrigger.TurnStart, null, enemy);

                // 「行动开始」类特性必须在敌人出手之前结算：
                // 双月的手牌特性已在弃牌前冻结，这里处理悲鸣 / 连本带利等。
                ApplyEnemyTurnStartTraits(enemy, m_EnemyTurnTraitsLog);

                if (!enemy.Buffs.BlocksRule("armor_clear"))
                {
                    enemy.Armor = 0;
                }
            }
        }

        /// <summary>所有存活敌人依次攻击玩家，护甲逐个抵扣。</summary>
        /// <summary>敌人这段攻击每段的基础伤害（已含自身攻击加成）。</summary>
        public int EnemyAttackPerHit(EnemyInstance enemy)
        {
            if (enemy == null || enemy.CurrentIntent == null)
            {
                return 0;
            }

            return ApplyBuffModifiers(enemy.CurrentIntent.Value + enemy.AttackBonus,
                "damage_dealt", enemy.Buffs);
        }

        /// <summary>本回合这段攻击总共打几段（含嗜血类累积的额外段数，调用即清零）。</summary>
        public int ConsumeEnemyHitCount(EnemyInstance enemy)
        {
            if (enemy == null || enemy.CurrentIntent == null)
            {
                return 0;
            }

            return Math.Max(1, enemy.CurrentIntent.Hits) + enemy.ConsumeBonusHits();
        }

        /// <summary>
        /// 敌人的一段攻击命中玩家：护甲先吸收，剩下的扣生命。
        /// 返回实际掉的生命值（护甲全挡住时是 0）。
        /// 表现层逐段调用这个，才能做到「每次伤害后立刻刷新血条」。
        /// </summary>
        public int ApplyEnemyAttackHit(EnemyInstance enemy, int damage)
        {
            if (damage <= 0 || IsBattleOver)
            {
                return 0;
            }

            int raw = ApplyBuffModifiers(damage, "damage_taken", PlayerBuffs, true);
            int absorbed = Math.Min(PlayerArmor, raw);
            PlayerArmor -= absorbed;
            int toHp = raw - absorbed;
            PlayerHp = Math.Max(0, PlayerHp - toHp);

            if (toHp > 0)
            {
                RunTriggers(enemy.Buffs, Data.BuffTrigger.DealtUnblocked, null, enemy);
            }

            // 玩家侧的「受到伤害」触发（荆棘反伤等）：把**攻击者**当作伤害来源传进去，
            // 效果里的 reflect 会据此打到这只敌人身上。
            if (PlayerHp > 0)
            {
                RunTriggers(PlayerBuffs, Data.BuffTrigger.Damaged, enemy);
            }

            if (PlayerHp <= 0)
            {
                FinishBattle(false);
            }

            return toHp;
        }

        /// <summary>
        /// 正在结算敌人行动（含敌人施加给玩家的 debuff）。
        /// 这个阶段挂上的 buff 会豁免本回合结束的那次掉层，
        /// 否则「施加 2 层虚弱」在回合末立刻掉成 1 层。
        /// </summary>
        public static bool EnemyActionPhase { get; private set; }

        public List<string> ResolveEnemyTurn(bool skipAttackDamage = false)
        {
            var log = new List<string>();
            if (IsBattleOver)
            {
                return log;
            }

            EnemyActionPhase = true;
            // 用快照遍历：本回合中途召唤出来的敌人不参与这次行动，等下个敌人回合再动
            foreach (EnemyInstance enemy in new List<EnemyInstance>(m_Enemies))
            {
                if (enemy.IsDead)
                {
                    continue;
                }

                enemy.DealtDamageThisTurn = false;

                if (enemy.Stunned)
                {
                    enemy.Stunned = false;
                    log.Add($"{enemy.Form.DisplayName} 被晕眩，本回合不行动");
                    continue;
                }

                Data.EnemyIntentDefinition intent = enemy.CurrentIntent;
                if (intent == null)
                {
                    continue;
                }

                bool skipIntentPop = false;

                switch (intent.Intent)
                {
                    case Data.EnemyIntentType.Attack:
                    {
                        int perHit = ApplyBuffModifiers(intent.Value + enemy.AttackBonus,
                            "damage_dealt", enemy.Buffs);
                        int hpBefore = PlayerHp;
                        bool unblocked = false;

                        if (!skipAttackDamage)
                        {
                            // 嗜血类 buff 累积的额外段数，打完即清零
                            int hits = intent.Hits + enemy.ConsumeBonusHits();
                            for (int hit = 0; hit < hits; hit++)
                            {
                                int raw = ApplyBuffModifiers(perHit, "damage_taken", PlayerBuffs, true);
                                int absorbed = Math.Min(PlayerArmor, raw);
                                PlayerArmor -= absorbed;
                                int toHp = raw - absorbed;
                                PlayerHp = Math.Max(0, PlayerHp - toHp);
                                if (toHp > 0)
                                {
                                    unblocked = true;
                                }

                                log.Add($"{enemy.Form.DisplayName} 造成 {raw} 点伤害（护甲吸收 {absorbed}，生命 -{toHp}）");

                                if (PlayerHp <= 0)
                                {
                                    FinishBattle(false);
                                    return log;
                                }
                            }

                            enemy.DealtDamageThisTurn = PlayerHp < hpBefore;
                        }
                        else
                        {
                            // 伤害已经由表现层逐段结算（为了血条实时刷新），这里只补附带 buff
                            enemy.DealtDamageThisTurn = true;
                        }

                        // 攻击附带 buff（如浮士德「贪婪一击」：造成伤害并 +1 贪婪）
                        if (intent.BuffId != 0)
                        {
                            BuffDefinition attached = FindBuff(intent.BuffId);
                            if (attached != null)
                            {
                                if (intent.BuffTarget == BuffTarget.AllAllies)
                                {
                                    foreach (EnemyInstance ally in m_Enemies)
                                    {
                                        if (ally != null && !ally.IsDead)
                                        {
                                            ally.Buffs.Add(attached, intent.BuffStacks, intent.Turns);
                                        }
                                    }
                                }
                                else if (intent.BuffTarget == BuffTarget.Self)
                                {
                                    enemy.Buffs.Add(attached, intent.BuffStacks, intent.Turns);
                                }
                                else
                                {
                                    PlayerBuffs.Add(attached, intent.BuffStacks, intent.Turns);
                                }

                                log.Add($"{enemy.Form.DisplayName} 附带 {attached.DisplayName} x{intent.BuffStacks}");
                            }
                        }

                        // 「造成未格挡的伤害后」类特性（疯狂 / 嗜血）
                        if (unblocked)
                        {
                            RunTriggers(enemy.Buffs, Data.BuffTrigger.DealtUnblocked, null, enemy);
                        }

                        break;
                    }

                    case Data.EnemyIntentType.Stun:
                        enemy.Stunned = true;
                        log.Add($"{enemy.Form.DisplayName} 准备晕眩");
                        break;

                    case Data.EnemyIntentType.FlipSelf:
                        // 翻面后刚换了整套意图队列，当前队首已经是新面的第一招，
                        // 不能再 Pop，否则会把新面的第一招吞掉。
                        skipIntentPop = FlipEnemy(enemy);
                        log.Add($"{enemy.Form.DisplayName} 翻面");
                        break;

                    case Data.EnemyIntentType.Defend:
                    {
                        int gain = intent.Value + (int)enemy.Buffs.Flat("armor_gain");
                        gain = Math.Max(0, gain);
                        enemy.Armor += gain;
                        log.Add($"{enemy.Form.DisplayName} 获得 {gain} 点护甲");
                        break;
                    }

                    case Data.EnemyIntentType.ApplyBuff:
                    {
                        BuffDefinition buff = FindBuff(intent.BuffId);
                        if (buff == null)
                        {
                            log.Add($"{enemy.Form.DisplayName} 施加了未知 buff {intent.BuffId}");
                            break;
                        }

                        if (intent.BuffTarget == BuffTarget.AllAllies)
                        {
                            // 层数以 buffStacks 列为准（留空 = 1 层）；value 列在 buff 类意图里不参与层数
                            int stacks = intent.BuffStacks;
                            foreach (EnemyInstance ally in m_Enemies)
                            {
                                if (ally == null || ally.IsDead)
                                {
                                    continue;
                                }

                                ally.Buffs.Add(buff, stacks, intent.Turns);
                            }

                            log.Add($"{enemy.Form.DisplayName} 为全体友方施加 {buff.DisplayName} x{stacks}");
                            break;
                        }

                        bool onSelf = intent.BuffTarget == BuffTarget.Self;
                        BuffContainer target = onSelf ? enemy.Buffs : PlayerBuffs;
                        target.Add(buff, intent.BuffStacks, intent.Turns);
                        log.Add($"{enemy.Form.DisplayName} {(onSelf ? "获得" : "施加")} {buff.DisplayName} x{intent.BuffStacks}");
                        break;
                    }

                    case Data.EnemyIntentType.Heal:
                    {
                        int amount = Math.Max(1, intent.Value);
                        if (intent.BuffTarget == BuffTarget.AllAllies)
                        {
                            foreach (EnemyInstance ally in m_Enemies)
                            {
                                if (ally == null || ally.IsDead)
                                {
                                    continue;
                                }

                                HealEnemy(ally, amount);
                            }

                            log.Add($"{enemy.Form.DisplayName} 为全体友方恢复 {amount} 点生命");
                            break;
                        }

                        HealEnemy(enemy, amount);
                        log.Add($"{enemy.Form.DisplayName} 恢复 {amount} 点生命");
                        break;
                    }

                    case Data.EnemyIntentType.BuffAllies:
                    {
                        BuffDefinition buff = FindBuff(intent.BuffId);
                        if (buff == null)
                        {
                            log.Add($"{enemy.Form.DisplayName} 施加了未知 buff {intent.BuffId}");
                            break;
                        }

                        int stacks = intent.BuffStacks;
                        foreach (EnemyInstance ally in m_Enemies)
                        {
                            if (ally == null || ally.IsDead)
                            {
                                continue;
                            }

                            ally.Buffs.Add(buff, stacks, intent.Turns);
                        }

                        log.Add($"{enemy.Form.DisplayName} 强化全体友方：{buff.DisplayName} x{stacks}");
                        break;
                    }

                    case Data.EnemyIntentType.Buff:
                    {
                        BuffDefinition strength = FindBuffByName("Strength");
                        if (strength != null)
                        {
                            enemy.Buffs.Add(strength, Math.Max(1, intent.Value), -1);
                        }

                        log.Add($"{enemy.Form.DisplayName} 攻击 +{intent.Value}");
                        break;
                    }

                    case Data.EnemyIntentType.Debuff:
                    {
                        BuffDefinition vuln = FindBuffByName("Vulnerable");
                        if (vuln != null)
                        {
                            PlayerBuffs.Add(vuln, Math.Max(1, intent.Value), -1);
                        }

                        log.Add($"{enemy.Form.DisplayName} 使你易伤 +{intent.Value}");
                        break;
                    }

                    case Data.EnemyIntentType.Special:
                        // 特殊意图里如果翻了面，队列已经被 RefillIntents 换成新面的，
                        // 这一手就不能再 Pop（否则会把新面刚排好的第一招吃掉）。
                        skipIntentPop = ExecuteSpecialIntent(enemy, intent.Value, log);
                        break;

                    case Data.EnemyIntentType.Summon:
                        SummonEnemies(intent.SummonCandidates, intent.SummonCount,
                            intent.SummonDistinct, log, enemy.Definition.Id);
                        break;
                }

                // 附加效果串：一条意图做多件事（原设计里的「造成10伤+7甲+翻面」这类）
                if (!string.IsNullOrWhiteSpace(intent.Effects))
                {
                    var remaining = new List<string>();
                    bool wantFlip = false;
                    foreach (string token in intent.Effects.Split(';'))
                    {
                        string entry = token.Trim();
                        if (entry.Length == 0)
                        {
                            continue;
                        }

                        if (string.Equals(entry, "flip_self", StringComparison.OrdinalIgnoreCase))
                        {
                            // 卡牌效果里的 flip_self 翻的是卡；敌人意图要翻敌人自己
                            wantFlip = true;
                            continue;
                        }

                        remaining.Add(entry);
                    }

                    if (remaining.Count > 0)
                    {
                        var context = new CardEffectContext
                        {
                            State = this,
                            Card = null,
                            Target = null,
                            SelfEnemy = enemy,
                            Face = new CardFace("意图", 0, CardType.Skill, 0, 0,
                                string.Empty, string.Join(";", remaining), null, null),
                        };
                        CardEffects.ExecuteAll(context);
                    }

                    if (wantFlip && !enemy.IsDead)
                    {
                        FlipEnemy(enemy);
                        skipIntentPop = true;   // 翻面换了新队列，别再 Pop 新面的第一招
                    }

                    log.Add($"{enemy.Form.DisplayName} 附加效果：{intent.Effects}");
                }

                // 招式用掉，轮到队列里的下一个；翻面动作已经换了新队列，跳过这次 Pop
                if (!skipIntentPop)
                {
                    enemy.PopIntent();
                }

                if (enemy.CurrentIntent == null)
                {
                    enemy.RefillIntents(IntentsFor(enemy));
                }
            }

            // 敌人行动结束：之后挂的 buff 不再豁免回合末掉层
            EnemyActionPhase = false;

            // 敌人回合结束：空挥类特性 + 敌人自己的「回合结束」触发（含按回合衰减）
            foreach (EnemyInstance enemy in m_Enemies)
            {
                if (enemy == null || enemy.IsDead)
                {
                    continue;
                }

                if (!enemy.DealtDamageThisTurn)
                {
                    RunTriggers(enemy.Buffs, Data.BuffTrigger.NoDamageDealt, null, enemy);
                }

                // 先结算回合制 buff 的退场，再跑回合结束触发：
                // 回合结束才挂上的「临时力量流失」要活过下个敌人回合，不能被当场扣掉
                enemy.Buffs.TickTurnBuffs();
                RunTriggers(enemy.Buffs, Data.BuffTrigger.TurnEnd, PickRandomAliveEnemy(), enemy);
            }

            // 一整个回合（玩家行动 + 敌人行动）到此结束：层数 = 持续回合的 buff 统一掉一层。
            // 放在敌人行动之后，敌我双方的虚弱/易伤都能完整覆盖这一回合。
            PlayerBuffs.DecayByTrigger(Data.BuffTrigger.RoundEnd);
            foreach (EnemyInstance enemy in m_Enemies)
            {
                if (enemy != null && !enemy.IsDead)
                {
                    enemy.Buffs.DecayByTrigger(Data.BuffTrigger.RoundEnd);
                }
            }

            if (AllEnemiesDead())
            {
                FinishBattle(true);
            }

            return log;
        }

        /// <summary>
        /// 夏洛克的「放贷」：玩家每花费 1 点费用，给存活的夏洛克挂一层，上限 12。
        /// 满 12 层后他会在下一次行动时转入特殊意图（由 ApplyEnemyTurnStartTraits 处理）。
        /// </summary>
        private void AccumulateLoan()
        {
            Data.BuffDefinition loan = FindBuffByName("Loan");
            if (loan == null)
            {
                return;
            }

            foreach (EnemyInstance enemy in m_Enemies)
            {
                if (enemy == null || enemy.IsDead || enemy.Definition.Id != 19)
                {
                    continue;
                }

                BuffInstance current = enemy.Buffs.Find(loan.Id);
                int stacks = current == null ? 0 : current.Stacks;
                if (stacks >= 12)
                {
                    continue;
                }

                enemy.Buffs.Add(loan, 1, -1);
            }
        }

        /// <summary>
        /// 敌人回合开始时的形态特性（表里表达不了、按敌人 id 分派）。
        /// 双月的手牌计数、奥莉安娜的悲鸣都挂在这里。
        /// </summary>
        /// <summary>
        /// 双月：把「当前手牌的正/反面张数」冻结成力量/敏捷 buff。
        /// 必须在 <see cref="FinishEndTurn"/> 弃牌之前调用；之后预览与实际伤害都只认这份 buff。
        /// </summary>
        private void FreezeMoonsTraits()
        {
            foreach (EnemyInstance enemy in m_Enemies)
            {
                if (enemy == null || enemy.IsDead || enemy.Definition.Id != 18 ||
                    m_MoonsFrozen.Contains(enemy))
                {
                    continue;
                }

                int faceUp = CountHandSide(CardFaceSide.Front);
                int faceDown = CountHandSide(CardFaceSide.Back);

                if (faceUp > 0)
                {
                    Data.BuffDefinition dex = FindBuffByName("Dexterity");
                    if (dex != null)
                    {
                        enemy.Buffs.Add(dex, faceUp, -1);
                    }
                }

                if (faceDown > 0)
                {
                    Data.BuffDefinition strength = FindBuffByName("Strength");
                    if (strength != null)
                    {
                        enemy.Buffs.Add(strength, faceDown, -1);
                    }
                }

                m_MoonsFrozen.Add(enemy);
            }
        }

        /// <summary>手牌里某一面朝上的张数（双月特性用）。</summary>
        private int CountHandSide(CardFaceSide side)
        {
            int count = 0;
            foreach (CardInstance card in m_Hand)
            {
                if (card != null && card.Side == side)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>冻结前，双月本回合还会从「背面手牌」得到多少力量；冻结后返回 0，避免重复计算。</summary>
        private int PendingMoonsStrength(EnemyInstance enemy)
        {
            if (enemy == null || enemy.Definition.Id != 18 || m_MoonsFrozen.Contains(enemy))
            {
                return 0;
            }

            return CountHandSide(CardFaceSide.Back);
        }

        /// <summary>冻结前，双月本回合还会从「正面手牌」得到多少敏捷（护甲）。</summary>
        private int PendingMoonsDexterity(EnemyInstance enemy)
        {
            if (enemy == null || enemy.Definition.Id != 18 || m_MoonsFrozen.Contains(enemy))
            {
                return 0;
            }

            return CountHandSide(CardFaceSide.Front);
        }

        private void ApplyEnemyTurnStartTraits(EnemyInstance enemy, List<string> log)
        {
            if (enemy == null || enemy.IsDead)
            {
                return;
            }

            switch (enemy.Definition.Id)
            {
                // 双月的手牌特性在 FreezeMoonsTraits 里、弃牌前处理

                // 奥莉安娜：悲鸣（行动开始受 6 点伤害并 +1 悲怆）
                case 16:                {
                    Data.BuffDefinition grief = FindBuffByName("Grief");
                    LoseEnemyHp(enemy, 6);
                    if (grief != null)
                    {
                        enemy.Buffs.Add(grief, 1, -1);
                    }

                    log.Add($"{enemy.Form.DisplayName} 悲鸣：失去 6 点生命，悲怆 +1");
                    break;
                }

                // 夏洛克：放贷满 12 层 → 连本带利，收走全部放贷并换 2 点力量
                case 19:
                {
                    Data.BuffDefinition loan = FindBuffByName("Loan");
                    Data.BuffDefinition strength19 = FindBuffByName("Strength");
                    if (loan == null || strength19 == null)
                    {
                        break;
                    }

                    BuffInstance inst = enemy.Buffs.Find(loan.Id);
                    if (inst == null || inst.Stacks < 12)
                    {
                        break;
                    }

                    enemy.Buffs.Remove(loan.Id);
                    enemy.Buffs.Add(strength19, 2, -1);
                    log.Add($"{enemy.Form.DisplayName} 连本带利：收走 12 层放贷，获得 2 点力量");
                    break;
                }
            }
        }

        /// <summary>
        /// 召唤：从候选里抽敌人上场。召唤物当回合不行动（意图队列下一轮才走），
        /// 场上最多 <see cref="MaxEnemiesOnField"/> 个，满了就挤掉多余的。
        /// <paramref name="distinct"/> = true 时一次召唤多只彼此不重复（候选不够就少召）。
        /// </summary>
        public void SummonEnemies(IReadOnlyList<int> candidateIds, int count, bool distinct,
            List<string> log, int summonedBy = 0)
        {
            if (candidateIds == null || candidateIds.Count == 0)
            {
                log?.Add("召唤失败：这条意图没有配置候选敌人");
                return;
            }

            var pool = new List<int>(candidateIds);
            if (distinct)
            {
                // 不重复：把候选洗一遍，按顺序取；取完就停
                for (int i = pool.Count - 1; i > 0; i--)
                {
                    int j = UnityEngine.Random.Range(0, i + 1);
                    int swap = pool[i];
                    pool[i] = pool[j];
                    pool[j] = swap;
                }

                if (count > pool.Count)
                {
                    log?.Add($"候选只有 {pool.Count} 个，最多各召唤一只");
                    count = pool.Count;
                }
            }

            int added = 0;
            for (int i = 0; i < count; i++)
            {
                if (m_Enemies.Count >= MaxEnemiesOnField)
                {
                    log?.Add($"场上最多 {MaxEnemiesOnField} 个敌人，剩下的召唤被挤掉");
                    break;
                }

                int definitionId = distinct
                    ? pool[i]
                    : pool[UnityEngine.Random.Range(0, pool.Count)];
                EnemyDefinition definition = FindEnemyDefinition(definitionId);
                if (definition == null)
                {
                    log?.Add($"召唤失败：Enemies 表里找不到 id {definitionId}");
                    continue;
                }

                SpawnEnemy(definition, log, summonedBy);
                added++;
            }

            if (added > 0)
            {
                RaiseChanged();
            }
        }

        private void SpawnEnemy(EnemyDefinition definition, List<string> log, int summonedBy = 0)
        {
            var instance = new EnemyInstance(definition);
            instance.SummonedBy = summonedBy;
            instance.Armor = definition.FrontArmor;
            ApplyFormBuffs(instance);
            instance.RefillIntents(IntentsFor(instance));
            m_Enemies.Add(instance);

            instance.HpChanged += _ => RaiseChanged();
            instance.ArmorChanged += _ => RaiseChanged();
            instance.IntentChanged += _ => RaiseChanged();
            instance.Buffs.Changed += _ => RaiseChanged();

            EnemySummoned?.Invoke(instance);
            log?.Add($"{instance.Form.DisplayName} 被召唤上场");
        }

        private EnemyDefinition FindEnemyDefinition(int id)
        {
            BattleContent content = UnityEngine.Resources.Load<BattleContent>("BattleContent");
            if (content == null || content.Enemies == null)
            {
                return null;
            }

            foreach (EnemyDefinition candidate in content.Enemies)
            {
                if (candidate != null && candidate.Id == id)
                {
                    return candidate;
                }
            }

            return null;
        }

        /// <summary>
        /// 特殊意图分派：按「敌人 id + 步骤号」执行表里表达不了的招式。
        /// 只在意图执行器里被调用，所有副作用都走和普通意图相同的状态接口。
        /// </summary>
        /// <summary>
        /// 意图在界面上的最终呈现。
        /// 有些「特殊意图」的结果要看场上局面才能定，光看表里的类型显示不出来。
        /// </summary>
        public readonly struct IntentDisplay
        {
            public IntentDisplay(EnemyIntentType type, int value, string text)
            {
                Type = type;
                Value = value;
                Text = text;
            }

            public EnemyIntentType Type { get; }
            public int Value { get; }

            /// <summary>气泡里显示的字（"+6" / "逃跑"）。</summary>
            public string Text { get; }
        }

        /// <summary>反派「有同伴回血」的回复量。</summary>
        public const int VillainHealAmount = 6;

        /// <summary>
        /// 解析特殊意图的实际表现。返回 false 表示按原始意图类型显示。
        /// 目前只有嫌恶的反派：场上有其他存活敌人 → 回血；孤立无援 → 逃跑。
        /// </summary>
        public bool TryResolveIntentDisplay(EnemyInstance enemy, out IntentDisplay display)
        {
            display = default;
            if (enemy == null || enemy.Definition == null || enemy.CurrentIntent == null)
            {
                return false;
            }

            if (enemy.Definition.Id != 15 ||
                enemy.CurrentIntent.Intent != EnemyIntentType.Special)
            {
                return false;
            }

            bool hasAlly = false;
            foreach (EnemyInstance other in m_Enemies)
            {
                if (other != null && !ReferenceEquals(other, enemy) && !other.IsDead)
                {
                    hasAlly = true;
                    break;
                }
            }

            display = hasAlly
                ? new IntentDisplay(EnemyIntentType.Heal, VillainHealAmount, "+" + VillainHealAmount)
                : new IntentDisplay(EnemyIntentType.Flee, 0, "逃跑");
            return true;
        }

        /// <summary>
        /// 执行一条特殊意图。
        /// 返回**是否翻过面**：翻面会换掉整个意图队列，调用方据此跳过本手的 PopIntent，
        /// 否则新面刚排好的第一招会被吃掉（傀儡 / 面具捕诱者 / 夏洛克都有翻面分支）。
        /// </summary>
        private bool ExecuteSpecialIntent(EnemyInstance enemy, int step, List<string> log)
        {
            bool flipped = false;
            string who = enemy.Form.DisplayName;
            switch (enemy.Definition.Id)
            {
                // 剧团之手：① 回满傀儡（翻回正面按 Own 模式满血）② 给玩家 2 层虚弱并翻面
                case 11:
                    if (step == 1)
                    {
                        if (enemy.Side == Data.CardFaceSide.Back)
                        {
                            flipped |= FlipEnemy(enemy);
                        }

                        HealEnemy(enemy, enemy.Form.MaxHp);
                        log.Add($"{who} 把傀儡的生命回满");
                    }
                    else
                    {
                        Data.BuffDefinition vuln = FindBuffByName("Vulnerable");
                        if (vuln != null)
                        {
                            PlayerBuffs.Add(vuln, 2, -1);
                        }

                        flipped |= FlipEnemy(enemy);
                        log.Add($"{who} 对你施加 2 层虚弱并翻面");
                    }

                    break;

                // 面具捕诱者本体：① 护甲=上次受伤并翻面 ② 造成等同于当前护甲的伤害
                case 12:
                    if (step == 2)
                    {
                        int armor12 = enemy.Armor;
                        int absorbed12 = Math.Min(PlayerArmor, armor12);
                        PlayerArmor -= absorbed12;
                        int toHp12 = armor12 - absorbed12;
                        PlayerHp = Math.Max(0, PlayerHp - toHp12);
                        log.Add($"{who} 照单奉还：造成 {armor12} 点伤害（护甲吸收 {absorbed12}）");
                        if (PlayerHp <= 0)
                        {
                            FinishBattle(false);
                        }

                        break;
                    }

                    {
                        int armor = Math.Max(1, enemy.LastDamageTaken);
                        enemy.Armor += armor;
                        log.Add($"{who} 获得 {armor} 点护甲（等同于上次受到的伤害）");
                        flipped |= FlipEnemy(enemy);
                    }

                    break;

                // 反派：场上有别人就回血，孤立无援就逃跑
                case 15:
                {
                    bool hasAlly = false;
                    foreach (EnemyInstance ally in m_Enemies)
                    {
                        if (ally != null && !ReferenceEquals(ally, enemy) && !ally.IsDead)
                        {
                            hasAlly = true;
                            break;
                        }
                    }

                    if (hasAlly)
                    {
                        HealEnemy(enemy, VillainHealAmount);
                        log.Add($"{who} 回复 {VillainHealAmount} 点生命");
                    }
                    else
                    {
                        FleeEnemy(enemy, log);
                    }

                    break;
                }

                // 奥莉安娜：① 消耗 2 层悲怆换 2 层力量 ③ 弃掉玩家第一张手牌
                case 16:
                    if (step == 3)
                    {
                        if (Hand.Count > 0)
                        {
                            CardInstance first = Hand[0];
                            string cardName = first.Face.DisplayName;
                            DiscardCard(first);
                            log.Add($"{who} 弃掉了你的「{cardName}」");
                        }
                        else
                        {
                            log.Add($"{who} 想弃掉你的手牌，但你手上没有牌");
                        }

                        break;
                    }

                {
                    Data.BuffDefinition grief = FindBuffByName("Grief");
                    Data.BuffDefinition strength = FindBuffByName("Strength");
                    bool spent = false;
                    if (grief != null && strength != null)
                    {
                        int stacks = GriefStacks(enemy);
                        if (stacks >= 2)
                        {
                            enemy.Buffs.Remove(grief.Id);
                            enemy.Buffs.Add(grief, stacks - 2, -1);
                            enemy.Buffs.Add(strength, 2, -1);
                            spent = true;
                        }
                    }

                    log.Add(spent
                        ? $"{who} 消耗 2 层悲怆，获得 2 层力量"
                        : $"{who} 悲怆不足 2 层，改为恢复 5 点生命");
                    if (!spent)
                    {
                        HealEnemy(enemy, 5);
                    }

                    break;
                }

                // 苦思的编辑：爪牙少于 3 个就召唤两个概念，否则献祭所有爪牙换灵感
                case 17:
                {
                    var minions = new List<EnemyInstance>();
                    foreach (EnemyInstance ally in m_Enemies)
                    {
                        if (ally != null && ally.SummonedBy == 17 && !ally.IsDead)
                        {
                            minions.Add(ally);
                        }
                    }

                    if (minions.Count >= 3)
                    {
                        int gained = 0;
                        foreach (EnemyInstance minion in minions)
                        {
                            minion.Kill();
                            HandleEnemyDeath(minion);
                            gained++;
                        }

                        Data.BuffDefinition inspiration = FindBuffByName("Inspiration");
                        if (inspiration != null)
                        {
                            enemy.Buffs.Add(inspiration, gained, -1);
                        }

                        log.Add($"{who} 献祭 {gained} 个爪牙，获得 {gained} 层灵感");
                    }
                    else
                    {
                        var candidates = new List<int> { 13, 14, 15 };
                        SummonEnemies(candidates, 2, true, log, 17);
                    }

                    break;
                }

                // 麦克白：往玩家抽牌堆顶塞一张「破碎的预言」
                case 22:
                    if (step == 3)
                    {
                        Data.CardDefinition prophecy = FindCardByName("破碎的预言");
                        if (prophecy == null)
                        {
                            log.Add("找不到卡「破碎的预言」，预言未生成");
                        }
                        else
                        {
                            DebugAddToDrawPile(prophecy);
                            log.Add($"{who} 把「破碎的预言」塞进了你的抽牌堆");
                        }
                    }

                    break;

                // 夏洛克：① 1x6 伤害并翻面 ② 获得 2 点力量并翻面
                case 19:
                    if (step == 1)
                    {
                        int perHit = ApplyBuffModifiers(1, "damage_dealt", enemy.Buffs);
                        for (int i = 0; i < 6; i++)
                        {
                            int raw = ApplyBuffModifiers(perHit, "damage_taken", PlayerBuffs, true);
                            int absorbed = Math.Min(PlayerArmor, raw);
                            PlayerArmor -= absorbed;
                            PlayerHp = Math.Max(0, PlayerHp - (raw - absorbed));
                            if (PlayerHp <= 0)
                            {
                                FinishBattle(false);
                                return flipped;
                            }
                        }

                        log.Add($"{who} 造成 6 次 1 点伤害");
                        flipped |= FlipEnemy(enemy);
                    }
                    else
                    {
                        Data.BuffDefinition strength = FindBuffByName("Strength");
                        if (strength != null)
                        {
                            enemy.Buffs.Add(strength, 2, -1);
                        }

                        log.Add($"{who} 获得 2 点力量并翻面");
                        flipped |= FlipEnemy(enemy);
                    }

                    break;

                default:
                    log.Add($"{who} 的特殊意图 {step} 尚未实现，跳过");
                    break;
            }

            return flipped;
        }

        /// <summary>把敌人的意图队列换成指定的特殊意图（按 enemy id + 步骤号查表）。</summary>
        private void SwitchToSpecial(EnemyInstance enemy, int step)
        {
            if (enemy == null || m_IntentPool == null)
            {
                return;
            }

            // 先找当前面的，找不到就跨面找（面具捕诱者的「照单奉还」写在背面列，
            // 但正面挨打时就要切过去，执行时再翻面）
            Data.EnemyIntentDefinition match = FindSpecialIntent(enemy, step, true) ??
                                               FindSpecialIntent(enemy, step, false);
            if (match == null)
            {
                return;
            }

            enemy.RefillIntents(new[] { match });
            RaiseChanged();
        }

        private Data.EnemyIntentDefinition FindSpecialIntent(EnemyInstance enemy, int step, bool sameSide)
        {
            foreach (Data.EnemyIntentDefinition intent in m_IntentPool)
            {
                if (intent == null || intent.EnemyId != enemy.Definition.Id)
                {
                    continue;
                }

                if (sameSide && intent.Form != enemy.Side)
                {
                    continue;
                }

                if (intent.Intent == Data.EnemyIntentType.Special && intent.Value == step)
                {
                    return intent;
                }
            }

            return null;
        }

        /// <summary>敌人逃离战斗：从场上移除，敌人卡跟着消失。</summary>
        private void FleeEnemy(EnemyInstance enemy, List<string> log)
        {
            if (enemy == null || enemy.IsDead)
            {
                return;
            }

            log?.Add($"{enemy.Form.DisplayName} 逃离了战斗");
            m_Enemies.Remove(enemy);
            EnemyFled?.Invoke(enemy);
            RaiseChanged();

            // AllEnemiesDead 在「场上一个敌人都没有」时返回 false（开局空场保护），
            // 所以逃跑要把最后一只带走的情况单独判成胜利
            if (m_Enemies.Count == 0)
            {
                IsVictory = true;
                ResetOnBattleEnd();
                BattleEnded?.Invoke(true);
                return;
            }

            CheckBattleEnd();
        }

        private Data.CardDefinition FindCardByName(string name)
        {
            BattleContent content = UnityEngine.Resources.Load<BattleContent>("BattleContent");
            if (content == null || content.Cards == null)
            {
                return null;
            }

            foreach (Data.CardDefinition card in content.Cards)
            {
                if (card != null &&
                    (card.Front.DisplayName == name || card.Back.DisplayName == name))
                {
                    return card;
                }
            }

            return null;
        }

        /// <summary>读「悲怆」当前层数。</summary>
        private int GriefStacks(EnemyInstance enemy)
        {
            Data.BuffDefinition grief = FindBuffByName("Grief");
            if (grief == null)
            {
                return 0;
            }

            BuffInstance instance = enemy.Buffs.Find(grief.Id);
            return instance == null ? 0 : instance.Stacks;
        }

        /// <summary>
        /// 敌人受到一次伤害之后：跑「受击」触发，并检查护甲是否被打空。
        /// 反应型特性（累计受击 N 次翻面、护甲归零翻面）都挂在这里。
        /// </summary>
        /// <summary>
        /// 敌人挨打的统一善后。
        /// <paramref name="armorWas"/> 必须是**扣护甲之前**的状态：<see cref="EnemyInstance.TakeDamage"/>
        /// 会先把护甲吃掉，之后再读 <c>enemy.Armor</c> 永远是 0，破甲触发就再也进不去了。
        /// </summary>
        private void OnEnemyDamaged(EnemyInstance enemy, bool armorWas)
        {
            if (enemy == null)
            {
                return;
            }

            // 剧团之脸（12）：面具被打中立刻翻面，由本体接管（本体 52 血即「回满」）
            if (enemy.Definition.Id == 12 && enemy.Side == Data.CardFaceSide.Front && !enemy.IsDead)
            {
                FlipEnemy(enemy);
            }
            // 持剑贤者：正面第一次掉到半血以下时翻面
            if (enemy.Definition.Id == 4 && enemy.Side == Data.CardFaceSide.Front &&
                !enemy.IsDead && !enemy.SageHalfFlipped &&
                enemy.Hp > 0 && enemy.Hp * 2 <= enemy.Form.MaxHp)
            {
                enemy.SageHalfFlipped = true;
                FlipEnemy(enemy);
            }

            RunTriggers(enemy.Buffs, Data.BuffTrigger.Damaged, null, enemy);

            if (armorWas && enemy.Armor <= 0)
            {
                RunTriggers(enemy.Buffs, Data.BuffTrigger.ArmorBroken, null, enemy);
            }
        }

        /// <summary>
        /// 敌人翻面后的统一处理。
        /// 只有**双生**（twin）敌人才正反共享普通 buff；非双生换面会清空旧面的 buff。
        /// 卡面能力（isAbility=1）无论双生与否都属于当前面，随面切换。
        /// </summary>
        private void OnEnemyFlipped(EnemyInstance enemy)
        {
            if (enemy == null)
            {
                return;
            }

            if (enemy.Definition.Twin)
            {
                // 双生：普通 buff 共享，只摘掉旧面的卡面能力
                enemy.Buffs.RemoveAbility();
            }
            else
            {
                // 非双生：两面各有一个 buff 区。把旧面的普通 buff 收进暂存区，
                // 再把新面的暂存区放回来 —— 视觉上只是「换了一栏」，不是清除。
                CardFaceSide newSide = enemy.Side;
                CardFaceSide oldSide = newSide == CardFaceSide.Front
                    ? CardFaceSide.Back
                    : CardFaceSide.Front;

                enemy.StashBuffs(oldSide);
                enemy.RestoreBuffs(newSide);
                enemy.Buffs.RemoveAbility();
            }

            ApplyFormBuffs(enemy);

            // 持剑贤者：翻回正面即进入第二阶段
            if (enemy.Definition.Id == 4 && enemy.Side == CardFaceSide.Front)
            {
                enemy.SageSecondPhase = true;
            }

            // 新形态自己的「开幕」特性：换面即生效（例如呼啸山庄的开幕力量+荆棘）
            RunTriggers(enemy.Buffs, Data.BuffTrigger.BattleStart, null, enemy);

            enemy.RefillIntents(IntentsFor(enemy));
            EnemyFlipped?.Invoke(enemy);
        }

        /// <summary>由 buff（如「累计受击 3 次翻面」）触发的强制翻面。</summary>
        public bool FlipEnemy(EnemyInstance enemy)
        {
            if (enemy == null || enemy.IsDead)
            {
                return false;
            }

            if (!enemy.ForceFlip())
            {
                return false;
            }

            OnEnemyFlipped(enemy);
            return true;
        }

        /// <summary>按当前形态挂上初始 buff（怪物特性都走这里）。</summary>
        private void ApplyFormBuffs(EnemyInstance enemy)
        {
            string spec = enemy.Side == CardFaceSide.Front
                ? enemy.Definition.FrontBuffs
                : enemy.Definition.BackBuffs;

            if (string.IsNullOrWhiteSpace(spec))
            {
                return;
            }

            // 写法：buffId:层数:回合，多条用分号
            foreach (string token in spec.Split(';'))
            {
                string entry = token.Trim();
                if (entry.Length == 0)
                {
                    continue;
                }

                string[] parts = entry.Split(':');
                if (!int.TryParse(parts[0].Trim(), out int buffId))
                {
                    UnityEngine.Debug.LogWarning("[敌人] 初始 buff 写法不对：" + entry);
                    continue;
                }

                int stacks = parts.Length > 1 && int.TryParse(parts[1].Trim(), out int s) ? s : 1;
                int turns = parts.Length > 2 && int.TryParse(parts[2].Trim(), out int tr) ? tr : -1;

                Data.BuffDefinition definition = FindBuff(buffId);
                if (definition != null && definition.Trigger == Data.BuffTrigger.BattleStart)
                {
                    // 开幕效果也作为一个真实 buff 挂上去：既能显示在 buff 栏/悬停里，
                    // 又由紧随其后的 RunTriggers(BattleStart) 执行一次。
                    // 翻面时 RemoveFormBound 会摘掉旧面的开幕 buff，再挂新面的。
                    ApplyBuff(enemy.Buffs, buffId, stacks, turns, true);
                    continue;
                }

                ApplyBuff(enemy.Buffs, buffId, stacks, turns, true);
            }
        }

        /// <summary>取某个敌人当前形态的招式池。</summary>
        private IEnumerable<EnemyIntentDefinition> IntentsFor(EnemyInstance enemy)
        {
            if (m_IntentPool == null || m_IntentPool.Length == 0)
            {
                return Array.Empty<EnemyIntentDefinition>();
            }

            CardFaceSide side = enemy.Side;
            int id = enemy.Definition.Id;
            var list = new List<EnemyIntentDefinition>();

            // 持剑贤者：从树翻回正面后，正面意图改成「8×3 / 翻面」两招
            bool sageSecondPhase = id == 4 && side == CardFaceSide.Front && enemy.SageSecondPhase;

            foreach (EnemyIntentDefinition intent in m_IntentPool)
            {
                if (intent == null || intent.EnemyId != id || intent.Form != side)
                {
                    continue;
                }

                if (sageSecondPhase)
                {
                    if (intent.Id == SageSecondPhaseAttackId || intent.Id == SageSecondPhaseFlipId)
                    {
                        list.Add(intent);
                    }

                    continue;
                }

                // 二阶段的专用意图不参与第一阶段的循环
                if (intent.Id == SageSecondPhaseAttackId || intent.Id == SageSecondPhaseFlipId)
                {
                    continue;
                }

                list.Add(intent);
            }

            // 顺序意图必须按 id 排：资源是按**文件名字符串**加载的，
            // "106.asset" 会排在 "63.asset" 前面，导致后补的招式抢到第一手
            // （喜剧的概念曾因此开局就翻面，回血/加力量永远打不出来）。
            list.Sort((a, b) => a.Id.CompareTo(b.Id));
            return list;
        }

        /// <summary>测试/预览用：取某个敌人指定面的意图列表（不依赖当前朝向）。</summary>
        public List<EnemyIntentDefinition> IntentsForForm(EnemyInstance enemy, CardFaceSide side)
        {
            var list = new List<EnemyIntentDefinition>();
            if (enemy == null || m_IntentPool == null)
            {
                return list;
            }

            int id = enemy.Definition.Id;
            foreach (EnemyIntentDefinition intent in m_IntentPool)
            {
                if (intent != null && intent.EnemyId == id && intent.Form == side)
                {
                    list.Add(intent);
                }
            }

            list.Sort((a, b) => a.Id.CompareTo(b.Id));
            return list;
        }
        public PlayResult CanPlay(CardInstance card, EnemyInstance target)
        {
            if (IsResolving)
            {
                return PlayResult.Busy;
            }

            if (IsBattleOver)
            {
                return PlayResult.BattleOver;
            }

            if (!IsPlayerTurn)
            {
                return PlayResult.NotPlayerTurn;
            }

            if (!m_Hand.Contains(card))
            {
                return PlayResult.InvalidTarget;
            }

            if (EffectiveCost(card.Face) > Energy)
            {
                return PlayResult.NotEnoughEnergy;
            }

            if (card.Face.NeedsTarget && (target == null || target.IsDead))
            {
                return PlayResult.NeedsTarget;
            }

            return PlayResult.Ok;
        }

        /// <summary>
        /// 打出一张牌：执行这一面的效果 → 能量扣除 → 卡牌翻面并留在手牌（Q1、Q8）。
        /// 效果本身由 <see cref="CardEffects"/> 按表里的效果串分发。
        /// </summary>
        /// <summary>
        /// 一次出牌的第一段：校验、扣费、记录 X、跑效果。
        /// 效果里如果要求玩家选择，会停在 NeedsChoice —— 这时**不做翻面、不结算瞬发**。
        /// 玩家确认后由 <see cref="CompletePlay"/> 继续。
        /// </summary>
        public PlayResult BeginPlay(CardInstance card, EnemyInstance target,
            out EnemyInstance flippedEnemy, out bool battleEnded)
        {
            flippedEnemy = null;
            battleEnded = false;
            LastDamageDealt = 0;
            LastDamagedEnemy = null;
            m_LastDamages.Clear();

            PlayResult result = CanPlay(card, target);
            if (result != PlayResult.Ok)
            {
                return result;
            }

            CardFace face = card.Face;

            // 1) 实际要付多少：贪婪给玩家挂的「费用归零」buff 会把 cost 修饰成 0；
            //    X 费牌在这里把 X 记下来，供效果串里的 {X} 使用
            // 打出条件（围困这种）：不满足直接拒绝，不扣费
            if (!CanPlayFace(face))
            {
                flippedEnemy = null;
                battleEnded = false;
                return PlayResult.ConditionNotMet;
            }

            int paid = EffectiveCost(face);
            // X 要记「按来源算出来的 X」，不能记实付费用：
            // 「贪婪·费用归零」会把实付压成 0，但那不代表 X=0（否则力降十会白打）。
            CurrentX = HasXCost(face) ? EvaluateXCost(face) : EvaluateX(face, card);

            // 2) 这张牌之前是否被「免费打出」标记过（代价据此结算）
            bool markedFree = card.FreePlayed;

            Energy -= paid;

            // 夏洛克（19）「放贷」：花费费用时累积一层，满 12 层切特殊意图
            if (paid > 0)
            {
                AccumulateLoan();
            }

            // 3) 检查这次实际消耗的费用：为 0 就给这张牌打标记（翻面/再打出时结算）
            if (paid == 0 && face.Cost > 0)
            {
                card.FreePlayed = true;
            }

            // 4) 「代价」：标记过的牌再次打出 → 梅菲斯特回血并伤害玩家
            if (markedFree && AnyAliveEnemyHasBuff(BuffPrice))
            {
                ApplyPriceOnce(card);
            }

            // 5) 贪婪计数器：本回合打出的张数够了就把费用归零 buff 摘掉
            m_PlaysThisTurn++;
            ConsumeFreePlay();

            var context = new CardEffectContext
            {
                State = this,
                Card = card,
                Target = target,
                Face = face,
            };

            // 出牌期间的伤害（含翻面触发的瞬发）全部先入队，等动画命中再扣血。
            m_DeferDamage = true;
            CardInstance previousCard = EnterCardContext(card);
            try
            {
                RunTriggers(PlayerBuffs, Data.BuffTrigger.CardPlayed, target);

                // 计谋：守 / 计谋：攻 —— 只有「打出的这张牌当前面是状态牌」才触发
                if (face.Type == CardType.Status)
                {
                    RunTriggers(PlayerBuffs, Data.BuffTrigger.StatusPlayed, target);
                }

                // 能力牌（Power）的效果只由 RefreshPowerCards 执行，这里再跑会重复结算
                if (face.Type != CardType.Power)
                {
                    CardEffects.ExecuteAll(context);
                }

                flippedEnemy = context.FlippedEnemy;
                m_LastEffectFlipEnemy = context.FlippedEnemy;

                // 记下这次出牌；第二段（CompletePlay）负责翻面与收瞬发
                m_PendingPlayCard = card;
                m_PendingPlayTarget = target;
                m_PlayInProgress = true;
                flippedEnemy = context.FlippedEnemy;
            }
            finally
            {
                ExitCardContext(previousCard);
                m_DeferDamage = false;
            }

            // 需要玩家选择：挂起，不做翻面/瞬发（由 CompletePlay 继续）
            if (HasPendingChoice)
            {
                battleEnded = false;
                return PlayResult.NeedsChoice;
            }

            // 打出的牌离开手牌：它提供的能力（如果是能力牌）随之失效
            RefreshPowerCards();

            if (!IsResolving)
            {
                CheckBattleEnd();
            }

            battleEnded = IsBattleOver;
            return PlayResult.Ok;
        }

        /// <summary>一次出牌是否正卡在「等玩家选牌」。</summary>
        private bool m_PlayInProgress;

        /// <summary>挂起中的出牌（等玩家选牌时用）。</summary>
        private EnemyInstance m_LastEffectFlipEnemy;

        private CardInstance m_PendingPlayCard;
        private EnemyInstance m_PendingPlayTarget;

        /// <summary>第二段：应用玩家选牌结果 → 翻面 → 收瞬发。没有挂起时直接返回 Ok。</summary>
        public PlayResult CompletePlay(out EnemyInstance flippedEnemy, out bool battleEnded)
        {
            flippedEnemy = m_LastEffectFlipEnemy;
            battleEnded = false;

            if (!m_PlayInProgress)
            {
                return PlayResult.Ok;
            }

            m_PlayInProgress = false;
            CardInstance card = m_PendingPlayCard;
            EnemyInstance target = m_PendingPlayTarget;
            m_PendingPlayCard = null;
            m_PendingPlayTarget = null;

            if (card != null)
            {
                // 「使用防御牌 / 攻击牌后翻面」先结算：它看的是这次实际使用的面
                TriggerCardTypeFlips(card.Face.Type, card);

                // 自弃 / 翻面 / 使用后回能
                CompleteCardUse(card, target);
            }

            RefreshPowerCards();

            if (!IsResolving)
            {
                CheckBattleEnd();
            }

            battleEnded = IsBattleOver;
            return PlayResult.Ok;
        }

        /// <summary>
        /// 出牌的唯一入口：先跑 <see cref="BeginPlay"/>；
        /// 需要选择时返回 NeedsChoice（表现层等玩家选完再调 CompletePlay），否则直接完成。
        /// </summary>
        public PlayResult PlayCard(CardInstance card, EnemyInstance target,
            out EnemyInstance flippedEnemy, out bool battleEnded)
        {
            PlayResult result = BeginPlay(card, target, out flippedEnemy, out battleEnded);
            if (result != PlayResult.Ok)
            {
                return result;
            }

            return CompletePlay(out flippedEnemy, out battleEnded);
        }

        private int m_InstantDepth;

        /// <summary>本次出牌选中的目标，翻面事件处理器用它来结算「瞬发」。</summary>
        private EnemyInstance m_PlayTarget;

        /// <summary>最近一次翻面提交时，瞬发把敌人打翻的结果（表现层据此播敌人翻转）。</summary>
        public EnemyInstance LastInstantFlipEnemy { get; private set; }

        /// <summary>表现层播完敌人翻转后清空，避免重复播。</summary>
        public void ClearLastInstantFlipEnemy()
        {
            LastInstantFlipEnemy = null;
        }

        /// <summary>本次翻面由瞬发造成的结果（是否翻面），供 PlayCard 回传。</summary>
        private EnemyInstance m_LastInstantFlip;

        /// <summary>
        /// 翻面事件处理：翻到的这一面带「瞬发」就结算它。
        /// 这里不关心是谁触发的翻面（出牌、效果、将来的其他来源），统一走这一条路。
        /// </summary>
        private void OnCardFlipped(CardInstance card)
        {
            if (card == null || IsBattleOver)
            {
                return;
            }

            // 翻面可能让能力牌生效 / 失效
            RefreshPowerCards();

            // 手牌朝向变化会影响双月这类「数手牌」的意图预览，必须让 UI 重算快照
            RaiseChanged();

            if (!card.HasKeyword(KeywordMechanics.Instant))
            {
                return;
            }

            // 只收集，等翻面动画与自身效果播完再执行（ResolvePendingInstants）
            m_PendingInstants.Add(new PendingInstant(card, m_PlayTarget));
        }

        /// <summary>
        /// 「自动火炮」：相邻手牌翻面后，随机对一个敌人造成伤害。
        /// 只看紧挨着的那两张，且火炮这一面必须朝上、仍在手里。
        /// </summary>
        private void TriggerAdjacentFlipDamage(CardInstance flipped)
        {
            if (flipped == null || IsBattleOver || !IsInHand(flipped))
            {
                return;
            }

            int index = HandIndexOf(flipped);
            if (index < 0)
            {
                return;
            }

            // 先记住左右是谁：火炮的伤害可能引发别的结算，索引不保证一直有效
            CardInstance left = index > 0 ? m_Hand[index - 1] : null;
            CardInstance right = index + 1 < m_Hand.Count ? m_Hand[index + 1] : null;

            FireCannon(left);
            FireCannon(right);
        }

        private void FireCannon(CardInstance cannon)
        {
            if (cannon == null || !cannon.HasKeyword(KeywordMechanics.AdjacentFlipDamage))
            {
                return;
            }

            int damage = ReadTriggerDamage(cannon.Face, 3);
            EnemyInstance target = PickRandomAliveEnemy();
            if (damage <= 0 || target == null)
            {
                return;
            }

            // 弹道从火炮自己出发，而不是从刚翻面的那张牌出发
            CardInstance previous = EnterCardContext(cannon);
            bool previousInstant = m_InstantPhase;

            // 火炮是被「翻面」触发的，属于翻面的派生效果：
            // 它的伤害要排在翻面动画之后播，所以标记为瞬发阶段。
            m_InstantPhase = true;
            try
            {
                DamageEnemy(target, damage);
            }
            finally
            {
                m_InstantPhase = previousInstant;
                ExitCardContext(previous);
            }
        }

        /// <summary>
        /// 「自动装填」这类：你造成伤害后翻面。
        /// 在伤害真正落地（CommitNextHit / 立即结算）时调用，保证不会比命中动画先翻。
        /// </summary>
        private void TriggerDamageDealtFlips()
        {
            if (IsBattleOver)
            {
                return;
            }

            foreach (CardInstance card in m_Hand)
            {
                if (card != null && card.HasKeyword(KeywordMechanics.FlipOnDamageDealt))
                {
                    RequestFlipOnceTo(card, Opposite(card.Side));
                }
            }
        }

        /// <summary>
        /// 「顺势攻击 / 顺势躲闪」这类：使用某种类型的牌后翻面。
        /// 防御牌按技能牌（Skill）算，攻击牌按攻击牌（Attack）算。
        /// </summary>
        private void TriggerCardTypeFlips(CardType playedType, CardInstance played)
        {
            string keyword;
            switch (playedType)
            {
                case CardType.Skill:
                    keyword = KeywordMechanics.FlipOnDefensePlayed;
                    break;
                case CardType.Attack:
                    keyword = KeywordMechanics.FlipOnAttackPlayed;
                    break;
                default:
                    return;
            }

            foreach (CardInstance card in m_Hand)
            {
                if (card == null || ReferenceEquals(card, played))
                {
                    continue;
                }

                if (card.HasKeyword(keyword))
                {
                    RequestFlipOnceTo(card, Opposite(card.Side));
                }
            }
        }

        /// <summary>
        /// 一次「使用」结束后的统一收尾：自弃的牌进弃牌堆，其余翻面；
        /// 倾泻给的「使用后获得能量」也在这里结算。
        /// </summary>
        private void CompleteCardUse(CardInstance card, EnemyInstance target)
        {
            if (card == null)
            {
                return;
            }

            int bonusEnergy = EnergyOnPlayBonus(card);

            // 「保留到再次打出为止」到此结束（深吸/剑盾给的那次保留只覆盖一次打出）
            card.RetainUntilPlayed = false;

            // 规则：打出 = 翻面。**永远先翻面**。
            // 「自弃」只登记，等翻面完成后再弃（见 ResolvePostFlip）。
            // 顺序不能反：先弃掉的话，翻面的监听者（如自动火炮）就找不到这张牌。
            RequestFlip(card, FlipSource.Play, target);

            if (CardHasKeyword(card, KeywordMechanics.SelfDiscard))
            {
                m_PendingSelfDiscard.Add(card);
            }

            if (bonusEnergy > 0)
            {
                GainEnergy(bonusEnergy);
            }
        }

        /// <summary>
        /// 一张牌的「翻面之后」结算：翻面动画播完后由表现层调用。
        /// 目前只处理自弃的弃牌——它是这次出牌的因果链终点，
        /// 必须排在翻面派生效果（自动火炮开火等）之后。
        /// </summary>
        public void ResolvePostFlip(CardInstance card)
        {
            if (card == null)
            {
                return;
            }

            if (!m_PendingSelfDiscard.Remove(card))
            {
                return;
            }

            DiscardCard(card);
        }

        /// <summary>等待「翻面完成后才结算」的牌（自弃）。</summary>
        private readonly List<CardInstance> m_PendingSelfDiscard = new List<CardInstance>();

        private static int ReadTriggerDamage(CardFace face, int fallback)
        {
            if (face.Params != null &&
                face.Params.TryGetValue("triggerDamage", out string raw) &&
                int.TryParse(raw, out int value))
            {
                return Math.Max(0, value);
            }

            return fallback;
        }

        /// <summary>一次伤害结算的记录：打到谁、多少点。</summary>
        public readonly struct DamageRecord
        {
            public DamageRecord(EnemyInstance enemy, int amount)
            {
                Enemy = enemy;
                Amount = amount;
            }

            public EnemyInstance Enemy { get; }
            public int Amount { get; }
        }

        private readonly List<DamageRecord> m_LastDamages = new List<DamageRecord>();

        /// <summary>
        /// 最近一次 PlayCard 里按发生顺序记录的每一次伤害。
        /// 表现层照这个列表逐条播放（两次瞬发 = 两条记录），逻辑层不做任何动画等待。
        /// </summary>
        public System.Collections.Generic.IReadOnlyList<DamageRecord> LastDamages => m_LastDamages;

        /// <summary>这次出牌里「伤害已经入队、但还没落地」。命中动画播到才提交。</summary>
        public readonly struct PendingHit
        {
            public PendingHit(EnemyInstance enemy, int amount, HitOrigin origin, CardInstance source)
            {
                Enemy = enemy;
                Amount = amount;
                Origin = origin;
                Source = source;
            }

            public EnemyInstance Enemy { get; }
            public int Amount { get; }

            /// <summary>伤害来源：出牌本身，还是翻面触发的瞬发。</summary>
            public HitOrigin Origin { get; }

            /// <summary>
            /// 真正产生这次伤害的卡（出牌 / 该牌的瞬发 / 被使用的邻牌）。
            /// 表现层据此让特效从那张牌出发；为 null 表示没有具体来源。
            /// </summary>
            public CardInstance Source { get; }
        }

        private readonly List<PendingHit> m_Pending = new List<PendingHit>();

        /// <summary>待落地的伤害队列；表现层按它播放，命中时调 CommitNextHit。</summary>
        public System.Collections.Generic.IReadOnlyList<PendingHit> PendingHits => m_Pending;

        /// <summary>是否还有未落地的伤害。为 true 时拒绝一切玩家操作。</summary>
        public bool IsResolving => m_Pending.Count > 0;

        /// <summary>
        /// 立刻结算的伤害（不进入待播队列）。
        /// 反伤这类「在敌人回合里由触发产生」的伤害必须用它：<see cref="DamageEnemy"/> 在
        /// 出牌上下文里会把伤害塞进 m_Pending 等表现层提交，而敌人回合没有人去提交。
        /// </summary>
        public bool DamageEnemyNow(EnemyInstance enemy, int amount)
        {
            bool deferred = m_DeferDamage;
            m_DeferDamage = false;
            try
            {
                return DamageEnemy(enemy, amount);
            }
            finally
            {
                m_DeferDamage = deferred;
            }
        }

        /// <summary>出牌期间为 true：伤害只入队不扣血。</summary>
        private bool m_DeferDamage;

        /// <summary>
        /// 正在结算反伤（荆棘）。期间再触发反伤会被忽略，
        /// 否则敌我双方都挂荆棘时会互相反弹到死循环。
        /// </summary>
        public bool Reflecting { get; set; }

        /// <summary>最近一次 PlayCard 里实际造成的伤害总量（含瞬发效果）。</summary>
        public int LastDamageDealt { get; private set; }

        /// <summary>最近一次 PlayCard 里被打到的敌人（可能来自随机/全体效果）。</summary>
        public EnemyInstance LastDamagedEnemy { get; private set; }

        /// <summary>
        /// 「瞬发」关键词：卡牌翻到此面时立即触发这一面的效果一次。
        /// 触发次数会被光环类关键词修正（例如「双重瞬发」）。
        /// 用深度上限兜底，避免两面互相触发造成死循环。
        /// </summary>
        private EnemyInstance TriggerInstant(CardInstance card, EnemyInstance target)
        {
            if (m_InstantDepth >= 3 || IsBattleOver || card == null)
            {
                return null;
            }

            CardFace face = card.Face;
            if (!card.HasKeyword(KeywordMechanics.Instant))
            {
                return null;
            }

            int repeat = InstantRepeat();
            EnemyInstance flipped = null;

            InstantCountThisTurn++;
            m_InstantDepth++;
            CardInstance previousCard = EnterCardContext(card);
            try
            {
                for (int i = 0; i < repeat; i++)
                {
                    var context = new CardEffectContext
                    {
                        State = this,
                        Card = card,
                        Target = target,
                        Face = face,
                    };

                    CardEffects.ExecuteAll(context);
                    if (context.FlippedEnemy != null)
                    {
                        flipped = context.FlippedEnemy;
                    }

                    if (IsBattleOver)
                    {
                        break;
                    }
                }
            }
            finally
            {
                ExitCardContext(previousCard);
                m_InstantDepth--;
            }

            return flipped;
        }

        /// <summary>瞬发本次要触发几次：基础 1 次，再叠加手牌里所有光环关键词的修正。</summary>
        private int InstantRepeat()
        {
            int repeat = 1;

            foreach (CardInstance card in m_Hand)
            {
                foreach (string keyword in card.Face.Keywords)
                {
                    if (AuraKeywords.TryGet(keyword, out IAuraKeyword aura))
                    {
                        repeat += aura.ModifyInstantRepeat(this, card);
                    }
                }
            }

            return Math.Max(1, Math.Min(5, repeat));
        }

        /// <summary>
        /// 对敌人造成伤害。出牌期间只入队（等动画命中再扣血），
        /// 敌人回合等无动画场合则立即结算。
        /// 返回值只对「立即结算」有意义；入队时返回 false。
        /// </summary>
        public bool DamageEnemy(EnemyInstance enemy, int amount)
        {
            if (enemy == null || enemy.IsDead || amount <= 0)
            {
                return false;
            }

            // 12 号面具捕诱者：正面挨打不破防 —— 回满血并切到特殊意图（照单奉还 → 翻面）
            if (enemy.Definition.Id == 12 && enemy.Side == CardFaceSide.Front)
            {
                // 这里本来就会弹「吸收」，别再叠一个「+N」
                HealEnemy(enemy, enemy.Form.MaxHp, false);
                SwitchToSpecial(enemy, 1);
                enemy.LastDamageTaken = amount;
                DamageApplied?.Invoke(enemy, 0);
                return false;
            }

            // 「吸收」：重写这次受击 —— 实际只吃 0 点伤害，
            // 但「原伤害」要记成层数（吸收反噬据此换算下回合的力量流失），
            // 并且**仍然产生一次命中**，否则表现层看不到弹道和撞击反馈。
            if (enemy.Buffs.Has(BuffAbsorb))
            {
                int absorbed = amount;
                enemy.AbsorbedThisTurn += absorbed;

                BuffDefinition backlash = FindBuff(BuffAbsorbBacklash);
                if (backlash != null)
                {
                    enemy.Buffs.Add(backlash, absorbed, -1);
                }

                if (m_DeferDamage)
                {
                    m_Pending.Add(new PendingHit(enemy, 0,
                        m_InstantPhase ? HitOrigin.Instant : HitOrigin.Play, m_ExecutingCard));
                }
                else
                {
                    DamageApplied?.Invoke(enemy, 0);
                }

                // 吸收也是「挨了一下」：受击触发照跑，
                // 否则「一棵树」的吸收·反噬（trigger=damaged）永远不会发动。
                RunTriggers(enemy.Buffs, Data.BuffTrigger.Damaged, null, enemy);

                return false;
            }

            // 力量（attack）先加到基础伤害上，再算伤害加成与易伤 —— 与预览算法一致
            amount += (int)PlayerBuffs.Flat("attack");
            amount = ApplyBuffModifiers(amount, "damage_dealt", PlayerBuffs);
            amount = ApplyBuffModifiers(amount, "damage_taken", enemy.Buffs, true);
            if (amount <= 0)
            {
                return false;
            }

            LastDamageDealt += amount;
            LastDamagedEnemy = enemy;
            m_LastDamages.Add(new DamageRecord(enemy, amount));
            enemy.LastDamageTaken = amount;

            if (m_DeferDamage)
            {
                m_Pending.Add(new PendingHit(enemy, amount,
                    m_InstantPhase ? HitOrigin.Instant : HitOrigin.Play, m_ExecutingCard));
                return false;
            }

            bool armorWas = enemy.Armor > 0;
            bool flipped = enemy.TakeDamage(amount);
            DamageApplied?.Invoke(enemy, amount);

            if (flipped)
            {
                OnEnemyFlipped(enemy);
            }

            OnEnemyDamaged(enemy, armorWas);

            if (enemy.IsDead)
            {
                HandleEnemyDeath(enemy);
            }

            // 死亡处理可能已经结束战斗：胜利后不再排翻面
            TriggerDamageDealtFlips();

            return flipped;
        }

        /// <summary>
        /// 敌人死亡的统一处理：先跑「自己的死亡特性」（羁绊）和「友方死亡特性」（灵感），
        /// 再清 buff、跑玩家侧的死亡触发，最后广播事件。
        /// </summary>
        private void HandleEnemyDeath(EnemyInstance enemy)
        {
            if (enemy == null)
            {
                return;
            }

            RunTriggers(enemy.Buffs, Data.BuffTrigger.SelfDeath, null, enemy);

            foreach (EnemyInstance ally in m_Enemies)
            {
                if (ally == null || ReferenceEquals(ally, enemy) || ally.IsDead)
                {
                    continue;
                }

                RunTriggers(ally.Buffs, Data.BuffTrigger.AllyDeath, null, ally);
            }

            enemy.Buffs.Clear();
            enemy.ClearBuffStash();
            RunTriggers(PlayerBuffs, Data.BuffTrigger.Death, enemy);
            EnemyDied?.Invoke(enemy);

            // 预言之子：麦克白正面死亡视作胜利（哪怕别的敌人还站着）
            if (enemy.Definition.Id == 22 && enemy.Side == CardFaceSide.Front && !IsVictory)
            {
                IsVictory = true;
                ResetOnBattleEnd();
                BattleEnded?.Invoke(true);
                return;
            }

            CheckBattleEnd();
        }

        /// <summary>羁绊：翻面与自己同 pairId 的其他敌人。</summary>
        public void FlipPairedAllies(EnemyInstance source)
        {
            if (source == null || source.PairId == 0)
            {
                return;
            }

            foreach (EnemyInstance ally in m_Enemies)
            {
                if (ally == null || ReferenceEquals(ally, source) || ally.IsDead)
                {
                    continue;
                }

                if (ally.PairId != source.PairId)
                {
                    continue;
                }

                FlipEnemy(ally);
            }
        }

        /// <summary>
        /// 让敌人自己失去生命（不经过护甲、不吃伤害修正），用于「疯狂」「破甲失血」这类自伤。
        ///
        /// 注意它发的是 <see cref="EnemyHpLost"/> 而不是 <see cref="DamageApplied"/>：
        /// 失去生命是独立事件，不该被当成「挨打」（不播受击抖动、不触发受击/破甲特性，
        /// 也不计入伤害统计）。
        /// </summary>
        public void ApplySelfDamage(EnemyInstance enemy, int amount)
        {
            LoseEnemyHp(enemy, amount);
        }

        /// <summary>敌人失去生命的唯一入口：扣血 → 广播实际失去量 → 死亡处理。</summary>
        public void LoseEnemyHp(EnemyInstance enemy, int amount)
        {
            if (enemy == null || enemy.IsDead || amount <= 0)
            {
                return;
            }

            int before = enemy.Hp;
            enemy.LoseHpDirect(amount);

            // 不能用「扣前 - 扣后」：致死翻面会把血量重置成新形态的满血，差值会变成负数。
            // 实际失去量 = min(请求值, 扣血前的剩余生命)。
            int lost = Math.Min(amount, before);
            if (lost <= 0)
            {
                return;
            }

            EnemyHpLost?.Invoke(enemy, lost);

            if (enemy.IsDead)
            {
                HandleEnemyDeath(enemy);
            }
        }

        /// <summary>敌人自己回血，用于「嗜血」「自愈」。</summary>
        public void ApplySelfHeal(EnemyInstance enemy, int amount)
        {
            HealEnemy(enemy, amount);
        }

        /// <summary>
        /// 敌人回血的**唯一入口**：先算实际回复量（上限截断），再广播 <see cref="EnemyHealed"/>。
        /// 直接调 <c>enemy.Heal()</c> 不会弹跳字，改代码时别绕开这里。
        /// </summary>
        /// <param name="announce">false = 只回血不弹字（调用方自己已经有别的反馈时用）。</param>
        public void HealEnemy(EnemyInstance enemy, int amount, bool announce = true)
        {
            if (enemy == null || enemy.IsDead || amount <= 0)
            {
                return;
            }

            int before = enemy.Hp;
            enemy.Heal(amount);
            int healed = enemy.Hp - before;
            if (healed <= 0)
            {
                return;
            }

            if (announce)
            {
                EnemyHealed?.Invoke(enemy, healed);
            }
        }

        /// <summary>
        /// 提交队首的那一次伤害：命中动画播到这一下时由表现层调用。
        /// 返回是否真的落了地（敌人已死则跳过）。
        /// </summary>
        public bool CommitNextHit()
        {
            if (m_Pending.Count == 0)
            {
                return false;
            }

            PendingHit hit = m_Pending[0];
            m_Pending.RemoveAt(0);

            if (hit.Enemy != null && !hit.Enemy.IsDead)
            {
                bool armorWas = hit.Enemy.Armor > 0;
                bool flipped = hit.Enemy.TakeDamage(hit.Amount);
                DamageApplied?.Invoke(hit.Enemy, hit.Amount);

                if (flipped)
                {
                    OnEnemyFlipped(hit.Enemy);
                }

                OnEnemyDamaged(hit.Enemy, armorWas);

                if (hit.Enemy.IsDead)
                {
                    HandleEnemyDeath(hit.Enemy);
                }

                // 死亡处理可能已经结束战斗：胜利后不再排翻面
                TriggerDamageDealtFlips();
            }

            if (m_Pending.Count == 0)
            {
                CheckBattleEnd();
            }

            return true;
        }

        /// <summary>清空未落地的伤害（战斗结束或强制中断时用）。</summary>
        public void ClearPendingHits()
        {
            m_Pending.Clear();
        }

        private void CheckBattleEnd()
        {
            if (IsBattleOver)
            {
                return;
            }

            if (AllEnemiesDead())
            {
                IsVictory = true;
                ResetOnBattleEnd();
                BattleEnded?.Invoke(true);
            }
            else if (IsDefeat)
            {
                ResetOnBattleEnd();
                BattleEnded?.Invoke(false);
            }
        }

        /// <summary>获得护甲。</summary>
        public void GainArmor(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            // 敏捷：与力量同构的加算修正，只在「获得护甲」时生效
            amount += (int)PlayerBuffs.Flat("armor_gain");
            if (amount > 0)
            {
                PlayerArmor += amount;
            }
        }

        /// <summary>额外抽牌。</summary>
        public void DrawCards(int count)
        {
            if (count > 0)
            {
                DrawUpTo(m_Hand.Count + count);
            }
        }

        /// <summary>治疗玩家，不超过上限。</summary>
        public void HealPlayer(int amount)
        {
            if (amount > 0)
            {
                PlayerHp = Math.Min(PlayerMaxHp, PlayerHp + amount);
            }
        }

        /// <summary>失去生命（可致死）。独立于伤害事件，界面用 <see cref="PlayerHpLost"/> 区分表现。</summary>
        public void LosePlayerHp(int amount)
        {
            if (amount <= 0 || IsBattleOver)
            {
                return;
            }

            int before = PlayerHp;
            PlayerHp = Math.Max(0, PlayerHp - amount);
            int lost = before - PlayerHp;
            if (lost <= 0)
            {
                return;
            }

            PlayerHpLost?.Invoke(lost);

            if (PlayerHp <= 0)
            {
                FinishBattle(false);
            }
        }

        /// <summary>获得能量。</summary>
        public void GainEnergy(int amount)
        {
            if (amount > 0)
            {
                Energy += amount;
            }
        }

        private bool AllEnemiesDead()
        {
            if (m_Enemies.Count == 0)
            {
                return false;
            }

            foreach (EnemyInstance enemy in m_Enemies)
            {
                if (!enemy.IsDead)
                {
                    return false;
                }
            }

            return true;
        }

        private void DrawUpTo(int targetHandSize)
        {
            targetHandSize = Math.Min(targetHandSize, BattleRules.Current.MaxHandSize);

            while (m_Hand.Count < targetHandSize)
            {
                if (m_DrawPile.Count == 0)
                {
                    ReshuffleDiscardIntoDraw();
                    if (m_DrawPile.Count == 0)
                    {
                        return;
                    }
                }

                CardInstance card = m_DrawPile[0];
                m_DrawPile.RemoveAt(0);
                HandAdd(card);
                CardDrawn?.Invoke(card);

                // 关键词「抽到释放」：抽到的瞬间执行这张面自己的效果，牌留在手上
                if (card.Face.HasKeyword(KeywordMechanics.DrawRelease))
                {
                    RunDrawRelease(card);
                }
            }

            RaiseChanged();
        }

        /// <summary>强制把一张牌翻到正面并执行它的正面效果（放逐）。带深度保护，避免互相递归。</summary>
        public void ForceFlipToFrontAndPlay(CardInstance card)
        {
            if (card == null || m_ForcedPlayDepth > 1)
            {
                return;
            }

            if (card.Side != CardFaceSide.Front)
            {
                // Flip() 会通过 Flipped 事件自动进入 OnCardFlipped（收瞬发、刷能力牌）
                card.Flip();
            }

            m_ForcedPlayDepth++;
            CardInstance previous = EnterCardContext(card);
            try
            {
                var context = new CardEffectContext
                {
                    State = this,
                    Card = card,
                    Target = PickRandomAliveEnemy(),
                    Face = card.Face,
                };

                CardEffects.ExecuteAll(context);
            }
            finally
            {
                m_ForcedPlayDepth--;
                ExitCardContext(previous);
            }
        }

        /// <summary>打出正面效果后立刻丢弃（重整旗鼓）。</summary>
        public void PlayFrontThenDiscard(CardInstance card)
        {
            if (card == null)
            {
                return;
            }

            ForceFlipToFrontAndPlay(card);
            DiscardCard(card);
        }

        private int m_ForcedPlayDepth;

        /// <summary>放逐 / 重整旗鼓 待逐张处理的牌（表现层一张一张驱动）。</summary>
        private readonly List<CardInstance> m_StatusExileQueue = new List<CardInstance>();

        private bool m_ExileDiscardAfter;

        /// <summary>还有状态牌等着「翻面 → 执行正面」。</summary>
        public bool HasPendingExile => m_StatusExileQueue.Count > 0;

        /// <summary>队首那张（表现层用来翻面）。</summary>
        public CardInstance PeekPendingExile =>
            m_StatusExileQueue.Count > 0 ? m_StatusExileQueue[0] : null;

        /// <summary>
        /// 收集手牌里的状态牌，登记成待处理队列。
        /// <paramref name="discardAfter"/> = true 时每张打完再丢弃（重整旗鼓）。
        /// </summary>
        public int BeginStatusExile(bool discardAfter)
        {
            // 已经有队列在跑时不能清空：两张「放逐」/「重整旗鼓」叠在同一结算链里时，
            // 前一批已登记、还没逐张打出的状态牌会被直接吞掉。改成「追加」。
            // 模式（打完是否丢弃）沿用先开始的那一次。
            if (m_StatusExileQueue.Count == 0)
            {
                m_ExileDiscardAfter = discardAfter;
            }

            foreach (CardInstance card in m_Hand)
            {
                if (card != null && card.Face.Type == CardType.Status &&
                    !m_StatusExileQueue.Contains(card))
                {
                    m_StatusExileQueue.Add(card);
                }
            }

            return m_StatusExileQueue.Count;
        }

        /// <summary>
        /// 队首这张如果还没翻到正面就先请求翻面（入队，等表现层提交）。
        /// 返回是否真的发出了翻面请求。
        /// </summary>
        public bool RequestExileFlip()
        {
            CardInstance card = PeekPendingExile;
            if (card == null || card.Side == CardFaceSide.Front)
            {
                return false;
            }

            RequestFlipTo(card, CardFaceSide.Front, FlipSource.Effect);
            return true;
        }

        /// <summary>
        /// 队首这张翻面动画播完后调用：执行它的正面效果（以及可选地丢弃它）。
        /// 返回是否还有下一张。
        /// </summary>
        public bool AdvanceExile()
        {
            if (m_StatusExileQueue.Count == 0)
            {
                return false;
            }

            CardInstance card = m_StatusExileQueue[0];
            m_StatusExileQueue.RemoveAt(0);

            if (card != null)
            {
                ForceFlipToFrontAndPlay(card);

                if (m_ExileDiscardAfter)
                {
                    DiscardCard(card);
                }
            }

            return m_StatusExileQueue.Count > 0;
        }

        private void ClearExileQueue()
        {
            m_StatusExileQueue.Clear();
            m_ExileDiscardAfter = false;
        }

        /// <summary>
        /// 正在「强制打出」（放逐 / 重整旗鼓 连打状态牌正面）。
        /// 这期间不能进入选牌流程 —— 没有界面承接，会把整个出牌卡死。
        /// </summary>
        public bool IsForcedPlaying => m_ForcedPlayDepth > 0;

        /// <summary>「抽到释放」：按抽到的那一面跑一次效果（不扣费、不离开手牌）。</summary>
        private void RunDrawRelease(CardInstance card)
        {
            if (card == null || m_DrawReleaseDepth > 1)
            {
                return;
            }

            m_DrawReleaseDepth++;
            CardInstance previous = EnterCardContext(card);
            try
            {
                var context = new CardEffectContext
                {
                    State = this,
                    Card = card,
                    Target = PickRandomAliveEnemy(),
                    Face = card.Face,
                };

                CardEffects.ExecuteAll(context);
            }
            finally
            {
                m_DrawReleaseDepth--;
                ExitCardContext(previous);
                RaiseChanged();
            }
        }

        private int m_DrawReleaseDepth;

        private void ReshuffleDiscardIntoDraw()
        {
            if (m_DiscardPile.Count == 0)
            {
                return;
            }

            m_DrawPile.AddRange(m_DiscardPile);
            m_DiscardPile.Clear();
            Shuffle(m_DrawPile);
        }

        private void Shuffle(List<CardInstance> pile)
        {
            for (int i = pile.Count - 1; i > 0; i--)
            {
                int j = m_Random.Next(i + 1);
                (pile[i], pile[j]) = (pile[j], pile[i]);
            }
        }
    }
}
