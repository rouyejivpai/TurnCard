using UnityEngine;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 全局游戏设置（目前只有动画速度）。存在 PlayerPrefs，跨启动保留。
    /// 动画速度直接缩放 DOTween 的全局 timeScale，卡牌翻转、特效、飘字都会跟着变快/变慢。
    /// </summary>
    public static class GameSettings
    {
        private const string AnimSpeedKey = "settings.anim_speed";

        /// <summary>可选档位：0.5× / 1× / 1.5× / 2×。</summary>
        private static readonly float[] AnimSpeedSteps = { 0.5f, 1f, 1.5f, 2f };

        private static int s_AnimSpeedIndex = -1;

        public static float AnimSpeed
        {
            get
            {
                EnsureLoaded();
                return AnimSpeedSteps[s_AnimSpeedIndex];
            }
        }

        /// <summary>切到下一档并立即生效。</summary>
        public static void CycleAnimSpeed()
        {
            EnsureLoaded();
            s_AnimSpeedIndex = (s_AnimSpeedIndex + 1) % AnimSpeedSteps.Length;
            PlayerPrefs.SetInt(AnimSpeedKey, s_AnimSpeedIndex);
            PlayerPrefs.Save();
            Apply();
        }

        /// <summary>把当前设置应用到运行时（DOTween 全局速度）。</summary>
        public static void Apply()
        {
            DG.Tweening.DOTween.timeScale = AnimSpeed;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            Apply();
        }

        private static void EnsureLoaded()
        {
            if (s_AnimSpeedIndex >= 0)
            {
                return;
            }

            int saved = PlayerPrefs.GetInt(AnimSpeedKey, 1);
            s_AnimSpeedIndex = Mathf.Clamp(saved, 0, AnimSpeedSteps.Length - 1);
        }
    }
}
