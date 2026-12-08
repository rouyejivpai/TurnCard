using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using TurnCard.Game.Battle;
using TurnCard.Game.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 一张卡牌的视图。**正反两面各自有一套完整的卡面**（背景、费用、名称、类型、描述），
    /// 背面在构建时就旋转了 180°，翻面时旋转整张卡，转到 90° 时切换两面显隐，
    /// 因此玩家看到的是背面自己的字，而不是把正面内容换掉。
    ///
    /// 卡牌预制体 <c>Resources/UI/CardView</c> 提供视觉节点；预制体缺失时退回代码搭建。
    /// 敌人卡与背面预览也复用它。
    /// </summary>
    public sealed class CardView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler,
        IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler, ICardFlipView
    {
        // ---- 卡牌尺寸 ----
        // 唯一事实来源是 CardView.prefab 根节点的 RectTransform 尺寸（当前 270×324 = 180×216 卡框 ×1.5）。
        // 代码不推导、不硬编码布局尺寸：想改卡牌多大，直接改预制体；想让卡面内部怎么摆，也在预制体里摆。
        //
        // 所有界面（手牌 / 牌堆 / 牌组 / 奖励 / 商店）创建卡牌时一律用预制体尺寸（Create 不传 scale），
        // 不再有「手牌单独放大 1.5 倍」这类按场景缩放的规则。需要聚焦放大的地方（翻面预览）
        // 才显式传 scale，那属于"放大镜"，不是卡牌的基础尺寸。
        //
        // 下面两个只是「只读派生值」，给手牌扇形、网格、牌堆、预览面板这些需要知道卡牌多大的系统用。

        /// <summary>卡牌在预制体里定义的显示尺寸。</summary>
        public static Vector2 DefaultSize
        {
            get
            {
                if (!s_DefaultSize.HasValue)
                {
                    CardView prefab = LoadPrefab();
                    if (prefab == null)
                    {
                        Debug.LogError("[CardView] 缺少预制体 Resources/" + PrefabResourcePath +
                                       "，卡牌尺寸无从得知。卡牌结构只允许来自预制体。");
                        s_DefaultSize = Vector2.zero;
                    }
                    else
                    {
                        // 根节点是中心锚点，sizeDelta 就是实际尺寸
                        s_DefaultSize = ((RectTransform)prefab.transform).sizeDelta;
                    }
                }

                return s_DefaultSize.Value;
            }
        }

        private static Vector2? s_DefaultSize;

        /// <summary>卡牌宽度（读自预制体）。</summary>
        public static float CardWidth => DefaultSize.x;

        /// <summary>卡牌高度（读自预制体）。</summary>
        public static float CardHeight => DefaultSize.y;

        /// <summary>
        /// 本实例实际占用的显示宽度 = 预制体尺寸 × 自身 localScale。
        /// 排版、间距、碰撞一律用这个，不能用 <see cref="CardWidth"/>——
        /// 后者只是预制体里的原始尺寸，卡片被 Create(scale) 放大后会不一致。
        /// </summary>
        public float RenderedWidth => CardWidth * m_BaseScale;

        /// <summary>本实例实际占用的显示高度。</summary>
        public float RenderedHeight => CardHeight * m_BaseScale;

        /// <summary>
        /// 这张卡展示的是不是**玩家自己的牌**。
        ///
        /// 奖励三选一、商店货架上的卡还不属于玩家，显示时不能套用场面 buff
        /// （力量、虚弱…），否则会出现「奖励页的卡写着被强化过的伤害」这种错。
        /// 默认 true；由 <c>CardGridScreen.ShowCards</c> 在创建非玩家卡时置 false。
        /// </summary>
        public bool BelongsToPlayer { get; set; } = true;

        // 卡框美术原生尺寸（card_frame 180×216）。显示尺寸 = 美术尺寸 × CardScale，
        // 这个结果已经烘焙进 CardView.prefab 根节点，运行时不再乘一次。
        /// <summary>【仅编辑器】卡框美术原生宽度，用于生成预制体时的坐标基准。</summary>
        public const float CardArtWidth = 180f;

        /// <summary>【仅编辑器】卡框美术原生高度，用于生成预制体时的坐标基准。</summary>
        public const float CardArtHeight = 216f;

        /// <summary>【仅编辑器】美术像素 → 卡面内坐标的倍率（1.5 = 卡牌的最终显示倍率）。</summary>
        public const float CardScale = 1.5f;

        /// <summary>【仅编辑器】把「美术像素」换算成卡面内坐标。</summary>
        public static float ArtPixels(float artPixels) => artPixels * CardScale;
        public const float LiftOffset = 46f;
        public const float InspectHoverSeconds = 0.8f;

        private const string PrefabResourcePath = "UI/CardView";

        public static readonly Color AttackColor = new Color(0.55f, 0.20f, 0.22f);
        public static readonly Color SkillColor = new Color(0.16f, 0.34f, 0.52f);

        /// <summary>卡牌底色：中性色，不随类型变化。</summary>
        public static readonly Color CardBase = new Color(0.16f, 0.16f, 0.19f);
        public static readonly Color PowerColor = new Color(0.36f, 0.26f, 0.52f);
        internal static readonly Color ArtPlaceholderColor = new Color(0f, 0f, 0f, 0.22f);

        /// <summary>一面卡牌的全部可视节点。</summary>
        [Serializable]
        public sealed class FaceWidgets
        {
            public RectTransform Root;
            public Image Background;
            public Image Art;

            /// <summary>类型宝石叠加层：由 CardTypeGemSet 按 CardType 配图。</summary>
            public Image Gem;

            public Image CostBadge;
            public TextMeshProUGUI CostText;
            public TextMeshProUGUI NameText;
            public TextMeshProUGUI TypeText;
            public TextMeshProUGUI DescriptionText;

            /// <summary>是否要把 Background 染成中性底色（整图模式不染，否则会把卡框图涂黑）。</summary>
            public bool TintBackground;
        }

        [Header("正面")]
        [SerializeField] private FaceWidgets m_FrontFace;

        [Header("背面（构建时已旋转 180°）")]
        [SerializeField] private FaceWidgets m_BackFace;

        [Header("卡面视图（正反共用 CardFace.prefab）")]
        [SerializeField] private CardFaceView m_FrontView;
        [SerializeField] private CardFaceView m_BackView;

        private static CardView s_Prefab;

        private RectTransform m_Rect;

        /// <summary>卡牌根节点的 RectTransform（外部做坐标换算时用）。</summary>
        public RectTransform Rect => m_Rect;
        private Canvas m_Canvas;
        private Vector2 m_HomePosition;
        private bool m_IsDragging;
        private bool m_ChoiceSelected;
        private bool m_ChoiceFocused;
        private Transform m_ChoiceReturnParent;
        private int m_ChoiceReturnSibling;
        private bool m_IsPlayingOut;
        private float m_BaseScale = 1f;
        private Tween m_FlipTween;

        /// <summary>当前翻面 tween 的完成回调。tween 被中途 Kill 时用它补发。</summary>
        private Action m_FlipCompletion;

        private struct QueuedFlip
        {
            public CardFaceSide Side;
            public float Duration;
            public System.Action Done;
        }

        private readonly System.Collections.Generic.Queue<QueuedFlip> m_FlipQueue =
            new System.Collections.Generic.Queue<QueuedFlip>();
        private Coroutine m_HoverRoutine;

        /// <summary>显示用的费用覆盖（贪婪免费额度）；null = 用卡面原始费用。</summary>
        private int? m_CostOverride;

        // 数值预览：{damage}/{armor} 显示成经过 buff 结算后的真实值
        private int? m_PreviewDamage;
        private int? m_PreviewArmor;
        private bool m_PreviewMark;
        private System.Collections.Generic.IReadOnlyDictionary<string, int> m_PreviewTokens;
        private string m_PreviewTokenSignature;

        private static Material s_GlowMaterial;

        /// <summary>描边材质资产（Resources 下，保证 shader 不被打包剔除）。</summary>
        private const string GlowMaterialResource = "UI/Card/CardOutline";

        private CardInspectService m_Inspect;
        private KeywordTooltipPanel m_KeywordTips;
        private CardFaceSide m_ShownSide = CardFaceSide.Front;
        private string m_FrontRaw = string.Empty;
        private string m_BackRaw = string.Empty;

        public CardInstance Card { get; private set; }

        /// <summary>是否允许这张卡请求「背面预览」。预览面板自己那张卡必须关掉，否则无限套娃。</summary>
        /// <summary>悬停时的放大倍率。</summary>
        public const float HoverScale = 1.25f;

        /// <summary>影子材质（只是 shader 载体，偏移/浓淡由 HandLayoutSettings 控制）。</summary>
        private const string ShadowResourcePath = "UI/Card/CardShadow";

        public bool AllowInspect = true;
        public Vector2 HomePosition => m_HomePosition;
        public bool Interactable { get; set; } = true;

        /// <summary>
        /// 选择模式：为 true 时任何牌（包括需要目标的攻击牌）点一下都会触发 Clicked。
        /// 用于「从牌组里选一张」这类场景。
        /// </summary>
        public bool ChoiceMode { get; set; }

        public bool IsDragging => m_IsDragging;
        public bool IsFlipping { get; private set; }
        public CardFaceSide ShownSide => m_ShownSide;

        /// <summary>
        /// 当前是否允许显示「翻面预览」。
        /// 被选中、正在拖拽、正在飞出、正在翻面时都不允许；预览服务每帧也会用它兜底。
        /// </summary>
        public bool CanShowInspect =>
            AllowInspect && Card != null && isActiveAndEnabled &&
            !m_IsDragging && !m_ChoiceSelected && !IsFlipping && !m_IsPlayingOut;

        public event Action<CardView> Clicked;
        public event Action<CardView, PointerEventData> DragMoved;
        public event Action<CardView, PointerEventData> DragFinished;

        /// <summary>
        /// 创建一张手牌（或牌堆陈列）的视图。
        /// scale 默认 1：直接采用预制体里定的卡牌尺寸。只有翻面预览这类"放大镜"才传别的倍率，
        /// 常规界面（手牌 / 牌堆 / 牌组 / 奖励 / 商店）不要再各传各的缩放。
        /// </summary>
        public static CardView Create(Transform parent, CardInstance card, float scale = 1f)
        {
            CardView view = InstantiateOrBuild(parent, scale);
            view.Card = card;
            view.BindCard(card);
            return view;
        }

        /// <summary>创建只用于展示的卡面，不绑定卡牌实例（敌人卡、背面预览）。</summary>
        public static CardView CreateDisplay(Transform parent, float scale = 1f)
        {
            return InstantiateOrBuild(parent, scale, false);
        }

        private static CardView InstantiateOrBuild(Transform parent, float scale, bool allowInspect = true)
        {
            CardView prefab = LoadPrefab();
            CardView view;

            if (prefab != null)
            {
                view = Instantiate(prefab, parent, false);
            }
            else
            {
                // 不再用代码兜底搭一套卡片结构：那等于让代码成为第二份布局真相，
                // 之后预制体怎么改都会被它盖掉。缺预制体就是配置错误，直接报出来。
                Debug.LogError("[CardView] 缺少预制体 Resources/" + PrefabResourcePath +
                               "，卡牌无法创建。卡片结构与布局只允许来自预制体。");
                return null;
            }

            // 必须在 Initialize 之前设置：Initialize 里可能会去创建预览面板
            view.AllowInspect = allowInspect;
            view.transform.localScale = Vector3.one * scale;
            view.Initialize();
            return view;
        }

        private static CardView LoadPrefab()
        {
            if (s_Prefab == null)
            {
                s_Prefab = Resources.Load<CardView>(PrefabResourcePath);
            }

            return s_Prefab;
        }

        private void Initialize()
        {
            m_Rect = (RectTransform)transform;
            m_Canvas = GetComponentInParent<Canvas>();
            m_BaseScale = m_Rect.localScale.x;

            if (AllowInspect && m_Canvas != null)
            {
                m_Inspect = CardInspectService.Ensure(m_Canvas.transform);
            }

            // 正反共用同一个卡面预制体：部件引用统一从视图取
            if (m_FrontView != null)
            {
                m_FrontFace = m_FrontView.ToWidgets();
            }

            if (m_BackView != null)
            {
                m_BackFace = m_BackView.ToWidgets();
            }

            NormalizeFaceRoot(m_FrontFace, false);
            NormalizeFaceRoot(m_BackFace, true);

            EnsureFont();
            ApplySkin(m_FrontFace);
            ApplySkin(m_BackFace);
        }

        /// <summary>
        /// 把卡面根统一成「0×0 + 居中锚点」。
        ///
        /// CardFace.prefab 里的子节点是按**相对卡牌中心**摆的：锚点虽然各不相同
        /// （Background 用 (0,0)、Cost 用 (0,1)、Name 用 (0.5,1)…），但在 0×0 的父级下
        /// 所有锚点都会塌缩到同一个点，实际位置只由 anchoredPosition 决定。
        /// 这就是为什么在预制体里编辑时位置是对的。
        ///
        /// 而 CardView.prefab 里这两个面是 stretch (0,0)-(1,1)，运行时被撑成
        /// CardWidth×CardHeight —— 父级一旦有真实尺寸，那些各不相同的锚点就各飞各的，
        /// 于是整张卡面偏移。这里把根拉回 0×0，让运行时和编辑时表现一致。
        ///
        /// **不要重置 localScale**：卡面的 1.5 倍放大就存在预制体里（CardFace 根节点的
        /// localScale）。在这里改成 1 会把预制体里定的尺寸又抹掉，正是「手牌另外放大、
        /// 其它地方变小」的根源。
        /// </summary>
        private static void NormalizeFaceRoot(FaceWidgets face, bool isBack)
        {
            if (face == null || face.Root == null)
            {
                return;
            }

            RectTransform root = face.Root;
            root.anchorMin = new Vector2(0.5f, 0.5f);
            root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.anchoredPosition = Vector2.zero;
            root.sizeDelta = Vector2.zero;
            root.localEulerAngles = isBack ? new Vector3(0f, 180f, 0f) : Vector3.zero;
        }

        /// <summary>
        /// 像素完美缩放：把期望倍率吸附到最接近的整数倍。
        ///
        /// 像素素材只有在「1 个美术像素 = 整数个设备像素」时才不会出现宽窄不一的像素。
        /// 对一张卡来说，这个比值是：
        ///     CardScale × 画布缩放（CanvasScaler 的 scaleFactor）× 任何祖先 localScale
        /// 三者乘积必须是整数。所以真正「自由缩放」时，只有整数倍能保持像素完美。
        /// </summary>
        public static float SnapToIntegerScale(float desired)
        {
            return Mathf.Max(1f, Mathf.Round(desired));
        }

        /// <summary>
        /// 当前这张卡「1 个美术像素」实际占了多少设备像素。
        /// 返回非整数（且不是 1/n）说明像素正在被不均匀拉伸，画面上会出现宽窄不一的像素。
        ///
        /// 算法：卡宽 = CardArtWidth × CardScale（画布单位），
        /// 画布单位 → 设备像素要乘 canvas.scaleFactor，
        /// 再乘上 CardView 自身被 Create(scale) / 悬停 改过的 localScale。
        /// </summary>
        public float DevicePixelsPerArtPixel()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            float canvasScale = canvas != null ? canvas.scaleFactor : 1f;
            float own = m_Rect != null ? m_Rect.localScale.x : 1f;
            return CardScale * own * canvasScale;
        }



        /// <summary>
        /// 补齐缺失的部件精灵。
        ///
        /// 现在卡牌模板就在 CardFace.prefab 里配（图、颜色、尺寸都序列化了），
        /// 所以这里只处理「预制体没配到图」的情况，作为兜底，不再覆盖预制体的设置。
        /// </summary>
        private static void ApplySkin(FaceWidgets face)
        {
            if (face == null || face.Root == null)
            {
                return;
            }

            var frame = face.Root.Find("Frame");
            if (frame != null)
            {
                var image = frame.GetComponent<Image>();
                if (image != null && image.sprite == null)
                {
                    CardSkin.ApplyFrame(image);
                }
            }

            BindPart(face.Root, "Banner", CardSkin.Banner);
            BindPart(face.Root, "CostBadge", CardSkin.Badge);
            BindPart(face.Root, "TypeChip", CardSkin.Chip);
            BindPart(face.Root, "DescPanel", CardSkin.Panel);
        }

        private static void BindPart(Transform root, string name, Sprite sprite)
        {
            if (sprite == null)
            {
                return;
            }

            Transform node = root.Find(name);
            if (node == null)
            {
                return;
            }

            var image = node.GetComponent<Image>();
            if (image != null && image.sprite == null)
            {
                image.sprite = sprite;
                image.type = Image.Type.Simple;
            }
        }

        private void EnsureFont()
        {
            TMP_FontAsset font = UiFactory.Font;
            TMP_FontAsset pixel = UiFactory.PixelFont;
            ApplyFont(m_FrontFace, font, pixel);
            ApplyFont(m_BackFace, font, pixel);
        }

        private static void ApplyFont(FaceWidgets face, TMP_FontAsset font, TMP_FontAsset pixel)
        {
            if (face == null)
            {
                return;
            }

            // 费用是纯数字：用像素字，和 HUD 的数字统一
            TMP_FontAsset costFont = pixel != null ? pixel : font;
            if (face.CostText != null && face.CostText.font != costFont) face.CostText.font = costFont;
            if (face.NameText != null && face.NameText.font != font) face.NameText.font = font;
            if (face.TypeText != null && face.TypeText.font != font) face.TypeText.font = font;
            if (face.DescriptionText != null && face.DescriptionText.font != font)
                face.DescriptionText.font = font;
        }

        /// <summary>
        /// 按规范尺寸搭建两面卡牌。编辑器预制体生成器与运行时兜底共用，
        /// 保证两边结构一致。
        /// </summary>
#if UNITY_EDITOR
        /// <summary>
        /// 【仅编辑器】给预制体生成器做首次搭建用；运行时不存在这条路径。
        /// 卡片结构与内部布局的唯一事实来源是 Resources/UI/CardView.prefab。
        /// </summary>
        public void BuildDefaultHierarchy()
        {
            var rect = (RectTransform)transform;
            m_Rect = rect;
            m_BaseScale = rect.localScale.x;
            rect.sizeDelta = new Vector2(CardArtWidth * CardScale, CardArtHeight * CardScale);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);


            m_FrontFace = BuildFace("FrontFace", false);
            m_BackFace = BuildFace("BackFace", true);

            EnsureFont();
            ApplySkin(m_FrontFace);
            ApplySkin(m_BackFace);
            ApplySide(CardFaceSide.Front, false, 0f, null, null);
        }
#endif

        /// <summary>
        /// 「当前可打出」的描边。直接画在 Background 这张图上——
        /// 卡框贴图自带透明边距（cardframeWood 左 8 / 上 4 / 右 10 / 下 10 贴图像素），
        /// 描边就落在边距里，不需要额外垫一张大一圈的图。
        /// </summary>
        private void EnsureGlowMaterial()
        {
            if (s_GlowMaterial != null)
            {
                return;
            }

            // 用 Resources 里的材质资产，保证打包时 shader 不会因为没人引用被剔掉
            s_GlowMaterial = Resources.Load<Material>(GlowMaterialResource);
            if (s_GlowMaterial == null)
            {
                Shader shader = Shader.Find("TurnCard/UICardOutline");
                if (shader == null)
                {
                    return;
                }

                s_GlowMaterial = new Material(shader);
            }

            // 这些参数所有卡牌共用，改共享材质即可
            CardVisualSettings cfg = CardVisualSettings.Current;
            s_GlowMaterial.SetColor("_Color", cfg.OutlineColor);
            s_GlowMaterial.SetColor("_PaleColor", cfg.OutlinePaleColor);
            s_GlowMaterial.SetFloat("_OuterAlpha", cfg.OutlineOuterAlpha);
            s_GlowMaterial.SetFloat("_Width", cfg.OutlineWidth / CardWidth);
            s_GlowMaterial.SetFloat("_Intensity", cfg.OutlineIntensity);
            s_GlowMaterial.SetFloat("_Softness", cfg.Softness);
            s_GlowMaterial.SetColor("_WaveColor", cfg.WaveColor);
            s_GlowMaterial.SetFloat("_WaveStrength", cfg.WaveStrength);
            s_GlowMaterial.SetFloat("_WaveSpeed", cfg.WaveSpeed);
            s_GlowMaterial.SetFloat("_WaveBand", cfg.WaveBand);
        }

        /// <summary>当前是否「可以打出」：只有可打出的牌，Background 才换成描边材质。</summary>
        public void SetPlayable(bool playable)
        {
            EnsureGlowMaterial();
            if (s_GlowMaterial == null)
            {
                return;
            }

            ApplyGlowMaterial(m_FrontFace, playable ? s_GlowMaterial : null);
            ApplyGlowMaterial(m_BackFace, playable ? s_GlowMaterial : null);
        }

        private static void ApplyGlowMaterial(FaceWidgets face, Material material)
        {
            if (face == null || face.Background == null)
            {
                return;
            }

            if (face.Background.material == material)
            {
                return;
            }

            face.Background.material = material;
        }

#if UNITY_EDITOR
        private FaceWidgets BuildFace(string name, bool isBack)
        {
            RectTransform root = UiFactory.CreateRect(transform, name);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;
            root.pivot = new Vector2(0.5f, 0.5f);

            var view = root.gameObject.AddComponent<CardFaceView>();

            if (isBack)
            {
                // 背面预先翻转 180°，整张卡转到 180° 时正好正对镜头
                root.localEulerAngles = new Vector3(0f, 180f, 0f);
                m_BackView = view;
            }
            else
            {
                m_FrontView = view;
            }

            // 结构只由 CardFaceView 定义一次，正反两面不会再各写一份
            view.BuildDefault();
            return view.ToWidgets();
        }
#endif

        /// <summary>文字统一摆位：CreateLabel 会把 pivot 固定成中心，这里显式改回来。</summary>
        private static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position)
        {
            if (rect == null)
            {
                return;
            }

            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
        }

        /// <summary>把两面都填上内容，并按卡牌当前的面摆好朝向。</summary>
        public void BindCard(CardInstance card)
        {
            if (card == null)
            {
                return;
            }

            // 视图换牌 / 重新绑定后，旧预览的内容就不再对应当前这张牌
            DismissInspect();

            // 战斗外再清一次预览值：悬停面板/列表都是复用视图，
            // 不清的话上一场战斗写进来的数字会跟着新卡一起显示。
            if (CardPreviewSource.State == null)
            {
                SetValuePreview(null, null, false, null);
            }

            Card = card;
            CardFace front = card.Definition.Front;
            CardFace back = card.Definition.Back;

            m_FrontRaw = front.Description;
            m_BackRaw = back.Description;

            FillFace(m_FrontFace, front.DisplayName, front.Description, front.Cost, front.Type,
                BackgroundFor(front.Type), front, card.Definition.Quality);
            FillFace(m_BackFace, back.DisplayName, back.Description, back.Cost, back.Type,
                BackgroundFor(back.Type), back, card.Definition.Quality);

            ApplySide(card.Side, false, 0f, null, null);
        }

        /// <summary>
        /// 只显示一面（敌人卡、翻面预览用）。内容填在正面，背面隐藏。
        /// 传入 <paramref name="data"/> 时会解析标记（[[关键词]] / *风味* / {数值}）。
        /// </summary>
        public void ShowFace(string displayName, string description, int cost, CardType? type,
            Color background, CardFace? data = null, CardQuality? quality = null)
        {
            // 内容换了一面，旧预览已经过期（预览面板自己的视图没有 m_Inspect，调用是空操作）
            DismissInspect();

            m_FrontRaw = description ?? string.Empty;
            FillFace(m_FrontFace, displayName, description, cost, type, background, data, quality);
            ApplySide(CardFaceSide.Front, false, 0f, null, null);
        }

        /// <summary>直接按某一面的数据渲染（会解析标记与占位符）。</summary>
        public void ShowFace(CardFace face, Color background, CardType? typeOverride = null,
            CardQuality? quality = null)
        {
            ShowFace(face.DisplayName, face.Description, face.Cost,
                typeOverride ?? face.Type, background, face, quality);
        }

        /// <summary>同时填充正反两面（敌人卡这种两面都有独立内容的用这个）。</summary>
        public void ShowPair(string frontName, string frontDesc, int frontCost, CardType? frontType,
            Color frontBg, string backName, string backDesc, int backCost, CardType? backType,
            Color backBg, CardFace? frontData = null, CardFace? backData = null)
        {
            m_FrontRaw = frontDesc ?? string.Empty;
            m_BackRaw = backDesc ?? string.Empty;
            FillFace(m_FrontFace, frontName, frontDesc, frontCost, frontType, frontBg, frontData);
            FillFace(m_BackFace, backName, backDesc, backCost, backType, backBg, backData);
        }

        /// <summary>
        /// 某一面的预览选项：战斗中有 BattleState 就向它要（按这一面算 token），
        /// 否则用本视图自己的预览值。
        /// </summary>
        private CardText.FormatOptions OptionsForFace(CardFace face)
        {
            // 不属于玩家的卡（奖励 / 商店）：**永远**用卡面原值。
            // 不能只跳过 BuildOptions 再退回 PreviewOptions()，
            // 因为 PreviewOptions 里可能残留着上一次战斗 SetValuePreview 写进去的值
            // （悬停面板是复用的同一个视图），那会把 {damage} 显示成旧战斗里的 0。
            if (!BelongsToPlayer)
            {
                return default;
            }

            if (CardPreviewSource.State != null)
            {
                return CardPreviewSource.BuildOptions(face);
            }

            return PreviewOptions();
        }

        /// <summary>当前预览选项（没设置时就是卡面原值）。</summary>
        private CardText.FormatOptions PreviewOptions()
        {
            return new CardText.FormatOptions
            {
                Damage = m_PreviewDamage,
                Armor = m_PreviewArmor,
                MarkModified = m_PreviewMark,
                Tokens = m_PreviewTokens,
            };
        }

        /// <summary>
        /// 设置数值预览（经 buff 结算后的真实伤害/护甲，以及效果提供的额外 token）。
        /// 传 null 表示该数值没有预览，用卡面原值。
        /// </summary>
        public void SetValuePreview(int? damage, int? armor, bool markModified,
            System.Collections.Generic.IReadOnlyDictionary<string, int> tokens = null)
        {
            string signature = TokenSignature(tokens);
            if (m_PreviewDamage == damage && m_PreviewArmor == armor
                && m_PreviewMark == markModified && m_PreviewTokenSignature == signature)
            {
                return;
            }

            m_PreviewDamage = damage;
            m_PreviewArmor = armor;
            m_PreviewMark = markModified;
            m_PreviewTokens = tokens;
            m_PreviewTokenSignature = signature;
            RefreshDescription();
        }

        private static string TokenSignature(System.Collections.Generic.IReadOnlyDictionary<string, int> tokens)
        {
            if (tokens == null || tokens.Count == 0)
            {
                return string.Empty;
            }

            var builder = new System.Text.StringBuilder();
            foreach (System.Collections.Generic.KeyValuePair<string, int> pair in tokens)
            {
                builder.Append(pair.Key).Append('=').Append(pair.Value).Append(';');
            }

            return builder.ToString();
        }

        /// <summary>只重刷当前显示那一面的描述文本（预览变化时用，不重排整张卡）。</summary>
        private void RefreshDescription()
        {
            if (Card == null)
            {
                return;
            }

            FaceWidgets face = m_ShownSide == CardFaceSide.Back ? m_BackFace : m_FrontFace;
            if (face == null || face.DescriptionText == null)
            {
                return;
            }

            // 用「正在显示的那一面」来解析，避免显示面与当前面不一致时数字串味
            CardFace shownFace = Card != null ? Card.Definition.GetFace(m_ShownSide) : Card.Face;
            CardText.FormatOptions shownOptions = m_ShownSide == Card.Side
                ? PreviewOptions()
                : CardPreviewSource.BuildOptions(shownFace);
            face.DescriptionText.text = CardText.Format(ShownRawText, shownFace, shownOptions);
        }

        private void FillFace(FaceWidgets face, string displayName, string description,
            int cost, CardType? type, Color background, CardFace? data,
            CardQuality? quality = null)
        {
            if (face == null)
            {
                return;
            }

            // 有卡面数据时走标记解析：[[关键词]] → 粗体、*文字* → 斜体、{damage} → 实时数值
            // 预览按「这一面」算：隐藏面也能拿到自己的 token（{total_armor} 之类）
            string formatted = data.HasValue
                ? CardText.Format(description, data.Value, OptionsForFace(data.Value))
                : description ?? string.Empty;

            if (face.NameText != null) face.NameText.text = displayName ?? string.Empty;
            if (face.DescriptionText != null) face.DescriptionText.text = formatted;
            // 底色固定为中性色，不随卡牌类型变化；整图模式下背景是卡框图，不能染
            if (face.Background != null && face.TintBackground)
            {
                face.Background.color = CardBase;
            }

            ApplyArt(face, data);



            if (face.CostBadge != null)
            {
                face.CostBadge.gameObject.SetActive(cost >= 0);
            }

            if (face.CostText != null)
            {
                face.CostText.text = CostTextFor(cost, data);
            }

            if (face.TypeText != null)
            {
                face.TypeText.gameObject.SetActive(type.HasValue);
                face.TypeText.text = type.HasValue ? TypeName(type.Value) : string.Empty;
            }

            ApplyGem(face, type);
            ApplyFrame(face, quality);
        }

        /// <summary>
        /// 把这一面的原画填进插画窗；没配图就退回占位色块。
        ///
        /// 原画（96×128 之类）和插画窗（139×110 左右）比例通常不一致，
        /// 所以打开 preserveAspect，宁可留边也不要拉变形。
        /// </summary>
        private static void ApplyArt(FaceWidgets face, CardFace? data)
        {
            if (face == null || face.Art == null)
            {
                return;
            }

            Sprite art = data.HasValue ? data.Value.Art : null;

            face.Art.sprite = art;
            face.Art.enabled = true;
            face.Art.preserveAspect = true;
            face.Art.color = art != null ? Color.white : ArtPlaceholderColor;
        }

        /// <summary>
        /// 按卡牌类型换宝石图（红攻击 / 绿技能 / 蓝能力 / 灰状态）。
        /// 配色全在 Resources/Config/CardTypeGemSet.asset 里配，代码不认颜色、不认文件名。
        /// 没有类型（或配置缺图）就把宝石整个隐藏，避免留一张上一种类型的残留图。
        /// </summary>
        private static void ApplyGem(FaceWidgets face, CardType? type)
        {
            if (face == null || face.Gem == null)
            {
                return;
            }

            Sprite gem = type.HasValue ? CardTypeGemSet.Current.Get(type.Value) : null;

            if (gem == null)
            {
                face.Gem.gameObject.SetActive(false);
                return;
            }

            face.Gem.gameObject.SetActive(true);
            face.Gem.sprite = gem;
        }

        /// <summary>
        /// 按卡牌品质换卡框图（普通木 / 精良铁 / 稀有金）。
        /// 对应关系全在 Resources/Config/CardFrameSet.asset 里配，代码不认颜色、不认文件名。
        ///
        /// 只有整图模式能换：部件模式的外框是九宫格切片，换整图会把布局打乱。
        /// 配置缺图（或资产不存在）时保留预制体原有的框，不会变空白。
        /// 品质传 null（敌人卡、只看一面的预览）按普通处理，避免视图复用后残留上一个品质的框。
        /// </summary>
        private static void ApplyFrame(FaceWidgets face, CardQuality? quality)
        {
            if (face == null || face.Background == null || face.TintBackground)
            {
                return;
            }

            Sprite frame = CardFrameSet.Current.Get(quality ?? CardQuality.Common);
            if (frame == null)
            {
                return;
            }

            face.Background.sprite = frame;
        }

        /// <summary>
        /// 由 ViewModel 驱动的费用显示（和血条一样：状态变了就重画）。
        /// 传 null 表示退回卡面自身费用。
        /// </summary>
        public void SetCostPreview(int? cost)
        {
            m_CostPreview = cost;
            RefreshCostText();
        }

        private int? m_CostPreview;

        /// <summary>
        /// 按「当前显示的那一面」重算费用文本。
        /// X 费牌的费用随局面变化（能量、手牌状态牌数），翻面/刷新时都要重算，
        /// 否则会一直停在绑卡那一刻的数字。
        /// </summary>
        public void RefreshCostText()
        {
            if (Card == null)
            {
                return;
            }

            FaceWidgets face = m_ShownSide == CardFaceSide.Back ? m_BackFace : m_FrontFace;
            if (face == null || face.CostText == null)
            {
                return;
            }

            if (m_CostPreview.HasValue)
            {
                face.CostText.text = m_CostPreview.Value >= 0 ? m_CostPreview.Value.ToString() : string.Empty;
                return;
            }

            face.CostText.text = CostTextFor(Card.Face.Cost, Card.Face);
        }

        /// <summary>
        /// 费用文本：X 费牌（params 里有 xcost）显示当前实际费用；
        /// 战斗外（牌库、商店）没有 BattleState，就显示 X。
        /// </summary>
        private string CostTextFor(int cost, CardFace? data)
        {
            BattleState playerState = BelongsToPlayer ? CardPreviewSource.State : null;

            if (data.HasValue && data.Value.Params != null && data.Value.Params.ContainsKey("xcost"))
            {
                // 不属于玩家的卡（奖励 / 商店）不按当前场面算费用
                if (playerState != null)
                {
                    return playerState.EffectiveCostFor(data.Value).ToString();
                }

                return "X";
            }

            // 普通费用也要反映「贪婪免费 / cost 修饰」，否则手牌显示和实际扣费对不上
            if (playerState != null && data.HasValue)
            {
                int effective = playerState.EffectiveCostFor(data.Value);
                if (effective != cost)
                {
                    return effective.ToString();
                }
            }

            return cost >= 0 ? cost.ToString() : string.Empty;
        }

        /// <summary>按卡牌实例当前的面刷新（不播动画）。</summary>
        public void RefreshVisual()
        {
            RefreshCostText();

            if (Card != null)
            {
                ApplySide(Card.Side, false, 0f, null, null);
            }

            // 翻面/重刷后把「免费」的费用覆盖重新贴回当前面
            if (m_CostOverride.HasValue)
            {
                SetCostOverride(m_CostOverride);
            }
        }

        /// <summary>把卡摆到指定的一面；animate 为 true 时用 DOTween 真正翻过去。</summary>
        public void ApplySide(CardFaceSide side, bool animate, float duration, AudioSource audio,
            Action onCompleted)
        {
            m_ShownSide = side;
            RefreshCostText();
            float targetY = side == CardFaceSide.Back ? 180f : 0f;

            // 面变了，之前那面的关键词提示就不再成立
            HideKeywordTips();

            // 不带动画的「设定面」只负责数据，不负责姿态。
            // 正在播翻面时直接返回：pose 归进行中的 tween 所有，
            // 任何刷新（布局补位、SetHeader、ShowFace…）都无权打断它。
            // 之前这里无条件 Kill，导致回调丢失、m_FlipAnimating 泄漏、流程卡死。
            if (!animate && m_FlipTween != null && m_FlipTween.IsActive())
            {
                return;
            }

            // 真正要打断一个进行中的翻面（animate 路径）时，先把它的完成回调补发掉。
            if (m_FlipTween != null)
            {
                bool wasActive = m_FlipTween.IsActive();
                m_FlipTween.Kill();
                m_FlipTween = null;

                if (wasActive)
                {
                    Action pending = m_FlipCompletion;
                    m_FlipCompletion = null;
                    IsFlipping = false;
                    pending?.Invoke();
                }
            }

            if (!animate || duration <= 0f)
            {
                m_Rect.localEulerAngles = new Vector3(0f, targetY, 0f);
                SetFrontVisible(side == CardFaceSide.Front);
                IsFlipping = false;
                onCompleted?.Invoke();
                return;
            }

            if (audio != null && audio.clip != null)
            {
                audio.PlayOneShot(audio.clip);
            }

            IsFlipping = true;
            // 从当前角度出发，避免在动画中途被打断时跳变
            float currentY = NormalizeAngle(m_Rect.localEulerAngles.y);
            if (Mathf.Approximately(currentY, targetY))
            {
                SetFrontVisible(side == CardFaceSide.Front);
                IsFlipping = false;
                onCompleted?.Invoke();
                return;
            }

            // 三段式翻面：抬起 → 翻转（带轻微 Z 轴倾斜，像手里甩） → 落下
            // 用一个 t 驱动旋转、缩放和倾斜，保证三者同步
            float from = currentY;
            float to = targetY;
            float scaleBase = m_BaseScale;
            float tiltSign = to > from ? -1f : 1f;

            m_FlipTween = DOTween.To(() => 0f, t =>
            {
                float y = Mathf.Lerp(from, to, t);
                float lift = Mathf.Sin(t * Mathf.PI); // 0 → 1 → 0

                m_Rect.localEulerAngles = new Vector3(0f, y, lift * 7f * tiltSign);
                float s = scaleBase * (1f + 0.06f * lift);
                m_Rect.localScale = new Vector3(s, s, 1f);

                // 转过 90° 就换面：此时两张卡面都近乎侧对镜头，切换不可见
                float angle = NormalizeAngle(y);
                SetFrontVisible(angle < 90f || angle > 270f);
            }, 1f, duration)
                .SetEase(Ease.InOutQuad)
                .OnComplete(() =>
                {
                    m_Rect.localEulerAngles = new Vector3(0f, targetY, 0f);
                    m_Rect.localScale = new Vector3(scaleBase, scaleBase, 1f);
                    SetFrontVisible(side == CardFaceSide.Front);
                    IsFlipping = false;
                    m_FlipTween = null;
                    Action done = m_FlipCompletion;
                    m_FlipCompletion = null;
                    onCompleted?.Invoke();
                    done?.Invoke();
                });

            m_FlipCompletion = onCompleted;
        }

        private static float NormalizeAngle(float angle)
        {
            angle %= 360f;
            if (angle < 0f)
            {
                angle += 360f;
            }

            return angle;
        }

        private void SetFrontVisible(bool front)
        {
            if (m_FrontFace != null && m_FrontFace.Root != null)
            {
                m_FrontFace.Root.gameObject.SetActive(front);
            }

            if (m_BackFace != null && m_BackFace.Root != null)
            {
                m_BackFace.Root.gameObject.SetActive(!front);
            }

            m_ShownSide = front ? CardFaceSide.Front : CardFaceSide.Back;
        }

        /// <summary>
        /// 卡牌底色。卡片不再用颜色表达类型（类型由文字标识），
        /// 一律返回中性底色，保留接口避免调用方改动。
        /// </summary>
        public static Color BackgroundFor(CardType type)
        {
            return CardBase;
        }

        public static string TypeName(CardType type)
        {
            return type == CardType.Attack ? "攻击" :
                type == CardType.Skill ? "技能" :
                type == CardType.Status ? "状态" : "能力";
        }

        public void SetHome(Vector2 position)
        {
            m_HomePosition = position;
            m_Rect.anchoredPosition = position;
        }

        /// <summary>只更新目标位置，不动当前显示位置（供布局过渡用）。</summary>
        public void SetHomeSilent(Vector2 position)
        {
            m_HomePosition = position;
        }

        /// <summary>
        /// 平滑移动到新的 home 位置。用独立的 <c>layout</c> id，
        /// 不会和悬停、抬起、翻面那些补间互相打断。
        /// </summary>
        public void TweenHome(float duration = 0.18f, float delay = 0f)
        {
            if (m_Rect == null)
            {
                return;
            }

            DOTween.Kill(m_Rect, "layout");
            m_Rect.DOAnchorPos(m_HomePosition, duration)
                .SetDelay(delay)
                .SetEase(Ease.OutCubic)
                .SetId("layout");
        }

        /// <summary>当前是否正在移动到位（布局过渡期间为 true）。</summary>
        public bool IsMovingHome { get; private set; }

        public void SnapHome()
        {
            m_Rect.anchoredPosition = m_HomePosition;
        }

        /// <summary>
        /// 选择态：只切换「选中」外观（金色像素边框）。
        /// 抬到画面中央由 <see cref="FocusForChoice"/> 负责，两者分开，
        /// 这样「选中但还没飞出去」的瞬间不会和补间打架。
        /// </summary>
        public void SetChoiceSelected(bool selected)
        {
            m_ChoiceSelected = selected;
            if (selected)
            {
                DismissInspect();
            }

            SetChoiceGlow(selected);
        }

        /// <summary>选牌聚焦：把这张牌从手牌区挪到 <paramref name="focusLayer"/> 的指定位置并放大。</summary>
        /// <param name="focusLayer">遮罩之上的选牌层（全屏，坐标原点即屏幕中心）。</param>
        /// <param name="anchoredPosition">相对该层的目标坐标，Vector2.zero = 屏幕正中。</param>
        public void FocusForChoice(RectTransform focusLayer, Vector2 anchoredPosition,
            float scale = 1.25f, float duration = 0.2f)
        {
            if (m_Rect == null || focusLayer == null)
            {
                return;
            }

            if (!m_ChoiceFocused)
            {
                m_ChoiceReturnParent = m_Rect.parent;
                m_ChoiceReturnSibling = m_Rect.GetSiblingIndex();
                m_ChoiceFocused = true;
            }

            // 悬停/浮动的补间会和聚焦抢同一张牌，先停掉
            CancelHover();
            KillFloat();
            m_Rect.DOKill();
            m_Rect.SetParent(focusLayer, true);
            m_Rect.SetAsLastSibling();
            m_Rect.DOAnchorPos(anchoredPosition, duration).SetEase(Ease.OutCubic);
            m_Rect.DOScale(m_BaseScale * scale, duration).SetEase(Ease.OutCubic);
        }

        /// <summary>
        /// 结束聚焦但停在原地：给「确认后立刻被丢弃」的牌用。
        /// 只把层级挂回手牌容器（世界位置不变），让随后的弃牌飞行动画仍然可见，
        /// 不会被选牌层的淡出一起藏掉。
        /// </summary>
        public void DetachChoiceFocus()
        {
            if (!m_ChoiceFocused || m_Rect == null)
            {
                return;
            }

            m_ChoiceFocused = false;
            if (m_ChoiceReturnParent != null)
            {
                m_Rect.SetParent(m_ChoiceReturnParent, true);
                int maxIndex = Mathf.Max(0, m_Rect.parent.childCount - 1);
                m_Rect.SetSiblingIndex(Mathf.Clamp(m_ChoiceReturnSibling, 0, maxIndex));
            }
        }

        /// <summary>把聚焦的牌放回手牌原位；duration 为 0 时直接归位。</summary>
        public void UnfocusFromChoice(float duration = 0f)
        {
            if (!m_ChoiceFocused || m_Rect == null)
            {
                return;
            }

            m_ChoiceFocused = false;
            m_Rect.DOKill();
            if (m_ChoiceReturnParent != null)
            {
                m_Rect.SetParent(m_ChoiceReturnParent, true);
                int maxIndex = Mathf.Max(0, m_Rect.parent.childCount - 1);
                m_Rect.SetSiblingIndex(Mathf.Clamp(m_ChoiceReturnSibling, 0, maxIndex));
            }

            if (duration <= 0f)
            {
                m_Rect.anchoredPosition = m_HomePosition;
                m_Rect.localScale = Vector3.one * m_BaseScale;
            }
            else
            {
                m_Rect.DOAnchorPos(m_HomePosition, duration).SetEase(Ease.OutCubic);
                m_Rect.DOScale(m_BaseScale, duration).SetEase(Ease.OutCubic);
            }
        }

        private static Material s_ChoiceGlowMaterial;

        /// <summary>
        /// 选牌模式下的选中高亮：用卡牌描边 shader 在卡框轮廓外圈画一层暖金色光。
        /// 比「垫一张框」更像边缘发光，也不会像实心底那样从卡面透明留白里露出来。
        /// </summary>
        public void SetChoiceGlow(bool on)
        {
            EnsureChoiceGlowMaterial();
            if (s_ChoiceGlowMaterial == null)
            {
                return;
            }

            ApplyGlowMaterial(m_FrontFace, on ? s_ChoiceGlowMaterial : null);
            ApplyGlowMaterial(m_BackFace, on ? s_ChoiceGlowMaterial : null);
        }

        /// <summary>选中光的材质：同一条描边 shader，比「可打出」更亮更软，且没有呼吸波。</summary>
        private void EnsureChoiceGlowMaterial()
        {
            if (s_ChoiceGlowMaterial != null)
            {
                return;
            }

            EnsureGlowMaterial();
            if (s_GlowMaterial == null)
            {
                return;
            }

            s_ChoiceGlowMaterial = new Material(s_GlowMaterial);
            s_ChoiceGlowMaterial.SetColor("_Color", new Color(1f, 0.80f, 0.34f, 1f));
            s_ChoiceGlowMaterial.SetColor("_PaleColor", new Color(1f, 0.96f, 0.82f, 1f));
            s_ChoiceGlowMaterial.SetFloat("_OuterAlpha", 0.55f);
            s_ChoiceGlowMaterial.SetFloat("_Width", 7f / CardWidth);
            s_ChoiceGlowMaterial.SetFloat("_Intensity", 1.35f);
            s_ChoiceGlowMaterial.SetFloat("_Softness", 0.55f);
            s_ChoiceGlowMaterial.SetFloat("_WaveStrength", 0f);
        }

        /// <summary>选牌模式下把不可选的牌压暗（可打出的高亮是另一套，别混用）。</summary>
        public void SetChoiceDimmed(bool dimmed)
        {
            CanvasGroup group = EnsureCanvasGroup();
            group.alpha = dimmed ? 0.42f : 1f;
        }

        public void SetLifted(bool lifted)
        {
            DOTween.Kill(m_Rect, "lift");
            Vector2 target = m_HomePosition + (lifted ? new Vector2(0f, LiftOffset) : Vector2.zero);
            float scale = m_BaseScale * (lifted ? 1.06f : 1f);

            m_Rect.DOAnchorPos(target, 0.12f).SetEase(Ease.OutQuad).SetId("lift");
            m_Rect.DOScale(scale, 0.12f).SetEase(Ease.OutQuad).SetId("lift");
        }

        /// <summary>向上弹一下再落回（触发式能力生效时用）。</summary>
        public void PlayPulse()
        {
            if (m_Rect == null || IsFlipping)
            {
                return;
            }

            Vector2 home = m_HomePosition;
            DG.Tweening.Sequence seq = DG.Tweening.DOTween.Sequence();
            seq.Append(m_Rect.DOAnchorPos(home + new Vector2(0f, 22f), 0.09f).SetEase(Ease.OutQuad));
            seq.Append(m_Rect.DOAnchorPos(home, 0.16f).SetEase(Ease.OutBack));
        }

        /// <summary>发牌：从指定位置飞入并淡入，delay 用于错峰。</summary>
        public void PlayDeal(Vector2 fromPosition, float duration = 0.3f, float delay = 0f)
        {
            CanvasGroup group = EnsureCanvasGroup();

            m_Rect.DOKill();
            m_Rect.anchoredPosition = fromPosition;
            m_Rect.localScale = Vector3.one * (m_BaseScale * 0.55f);
            group.alpha = 0f;

            m_Rect.DOAnchorPos(m_HomePosition, duration).SetDelay(delay).SetEase(Ease.OutCubic);
            m_Rect.DOScale(m_BaseScale, duration)
                .SetDelay(delay)
                .SetEase(Ease.OutBack, 1.2f);
            group.DOFade(1f, duration * 0.7f).SetDelay(delay);
        }

        /// <summary>打出后飞出：朝目标位置缩小并淡出，结束后销毁自身。</summary>
        public void PlayOut(Vector2 targetPosition, Action onCompleted = null,
            float duration = 0.25f, float arcHeight = 110f, float popHeight = 26f,
            float delay = 0f)
        {
            m_IsPlayingOut = true;
            CancelHover();
            HideKeywordTips();
            DismissInspect();

            CanvasGroup group = EnsureCanvasGroup();

            // 先把这张牌身上所有 tween 杀掉，否则对象销毁后 tween 还会继续访问
            m_Rect.DOKill();
            group.DOKill();

            // 飞行期间提到最上层，避免穿过其余手牌时被压住
            m_Rect.SetAsLastSibling();

            // 参考成熟卡牌游戏的做法：不做大弧线抛掷，而是「快速收走」——
            // 位移、缩小、淡出三件事并行，缓动用 InCubic（越接近牌堆越快）。
            Vector2 start = m_Rect.anchoredPosition;
            float baseScale = m_Rect.localScale.x;

            Vector2 lifted = start + new Vector2(0f, Mathf.Max(0f, popHeight));
            Vector2 control = new Vector2(
                Mathf.Lerp(start.x, targetPosition.x, 0.35f),
                Mathf.Max(lifted.y, targetPosition.y) + Mathf.Max(0f, arcHeight));

            // 不做淡出：让整段飞行完整可见，落到牌堆后直接消失。
            group.alpha = 1f;

            DOTween.To(() => 0f, t =>
            {
                float u = 1f - t;
                m_Rect.anchoredPosition = u * u * lifted + 2f * u * t * control + t * t * targetPosition;
            }, 1f, duration).SetDelay(delay).SetEase(Ease.OutCubic)
                .OnComplete(() =>
                {
                    onCompleted?.Invoke();
                    Destroy(gameObject);
                });

            // 只保留轻微缩小，作为「收进牌堆」的暗示
            m_Rect.DOScale(baseScale * 0.6f, duration).SetDelay(delay)
                .SetEase(Ease.InQuad);
        }

        private CanvasGroup EnsureCanvasGroup()
        {
            CanvasGroup group = GetComponent<CanvasGroup>();
            if (group == null)
            {
                group = gameObject.AddComponent<CanvasGroup>();
            }

            return group;
        }

        /// <summary>翻到另一面，播真实翻面动画。</summary>
        public void PlayFlip(float duration, AudioSource audio, Action onCompleted = null)
        {
            CardFaceSide target = Card != null
                ? Card.Side
                : (m_ShownSide == CardFaceSide.Front ? CardFaceSide.Back : CardFaceSide.Front);

            PlayFlipTo(target, duration, audio, onCompleted);
        }

        /// <summary>
        /// 翻到指定的一面。
        ///
        /// 同一张牌在一次结算里可能被连续翻多次（例如「使用相邻牌」再翻面），
        /// 这里用队列串起来，保证每一次翻面都有独立的动画，而不是被合并成一次。
        /// </summary>
        public void PlayFlipTo(CardFaceSide side, float duration, AudioSource audio = null,
            Action onCompleted = null)
        {
            // 翻面后预览内容就过期了，动画开始前先收掉
            DismissInspect();
            HideKeywordTips();

            m_FlipQueue.Enqueue(new QueuedFlip { Side = side, Duration = duration, Done = onCompleted });

            if (!IsFlipping)
            {
                StartNextQueuedFlip(audio);
            }
        }

        private void StartNextQueuedFlip(AudioSource audio)
        {
            if (m_FlipQueue.Count == 0)
            {
                return;
            }

            QueuedFlip step = m_FlipQueue.Dequeue();
            float targetY = step.Side == CardFaceSide.Back ? 180f : 0f;

            // 视图已经停在目标面（连翻两次会回到原点）：先把朝向摆到对侧再翻，
            // 否则 ApplySide 会因为「角度相同」直接结束，看不见任何动画。
            if (Mathf.Approximately(NormalizeAngle(m_Rect.localEulerAngles.y), targetY))
            {
                float oppositeY = step.Side == CardFaceSide.Back ? 0f : 180f;
                m_Rect.localEulerAngles = new Vector3(0f, oppositeY, 0f);
                SetFrontVisible(step.Side != CardFaceSide.Back);
                m_ShownSide = step.Side == CardFaceSide.Back ? CardFaceSide.Front : CardFaceSide.Back;
            }

            ApplySide(step.Side, true, step.Duration, audio, () =>
            {
                step.Done?.Invoke();
                StartNextQueuedFlip(audio);
            });
        }

        /// <summary>清空未播完的翻面队列（战斗结束或界面关闭时用）。</summary>
        public void ClearFlipQueue()
        {
            m_FlipQueue.Clear();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (Card == null || m_IsDragging)
            {
                return;
            }

            // 点牌就是一次状态切换：先收掉悬停计时、关键词提示和这张牌的预览。
            // 右键下面会重新 Show 一份 sticky 的，左键则直接进入选中/出牌流程。
            CancelHover();
            HideKeywordTips();
            DismissInspect();

            if (eventData.button == PointerEventData.InputButton.Right)
            {
                EnsureInspect();
                if (m_Inspect != null)
                {
                    m_Inspect.Show(this, Card, (RectTransform)transform, true);
                }
                return;
            }

            if (!Interactable)
            {
                return;
            }

            if (ChoiceMode)
            {
                Clicked?.Invoke(this);
                return;
            }

            if (Card.Face.NeedsTarget)
            {
                return;
            }

            Clicked?.Invoke(this);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (Card == null || m_IsDragging)
            {
                return;
            }

            // 选中的牌正由聚焦补间摆在屏幕中央，悬停的放大/浮动会跟它抢位置
            if (m_ChoiceSelected)
            {
                return;
            }

            if (m_HoverRoutine != null)
            {
                StopCoroutine(m_HoverRoutine);
            }

            // 悬停放大约 1.25 倍，方便看清文字；同时置顶，避免被相邻的牌遮住
            transform.SetAsLastSibling();
            m_Rect.DOScale(m_BaseScale * Layout.HoverScale, 0.14f).SetEase(Ease.OutQuad).SetId("hover");
            ShowShadow(true);
            StartFloat();
            ShowKeywordTips();
            m_HoverRoutine = StartCoroutine(HoverRoutine());
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            // 选中后由选牌层负责摆位与缩放，悬停退出不能再把它缩回手牌尺寸
            if (m_ChoiceSelected)
            {
                return;
            }

            CancelHover();
            HideKeywordTips();
            if (!m_IsDragging)
            {
                m_Rect.DOScale(m_BaseScale, 0.12f).SetEase(Ease.OutQuad).SetId("hover");
            }

            if (m_Inspect != null)
            {
                m_Inspect.HideIfTransient(this);
            }
        }

        private IEnumerator HoverRoutine()
        {
            yield return new WaitForSeconds(InspectHoverSeconds);
            m_HoverRoutine = null;
            if (CanShowInspect)
            {
                EnsureInspect();
                if (m_Inspect != null)
                {
                    m_Inspect.Show(this, Card, (RectTransform)transform, false);
                }
            }
        }

        /// <summary>
        /// 取一次预览服务。界面切换可能重建过面板，
        /// 所以每次使用前确认一下，避免拿到已销毁的对象。
        /// </summary>
        private void EnsureInspect()
        {
            if (m_Canvas == null)
            {
                m_Canvas = GetComponentInParent<Canvas>();
            }

            if (m_Canvas != null && m_Inspect == null)
            {
                m_Inspect = CardInspectService.Ensure(m_Canvas.transform);
            }
        }

        /// <summary>收起这张牌弹出的预览；别的牌的预览不会受影响。</summary>
        private void DismissInspect()
        {
            if (m_Inspect != null)
            {
                m_Inspect.Dismiss(this);
            }
        }



        private void CancelHover()
        {
            if (m_HoverRoutine != null)
            {
                StopCoroutine(m_HoverRoutine);
                m_HoverRoutine = null;
            }

            StopFloat();
            ShowShadow(false);
        }

        // ---------------------------------------------------------------- 悬停：投影 + 浮动

        /// <summary>手牌表现参数（悬停放大 / 抬起 / 浮动 / 投影）都在这里，见 Resources/Config/HandLayoutSettings。</summary>
        private static HandLayoutSettings Layout => HandLayoutSettings.Current;

        private Image m_Shadow;

        /// <summary>浮动动画的句柄；Sequence 必须持引用才能可靠 Kill。</summary>
        private Tween m_FloatTween;

        /// <summary>
        /// 影子画在卡牌**下面一层**（第一个子节点），用卡框贴图的 alpha 当剪影，
        /// 所以换卡框贴图时影子会自动跟着变，不需要额外的影子素材。
        /// </summary>
        private void EnsureShadow()
        {
            if (m_Shadow != null || m_Rect == null)
            {
                return;
            }

            var go = new GameObject("imgShadow", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(m_Rect, false);
            rect.SetAsFirstSibling();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            Vector2 offset = Layout.ShadowOffset;
            rect.offsetMin = offset;
            rect.offsetMax = offset;
            rect.localScale = Vector3.one;

            var image = go.AddComponent<Image>();
            image.raycastTarget = false;

            Material material = Resources.Load<Material>(ShadowResourcePath);
            if (material != null)
            {
                image.material = material;
            }

            Sprite sprite = m_FrontFace != null && m_FrontFace.Background != null
                ? m_FrontFace.Background.sprite
                : null;
            image.sprite = sprite;
            image.color = new Color(1f, 1f, 1f, 0f);

            m_Shadow = image;
        }

        private void ShowShadow(bool show)
        {
            EnsureShadow();
            if (m_Shadow == null)
            {
                return;
            }

            m_Shadow.DOKill();
            if (show)
            {
                m_Shadow.gameObject.SetActive(true);
                m_Shadow.DOFade(Layout.ShadowOpacity, Layout.ShadowFade).SetEase(Ease.OutQuad).SetId("shadow");
            }
            else
            {
                m_Shadow.DOFade(0f, Layout.ShadowFade).SetEase(Ease.InQuad).SetId("shadow")
                    .OnComplete(() =>
                    {
                        if (m_Shadow != null)
                        {
                            m_Shadow.gameObject.SetActive(false);
                        }
                    });
            }
        }

        /// <summary>
        /// 悬停浮动：先抬到「悬浮高度」，再按一个**随机方向**做小幅度往返摆动。
        /// 方向随机但幅度有上限（2.5~4.5px），所以不会看起来跑偏。
        /// </summary>
        private void StartFloat()
        {
            if (m_Rect == null)
            {
                return;
            }

            // 已经在浮动了就别起重开，否则 Sequence 会叠在一起
            if (m_FloatTween != null && m_FloatTween.IsActive())
            {
                return;
            }

            KillFloat();

            HandLayoutSettings cfg = Layout;
            float angle = UnityEngine.Random.Range(-cfg.FloatAngleRange, cfg.FloatAngleRange) * Mathf.Deg2Rad;
            float amp = UnityEngine.Random.Range(cfg.FloatAmplitudeMin, cfg.FloatAmplitudeMax);
            var wobble = new Vector2(Mathf.Sin(angle) * amp, Mathf.Cos(angle) * amp * 0.7f);
            var baseTarget = m_HomePosition + new Vector2(0f, cfg.LiftHeight);

            Sequence seq = DOTween.Sequence().SetId("float");
            seq.Append(m_Rect.DOAnchorPos(baseTarget, 0.14f).SetEase(Ease.OutQuad));
            seq.Append(m_Rect.DOAnchorPos(baseTarget + wobble, cfg.FloatPeriod)
                .SetEase(Ease.InOutSine)
                .SetLoops(-1, LoopType.Yoyo));

            m_FloatTween = seq;
        }

        /// <summary>只杀浮动。Sequence 必须持有引用再 Kill —— 按 id 杀不掉循环里的子 tween。</summary>
        private void KillFloat()
        {
            if (m_FloatTween != null)
            {
                m_FloatTween.Kill();
                m_FloatTween = null;
            }
        }

        private void StopFloat()
        {
            if (m_Rect == null)
            {
                return;
            }

            KillFloat();

            if (!m_IsDragging)
            {
                DOTween.Kill(m_Rect, "layout");
                m_Rect.DOAnchorPos(m_HomePosition, Layout.ReturnDuration).SetEase(Ease.OutQuad).SetId("layout");
            }
        }

        /// <summary>
        /// 覆盖手牌上显示的费用（贪婪的「本回合第一张免费」用它把数字显示成 0）。
        /// 传 null 恢复成卡面原始费用。
        /// </summary>
        public void SetCostOverride(int? cost)
        {
            m_CostOverride = cost;

            FaceWidgets face = m_ShownSide == CardFaceSide.Back ? m_BackFace : m_FrontFace;
            if (face == null || face.CostText == null || Card == null)
            {
                return;
            }

            // 直接写这一面的费用文字：不能靠 RefreshVisual，因为「同一面」时它不会重刷
            int shown = cost ?? Card.Face.Cost;
            face.CostText.text = CostTextFor(shown, Card.Face);
            face.CostText.color = cost.HasValue ? new Color(1f, 0.86f, 0.35f) : Color.white;
        }

        private string ShownRawText => m_ShownSide == CardFaceSide.Back ? m_BackRaw : m_FrontRaw;

        /// <summary>悬停时在卡牌左侧列出这一面提到的关键词（含其描述里引用的其他关键词）。</summary>
        private void ShowKeywordTips()
        {
            if (m_Canvas == null)
            {
                return;
            }

            var seeds = CardText.ExtractKeywords(ShownRawText);
            if (seeds.Count == 0)
            {
                HideKeywordTips();
                return;
            }

            var keywords = KeywordLibrary.Expand(seeds);
            if (keywords.Count == 0)
            {
                HideKeywordTips();
                return;
            }

            m_KeywordTips = KeywordTooltipPanel.Ensure(m_Canvas.transform);
            m_KeywordTips.Show(m_Rect, keywords);
        }

        private void HideKeywordTips()
        {
            if (m_KeywordTips != null)
            {
                m_KeywordTips.Hide();
            }
        }

        private void OnDisable()
        {
            // 卡牌被销毁/隐藏时停掉所有 tween，否则 DOTween 会持续报
            // 「CanvasGroup has been destroyed but you are still trying to access it」
            if (m_Rect != null)
            {
                m_Rect.DOKill();
            }

            var group = GetComponent<CanvasGroup>();
            if (group != null)
            {
                group.DOKill();
            }

            HideKeywordTips();
            DismissInspect();
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            // 选牌流程里点一下就是「选它」，不许拖出去
            if (m_ChoiceSelected || ChoiceMode)
            {
                return;
            }

            if (Card == null || !Interactable || !Card.Face.NeedsTarget)
            {
                return;
            }

            m_IsDragging = true;
            CancelHover();
            HideKeywordTips();
            DismissInspect();
            SetLifted(true);
            m_Rect.SetAsLastSibling();
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!m_IsDragging)
            {
                return;
            }

            DragMoved?.Invoke(this, eventData);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!m_IsDragging)
            {
                return;
            }

            m_IsDragging = false;
            DragFinished?.Invoke(this, eventData);
        }
    }
}
