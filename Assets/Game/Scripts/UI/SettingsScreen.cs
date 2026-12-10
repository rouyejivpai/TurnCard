using System;
using System.Collections.Generic;
using TMPro;
using TurnCard.UIBind;
using UnityEngine;
using UnityEngine.UI;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 设置界面（模态）：Esc 或主菜单「设置」打开。
    ///
    /// 结构、坐标、按钮样式全部来自预制体 <c>Resources/UI/Flow/SettingsScreenWindow</c>，
    /// 「保存并回主菜单 / 退出」这些行为由开窗方 <see cref="SettingsOverlay"/> 决定。
    /// </summary>
    public partial class SettingsScreen : UIBindWindow
    {
        public const string ResourcePath = "UI/Flow/SettingsScreenWindow";

        private readonly List<GameObject> m_Buttons = new List<GameObject>();

        /// <summary>点「返回游戏」时由开窗方挂上的关闭回调。</summary>
        public Action CloseRequested { get; set; }

        /// <summary>设置面板底图（GPT 出图，410×320 像素风，运行时贴到 goPanel）。</summary>
        private const string PanelArtPath = "Art/UI/Settings/settings_panel";

        protected override void OnShow()
        {
            // 预制体里的字体是生成当时写进去的，这里统一成当前全局字体
            UiFactory.EnsureFont(transform);

            // UIBind 的索引数组是生成快照，缺项时按路径补齐，否则加不出按钮
            EnsureBindings();

            ApplyArt();
        }

        /// <summary>
        /// 绑定兜底：UIBind 快照里偶尔缺项（goButtons / btnTemplate 会是 null），
        /// 这里按节点路径再找一次。拿不到就保持 null，由调用方报错。
        /// </summary>
        private void EnsureBindings()
        {
            if (goButtons == null)
            {
                goButtons = transform.Find("goPanel/goButtons") as RectTransform;
            }

            if (txtTitle == null)
            {
                txtTitle = FindLabel("goPanel/txtTitle");
            }

            if (txtSubtitle == null)
            {
                txtSubtitle = FindLabel("goPanel/txtSubtitle");
            }

            if (btnTemplate == null)
            {
                Transform root = goButtons != null ? (Transform)goButtons : transform;
                Transform found = root.Find("btnTemplate");
                if (found == null)
                {
                    found = transform.Find("btnTemplate");
                }

                if (found != null)
                {
                    btnTemplate = found.GetComponent<Button>();
                }
            }

            // 模板可能被存成禁用状态，克隆前先恢复启用（隐藏交给 HideTemplate）
            if (btnTemplate != null && !btnTemplate.gameObject.activeSelf)
            {
                btnTemplate.gameObject.SetActive(true);
            }
        }

        private TextMeshProUGUI FindLabel(string path)
        {
            Transform node = transform.Find(path);
            return node != null ? node.GetComponent<TextMeshProUGUI>() : null;
        }

        /// <summary>
        /// 贴面板底图并把按钮换成项目通用素材。
        /// 预制体本身不动（UIBind 生成物），全部在运行时赋值。
        /// </summary>
        private void ApplyArt()
        {
            Transform panel = transform.Find("goPanel");
            Image panelImage = panel != null ? panel.GetComponent<Image>() : null;
            if (panelImage != null)
            {
                Sprite sprite = Resources.Load<Sprite>(PanelArtPath);
                if (sprite != null)
                {
                    panelImage.sprite = sprite;
                    panelImage.color = Color.white;
                    panelImage.type = Image.Type.Simple;
                    panelImage.preserveAspect = false;
                    panelImage.raycastTarget = true;
                }
            }

            // 标题/副标题：底图顶部有浮雕花纹，往下让一点并用米色，避免暗色字糊在木纹上
            if (txtTitle != null)
            {
                txtTitle.color = new Color(0.98f, 0.92f, 0.80f);
                txtTitle.rectTransform.anchoredPosition = new Vector2(0f, -92f);
            }

            if (txtSubtitle != null)
            {
                txtSubtitle.color = new Color(0.86f, 0.78f, 0.64f);
                txtSubtitle.rectTransform.anchoredPosition = new Vector2(0f, -152f);
            }

            // goFrame 是预制体里的外框占位，新底图自带金框，隐藏掉避免叠两层边
            Transform frame = transform.Find("goFrame");
            if (frame != null)
            {
                var frameImage = frame.GetComponent<Image>();
                if (frameImage != null)
                {
                    frameImage.enabled = false;
                }
            }

            // 模板本身不显示，但**不能** SetActive(false)：
            // UIBind 是运行时按名字解析绑定，禁用的对象会被跳过，
            // 下次开窗 btnTemplate 就变成 null（实测报「预制体缺少 btnTemplate」）。
            if (btnTemplate != null)
            {
                HideTemplate();
            }
        }

        /// <summary>
        /// 绑定兜底：UIBind 的索引数组偶尔会漏掉节点，这里按路径再找一次。
        /// </summary>
        private void EnsureTemplate()
        {
            if (btnTemplate != null)
            {
                return;
            }

            Transform goButtonsRoot = transform.Find("goPanel/goButtons");
            if (goButtonsRoot == null)
            {
                return;
            }

            Transform found = goButtonsRoot.Find("btnTemplate");
            if (found != null)
            {
                btnTemplate = found.GetComponent<Button>();
            }
        }

        /// <summary>
        /// 隐藏模板：保持 GameObject 启用（否则 UIBind 会丢引用），
        /// 移出列表布局以免占位，并关掉本体与文字的渲染。
        /// </summary>
        private void HideTemplate()
        {
            if (btnTemplate == null)
            {
                return;
            }

            var rect = btnTemplate.transform as RectTransform;
            if (rect != null && rect.parent != transform)
            {
                rect.SetParent(transform, false);
            }

            var image = btnTemplate.GetComponent<Image>();
            if (image != null)
            {
                image.enabled = false;
            }

            foreach (TextMeshProUGUI caption in btnTemplate.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                caption.enabled = false;
            }

            btnTemplate.interactable = false;
        }

        public void SetTitle(string text)
        {
            if (txtTitle != null) txtTitle.text = text;
        }

        public void SetSubtitle(string text)
        {
            if (txtSubtitle != null) txtSubtitle.text = text;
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

        /// <summary>加一个按钮；interactable 为 false 时显示为不可点。</summary>
        public Button AddButton(string label, Action onClick, bool interactable = true)
        {
            EnsureTemplate();
            if (btnTemplate == null)
            {
                Debug.LogError("[设置] 预制体缺少 btnTemplate，无法加按钮：" + label);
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
            }

            SharedButtonSkin.Apply(button);

            if (!interactable)
            {
                if (caption != null) caption.color = new Color(0.45f, 0.47f, 0.52f);
                var image = button.GetComponent<Image>();
                if (image != null) image.color = new Color(0.11f, 0.12f, 0.15f);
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
