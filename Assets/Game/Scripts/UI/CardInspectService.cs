using TurnCard.Game.Battle;
using TurnCard.Game.Data;
using UnityEngine;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 卡牌背面查看服务。所有卡牌共用同一个预览面板（面板由卡牌预制体构成，
    /// 所以样式和真卡完全一致），固定在屏幕右上角显示。
    ///
    /// 关键规则：预览的可见性由这里统一裁决，而不是由各个调用点各自 Hide。
    /// 每次 Show 都记录「所有者 CardView + 卡牌 + 当时的朝向」，之后：
    /// - 所有者被销毁 / 隐藏 / 开始拖动 / 被选中 / 正在飞出 / 正在翻面 → 自动隐藏；
    /// - 卡牌翻到了另一面（预览内容过期）→ 自动隐藏；
    /// - 左键点击任意位置（包括点选卡牌）→ 自动隐藏。
    /// 这样点击、拖拽、出牌、弃牌、列表关闭等路径不需要各写一遍清理逻辑。
    /// </summary>
    public sealed class CardInspectService : MonoBehaviour
    {
        private static CardInspectService s_Instance;
        private static bool s_Creating;

        private CardInspectPanel m_Panel;

        /// <summary>当前预览是谁弹出来的；用于区分「这张牌的预览」和「别的牌的预览」。</summary>
        private CardView m_Owner;

        /// <summary>当前预览对应的卡牌实例。</summary>
        private CardInstance m_Card;

        /// <summary>弹出预览时这张牌的朝向；牌翻了以后预览就过期了。</summary>
        private CardFaceSide m_CardSide;

        private bool m_Sticky;
        private bool m_Visible;

        public bool IsVisible => m_Visible && m_Panel != null && m_Panel.IsVisible;

        public static CardInspectService Ensure(Transform canvas)
        {
            // 正在创建面板时被再次请求（面板里的卡牌也会请求）。直接返回，避免无限套娃。
            if (s_Creating)
            {
                return s_Instance;
            }

            if (s_Instance != null && s_Instance.m_Panel != null)
            {
                return s_Instance;
            }

            if (s_Instance != null)
            {
                Destroy(s_Instance.gameObject);
                s_Instance = null;
            }

            Canvas self = canvas != null ? canvas.GetComponentInParent<Canvas>() : null;
            Transform root = self != null && self.rootCanvas != null
                ? self.rootCanvas.transform
                : canvas;

            var host = new GameObject("CardInspectService", typeof(RectTransform));
            host.transform.SetParent(root, false);

            s_Instance = host.AddComponent<CardInspectService>();

            s_Creating = true;
            try
            {
                s_Instance.m_Panel = CardInspectPanel.Create(root);
            }
            finally
            {
                s_Creating = false;
            }

            return s_Instance;
        }

        /// <summary>
        /// 在卡牌右上角显示它翻面之后的样子。
        /// <paramref name="owner"/> 必须传发起预览的 CardView，之后它失效时预览会跟着消失。
        /// sticky=true 表示右键触发，不因鼠标移出而收起。
        /// </summary>
        public void Show(CardView owner, CardInstance card, RectTransform cardRect, bool sticky)
        {
            if (m_Panel == null || owner == null || card == null || !owner.CanShowInspect)
            {
                return;
            }

            m_Owner = owner;
            m_Card = card;
            m_CardSide = card.Side;
            m_Sticky = sticky;
            m_Visible = true;

            m_Panel.Show(card, cardRect);
        }

        /// <summary>这张牌自己的预览：无论 hover 还是右键，都立即收起。</summary>
        public void Dismiss(CardView owner)
        {
            // owner 为 null 表示全局清理；否则只收自己那一份，避免把别的牌的预览误关掉。
            if (owner != null && !ReferenceEquals(owner, m_Owner))
            {
                return;
            }

            HideAll();
        }

        /// <summary>鼠标移出：只收 transient（hover）预览；右键钉住的不受影响。</summary>
        public void HideIfTransient(CardView owner)
        {
            if (m_Sticky)
            {
                return;
            }

            if (owner != null && !ReferenceEquals(owner, m_Owner))
            {
                return;
            }

            HideAll();
        }

        /// <summary>收起当前预览并清掉所有权记录。</summary>
        public void HideAll()
        {
            m_Owner = null;
            m_Card = null;
            m_Sticky = false;
            m_Visible = false;

            if (m_Panel != null)
            {
                m_Panel.Hide();
            }
        }

        /// <summary>给界面切换 / 战斗结束这类没有特定 CardView 的场合用。</summary>
        public static void DismissAll()
        {
            if (s_Instance != null)
            {
                s_Instance.HideAll();
            }
        }

        private void Update()
        {
            if (!m_Visible)
            {
                return;
            }

            // 任意左键：点选、出牌、拖拽、点按钮，都先收起预览。
            // 右键不在这里处理——右键本身要弹出新的 sticky 预览。
            if (Input.GetMouseButtonDown(0))
            {
                HideAll();
            }
        }

        private void LateUpdate()
        {
            if (!m_Visible)
            {
                return;
            }

            // 兜底：所有者被销毁 / 隐藏 / 进入选中·拖拽·飞出·翻面状态，
            // 或者牌已经翻到另一面，预览都必须马上消失。
            if (!IsStillValid())
            {
                HideAll();
            }
        }

        private bool IsStillValid()
        {
            if (m_Panel == null || m_Owner == null || m_Card == null)
            {
                return false;
            }

            if (!m_Owner.isActiveAndEnabled || !m_Owner.AllowInspect || !m_Owner.CanShowInspect)
            {
                return false;
            }

            // 视图被复用到另一张牌，或牌已经翻面：预览内容已经过期
            if (!ReferenceEquals(m_Owner.Card, m_Card) || m_Card.Side != m_CardSide)
            {
                return false;
            }

            return true;
        }
    }
}
