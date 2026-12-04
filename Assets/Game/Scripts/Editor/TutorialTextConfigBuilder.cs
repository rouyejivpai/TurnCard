using System.IO;
using TurnCard.Game.UI;
using UnityEditor;
using UnityEngine;

namespace TurnCard.EditorTools
{
    /// <summary>
    /// 新手教程文案配置的生成/重置。
    /// 资源在 <c>Resources/Config/TutorialTextConfig.asset</c>，选中后在 Inspector 里改。
    /// </summary>
    public static class TutorialTextConfigBuilder
    {
        private const string ConfigFolder = "Assets/Game/Resources/Config";
        private const string ConfigPath = ConfigFolder + "/TutorialTextConfig.asset";

        [MenuItem("Tools/TurnCard/生成新手教程文本配置", priority = 216)]
        public static void Build()
        {
            TutorialTextConfig existing =
                AssetDatabase.LoadAssetAtPath<TutorialTextConfig>(ConfigPath);
            if (existing != null)
            {
                Selection.activeObject = existing;
                EditorGUIUtility.PingObject(existing);
                Debug.Log("[教程] 文本配置已存在，已选中：" + ConfigPath);
                return;
            }

            if (!Directory.Exists(ConfigFolder))
            {
                Directory.CreateDirectory(ConfigFolder);
                AssetDatabase.Refresh();
            }

            var config = ScriptableObject.CreateInstance<TutorialTextConfig>();
            config.FillDefaults();
            AssetDatabase.CreateAsset(config, ConfigPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeObject = config;
            EditorGUIUtility.PingObject(config);
            Debug.Log("[教程] 已生成文本配置：" + ConfigPath + "（选中资源即可改文案）");
        }

        [MenuItem("Tools/TurnCard/把新手教程文案重置为默认", priority = 216)]
        public static void ResetToDefaults()
        {
            TutorialTextConfig config =
                AssetDatabase.LoadAssetAtPath<TutorialTextConfig>(ConfigPath);
            if (config == null)
            {
                Build();
                return;
            }

            bool ok = EditorUtility.DisplayDialog(
                "重置新手教程文案",
                "会把配置资源里的标题 / 正文 / 按钮覆盖成代码默认值。\n确定吗？",
                "重置", "取消");
            if (!ok)
            {
                return;
            }

            Undo.RecordObject(config, "Reset Tutorial Text");
            config.FillDefaults();
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            Selection.activeObject = config;
            Debug.Log("[教程] 已把文案重置为默认值：" + ConfigPath);
        }
    }
}
