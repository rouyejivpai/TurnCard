using GameFramework.Fsm;
using GameFramework.Procedure;
using TurnCard.Game.Run;
using TurnCard.Game.UI;

namespace TurnCard.Game.Procedure
{
    /// <summary>结算：显示这一局的最终结果，可以重开。</summary>
    public sealed class ProcedureGameOver : FlowProcedureBase
    {
        protected override void OnEnter(IFsm<IProcedureManager> procedureOwner)
        {
            base.OnEnter(procedureOwner);

            // 一局已经结束，存档没有继续的意义
            SaveSystem.DeleteSave();

            MenuScreen screen = Open<MenuScreen>(MenuScreen.ResourcePath);
            screen.SetTitle(Run.IsVictory ? "通关" : "失败");
            screen.SetBackground(Run.IsVictory
                ? "Art/UI/Flow/bg_victory"
                : "Art/UI/Flow/bg_defeat");
            screen.EnableHeaderScrim();
            screen.SetSubtitle($"第{Run.Act}幕 第{Run.Floor}场    金币 {Run.Gold}    " +
                               $"牌组 {Run.Deck.Count} 张    剩余生命 {Run.Hp}");

            EventBus.Publish(new RunEndedEvent { Victory = Run.IsVictory });

            screen.AddButton("再来一局", () =>
            {
                RunState.NewRun();
                ChangeState<ProcedureMainMenu>(procedureOwner);
            });
        }
    }
}
