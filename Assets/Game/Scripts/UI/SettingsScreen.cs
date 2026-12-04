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

        protected override void OnShow()
        {
            // 预制体里的字体是生成当时写进去的，这里统一成当前全局字体
            UiFactory.EnsureFont(transform);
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
