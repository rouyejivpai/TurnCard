using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using TurnCard.Game.Battle;
using TurnCard.Game.Data;
using TurnCard.UIBind;
using UnityEngine;
using UnityEngine.UI;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 卡牌列表界面：全屏展示。牌堆、弃牌堆、牌组、删牌都复用它。
    ///
    /// 结构与坐标来自预制体 <c>Resources/UI/Flow/CardListViewScreenWindow</c>（UIBind 绑定）：
    /// <code>
    /// btnOverlay（整屏遮罩，点击关闭）
    /// goPanel（整屏容器，吃点击）
    ///   ├─ btnClose（左上角像素「退出」按钮：✕ 图标 + 文字，点它同样关闭）
    ///   ├─ txtTitle / txtSubtitle
    ///   └─ scrollList（RectMask2D + ScrollRect，铺满标题以下区域）
    ///        └─ goContent（按行摆放卡牌）
    /// </code>
    /// 卡牌用真实 <see cref="CardView"/>，尺寸直接取预制体（不再按面板宽度缩放）；
    /// 每行几列由可视区宽度现算，所以窗口是全屏时牌阵也铺满全屏。
    /// 点卡是否回调由 <c>onPick</c> 决定。
    /// </summary>
    public partial class CardListViewScreen : UIBindWindow
    {
        /// <summary>预制体路径（Resources 下，无扩展名）。</summary>
        public const string ResourcePath = "UI/Flow/CardListViewScreenWindow";

        /// <summary>卡牌之间的间隙（横竖一致）。</summary>
        public const float CellGap = 22f;

        /// <summary>打开时从全透明淡入的时长（秒）。</summary>
        public const float FadeInSeconds = 0.35f;

        private readonly List<CardView> m_Cards = new List<CardView>();

        /// <summary>关闭回调，由打开方设置。</summary>
        public Action OnCloseRequested { get; set; }

        protected override void OnShow()
        {
            // 预制体里的字体是生成当时写进去的，这里统一成当前全局字体（像素字 + 回退链）
            UiFactory.EnsureFont(transform);

            // OnShow 可能被多次调用（重新打开），先清监听避免叠加
            if (btnOverlay != null)
            {
                btnOverlay.onClick.RemoveAllListeners();
                btnOverlay.onClick.AddListener(Close);
            }

            if (btnClose != null)
            {
                btnClose.onClick.RemoveAllListeners();
                btnClose.onClick.AddListener(Close);
            }

            PlayFadeIn();
        }

        /// <summary>
        /// 打开时从全透明淡到不透明：既包括黑色遮罩，也包括卡牌与标题，
        /// 所以视觉上是「画面由亮（能看见底下）」逐渐压暗、卡牌浮现。
        /// </summary>
        private void PlayFadeIn()
        {
            CanvasGroup group = GetComponent<CanvasGroup>();
            if (group == null)
            {
                group = gameObject.AddComponent<CanvasGroup>();
            }

            group.DOKill();
            group.alpha = 0f;
            group.DOFade(1f, FadeInSeconds)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true);
        }

        /// <summary>设置标题与副标题。</summary>
        public void SetHeader(string title, string subtitle = null)
        {
            if (txtTitle != null) txtTitle.text = title ?? string.Empty;
            if (txtSubtitle != null) txtSubtitle.text = subtitle ?? string.Empty;
        }

        /// <summary>
        /// 用真实卡牌实例展示（选牌流程用）：点击回调直接给回同一个 CardInstance，
        /// 这样翻面状态、临时保留标记都不会丢。
        /// </summary>
        public void ShowCards(IList<CardInstance> cards, Action<CardInstance> onPick)
        {
            // 直接用真实实例铺网格。
            // 之前这里把实例降级成 Definition 再重建，导致牌堆界面永远是"重置态"——
            // 翻到背面的牌会显示成正面，FreePlayed 这类标记也看不到。
            BuildCards(cards, onPick);
        }

        public void ShowCards(IList<CardDefinition> cards, Action<CardDefinition> onPick)
        {
            // 没有运行时实例的场合（牌库、删牌）：按定义临时造实例来展示
            var instances = new List<CardInstance>();
            if (cards != null)
            {
                foreach (CardDefinition definition in cards)
                {
                    if (definition != null)
                    {
                        instances.Add(new CardInstance(definition));
                    }
                }
            }

            BuildCards(instances, onPick == null
                ? null
                : new Action<CardInstance>(instance => onPick(instance.Definition)));
        }

        /// <summary>
        /// 按给定的卡牌实例铺网格。**渲染的必须是传进来的那个实例**，不能重建，
        /// 否则正反面、保留/免费标记在牌堆界面里都会显示成"重置态"。
        /// </summary>
        private void BuildCards(IList<CardInstance> cards, Action<CardInstance> onPick)
        {
            ClearCards();
            if (cards == null || cards.Count == 0 || goContent == null)
            {
                return;
            }

            // 卡牌尺寸只认预制体：牌堆里和手牌里是同一个大小
            float cardWidth = CardView.CardWidth;
            float cardHeight = CardView.CardHeight;

            int columns = ColumnsFor(cardWidth, cards.Count);
            int rows = Mathf.CeilToInt(cards.Count / (float)columns);
            float contentHeight = rows * cardHeight + (rows - 1) * CellGap + CellGap * 2f;

            // 内容宽度跟随可视区，高度按行数撑开，ScrollRect 才能正确滚动
            goContent.sizeDelta = new Vector2(0f, contentHeight);

            for (int i = 0; i < cards.Count; i++)
            {
                int row = i / columns;
                int column = i % columns;
                int inRow = Mathf.Min(columns, cards.Count - row * columns);

                float rowWidth = inRow * cardWidth + (inRow - 1) * CellGap;
                float left = -rowWidth * 0.5f + cardWidth * 0.5f;

                CardInstance instance = cards[i];
                if (instance == null)
                {
                    continue;
                }

                CardView view = CardView.Create(goContent, instance);

                // 卡牌自己会处理拖拽（战斗里拖出牌），会吃掉列表的拖拽事件；
                // 挂一个转发器，让「按住列表拖」也能滚动。
                var relay = view.gameObject.GetComponent<ScrollDragRelay>();
                if (relay == null)
                {
                    relay = view.gameObject.AddComponent<ScrollDragRelay>();
                }

                relay.Target = scrollList;

                // 战斗里打开牌组列表时也显示真实数值（非战斗时自动保持原值）
                CardPreviewSource.Apply(view, instance.Face);

                // 卡牌锚点在内容区中心（CardView 默认 0.5/0.5），所以从顶部往下算时要减去半高
                float centerY = contentHeight * 0.5f;
                view.SetHome(new Vector2(
                    left + column * (cardWidth + CellGap),
                    centerY - CellGap - cardHeight * 0.5f - row * (cardHeight + CellGap)));

                view.ChoiceMode = onPick != null;
                view.Interactable = onPick != null;

                if (onPick != null)
                {
                    CardInstance picked = instance;
                    view.Clicked += _ => onPick(picked);
                }

                m_Cards.Add(view);
            }

            if (scrollList != null)
            {
                scrollList.verticalNormalizedPosition = 1f;
            }
        }

        /// <summary>
        /// 按可视区宽度算每行能放几张。全屏时是 6 列（1920 宽、270 宽的卡），
        /// 窄屏会自动减少列数，不再写死 5 列。
        /// </summary>
        private int ColumnsFor(float cardWidth, int cardCount)
        {
            float viewportWidth = 0f;
            if (scrollList != null && scrollList.viewport != null)
            {
                // 窗口刚创建时布局还没跑完，强制刷一次才能拿到本帧的真实宽度
                Canvas.ForceUpdateCanvases();
                viewportWidth = scrollList.viewport.rect.width;
            }

            if (viewportWidth < cardWidth)
            {
                // 兜底：按窗口宽度估算（左右各 56 的边距，见预制体）
                viewportWidth = Mathf.Max(cardWidth, ((RectTransform)transform).rect.width - 112f);
            }

            int columns = Mathf.FloorToInt((viewportWidth + CellGap) / (cardWidth + CellGap));
            return Mathf.Clamp(columns, 1, Mathf.Max(1, cardCount));
        }

        private void ClearCards()
        {
            foreach (CardView card in m_Cards)
            {
                if (card != null)
                {
                    Destroy(card.gameObject);
                }
            }

            m_Cards.Clear();
        }

        private void Close()
        {
            OnCloseRequested?.Invoke();
        }
    }
}
