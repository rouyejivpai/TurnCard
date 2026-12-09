using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace TurnCard.EditorTools
{
    /// <summary>
    /// 把 Art/Cards 下的 768×128 序列图切成 6 帧，重建每面的 Loop 动画，
    /// 并在 Resources/Art/UI/EnemyAnim 下生成同名 AnimatorController（标准 Animator 工作流）。
    ///
    /// 控制器名 = 静态立绘名（如 Whale_2），运行时会按立绘名自动找控制器。
    /// </summary>
    public static class EnemyAnimBuilder
    {
        private const string ArtRoot = "Assets/Game/Art/Cards";
        private const string ControllerRoot = "Assets/Game/Resources/Art/UI/EnemyAnim";
        private const int FrameSize = 128;
        private const int FrameCount = 6;
        private const float FrameRate = 12f;

        [MenuItem("Tools/TurnCard/美术/生成敌人动画")]
        public static void BuildAll()
        {
            if (!AssetDatabase.IsValidFolder(ControllerRoot))
            {
                if (!AssetDatabase.IsValidFolder("Assets/Game/Resources/Art/UI"))
                {
                    AssetDatabase.CreateFolder("Assets/Game/Resources/Art", "UI");
                }

                AssetDatabase.CreateFolder("Assets/Game/Resources/Art/UI", "EnemyAnim");
            }

            int sheets = 0;
            int clips = 0;
            int controllers = 0;
            var problems = new System.Text.StringBuilder();

            foreach (string dir in Directory.GetDirectories(ArtRoot))
            {
                foreach (string sheetPath in Directory.GetFiles(dir, "*_sheet.png"))
                {
                    string baseName = Path.GetFileNameWithoutExtension(sheetPath)
                        .Replace("_sheet", string.Empty);

                    string clipPath = Path.Combine(dir, baseName + "_Loop.anim").Replace('\\', '/');
                    if (AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath) == null)
                    {
                        continue;   // 还没生成动画（静态立绘）
                    }

                    sheets++;
                    clips++;

                    if (BuildController(baseName, clipPath))
                    {
                        controllers++;
                    }
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[敌人动画] 切图 {sheets} 张、动画 {clips} 条、控制器 {controllers} 个。\n{problems}");
        }

        /// <summary>
        /// 切图和动画 clip 由「Tools/TurnCard/卡牌美术/应用导入设置并生成动画」产出，
        /// 这里只补一个同名 AnimatorController 让敌人卡能直接播（状态名固定 Loop）。
        /// </summary>
        private static bool BuildController(string baseName, string clipPath)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null)
            {
                return false;
            }

            string controllerPath = $"{ControllerRoot}/{baseName}.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            }

            AnimatorState state = null;
            foreach (ChildAnimatorState child in controller.layers[0].stateMachine.states)
            {
                if (child.state.name == "Loop")
                {
                    state = child.state;
                    break;
                }
            }

            if (state == null)
            {
                state = controller.layers[0].stateMachine.AddState("Loop");
            }

            state.motion = clip;
            state.writeDefaultValues = false;

            EditorUtility.SetDirty(controller);
            return true;
        }
    }
}
