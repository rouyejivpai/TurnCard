using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 鼠标悬停在敌人意图气泡上时，复用关键词说明框显示这条意图的具体内容。
    ///
    /// 用一个专属的 <see cref="KeywordTooltipPanel"/> 容器（不是整张卡能力提示的单例），
    /// 避免「悬停意图」和「悬停敌人卡看被动」互相 Hide。
    /// </summary>
    public sealed class EnemyIntentHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private static KeywordTooltipPanel s_Panel;
        private static Canvas s_PanelCanvas;

        private EnemyCardView m_Card;

        public static void Attach(GameObject target, EnemyCardView card)
        {
            if (target == null || card == null)
            {
                return;
            }

            var hover = target.GetComponent<EnemyIntentHover>();
            if (hover == null)
            {
                hover = target.AddComponent<EnemyIntentHover>();
            }

            hover.m_Card = card;

            // 意图气泡要在最上层吃到射线；图标/文字本身不挡
            Graphic graphic = target.GetComponent<Graphic>();
            if (graphic != null)
            {
                graphic.raycastTarget = true;
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            Show();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            Hide();
        }

        private void OnDisable()
        {
            Hide();
        }

        private void Show()
        {
            if (m_Card == null || !m_Card.TryDescribeCurrentIntent(out TipEntry entry))
            {
                return;
            }

            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null)
            {
                return;
            }

            if (s_Panel == null || s_PanelCanvas != canvas)
            {
                s_PanelCanvas = canvas;
                s_Panel = KeywordTooltipPanel.Create(canvas.transform, "IntentTooltips");
            }

            // 单条内容；面板自己负责左侧/右侧避让与上下夹取
            s_Panel.ShowEntries((RectTransform)transform, new[] { entry });
        }

        private void Hide()
        {
            if (s_Panel != null)
            {
                s_Panel.Hide();
            }
        }
    }
}
