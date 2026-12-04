using System.Collections.Generic;
using GameFramework.Fsm;
using GameFramework.Procedure;
using TurnCard.Game.Data;
using TurnCard.Game.Run;
using TurnCard.Game.UI;
using UnityGameFramework.Runtime;
using UnityEngine;
using Window.BattleForm;

namespace TurnCard.Game.Procedure
{
    /// <summary>
    /// 开发者模式：先搭卡组，再选敌人，确认后直接开一场战斗。
    /// 战斗结束回到本流程（保留刚才的选择），不进入奖励/选路。
    /// </summary>
    public sealed class ProcedureDeveloperMode : FlowProcedureBase
    {
        private IFsm<IProcedureManager> m_Owner;
        private DevModeScreen m_Screen;

        protected override void OnEnter(IFsm<IProcedureManager> procedureOwner)
        {
            base.OnEnter(procedureOwner);
            m_Owner = procedureOwner;

            // 从战斗回来：保留刚才的卡组、敌人和阶段；从主菜单进入：一切从零开始
            bool returning = DeveloperModeSession.ReturnAfterBattle;
            DeveloperModeSession.ReturnAfterBattle = false;

            if (!returning)
            {
                DeveloperModeSession.Reset();
            }

            DevModeScreen screen = Open<DevModeScreen>(DevModeScreen.ResourcePath);
            if (screen == null)
            {
                Debug.LogError("[开发者模式] 界面打开失败：" + DevModeScreen.ResourcePath);
                ChangeState<ProcedureMainMenu>(procedureOwner);
                return;
            }

            m_Screen = screen;
            screen.Configure(DeveloperModeSession.DeckIds.ToArray(),
                DeveloperModeSession.EnemyIds.ToArray(),
                DeveloperModeSession.LastStage, Confirm, ExitToMainMenu, OpenDesigner);
        }

        /// <summary>右上角「设计者模式」：叠一个覆盖层，保存后刷新开发者界面的牌池与敌人列表。</summary>
        private void OpenDesigner()
        {
#if UNITY_EDITOR
            DesignerScreen designer = OpenOverlay<DesignerScreen>(DesignerScreen.ResourcePath);
            if (designer == null)
            {
                Debug.LogError("[设计者模式] 界面打开失败：" + DesignerScreen.ResourcePath);
                return;
            }

            designer.Configure(
                () =>
                {
                    if (m_Screen != null)
                    {
                        m_Screen.ReloadContent();
                    }
                },
                () => CloseOverlay(designer.GetComponent<UIForm>()));
#endif
        }

        /// <summary>确认：把选择写进 RunState，指定阵容，直接切战斗。</summary>
        private void Confirm(int[] deckIds, int[] enemyIds)
        {
            var content = Resources.Load<BattleContent>("BattleContent");
            if (content == null)
            {
                Debug.LogError("[开发者模式] 读不到 BattleContent，无法开战。");
                return;
            }

            // 记下来：战斗结束回来还要恢复成这一套
            DeveloperModeSession.Save(deckIds, enemyIds, 1);
            DeveloperModeSession.ReturnAfterBattle = true;

            RunState run = RunState.Current;
            run.SetDeck(deckIds);
            run.ResetForDeveloperMode();

            var lineup = new List<EnemyDefinition>(enemyIds.Length);
            foreach (int id in enemyIds)
            {
                EnemyDefinition found = null;
                foreach (EnemyDefinition enemy in content.Enemies)
                {
                    if (enemy != null && enemy.Id == id)
                    {
                        found = enemy;
                        break;
                    }
                }

                if (found != null)
                {
                    lineup.Add(found);
                }
            }

            if (lineup.Count == 0)
            {
                Debug.LogError("[开发者模式] 阵容为空，放弃开战。");
                DeveloperModeSession.ReturnAfterBattle = false;
                return;
            }

            // 不走选关 / 舞台流程，直接用指定阵容开打
            BattleForm.PendingRouteSelect = false;
            BattleForm.PendingStageFlow = null;
            BattleForm.DebugPendingOpeningHand = null;
            BattleForm.DebugPendingLineup = lineup.ToArray();

            ChangeState<ProcedureBattle>(m_Owner);
        }

        private void ExitToMainMenu()
        {
            // 主动退出开发者模式：下次进来重新从空卡组开始
            DeveloperModeSession.Reset();
            ChangeState<ProcedureMainMenu>(m_Owner);
        }
    }
}
