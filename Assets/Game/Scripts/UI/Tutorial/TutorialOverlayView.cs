using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 新手教程的通用视图：四块黑边挖一个洞、金色聚焦框、顶部文本框与「继续」按钮。
    ///
    /// 这是**独立物件预制体**（Resources/UI/Battle/TutorialOverlay），
    /// 不参与 BattleFormWindow 的 UIBind 索引绑定，避免打乱已有窗口。
    /// 结构与排版只在预制体里；代码只负责算洞的位置、填文字。
    /// </summary>
    public sealed class TutorialOverlayView : MonoBehaviour
    {
        public const string PrefabResourcePath = "UI/Battle/TutorialOverlay";

        [Header("根")]
        [SerializeField] private RectTransform m_Rect;
        [SerializeField] private CanvasGroup m_Group;

        [Header("遮罩四边")]
        [SerializeField] private Image m_ScrimTop;
        [SerializeField] private Image m_ScrimBottom;
        [SerializeField] private Image m_ScrimLeft;
        [SerializeField] private Image m_ScrimRight;

        [Header("聚焦框")]
        [SerializeField] private RectTransform m_FocusFrame;
        [SerializeField] private CanvasGroup m_FocusGroup;
        [SerializeField] private Image m_FrameTop;
        [SerializeField] private Image m_FrameBottom;
        [SerializeField] private Image m_FrameLeft;
        [SerializeField] private Image m_FrameRight;

        [Header("文本框")]
        [SerializeField] private TextMeshProUGUI m_Title;
        [SerializeField] private TextMeshProUGUI m_Body;
        [SerializeField] private TextMeshProUGUI m_Step;
        [SerializeField] private TextMeshProUGUI m_ButtonCaption;
        [SerializeField] private Button m_BtnNext;

        private System.Action m_OnNext;

        /// <summary>当前聚焦对象。手牌布局/卡牌位置会在展示后继续变化，洞要跟着走。</summary>
        private RectTransform m_Focus;
        private TutorialFocus m_FocusKind;

        public bool IsVisible
        {
            get { return gameObject.activeSelf; }
        }

        /// <summary>按预制体创建。预制体缺失时报错并返回 null，教程静默不播，不影响战斗。</summary>
        public static TutorialOverlayView Create(Transform parent)
        {
            TutorialOverlayView prefab = Resources.Load<TutorialOverlayView>(PrefabResourcePath);
            if (prefab == null)
            {
                Debug.LogError("[教程] 缺少预制体 Resources/" + PrefabResourcePath +
                               "，请先运行 Tools/TurnCard/生成新手引导预制体");
                return null;
            }

            TutorialOverlayView view = Instantiate(prefab, parent, false);
            view.name = "TutorialOverlay";
            view.Initialize();
            return view;
        }

        private void Initialize()
        {
            if (m_Rect == null)
            {
                m_Rect = (RectTransform)transform;
            }

            if (m_Group == null)
            {
                m_Group = GetComponent<CanvasGroup>();
            }

            // 预制体里存的可能是卡面用的像素字体；教程统一走全局字体
            UiFactory.EnsureFont(transform);

            if (m_BtnNext != null)
            {
                m_BtnNext.onClick.RemoveAllListeners();
                m_BtnNext.onClick.AddListener(OnNextClicked);
            }

            Hide(true);
        }

        public void Show(TutorialStep step, RectTransform focus, System.Action onNext)
        {
            if (step == null)
            {
                return;
            }

            gameObject.SetActive(true);
            transform.SetAsLastSibling();

            m_OnNext = onNext;

            m_Group.DOKill();
            m_Group.alpha = 0f;
            m_Group.interactable = true;
            m_Group.blocksRaycasts = true;
            m_Group.DOFade(1f, 0.15f).SetEase(Ease.OutQuad).SetUpdate(true);

            m_Title.text = step.Title;
            m_Body.text = step.Body;
            m_Step.text = step.StepLabel;
            m_ButtonCaption.text = step.ButtonLabel;

            if (m_BtnNext != null)
            {
                m_BtnNext.interactable = true;
            }

            m_Focus = focus;
            m_FocusKind = step.Focus;
            ApplyHole(step.Focus, focus);
            StartFocusPulse();
        }

        public void Hide(bool immediate = false)
        {
            m_OnNext = null;
            m_Focus = null;

            if (m_Group == null)
            {
                gameObject.SetActive(false);
                return;
            }

            m_Group.DOKill();
            if (m_FocusGroup != null)
            {
                m_FocusGroup.DOKill();
            }

            m_Group.interactable = false;
            m_Group.blocksRaycasts = false;

            if (immediate)
            {
                m_Group.alpha = 0f;
                gameObject.SetActive(false);
                return;
            }

            m_Group.DOFade(0f, 0.12f).SetEase(Ease.InQuad).SetUpdate(true).OnComplete(() =>
            {
                if (this != null)
                {
                    gameObject.SetActive(false);
                }
            });
        }

        private void Update()
        {
            // 手牌布局、卡牌位移在教程显示后仍可能变化（发牌补间、翻面），
            // 洞跟着目标走，避免框在旧位置。
            if (!IsVisible || m_Focus == null)
            {
                return;
            }

            ApplyHole(m_FocusKind, m_Focus);
        }

        private void OnNextClicked()
        {
            if (m_BtnNext != null)
            {
                // 防止同一帧连点两次，直接跳两步
                m_BtnNext.interactable = false;
            }

            System.Action callback = m_OnNext;
            m_OnNext = null;
            callback?.Invoke();
        }

        private void ApplyHole(TutorialFocus focusKind, RectTransform focus)
        {
            if (focus == null)
            {
                SetFullScrim();
                return;
            }

            // 目标的世界角点 → overlay 局部坐标。不依赖 Canvas 的 renderMode。
            var corners = new Vector3[4];
            focus.GetWorldCorners(corners);

            Vector3 min = m_Rect.InverseTransformPoint(corners[0]);
            Vector3 max = min;
            for (int i = 1; i < 4; i++)
            {
                Vector3 local = m_Rect.InverseTransformPoint(corners[i]);
                min = Vector3.Min(min, local);
                max = Vector3.Max(max, local);
            }

            Rect rect = m_Rect.rect;
            float pad = focusKind == TutorialFocus.Hand ? 16f
                : focusKind == TutorialFocus.EndTurnButton ? 14f
                : 10f;

            float x0 = Mathf.Clamp(min.x - pad, rect.xMin, rect.xMax);
            float x1 = Mathf.Clamp(max.x + pad, rect.xMin, rect.xMax);
            float y0 = Mathf.Clamp(min.y - pad, rect.yMin, rect.yMax);
            float y1 = Mathf.Clamp(max.y + pad, rect.yMin, rect.yMax);

            float width = rect.width;
            float height = rect.height;

            // 四块黑边：用「距离四条边」的像素拉，洞本身不画东西
            float left = x0 - rect.xMin;
            float right = x1 - rect.xMin;
            float bottom = y0 - rect.yMin;
            float top = y1 - rect.yMin;

            SetScrim(m_ScrimTop, new Vector2(0f, top), new Vector2(0f, 0f));
            SetScrim(m_ScrimBottom, new Vector2(0f, 0f), new Vector2(0f, -(height - bottom)));
            SetScrim(m_ScrimLeft, new Vector2(0f, bottom), new Vector2(-(width - left), -top));
            SetScrim(m_ScrimRight, new Vector2(right, bottom), new Vector2(0f, -top));

            if (m_FocusFrame != null)
            {
                m_FocusFrame.gameObject.SetActive(true);
                m_FocusFrame.anchorMin = Vector2.zero;
                m_FocusFrame.anchorMax = Vector2.one;
                m_FocusFrame.offsetMin = Vector2.zero;
                m_FocusFrame.offsetMax = Vector2.zero;
            }

            float cx = (x0 + x1) * 0.5f;
            float cy = (y0 + y1) * 0.5f;
            float holeWidth = x1 - x0;
            float holeHeight = y1 - y0;

            PlaceBar(m_FrameTop, new Vector2(cx, y1), new Vector2(holeWidth + 8f, 3f));
            PlaceBar(m_FrameBottom, new Vector2(cx, y0), new Vector2(holeWidth + 8f, 3f));
            PlaceBar(m_FrameLeft, new Vector2(x0, cy), new Vector2(3f, holeHeight));
            PlaceBar(m_FrameRight, new Vector2(x1, cy), new Vector2(3f, holeHeight));
        }

        private static void SetScrim(Image image, Vector2 offsetMin, Vector2 offsetMax)
        {
            if (image == null)
            {
                return;
            }

            var rect = (RectTransform)image.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        private void SetFullScrim()
        {
            // 没有聚焦对象：整屏压暗，不显示聚焦框
            SetScrim(m_ScrimTop, Vector2.zero, Vector2.zero);
            SetScrim(m_ScrimBottom, Vector2.zero, new Vector2(0f, -m_Rect.rect.height));
            SetScrim(m_ScrimLeft, Vector2.zero, new Vector2(0f, 0f));
            SetScrim(m_ScrimRight, Vector2.zero, new Vector2(0f, 0f));

            if (m_FocusGroup != null)
            {
                m_FocusGroup.DOKill();
                m_FocusGroup.alpha = 0f;
            }
        }

        private static void PlaceBar(Image bar, Vector2 position, Vector2 size)
        {
            if (bar == null)
            {
                return;
            }

            var rect = (RectTransform)bar.transform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private void StartFocusPulse()
        {
            if (m_FocusGroup == null)
            {
                return;
            }

            m_FocusGroup.DOKill();
            m_FocusGroup.alpha = 0.55f;
            m_FocusGroup.DOFade(0.95f, 0.8f)
                .SetEase(Ease.InOutSine)
                .SetLoops(-1, LoopType.Yoyo)
                .SetUpdate(true);
        }
    }
}
