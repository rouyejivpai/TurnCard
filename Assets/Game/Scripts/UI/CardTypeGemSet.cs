using TurnCard.Game.Data;
using UnityEngine;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 卡牌类型 → 宝石底图。**枚举 → Sprite 引用**，和 <see cref="TurnCard.Game.Data.IntentIconSet"/>
    /// 是同一套思路：改配色只在资产上拖图，不碰代码、不管资源名。
    ///
    /// 放在 <c>Resources/Config/CardTypeGemSet.asset</c>，运行时由 <see cref="CardView"/> 读取。
    /// 宝石图是 180×216 的整框叠加层（和 Background 同尺寸），画在卡框之上。
    ///
    /// 缺图时的回退：先退到 Status 灰，Status 也没有就不显示宝石。
    /// </summary>
    [CreateAssetMenu(menuName = "TurnCard/UI/Card Type Gem Set", fileName = "CardTypeGemSet")]
    public sealed class CardTypeGemSet : ScriptableObject
    {
        [Header("按卡牌类型配宝石（缺的回退到 Status）")]
        [Tooltip("攻击牌：红色宝石")]
        [SerializeField] private Sprite m_Attack;

        [Tooltip("技能牌：绿色宝石")]
        [SerializeField] private Sprite m_Skill;

        [Tooltip("能力牌：蓝色宝石")]
        [SerializeField] private Sprite m_Power;

        [Tooltip("状态牌：灰色宝石，同时作为所有类型的兜底图")]
        [SerializeField] private Sprite m_Status;

        /// <summary>取某个类型的宝石图；没有对应配置时回退到状态灰。</summary>
        public Sprite Get(CardType type)
        {
            switch (type)
            {
                case CardType.Attack:
                    return m_Attack != null ? m_Attack : m_Status;

                case CardType.Skill:
                    return m_Skill != null ? m_Skill : m_Status;

                case CardType.Power:
                    return m_Power != null ? m_Power : m_Status;

                default:
                    return m_Status;
            }
        }

        private const string ResourcePath = "Config/CardTypeGemSet";

        private static CardTypeGemSet s_Current;

        public static CardTypeGemSet Current
        {
            get
            {
                if (s_Current == null)
                {
                    s_Current = Resources.Load<CardTypeGemSet>(ResourcePath);

                    if (s_Current == null)
                    {
                        // 资产缺失时给个空实例，避免每张卡都抛空引用；效果就是没有宝石
                        s_Current = CreateInstance<CardTypeGemSet>();
                    }
                }

                return s_Current;
            }
        }
    }
}
