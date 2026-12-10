using System.Collections.Generic;
using TurnCard.Game.Data;
using UnityEditor;
using UnityEngine;

namespace TurnCard.EditorTools
{
    /// <summary>
    /// 重建 <c>Assets/Resources/BattleContent.asset</c> —— 把所有生成目录下的资产重新聚合一份。
    ///
    /// 2026-12 起 **xlsx 那一层已废弃**：<c>Assets/Game/Data/Generated/**</c> 下的 ScriptableObject
    /// 就是唯一数据源，设计者模式直接改这些资产，运行时只读 BattleContent 这一个聚合。
    ///
    /// 什么时候需要跑：
    ///   · 在 Inspector 里手工新增/删除过资产（设计者模式保存时会自己刷新，不用跑）
    ///   · 从别的分支合并进来一批数据资产
    ///
    /// 菜单：Tools/TurnCard/数据/重建 BattleContent
    /// </summary>
    public static class ContentRebuilder
    {
        private const string GeneratedRoot = "Assets/Game/Data/Generated";
        private const string ContentPath = "Assets/Resources/BattleContent.asset";

        [MenuItem("Tools/TurnCard/数据/重建 BattleContent")]
        public static void Rebuild()
        {
            BattleContent content = AssetDatabase.LoadAssetAtPath<BattleContent>(ContentPath);
            if (content == null)
            {
                content = ScriptableObject.CreateInstance<BattleContent>();
                AssetDatabase.CreateAsset(content, ContentPath);
            }

            CardDefinition[] cards = LoadAll<CardDefinition>(GeneratedRoot + "/Cards");
            EnemyDefinition[] enemies = LoadAll<EnemyDefinition>(GeneratedRoot + "/Enemies");
            KeywordDefinition[] keywords = LoadAll<KeywordDefinition>(GeneratedRoot + "/Keywords");
            StarterDeckEntry[] starter = LoadAll<StarterDeckEntry>(GeneratedRoot + "/StarterDeck");
            EnemyIntentDefinition[] intents = LoadAll<EnemyIntentDefinition>(GeneratedRoot + "/EnemyIntents");
            EncounterEntry[] encounters = LoadAll<EncounterEntry>(GeneratedRoot + "/Encounters");
            BuffDefinition[] buffs = LoadAll<BuffDefinition>(GeneratedRoot + "/Buffs");

            content.SetContent(cards, enemies, keywords, starter, intents, encounters, buffs);
            EditorUtility.SetDirty(content);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[数据] BattleContent 已重建：卡牌 " + cards.Length +
                      " / 敌人 " + enemies.Length +
                      " / 关键词 " + keywords.Length +
                      " / 初始卡组 " + starter.Length +
                      " / 怪物意图 " + intents.Length +
                      " / 遭遇 " + encounters.Length +
                      " / Buff " + buffs.Length);
        }

        private static T[] LoadAll<T>(string folder) where T : Object
        {
            if (!AssetDatabase.IsValidFolder(folder))
            {
                return new T[0];
            }

            string[] guids = AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { folder });
            var assets = new List<T>(guids.Length);
            foreach (string guid in guids)
            {
                T asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null)
                {
                    assets.Add(asset);
                }
            }

            assets.Sort((a, b) => string.CompareOrdinal(
                AssetDatabase.GetAssetPath(a), AssetDatabase.GetAssetPath(b)));
            return assets.ToArray();
        }
    }
}
