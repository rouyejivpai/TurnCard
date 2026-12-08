using System.Collections.Generic;
using UnityEngine;

namespace TurnCard.Game.Data
{
    /// <summary>敌人所属的池子。</summary>
    public enum EnemyPool
    {
        Normal,
        Elite,
        Boss,
    }

    /// <summary>敌人这一回合要做什么。</summary>
    public enum EnemyIntentType
    {
        /// <summary>对玩家造成伤害，可多段。</summary>
        Attack,

        /// <summary>自己获得护甲。</summary>
        Defend,

        /// <summary>自己攻击力提升（本场持续，翻面后保留）。</summary>
        Buff,

        /// <summary>让玩家易伤：下次受到的伤害增加。</summary>
        Debuff,

        /// <summary>施加任意 buff（表里用 buffId 指定），目标由 buffTarget 决定。</summary>
        ApplyBuff,

        /// <summary>晕眩：本回合不行动，意图队列不推进。</summary>
        Stun,

        /// <summary>自己翻面（强制，不经过血量归零）。</summary>
        FlipSelf,

        /// <summary>
        /// 回血：数值是回血量，目标由 buffTarget 决定
        /// （Self = 自己，AllAllies = 所有存活敌人）。
        /// </summary>
        Heal,

        /// <summary>给所有存活敌人施加 buff（用 buffId / value / turns 指定）。</summary>
        BuffAllies,

        /// <summary>
        /// 特殊意图：按「敌人 id + value（步骤号）」分派到 BattleState 里的专属实现。
        /// 用于表里表达不了的招式（护甲等于上次受伤、按手牌计数加 buff、回满羁绊同伴等）。
        /// </summary>
        Special,

        /// <summary>
        /// 召唤：把 <see cref="SummonEnemyId"/> 指定的敌人加入战斗，
        /// 数量由 <see cref="SummonCount"/> 决定（场上最多 4 个）。
        /// </summary>
        Summon,
    }

    /// <summary>buff 施加给谁。</summary>
    public enum BuffTarget
    {
        Player,
        Self,

        /// <summary>所有存活的敌人（舞者的「强化 / 治愈」用）。</summary>
        AllAllies,
    }

    /// <summary>
    /// 一个敌人的一条招式。由 <c>DataTables/EnemyIntents.xlsx</c> 生成。
    /// 表格列：id、enemyId、form（front/back）、intent、value、hits
    /// </summary>
    [CreateAssetMenu(menuName = "TurnCard/Data/Enemy Intent", fileName = "EnemyIntent")]
    public sealed class EnemyIntentDefinition : ScriptableObject
    {
        [Tooltip("行 id，顺序意图按它排序")]
        [SerializeField] private int m_Id;

        [Tooltip("所属敌人 id")]
        [SerializeField] private int m_EnemyId;

        [Tooltip("作用于哪一面：front / back")]
        [SerializeField] private string m_Form = "front";

        [SerializeField] private EnemyIntentType m_Intent = EnemyIntentType.Attack;

        [Tooltip("数值：伤害 / 护甲 / 攻击加成 / 易伤值")]
        [SerializeField] private int m_Value = 1;

        [Tooltip("攻击段数，仅攻击意图使用")]
        [SerializeField] private int m_Hits = 1;

        [Tooltip("施加的 buff id；ApplyBuff / BuffAllies 使用，Attack 也可附带（伤害同时上 buff）")]
        [SerializeField] private int m_BuffId;

        [Tooltip("附带 buff 的层数（攻击附带 buff 时用；留空按 1）")]
        [SerializeField] private int m_BuffStacks = 1;

        [Tooltip("buff 施加给玩家还是自己")]
        [SerializeField] private BuffTarget m_BuffTarget = BuffTarget.Player;

        [Tooltip("buff 持续回合数，-1 表示用 buff 自己的默认（永久/按次数）")]
        [SerializeField] private int m_Turns = -1;

        [Tooltip("意图图标资源名（Resources/Art/UI/enemy 下）；留空则按意图类型自动取")]
        [SerializeField] private string m_Icon = string.Empty;

        [Tooltip("附加效果串：主效果执行完后按卡牌效果语言再跑一遍，如 armor:7;flip_self")]
        [SerializeField] private string m_Effects = string.Empty;

        [Tooltip("意图文本覆盖：留空则按类型自动生成（攻击/防御显示数值，其它显示图标）")]
        [SerializeField] private string m_Text = string.Empty;

        [Tooltip("召唤意图：候选敌人 id（见 Enemies 表），多个用 ; 分隔，每次从里面随机抽一个")]
        [SerializeField] private string m_SummonEnemyIds = string.Empty;

        [Tooltip("召唤意图：一次召唤几只（每只独立随机，留空按 1）")]
        [SerializeField] private int m_SummonCount = 1;

        [Tooltip("召唤意图：一次召唤多只时是否各不相同（不重复地抽候选）")]
        [SerializeField] private bool m_SummonDistinct;

        public int Id => m_Id;
        public int EnemyId => m_EnemyId;
        public CardFaceSide Form => string.Equals(m_Form, "back", System.StringComparison.OrdinalIgnoreCase)
            ? CardFaceSide.Back
            : CardFaceSide.Front;
        public EnemyIntentType Intent => m_Intent;
        public int Value => m_Value;
        public int Hits => Mathf.Max(1, m_Hits);
        public int BuffId => m_BuffId;

        /// <summary>附带 buff 的层数（最少 1）。</summary>
        public int BuffStacks => Mathf.Max(1, m_BuffStacks);
        public BuffTarget BuffTarget => m_BuffTarget;
        public int Turns => m_Turns;

        /// <summary>意图图标资源名；为空时由视图按类型回退。</summary>
        public string Icon => m_Icon;

        /// <summary>附加效果串（卡牌效果语言），主效果之后执行；空 = 没有。</summary>
        public string Effects => m_Effects;

        /// <summary>意图文本覆盖（配置里有就用它，否则按类型自动生成）。</summary>
        public string TextOverride => m_Text;

        /// <summary>召唤意图：候选敌人 id 的原始串（如 "11;12"）。</summary>
        public string SummonEnemyIds => m_SummonEnemyIds;

        /// <summary>召唤意图：一次召唤几只（最少 1）。</summary>
        public int SummonCount => Mathf.Max(1, m_SummonCount);

        /// <summary>召唤意图：一次召唤多只时是否各不相同。</summary>
        public bool SummonDistinct => m_SummonDistinct;

        /// <summary>
        /// 召唤意图的候选敌人 id 列表（分隔符接受 ; , | 和空白）。
        /// 每次召唤从这里随机抽一个，所以填多个就是「随机召唤其中之一」。
        /// </summary>
        public List<int> SummonCandidates
        {
            get
            {
                var result = new List<int>();
                if (string.IsNullOrEmpty(m_SummonEnemyIds))
                {
                    return result;
                }

                string[] parts = m_SummonEnemyIds.Split(';', ',', '|', ' ', '\t');
                foreach (string part in parts)
                {
                    if (int.TryParse(part.Trim(), out int id) && id > 0 && !result.Contains(id))
                    {
                        result.Add(id);
                    }
                }

                return result;
            }
        }
    }
}
