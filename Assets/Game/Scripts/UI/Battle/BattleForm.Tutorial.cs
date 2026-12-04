using System.Collections;
using System.Collections.Generic;
using TurnCard.Game.Battle;
using TurnCard.Game.Data;
using TurnCard.Game.Run;
using TurnCard.Game.UI;
using UnityEngine;

namespace Window.BattleForm
{
    /// <summary>
    /// 新手教程的触发与队列。挂在 BattleForm 的 partial 里，方便直接读
    /// 手牌视图、Busy 状态与结束回合按钮，不额外暴露 BattleForm 的内部成员。
    ///
    /// 两个时机：
    ///   1. 初次进入战斗（幕布拉开后）→ 3 步操作与翻面规则；
    ///   2. 初次见到「当前面是能力牌」的手牌 → 1 步能力牌说明。
    /// </summary>
    public partial class BattleForm
    {
        private TutorialOverlayView m_TutorialOverlay;
        private readonly List<TutorialId> m_TutorialQueue = new List<TutorialId>();
        private bool m_TutorialActive;

        /// <summary>幕布已经完全拉开（教程要等它）。</summary>
        private bool m_IntroDone;

        /// <summary>能力牌教程要框住的那张牌；展示前会复核它还在不在手牌、还是不是能力面。</summary>
        private CardView m_PowerFocus;

        private void EnsureTutorialOverlay()
        {
            if (m_TutorialOverlay != null || m_FormRect == null)
            {
                return;
            }

            m_TutorialOverlay = TutorialOverlayView.Create(m_FormRect);
        }

        /// <summary>
        /// 只在静默点评估：没有事件、没有翻面、没有出牌协程、没有选牌、战斗还没结束。
        /// 重复调用无副作用。
        /// </summary>
        private bool CanEvaluateTutorials()
        {
            if (m_TutorialOverlay == null || m_State == null || !m_IntroDone)
            {
                return false;
            }

            // 开发者模式：不播、也不写已读标记
            if (DeveloperModeSession.ReturnAfterBattle)
            {
                return false;
            }

            if (m_TutorialActive || m_Busy || m_ChoiceMode || m_ResultShown)
            {
                return false;
            }

            if (m_FlipAnimating > 0)
            {
                return false;
            }

            if (m_State.IsBattleOver || m_State.Events.Count > 0)
            {
                return false;
            }

            return true;
        }

        private void EvaluateTutorialTriggers()
        {
            if (!CanEvaluateTutorials())
            {
                return;
            }

            if (!TutorialFlags.BattleBasicsSeen)
            {
                EnqueueTutorial(TutorialId.BattleBasics);
            }

            if (!TutorialFlags.PowerCardSeen)
            {
                CardView power = FindFaceUpPowerView();
                if (power != null)
                {
                    m_PowerFocus = power;
                    EnqueueTutorial(TutorialId.PowerCard);
                }
            }

            if (m_TutorialQueue.Count > 0 && !m_TutorialActive)
            {
                StartCoroutine(RunTutorialQueue());
            }
        }

        private void EnqueueTutorial(TutorialId id)
        {
            if (m_TutorialQueue.Contains(id))
            {
                return;
            }

            // 战斗教程优先：即使队列里已经有能力牌教程，也插到最前面
            if (id == TutorialId.BattleBasics)
            {
                m_TutorialQueue.Insert(0, id);
            }
            else
            {
                m_TutorialQueue.Add(id);
            }
        }

        private IEnumerator RunTutorialQueue()
        {
            m_TutorialActive = true;

            while (m_TutorialQueue.Count > 0)
            {
                TutorialId id = m_TutorialQueue[0];
                m_TutorialQueue.RemoveAt(0);

                yield return ShowTutorialRoutine(id);

                if (m_TutorialQueue.Count > 0)
                {
                    yield return new WaitForSecondsRealtime(0.2f);
                }
            }

            m_TutorialActive = false;
        }

        private IEnumerator ShowTutorialRoutine(TutorialId id)
        {
            if (m_TutorialOverlay == null)
            {
                yield break;
            }

            TutorialStep[] steps = TutorialCatalog.Steps(id);
            if (steps == null || steps.Length == 0)
            {
                yield break;
            }

            if (id == TutorialId.PowerCard)
            {
                // 入队到展示之间，牌可能已经被翻面 / 使用；复核失败就等下一次真正见到
                if (!IsStillFaceUpPower(m_PowerFocus))
                {
                    m_PowerFocus = FindFaceUpPowerView();
                    if (m_PowerFocus == null)
                    {
                        yield break;
                    }
                }
            }

            // 第一帧出现就写已读：中途退出游戏不会反复卡在同一个教程上
            TutorialFlags.MarkSeen(id);

            // 教程会盖住手牌，先把悬停预览与放大收掉：
            // 预览挂在根 Canvas 上，比战斗窗口高，不收会压在教程上面。
            CardInspectService.DismissAll();
            for (int i = 0; i < m_HandViews.Count; i++)
            {
                if (m_HandViews[i] != null)
                {
                    m_HandViews[i].OnPointerExit(null);
                }
            }

            for (int i = 0; i < steps.Length; i++)
            {
                TutorialStep step = steps[i];
                if (step == null)
                {
                    continue;
                }

                RectTransform focus = ResolveTutorialFocus(step.Focus);
                if (step.Focus == TutorialFocus.SpecificCard && focus == null)
                {
                    yield break;
                }

                bool done = false;
                m_TutorialOverlay.Show(step, focus, () => done = true);

                while (!done && m_TutorialOverlay != null && m_TutorialOverlay.IsVisible)
                {
                    // 调试台换手牌等极端情况下，聚焦的这张能力牌可能已经不在了
                    if (step.Focus == TutorialFocus.SpecificCard &&
                        !IsStillFaceUpPower(m_PowerFocus))
                    {
                        m_TutorialOverlay.Hide(true);
                        yield break;
                    }

                    yield return null;
                }

                // 被 ShowResult / 关闭战斗强制收掉了，不再往下播
                if (m_TutorialOverlay == null || !m_TutorialOverlay.IsVisible)
                {
                    yield break;
                }

                m_TutorialOverlay.Hide();
                yield return new WaitForSecondsRealtime(0.12f);
            }
        }

        private RectTransform ResolveTutorialFocus(TutorialFocus focus)
        {
            switch (focus)
            {
                case TutorialFocus.Hand:
                    return m_HandRoot;

                case TutorialFocus.EndTurnButton:
                    return btnEndTurn != null ? (RectTransform)btnEndTurn.transform : null;

                case TutorialFocus.SpecificCard:
                    return m_PowerFocus != null ? m_PowerFocus.Rect : null;

                default:
                    return null;
            }
        }

        private CardView FindFaceUpPowerView()
        {
            if (m_State == null)
            {
                return null;
            }

            foreach (CardInstance card in m_State.Hand)
            {
                if (card == null || card.Face.Type != CardType.Power)
                {
                    continue;
                }

                CardView view = FindView(card);
                if (view != null)
                {
                    return view;
                }
            }

            return null;
        }

        private bool IsStillFaceUpPower(CardView view)
        {
            if (view == null || view.Card == null || m_State == null)
            {
                return false;
            }

            foreach (CardInstance card in m_State.Hand)
            {
                if (ReferenceEquals(card, view.Card))
                {
                    return view.Card.Face.Type == CardType.Power;
                }
            }

            return false;
        }

        /// <summary>战斗开场完成（幕布拉开、稳定一帧）之后调用一次。</summary>
        private void NotifyTutorialIntroFinished()
        {
            m_IntroDone = true;
            EvaluateTutorialTriggers();
        }

        /// <summary>立即收起教程并清空队列。战斗结束、重开、退出时调用。</summary>
        private void HideTutorialImmediate()
        {
            m_TutorialQueue.Clear();
            m_TutorialActive = false;
            m_PowerFocus = null;

            if (m_TutorialOverlay != null)
            {
                m_TutorialOverlay.Hide(true);
            }
        }

        /// <summary>每场战斗开始时复位（overlay 本身复用，不销毁）。</summary>
        private void ResetTutorialForBattle()
        {
            m_IntroDone = false;
            HideTutorialImmediate();
        }

        /// <summary>窗口关闭时清引用；overlay 物体随窗口一起销毁。</summary>
        private void ReleaseTutorial()
        {
            m_TutorialQueue.Clear();
            m_TutorialActive = false;
            m_TutorialOverlay = null;
            m_PowerFocus = null;
            m_IntroDone = false;
        }

        // ---------------------------------------------------------------- 调试

        /// <summary>调试台 tutorial show 用：不检查已读标记，直接在当前战斗里播。</summary>
        public bool DebugShowTutorial(TutorialId id)
        {
            if (m_State == null || m_TutorialOverlay == null)
            {
                return false;
            }

            if (id == TutorialId.PowerCard)
            {
                m_PowerFocus = FindFaceUpPowerView();
                if (m_PowerFocus == null)
                {
                    return false;
                }
            }
            else
            {
                m_IntroDone = true;
            }

            m_TutorialQueue.Remove(id);
            m_TutorialQueue.Insert(0, id);

            if (!m_TutorialActive)
            {
                StartCoroutine(RunTutorialQueue());
            }

            return true;
        }

        public string DebugTutorialStatus()
        {
            return "战斗教程=" + (TutorialFlags.BattleBasicsSeen ? "已读" : "未读")
                + "，能力牌教程=" + (TutorialFlags.PowerCardSeen ? "已读" : "未读")
                + "，幕布完成=" + m_IntroDone
                + "，当前有战斗=" + (m_State != null)
                + "，播放中=" + m_TutorialActive;
        }
    }
}
