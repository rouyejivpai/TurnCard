using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 剧场右上角悬挂的「牌组」告示牌。
    ///
    /// 两根绳子从画面上边缘垂下来挂着木牌：鼠标移上去整块牌子沿绳子弹性下滑
    /// （<see cref="Ease.OutElastic"/>），移开回弹；点击打开玩家的牌组列表
    /// （复用牌堆的 <see cref="CardListViewScreen"/>）。
    ///
    /// 绳子是平铺出来的，长度跟着下滑量走，所以看起来是真挂着，而不是整块平移。
    /// 结构全部在运行时搭：这里只是个挂件，不值得为它单开一个预制体，
    /// 也就不会和 UIBind 的索引式绑定打架。
    /// </summary>
    public sealed class DeckSign : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private const string BoardResource = "Art/UI/battle/deck_sign_board";
        private const string RopeResource = "Art/UI/battle/deck_sign_rope";

        /// <summary>美术像素 → UI 单位。1.6 倍和卡牌同一档，保持像素颗粒感。</summary>
        private const float Scale = 1.6f;

        private const float BoardWidth = 120f * Scale;
        private const float BoardHeight = 64f * Scale;
        private const float RopeWidth = 8f * Scale;

        /// <summary>挂点相对屏幕上边缘的偏移（正 = 出屏，绳子看起来从画外垂下来）。</summary>
        private const float HingeY = 30f;

        /// <summary>静止时牌子顶边到挂点的距离。</summary>
        private const float RestDrop = 76f;

        /// <summary>悬停时再往下拉多少。</summary>
        private const float HoverDrop = RestDrop + 44f;

        private const float DropSeconds = 0.55f;
        private const float ReturnSeconds = 0.26f;

        private RectTransform m_Root;
        private RectTransform m_Board;
        private RectTransform m_RopeLeft;
        private RectTransform m_RopeRight;
        private System.Action m_OnClick;
        private Tween m_Tween;
        private float m_Drop;

        /// <summary>当前是否悬停（面板打开时用来压制回弹）。</summary>
        public bool IsHovered { get; private set; }

        /// <summary>在 <paramref name="parent"/> 的右上角挂一块牌子；点击时回调 <paramref name="onClick"/>。</summary>
        public static DeckSign Create(RectTransform parent, System.Action onClick)
        {
            var go = new GameObject("DeckSign", typeof(RectTransform), typeof(Image));
            var root = (RectTransform)go.transform;
            root.SetParent(parent, false);
            root.anchorMin = new Vector2(1f, 1f);
            root.anchorMax = new Vector2(1f, 1f);
            root.pivot = new Vector2(0.5f, 1f);
            // 覆盖牌子静止与下探两个位置的并集，否则指针一离开牌子就会抖着回弹
            root.sizeDelta = new Vector2(250f, 250f);
            root.anchoredPosition = new Vector2(-172f, HingeY);

            var sign = go.AddComponent<DeckSign>();
            sign.m_Root = root;
            sign.m_OnClick = onClick;
            sign.Build();
            return sign;
        }

        private void Build()
        {
            // 透明但可接收射线：悬停判定靠它，牌子位移不会把指针甩出判定区
            var hover = m_Root.GetComponent<Image>();
            hover.color = new Color(1f, 1f, 1f, 0f);
            hover.raycastTarget = true;

            Sprite ropeSprite = Resources.Load<Sprite>(RopeResource);
            Sprite boardSprite = Resources.Load<Sprite>(BoardResource);

            if (boardSprite == null)
            {
                Debug.LogWarning("[DeckSign] 缺少美术 Resources/" + BoardResource + "，牌子只剩文字");
            }

            // 绳子要对准木牌上的两个金眼圈（美术里在 x=30 / x=90，牌宽 120）
            m_RopeLeft = CreateRope("RopeLeft", ropeSprite, -30f * Scale);
            m_RopeRight = CreateRope("RopeRight", ropeSprite, 30f * Scale);

            var boardRect = UiFactory.CreateRect(m_Root, "Board");
            boardRect.anchorMin = new Vector2(0.5f, 1f);
            boardRect.anchorMax = new Vector2(0.5f, 1f);
            boardRect.pivot = new Vector2(0.5f, 1f);
            boardRect.sizeDelta = new Vector2(BoardWidth, BoardHeight);
            m_Board = boardRect;

            var image = boardRect.gameObject.AddComponent<Image>();
            image.sprite = boardSprite;
            image.raycastTarget = true;
            if (boardSprite == null)
            {
                image.enabled = false;
            }

            var button = boardRect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(OnBoardClicked);

            // 题字落在木牌凹进去的板面上（板面中心比木牌中心低约 3 美术像素）
            TextMeshProUGUI label = UiFactory.CreateLabel(boardRect, "Label", "牌组",
                30f, new Color(0.98f, 0.80f, 0.57f), new Vector2(BoardWidth, BoardHeight * 0.6f),
                new Vector2(0.5f, 0.5f), new Vector2(0f, -3f * Scale));
            label.fontStyle = FontStyles.Bold;
            label.raycastTarget = false;

            m_Drop = RestDrop;
            Apply();
        }

        private RectTransform CreateRope(string name, Sprite sprite, float x)
        {
            RectTransform rope = UiFactory.CreateRect(m_Root, name);
            rope.anchorMin = new Vector2(0.5f, 1f);
            rope.anchorMax = new Vector2(0.5f, 1f);
            rope.pivot = new Vector2(0.5f, 1f);
            rope.anchoredPosition = new Vector2(x, 0f);
            rope.sizeDelta = new Vector2(RopeWidth, RestDrop);

            var image = rope.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Tiled;
            image.raycastTarget = false;
            if (sprite == null)
            {
                image.enabled = false;
            }

            return rope;
        }

        private void OnBoardClicked()
        {
            // 点开面板前先落回静止位，关掉面板时不会看到牌子卡在半空
            IsHovered = false;
            MoveTo(RestDrop, ReturnSeconds, Ease.OutCubic);
            m_OnClick?.Invoke();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            IsHovered = true;
            MoveTo(HoverDrop, DropSeconds, Ease.OutElastic);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            IsHovered = false;
            MoveTo(RestDrop, ReturnSeconds, Ease.OutCubic);
        }

        /// <summary>把牌子摆回静止位（面板关闭、窗口重开时用）。</summary>
        public void ResetToRest()
        {
            IsHovered = false;
            MoveTo(RestDrop, ReturnSeconds, Ease.OutCubic);
        }

        private void MoveTo(float target, float seconds, Ease ease)
        {
            if (m_Tween != null && m_Tween.IsActive())
            {
                m_Tween.Kill();
            }

            m_Tween = DOTween.To(() => m_Drop, value =>
                {
                    m_Drop = value;
                    Apply();
                }, target, seconds)
                .SetEase(ease)
                .SetUpdate(true);
        }

        /// <summary>按当前下滑量摆牌子和绳长。</summary>
        private void Apply()
        {
            m_Board.anchoredPosition = new Vector2(0f, -m_Drop);
            var ropeSize = new Vector2(RopeWidth, m_Drop);
            m_RopeLeft.sizeDelta = ropeSize;
            m_RopeRight.sizeDelta = ropeSize;
        }

        private void OnDestroy()
        {
            if (m_Tween != null && m_Tween.IsActive())
            {
                m_Tween.Kill();
            }
        }
    }
}
