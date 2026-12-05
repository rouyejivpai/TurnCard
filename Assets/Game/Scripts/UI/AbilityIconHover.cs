using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 卡面能力图标悬停：格式固定为【此面敌人名称】：卡面能力具体描述。
    /// 能力只属于当前面，不参与双生共享。
    /// </summary>
    public sealed class AbilityIconHover : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        private RectTransform m_Anchor;
        private string m_AbilityName;
        private string m_Description;

        public static void Attach(GameObject target, RectTransform anchor,
            string abilityName, string description)
        {
            var hover = target.AddComponent<AbilityIconHover>();
            hover.m_Anchor = anchor;
            hover.m_AbilityName = abilityName;
            hover.m_Description = description;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            Show();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            Hide();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Right)
            {
                Show();
            }
        }

        private void Show()
        {
            if (m_Anchor == null || string.IsNullOrWhiteSpace(m_Description))
            {
                return;
            }

            Canvas canvas = m_Anchor.GetComponentInParent<Canvas>();
            if (canvas == null)
            {
                return;
            }

            var entries = new List<TipEntry>
            {
                new TipEntry("【" + m_AbilityName + "】：", m_Description),
            };

            KeywordTooltipPanel.Ensure(canvas.transform).ShowEntries(m_Anchor, entries);
        }

        private void Hide()
        {
            Canvas canvas = m_Anchor != null ? m_Anchor.GetComponentInParent<Canvas>() : null;
            if (canvas != null)
            {
                KeywordTooltipPanel.Ensure(canvas.transform).Hide();
            }
        }

        private void OnDisable()
        {
            Hide();
        }
    }
}
