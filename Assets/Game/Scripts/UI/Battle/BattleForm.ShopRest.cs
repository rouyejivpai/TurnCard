using System;
using System.Collections.Generic;
using TurnCard.Game;
using TurnCard.Game.Data;
using TurnCard.Game.Run;
using TurnCard.Game.UI;
using UnityGameFramework.Runtime;
using UnityEngine;

namespace Window.BattleForm
{
    /// <summary>
    /// 商店 / 火堆的实装流程。
    ///
    /// 两者走同一条路：选关点到 Shop/Rest 后，舞台先摆一张剧本卡（商人 / 火堆剪影），
    /// 点这张卡才打开对应的界面；界面里的操作完成后回到选关。
    ///
    /// 放在 BattleForm 的 partial 里，是为了复用 ShowStagePlaque / ShowRoutes / UIHost，
    /// 不把 BattleForm 再拆成独立的流程状态机。
    /// </summary>
    public partial class BattleForm
    {
        private const int ShopRemovePrice = 75;
        private const int ShopStockCount = 3;

        private sealed class ShopEntry
        {
            public CardDefinition Card;
            public int Price;
        }

        private readonly List<ShopEntry> m_ShopStock = new List<ShopEntry>();
        private CardGridScreen m_ShopScreen;
        private MenuScreen m_RestScreen;
        private CardListViewScreen m_ServiceList;
        private bool m_ShopActive;
        private bool m_RestActive;
        private bool m_ServiceResolved;

        // ------------------------------------------------------------------ 商店

        private void BeginShopStage()
        {
            m_ShopActive = true;
            BuildShopStock();
            ShowShopPlaque();
        }

        private void ShowShopPlaque()
        {
            if (!m_ShopActive)
            {
                return;
            }

            RunState run = RunState.Current;
            ShowStagePlaque(
                "商店 · " + m_ShopStock.Count + " 件",
                MapNodeType.Shop,
                $"金币 {run.Gold}　点击商人：买卡",
                OpenShop);
        }

        private void OpenShop()
        {
            if (!m_ShopActive)
            {
                return;
            }

            CloseScreen(m_ShopScreen);
            m_ShopScreen = null;

            // 优先用商店专用预制体（外观已烘焙在里面）；
            // 还没生成过就退回共用界面 + 运行时上色，保证能玩。
            bool dedicated = CardGridScreen.IsUsable(CardGridScreen.ShopResourcePath);
            CardGridScreen screen = UIHost.Shared.Open<CardGridScreen>(
                dedicated ? CardGridScreen.ShopResourcePath : CardGridScreen.ResourcePath);
            if (screen == null)
            {
                FinishShop("商店：界面打开失败");
                return;
            }

            m_ShopScreen = screen;
            RunState run = RunState.Current;

            if (!dedicated)
            {
                // 兜底：共用界面本身是纯色底，这里补背景、木牌和卡区对位
                screen.SetBackground("Art/UI/Shop/shop_bg_v1");
                screen.EnableTitlePlaque();
                screen.SetCardsAreaY(10f);
            }

            var cards = new List<CardDefinition>();
            foreach (ShopEntry entry in m_ShopStock)
            {
                cards.Add(entry.Card);
            }

            string subtitle = $"金币 {run.Gold}　剩余 {cards.Count} 件";
            string hint = cards.Count > 0 ? "点击卡牌购买；价格标在卡牌下方" : "售罄，点「离开」继续";
            screen.SetHeader("商店", subtitle, hint);
            screen.ShowCards(cards, 1f, Mathf.Max(1, cards.Count), BuyShopCard, ShopPriceBadge);

            // 商店不提供删牌：删牌只在火堆（免费）。这里只留「离开」。
            screen.AddButton("离开", () => FinishShop(string.Empty));
        }

        private string ShopPriceBadge(CardDefinition card)
        {
            if (card == null)
            {
                return null;
            }

            foreach (ShopEntry entry in m_ShopStock)
            {
                if (entry.Card != null && entry.Card.Id == card.Id)
                {
                    return entry.Price + " 金";
                }
            }

            return null;
        }

        private void BuyShopCard(CardDefinition card)
        {
            if (!m_ShopActive || card == null)
            {
                return;
            }

            int index = m_ShopStock.FindIndex(e => e.Card != null && e.Card.Id == card.Id);
            if (index < 0)
            {
                return;
            }

            ShopEntry entry = m_ShopStock[index];
            RunState run = RunState.Current;

            if (run.Gold < entry.Price)
            {
                // 买不起就留在货架，提示差多少，不扣钱
                if (m_ShopScreen != null)
                {
                    m_ShopScreen.SetHeader("商店", $"金币 {run.Gold}",
                        $"「{entry.Card.Front.DisplayName}」需要 {entry.Price} 金币，还差 {entry.Price - run.Gold}");
                }

                return;
            }

            if (!run.SpendGold(entry.Price))
            {
                return;
            }

            run.AddCard(entry.Card.Id);
            m_ShopStock.RemoveAt(index);
            RefreshShop();
        }

        private void OpenShopRemovePicker()
        {
            if (!m_ShopActive)
            {
                return;
            }

            RunState run = RunState.Current;
            if (run.Gold < ShopRemovePrice || run.Deck.Count <= 1)
            {
                return;
            }

            OpenServiceList("选择要删掉的牌", $"花费 {ShopRemovePrice} 金币", card =>
            {
                if (!m_ShopActive)
                {
                    return;
                }

                RunState current = RunState.Current;
                if (current.SpendGold(ShopRemovePrice))
                {
                    current.RemoveCard(card.Id);
                    CloseServiceList();
                    RefreshShop();
                }
            });
        }

        private void RefreshShop()
        {
            CloseScreen(m_ShopScreen);
            m_ShopScreen = null;

            if (m_ShopActive)
            {
                OpenShop();
            }
        }

        private void FinishShop(string hint)
        {
            m_ShopActive = false;
            CloseServiceList();
            CloseScreen(m_ShopScreen);
            m_ShopScreen = null;
            m_ShopStock.Clear();

            // 金币/牌组都变了，立刻落盘
            SaveRunProgress();
            ReturnToRoutes(hint);
        }

        /// <summary>货架：3 张，排除初始牌与正面状态牌，按稀有度定价。</summary>
        private void BuildShopStock()
        {
            m_ShopStock.Clear();

            BattleContent content = m_Content != null
                ? m_Content
                : Resources.Load<BattleContent>("BattleContent");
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

                if (card.Front.Type == CardType.Status)
                {
                    continue;
                }

                pool.Add(card);
            }

            for (int i = 0; i < ShopStockCount && pool.Count > 0; i++)
            {
                int index = UnityEngine.Random.Range(0, pool.Count);
                CardDefinition picked = pool[index];
                pool.RemoveAt(index);
                m_ShopStock.Add(new ShopEntry { Card = picked, Price = PriceOf(picked) });
            }
        }

        /// <summary>
        /// 卡牌售价：普通 50 / 精良 75 / 稀有 100 / 传说 125，
        /// 每张再叠一个 ±5 的随机浮动，同品质的牌不会永远同一个价。
        /// </summary>
        private static int PriceOf(CardDefinition card)
        {
            int basePrice;
            switch (card.Quality)
            {
                case CardQuality.Uncommon:
                    basePrice = 75;
                    break;
                case CardQuality.Rare:
                    basePrice = 100;
                    break;
                case CardQuality.Legendary:
                    basePrice = 125;
                    break;
                default:
                    basePrice = 50;
                    break;
            }

            // 至少 1 金，避免极端情况出现 0 或负数
            return Mathf.Max(1, basePrice + UnityEngine.Random.Range(-5, 6));
        }

        // ------------------------------------------------------------------ 火堆

        private void BeginRestStage()
        {
            m_RestActive = true;
            m_ServiceResolved = false;
            ShowRestPlaque();
        }

        private static int RestHealAmount
        {
            get { return Mathf.Max(1, RunState.Current.MaxHp * 3 / 10); }
        }

        private void ShowRestPlaque()
        {
            if (!m_RestActive)
            {
                return;
            }

            RunState run = RunState.Current;
            int heal = Mathf.Min(RestHealAmount, run.MaxHp - run.Hp);
            string rest = run.Hp >= run.MaxHp ? "生命已满" : $"休息 +{heal}";
            ShowStagePlaque(
                "火堆",
                MapNodeType.Rest,
                $"生命 {run.Hp}/{run.MaxHp}　点击火堆：{rest} / 免费删一张",
                OpenRestMenu);
        }

        /// <summary>火堆选项：休息 / 免费删牌 / 离开，只能选一项。</summary>
        private void OpenRestMenu()
        {
            if (!m_RestActive)
            {
                return;
            }

            CloseScreen(m_RestScreen);
            m_RestScreen = null;

            // 优先用火堆专用预制体（外观已烘焙在里面）；
            // 还没生成过就退回共用界面 + 运行时上色，保证能玩。
            bool dedicated = MenuScreen.IsUsable(MenuScreen.RestResourcePath);
            MenuScreen screen = UIHost.Shared.Open<MenuScreen>(
                dedicated ? MenuScreen.RestResourcePath : MenuScreen.ResourcePath);
            if (screen == null)
            {
                FinishRest("火堆：界面打开失败");
                return;
            }

            m_RestScreen = screen;
            RunState run = RunState.Current;
            int heal = Mathf.Min(RestHealAmount, run.MaxHp - run.Hp);
            bool full = run.Hp >= run.MaxHp;

            screen.SetTitle("火堆");
            screen.SetSubtitle($"生命 {run.Hp}/{run.MaxHp}　只能选一项");

            if (!dedicated)
            {
                // 兜底：共用界面本身是纯色底，这里补背景和木牌
                screen.SetBackground("Art/UI/Rest/rest_bg");
                screen.EnableTitlePlaque();
            }

            screen.AddButton(full ? "生命已满，无需休息" : $"休息，回复 {heal} 点生命", () =>
            {
                if (!m_RestActive || m_ServiceResolved)
                {
                    return;
                }

                int healed = RunState.Current.RestHeal();
                m_ServiceResolved = true;
                FinishRest(healed > 0
                    ? $"火堆：回复 {healed} 点生命"
                    : "火堆：生命已满");
            }, !full, "Art/UI/Service/icon_rest");

            screen.AddButton("免费删掉一张牌", () =>
            {
                if (!m_RestActive || m_ServiceResolved)
                {
                    return;
                }

                OpenRestRemovePicker();
            }, run.Deck.Count > 1, "Art/UI/Service/icon_remove");

            screen.AddButton("什么都不做，离开", () =>
            {
                if (!m_RestActive || m_ServiceResolved)
                {
                    return;
                }

                m_ServiceResolved = true;
                FinishRest("火堆：什么也没做");
            });
        }

        private void OpenRestRemovePicker()
        {
            if (!m_RestActive || m_ServiceResolved)
            {
                return;
            }

            OpenServiceList("选择要删掉的牌", "火堆：免费删一张", card =>
            {
                if (!m_RestActive || m_ServiceResolved)
                {
                    return;
                }

                RunState.Current.RemoveCard(card.Id);
                m_ServiceResolved = true;
                CloseServiceList();
                FinishRest("火堆：已删掉一张牌");
            });
        }

        private void FinishRest(string hint)
        {
            m_RestActive = false;
            m_ServiceResolved = false;
            CloseServiceList();
            CloseScreen(m_RestScreen);
            m_RestScreen = null;

            // 回血/删牌都改了整局状态，立刻落盘
            SaveRunProgress();
            ReturnToRoutes(hint);
        }

        /// <summary>
        /// 把当前整局进度写盘（战斗 / 商店 / 火堆 结束时各调一次）。
        ///
        /// 以前整局只在设置界面的「保存」按钮里落盘，所以中途退出等于整局白打。
        /// </summary>
        private static void SaveRunProgress()
        {
            RunState run = RunState.Current;
            if (run == null)
            {
                return;
            }

            SaveSystem.SaveRun(run);
        }

        // ------------------------------------------------------------------ 共用

        /// <summary>删牌选择器：全屏牌组列表，选一张回调；关掉列表回到原来的商店/火堆界面。</summary>
        private CardListViewScreen OpenServiceList(string title, string subtitle,
            Action<CardDefinition> onPick)
        {
            CloseServiceList();

            CardListViewScreen list = UIHost.Shared.Open<CardListViewScreen>(
                CardListViewScreen.ResourcePath);
            if (list == null)
            {
                return null;
            }

            m_ServiceList = list;
            list.SetHeader(title, subtitle);
            list.ShowCards(BuildDeckDefinitions(), onPick);
            list.OnCloseRequested = CloseServiceList;
            return list;
        }

        private List<CardDefinition> BuildDeckDefinitions()
        {
            BattleContent content = m_Content != null
                ? m_Content
                : Resources.Load<BattleContent>("BattleContent");
            if (content == null)
            {
                return new List<CardDefinition>();
            }

            return new List<CardDefinition>(RunState.Current.ResolveDeck(content));
        }

        private void CloseServiceList()
        {
            CloseScreen(m_ServiceList);
            m_ServiceList = null;
        }

        /// <summary>完成商店/火堆后回到选关，并把被舞台摄位隐藏的「结束回合」恢复。</summary>
        private void ReturnToRoutes(string hint)
        {
            if (btnEndTurn != null)
            {
                btnEndTurn.gameObject.SetActive(true);
            }

            if (string.IsNullOrEmpty(hint))
            {
                ClearHint();
            }
            else
            {
                ShowHint(hint);
            }

            ShowRoutes();
        }

        /// <summary>关闭窗口时把商店/火堆的浮层一起收掉，避免关掉战斗界面后浮层留在屏幕上。</summary>
        private void CloseStageServiceScreens()
        {
            m_ShopActive = false;
            m_RestActive = false;
            m_ServiceResolved = false;
            CloseServiceList();
            CloseScreen(m_ShopScreen);
            m_ShopScreen = null;
            CloseScreen(m_RestScreen);
            m_RestScreen = null;
            m_ShopStock.Clear();
        }

        private static void CloseScreen(Component screen)
        {
            if (screen == null)
            {
                return;
            }

            var form = screen.GetComponent<UIForm>();
            if (form != null)
            {
                UIHost.Shared.Close(form);
            }
        }
    }
}
