using System.Collections.Generic;
using TurnCard.Game.Battle;
using TurnCard.Game.Data;
using UnityEngine;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 把敌人当前意图翻译成一句具体说明，供意图气泡悬停时复用关键词提示框显示。
    ///
    /// 攻击 / 防御优先用卡面上已经算好的文本（<c>6×2</c>、加了力量后的 <c>9</c>），
    /// 避免和 ViewModel 的第二套公式打架；其它类型直接读意图行 / buff 表。
    /// </summary>
    public static class EnemyIntentText
    {
        private static BattleContent s_Content;

        public static bool TryDescribe(EnemyInstance enemy, string shownValue, out TipEntry entry)
        {
            entry = default;
            if (enemy == null)
            {
                return false;
            }

            EnemyIntentDefinition intent = enemy.CurrentIntent;
            if (intent == null)
            {
                return false;
            }

            string title;
            string body;
            switch (intent.Intent)
            {
                case EnemyIntentType.Attack:
                {
                    string perHit = shownValue ?? string.Empty;
                    int split = perHit.IndexOf('\u00d7');
                    if (split > 0)
                    {
                        perHit = perHit.Substring(0, split).Trim();
                    }

                    if (string.IsNullOrWhiteSpace(perHit))
                    {
                        perHit = Mathf.Max(0, intent.Value).ToString();
                    }

                    int hits = intent.Hits;
                    body = hits > 1
                        ? $"造成 {perHit} 点伤害，攻击 {hits} 次"
                        : $"造成 {perHit} 点伤害";
                    body += AttachedBuff(intent);
                    title = "攻击意图";
                    break;
                }

                case EnemyIntentType.Defend:
                    body = $"获得 {ValueOr(shownValue, intent.Value)} 点护甲";
                    title = "防御意图";
                    break;

                case EnemyIntentType.Buff:
                    body = $"攻击力 +{Mathf.Max(1, intent.Value)}";
                    title = "增益意图";
                    break;

                case EnemyIntentType.Debuff:
                    body = $"使玩家获得 {Mathf.Max(1, intent.Value)} 层易伤";
                    title = "减益意图";
                    break;

                case EnemyIntentType.ApplyBuff:
                {
                    BuffDefinition buff = FindBuff(intent.BuffId);
                    string name = buff != null ? buff.DisplayName : "buff " + intent.BuffId;
                    int stacks = Mathf.Max(1, intent.Value);
                    string verb = intent.BuffTarget == BuffTarget.Player
                        ? "对玩家施加"
                        : intent.BuffTarget == BuffTarget.Self
                            ? "自身获得"
                            : "为全体友方施加";
                    body = $"{verb} {stacks} 层{name}";
                    title = intent.BuffTarget == BuffTarget.Player ? "减益意图" : "增益意图";
                    break;
                }

                case EnemyIntentType.Heal:
                {
                    int amount = Mathf.Max(1, intent.Value);
                    body = intent.BuffTarget == BuffTarget.AllAllies
                        ? $"为全体友方回复 {amount} 点生命"
                        : $"回复 {amount} 点生命";
                    title = "治疗意图";
                    break;
                }

                case EnemyIntentType.BuffAllies:
                {
                    BuffDefinition buff = FindBuff(intent.BuffId);
                    string name = buff != null ? buff.DisplayName : "buff " + intent.BuffId;
                    body = $"为全体友方施加 {Mathf.Max(1, intent.Value)} 层{name}";
                    title = "强化意图";
                    break;
                }

                case EnemyIntentType.Stun:
                    body = "本回合不行动";
                    title = "晕眩意图";
                    break;

                case EnemyIntentType.FlipSelf:
                    body = "翻到另一面";
                    title = "翻面意图";
                    break;

                case EnemyIntentType.Summon:
                {
                    List<int> candidates = intent.SummonCandidates;
                    string names = BuildEnemyNames(candidates);
                    int count = intent.SummonCount;
                    string suffix = intent.SummonDistinct && count > 1 ? "（不重复）" : string.Empty;
                    body = candidates.Count > 1
                        ? $"从 {names} 中随机召唤 {count} 只{suffix}"
                        : $"召唤 {count} 只{names}";
                    title = "召唤意图";
                    break;
                }

                case EnemyIntentType.Special:
                {
                    // 有些特殊意图的结果要看场上局面：卡面已经算好「逃跑 / +6」，
                    // 悬停文案跟着卡面走，别再说一句「按特殊机制结算」。
                    string shown = shownValue == null ? string.Empty : shownValue.Trim();
                    if (shown == "逃跑")
                    {
                        title = "逃跑意图";
                        body = "场上没有同伴，这一手会直接逃离战斗。";
                        break;
                    }

                    if (shown.StartsWith("+"))
                    {
                        title = "治疗意图";
                        body = $"场上有同伴，回复 {shown.TrimStart('+')} 点生命。";
                        break;
                    }

                    List<KeyValuePair<string, string>> abilities =
                        EnemySpecialAbilities.Describe(enemy.Definition.Id, enemy.Side);
                    var specials = abilities.FindAll(pair => pair.Key.Contains("特殊意图"));
                    if (specials.Count > 0)
                    {
                        int index = Mathf.Clamp(intent.Value - 1, 0, specials.Count - 1);
                        title = specials[index].Key;
                        body = specials[index].Value;
                    }
                    else
                    {
                        title = "特殊意图";
                        body = "按敌人的特殊机制结算。";
                    }

                    break;
                }

                default:
                    title = "意图";
                    body = $"数值 {intent.Value}";
                    break;
            }

            // 混合意图：把附加效果串也翻译进悬停文本

            body += EffectsText(intent);

            if (string.IsNullOrWhiteSpace(body))
            {
                return false;
            }

            entry = new TipEntry(title, body);
            return true;
        }

        /// <summary>把附加效果串翻译成「，对玩家施加 2 层易伤，然后翻面」这类文本。</summary>
        private static string EffectsText(EnemyIntentDefinition intent)
        {
            if (string.IsNullOrWhiteSpace(intent.Effects))
            {
                return string.Empty;
            }

            var parts = new List<string>();
            foreach (string raw in intent.Effects.Split(';'))
            {
                string token = raw.Trim();
                if (token.Length == 0)
                {
                    continue;
                }

                string key = token;
                string[] args = System.Array.Empty<string>();
                int colon = token.IndexOf(':');
                if (colon >= 0)
                {
                    key = token.Substring(0, colon).Trim();
                    args = token.Substring(colon + 1).Split(',');
                }

                switch (key.ToLowerInvariant())
                {
                    case "flip_self":
                        parts.Add("然后翻面");
                        break;

                    case "buff":
                    case "buff_self":
                    {
                        int id = args.Length > 0 && int.TryParse(args[0], out int bid) ? bid : 0;
                        int stacks = args.Length > 1 && int.TryParse(args[1], out int st) ? st : 1;
                        string target = args.Length > 3 ? args[3].Trim() : "enemy";
                        BuffDefinition buff = FindBuff(id);
                        string name = buff != null ? buff.DisplayName : "buff " + id;
                        if (target.Equals("player", System.StringComparison.OrdinalIgnoreCase))
                        {
                            parts.Add(IsDebuffBuff(id)
                                ? $"对玩家施加 {stacks} 层{name}"
                                : $"玩家获得 {stacks} 层{name}");
                        }
                        else
                        {
                            parts.Add($"自身获得 {stacks} 层{name}");
                        }
                        break;
                    }

                    case "armor":
                    case "armor_self":
                        parts.Add($"获得 {ArgOr(args, 0, 0)} 点护甲");
                        break;

                    case "damage":
                    case "damage_times":
                        parts.Add($"造成 {ArgOr(args, 0, 0)} 点伤害");
                        break;

                    case "heal":
                        parts.Add($"回复 {ArgOr(args, 0, 0)} 点生命");
                        break;
                }
            }

            return parts.Count == 0 ? string.Empty : "，" + string.Join("，", parts);
        }

        /// <summary>这些 buff 挂到玩家身上算减益（图标用减益、文案用「施加」）。</summary>
        public static bool IsDebuffBuff(int id)
        {
            return id == 1 || id == 3 || id == 29 || id == 30;
        }

        private static int ArgOr(string[] args, int index, int fallback)
        {
            return args.Length > index && int.TryParse(args[index], out int value) ? value : fallback;
        }

        private static string ValueOr(string shown, int fallback)
        {
            return string.IsNullOrWhiteSpace(shown) ? fallback.ToString() : shown.Trim();
        }

        /// <summary>攻击同时附带的 buff（如「造成伤害并 +1 贪婪」）。</summary>
        private static string AttachedBuff(EnemyIntentDefinition intent)
        {
            if (intent.BuffId == 0 ||
                intent.Intent == EnemyIntentType.ApplyBuff ||
                intent.Intent == EnemyIntentType.BuffAllies)
            {
                return string.Empty;
            }

            BuffDefinition buff = FindBuff(intent.BuffId);
            string name = buff != null ? buff.DisplayName : "buff " + intent.BuffId;
            string verb = intent.BuffTarget == BuffTarget.Player
                ? "对玩家施加"
                : intent.BuffTarget == BuffTarget.Self
                    ? "获得"
                    : "为全体友方施加";
            return $"，{verb} {name} ×{intent.BuffStacks}";
        }

        private static string BuildEnemyNames(List<int> ids)
        {
            if (ids == null || ids.Count == 0)
            {
                return "（未配置）";
            }

            var names = new List<string>(ids.Count);
            foreach (int id in ids)
            {
                EnemyDefinition enemy = FindEnemy(id);
                names.Add(enemy != null ? enemy.Front.DisplayName : "敌人 " + id);
            }

            return string.Join(" / ", names);
        }

        private static EnemyDefinition FindEnemy(int id)
        {
            if (id == 0)
            {
                return null;
            }

            if (s_Content == null)
            {
                s_Content = Resources.Load<BattleContent>("BattleContent");
            }

            if (s_Content == null || s_Content.Enemies == null)
            {
                return null;
            }

            foreach (EnemyDefinition enemy in s_Content.Enemies)
            {
                if (enemy != null && enemy.Id == id)
                {
                    return enemy;
                }
            }

            return null;
        }

        private static BuffDefinition FindBuff(int id)
        {
            if (id == 0)
            {
                return null;
            }

            if (s_Content == null)
            {
                s_Content = Resources.Load<BattleContent>("BattleContent");
            }

            if (s_Content == null || s_Content.Buffs == null)
            {
                return null;
            }

            foreach (BuffDefinition buff in s_Content.Buffs)
            {
                if (buff != null && buff.Id == id)
                {
                    return buff;
                }
            }

            return null;
        }
    }
}
