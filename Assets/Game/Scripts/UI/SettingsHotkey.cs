using TurnCard.Game.UI.DebugTools;
using UnityEngine;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 全局 Esc：开关设置界面。调试台打开时把 Esc 让给它（它自己会关）。
    /// 用 RuntimeInitializeOnLoadMethod 自动挂载，不需要改场景。
    /// </summary>
    public sealed class SettingsHotkey : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindObjectOfType<SettingsHotkey>() != null)
            {
                return;
            }

            var go = new GameObject("[SettingsHotkey]");
            DontDestroyOnLoad(go);
            go.AddComponent<SettingsHotkey>();
        }

        private void Update()
        {
            if (!Input.GetKeyDown(KeyCode.Escape))
            {
                return;
            }

            DebugConsole console = DebugConsole.Instance;
            if (console != null && console.IsVisible)
            {
                return;
            }

            SettingsOverlay.Toggle();
        }
    }
}
