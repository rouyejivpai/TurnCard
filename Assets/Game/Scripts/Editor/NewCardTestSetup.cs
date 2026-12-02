using UnityEditor;
using UnityEngine;

namespace TurnCard.EditorTools
{
    /// <summary>
    /// 测试开关：开启后，编辑器里每场战斗的初始手牌都会替换成
    /// 策略卡包的四张牌（35–38），方便直接手动验收。
    ///
    /// 只影响编辑器播放；玩家构建里没有这段代码。
    /// </summary>
    public static class NewCardTestSetup
    {
        /// <summary>BattleForm 在开局时读取这个 EditorPrefs 键。</summary>
        public const string OpeningHandPrefKey = "TurnCard.TestOpeningHand";

        private const string MenuPath = "Tools/TurnCard/测试/新卡初始手牌";

        [MenuItem(MenuPath, priority = 301)]
        private static void Toggle()
        {
            bool enabled = !EditorPrefs.GetBool(OpeningHandPrefKey, false);
            EditorPrefs.SetBool(OpeningHandPrefKey, enabled);

            Debug.Log(enabled
                ? "[新卡测试] 已开启：每场战斗的初始手牌替换为 35,36,37,38"
                : "[新卡测试] 已关闭：恢复正常开局抽牌");
        }

        [MenuItem(MenuPath, true)]
        private static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, EditorPrefs.GetBool(OpeningHandPrefKey, false));
            return true;
        }
    }
}
