using UnityEngine;
using UnityEngine.UI;
using TurnCard.UIBind;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 生成的窗口脚本。InitComponents 里的绑定由 UIBind 自动维护，不要手改标记区域。
    /// 结构与 UIBind 的 WindowComponentTemplate 一致；基类在 DesignerScreen.cs 里声明。
    /// </summary>
    public partial class DesignerScreen
    {
        #region (禁止编辑)自动生成变量
        // HashCode:1136
        protected UnityEngine.RectTransform goPanel;
        protected TMPro.TextMeshProUGUI txtTitle;
        protected TMPro.TextMeshProUGUI txtSubtitle;
        protected TMPro.TextMeshProUGUI txtStatus;
        protected UnityEngine.UI.Button btnTabCards;
        protected UnityEngine.UI.Button btnTabEnemies;
        protected UnityEngine.UI.ScrollRect scrollList;
        protected UnityEngine.RectTransform goListContent;
        protected UnityEngine.UI.Button btnItemTemplate;
        protected UnityEngine.UI.ScrollRect scrollEdit;
        protected UnityEngine.RectTransform goEditContent;
        protected UnityEngine.RectTransform goRowTemplate;
        protected UnityEngine.UI.Button btnSave;
        protected UnityEngine.UI.Button btnClose;
        #endregion (禁止编辑)自动生成变量

        protected override void OnCreate()
        {
            InitComponents();
        }

        private void InitComponents()
        {
            UIBindMono quickUI = RectTransform.GetComponent<UIBindMono>();

            #region (禁止编辑)自动生成绑定
            goPanel = quickUI.UIObjectsArray[0] as UnityEngine.RectTransform;
            txtTitle = quickUI.UIObjectsArray[1] as TMPro.TextMeshProUGUI;
            txtSubtitle = quickUI.UIObjectsArray[2] as TMPro.TextMeshProUGUI;
            txtStatus = quickUI.UIObjectsArray[3] as TMPro.TextMeshProUGUI;
            btnTabCards = quickUI.UIObjectsArray[4] as UnityEngine.UI.Button;
            btnTabEnemies = quickUI.UIObjectsArray[5] as UnityEngine.UI.Button;
            scrollList = quickUI.UIObjectsArray[6] as UnityEngine.UI.ScrollRect;
            goListContent = quickUI.UIObjectsArray[7] as UnityEngine.RectTransform;
            btnItemTemplate = quickUI.UIObjectsArray[8] as UnityEngine.UI.Button;
            scrollEdit = quickUI.UIObjectsArray[9] as UnityEngine.UI.ScrollRect;
            goEditContent = quickUI.UIObjectsArray[10] as UnityEngine.RectTransform;
            goRowTemplate = quickUI.UIObjectsArray[11] as UnityEngine.RectTransform;
            btnSave = quickUI.UIObjectsArray[12] as UnityEngine.UI.Button;
            btnClose = quickUI.UIObjectsArray[13] as UnityEngine.UI.Button;
            #endregion (禁止编辑)自动生成绑定
        }
    }
}
