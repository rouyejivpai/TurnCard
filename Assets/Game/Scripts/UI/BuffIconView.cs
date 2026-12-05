using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// buff 条上的单个图标（预制体 Resources/UI/Battle/BuffIcon 上的脚本）：
    /// 左下是图标，右下角是层数。层数带一圈深色描边，压在图标上也看得清。
    /// </summary>
    public sealed class BuffIconView : MonoBehaviour
    {
        [SerializeField] private Image m_Icon;
        [SerializeField] private TextMeshProUGUI m_Stacks;

        /// <summary>所有层数共用的描边材质（TMP 材质实例只建一次）。</summary>
        private static Material s_StacksMaterial;

        public Image Icon => m_Icon;

        public RectTransform Rect => (RectTransform)transform;

        public void Bind(Sprite sprite, int stacks, Color fallbackColor)
        {
            if (m_Icon != null)
            {
                m_Icon.sprite = sprite;
                m_Icon.color = sprite != null ? Color.white : fallbackColor;
            }

            if (m_Stacks == null)
            {
                return;
            }

            m_Stacks.text = stacks.ToString();
            EnsureStacksMaterial(m_Stacks);
        }

        /// <summary>卡面能力图标：不显示层数。</summary>
        public void BindAbility(Sprite sprite, Color fallbackColor)
        {
            Bind(sprite, 0, fallbackColor);
            if (m_Icon != null)
            {
                m_Icon.preserveAspect = true;
            }

            if (m_Stacks != null)
            {
                m_Stacks.gameObject.SetActive(false);
            }
        }

        private static void EnsureStacksMaterial(TextMeshProUGUI label)
        {
            if (s_StacksMaterial == null && label.font != null && label.font.material != null)
            {
                s_StacksMaterial = new Material(label.font.material);
                s_StacksMaterial.SetFloat("_OutlineWidth", 0.22f);
                s_StacksMaterial.SetColor("_OutlineColor", new Color(0.09f, 0.05f, 0.07f, 1f));
            }

            if (s_StacksMaterial != null)
            {
                label.fontSharedMaterial = s_StacksMaterial;
            }
        }
    }
}
