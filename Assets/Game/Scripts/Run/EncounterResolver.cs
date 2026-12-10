using System.Collections.Generic;
using TurnCard.Game.Data;
using UnityEngine;

namespace TurnCard.Game.Run
{
    /// <summary>
    /// 遭遇组合的抽取与解析。
    ///
    /// 选关刷新时先用 <see cref="TryDraw"/> 抽好本节点的怪物组合（存 enemy id），
    /// 进战斗时用 <see cref="Resolve"/> 把同一组 id 还原成 EnemyDefinition，
    /// 保证「卡片上看到的第一个怪」就是「进战斗后站在最左边的怪」。
    /// </summary>
    public static class EncounterResolver
    {
        /// <summary>
        /// 从池子里抽一个组合，返回按 order 排好的 enemy id。
        /// 没有组合时返回 false（调用方自行退回单怪兜底）。
        /// </summary>
        public static bool TryDraw(BattleContent content, EnemyPool pool, out int[] enemyIds)
        {
            enemyIds = null;
            if (content == null)
            {
                return false;
            }

            Dictionary<int, List<EncounterEntry>> groups = BuildGroups(content, pool);
            if (groups.Count == 0)
            {
                return false;
            }

            var keys = new List<int>(groups.Keys);
            int picked = EncounterDraw.Draw(pool, keys);
            if (picked < 0 || !groups.ContainsKey(picked))
            {
                picked = keys[Random.Range(0, keys.Count)];
            }

            List<EncounterEntry> members = groups[picked];
            members.Sort((a, b) => a.Order.CompareTo(b.Order));

            var ids = new List<int>(members.Count);
            foreach (EncounterEntry member in members)
            {
                ids.Add(member.EnemyId);
            }

            if (ids.Count == 0)
            {
                return false;
            }

            enemyIds = ids.ToArray();
            return true;
        }

        /// <summary>按 id 顺序还原成敌人定义；有缺失时返回已找到的部分，全部找不到返回 null。</summary>
        public static EnemyDefinition[] Resolve(BattleContent content, IReadOnlyList<int> enemyIds)
        {
            if (content == null || enemyIds == null || enemyIds.Count == 0)
            {
                return null;
            }

            var result = new List<EnemyDefinition>(enemyIds.Count);
            for (int i = 0; i < enemyIds.Count; i++)
            {
                int id = enemyIds[i];
                foreach (EnemyDefinition enemy in content.Enemies)
                {
                    if (enemy != null && enemy.Id == id)
                    {
                        result.Add(enemy);
                        break;
                    }
                }
            }

            return result.Count > 0 ? result.ToArray() : null;
        }

        /// <summary>把某个池子的遭遇行按 group 聚合。</summary>
        private static Dictionary<int, List<EncounterEntry>> BuildGroups(BattleContent content,
            EnemyPool pool)
        {
            var groups = new Dictionary<int, List<EncounterEntry>>();
            if (content.Encounters == null)
            {
                return groups;
            }

            foreach (EncounterEntry entry in content.Encounters)
            {
                if (entry == null || entry.Pool != pool)
                {
                    continue;
                }

                // 设计者模式里取消勾选「可被抽取」的阵容，整组不参与抽取
                if (entry.Disabled)
                {
                    continue;
                }

                if (!groups.TryGetValue(entry.Group, out List<EncounterEntry> list))
                {
                    list = new List<EncounterEntry>();
                    groups[entry.Group] = list;
                }

                list.Add(entry);
            }

            return groups;
        }
    }
}
