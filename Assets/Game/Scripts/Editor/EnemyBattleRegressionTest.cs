using System;
using System.Collections.Generic;
using System.Text;
using TurnCard.Game.Battle;
using TurnCard.Game.Data;
using UnityEditor;
using UnityEngine;

namespace TurnCard.EditorTools
{
    /// <summary>
    /// 全量模拟战斗回归：把每个敌人、每个遭遇组合都拉进一场自动战斗，打到分出胜负（或到回合上限）。
    ///
    /// 目的不是验证数值平衡，而是抓「这只怪根本没跑起来」的粗错，比如：
    ///   · 意图/触发抛异常
    ///   · 血量、护甲越界（负数、超过上限）
    ///   · 打不死：回合打满、敌人一点血都没掉
    ///   · 双方互不伤害：AI 出牌了、敌人回合也跑了，但谁都没掉血
    ///   · 判胜了却没死干净（Enemies 里还有活着的）
    ///
    /// 菜单：Tools/TurnCard/测试/敌人全量模拟战斗
    /// 代码：EnemyBattleRegressionTest.Run()
    /// </summary>
    public static class EnemyBattleRegressionTest
    {
        private const int MaxRounds = 25;
        private const int MaxCardsPerTurn = 12;
        private const int DeckSize = 20;

        private sealed class Outcome
        {
            public string Label;
            public bool Failed;
            public bool Victory;
            public bool Ended;
            public int Rounds;
            public int PlayerHp;
            public int EnemyHp;
            public int EnemyDamageTaken;
            public int Flips;
            public string Error;
            public string Note;
        }

        [MenuItem("Tools/TurnCard/测试/敌人全量模拟战斗")]
        public static void Run()
        {
            BattleContent content = Resources.Load<BattleContent>("BattleContent");
            if (content == null)
            {
                Debug.LogError("[敌人回归] 找不到 BattleContent");
                return;
            }

            CardDefinition[] deck = BuildDeck(content);
            var results = new List<Outcome>();

            // ① 每只敌人单独打一场
            foreach (EnemyDefinition enemy in content.Enemies)
            {
                if (enemy == null || enemy.Disabled)
                {
                    continue;
                }

                results.Add(Simulate("单只 · " + enemy.Front.DisplayName, new[] { enemy }, deck));
            }

            // ② 每个遭遇组合打一场（覆盖光环、双生、多目标这类交互）
            foreach (var group in GroupEncounters(content))
            {
                string label = "组合#" + group.Key + " · ";
                var names = new List<string>();
                foreach (EnemyDefinition e in group.Value)
                {
                    names.Add(e.Front.DisplayName);
                }

                results.Add(Simulate(label + string.Join("+", names), group.Value.ToArray(), deck));
            }

            Report(results);
        }

        // ------------------------------------------------------------------ 模拟

        private static Outcome Simulate(string label, EnemyDefinition[] lineup, CardDefinition[] deck)
        {
            var outcome = new Outcome { Label = label };

            try
            {
                var state = new BattleState();
                state.Setup(deck, lineup);

                int flips = 0;
                CardFaceSide[] sides = new CardFaceSide[lineup.Length];
                for (int i = 0; i < lineup.Length; i++)
                {
                    sides[i] = CardFaceSide.Front;
                }

                int lastEnemyHp = SumEnemyHp(state);

                while (!state.IsBattleOver && outcome.Rounds < MaxRounds)
                {
                    state.StartPlayerTurn();

                    var tried = new List<CardInstance>();
                    for (int i = 0; i < MaxCardsPerTurn && !state.IsBattleOver; i++)
                    {
                        // 卡牌要求先选一张牌：随便选一张能选的，确认掉，别让模拟卡死
                        if (state.HasPendingChoice)
                        {
                            if (!ResolvePendingChoice(state))
                            {
                                break;
                            }

                            continue;
                        }

                        CardInstance card = BestPlayable(state, tried);
                        if (card == null)
                        {
                            break;
                        }

                        tried.Add(card);
                        EnemyInstance target = FirstAlive(state);
                        PlayResult result = state.PlayCard(card, target, out _, out bool ended);

                        // 出牌的伤害先进「待落地」队列，表现层会逐条提交；
                        // 模拟里没人播动画，得自己排空，否则下一张牌永远返回 Busy。
                        DrainPending(state);

                        if (result == PlayResult.Ok)
                        {
                            tried.Clear();      // 手牌结构变了，重新挑
                        }

                        if (ended || state.IsBattleOver)
                        {
                            break;
                        }
                    }

                    if (state.IsBattleOver)
                    {
                        break;
                    }

                    if (state.HasPendingChoice)
                    {
                        ResolvePendingChoice(state);
                    }

                    // 玩家阶段打掉的也算：胜负常常就在这一阶段定下来
                    int afterCards = SumEnemyHp(state);
                    if (afterCards < lastEnemyHp)
                    {
                        outcome.EnemyDamageTaken += lastEnemyHp - afterCards;
                    }

                    lastEnemyHp = afterCards;

                    state.EndPlayerTurn();
                    state.ResolveEnemyTurn();
                    outcome.Rounds++;

                    AssertRanges(state, outcome);
                    if (outcome.Failed)
                    {
                        return outcome;
                    }

                    // 翻面次数（用来判断「受击翻面」「半血翻面」这些机制有没有触发）
                    for (int i = 0; i < state.Enemies.Count; i++)
                    {
                        EnemyInstance e = state.Enemies[i];
                        if (e.Side != sides[i])
                        {
                            sides[i] = e.Side;
                            flips++;
                        }
                    }

                    int enemyHp = SumEnemyHp(state);
                    if (enemyHp < lastEnemyHp)
                    {
                        outcome.EnemyDamageTaken += lastEnemyHp - enemyHp;
                    }

                    lastEnemyHp = enemyHp;
                }

                outcome.Ended = state.IsBattleOver;
                outcome.Victory = state.IsVictory;
                outcome.PlayerHp = state.PlayerHp;
                outcome.EnemyHp = SumEnemyHp(state);
                outcome.Flips = flips;

                if (outcome.Victory)
                {
                    foreach (EnemyInstance e in state.Enemies)
                    {
                        if (e != null && !e.IsDead)
                        {
                            outcome.Failed = true;
                            outcome.Note = "判胜了但还有活着的敌人：" + e.Form.DisplayName;
                            return outcome;
                        }
                    }
                }

                if (!outcome.Ended)
                {
                    if (outcome.EnemyDamageTaken == 0)
                    {
                        outcome.Failed = true;
                        outcome.Note = "打满 " + MaxRounds + " 回合敌人一点血没掉（疑似打不动/免疫）";
                    }
                    else if (outcome.PlayerHp >= BattleState.PlayerMaxHp && flips == 0)
                    {
                        outcome.Failed = true;
                        outcome.Note = "双方都没掉血、也没翻过面（意图可能没执行）";
                    }
                    else
                    {
                        outcome.Note = "回合上限内没分出胜负";
                    }
                }
            }
            catch (Exception ex)
            {
                outcome.Failed = true;
                string stack = ex.StackTrace ?? string.Empty;
                int cut = stack.IndexOf('\n');
                outcome.Error = ex.GetType().Name + ": " + ex.Message +
                                (cut > 0 ? " @" + stack.Substring(0, cut).Trim() : string.Empty);
            }

            return outcome;
        }

        private static void AssertRanges(BattleState state, Outcome outcome)
        {
            if (state.PlayerHp < 0 || state.PlayerHp > BattleState.PlayerMaxHp)
            {
                outcome.Failed = true;
                outcome.Note = "玩家血量越界 " + state.PlayerHp;
                return;
            }

            foreach (EnemyInstance e in state.Enemies)
            {
                if (e == null)
                {
                    continue;
                }

                // 共享血条/翻面继承会让血量高于「当前形态」的上限（例如贤者 40 → 树 50），
                // 所以上界取两面的最大值，不是当前形态的 MaxHp。
                int upper = Mathf.Max(e.Definition.Front.MaxHp, e.Definition.Back.MaxHp);
                if (e.Hp < 0 || e.Hp > upper)
                {
                    outcome.Failed = true;
                    outcome.Note = e.Form.DisplayName + " 血量越界 " + e.Hp + "/" + upper;
                    return;
                }

                if (e.Armor < 0)
                {
                    outcome.Failed = true;
                    outcome.Note = e.Form.DisplayName + " 护甲为负 " + e.Armor;
                    return;
                }
            }
        }

        /// <summary>排空「待落地」伤害队列（模拟里没有表现层逐条提交）。</summary>
        private static void DrainPending(BattleState state)
        {
            int guard = 0;
            while (state.PendingHits.Count > 0 && guard++ < 200)
            {
                if (!state.CommitNextHit())
                {
                    break;
                }
            }
        }

        private static CardInstance FirstPlayable(BattleState state)
        {
            foreach (CardInstance card in state.Hand)
            {
                if (card != null && card.Face.Cost <= state.Energy)
                {
                    return card;
                }
            }

            return null;
        }

        /// <summary>挑一张这个回合还没试过的、打得起的牌，优先伤害高的。</summary>
        private static CardInstance BestPlayable(BattleState state, List<CardInstance> tried)
        {
            CardInstance best = null;
            int bestScore = int.MinValue;

            foreach (CardInstance card in state.Hand)
            {
                if (card == null || tried.Contains(card) || card.Face.Cost > state.Energy)
                {
                    continue;
                }

                int score = card.Face.Damage * 2 + card.Face.Armor;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = card;
                }
            }

            return best;
        }

        /// <summary>卡牌要求选牌时：选一张能选的并确认，确认不了就放弃这回合。</summary>
        private static bool ResolvePendingChoice(BattleState state)
        {
            foreach (CardInstance card in state.Hand)
            {
                if (card != null && state.CanSelectForChoice(card) && state.SelectForChoice(card))
                {
                    return state.ConfirmChoice();
                }
            }

            return false;
        }

        private static EnemyInstance FirstAlive(BattleState state)
        {
            foreach (EnemyInstance e in state.Enemies)
            {
                if (e != null && !e.IsDead)
                {
                    return e;
                }
            }

            return null;
        }

        private static int SumEnemyHp(BattleState state)
        {
            int total = 0;
            foreach (EnemyInstance e in state.Enemies)
            {
                if (e != null && !e.IsDead)
                {
                    total += e.Hp;
                }
            }

            return total;
        }

        // ------------------------------------------------------------------ 数据

        /// <summary>
        /// 测试牌组：挑便宜、不要选牌、能直接打出去伤害/护甲的牌，
        /// 避免模拟卡在「需要玩家选一张牌」的交互上。
        /// </summary>
        private static CardDefinition[] BuildDeck(BattleContent content)
        {
            var deck = new List<CardDefinition>();
            foreach (CardDefinition card in content.Cards)
            {
                if (card == null || deck.Count >= DeckSize)
                {
                    continue;
                }

                CardFace face = card.Front;
                if (face.Cost < 0 || face.Cost > 2)
                {
                    continue;
                }

                string effects = face.Effects ?? string.Empty;
                if (effects.Contains("choice") || effects.Contains("choose"))
                {
                    continue;
                }

                if (face.Damage <= 0 && face.Armor <= 0 && effects.IndexOf("damage", StringComparison.Ordinal) < 0 &&
                    effects.IndexOf("armor", StringComparison.Ordinal) < 0 && effects.IndexOf("buff", StringComparison.Ordinal) < 0)
                {
                    continue;
                }

                deck.Add(card);
            }

            if (deck.Count == 0)
            {
                // 兜底：直接拿前几张
                for (int i = 0; i < content.Cards.Length && deck.Count < DeckSize; i++)
                {
                    deck.Add(content.Cards[i]);
                }
            }

            return deck.ToArray();
        }

        private static Dictionary<int, List<EnemyDefinition>> GroupEncounters(BattleContent content)
        {
            var map = new Dictionary<int, List<int>>();
            foreach (EncounterEntry entry in content.Encounters)
            {
                if (entry == null)
                {
                    continue;
                }

                if (!map.TryGetValue(entry.Group, out List<int> ids))
                {
                    ids = new List<int>();
                    map[entry.Group] = ids;
                }

                ids.Add(entry.EnemyId);
            }

            var result = new Dictionary<int, List<EnemyDefinition>>();
            foreach (var pair in map)
            {
                EnemyDefinition[] lineup = TurnCard.Game.Run.EncounterResolver.Resolve(content, pair.Value);
                if (lineup != null && lineup.Length > 0)
                {
                    result[pair.Key] = new List<EnemyDefinition>(lineup);
                }
            }

            return result;
        }

        // ------------------------------------------------------------------ 报告

        private static void Report(List<Outcome> results)
        {
            var sb = new StringBuilder();
            int failed = 0;
            int warned = 0;

            sb.AppendLine("[敌人回归] 共 " + results.Count + " 场模拟（单只 + 组合）");

            foreach (Outcome r in results)
            {
                string status;
                if (r.Failed)
                {
                    failed++;
                    status = "FAIL";
                }
                else if (!r.Ended)
                {
                    warned++;
                    status = "WARN";
                }
                else
                {
                    status = "PASS";
                }

                string detail = r.Ended
                    ? (r.Victory ? "胜" : "负") + "/" + r.Rounds + "回合"
                    : "未结束/" + r.Rounds + "回合";

                sb.AppendLine("[" + status + "] " + r.Label + "  " + detail +
                              "  我方血=" + r.PlayerHp +
                              "  敌方血=" + r.EnemyHp +
                              "  打掉=" + r.EnemyDamageTaken +
                              "  翻面=" + r.Flips +
                              (string.IsNullOrEmpty(r.Note) ? string.Empty : "  · " + r.Note) +
                              (string.IsNullOrEmpty(r.Error) ? string.Empty : "  · " + r.Error));
            }

            sb.AppendLine(failed == 0
                ? "== 敌人回归通过（" + warned + " 条警告）=="
                : "== 敌人回归失败 " + failed + " 条 ==");

            if (failed == 0)
            {
                Debug.Log(sb.ToString());
            }
            else
            {
                Debug.LogError(sb.ToString());
            }
        }
    }
}
