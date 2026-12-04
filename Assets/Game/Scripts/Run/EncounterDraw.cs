using System.Collections.Generic;
using TurnCard.Game.Data;
using UnityEngine;

namespace TurnCard.Game.Run
{
    /// <summary>
    /// 按池子的「抽完重洗」怪组袋：
    /// 同一轮里同一组不会重复出现；袋空了才用当前池子的全部组合重新洗牌。
    /// 换新局 / 读档 / 设计者模式改完怪物池时调用 <see cref="ResetAll"/>。
    /// </summary>
    public static class EncounterDraw
    {
        private static readonly Dictionary<EnemyPool, List<int>> s_Remaining =
            new Dictionary<EnemyPool, List<int>>();

        private static readonly Dictionary<EnemyPool, int> s_Last =
            new Dictionary<EnemyPool, int>();

        public static void ResetAll()
        {
            s_Remaining.Clear();
            s_Last.Clear();
        }

        /// <summary>
        /// 从 <paramref name="groups"/> 里抽一个组合编号。
        /// 返回值 &lt; 0 表示没有可抽的组合。
        /// </summary>
        public static int Draw(EnemyPool pool, IReadOnlyList<int> groups)
        {
            if (groups == null || groups.Count == 0)
            {
                return -1;
            }

            if (!s_Remaining.TryGetValue(pool, out List<int> remaining))
            {
                remaining = new List<int>();
                s_Remaining[pool] = remaining;
            }

            // 池子改过（组合被删/新增）时，把已经失效的编号从袋里剔掉
            for (int i = remaining.Count - 1; i >= 0; i--)
            {
                if (!Contains(groups, remaining[i]))
                {
                    remaining.RemoveAt(i);
                }
            }

            if (remaining.Count == 0)
            {
                for (int i = 0; i < groups.Count; i++)
                {
                    remaining.Add(groups[i]);
                }

                Shuffle(remaining);
            }

            int index = Random.Range(0, remaining.Count);

            // 重洗后如果又抽到刚打完的那组，换一个，避免连续重复
            if (remaining.Count > 1 &&
                s_Last.TryGetValue(pool, out int last) && remaining[index] == last)
            {
                index = (index + 1) % remaining.Count;
            }

            int picked = remaining[index];
            remaining.RemoveAt(index);
            s_Last[pool] = picked;
            return picked;
        }

        private static bool Contains(IReadOnlyList<int> groups, int value)
        {
            for (int i = 0; i < groups.Count; i++)
            {
                if (groups[i] == value)
                {
                    return true;
                }
            }

            return false;
        }

        private static void Shuffle(List<int> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                int temp = list[i];
                list[i] = list[j];
                list[j] = temp;
            }
        }
    }
}
