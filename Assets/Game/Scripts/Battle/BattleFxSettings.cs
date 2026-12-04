using UnityEngine;

namespace TurnCard.Game.Battle
{
    /// <summary>
    /// 战斗表现参数（纯表现层，不影响结算）。
    /// 放在 <c>Resources/Config/BattleFxSettings.asset</c>，改数值不用改代码。
    /// </summary>
    [CreateAssetMenu(menuName = "TurnCard/Data/Battle Fx Settings", fileName = "BattleFxSettings")]
    public sealed class BattleFxSettings : ScriptableObject
    {
        [Header("投射物飞行时间")]
        [Tooltip("箭矢从卡牌飞到敌人的时间（秒）")]
        [SerializeField] private float m_ArrowFlight = 0.20f;

        [Tooltip("炮弹从卡牌飞到敌人的时间（秒）")]
        [SerializeField] private float m_CannonFlight = 0.38f;

        [Header("多段伤害的节奏")]
        [Tooltip("两次伤害表现之间至少间隔多久（秒）。瞬发结算两次时，两发之间会等这么久")]
        [SerializeField] private float m_HitInterval = 0.30f;

        [Tooltip("命中之后额外停顿多久再开始下一发（秒）")]
        [SerializeField] private float m_ImpactHold = 0.08f;

        [Header("出牌节奏")]
        [Tooltip("翻面动画时长（秒）")]
        [SerializeField] private float m_FlipDuration = 0.35f;

        [Tooltip("每段演出之间的喘息间隔（秒）。翻面、火炮、弃牌之间都会等这么久")]
        [SerializeField] private float m_StepGap = 0.15f;

        [Tooltip("弃牌飞向弃牌堆的时长（秒）")]
        [SerializeField] private float m_DiscardDuration = 0.55f;

        [Tooltip("弃牌飞行的弧线高度（像素）")]
        [SerializeField] private float m_DiscardArc = 240f;

        [Tooltip("弃牌前向上弹起的高度（像素）")]
        [SerializeField] private float m_DiscardPop = 8f;

        [Tooltip("多张牌一起弃时的错峰间隔（秒），形成「扫走」的节奏")]
        [SerializeField] private float m_DiscardStagger = 0.04f;

        public float ArrowFlight => Mathf.Max(0.05f, m_ArrowFlight);
        public float CannonFlight => Mathf.Max(0.05f, m_CannonFlight);
        public float HitInterval => Mathf.Max(0f, m_HitInterval);
        public float ImpactHold => Mathf.Max(0f, m_ImpactHold);
        public float FlipDuration => Mathf.Max(0.05f, m_FlipDuration);
        public float StepGap => Mathf.Max(0f, m_StepGap);
        public float DiscardDuration => Mathf.Max(0.1f, m_DiscardDuration);
        public float DiscardArc => Mathf.Max(10f, m_DiscardArc);
        public float DiscardPop => Mathf.Max(0f, m_DiscardPop);
        public float DiscardStagger => Mathf.Max(0f, m_DiscardStagger);

        /// <summary>按卡牌类型取飞行时间。</summary>
        public float FlightFor(bool cannon)
        {
            return cannon ? CannonFlight : ArrowFlight;
        }

        private static BattleFxSettings s_Current;

        private const string ResourcePath = "Config/BattleFxSettings";

        /// <summary>运行时读取；没有配置资产时用一套默认值，保证不会崩。</summary>
        public static BattleFxSettings Current
        {
            get
            {
                if (s_Current == null)
                {
                    s_Current = Resources.Load<BattleFxSettings>(ResourcePath);
                    if (s_Current == null)
                    {
                        s_Current = CreateInstance<BattleFxSettings>();
                    }
                }

                return s_Current;
            }
        }
    }
}
