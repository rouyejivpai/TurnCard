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

                    if (!Slice(sheetPath, baseName, problems))
                    {
                        continue;
                    }

                    sheets++;

                    List<Sprite> frames = LoadFrames(sheetPath);
                    if (frames.Count != FrameCount)
                    {
                        problems.AppendLine($"{baseName}：切图后帧数 = {frames.Count}");
                        continue;
                    }

                    string clipPath = Path.Combine(dir, baseName + "_Loop.anim").Replace('\\', '/');
                    BuildClip(clipPath, frames, problems);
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

        private static bool Slice(string sheetPath, string baseName, System.Text.StringBuilder problems)
        {
            var importer = AssetImporter.GetAtPath(sheetPath) as TextureImporter;
            if (importer == null)
            {
                problems.AppendLine($"{sheetPath}：取不到 TextureImporter");
                return false;
            }

            var metas = new SpriteMetaData[FrameCount];
            for (int i = 0; i < FrameCount; i++)
            {
                metas[i] = new SpriteMetaData
                {
                    name = $"{baseName}_{i}",
                    rect = new Rect(i * FrameSize, 0, FrameSize, FrameSize),
                    alignment = 0,
                    pivot = new Vector2(0.5f, 0.5f),
                };
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.spritesheet = metas;
            importer.SaveAndReimport();
            return true;
        }

        private static List<Sprite> LoadFrames(string sheetPath)
        {
            var frames = new List<Sprite>();
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(sheetPath))
            {
                var sprite = asset as Sprite;
                if (sprite != null)
                {
                    frames.Add(sprite);
                }
            }

            frames.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return frames;
        }

        private static void BuildClip(string clipPath, List<Sprite> frames,
            System.Text.StringBuilder problems)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, clipPath);
            }

            clip.ClearCurves();
            clip.frameRate = FrameRate;

            var binding = EditorCurveBinding.PPtrCurve(string.Empty,
                typeof(UnityEngine.UI.Image), "m_Sprite");
            var keys = new ObjectReferenceKeyframe[frames.Count];
            for (int i = 0; i < frames.Count; i++)
            {
                keys[i] = new ObjectReferenceKeyframe
                {
                    time = i / FrameRate,
                    value = frames[i],
                };
            }

            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            EditorUtility.SetDirty(clip);
            problems.AppendLine($"{Path.GetFileName(clipPath)}：{frames.Count} 帧 @ {FrameRate}fps");
        }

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
