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
    /// 商店（占位版）：在战斗界面的舞台区摆一个可点的「货架」，
    /// 点开是 3 张卡（按稀有度定价）+ 付费删牌。
    /// </summary>
    public sealed class ProcedureShop : FlowProcedureBase
    {
        /// <summary>删除卡牌的价格（火堆免费，商店收费）。</summary>
        private const int RemovePrice = 75;

        private const int StockCount = 3;

        private IFsm<IProcedureManager> m_Owner;
        private BattleForm m_StageForm;

        /// <summary>当前货架（卡牌定义 + 价格）。</summary>
        private readonly List<ShopEntry> m_Stock = new List<ShopEntry>();

        private sealed class ShopEntry
        {
            public CardDefinition Card;
            public int Price;
        }

        protected override void OnEnter(IFsm<IProcedureManager> procedureOwner)
        {
            base.OnEnter(procedureOwner);
            m_Owner = procedureOwner;

            BuildStock();

            BattleForm.PendingStageFlow = BeginStage;
            m_StageForm = Open<BattleForm>("UI/Battle/" + nameof(BattleForm) + "Window");
        }

        /// <summary>舞台区摆摊：点货架才弹列表。</summary>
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
                $"商店 · {m_Stock.Count} 件",
                MapNodeType.Shop,
                $"金币 {Run.Gold}　点击货架查看（买卡 / 删牌 {RemovePrice}）",
                OpenShelves);
        }

        /// <summary>货架列表：显示价格，买不起的标灰。</summary>
        private void OpenShelves()
        {
            CardGridScreen screen = OpenOverlay<CardGridScreen>(CardGridScreen.ResourcePath);
            if (screen == null)
            {
                return;
            }

            var cards = new List<CardDefinition>();
            string hint = $"金币 {Run.Gold}　" + BuildPriceList();
            foreach (ShopEntry entry in m_Stock)
            {
                cards.Add(entry.Card);
            }

            screen.SetHeader("商店", hint, "点卡牌购买；也可以花钱删牌");
            screen.ShowCards(cards, 1.1f, Mathf.Max(1, cards.Count), Buy);

            screen.AddButton($"删掉一张牌（{RemovePrice} 金币）", ShowRemovePicker,
                Run.Gold >= RemovePrice && Run.Deck.Count > 1);
            screen.AddButton("离开", Finish);
        }

        private string BuildPriceList()
        {
            string text = string.Empty;
            foreach (ShopEntry entry in m_Stock)
            {
                text += entry.Card.Front.DisplayName + " " + entry.Price + "　";
            }

            return text;
        }

        private void Buy(CardDefinition card)
        {
            int index = m_Stock.FindIndex(e => e.Card != null && e.Card.Id == card.Id);
            if (index < 0)
            {
                return;
            }

            ShopEntry entry = m_Stock[index];
            if (!Run.SpendGold(entry.Price))
            {
                ShowPlaque();
                OpenShelves();
                return;
            }

            Run.AddCard(entry.Card.Id);
            m_Stock.RemoveAt(index);

            ShowPlaque();
            OpenShelves();
        }

        private void ShowRemovePicker()
        {
            CardListViewScreen list = OpenOverlay<CardListViewScreen>(CardListViewScreen.ResourcePath);
            if (list == null)
            {
                return;
            }

            list.SetHeader("选择要删掉的牌", $"花费 {RemovePrice} 金币");
            list.ShowCards(BuildDeckCards(), card =>
            {
                if (Run.SpendGold(RemovePrice))
                {
                    Run.RemoveCard(card.Id);
                }

                ShowPlaque();
                OpenShelves();
            });

            list.OnCloseRequested = () =>
            {
                ShowPlaque();
                OpenShelves();
            };
        }

        /// <summary>货架：3 张，排除初始牌与状态牌，按稀有度定价。</summary>
        private void BuildStock()
        {
            m_Stock.Clear();

            var content = Resources.Load<BattleContent>("BattleContent");
            if (content == null || content.Cards == null)
            {
                return;
            }

            var pool = new List<CardDefinition>();
            foreach (CardDefinition card in content.Cards)
            {
                if (card == null || card.StarterCount > 0)
                {
                    continue;
                }

                // 正面是状态牌的不上架（状态牌不该被买）
                if (card.Front.Type == CardType.Status)
                {
                    continue;
                }

                pool.Add(card);
            }

            for (int i = 0; i < StockCount && pool.Count > 0; i++)
            {
                int index = Random.Range(0, pool.Count);
                CardDefinition picked = pool[index];
                pool.RemoveAt(index);
                m_Stock.Add(new ShopEntry { Card = picked, Price = PriceOf(picked) });
            }
        }

        /// <summary>按稀有度定价：普通 50 / 精良 75 / 稀有 100 / 传说 125。</summary>
        private static int PriceOf(CardDefinition card)
        {
            switch (card.Quality)
            {
                case CardQuality.Uncommon:
                    return 75;
                case CardQuality.Rare:
                    return 100;
                case CardQuality.Legendary:
                    return 125;
                default:
                    return 50;
            }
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
