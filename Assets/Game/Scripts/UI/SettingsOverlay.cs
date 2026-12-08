using TurnCard.Game.Procedure;
using TurnCard.Game.Run;
using UnityGameFramework.Runtime;
using UnityEngine;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 设置界面的全局开关（模态叠层）。
    ///
    /// 入口有两个：任意界面按 Esc（<see cref="SettingsHotkey"/>）、主菜单的「设置」按钮。
    /// 开窗时按「有没有进行中的一局」决定按钮表：局内多一个「保存并回到主菜单」。
    /// </summary>
    public static class SettingsOverlay
    {
        private static SettingsScreen s_Screen;
        private static UIForm s_Form;

        public static bool IsOpen => s_Screen != null;

        /// <summary>Esc：开着就关，没开就打开（局内显示保存按钮）。</summary>
        public static void Toggle()
        {
            if (IsOpen)
            {
                Close();
                return;
            }

            Open(RunState.HasRun);
        }

        public static void Open(bool inRun)
        {
            if (IsOpen)
            {
                return;
            }

            s_Screen = UIHost.Shared.Open<SettingsScreen>(SettingsScreen.ResourcePath);
            if (s_Screen == null)
            {
                Debug.LogError("[设置] 界面打开失败：" + SettingsScreen.ResourcePath);
                return;
            }

            s_Form = s_Screen.GetComponent<UIForm>();
            s_Screen.CloseRequested = Close;
            BuildContent(s_Screen, inRun);
        }

        public static void Close()
        {
            SettingsScreen screen = s_Screen;
            UIForm form = s_Form;
            s_Screen = null;
            s_Form = null;

            if (form != null)
            {
                UIHost.Shared.Close(form);
            }
            else if (screen != null)
            {
                Object.Destroy(screen.gameObject);
            }
        }

        private static void BuildContent(SettingsScreen screen, bool inRun)
        {
            screen.SetTitle("设置");
            screen.SetSubtitle(inRun
                ? "本局可保存后回到主菜单；退出时也会自动存档"
                : "主菜单 · 随时按 Esc 打开此界面");

            screen.ClearButtons();

            if (inRun)
            {
                screen.AddButton("保存并回到主菜单", SaveAndReturnToMenu);
            }

            screen.AddButton(
                "动画速度：" + GameSettings.AnimSpeed.ToString("0.0") + "×",
                () =>
                {
                    GameSettings.CycleAnimSpeed();
                    BuildContent(screen, inRun);
                });

            screen.AddButton("退出游戏", QuitGame);
            screen.AddButton(inRun ? "返回游戏" : "返回", Close);
        }

        /// <summary>存档 + 丢掉内存里的这一局 + 切回主菜单。</summary>
        private static void SaveAndReturnToMenu()
        {
            RunState run = RunState.Current;
            if (!RunState.HasRun || run == null)
            {
                Close();
                return;
            }

            if (!SaveSystem.SaveRun(run))
            {
                // 保存失败就留在设置界面，别把玩家这一局悄悄丢掉
                Debug.LogError("[设置] 存档失败，未返回主菜单。");
                return;
            }

            RunState.ClearCurrent();
            Close();

            if (!ProcedureRouter.ReturnToMainMenu())
            {
                Debug.LogError("[设置] 没有可用的流程路由，无法回到主菜单。");
            }
        }

        private static void QuitGame()
        {
            // 退出前兜底存一次，避免「直接退出」把整局打水漂
            if (RunState.HasRun)
            {
                SaveSystem.SaveRun(RunState.Current);
            }

            Debug.Log("[设置] 退出游戏。");

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
