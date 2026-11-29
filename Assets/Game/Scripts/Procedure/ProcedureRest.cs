using System.Collections.Generic;
using GameFramework.Fsm;
using GameFramework.Procedure;
using TurnCard.Game.Data;
using TurnCard.Game.Run;
using TurnCard.Game.UI;
using UnityEngine;
using Window.BattleForm;

namespace TurnCard.Game.Procedure
{
    /// <summary>
    /// 火堆（占位版）：在战斗界面的舞台区摆一个可点的「火堆」，
    /// 点开后只能选一项 —— 回复 30% 最大生命，或免费删一张牌。
    /// </summary>
    public sealed class ProcedureRest : FlowProcedureBase
    {
        /// <summary>回血按最大生命的百分比。</summary>
        private const float HealRatio = 0.3f;

        private IFsm<IProcedureManager> m_Owner;
        private BattleForm m_StageForm;
        private bool m_Resolved;

        protected override void OnEnter(IFsm<IProcedureManager> procedureOwner)
        {
            base.OnEnter(procedureOwner);
            m_Owner = procedureOwner;
            m_Resolved = false;

            BattleForm.PendingStageFlow = BeginStage;
            m_StageForm = Open<BattleForm>("UI/Battle/" + nameof(BattleForm) + "Window");
        }

        private int HealAmount => Mathf.Max(1, Mathf.RoundToInt(Run.MaxHp * HealRatio));

        private void BeginStage(BattleForm form)
        {
            m_StageForm = form;
            ShowPlaque();
        }

        private void ShowPlaque()
        {
            if (m_StageForm == null)
            {
                return;
            }

            m_StageForm.ShowStagePlaque(
                "火堆",
                MapNodeType.Rest,
                $"生命 {Run.Hp}/{Run.MaxHp}　点击火堆选择：休息 +{HealAmount} 或免费删一张牌（只能选一项）",
                OpenChoices);
        }

        /// <summary>火堆选项：只能选一项，选完就离开。</summary>
        private void OpenChoices()
        {
            if (m_Resolved)
            {
                Finish();
                return;
            }

            MenuScreen screen = OpenOverlay<MenuScreen>(MenuScreen.ResourcePath);
            if (screen == null)
            {
                return;
            }

            screen.SetTitle("火堆");
            screen.SetSubtitle($"生命 {Run.Hp}/{Run.MaxHp}　只能选一项");

            screen.AddButton($"休息，回复 {HealAmount} 点生命", () =>
            {
                if (m_Resolved)
                {
                    return;
                }

                m_Resolved = true;
                Run.Heal(HealAmount);
                Finish();
            });

            screen.AddButton("免费删掉一张牌", () =>
            {
                if (m_Resolved)
                {
                    return;
                }

                ShowRemovePicker();
            }, Run.Deck.Count > 1);

            screen.AddButton("什么都不做，离开", Finish);
        }

        private void ShowRemovePicker()
        {
            CardListViewScreen list = OpenOverlay<CardListViewScreen>(CardListViewScreen.ResourcePath);
            if (list == null)
            {
                return;
            }

            list.SetHeader("选择要删掉的牌", "火堆：免费删一张");
            list.ShowCards(BuildDeckCards(), card =>
            {
                if (m_Resolved)
                {
                    return;
                }

                m_Resolved = true;
                Run.RemoveCard(card.Id);
                Finish();
            });

            list.OnCloseRequested = ShowPlaque;
        }

        private void Finish()
        {
            if (m_Owner == null)
            {
                return;
            }

            Run.MarkCleared();
            EventBus.Publish(new NodeResolvedEvent());
            ChangeState<ProcedureMap>(m_Owner);
        }
    }
}
