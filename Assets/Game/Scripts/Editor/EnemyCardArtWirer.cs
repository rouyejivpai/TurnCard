using System;
using TMPro;
using TurnCard.Game.Data;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace TurnCard.EditorTools
{
    /// <summary>
    /// 把 <c>gen_enemy_card_art.py</c> 出的三张 UI 图接到敌人卡预制体：
    /// goIntent（意图气泡底板）、imgHpBase / imgHpFill（血条），
    /// 并把 3 个缺失的意图图标填进 IntentIconSet。
    ///
    /// 敌人卡现在没有独立卡框节点（立绘 96×128 自带卡框），所以这里不碰 imgFrame。
    /// </summary>
    public static class EnemyCardArtWirer
    {
        private const string PrefabPath = "Assets/Game/Resources/UI/Enemy/EnemyCard.prefab";
        private const string IconSetPath = "Assets/Game/Resources/Config/IntentIconSet.asset";
        private const string ArtDir = "Assets/Game/Art/UI/Enemy/";
        private const string IconDir = "Assets/Game/Resources/Art/UI/enemy/";

        [MenuItem("Tools/TurnCard/应用敌人卡 UI 素材", priority = 216)]
        public static void Apply()
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                SetImage(FindDeep(contents.transform, "goIntent"), "enemy_intent");
                SetImage(FindDeep(contents.transform, "imgHpBase"), "enemy_hp_base");
                SetImage(FindDeep(contents.transform, "imgHpFill"), "enemy_hp_fill");
                PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }

            var iconSet = AssetDatabase.LoadAssetAtPath<IntentIconSet>(IconSetPath);
            if (iconSet == null)
            {
                Debug.LogError("[敌人卡] 找不到 " + IconSetPath);
                return;
            }

            var serialized = new SerializedObject(iconSet);
            SetSprite(serialized, "m_Stun", IconDir + "intent_stun.png");
            SetSprite(serialized, "m_Flip", IconDir + "intent_flip_self.png");
            SetSprite(serialized, "m_ApplyBuff", IconDir + "intent_apply_buff.png");
            SetSprite(serialized, "m_Summon", IconDir + "intent_summon.png");
            serialized.ApplyModifiedPropertiesWithoutUndo();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[敌人卡] 意图气泡 / 血条 / 4 个意图图标已应用");
        }

        private static void SetImage(Transform root, string spriteName)
        {
            if (root == null)
            {
                Debug.LogError("[敌人卡] 预制体缺少节点：" + spriteName);
                return;
            }

            var image = root.GetComponent<Image>();
            if (image == null)
            {
                Debug.LogError("[敌人卡] 节点没有 Image：" + root.name);
                return;
            }

            image.sprite = LoadSprite(ArtDir + spriteName + ".png");
            image.color = Color.white;
            image.type = Image.Type.Simple;
            image.preserveAspect = false;
        }

        private static void SetSprite(SerializedObject serialized, string field, string path)
        {
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null)
            {
                Debug.LogError("[敌人卡] IntentIconSet 缺少字段：" + field);
                return;
            }

            property.objectReferenceValue = LoadSprite(path);
        }

        private static Sprite LoadSprite(string path)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                Debug.LogError("[敌人卡] 素材缺失：" + path);
            }

            return sprite;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name)
            {
                return root;
            }

            foreach (Transform child in root)
            {
                Transform found = FindDeep(child, name);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
