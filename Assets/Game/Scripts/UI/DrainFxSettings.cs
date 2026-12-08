using UnityEngine;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 吸血特效参数。放在 <c>Resources/Config/DrainFxSettings.asset</c>，改数值不用改代码。
    /// 颜色、噪声密度、衰减曲线这类「观感」参数在材质
    /// <c>Resources/UI/Fx/CardDrain.mat</c> / <c>DrainBeam.mat</c> 上调。
    /// </summary>
    [CreateAssetMenu(menuName = "TurnCard/Data/Drain Fx Settings", fileName = "DrainFxSettings")]
    public sealed class DrainFxSettings : ScriptableObject
    {
        private static DrainFxSettings s_Current;
        private static bool s_Loaded;

        [Header("范围")]
        [Tooltip("特效挂点在卡面外扩的像素数；越大雾的范围越大")]
        [SerializeField] private float m_Padding = 28f;

        [Header("强度")]
        [Tooltip("打出时卡面雾的强度")]
        [SerializeField] private float m_MistIntensity = 1.9f;

        [Tooltip("手牌常驻标记的强度")]
        [SerializeField] private float m_MarkIntensity = 1.3f;

        [Tooltip("光束强度")]
        [SerializeField] private float m_BeamIntensity = 1.25f;

        [Tooltip("光束宽度（像素）")]
        [SerializeField] private float m_BeamWidth = 34f;

        [Header("时长（秒）")]
        [Tooltip("卡面雾扫过的时间")]
        [SerializeField] private float m_MistSweep = 0.55f;

        [Tooltip("卡面雾淡出的时间")]
        [SerializeField] private float m_MistFade = 0.6f;

        [Tooltip("光束从血条长到敌卡的时间")]
        [SerializeField] private float m_BeamGrow = 0.34f;

        [Tooltip("光束淡出的时间")]
        [SerializeField] private float m_BeamFade = 0.45f;

        public float Padding => Mathf.Max(0f, m_Padding);
        public float MistIntensity => Mathf.Max(0f, m_MistIntensity);
        public float MarkIntensity => Mathf.Max(0f, m_MarkIntensity);
        public float BeamIntensity => Mathf.Max(0f, m_BeamIntensity);
        public float BeamWidth => Mathf.Max(1f, m_BeamWidth);
        public float MistSweep => Mathf.Max(0.05f, m_MistSweep);
        public float MistFade => Mathf.Max(0.05f, m_MistFade);
        public float BeamGrow => Mathf.Max(0.05f, m_BeamGrow);
        public float BeamFade => Mathf.Max(0.05f, m_BeamFade);

        /// <summary>运行时取配置；资产缺失时用一份内存默认值，不会崩。</summary>
        public static DrainFxSettings Current
        {
            get
            {
                if (!s_Loaded)
                {
                    s_Loaded = true;
                    s_Current = Resources.Load<DrainFxSettings>("Config/DrainFxSettings");
                }

                if (s_Current == null)
                {
                    s_Current = CreateInstance<DrainFxSettings>();
                    s_Current.name = "DrainFxSettings(Default)";
                }

                return s_Current;
            }
        }
    }
}
