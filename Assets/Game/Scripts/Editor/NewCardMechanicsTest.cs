using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using TurnCard.Game.Battle;
using TurnCard.Game.Data;
using UnityEngine;

namespace TurnCard.EditorTools
{
    /// <summary>
    /// 新卡包（Cards 35–38）的无头回归测试：
    /// 自弃 / 倾泻的临时关键词与回能 / 以逸待劳的相邻保留 /
    /// 自动火炮的相邻翻面伤害 / 自动装填的受伤后翻面 / 顺势攻击与顺势躲闪的互相翻面。
    ///
    /// 运行：Unity 菜单 Tools/TurnCard/测试/新卡机制（或直接调用 BuildReport）。
    /// </summary>
    public static class NewCardMechanicsTest
    {
        private static StringBuilder s_Log;
        private static int s_Failed;

        [UnityEditor.MenuItem("Tools/TurnCard/测试/新卡机制", priority = 300)]
        public static void Run()
        {
            string report = BuildReport();
            if (s_Failed == 0)
            {
                Debug.Log("[新卡机制] 全部通过\n" + report);
            }
            else
            {
                Debug.LogError("[新卡机制] " + s_Failed + " 项失败\n" + report);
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

            CardDefinition c35 = Find(content, 35);
            CardDefinition c36 = Find(content, 36);
            CardDefinition c37 = Find(content, 37);
            CardDefinition c38 = Find(content, 38);
            CardDefinition c1 = Find(content, 1);
            CardDefinition c7 = Find(content, 7);
            CardDefinition c20 = Find(content, 20);

            Check("关键词「自弃」在关键词表里",
                TurnCard.Game.KeywordCatalog.Find("自弃") != null, "");
            Check("卡牌 35–38 都在表里",
                c35 != null && c36 != null && c37 != null && c38 != null, "");
            if (c35 == null || c36 == null || c37 == null || c38 == null ||
                c1 == null || c7 == null || c20 == null)
            {
                return Flush();
            }

            Check("以守代攻 4 甲抽 1", c35.Front.Effects == "armor:4;draw:1", c35.Front.Effects);
            Check("以逸待劳 是能力卡", c35.Back.Type == CardType.Power, c35.Back.Type.ToString());
            Check("以逸待劳 带相邻保留", HasKeyword(c35.Back, "相邻保留"), "");
            Check("自动火炮 带相邻翻面伤害", HasKeyword(c36.Front, "相邻翻面伤害"), "");
            Check("自动装填 带伤害后翻面", HasKeyword(c36.Back, "伤害后翻面"), "");
            Check("顺势攻击 带自弃 + 防御后翻面",
                HasKeyword(c37.Front, "自弃") && HasKeyword(c37.Front, "防御后翻面"), "");
            Check("顺势躲闪 带自弃 + 攻击后翻面",
                HasKeyword(c37.Back, "自弃") && HasKeyword(c37.Back, "攻击后翻面"), "");
            Check("倾泻 是能力卡", c38.Front.Type == CardType.Power, c38.Front.Type.ToString());
            Check("倾泻 是手牌光环",
                HasKeyword(c38.Front, "手牌自弃") && HasKeyword(c38.Front, "手牌回能"), "");
            Check("疯狂 抽 3", c38.Back.Effects == "draw:3", c38.Back.Effects);

            // 1) 自弃：使用后直接进弃牌堆，不翻面
            {
                BattleState state = NewState(content, c37);
                state.DebugSetEnergy(10);
                CardInstance stance = HandCard(state, 37);
                EnemyInstance foe = state.Enemies[0];
                foe.Buffs.Clear();
                foe.Armor = 0;
                int hpBefore = foe.Hp;

                state.PlayCard(stance, foe, out _, out _);
                Check("自弃牌使用后离开手牌", !state.Hand.Contains(stance),
                    "手牌=" + state.Hand.Count);
                Check("自弃牌进入弃牌堆", state.DiscardPile.Contains(stance), "");
                Check("自弃牌不翻面", stance.Side == CardFaceSide.Front, stance.Side.ToString());

                state.CommitNextHit();
                Check("自弃牌仍造成 4 点伤害", hpBefore - foe.Hp == 4,
                    "掉血=" + (hpBefore - foe.Hp));
            }

            // 2) 倾泻光环：其他手牌获得自弃 + 使用后回 1 能量，翻走后光环消失
            {
                BattleState state = NewState(content, c38, c1, c7, c20);
                state.DebugSetEnergy(10);
                CardInstance dump = HandCard(state, 38);
                CardInstance attack = HandCard(state, 1);
                CardInstance other = HandCard(state, 7);
                state.RefreshPowerCards();

                Check("倾泻光环让其他手牌获得自弃",
                    state.CardHasKeyword(attack, "自弃"), "");
                Check("倾泻光环让其他手牌使用后回能",
                    state.EnergyOnPlayBonus(attack) == 1,
                    "回能=" + state.EnergyOnPlayBonus(attack));
                Check("倾泻光环不影响自己",
                    !state.CardHasKeyword(dump, "自弃") && state.EnergyOnPlayBonus(dump) == 0, "");

                int beforeAttack = state.Energy;
                state.PlayCard(attack, state.Enemies[0], out _, out _);
                Check("带光环的攻击牌使用后被弃掉", !state.Hand.Contains(attack), "");
                Check("使用后回 1 能量（抵掉 1 费）", state.Energy == beforeAttack,
                    "能量=" + beforeAttack + " → " + state.Energy);

                // 把刚才攻击牌入队的伤害落地，否则第二次 PlayCard 会因 IsResolving 被拒绝
                state.CommitNextHit();

                PlayResult dumpResult = state.PlayCard(dump, null, out _, out _);
                CommitAll(state);
                Check("倾泻使用后翻到疯狂", dump.Side == CardFaceSide.Back,
                    "面=" + dump.Side + " result=" + dumpResult + " 手牌=" + state.Hand.Count +
                    " 能量=" + state.Energy + " resolving=" + state.IsResolving);
                state.RefreshPowerCards();
                Check("倾泻翻走后光环消失",
                    !state.CardHasKeyword(other, "自弃") && state.EnergyOnPlayBonus(other) == 0,
                    "自弃=" + state.CardHasKeyword(other, "自弃") +
                    " 回能=" + state.EnergyOnPlayBonus(other));
            }

            // 3) 以逸待劳：左右邻保留，隔一张的不保留
            {
                BattleState state = NewState(content, c35, c1, c7, c20);
                state.DebugSetEnergy(10);
                CardInstance aura = HandCard(state, 35);
                aura.SetSide(CardFaceSide.Back);
                Reorder(state, 1, 35, 7, 20);

                CardInstance left = HandCard(state, 1);
                CardInstance right = HandCard(state, 7);
                CardInstance far = HandCard(state, 20);
                state.EndPlayerTurn();

                Check("以逸待劳让左邻保留", state.Hand.Contains(left), "");
                Check("以逸待劳让右邻保留", state.Hand.Contains(right), "");
                Check("不挨着的手牌不保留", !state.Hand.Contains(far), "");
                Check("以逸待劳自己不保留", !state.Hand.Contains(aura), "");
            }

            // 4) 自动装填：受到伤害后翻回自动火炮
            {
                BattleState state = NewState(content, c36, c1, c7);
                state.DebugSetEnergy(10);
                CardInstance cannon = HandCard(state, 36);
                cannon.SetSide(CardFaceSide.Back);
                Reorder(state, 36, 1, 7);

                state.DamageEnemy(state.Enemies[0], 2);
                Check("造成伤害后自动装填排队翻面", state.IsResolvingFlips,
                    "排队=" + state.PendingFlips.Count);
                CommitAll(state);
                Check("自动装填翻回自动火炮", cannon.Side == CardFaceSide.Front,
                    cannon.Side.ToString());
            }

            // 5) 自动火炮：相邻牌翻面后随机造成 3 点伤害
            {
                BattleState state = NewState(content, c36, c1, c7);
                state.DebugSetEnergy(10);
                CardInstance cannon = HandCard(state, 36);
                CardInstance attack = HandCard(state, 1);
                Reorder(state, 36, 1, 7);
                EnemyInstance foe = state.Enemies[0];
                foe.Buffs.Clear();
                foe.Armor = 0;
                int hpBefore = foe.Hp;

                state.PlayCard(attack, foe, out _, out _);
                CommitAll(state);
                int afterPlay = foe.Hp;
                state.CommitNextHit();

                Check("相邻牌翻面后火炮造成 3 点伤害", hpBefore - afterPlay == 3,
                    "掉血=" + (hpBefore - afterPlay));
                Check("再加上被出的攻击牌 3 点", hpBefore - foe.Hp == 6,
                    "总掉血=" + (hpBefore - foe.Hp));
            }

            // 6) 顺势攻击 / 顺势躲闪：用技能翻成躲闪，用攻击翻回攻击
            {
                BattleState state = NewState(content, c37, c20, c1);
                state.DebugSetEnergy(10);
                CardInstance stance = HandCard(state, 37);
                Reorder(state, 37, 20, 1);

                state.PlayCard(HandCard(state, 20), null, out _, out _);
                CommitAll(state);
                Check("使用防御牌后翻到顺势躲闪", stance.Side == CardFaceSide.Back,
                    stance.Side.ToString());

                state.PlayCard(HandCard(state, 1), state.Enemies[0], out _, out _);
                CommitAll(state);
                Check("使用攻击牌后翻回顺势攻击", stance.Side == CardFaceSide.Front,
                    stance.Side.ToString());
            }

            // 7) 自动装填 → 自动火炮：受伤翻回火炮后，下一次相邻翻面就会开火
            {
                BattleState state = NewState(content, c36, c1);
                state.DebugSetEnergy(10);
                CardInstance cannon = HandCard(state, 36);
                cannon.SetSide(CardFaceSide.Back);   // 自动装填
                Reorder(state, 36, 1);

                // 先用攻击牌打一下：伤害落地后装填翻回火炮
                state.PlayCard(HandCard(state, 1), state.Enemies[0], out _, out _);
                CommitAll(state);
                state.CommitNextHit();
                CommitAll(state);
                Check("受伤后装填翻回火炮（联动）", cannon.Side == CardFaceSide.Front,
                    cannon.Side.ToString());

                // 装填翻面的那一下不邻接自己，不会触发；再打一次相邻的牌才会开火
                EnemyInstance foe = state.Enemies[0];
                foe.Buffs.Clear();
                foe.Armor = 0;
                int hpBefore = foe.Hp;
                state.PlayCard(HandCard(state, 1), foe, out _, out _);
                CommitAll(state);
                Check("装填完成后邻牌翻面会开火", hpBefore - foe.Hp == 3,
                    "掉血=" + (hpBefore - foe.Hp));
            }

            // 8) 多段伤害只让自动装填翻一次
            {
                BattleState state = NewState(content, c36);
                state.DebugSetEnergy(10);
                CardInstance loader = HandCard(state, 36);
                loader.SetSide(CardFaceSide.Back);

                state.DamageEnemy(state.Enemies[0], 1);
                state.DamageEnemy(state.Enemies[0], 1);
                Check("多段伤害只排一次装填翻面", state.PendingFlips.Count == 1,
                    "排队=" + state.PendingFlips.Count);
            }

            return Flush();
        }

        private static BattleState NewState(BattleContent content, params CardDefinition[] cards)
        {
            var state = new BattleState();
            state.Setup(cards, new[] { content.Enemies[0] });
            state.StartPlayerTurn();

            // 回合开始只抽额定张数；测试要保证这组牌全部在手里，方便摆相邻关系
            state.DrawCards(20);
            state.ClearPendingHits();
            return state;
        }

        private static void Reorder(BattleState state, params int[] ids)
        {
            var field = typeof(BattleState).GetField("m_Hand",
                BindingFlags.Instance | BindingFlags.NonPublic);
            var hand = (List<CardInstance>)field.GetValue(state);
            var ordered = new List<CardInstance>();

            foreach (int id in ids)
            {
                foreach (CardInstance card in hand)
                {
                    if (card.Definition.Id == id && !ordered.Contains(card))
                    {
                        ordered.Add(card);
                        break;
                    }
                }
            }

            hand.Clear();
            hand.AddRange(ordered);
        }

        private static CardInstance HandCard(BattleState state, int id)
        {
            foreach (CardInstance card in state.Hand)
            {
                if (card.Definition.Id == id)
                {
                    return card;
                }
            }

            return null;
        }

        private static void CommitAll(BattleState state)
        {
            int guard = 0;
            while (state.IsResolvingFlips && guard++ < 40)
            {
                state.CommitNextFlip();
            }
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

        private static bool HasKeyword(CardFace face, string keyword)
        {
            return face.HasKeyword(keyword);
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
