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

        /// <summary>
        /// 不走动画的序列图（按表名排除）。
        /// 剧团舞者的背面 Dancer_2 是静态立绘，画师没有给序列帧，
        /// 即使目录里有 Dancer_2_sheet 也不该生成 controller，否则背面会「动起来」。
        /// </summary>
        private static readonly System.Collections.Generic.HashSet<string> SkipSheets =
            new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase)
            {
                "Dancer_2",
            };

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

                    if (SkipSheets.Contains(baseName))
                    {
                        continue;   // 这一面是静态立绘，不要生成动画
                    }

                    string clipPath = Path.Combine(dir, baseName + "_Loop.anim").Replace('\\', '/');
                    if (!EnsureClip(sheetPath, baseName, clipPath))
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

        private const int SheetFrameWidth = 96;
        private const int SheetFrameHeight = 128;
        private const int SheetFrameCount = 8;
        private const float SheetFrameDuration = 0.2f;

        /// <summary>
        /// 官方管线只处理 manifest 里的资源；manifest 之外的序列图（哥布林、浮士德、奎霍特等）
        /// 在这里按统一的 8 帧 96×128 补切图并重建 loop clip，几何与官方帧表一致。
        /// </summary>
        private static bool EnsureClip(string sheetPath, string baseName, string clipPath)
        {
            AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (existing != null && FirstFrameWidth(existing) == SheetFrameWidth)
            {
                return true;   // 官方产出的正确 clip，保持不动
            }

            var importer = AssetImporter.GetAtPath(sheetPath) as TextureImporter;
            if (importer == null)
            {
                return false;
            }

            var metas = new SpriteMetaData[SheetFrameCount];
            for (int i = 0; i < SheetFrameCount; i++)
            {
                metas[i] = new SpriteMetaData
                {
                    name = $"{baseName}_{i}",
                    rect = new Rect(i * SheetFrameWidth, 0, SheetFrameWidth, SheetFrameHeight),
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
            if (frames.Count != SheetFrameCount)
            {
                return false;
            }

            AnimationClip clip = existing;
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, clipPath);
            }

            clip.ClearCurves();
            clip.frameRate = 30f;

            var keys = new ObjectReferenceKeyframe[frames.Count + 1];
            for (int i = 0; i < frames.Count; i++)
            {
                keys[i] = new ObjectReferenceKeyframe
                {
                    time = i * SheetFrameDuration,
                    value = frames[i],
                };
            }

            keys[keys.Length - 1] = new ObjectReferenceKeyframe
            {
                time = frames.Count * SheetFrameDuration,
                value = frames[0],
            };

            AnimationUtility.SetObjectReferenceCurve(clip,
                EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite"), keys);
            AnimationUtility.SetObjectReferenceCurve(clip,
                EditorCurveBinding.PPtrCurve(string.Empty, typeof(UnityEngine.UI.Image), "m_Sprite"), keys);

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            settings.startTime = 0f;
            settings.stopTime = frames.Count * SheetFrameDuration;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            EditorUtility.SetDirty(clip);
            return true;
        }

        private static float FirstFrameWidth(AnimationClip clip)
        {
            foreach (EditorCurveBinding binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
            {
                if (binding.type != typeof(UnityEngine.UI.Image))
                {
                    continue;
                }

                ObjectReferenceKeyframe[] curve = AnimationUtility.GetObjectReferenceCurve(clip, binding);
                if (curve != null && curve.Length > 0)
                {
                    var sprite = curve[0].value as Sprite;
                    if (sprite != null)
                    {
                        return sprite.rect.width;
                    }
                }
            }

            return 0f;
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
