using UnityEngine;
using UnityEngine.UI;
using TurnCard.UIBind;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 生成的窗口脚本。InitComponents 里的绑定由 UIBind 自动维护，不要手改标记区域。
    /// 结构与 UIBind 的 WindowComponentTemplate 一致；基类在 DevModeScreen.cs 里声明。
    /// </summary>
    public partial class DevModeScreen
    {
        #region (禁止编辑)自动生成变量
        // HashCode:4327
        protected TMPro.TextMeshProUGUI txtTitle;
        protected TMPro.TextMeshProUGUI txtSubtitle;
        protected TMPro.TextMeshProUGUI txtStepDeck;
        protected TMPro.TextMeshProUGUI txtStepEnemy;
        protected UnityEngine.RectTransform goStageDeck;
        protected UnityEngine.RectTransform goStageEnemy;
        protected UnityEngine.RectTransform goPoolPanel;
        protected TMPro.TextMeshProUGUI txtPoolHeader;
        protected UnityEngine.UI.ScrollRect scrollPool;
        protected UnityEngine.RectTransform goPoolContent;
        protected UnityEngine.RectTransform goDeckPanel;
        protected TMPro.TextMeshProUGUI txtDeckHeader;
        protected UnityEngine.UI.ScrollRect scrollDeck;
        protected UnityEngine.RectTransform goDeckContent;
        protected UnityEngine.RectTransform goEnemyPanel;
        protected TMPro.TextMeshProUGUI txtEnemyHeader;
        protected UnityEngine.UI.ScrollRect scrollEnemy;
        protected UnityEngine.RectTransform goEnemyContent;
        protected UnityEngine.RectTransform goPickPanel;
        protected TMPro.TextMeshProUGUI txtPickHeader;
        protected UnityEngine.UI.ScrollRect scrollPick;
        protected UnityEngine.RectTransform goPickContent;
        protected UnityEngine.UI.Button btnBack;
        protected UnityEngine.UI.Button btnPrev;
        protected UnityEngine.UI.Button btnNext;
        protected TMPro.TextMeshProUGUI txtHint;
        protected UnityEngine.RectTransform goDragLayer;
        protected UnityEngine.UI.Button btnDesigner;
        #endregion (禁止编辑)自动生成变量

        protected override void OnCreate()
        {
            InitComponents();
        }

        private void InitComponents()
        {
            UIBindMono quickUI = RectTransform.GetComponent<UIBindMono>();

            #region (禁止编辑)自动生成绑定
            txtTitle = quickUI.UIObjectsArray[0] as TMPro.TextMeshProUGUI;
            txtSubtitle = quickUI.UIObjectsArray[1] as TMPro.TextMeshProUGUI;
            txtStepDeck = quickUI.UIObjectsArray[2] as TMPro.TextMeshProUGUI;
            txtStepEnemy = quickUI.UIObjectsArray[3] as TMPro.TextMeshProUGUI;
            goStageDeck = quickUI.UIObjectsArray[4] as UnityEngine.RectTransform;
            goStageEnemy = quickUI.UIObjectsArray[5] as UnityEngine.RectTransform;
            goPoolPanel = quickUI.UIObjectsArray[6] as UnityEngine.RectTransform;
            txtPoolHeader = quickUI.UIObjectsArray[7] as TMPro.TextMeshProUGUI;
            scrollPool = quickUI.UIObjectsArray[8] as UnityEngine.UI.ScrollRect;
            goPoolContent = quickUI.UIObjectsArray[9] as UnityEngine.RectTransform;
            goDeckPanel = quickUI.UIObjectsArray[10] as UnityEngine.RectTransform;
            txtDeckHeader = quickUI.UIObjectsArray[11] as TMPro.TextMeshProUGUI;
            scrollDeck = quickUI.UIObjectsArray[12] as UnityEngine.UI.ScrollRect;
            goDeckContent = quickUI.UIObjectsArray[13] as UnityEngine.RectTransform;
            goEnemyPanel = quickUI.UIObjectsArray[14] as UnityEngine.RectTransform;
            txtEnemyHeader = quickUI.UIObjectsArray[15] as TMPro.TextMeshProUGUI;
            scrollEnemy = quickUI.UIObjectsArray[16] as UnityEngine.UI.ScrollRect;
            goEnemyContent = quickUI.UIObjectsArray[17] as UnityEngine.RectTransform;
            goPickPanel = quickUI.UIObjectsArray[18] as UnityEngine.RectTransform;
            txtPickHeader = quickUI.UIObjectsArray[19] as TMPro.TextMeshProUGUI;
            scrollPick = quickUI.UIObjectsArray[20] as UnityEngine.UI.ScrollRect;
            goPickContent = quickUI.UIObjectsArray[21] as UnityEngine.RectTransform;
            btnBack = quickUI.UIObjectsArray[22] as UnityEngine.UI.Button;
            btnPrev = quickUI.UIObjectsArray[23] as UnityEngine.UI.Button;
            btnNext = quickUI.UIObjectsArray[24] as UnityEngine.UI.Button;
            txtHint = quickUI.UIObjectsArray[25] as TMPro.TextMeshProUGUI;
            goDragLayer = quickUI.UIObjectsArray[26] as UnityEngine.RectTransform;
            btnDesigner = quickUI.UIObjectsArray[27] as UnityEngine.UI.Button;
            #endregion (禁止编辑)自动生成绑定
        }
    }
}
