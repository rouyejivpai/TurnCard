using GameFramework.Fsm;
using GameFramework.Procedure;
using TurnCard.Game.Run;
using TurnCard.Game.UI;

namespace TurnCard.Game.Procedure
{
    /// <summary>主菜单：开一局新的，或退出。</summary>
    public sealed class ProcedureMainMenu : FlowProcedureBase
    {
        protected override void OnEnter(IFsm<IProcedureManager> procedureOwner)
        {
            base.OnEnter(procedureOwner);

            MenuScreen screen = Open<MenuScreen>(MenuScreen.ResourcePath);

            // 游戏名：文字标题只作兜底，主菜单真正显示的是 GPT 出的像素标题图
            screen.SetTitle("癫狂剧院");
            screen.SetTitleImage("Art/UI/title_logo");

            RunSaveData save = SaveSystem.Peek();
            if (save != null)
            {
                int deckCount = save.Deck != null ? save.Deck.Length : 0;
                screen.SetSubtitle($"存档：生命 {save.Hp}/{save.MaxHp}    金币 {save.Gold}    牌组 {deckCount} 张");
            }
            else
            {
                screen.SetSubtitle("一张牌，两面都是它");
            }

            if (save != null)
            {
                screen.AddButton("继续游戏", () =>
                {
                    RunState run = SaveSystem.LoadRun();
                    if (run == null)
                    {
                        // 存档读不出来就留在菜单，别带着空局进战斗
                        return;
                    }

                    Window.BattleForm.BattleForm.PendingRouteSelect = true;
                    ChangeState<ProcedureBattle>(procedureOwner);
                });
            }

            screen.AddButton("开始新游戏", () =>
            {
                // 新开一局：旧存档作废，避免「继续游戏」读到上一局
                SaveSystem.DeleteSave();
                RunState.NewRun();

                // 选关不再用独立的地图界面：直接进战斗界面，先显示路线选项
                Window.BattleForm.BattleForm.PendingRouteSelect = true;
                ChangeState<ProcedureBattle>(procedureOwner);
            });

            screen.AddButton("卡牌图鉴", OpenCodex);

            // 开发者模式：自选卡组 + 自选敌人，确认后直接开打（详见 Docs/39-开发者模式.md）
            screen.AddButton("开发者模式", () =>
            {
                DeveloperModeSession.Reset();
                ChangeState<ProcedureDeveloperMode>(procedureOwner);
            });

            screen.AddButton("设置", () => SettingsOverlay.Open(false));

            screen.AddButton("退出", UnityEngine.Application.Quit);
        }

        /// <summary>
        /// 卡牌图鉴：复用「牌堆陈列」那套界面 <see cref="CardListViewScreen"/>——
        /// 卡牌大小与滚动行为和游戏里的牌堆完全一致，不需要自己算缩放。
        /// </summary>
        private void OpenCodex()
        {
            var screen = OpenOverlay<CardListViewScreen>(CardListViewScreen.ResourcePath);
            if (screen == null)
            {
                return;
            }

            var content = UnityEngine.Resources.Load<TurnCard.Game.Data.BattleContent>("BattleContent");
            var cards = new System.Collections.Generic.List<TurnCard.Game.Data.CardDefinition>();
            if (content != null && content.Cards != null)
            {
                foreach (var card in content.Cards)
                {
                    if (card != null)
                    {
                        cards.Add(card);
                    }
                }
            }

            cards.Sort((a, b) => a.Id.CompareTo(b.Id));

            screen.SetHeader("卡牌图鉴", "共 " + cards.Count + " 张");
            screen.OnCloseRequested = () =>
                CloseOverlay(screen.GetComponent<UnityGameFramework.Runtime.UIForm>());
            screen.ShowCards(cards, null);
        }
    }
}
