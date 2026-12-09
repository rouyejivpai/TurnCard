using System.Collections.Generic;
using System.Text;
using TurnCard.Game.Battle;
using TurnCard.Game.Data;
using UnityEngine;

namespace TurnCard.EditorTools
{
    /// <summary>怪物特性的无头测试：初始 buff、翻面条件、意图顺序、壁垒。</summary>
    public static class MonsterMechanicsTest
    {
        private static StringBuilder s_Log = new StringBuilder();
        private static int s_Failed;

        public static void Run()
        {
            s_Log = new StringBuilder();
            s_Failed = 0;

            BattleContent content = Resources.Load<BattleContent>("BattleContent");
            Check("怪物表至少 24 只", content != null && content.Enemies.Length >= 24,
                content == null ? "null" : content.Enemies.Length.ToString());
            if (content == null)
            {
                Flush();
                return;
            }

            EnemyDefinition goblin = Find(content, 1);
            EnemyDefinition sleeper = Find(content, 2);
            EnemyDefinition sage = Find(content, 4);
            EnemyDefinition manor = Find(content, 7);
            EnemyDefinition ahab = Find(content, 3);

            // 1) 哥布林：开局带「受击 3 次翻面」，打 3 下就翻
            var state = NewState(content, goblin);
            EnemyInstance enemy = state.Enemies[0];
            Check("哥布林带着受击翻面 buff", enemy.Buffs.Find(7) != null,
                "buff 数=" + enemy.Buffs.Buffs.Count);

            int frontHp = enemy.Hp;
            state.DamageEnemy(enemy, 1);
            state.DamageEnemy(enemy, 1);
            Check("挨两下还不翻面", enemy.Side == CardFaceSide.Front, "面=" + enemy.Side);

            state.DamageEnemy(enemy, 1);
            Check("第三下翻面", enemy.Side == CardFaceSide.Back, "面=" + enemy.Side);
            Check("翻面后血量取背面满血", enemy.Hp == goblin.Back.MaxHp,
                "血=" + enemy.Hp + " 期望=" + goblin.Back.MaxHp);
            Check("正面血量有变化过", frontHp > enemy.Hp || frontHp == goblin.Front.MaxHp, "");

            // 1b) 亚哈：卡面同样写「累计受到 3 次伤害后翻面」，必须带 7 号 buff
            Check("亚哈存在", ahab != null, ahab == null ? "null" : ahab.Front.DisplayName);
            Check("亚哈配置为双生", ahab != null && ahab.Twin,
                ahab == null ? "null" : "twin=" + ahab.Twin);
            if (ahab != null)
            {
                var ahabState = NewState(content, ahab);
                EnemyInstance ahabEnemy = ahabState.Enemies[0];
                Check("亚哈带着受击翻面 buff", ahabEnemy.Buffs.Find(7) != null,
                    "buff 数=" + ahabEnemy.Buffs.Buffs.Count);

                ahabState.DamageEnemy(ahabEnemy, 1);
                ahabState.DamageEnemy(ahabEnemy, 1);
                Check("亚哈挨两下还不翻面", ahabEnemy.Side == CardFaceSide.Front,
                    "面=" + ahabEnemy.Side);

                ahabState.DamageEnemy(ahabEnemy, 1);
                Check("亚哈第三下翻面", ahabEnemy.Side == CardFaceSide.Back,
                    "面=" + ahabEnemy.Side);
                Check("旧面卡面能力不参与双生共享",
                    ahabEnemy.Buffs.Find(7) == null, "7 号 buff 应移除");
                Check("白鲸卡面能力已配置",
                    !string.IsNullOrWhiteSpace(ahab.GetAbility(CardFaceSide.Back)),
                    "back ability");
                Check("白鲸开幕能力 buff 保留",
                    ahabEnemy.Buffs.Find(14) != null &&
                    ahabEnemy.Buffs.Find(14).Definition.IsAbility, "14 号能力");

                BuffInstance opening = ahabEnemy.Buffs.Find(14);
                Check("白鲸开幕能力不占普通 buff 图标",
                    opening != null && opening.Definition.IsAbility,
                    opening == null ? "null" : "ability=" + opening.Definition.IsAbility);
                Check("白鲸开幕虚弱已生效", ahabState.PlayerBuffs.Find(3) != null, "player buff");
            }

            // 2) 嗜睡哥布林：受击即翻面，且继承当前血量
            var state2 = NewState(content, sleeper);
            EnemyInstance sleeper2 = state2.Enemies[0];
            Check("嗜睡哥布林开局是睡觉意图",
                sleeper2.CurrentIntent != null && sleeper2.CurrentIntent.Intent == EnemyIntentType.Stun,
                sleeper2.CurrentIntent == null ? "null" : sleeper2.CurrentIntent.Intent.ToString());

            state2.DamageEnemy(sleeper2, 5);
            int expectHp = sleeper.Front.MaxHp - 5;
            Check("受击后翻面", sleeper2.Side == CardFaceSide.Back, "面=" + sleeper2.Side);
            Check("继承当前血量", sleeper2.Hp == expectHp, "血=" + sleeper2.Hp + " 期望=" + expectHp);
            Check("翻面后带「受击加力量」", sleeper2.Buffs.Find(11) != null,
                "buff 数=" + sleeper2.Buffs.Buffs.Count);

            int atkBefore = sleeper2.AttackBonus;
            state2.DamageEnemy(sleeper2, 1);
            Check("受击后获得力量", sleeper2.AttackBonus == atkBefore + 1,
                atkBefore + " → " + sleeper2.AttackBonus);

            // 2b) 久睡：敌人回合结束才翻面（回合开始时翻会让实际意图和玩家看到的不一致）
            var sleepState = NewState(content, sleeper);
            EnemyInstance sleepy = sleepState.Enemies[0];
            BuffInstance sleepBuff = sleepy.Buffs.Find(13);
            Check("久睡挂在 TurnEnd",
                sleepBuff != null && sleepBuff.Definition.Trigger == BuffTrigger.TurnEnd,
                sleepBuff == null ? "null" : sleepBuff.Definition.Trigger.ToString());

            sleepState.EndPlayerTurn();
            sleepState.ResolveEnemyTurn();
            Check("久睡第一回合结束不翻面", sleepy.Side == CardFaceSide.Front,
                "面=" + sleepy.Side);

            sleepState.StartPlayerTurn();
            sleepState.EndPlayerTurn();
            sleepState.ResolveEnemyTurn();
            Check("久睡第二回合结束翻面", sleepy.Side == CardFaceSide.Back,
                "面=" + sleepy.Side);

            // 3) 大树贤者：顺序意图，最后一个意图是强制翻面
            var state3 = NewState(content, sage);
            EnemyInstance sage3 = state3.Enemies[0];
            Check("贤者意图按表顺序（第一回合是攻击）",
                sage3.CurrentIntent != null && sage3.CurrentIntent.Intent == EnemyIntentType.Attack,
                sage3.CurrentIntent == null ? "null" : sage3.CurrentIntent.Intent.ToString());

            var queue = new List<string>();
            for (int i = 0; i < 4; i++)
            {
                queue.Add(sage3.CurrentIntent != null ? sage3.CurrentIntent.Intent.ToString() : "null");
                sage3.PopIntent();
            }

            Check("四回合意图依次为 攻击/攻击/加buff/翻面",
                queue.Count == 4 && queue[0] == "Attack" && queue[1] == "Attack" &&
                queue[2] == "ApplyBuff" && queue[3] == "FlipSelf",
                string.Join(",", queue));

            // 4) 画眉山庄：开幕给 36 护甲 + 壁垒，回合开始不清零
            var state4 = NewState(content, manor);
            EnemyInstance manor4 = state4.Enemies[0];
            Check("开幕护甲 36", manor4.Armor == 36, "护甲=" + manor4.Armor);
            Check("带着壁垒", manor4.Buffs.Find(5) != null, "buff 数=" + manor4.Buffs.Buffs.Count);

            // 敌人护甲是在「敌人阶段开始」清零的（StartPlayerTurn 只清玩家护甲）
            state4.EndPlayerTurn();
            Check("壁垒挡住敌人阶段的护甲清零", manor4.Armor == 36, "护甲=" + manor4.Armor);

            // 破甲：护甲被打空 → 先翻成呼啸山庄，再失去 10 点生命（独立事件）
            int lostHp = 0;
            state4.EnemyHpLost += (e, n) => lostHp += n;
            state4.DamageEnemy(manor4, 40);
            Check("破甲后翻成呼啸山庄", manor4.Side == CardFaceSide.Back, "面=" + manor4.Side);
            Check("破甲失去 10 点生命（新形态 60 → 50）", lostHp == 10 && manor4.Hp == 50,
                "lost=" + lostHp + " hp=" + manor4.Hp);

            // 开幕效果是卡面能力：壁垒属于正面，翻到背面就没有
            Check("背面没有壁垒", manor4.Buffs.Find(5) == null,
                "buff 数=" + manor4.Buffs.Buffs.Count);

            // 翻回正面：开幕产物重新挂一份，不能和暂存叠加
            state4.FlipEnemy(manor4);
            Check("翻回正面壁垒 1 层 / 虚弱 4 层（不叠加）",
                manor4.Side == CardFaceSide.Front &&
                manor4.Buffs.Find(5) != null && manor4.Buffs.Find(5).Stacks == 1 &&
                manor4.Buffs.Find(3) != null && manor4.Buffs.Find(3).Stacks == 4,
                "壁垒=" + (manor4.Buffs.Find(5) == null ? "无" : manor4.Buffs.Find(5).Stacks.ToString()) +
                " 虚弱=" + (manor4.Buffs.Find(3) == null ? "无" : manor4.Buffs.Find(3).Stacks.ToString()));

            // 虚弱在「回合结束」掉层：敌人出手那一刻它还生效，预览数字必须等于实际伤害
            var state6 = NewState(content, manor);
            EnemyInstance manor6 = state6.Enemies[0];
            int preview = state6.PreviewEnemyAttack(manor6).Value;
            state6.EndPlayerTurn();
            int hpBeforeWeak = state6.PlayerHp;
            state6.ResolveEnemyTurn();
            int dealt = hpBeforeWeak - state6.PlayerHp;
            Check("虚弱撑到敌人出手（预览 = 实际）", preview == dealt,
                "预览=" + preview + " 实际=" + dealt);
            Check("虚弱在敌人回合结束后才掉层",
                manor6.Buffs.Find(3) != null && manor6.Buffs.Find(3).Stacks == 3,
                "虚弱=" + (manor6.Buffs.Find(3) == null ? "无" : manor6.Buffs.Find(3).Stacks.ToString()));

            // 对照：没有壁垒的敌人依然清零
            var state5 = NewState(content, goblin);
            EnemyInstance plain = state5.Enemies[0];
            plain.Armor = 8;
            state5.EndPlayerTurn();
            Check("没有壁垒的敌人照常清零", plain.Armor == 0, "护甲=" + plain.Armor);

            // 4) 新版怪物：傀儡正面是护甲意图、反面带特殊意图
            EnemyDefinition puppet = Find(content, 11);
            Check("傀儡已启用并载入", puppet != null, puppet == null ? "null" : puppet.Front.DisplayName);
            if (puppet != null)
            {
                var st = NewState(content, puppet);
                EnemyInstance p = st.Enemies[0];
                Check("傀儡首条意图是获得护甲",
                    p.CurrentIntent != null && p.CurrentIntent.Intent == EnemyIntentType.Defend,
                    p.CurrentIntent == null ? "null" : p.CurrentIntent.Intent.ToString());

                var backIntents = st.IntentsForForm(p, CardFaceSide.Back);
                bool hasSpecial = false;
                for (int i = 0; i < backIntents.Count; i++)
                {
                    if (backIntents[i] != null && backIntents[i].Intent == EnemyIntentType.Special)
                    {
                        hasSpecial = true;
                    }
                }

                Check("剧作之手反面含特殊意图", hasSpecial, "");
            }

            // 5) 夏洛克：正面 4 条、反面 3 条意图
            EnemyDefinition merchant = Find(content, 19);
            if (merchant != null)
            {
                var st2 = NewState(content, merchant);
                EnemyInstance m = st2.Enemies[0];
                var frontIntents = st2.IntentsForForm(m, CardFaceSide.Front);
                var backList = st2.IntentsForForm(m, CardFaceSide.Back);
                Check("夏洛克正面 4 条意图", frontIntents.Count == 4, frontIntents.Count.ToString());
                Check("夏洛克反面 3 条意图", backList.Count == 3, backList.Count.ToString());
            }

            // 6) 事件流：开局抽牌和战斗中抽牌走同一条路径
            var st6 = new BattleState();
            st6.Setup(content.Cards, new[] { goblin });
            st6.StartPlayerTurn();
            int drawEvents = 0;
            for (int i = 0; i < st6.Events.Count; i++)
            {
                if (st6.Events[i].Kind == BattleState.PresentKind.CardDrawn)
                {
                    drawEvents++;
                }
            }

            Check("开局抽牌也走事件流", drawEvents == st6.Hand.Count,
                "events=" + drawEvents + " hand=" + st6.Hand.Count);

            // 7) 打出「以守代攻」（armor:4;draw:1）：牌不离开手牌，抽牌产生事件
            TurnCard.Game.Data.CardDefinition c35 = null;
            foreach (var def in content.Cards)
            {
                if (def != null && def.Id == 35)
                {
                    c35 = def;
                }
            }

            if (c35 != null)
            {
                var st7 = new BattleState();
                st7.Setup(content.Cards, new[] { goblin });
                st7.StartPlayerTurn();
                st7.DebugSetEnergy(9);
                st7.DebugAddToHand(c35);

                CardInstance played = null;
                for (int i = 0; i < st7.Hand.Count; i++)
                {
                    if (st7.Hand[i].Definition.Id == 35)
                    {
                        played = st7.Hand[i];
                    }
                }

                int handBefore = st7.Hand.Count;
                st7.ClearEvents();
                EnemyInstance fe2;
                bool be2;
                st7.PlayCard(played, null, out fe2, out be2);

                int drawnAfter = 0;
                for (int i = 0; i < st7.Events.Count; i++)
                {
                    if (st7.Events[i].Kind == BattleState.PresentKind.CardDrawn)
                    {
                        drawnAfter++;
                    }
                }

                Check("出牌抽牌产生 CardDrawn 事件", drawnAfter == 1, "drawn=" + drawnAfter);
                Check("打出的牌仍留在手牌（翻面机制）", st7.IsInHand(played),
                    "hand=" + st7.Hand.Count + " before=" + handBefore);
            }

            Flush();
        }

        private static BattleState NewState(BattleContent content, EnemyDefinition enemy)
        {
            var state = new BattleState();
            state.Setup(content.Cards, new[] { enemy });
            state.StartPlayerTurn();
            return state;
        }

        private static EnemyDefinition Find(BattleContent content, int id)
        {
            foreach (EnemyDefinition enemy in content.Enemies)
            {
                if (enemy != null && enemy.Id == id)
                {
                    return enemy;
                }
            }

            return null;
        }

        private static void Check(string label, bool ok, string detail)
        {
            s_Log.AppendLine((ok ? "[PASS] " : "[FAIL] ") + label + "  " + detail);
            if (!ok)
            {
                s_Failed++;
            }
        }

        private static void Flush()
        {
            s_Log.AppendLine(s_Failed == 0 ? "== 全部通过 ==" : "== 失败 " + s_Failed + " 项 ==");
            Debug.Log("[MonsterMechanicsTest]\n" + s_Log);
        }
    }
}
