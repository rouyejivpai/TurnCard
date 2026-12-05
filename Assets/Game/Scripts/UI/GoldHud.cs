using TMPro;
using TurnCard.Game.Run;
using UnityEngine;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 金币 HUD：一只钱袋 + 当前金币数（商店 / 战斗界面共用同一个预制体 <c>Resources/UI/GoldPurse</c>）。
    ///
    /// 只负责显示：读 <see cref="RunState.Gold"/>，把数字写进 <c>txtGold</c> / <c>txtGoldShadow</c>。
    /// 数字变化时做一段**快速滚动**再停在真实值，避免金币一下子跳过去。
    /// 动画完全在显示层解决（只改这两个文本），不碰 RunState，也不影响别的界面。
    /// </summary>
    public sealed class GoldHud : MonoBehaviour
    {
        private const string TextNode = "txtGold";
        private const string ShadowNode = "txtGoldShadow";

        [Header("滚动")]
        [Tooltip("最短滚动时长（秒）")]
        [SerializeField] private float m_MinDuration = 0.18f;

        [Tooltip("最长滚动时长（秒）——差值很大时也不会滚太久")]
        [SerializeField] private float m_MaxDuration = 0.55f;

        private TextMeshProUGUI m_Text;
        private TextMeshProUGUI m_Shadow;
        private bool m_Warned;

        // 滚动状态（显示层自己的，不外传）
        private int m_Target;
        private float m_From;
        private float m_AnimTime;
        private float m_AnimDuration;
        private int m_LastRendered = int.MinValue;
        private bool m_Initialized;

        private void OnEnable()
        {
            Resolve();

            // 重新出现时直接对齐真实值，不做动画（否则每次打开界面都在滚）
            m_Initialized = false;
            Refresh();
        }

        private void LateUpdate()
        {
            Refresh();
        }

        private void Resolve()
        {
            if (m_Text == null)
            {
                Transform node = transform.Find(TextNode);
                m_Text = node != null ? node.GetComponent<TextMeshProUGUI>() : null;
            }

            if (m_Shadow == null)
            {
                Transform node = transform.Find(ShadowNode);
                m_Shadow = node != null ? node.GetComponent<TextMeshProUGUI>() : null;
            }

            if (m_Text == null && !m_Warned)
            {
                m_Warned = true;
                Debug.LogWarning("[GoldHud] 预制体里缺少 " + TextNode + " 节点");
            }
        }

        private void Refresh()
        {
            if (m_Text == null)
            {
                return;
            }

            // 主菜单、载入中这类还没有局内数据的时机会读不到 Current
            RunState run = RunState.Current;
            if (run == null)
            {
                return;
            }

            int gold = run.Gold;

            // 第一次显示：直接给真值，不滚动
            if (!m_Initialized)
            {
                m_Initialized = true;
                m_Target = gold;
                m_From = gold;
                m_AnimTime = 0f;
                m_AnimDuration = 0f;
                Render(gold);
                return;
            }

            // 目标变了：从**当前显示值**滚到新目标（中途再变也不会跳）
            if (gold != m_Target)
            {
                m_From = m_LastRendered != int.MinValue ? m_LastRendered : m_Target;
                m_Target = gold;
                m_AnimTime = 0f;
                m_AnimDuration = DurationFor(Mathf.Abs(m_Target - m_From));
            }

            if (m_AnimDuration <= 0f || m_AnimTime >= m_AnimDuration)
            {
                if (m_LastRendered != m_Target)
                {
                    Render(m_Target);
                }

                return;
            }

            m_AnimTime += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(m_AnimTime / m_AnimDuration);

            // ease-out：开头快、尾巴收得干净，看起来像"停下来"而不是"滚到头"
            float eased = 1f - (1f - t) * (1f - t);
            int value = Mathf.RoundToInt(Mathf.Lerp(m_From, m_Target, eased));

            if (t >= 1f)
            {
                value = m_Target;
            }

            Render(value);
        }

        /// <summary>差值越大滚得稍久一点，但夹在上下限之间。</summary>
        private float DurationFor(float delta)
        {
            float byDelta = 0.12f + delta * 0.004f;
            return Mathf.Clamp(byDelta, m_MinDuration, m_MaxDuration);
        }

        private void Render(int value)
        {
            if (value == m_LastRendered)
            {
                return;
            }

            m_LastRendered = value;
            string text = value.ToString();
            m_Text.text = text;

            // 影子是独立的 TMP 节点，得跟着改同一串数字
            if (m_Shadow != null)
            {
                m_Shadow.text = text;
            }
        }
    }
}
