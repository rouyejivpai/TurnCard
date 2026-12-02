using System.Collections.Generic;
using System.Text;
using TurnCard.Game.Battle;
using TurnCard.Game.Data;
using UnityEngine;

namespace TurnCard.EditorTools
{
    /// <summary>
    /// 敌人意图预览 + 双月「弃牌前冻结」的无头测试。
    ///
    /// 覆盖：
    /// - 意图文本使用 PreviewEnemyAttack 的结算值，而不是 intent.Value 原值；
    /// - 力量 / 易伤进入预览；
    /// - 双月在 BeginEndTurn（弃牌前）冻结手牌特性，冻结前后预览不重复计算；
    /// - 实际每段攻击使用冻结后的力量。
    /// </summary>
    public static class EnemyIntentPreviewTest
    {
        private static StringBuilder s_Log;
        private static int s_Failed;

        [UnityEditor.MenuItem("Tools/TurnCard/测试/意图预览", priority = 302)]
        public static void Run()
        {
            string report = BuildReport();
            if (s_Failed == 0)
            {
                Debug.Log("[意图预览] 全部通过\n" + report);
            }
            else
            {
                Debug.LogError("[意图预览] " + s_Failed + " 项失败\n" + report);
            }
        }

        public static string BuildReport()
        {
            s_Log = new StringBuilder();
            s_Failed = 0;

            BattleContent content = Resources.Load<BattleContent>("BattleContent");
            if (content == null)
            {
                return "找不到 BattleContent";
            }

            EnemyDefinition moons = null;
            foreach (EnemyDefinition enemy in content.Enemies)
            {
                if (enemy != null && enemy.Id == 18)
                {
                    moons = enemy;
                    break;
                }
            }

            CardDefinition c1 = Find(content, 1);
            CardDefinition c7 = Find(content, 7);
            Check("找到双月与测试卡牌", moons != null && c1 != null && c7 != null, "");

            if (moons == null || c1 == null || c7 == null)
            {
                return Flush();
            }

            var state = new BattleState();
            state.Setup(new[] { c1, c7, c1 }, new[] { moons });
            state.StartPlayerTurn();
            state.DrawCards(10);

            EnemyInstance foe = state.Enemies[0];
            if (foe.CurrentIntent == null || foe.CurrentIntent.Intent != EnemyIntentType.Attack)
            {
                return "双月第一条意图不是攻击，测试无法继续";
            }

            // 摆成 2 张背面 + 其余正面，让双月有可投影的力量 / 敏捷
            int back = 0;
            int front = 0;
            for (int i = 0; i < state.Hand.Count; i++)
            {
                CardFaceSide side = i < 2 ? CardFaceSide.Back : CardFaceSide.Front;
                state.Hand[i].SetSide(side);
                if (side == CardFaceSide.Back)
                {
                    back++;
                }
                else
                {
                    front++;
                }
            }

            BuffDefinition strength = state.FindBuffByName("Strength");
            BuffDefinition vulnerable = state.FindBuffByName("Vulnerable");
            Check("找到力量 / 易伤 buff", strength != null && vulnerable != null, "");
            if (strength != null)
            {
                foe.Buffs.Add(strength, 1, -1);
            }

            if (vulnerable != null)
            {
                state.PlayerBuffs.Add(vulnerable, 1, -1);
            }

            int attackBefore = state.PreviewEnemyAttack(foe).Value;
            BattleViewModel vm = new BattleViewModel();
            vm.Update(state, null);
            BattleViewModel.EnemyVm enemyVm = vm.Enemies[0];

            EnemyIntentDefinition intent = foe.CurrentIntent;
            string expectedText = intent.Hits > 1
                ? attackBefore + "\u00d7" + intent.Hits
                : attackBefore.ToString();

            Check("意图文本使用结算后的伤害", enemyVm.IntentText == expectedText,
                "文本=" + enemyVm.IntentText + " 期望=" + expectedText);
            Check("意图被修正时标红", enemyVm.IntentModified, "");

            int bonusBeforeFreeze = foe.AttackBonus;
            int dexBeforeFreeze = (int)foe.Buffs.Flat("armor_gain");
            int previewBeforeFreeze = state.PreviewEnemyAttack(foe).Value;

            // 弃牌前冻结：BeginEndTurn 里会数完整手牌
            state.BeginEndTurn();
            Check("双月在弃牌前冻结力量", foe.AttackBonus == bonusBeforeFreeze + back,
                "力量=" + bonusBeforeFreeze + " → " + foe.AttackBonus + " 背面=" + back);
            Check("双月在弃牌前冻结敏捷",
                (int)foe.Buffs.Flat("armor_gain") == dexBeforeFreeze + front,
                "敏捷=" + dexBeforeFreeze + " → " + foe.Buffs.Flat("armor_gain") + " 正面=" + front);
            Check("冻结后预览不重复计算力量",
                state.PreviewEnemyAttack(foe).Value == previewBeforeFreeze,
                "预览=" + state.PreviewEnemyAttack(foe).Value + " 冻结前=" + previewBeforeFreeze);

            int frozenAttack = foe.AttackBonus;
            state.FinishEndTurn();
            Check("弃牌后力量不丢", foe.AttackBonus == frozenAttack,
                "力量=" + foe.AttackBonus);
            Check("弃牌后预览仍一致",
                state.PreviewEnemyAttack(foe).Value == previewBeforeFreeze,
                "预览=" + state.PreviewEnemyAttack(foe).Value);

            int perHit = state.EnemyAttackPerHit(foe);
            Check("实际每段伤害使用冻结后的力量", perHit > intent.Value,
                "每段=" + perHit + " 原值=" + intent.Value);

            return Flush();
        }

        private static CardDefinition Find(BattleContent content, int id)
        {
            foreach (CardDefinition card in content.Cards)
            {
                if (card != null && card.Id == id)
                {
                    return card;
                }
            }

            return null;
        }

        private static void Check(string what, bool pass, string detail)
        {
            if (!pass)
            {
                s_Failed++;
            }

            s_Log.AppendLine((pass ? "[OK] " : "[FAIL] ") + what +
                             (string.IsNullOrEmpty(detail) ? "" : "（" + detail + "）"));
        }

        private static string Flush()
        {
            return s_Log.ToString();
        }
    }
}
