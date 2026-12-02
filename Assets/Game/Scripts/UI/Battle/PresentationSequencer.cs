using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 表现层的唯一演出队列：所有动画都是一段「可等待的一步」（IEnumerator），
    /// 严格串行——上一段播完才开始下一段。
    ///
    /// 分工：
    ///   · 状态层只管把逻辑算完、把事件塞进 BattleState.Events；
    ///   · 这里负责「按什么顺序、以什么节奏」把事件和动画播出来；
    ///   · 队列空 = 静默点，此时才允许做手牌对账这类全局同步。
    ///
    /// 这样动画被打断/丢失只会少播一段，绝不会卡住逻辑（逻辑早就走完了）。
    /// </summary>
    public sealed class PresentationSequencer
    {
        private readonly Queue<IEnumerator> m_Steps = new Queue<IEnumerator>();

        /// <summary>正在播的这一步。</summary>
        private bool m_Playing;

        /// <summary>队列空且没有在播 = 静默点。</summary>
        public bool IsIdle => !m_Playing && m_Steps.Count == 0;

        public int PendingCount => m_Steps.Count;

        /// <summary>排队一段演出。顺序即入队顺序。</summary>
        public void Enqueue(IEnumerator step)
        {
            if (step != null)
            {
                m_Steps.Enqueue(step);
            }
        }

        /// <summary>丢掉尚未开始的演出（战斗结束/界面关闭时用）。</summary>
        public void Clear()
        {
            m_Steps.Clear();
        }

        /// <summary>把队列里的演出依次播完。调用方用 StartCoroutine 或 yield return 驱动。</summary>
        public IEnumerator Run()
        {
            while (m_Steps.Count > 0)
            {
                IEnumerator step = m_Steps.Dequeue();
                m_Playing = true;
                yield return step;      // Unity 会把嵌套的 IEnumerator 当子协程跑完再继续
                m_Playing = false;
            }
        }
    }
}
