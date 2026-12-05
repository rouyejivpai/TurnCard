using TMPro;
using TurnCard.Game.Run;
using UnityEngine;
using UnityEngine.UI;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 左上角的金币 HUD：钱袋图标 + 当前金币数，垫一块金边暗底。
    /// 战斗窗口在运行时挂上来（预制体是 UIBind 索引绑定，手工加节点会打乱索引）。
    /// </summary>
    public sealed class GoldHud : MonoBehaviour
    {
        private const string IconResourcePath = "Art/UI/Hud/icon_gold";
        private const string PlaqueResourcePath = "Art/UI/Hud/hud_plaque";

        /// <summary>图标四周留白：底板比图标大一圈。</summary>
        private const float Pad = 12f;

        private const float IconSize = 72f;
        private const float TextLeft = 78f;
        private const float TextWidth = 64f;

        private static readonly Color TextColor = new Color(0.98f, 0.81f, 0.42f);

        private TextMeshProUGUI m_Text;
        private int m_ShownGold = int.MinValue;

        /// <summary>在指定父节点下建一个金币 HUD，返回挂载组件。</summary>
        public static GoldHud Attach(RectTransform parent)
        {
            if (parent == null)
            {
                return null;
            }

            var go = new GameObject("GoldHud", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);

            // 让开左上角第一行：那儿有 Stage 名牌，编辑器里还有调试徽标
            rect.anchoredPosition = new Vector2(26f, -110f);
            rect.sizeDelta = new Vector2(TextLeft + TextWidth, IconSize);

            var hud = go.AddComponent<GoldHud>();
            hud.Build();
            return hud;
        }

        private void Build()
        {
            var root = (RectTransform)transform;

            // 底板：舞台两侧是红幕和金柱子，光图标压上去会糊
            Sprite plaqueSprite = Resources.Load<Sprite>(PlaqueResourcePath);
            if (plaqueSprite != null)
            {
                var plaqueGo = new GameObject("plaque", typeof(RectTransform), typeof(Image));
                var plaqueRect = (RectTransform)plaqueGo.transform;
                plaqueRect.SetParent(root, false);
                plaqueRect.anchorMin = new Vector2(0f, 1f);
                plaqueRect.anchorMax = new Vector2(0f, 1f);
                plaqueRect.pivot = new Vector2(0f, 1f);
                plaqueRect.anchoredPosition = new Vector2(-Pad * 0.5f, Pad * 0.5f);
                plaqueRect.sizeDelta = new Vector2(TextLeft + TextWidth + Pad, IconSize + Pad);

                var plaque = plaqueGo.GetComponent<Image>();
                plaque.sprite = plaqueSprite;
                plaque.type = Image.Type.Sliced;
                plaque.raycastTarget = false;
            }

            Sprite iconSprite = Resources.Load<Sprite>(IconResourcePath);
            if (iconSprite == null)
            {
                Debug.LogWarning("[GoldHud] 找不到金币图标：" + IconResourcePath);
            }
            else
            {
                var iconGo = new GameObject("icon", typeof(RectTransform), typeof(Image));
                var iconRect = (RectTransform)iconGo.transform;
                iconRect.SetParent(root, false);
                iconRect.anchorMin = new Vector2(0f, 1f);
                iconRect.anchorMax = new Vector2(0f, 1f);
                iconRect.pivot = new Vector2(0f, 1f);
                iconRect.anchoredPosition = new Vector2(Pad * 0.5f, -Pad * 0.5f);
                iconRect.sizeDelta = new Vector2(IconSize, IconSize);

                var icon = iconGo.GetComponent<Image>();
                icon.sprite = iconSprite;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
            }

            var textGo = new GameObject("txtGold", typeof(RectTransform));
            var textRect = (RectTransform)textGo.transform;
            textRect.SetParent(root, false);
            textRect.anchorMin = new Vector2(0f, 1f);
            textRect.anchorMax = new Vector2(0f, 1f);
            textRect.pivot = new Vector2(0f, 0.5f);
            // 和图标同一条纵向中线，数字才不至于贴着上沿
            textRect.anchoredPosition = new Vector2(TextLeft, -(Pad * 0.5f + IconSize * 0.5f));
            textRect.sizeDelta = new Vector2(TextWidth, IconSize);

            m_Text = textGo.AddComponent<TextMeshProUGUI>();
            m_Text.font = UiFactory.PixelFont != null ? UiFactory.PixelFont : UiFactory.Font;
            m_Text.fontSize = 52f;
            m_Text.color = TextColor;
            m_Text.alignment = TextAlignmentOptions.Center;
            m_Text.enableWordWrapping = false;
            m_Text.overflowMode = TextOverflowModes.Overflow;
            m_Text.raycastTarget = false;

            Refresh(true);
        }

        private void LateUpdate()
        {
            Refresh(false);
        }

        private void Refresh(bool force)
        {
            if (m_Text == null)
            {
                return;
            }

            int gold = RunState.Current.Gold;
            if (!force && gold == m_ShownGold)
            {
                return;
            }

            m_ShownGold = gold;
            m_Text.text = gold.ToString();
        }
    }
}
