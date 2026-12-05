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
        // HashCode:8422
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
        protected UnityEngine.UI.Button btnTabPools;
        protected UnityEngine.UI.Button btnAddGroup;
        protected UnityEngine.UI.Button btnAddMember;
        protected UnityEngine.UI.Button btnDeleteGroup;
        protected UnityEngine.RectTransform goMemberTemplate;
        protected UnityEngine.UI.Button btnTabDeck;
        protected UnityEngine.UI.Button btnAddStarter;
        protected UnityEngine.UI.Button btnDeleteStarter;
        protected UnityEngine.RectTransform goStarterPanel;
        protected TMPro.TextMeshProUGUI txtStarterPoolHeader;
        protected UnityEngine.UI.ScrollRect scrollStarterPool;
        protected UnityEngine.RectTransform goStarterPoolContent;
        protected TMPro.TextMeshProUGUI txtStarterDeckHeader;
        protected UnityEngine.UI.ScrollRect scrollStarterDeck;
        protected UnityEngine.RectTransform goStarterDeckContent;
        protected UnityEngine.UI.Button btnTabIntent;
        protected UnityEngine.UI.Button btnAddIntent;
        protected UnityEngine.UI.Button btnDeleteIntent;
        protected UnityEngine.UI.Button btnIntentUp;
        protected UnityEngine.UI.Button btnIntentDown;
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
            btnTabPools = quickUI.UIObjectsArray[14] as UnityEngine.UI.Button;
            btnAddGroup = quickUI.UIObjectsArray[15] as UnityEngine.UI.Button;
            btnAddMember = quickUI.UIObjectsArray[16] as UnityEngine.UI.Button;
            btnDeleteGroup = quickUI.UIObjectsArray[17] as UnityEngine.UI.Button;
            goMemberTemplate = quickUI.UIObjectsArray[18] as UnityEngine.RectTransform;
            btnTabDeck = quickUI.UIObjectsArray[19] as UnityEngine.UI.Button;
            btnAddStarter = quickUI.UIObjectsArray[20] as UnityEngine.UI.Button;
            btnDeleteStarter = quickUI.UIObjectsArray[21] as UnityEngine.UI.Button;
            goStarterPanel = quickUI.UIObjectsArray[22] as UnityEngine.RectTransform;
            txtStarterPoolHeader = quickUI.UIObjectsArray[23] as TMPro.TextMeshProUGUI;
            scrollStarterPool = quickUI.UIObjectsArray[24] as UnityEngine.UI.ScrollRect;
            goStarterPoolContent = quickUI.UIObjectsArray[25] as UnityEngine.RectTransform;
            txtStarterDeckHeader = quickUI.UIObjectsArray[26] as TMPro.TextMeshProUGUI;
            scrollStarterDeck = quickUI.UIObjectsArray[27] as UnityEngine.UI.ScrollRect;
            goStarterDeckContent = quickUI.UIObjectsArray[28] as UnityEngine.RectTransform;
            btnTabIntent = quickUI.UIObjectsArray[29] as UnityEngine.UI.Button;
            btnAddIntent = quickUI.UIObjectsArray[30] as UnityEngine.UI.Button;
            btnDeleteIntent = quickUI.UIObjectsArray[31] as UnityEngine.UI.Button;
            btnIntentUp = quickUI.UIObjectsArray[32] as UnityEngine.UI.Button;
            btnIntentDown = quickUI.UIObjectsArray[33] as UnityEngine.UI.Button;
            #endregion (禁止编辑)自动生成绑定
        }
    }
}
