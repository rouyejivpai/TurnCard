using TurnCard.Game.Data;
using UnityEngine;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 卡牌品质 → 卡框图。**枚举 → Sprite 引用**，和 <see cref="CardTypeGemSet"/> /
    /// <see cref="TurnCard.Game.Data.IntentIconSet"/> 是同一套思路：改稀有度配色只在资产上拖图，
    /// 不碰代码、不管资源名。
    ///
    /// 放在 <c>Resources/Config/CardFrameSet.asset</c>，运行时由 <see cref="CardView"/> 读取。
    /// 卡框图是 180×216 的整图（和卡面同尺寸），只在**整图模式**下替换 Background 的 sprite；
    /// 部件模式的外框是九宫格切片，不走这里。
    ///
    /// 缺图时的回退：传说 → 稀有 → 精良 → 普通，逐级往下退；
    /// 连普通都没配（或整个资产缺失）就不动预制体里原有的框。
    /// </summary>
    [CreateAssetMenu(menuName = "TurnCard/UI/Card Frame Set", fileName = "CardFrameSet")]
    public sealed class CardFrameSet : ScriptableObject
    {
        [Header("按卡牌品质配卡框（缺图逐级向下回退）")]
        [Tooltip("普通：木框")]
        [SerializeField] private Sprite m_Common;

        [Tooltip("精良：铁框")]
        [SerializeField] private Sprite m_Uncommon;

        [Tooltip("稀有：金框")]
        [SerializeField] private Sprite m_Rare;

        [Tooltip("传说：留空则沿用稀有的框")]
        [SerializeField] private Sprite m_Legendary;

        /// <summary>取某个品质的卡框图；没配就逐级回退，全空返回 null（表示不改）。</summary>
        public Sprite Get(CardQuality quality)
        {
            switch (quality)
            {
                case CardQuality.Legendary:
                    if (m_Legendary != null)
                    {
                        return m_Legendary;
                    }

                    goto case CardQuality.Rare;

                case CardQuality.Rare:
                    if (m_Rare != null)
                    {
                        return m_Rare;
                    }

                    goto case CardQuality.Uncommon;

                case CardQuality.Uncommon:
                    if (m_Uncommon != null)
                    {
                        return m_Uncommon;
                    }

                    goto default;

                default:
                    return m_Common;
            }
        }

        private const string ResourcePath = "Config/CardFrameSet";

        private static CardFrameSet s_Current;

        public static CardFrameSet Current
        {
            get
            {
                if (s_Current == null)
                {
                    s_Current = Resources.Load<CardFrameSet>(ResourcePath);

                    if (s_Current == null)
                    {
                        // 资产缺失时给个空实例，避免每张卡都抛空引用；效果就是所有品质都不换框
                        s_Current = CreateInstance<CardFrameSet>();
                    }
                }

                return s_Current;
            }
        }
    }
}
