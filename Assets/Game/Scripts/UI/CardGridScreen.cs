using System;
using System.Collections.Generic;
using TMPro;
using TurnCard.Game.Battle;
using TurnCard.Game.Data;
using TurnCard.UIBind;
using UnityEngine;
using UnityEngine.UI;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 卡牌选择界面：把若干张牌按网格摆出来，点哪张就回调哪张。
    /// 奖励三选一、商店货架、营地/商店的删牌都复用它。
    ///
    /// 结构与坐标来自预制体 <c>Resources/UI/Flow/CardGridScreenWindow</c>（UIBind 绑定），
    /// 卡的摆放位置仍由代码按数量算（卡数是运行期才知道的）。
    /// 卡牌用 <see cref="CardView"/> 的真实视图创建，所以悬停看背面、关键词提示、
    /// 右键查看这些行为和手牌完全一致。
    /// </summary>
    public partial class CardGridScreen : UIBindWindow
    {
        /// <summary>预制体路径（Resources 下，无扩展名）。</summary>
        public const string ResourcePath = "UI/Flow/CardGridScreenWindow";

        /// <summary>
        /// 商店专用预制体：外观（背景 / 木牌 / 价格牌）独立，
        /// 改它不会影响奖励三选一和删牌列表。
        /// 由菜单 Tools/TurnCard/生成商店火堆界面预制体 生成。
        /// </summary>
        public const string ShopResourcePath = "UI/Flow/Shop/ShopScreenWindow";

        /// <summary>标题木牌 / 价格牌底板 / 金币图标，商店与火堆共用一套。</summary>
        private const string TitlePlaquePath = "Art/UI/Service/plaque_title";
        private const string BadgePlatePath = "Art/UI/Service/badge_plate";
        private const string CoinIconPath = "Art/UI/Service/icon_coin";

        /// <summary>
        /// 专用预制体是否真的能用：必须存在，而且挂了 <c>UIBindMono</c>。
        ///
        /// 少了绑定组件的预制体打开后所有字段都是 null，会在 AddButton 那里炸，
        /// 所以宁可退回共用界面，也不要打开一个空壳。
        /// </summary>
        public static bool IsUsable(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath))
            {
                return false;
            }

            var prefab = Resources.Load<GameObject>(resourcePath);
            return prefab != null && prefab.GetComponent<UIBindMono>() != null;
        }

        private readonly List<CardView> m_Cards = new List<CardView>();
        private RectTransform m_TitlePlaque;

        protected override void OnShow()
        {
            // 预制体里的字体是生成当时写进去的，这里统一成当前全局字体（像素字 + 回退链）
            UiFactory.EnsureFont(transform);
        }

        /// <summary>三个标签：标题、副标题（可空）、底部提示（可空）。</summary>
        public void SetHeader(string title, string subtitle = null, string hint = null)
        {
            if (txtTitle != null) txtTitle.text = title ?? string.Empty;
            if (txtSubtitle != null) txtSubtitle.text = subtitle ?? string.Empty;
            if (txtHint != null) txtHint.text = hint ?? string.Empty;
        }

        /// <summary>
        /// 给整个界面换一张背景图（商店用）。
        ///
        /// 根节点本来就是一块纯色 Image，这里只换 sprite。**不调用就还是纯色**，
        /// 所以奖励三选一复用同一个界面时不会跟着变。
        /// </summary>
        public void SetBackground(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath))
            {
                return;
            }

            Sprite sprite = Resources.Load<Sprite>(resourcePath);
            if (sprite == null)
            {
                Debug.LogWarning("[CardGridScreen] 背景图缺失，保持纯色：" + resourcePath);
                return;
            }

            var image = GetComponent<Image>();
            if (image == null)
            {
                return;
            }

            image.sprite = sprite;
            image.type = Image.Type.Simple;
            image.color = Color.white;
        }

        /// <summary>
        /// 把卡区整体上移到指定高度（商店用）。
        ///
        /// 商店底图在 63.2% 高度画了展示架横板，卡牌底边要压进板面；
        /// 专用预制体里这个值已经烘好了，兜底路径（用共用预制体）就靠这个方法补。
        /// </summary>
        public void SetCardsAreaY(float y)
        {
            if (goCards == null)
            {
                return;
            }

            Vector2 pos = goCards.anchoredPosition;
            goCards.anchoredPosition = new Vector2(pos.x, y);
        }

        /// <summary>标题换成木牌底（商店 / 火堆用）；文字仍是 TMP，牌上不带字。</summary>
        public void EnableTitlePlaque(string resourcePath = TitlePlaquePath)
        {
            if (txtTitle == null)
            {
                return;
            }

            Sprite sprite = Resources.Load<Sprite>(resourcePath);
            if (sprite == null)
            {
                Debug.LogWarning("[CardGridScreen] 标题木牌缺失，保留纯文字标题：" + resourcePath);
                return;
            }

            if (m_TitlePlaque == null)
            {
                RectTransform parent = (RectTransform)txtTitle.transform.parent;
                m_TitlePlaque = UiFactory.CreateRect(parent, "imgTitlePlaque");

                var image = m_TitlePlaque.gameObject.AddComponent<Image>();
                image.sprite = sprite;
                image.type = Image.Type.Sliced;
                image.raycastTarget = false;

                // 插在标题前面，牌在下、字在上
                m_TitlePlaque.SetSiblingIndex(txtTitle.transform.GetSiblingIndex());
            }
            else
            {
                m_TitlePlaque.GetComponent<Image>().sprite = sprite;
            }

            RectTransform textRect = txtTitle.rectTransform;
            m_TitlePlaque.anchorMin = textRect.anchorMin;
            m_TitlePlaque.anchorMax = textRect.anchorMax;
            m_TitlePlaque.pivot = new Vector2(0.5f, 0.5f);
            m_TitlePlaque.anchoredPosition = textRect.anchoredPosition;
            m_TitlePlaque.sizeDelta = new Vector2(
                Mathf.Clamp(textRect.sizeDelta.x * 0.5f, 360f, 560f), 112f);
            m_TitlePlaque.gameObject.SetActive(true);
        }

        public void ClearCards()
        {
            foreach (CardView card in m_Cards)
            {
                if (card != null)
                {
                    Destroy(card.gameObject);
                }
            }

            m_Cards.Clear();
        }

        /// <summary>
        /// 摆出卡牌网格。columns 为每行几张，click 为点击回调（null 表示只展示不可点）。
        /// badge 可选：给每张牌下方挂一行小字（商店用来标价格），返回空则不挂。
        /// </summary>
        public void ShowCards(IList<CardDefinition> cards, float scale, int columns,
            Action<CardDefinition> click, Func<CardDefinition, string> badge = null)
        {
            ClearCards();
            if (cards == null || cards.Count == 0 || goCards == null)
            {
                return;
            }

            columns = Mathf.Max(1, columns);
            float cardWidth = CardView.CardWidth * scale;
            float cardHeight = CardView.CardHeight * scale;
            const float gapX = 56f;
            const float gapY = 84f;

            int rows = Mathf.CeilToInt(cards.Count / (float)columns);
            float totalHeight = rows * cardHeight + (rows - 1) * gapY;
            float top = totalHeight * 0.5f;

            for (int i = 0; i < cards.Count; i++)
            {
                int row = i / columns;
                int col = i % columns;
                int inRow = Mathf.Min(columns, cards.Count - row * columns);

                float rowWidth = inRow * cardWidth + (inRow - 1) * gapX;
                float left = -rowWidth * 0.5f + cardWidth * 0.5f;

                Vector2 position = new Vector2(
                    left + col * (cardWidth + gapX),
                    top - cardHeight * 0.5f - row * (cardHeight + gapY));

                var instance = new CardInstance(cards[i]);
                CardView view = CardView.Create(goCards, instance, scale);

                // 奖励 / 商店里的卡还不属于玩家：显示时不套用场面 buff
                view.BelongsToPlayer = false;

                view.SetHome(position);
                view.Interactable = click != null;

                // 关键：奖励/商店这类「点一下就拿走」的卡牌必须走 ChoiceMode。
                // 否则 OnPointerClick 里会命中战斗规则 Card.Face.NeedsTarget → 直接 return，
                // 表现得就像「有些选项点不了」（攻击牌基本都中招）。
                view.ChoiceMode = click != null;

                if (badge != null)
                {
                    string label = badge(cards[i]);
                    if (!string.IsNullOrEmpty(label))
                    {
                        AddBadge(view, label, scale);
                    }
                }

                m_Cards.Add(view);

                if (click != null)
                {
                    CardDefinition picked = cards[i];
                    view.Clicked += _ => click(picked);
                }
            }
        }

        /// <summary>卡片下沿挂一枚价格牌；不参与点击，点牌仍然触发购买。</summary>
        private static void AddBadge(CardView view, string text, float scale)
        {
            RectTransform rect = UiFactory.CreateRect(view.Rect, "txtBadge");
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -8f * scale);
            rect.sizeDelta = new Vector2(132f * scale, 38f * scale);

            var bg = rect.gameObject.AddComponent<Image>();
            bg.raycastTarget = false;

            // 有像素木牌就用木牌，缺图仍退回原来的深色条
            Sprite plate = Resources.Load<Sprite>(BadgePlatePath);
            if (plate != null)
            {
                bg.sprite = plate;
                bg.type = Image.Type.Sliced;
                bg.color = Color.white;
            }
            else
            {
                bg.color = new Color(0.09f, 0.06f, 0.05f, 0.92f);
            }

            // 金币图标钉在木牌左端
            Sprite coin = Resources.Load<Sprite>(CoinIconPath);
            if (coin != null)
            {
                RectTransform iconRect = UiFactory.CreateRect(rect, "imgCoin");
                iconRect.anchorMin = new Vector2(0f, 0.5f);
                iconRect.anchorMax = new Vector2(0f, 0.5f);
                iconRect.pivot = new Vector2(0f, 0.5f);
                iconRect.anchoredPosition = new Vector2(7f * scale, 0f);
                iconRect.sizeDelta = new Vector2(26f * scale, 26f * scale);

                var icon = iconRect.gameObject.AddComponent<Image>();
                icon.sprite = coin;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
            }

            // 文字右移让出图标位
            float textOffset = coin != null ? 10f * scale : 0f;
            TextMeshProUGUI label = UiFactory.CreateLabel(rect, "txt", text, 20f * scale,
                new Color(1f, 0.85f, 0.45f), new Vector2(86f * scale, 30f * scale),
                new Vector2(0.5f, 0.5f), new Vector2(textOffset, 0f),
                TextAlignmentOptions.Center);
            label.fontStyle = FontStyles.Bold;
            label.raycastTarget = false;
        }

        /// <summary>底部加一个按钮（克隆预制体里的 btnTemplate）；icon 可选，挂在文字左侧。</summary>
        public Button AddButton(string label, Action onClick, bool interactable = true,
            string iconResource = null)
        {
            return AddButton(label, onClick, interactable, iconResource, false);
        }

        /// <summary>
        /// sharedSkin = true 时用项目通用按钮底图（绿色凹凸 + 悬停金边），
        /// 否则沿用预制体里那个纯色矩形。
        /// </summary>
        public Button AddButton(string label, Action onClick, bool interactable,
            string iconResource, bool sharedSkin)
        {
            if (btnTemplate == null)
            {
                Debug.LogError("[CardGridScreen] 预制体缺少 btnTemplate，无法加按钮：" + label);
                return null;
            }

            Button button = Instantiate(btnTemplate, goBottom, false);
            button.name = "Btn_" + label;
            button.gameObject.SetActive(true);
            button.interactable = interactable;

            TextMeshProUGUI caption = button.GetComponentInChildren<TextMeshProUGUI>(true);
            if (caption != null)
            {
                caption.text = label;
                ButtonIcon.Attach(button.transform, caption, iconResource);
            }

            if (!interactable)
            {
                if (caption != null) caption.color = new Color(0.45f, 0.47f, 0.52f);
                var image = button.GetComponent<Image>();
                if (image != null) image.color = new Color(0.11f, 0.12f, 0.15f);
                ButtonIcon.Dim(button.transform);
            }
            else if (onClick != null)
            {
                button.onClick.AddListener(() => onClick());
            }

            if (sharedSkin)
            {
                SharedButtonSkin.Apply(button);
            }

            return button;
        }
    }
}
