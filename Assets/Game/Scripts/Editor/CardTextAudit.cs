using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using TurnCard.Game.Data;
using UnityEditor;
using UnityEngine;

namespace TurnCard.EditorTools
{
    /// <summary>
    /// 检查卡面描述里的数字是否和实际数值对得上。
    ///
    /// 规则：描述里的「造成 N 点伤害」「获得 N 点护甲/格挡」应该写成占位符
    /// <c>{damage}</c> / <c>{armor}</c>，由 <see cref="TurnCard.Game.CardText"/> 按当前面实时替换。
    /// 直接写死数字的话，改了 damage/armor 字段后文字不会跟着变（卡牌 14 就是这么对不上的）。
    ///
    /// 菜单：
    ///   Tools/TurnCard/数据/检查卡面数值占位符     只看报告
    ///   Tools/TurnCard/数据/修复卡面数值占位符     把能确定的数字换成占位符
    /// </summary>
    public static class CardTextAudit
    {
        private static readonly Regex NumberDamage = new Regex(@"(\d+)\s*点伤害", RegexOptions.Compiled);
        private static readonly Regex NumberArmor = new Regex(@"(\d+)\s*点(?:护甲|格挡)", RegexOptions.Compiled);

        private sealed class Issue
        {
            public CardDefinition Card;
            public bool Front;
            public string Field;        // 哪个字段写错了
            public string Patch;        // 修好后的描述
            public string Reason;
            public bool AutoFixable;
        }

        [MenuItem("Tools/TurnCard/数据/检查卡面数值占位符", priority = 103)]
        public static void Report()
        {
            List<Issue> issues = Collect();
            if (issues.Count == 0)
            {
                Debug.Log("[卡面校验] 全部卡面的伤害/护甲数字都和字段一致（或已用占位符）。");
                return;
            }

            var sb = new StringBuilder();
            int fixable = 0;
            foreach (Issue issue in issues)
            {
                if (issue.AutoFixable)
                {
                    fixable++;
                }

                sb.AppendLine("· " + issue.Card.Id + "「" + issue.Card.Front.DisplayName + "」" +
                              (issue.Front ? "正面" : "背面") + "：" + issue.Reason);
            }

            sb.AppendLine();
            sb.AppendLine("共 " + issues.Count + " 处，其中 " + fixable + " 处可自动改成占位符。");
            Debug.LogWarning("[卡面校验] 发现数值与描述不一致：\n" + sb);
        }

        [MenuItem("Tools/TurnCard/数据/修复卡面数值占位符", priority = 104)]
        public static void Fix()
        {
            List<Issue> issues = Collect();
            int changed = 0;

            var sb = new StringBuilder();
            foreach (Issue issue in issues)
            {
                if (!issue.AutoFixable)
                {
                    sb.AppendLine("· 需人工确认：" + issue.Card.Id + " " + issue.Reason);
                    continue;
                }

                var serialized = new SerializedObject(issue.Card);
                SerializedProperty prop = serialized.FindProperty(issue.Field);
                if (prop == null)
                {
                    continue;
                }

                prop.stringValue = issue.Patch;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(issue.Card);
                changed++;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[卡面校验] 已把 " + changed + " 处硬编码数字改成占位符。" +
                      (sb.Length > 0 ? "\n以下需要人工确认：\n" + sb : string.Empty));
        }

        // ------------------------------------------------------------------ 扫描

        private static List<Issue> Collect()
        {
            var issues = new List<Issue>();
            var content = Resources.Load<BattleContent>("BattleContent");
            if (content == null)
            {
                Debug.LogError("[卡面校验] 找不到 BattleContent");
                return issues;
            }

            foreach (CardDefinition card in content.Cards)
            {
                if (card == null)
                {
                    continue;
                }

                CheckFace(card, true, card.Front, issues);
                CheckFace(card, false, card.Back, issues);
            }

            return issues;
        }

        private static void CheckFace(CardDefinition card, bool front, CardFace face, List<Issue> issues)
        {
            string description = face.Description;
            if (string.IsNullOrEmpty(description))
            {
                return;
            }

            string effects = face.Effects ?? string.Empty;

            // 已经有占位符的，说明这张牌的数字本来就是动态的（比如「每瞬发 +4」），
            // 不能再拿描述里的数字去替换，否则会把增量当成基础值。
            bool hasDamageToken = description.Contains("{damage}") || description.Contains("{demage}");
            bool hasArmorToken = description.Contains("{armor}");

            // 伤害：描述里写死 N 点伤害（不管当前是否碰巧对得上）
            foreach (Match match in NumberDamage.Matches(description))
            {
                int written = int.Parse(match.Groups[1].Value);
                if (face.Damage <= 0 || hasDamageToken)
                {
                    continue;      // 伤害来自效果串 / 已经有占位符，跳过
                }

                issues.Add(new Issue
                {
                    Card = card,
                    Front = front,
                    Field = front ? "m_FrontDescription" : "m_BackDescription",
                    Patch = ReplaceNth(description, match, "{damage}"),
                    Reason = "描述写死「" + written + " 点伤害」，字段是 " + face.Damage +
                             (written == face.Damage ? "（目前一致，改字段就会对不上）" : "（已不一致）"),
                    AutoFixable = true,
                });
                break;             // 同一面先报一处，改完再跑一次
            }

            // 护甲：只有「字段值 == 效果值」时才敢用 {armor}，否则占位符会显示 0
            int effectArmor = ParseSingle(effects, "armor");
            foreach (Match match in NumberArmor.Matches(description))
            {
                int written = int.Parse(match.Groups[1].Value);
                if (face.Armor <= 0 || hasArmorToken)
                {
                    continue;
                }

                bool safe = effectArmor <= 0 || effectArmor == face.Armor;
                issues.Add(new Issue
                {
                    Card = card,
                    Front = front,
                    Field = front ? "m_FrontDescription" : "m_BackDescription",
                    Patch = safe ? ReplaceNth(description, match, "{armor}") : description,
                    Reason = "描述写死「" + written + " 点护甲/格挡」，字段是 " + face.Armor +
                             (effectArmor > 0 ? "，效果串是 armor:" + effectArmor : string.Empty) +
                             (written == face.Armor ? "（目前一致）" : "（已不一致）") +
                             (safe ? string.Empty : "（效果串与字段不一致，需人工确认）"),
                    AutoFixable = safe,
                });
                break;
            }
        }

        /// <summary>只替换数字本身（保留「点伤害 / 点格挡」这些量词）。</summary>
        private static string ReplaceNth(string text, Match match, string replacement)
        {
            Group digits = match.Groups[1];
            return text.Substring(0, digits.Index) + replacement +
                   text.Substring(digits.Index + digits.Length);
        }

        private static int ParseSingle(string effects, string key)
        {
            if (string.IsNullOrEmpty(effects))
            {
                return 0;
            }

            foreach (string token in effects.Split(';'))
            {
                string entry = token.Trim();
                if (!entry.StartsWith(key + ":"))
                {
                    continue;
                }

                string value = entry.Substring(key.Length + 1);
                int comma = value.IndexOf(',');
                if (comma >= 0)
                {
                    value = value.Substring(0, comma);
                }

                if (int.TryParse(value.Trim(), out int parsed))
                {
                    return parsed;
                }
            }

            return 0;
        }
    }
}
