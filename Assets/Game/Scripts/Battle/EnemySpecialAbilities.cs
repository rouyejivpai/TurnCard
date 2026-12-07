using System.Collections.Generic;
using TurnCard.Game.Data;

namespace TurnCard.Game.Battle
{
    /// <summary>
    /// 代码实现的形态能力清单（表里表达不了、挂在 BattleState 里的那些）。
    ///
    /// 这些能力不会出现在 buff 栏里，所以「悬停敌人卡看能力」必须另外读这里，
    /// 否则像剧团之手的「特殊意图」会被误报成「没有特殊能力」。
    /// 新增一个特殊意图时，记得同时在 <see cref="Describe"/> 里补一条。
    /// </summary>
    public static class EnemySpecialAbilities
    {
        /// <summary>取某一面由代码实现的能力（名称、说明）。没有就返回空列表。</summary>
        public static List<KeyValuePair<string, string>> Describe(int enemyId, CardFaceSide side)
        {
            var list = new List<KeyValuePair<string, string>>();
            switch (enemyId)
            {
                // 剧团之手：反面靠特殊意图维持「傀儡」
                case 11:
                    if (side == CardFaceSide.Back)
                    {
                        list.Add(Pair("特殊意图·回满傀儡",
                            "傀儡被击倒后，用一次行动把它与自己的生命填满，下一回合转为「2 层虚弱并翻面」。"));
                        list.Add(Pair("特殊意图·连本带利",
                            "对玩家施加 2 层虚弱并翻面，把控制权交回傀儡。"));
                    }

                    break;

                // 剧团之脸
                case 12:
                    if (side == CardFaceSide.Front)
                    {
                        list.Add(Pair("面具剥落",
                            "挨打时不吃伤害、回满血，并立刻切到特殊意图（照单奉还）。"));
                    }
                    else
                    {
                        list.Add(Pair("特殊意图·照单奉还",
                            "获得等同于上次受到伤害数值的护甲，然后翻面。"));
                        list.Add(Pair("特殊意图·奉还伤害",
                            "造成等同于当前护甲值的伤害。"));
                        list.Add(Pair("开幕·全体易伤",
                            "登场时给所有角色施加 3 层易伤（已实现为背面 buff）。"));
                    }

                    break;

                // 反派
                case 15:
                    if (side == CardFaceSide.Back)
                    {
                        list.Add(Pair("讨喜的反派",
                            "场上有其他角色时回复 6 点生命；孤立无援时逃离战斗。"));
                    }

                    break;

                // 奥莉安娜
                case 16:
                    if (side == CardFaceSide.Front)
                    {
                        list.Add(Pair("悲鸣",
                            "每次行动开始失去 6 点生命并获得 1 层悲怆；悲怆每层折算 2 点生命上限。"));
                        list.Add(Pair("特殊意图·弃牌",
                            "弃掉你手牌里的第一张牌。"));
                    }
                    else
                    {
                        list.Add(Pair("特殊意图·悲怆转力量",
                            "消耗 2 层悲怆，换取 2 层力量；不足 2 层时改为回复 5 点生命。"));
                    }

                    break;

                // 苦思的编辑
                case 17:
                    if (side == CardFaceSide.Front)
                    {
                        list.Add(Pair("灵感与爪牙",
                            "爪牙少于 3 个时召唤 2 个概念；已有 3 个时献祭全部爪牙，按数量获得灵感。"));
                    }

                    break;

                // 麦克白
                case 22:
                    if (side == CardFaceSide.Front)
                    {
                        list.Add(Pair("预言之子",
                            "这个形态死亡视作胜利；会把「破碎的预言」塞进你的抽牌堆。"));
                    }

                    break;

                // 双月
                case 18:
                    if (side == CardFaceSide.Front)
                    {
                        list.Add(Pair("秘蓝",
                            "每次行动开始，按你手牌中正面朝上的张数获得等量敏捷。"));
                    }
                    else
                    {
                        list.Add(Pair("殷红",
                            "每次行动开始，按你手牌中背面朝上的张数获得等量力量。"));
                    }

                    break;

                // 夏洛克
                case 19:
                    if (side == CardFaceSide.Front)
                    {
                        list.Add(Pair("锱铢必究",
                            "你每花费 1 点费用，他获得 1 层放贷（上限 12）；满 12 层时收走放贷换 2 点力量。"));
                        list.Add(Pair("特殊意图·利滚利", "对玩家造成 6 次 1 点伤害，然后翻面。"));
                    }
                    else
                    {
                        list.Add(Pair("连本带利", "花费费用时累积放贷，满 12 层转为特殊意图。"));
                        list.Add(Pair("特殊意图·加息", "获得 2 点力量并翻面。"));
                    }

                    break;
            }

            return list;
        }

        private static KeyValuePair<string, string> Pair(string name, string description)
        {
            return new KeyValuePair<string, string>(name, description);
        }
    }
}
