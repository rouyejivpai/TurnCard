using System.Collections.Generic;

namespace TurnCard.Game.Run
{
    /// <summary>
    /// 开发者模式在「界面 → 战斗 → 界面」之间保留的选择。
    /// 只存在内存里（不落盘）：退出开发者模式时清空，下次进入仍是空卡组。
    /// </summary>
    public static class DeveloperModeSession
    {
        /// <summary>卡组（按加入顺序；同一张卡可出现多次）。</summary>
        public static readonly List<int> DeckIds = new List<int>();

        /// <summary>已选敌人（按加入顺序；同一只怪可出现多次）。</summary>
        public static readonly List<int> EnemyIds = new List<int>();

        /// <summary>上次停留的阶段：0 = 卡组构建，1 = 敌人选择。战斗回来时回到原阶段。</summary>
        public static int LastStage;

        /// <summary>
        /// 本场战斗由开发者模式开启：战斗结束直接回开发者模式，
        /// 跳过宝箱 / 奖励 / 选路，也不写回 RunState 的血量。
        /// </summary>
        public static bool ReturnAfterBattle;

        public static void Reset()
        {
            DeckIds.Clear();
            EnemyIds.Clear();
            LastStage = 0;
            ReturnAfterBattle = false;
        }

        public static void Save(IReadOnlyList<int> deckIds, IReadOnlyList<int> enemyIds, int stage)
        {
            DeckIds.Clear();
            EnemyIds.Clear();

            if (deckIds != null)
            {
                for (int i = 0; i < deckIds.Count; i++)
                {
                    DeckIds.Add(deckIds[i]);
                }
            }

            if (enemyIds != null)
            {
                for (int i = 0; i < enemyIds.Count; i++)
                {
                    EnemyIds.Add(enemyIds[i]);
                }
            }

            LastStage = stage;
        }
    }
}
