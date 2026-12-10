using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 格挡角标的统一摆位：**贴在血条左端**，并且内部宽度够放两位数字。
    ///
    /// 玩家 HUD（goPlayerHud/goArmor）和敌人卡（goArmor）原来都是「角标飘在别处 +
    /// 数字框只有一位数宽」的排法，这里统一收口：
    /// <list type="bullet">
    /// <item>把角标挂到血条节点下，锚在血条左端中点，一半压在血条上、一半探出来；</item>
    /// <item>图标固定 36×36，数字框按两位数字的宽度给（每个数字按字号 0.62 估算）；</item>
    /// <item>整体尺寸跟着字号走，字号变了也不会把数字挤没。</item>
    /// </list>
    /// 幂等：重复调用不会叠加尺寸。
    /// </summary>
    public static class HpArmorBadge
    {
        public const float IconSize = 36f;
        public const float FontSize = 28f;
        /// <summary>数字框两侧留白。</summary>
        private const float TextPadding = 4f;
        /// <summary>SimHei 这类等宽数字的宽度系数（字号 × 系数 ≈ 单个数字宽）。</summary>
        private const float DigitWidthRatio = 0.62f;

        /// <summary>两位数字需要的最小宽度。</summary>
        public static float MinTextWidth => Mathf.Ceil(FontSize * DigitWidthRatio * 2f) + TextPadding * 2f;

        /// <summary>
        /// 把 <paramref name="armorRoot"/> 摆到 <paramref name="hpBar"/> 的左端。
        /// 血条为空时只调整尺寸，不改父节点。
        /// </summary>
        public static void Apply(GameObject armorRoot, TextMeshProUGUI armorText, RectTransform hpBar)
        {
            if (armorRoot == null)
            {
                return;
            }

            var rootRect = armorRoot.transform as RectTransform;
            if (rootRect == null)
            {
                return;
            }

            float height = Mathf.Max(IconSize, hpBar != null ? hpBar.rect.height : IconSize);
            float width = IconSize + MinTextWidth;

            if (hpBar != null && rootRect.parent != hpBar)
            {
                rootRect.SetParent(hpBar, false);
            }

            if (hpBar != null)
            {
                rootRect.anchorMin = new Vector2(0f, 0.5f);
                rootRect.anchorMax = new Vector2(0f, 0.5f);
                rootRect.pivot = new Vector2(0.5f, 0.5f);
                rootRect.anchoredPosition = Vector2.zero;   // 骑在血条左端上
            }

            rootRect.sizeDelta = new Vector2(width, height);
            armorRoot.transform.SetAsLastSibling();          // 压在血条上面

            // 图标：贴左侧，垂直居中
            Transform icon = armorRoot.transform.Find("imgArmorIcon");
            if (icon != null)
            {
                var iconRect = (RectTransform)icon;
                iconRect.anchorMin = new Vector2(0f, 0.5f);
                iconRect.anchorMax = new Vector2(0f, 0.5f);
                iconRect.pivot = new Vector2(0f, 0.5f);
                iconRect.anchoredPosition = new Vector2(2f, 0f);
                iconRect.sizeDelta = new Vector2(IconSize, IconSize);
            }

            // 数字：占满图标右边，字号固定，宽度保证两位数字放得下
            if (armorText != null)
            {
                var textRect = (RectTransform)armorText.transform;
                textRect.anchorMin = new Vector2(0f, 0f);
                textRect.anchorMax = new Vector2(1f, 1f);
                textRect.offsetMin = new Vector2(IconSize + 2f, 0f);
                textRect.offsetMax = new Vector2(-TextPadding, 0f);
                armorText.fontSize = FontSize;
                armorText.enableAutoSizing = false;
                armorText.alignment = TextAlignmentOptions.Center;
                armorText.overflowMode = TextOverflowModes.Overflow;

                var image = armorRoot.GetComponent<Image>();
                if (image != null)
                {
                    image.raycastTarget = false;
                }
            }
        }
    }
}
