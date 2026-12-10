using System;
using System.Collections.Generic;
using TMPro;
using TurnCard.UIBind;
using UnityEngine;
using UnityEngine.UI;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 流程类的简单界面：标题 + 副标题 + 一列按钮。
    /// 主菜单、地图、营地、结算都复用它。
    ///
    /// 结构与坐标来自预制体 <c>Resources/UI/Flow/MenuScreenWindow</c>（UIBind 绑定），
    /// 按钮由预制体里的 <c>btnTemplate</c> 克隆出来 —— 改样式只改预制体，不需要动代码。
    /// </summary>
    public partial class MenuScreen : UIBindWindow
    {
        /// <summary>预制体路径（Resources 下，无扩展名）。</summary>
        public const string ResourcePath = "UI/Flow/MenuScreenWindow";

        /// <summary>
        /// 火堆专用预制体：外观（背景 / 木牌）独立，
        /// 改它不会影响主菜单、地图、结算。
        /// 由菜单 Tools/TurnCard/生成商店火堆界面预制体 生成。
        /// </summary>
        public const string RestResourcePath = "UI/Flow/Rest/RestScreenWindow";

        /// <summary>
        /// 火堆专用预制体是否真的能用：必须存在，而且挂了 <c>UIBindMono</c>。
        /// 少了绑定组件的预制体打开后字段全 null，宁可退回共用界面。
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

        private readonly List<GameObject> m_Buttons = new List<GameObject>();

        /// <summary>主菜单的像素标题图；未使用时为 null，文字标题照常显示。</summary>
        private Image m_TitleImage;

        protected override void OnShow()
        {
            // 预制体里的字体是生成当时写进去的，这里统一成当前全局字体（像素字 + 回退链）
            UiFactory.EnsureFont(transform);
        }

        public void SetTitle(string text)
        {
            // 切回文字标题时把标题图收起来（地图 / 火堆 / 结算这些界面不用图）
            if (m_TitleImage != null)
            {
                m_TitleImage.gameObject.SetActive(false);
            }

            if (txtTitle != null)
            {
                txtTitle.enabled = true;
                txtTitle.text = text;
            }
        }

        /// <summary>
        /// 用一张像素标题图替换文字标题（主菜单用）。资源缺失时保留文字标题，不报错。
        /// 图按原宽高比塞进 1100×371 的框里，副标题和按钮随之下移，避免和标题图压在一起。
        /// </summary>
        public void SetTitleImage(string resourcePath)
        {
            Sprite sprite = Resources.Load<Sprite>(resourcePath);
            if (sprite == null)
            {
                Debug.LogWarning("[MenuScreen] 找不到标题图，保留文字标题：" + resourcePath);
                return;
            }

            if (m_TitleImage == null)
            {
                m_TitleImage = CreateTitleImage();
            }

            m_TitleImage.sprite = sprite;
            m_TitleImage.gameObject.SetActive(true);

            if (txtTitle != null)
            {
                txtTitle.enabled = false;
            }

            if (txtSubtitle != null)
            {
                Vector2 pos = txtSubtitle.rectTransform.anchoredPosition;
                txtSubtitle.rectTransform.anchoredPosition = new Vector2(pos.x, TitleImageSubtitleY);
            }

            // 标题图比原来的一行文字高得多，按钮块整体下移，别把副标题顶掉
            if (goButtons != null)
            {
                Vector2 pos = goButtons.anchoredPosition;
                goButtons.anchoredPosition = new Vector2(pos.x, TitleImageButtonsY);
            }
        }

        // 按 1920×1080 量的版式：标题图框 960×324（原图约 3:1），副标题压在图下、
        // 按钮块落在 menu_bg 中间那块金框空面板里（面板 464..1455 × 402..985）
        private const float TitleImageY = -178f;
        private const float TitleImageWidth = 960f;
        private const float TitleImageHeight = 324f;
        private const float TitleImageSubtitleY = -366f;
        private const float TitleImageButtonsY = -154f;

        private Image CreateTitleImage()
        {
            RectTransform reference = txtTitle != null ? txtTitle.rectTransform : (RectTransform)transform;

            var go = new GameObject("imgTitleLogo", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(reference.parent, false);
            rect.anchorMin = reference.anchorMin;
            rect.anchorMax = reference.anchorMax;
            rect.pivot = reference.pivot;
            rect.anchoredPosition = new Vector2(reference.anchoredPosition.x, TitleImageY);
            rect.sizeDelta = new Vector2(TitleImageWidth, TitleImageHeight);

            var image = go.GetComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        public void SetSubtitle(string text)
        {
            if (txtSubtitle == null)
            {
                return;
            }

            // 之前被 HideSubtitle 关掉过的话要重新打开（界面实例可能被复用）
            txtSubtitle.gameObject.SetActive(true);
            txtSubtitle.text = text;

            if (m_HeaderScrim != null)
            {
                LayoutHeaderScrim();
            }
        }

        /// <summary>结算页顶部压暗条：背景图花纹很密时，保证标题/副标题仍然读得清。</summary>
        private RectTransform m_HeaderScrim;

        public void EnableHeaderScrim(float alpha = 0.62f)
        {
            if (txtSubtitle == null && txtTitle == null)
            {
                return;
            }

            if (m_HeaderScrim == null)
            {
                RectTransform reference = (RectTransform)txtSubtitle.transform;
                var go = new GameObject("imgHeaderScrim", typeof(RectTransform), typeof(Image));
                m_HeaderScrim = (RectTransform)go.transform;
                m_HeaderScrim.SetParent(reference.parent, false);
                m_HeaderScrim.SetSiblingIndex(Mathf.Max(0, reference.GetSiblingIndex() - 1));

                var image = go.GetComponent<Image>();
                image.color = new Color(0f, 0f, 0f, Mathf.Clamp01(alpha));
                image.raycastTarget = false;

                LayoutHeaderScrim();
            }
            else
            {
                m_HeaderScrim.GetComponent<Image>().color = new Color(0f, 0f, 0f, Mathf.Clamp01(alpha));
                m_HeaderScrim.gameObject.SetActive(true);
            }
        }

        private void LayoutHeaderScrim()
        {
            if (m_HeaderScrim == null)
            {
                return;
            }

            // 以标题 + 副标题的版面为准，四周留点边，横向铺满
            float top = txtTitle != null ? txtTitle.rectTransform.anchoredPosition.y : 0f;
            float bottom = txtSubtitle != null ? txtSubtitle.rectTransform.anchoredPosition.y : -120f;
            float width = 1400f;

            m_HeaderScrim.anchorMin = new Vector2(0.5f, 1f);
            m_HeaderScrim.anchorMax = new Vector2(0.5f, 1f);
            m_HeaderScrim.pivot = new Vector2(0.5f, 0.5f);
            m_HeaderScrim.anchoredPosition = new Vector2(0f, (top + bottom) * 0.5f);
            m_HeaderScrim.sizeDelta = new Vector2(width, Mathf.Abs(top - bottom) + 120f);
        }

        /// <summary>
        /// 整行副标题隐藏（主菜单不需要那行说明）。
        /// 和「设为空字符串」不同：空串仍占着 RectTransform，排版上会留一条空隙。
        /// </summary>
        public void HideSubtitle()
        {
            if (txtSubtitle != null)
            {
                txtSubtitle.text = string.Empty;
                txtSubtitle.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// 给整个界面换一张背景图（火堆用）。
        ///
        /// 根节点本来是一块纯色 Image，只换 sprite。**不调用就还是纯色**，
        /// 主菜单 / 地图 / 结算这些复用同一个界面的地方不受影响。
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
                Debug.LogWarning("[MenuScreen] 背景图缺失，保持纯色：" + resourcePath);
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

        private const string DefaultTitlePlaquePath = "Art/UI/Service/plaque_title";
        private RectTransform m_TitlePlaque;

        /// <summary>标题换成木牌底（火堆用）；牌上不带字，字仍是 TMP。</summary>
        public void EnableTitlePlaque(string resourcePath = DefaultTitlePlaquePath)
        {
            if (txtTitle == null)
            {
                return;
            }

            Sprite sprite = Resources.Load<Sprite>(resourcePath);
            if (sprite == null)
            {
                Debug.LogWarning("[MenuScreen] 标题木牌缺失，保留纯文字标题：" + resourcePath);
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

        public void ClearButtons()
        {
            foreach (GameObject button in m_Buttons)
            {
                if (button != null)
                {
                    Destroy(button);
                }
            }

            m_Buttons.Clear();
        }

        /// <summary>加一个按钮；interactable 为 false 时显示为不可点。icon 可选，挂在文字左侧。</summary>
        public Button AddButton(string label, Action onClick, bool interactable = true,
            string iconResource = null)
        {
            if (btnTemplate == null)
            {
                Debug.LogError("[MenuScreen] 预制体缺少 btnTemplate，无法加按钮：" + label);
                return null;
            }

            Button button = Instantiate(btnTemplate, goButtons, false);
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

            m_Buttons.Add(button.gameObject);
            return button;
        }
    }
}
