using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using TurnCard.Game.Battle;
using TurnCard.Game.Data;
using UnityEngine;
using UnityEngine.UI;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 敌人卡的视图。与玩家卡**版面完全不同**（立绘铺满 + 意图气泡 + 血量横幅），
    /// 因此不共用 <see cref="CardView"/> 的实现，只实现 <see cref="ICardFlipView"/> 这一个契约。
    ///
    /// 结构与坐标来自预制体 <c>Resources/UI/Enemy/EnemyCard</c>（48×64 网格 ×4 = 192×256）：
    /// <code>
    /// EnemyCard（根 = 卡框，也是唯一命中区）
    /// ├─ goBody      旋转节点：imgArt（立绘）+ imgFrame（卡框）
    /// ├─ goIntent    意图气泡（溢出在卡框上方）
    /// ├─ goHpBanner  血量横幅（挂在卡框下方）
    /// └─ goArmor     护甲角标（左上角内侧）
    /// </code>
    /// 标准见 <c>Docs/21-敌人卡面.md</c>。
    /// </summary>
    public sealed class EnemyCardView : MonoBehaviour, ICardFlipView
    {
        private const string PrefabResourcePath = "UI/Enemy/EnemyCard";

        /// <summary>
        /// 敌人卡尺寸，读自预制体 EnemyCard（唯一事实来源）。
        /// 代码里不再写 192×256：想改大小就改预制体根节点，会让站位/间距一起跟着变。
        /// </summary>
        public static Vector2 DefaultSize
        {
            get
            {
                if (!s_DefaultSize.HasValue)
                {
                    EnemyCardView prefab = LoadPrefab();
                    if (prefab == null)
                    {
                        Debug.LogError("[EnemyCardView] 缺少预制体 Resources/" + PrefabResourcePath +
                                       "，敌人卡尺寸无从得知。");
                        s_DefaultSize = Vector2.zero;
                    }
                    else
                    {
                        s_DefaultSize = ((RectTransform)prefab.transform).sizeDelta;
                    }
                }

                return s_DefaultSize.Value;
            }
        }

        private static Vector2? s_DefaultSize;

        // ---- 预制体绑定 ----
        [Header("旋转体（立绘 + 卡框）")]
        [SerializeField] private RectTransform m_Body;
        [SerializeField] private Image m_Art;
        [SerializeField] private TextMeshProUGUI m_Placeholder;

        [Header("意图气泡")]
        [SerializeField] private GameObject m_IntentRoot;
        [SerializeField] private Image m_IntentIcon;
        [SerializeField] private TextMeshProUGUI m_IntentValue;

        [Header("意图气泡 · 附加意图（如攻击同时加贪婪）")]
        [SerializeField] private GameObject m_ExtraIntentRoot;
        [SerializeField] private Image m_ExtraIntentIcon;
        [SerializeField] private TextMeshProUGUI m_ExtraIntentValue;

        /// <summary>
        /// 意图文本由 ViewModel 算好后覆盖进来；视图不再自己算伤害，避免出现第二套公式。
        /// 覆盖只对同一个 EnemyIntentDefinition 有效，换意图后自动退回原值。
        /// </summary>
        private EnemyIntentDefinition m_IntentOverrideFor;
        private string m_IntentOverrideText;
        private bool m_IntentOverrideModified;
        private bool m_HasIntentOverride;

        [Header("血量横幅")]
        [SerializeField] private RectTransform m_HpClip;
        [SerializeField] private Image m_HpFill;
        [SerializeField] private TextMeshProUGUI m_HpText;

        [Header("名字（血条上方）")]
        [SerializeField] private TextMeshProUGUI m_NameText;

        [Header("buff 区（血条下方）")]
        [SerializeField] private RectTransform m_BuffArea;

        [Tooltip("背面立绘图层：预制体里预旋转 180°，卡片转到背面时正好正对镜头（不镜像）")]
        [SerializeField] private Image m_ArtBack;

        [Header("护甲角标")]
        [SerializeField] private GameObject m_ArmorRoot;
        [SerializeField] private TextMeshProUGUI m_ArmorText;

        /// <summary>护甲角标上的盾牌图标（运行时补，和玩家的护甲徽标共用一张图）。</summary>
        private Image m_ArmorIcon;

        private static EnemyCardView s_Prefab;
        private static Sprite[] s_IntentSprites;
        private static IntentIconSet s_IntentIconSet;
        private static bool s_IntentIconSetLoaded;

        /// <summary>意图类型数量（内置回退图按枚举下标缓存，长度跟着枚举走）。</summary>
        private static readonly int IntentTypeCount =
            System.Enum.GetValues(typeof(EnemyIntentType)).Length;

        private const string IntentIconSetResource = "Config/IntentIconSet";

        private struct QueuedFlip
        {
            public CardFaceSide Side;
            public float Duration;
            public Action Done;
            public AudioSource Audio;
        }

        private readonly Queue<QueuedFlip> m_FlipQueue = new Queue<QueuedFlip>();
        private Tween m_FlipTween;
        private Tween m_AttackTween;
        private BuffIconStrip m_BuffStrip;
        private float m_BaseScale = 1f;
        private float m_BodyBaseScale = 1f;
        private CardFaceSide m_ShownSide = CardFaceSide.Front;

        public EnemyInstance Enemy { get; private set; }
        public RectTransform Rect => (RectTransform)transform;
        public CardFaceSide ShownSide => m_ShownSide;
        public bool IsFlipping { get; private set; }

        /// <summary>给意图气泡悬停用：把当前意图翻译成标题 + 具体说明。</summary>
        public bool TryDescribeCurrentIntent(out TipEntry entry)
        {
            string shown = m_IntentValue != null ? m_IntentValue.text : null;
            return EnemyIntentText.TryDescribe(Enemy, shown, out entry);
        }

        /// <summary>正在播死亡动画（战斗层据此跳过后续刷新）。</summary>
        public bool IsDying { get; private set; }

        /// <summary>当前正显示的那一层立绘（死亡溶解特效按它取材质）。</summary>
        internal Image ArtImage =>
            m_ShownSide == CardFaceSide.Back && m_ArtBack != null ? m_ArtBack : m_Art;
        internal RectTransform BodyRoot => m_Body;

        /// <summary>
        /// 进入/退出死亡表现：收起气泡、血条、护甲和本体（立绘与卡框由死亡特效自己复制）。
        /// </summary>
        public void SetDeathVisualHidden(bool hidden)
        {
            IsDying = hidden;

            if (hidden)
            {
                // 死亡：把「悬停固定看背面」一起收掉
                EnemyAbilityHover.NotifyEnemyDied(Enemy);
            }

            if (m_Body != null)
            {
                m_Body.gameObject.SetActive(!hidden);
            }

            if (m_IntentRoot != null)
            {
                m_IntentRoot.SetActive(!hidden);
            }

            if (m_ArmorRoot != null)
            {
                m_ArmorRoot.SetActive(!hidden);
            }

            Transform banner = transform.Find("goHpBanner");
            if (banner != null)
            {
                banner.gameObject.SetActive(!hidden);
            }
        }

        /// <summary>按预制体创建一张敌人卡（预制体缺失时返回 null 并报错，不会静默画一个空壳）。</summary>
        public static EnemyCardView Create(Transform parent, EnemyInstance enemy)
        {
            EnemyCardView prefab = LoadPrefab();
            if (prefab == null)
            {
                Debug.LogError("[敌人卡] 预制体缺失：" + PrefabResourcePath);
                return null;
            }

            EnemyCardView view = Instantiate(prefab, parent, false);
            view.name = "Enemy_" + enemy.Definition.Id;
            view.Bind(enemy);
            return view;
        }

        private static EnemyCardView LoadPrefab()
        {
            if (s_Prefab == null)
            {
                s_Prefab = Resources.Load<EnemyCardView>(PrefabResourcePath);
            }

            return s_Prefab;
        }

        /// <summary>
        /// 垫一张铺满卡面的全透明 Image 当射线靶：卡面上的立绘/文字默认不吃射线，
        /// 不铺这一层的话悬停只在血条附近生效。
        /// </summary>
        private void EnsureHoverRaycast()
        {
            const string catcherName = "HoverCatcher";
            if (transform.Find(catcherName) != null)
            {
                return;
            }

            var go = new GameObject(catcherName, typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;

            var image = go.GetComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0f);
            image.raycastTarget = true;

            // 放在最底层：不遮立绘，也不抢意图气泡的射线
            go.transform.SetAsFirstSibling();
        }

        private void Bind(EnemyInstance enemy)
        {
            Enemy = enemy;
            m_BaseScale = transform.localScale.x;
            m_BodyBaseScale = m_Body != null ? m_Body.localScale.x : 1f;

            // 整张卡都能接悬停 / 点击（之前只有血条那一条 Image 吃射线）
            EnsureHoverRaycast();

            // buff 图标条挂在「血条下方的 buff 区」；没有配这块就退回卡框左下角
            if (m_BuffStrip == null && Enemy.Buffs != null)
            {
                RectTransform buffParent = m_BuffArea != null ? m_BuffArea : Rect;
                Vector2 anchor = m_BuffArea != null ? Vector2.zero : Vector2.zero;
                Vector2 pivot = m_BuffArea != null ? new Vector2(0f, 0.5f) : Vector2.zero;
                Vector2 offset = m_BuffArea != null ? Vector2.zero : new Vector2(14f, 10f);

                m_BuffStrip = BuffIconStrip.Attach(buffParent, Enemy.Buffs, anchor, pivot, offset);
            }

            // 悬停敌人卡 → 用关键词说明框列出它当前形态的能力
            EnemyAbilityHover.Attach(gameObject, Rect, Enemy);

            // 悬停意图气泡 → 显示这条意图的具体内容（攻击/防御用卡面已算好的数值）
            // 附加意图是 goIntent 的子节点，射线仍由 goIntent 接收，不用重复挂。
            EnemyIntentHover.Attach(m_IntentRoot, this);

            RefreshVisual();
        }

        // ---------------------------------------------------------------- 刷新

        /// <summary>整体刷新（形态、血量、护甲、buff、意图）。跟随逻辑朝向。</summary>
        public void RefreshVisual()
        {
            if (Enemy == null)
            {
                return;
            }

            m_ShownSide = Enemy.Side;
            RefreshArt(m_ShownSide);
            RefreshName();
            RefreshIntent();
            RefreshHp();
            RefreshArmor();
        }

        /// <summary>
        /// 由 ViewModel 推过来的数值（血、护甲、名字）。
        /// 视图不再自己去读 Enemy —— 和数据源解耦，和玩家血条同一套刷新方式。
        /// </summary>
        public void ApplyVm(int hp, int hpMax, int armor, string name,
            System.Collections.Generic.IReadOnlyList<BattleViewModel.BuffVm> buffs = null,
            TurnCard.Game.Data.EnemyIntentDefinition intent = null, string intentText = null,
            TurnCard.Game.Data.EnemyIntentType intentType = TurnCard.Game.Data.EnemyIntentType.Attack,
            bool intentModified = false, string abilityName = null,
            string abilityDescription = null, Sprite abilityIcon = null)
        {
            float ratio = hpMax <= 0 ? 0f : Mathf.Clamp01(hp / (float)hpMax);

            if (m_HpClip != null)
            {
                Vector2 anchorMax = m_HpClip.anchorMax;
                anchorMax.x = ratio;
                m_HpClip.anchorMax = anchorMax;
            }
            else if (m_HpFill != null)
            {
                m_HpFill.fillAmount = ratio;
            }

            if (m_HpText != null)
            {
                m_HpText.text = hp + "/" + hpMax;
            }

            bool hasArmor = armor > 0;
            if (m_ArmorRoot != null)
            {
                m_ArmorRoot.SetActive(hasArmor);
            }

            if (hasArmor && m_ArmorText != null)
            {
                m_ArmorText.text = armor.ToString();
            }

            if (m_ArmorRoot != null)
            {
                RectTransform vmBar = m_HpClip != null ? m_HpClip.parent as RectTransform : null;
                HpArmorBadge.Apply(m_ArmorRoot, m_ArmorText, vmBar);
            }

            if (m_NameText != null)
            {
                m_NameText.text = name ?? string.Empty;
                m_NameText.gameObject.SetActive(!string.IsNullOrEmpty(name));
            }

            if (m_BuffStrip != null)
            {
                m_BuffStrip.Apply(buffs, abilityName, abilityDescription, abilityIcon);
            }

            ApplyIntentVm(intent, intentText, intentType, intentModified);
        }

        /// <summary>
        /// 意图显示：图标按类型取，文本和配色由 VM 给的内容决定。
        /// 视图不在这里重新算伤害——那会变成第二套公式，和结算/预览对不上。
        /// </summary>
        public void ApplyIntentVm(TurnCard.Game.Data.EnemyIntentDefinition intent, string text,
            TurnCard.Game.Data.EnemyIntentType type, bool modified = false)
        {
            if (m_IntentRoot == null)
            {
                return;
            }

            if (intent == null)
            {
                m_HasIntentOverride = false;
                m_IntentRoot.SetActive(false);
                return;
            }

            m_HasIntentOverride = true;
            m_IntentOverrideFor = intent;
            m_IntentOverrideText = text ?? string.Empty;
            m_IntentOverrideModified = modified;

            m_IntentRoot.SetActive(true);

            if (m_IntentIcon != null)
            {
                // 图标要跟着「显示用的类型」走：特殊意图会被解析成 回血 / 逃跑
                m_IntentIcon.sprite = ResolveIntentIcon(intent, type);
                m_IntentIcon.preserveAspect = true;
            }

            if (m_IntentValue == null)
            {
                return;
            }

            m_IntentValue.text = m_IntentOverrideText;
            m_IntentValue.color = modified &&
                                  (type == TurnCard.Game.Data.EnemyIntentType.Attack ||
                                   type == TurnCard.Game.Data.EnemyIntentType.Defend)
                ? ModifiedIntentColor
                : IntentColor(type);

            RefreshExtraIntent(intent);
        }

        private static readonly Color ModifiedIntentColor = new Color(1f, 0.37f, 0.37f);

        private static Color IntentColor(TurnCard.Game.Data.EnemyIntentType type)
        {
            switch (type)
            {
                case TurnCard.Game.Data.EnemyIntentType.Attack:
                    return new Color(1f, 0.72f, 0.62f);
                case TurnCard.Game.Data.EnemyIntentType.Defend:
                    return new Color(0.66f, 0.84f, 1f);
                case TurnCard.Game.Data.EnemyIntentType.Buff:
                    return new Color(0.75f, 1f, 0.7f);
                case TurnCard.Game.Data.EnemyIntentType.Heal:
                    return new Color(0.62f, 1f, 0.72f);
                case TurnCard.Game.Data.EnemyIntentType.Flee:
                    return new Color(1f, 0.82f, 0.55f);
                default:
                    return new Color(0.92f, 0.78f, 1f);
            }
        }

        /// <summary>血条上方的名字：显示当前形态名（翻面会跟着换）。</summary>
        private void RefreshName()
        {
            if (m_NameText == null)
            {
                return;
            }

            string name = Enemy.Form.DisplayName;
            m_NameText.text = name ?? string.Empty;
            m_NameText.gameObject.SetActive(!string.IsNullOrEmpty(name));
        }

        /// <summary>
        /// 只换立绘：翻面动画在 90° 时调用，避免整块重建闪烁。
        /// 取的是**当前显示的那一面**（而不是逻辑朝向），否则翻到背面时会看到正面的立绘。
        /// </summary>
        private const string EnemyAnimPath = "Art/UI/EnemyAnim/";

        /// <summary>
        /// 立绘动画（标准 Animator 工作流）：按立绘名去 Resources 找同名 controller，
        /// 找到就挂上并循环播放；找不到就保持静态 Sprite。
        /// </summary>
        private void ApplyArtAnimator(Image image, Sprite art)
        {
            if (image == null)
            {
                return;
            }

            Animator animator = image.GetComponent<Animator>();
            if (animator == null)
            {
                animator = image.gameObject.AddComponent<Animator>();
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            RuntimeAnimatorController controller = art != null
                ? Resources.Load<RuntimeAnimatorController>(EnemyAnimPath + art.name)
                : null;

            if (controller == null)
            {
                // 这一面没有动画（例如剧团舞者的背面 Dancer_2）：保持静态立绘，
                // 顺手把上一次挂的 controller 摘掉，避免残留动画状态。
                animator.enabled = false;
                animator.runtimeAnimatorController = null;
                return;
            }

            if (animator.runtimeAnimatorController != controller)
            {
                animator.runtimeAnimatorController = controller;
            }

            animator.enabled = true;
            animator.speed = GameSettings.AnimSpeed;
            animator.Play("Loop", 0, 0f);
        }
        private void RefreshArt(CardFaceSide side)
        {
            EnemyForm form = Enemy.Definition.GetForm(side);
            bool back = side == CardFaceSide.Back;

            // 正/背各有自己的图层：背面图层在预制体里已经预旋转 180°，
            // 所以卡片本体转到 180° 时它正好是 360°，立绘不会被镜像。
            if (m_Art != null)
            {
                m_Art.gameObject.SetActive(!back);
                m_Art.sprite = form.Art;
                m_Art.enabled = form.Art != null;
                ApplyArtAnimator(m_Art, form.Art);
            }

            if (m_ArtBack != null)
            {
                m_ArtBack.gameObject.SetActive(back);
                m_ArtBack.sprite = form.Art;
                m_ArtBack.enabled = form.Art != null;
                ApplyArtAnimator(m_ArtBack, form.Art);
            }

            // 没配立绘时用占位色块 + 形态名，绝不静默留白（标准 §7）
            if (m_Placeholder != null)
            {
                bool show = form.Art == null;
                m_Placeholder.gameObject.SetActive(show);
                m_Placeholder.text = show ? form.DisplayName : string.Empty;

                // 占位文字在 goBody 里，背面时同样会被 180° 带镜像，反着转回来
                m_Placeholder.rectTransform.localEulerAngles =
                    new Vector3(0f, back ? 180f : 0f, 0f);
            }
        }

        /// <summary>头顶意图：图标 + 数值，多段攻击显示 6×2。</summary>
        private void RefreshIntent()
        {
            EnemyIntentDefinition intent = Enemy.CurrentIntent;
            if (m_IntentRoot == null)
            {
                return;
            }

            if (intent == null)
            {
                m_IntentRoot.SetActive(false);
                return;
            }

            m_IntentRoot.SetActive(true);

            if (m_IntentIcon != null)
            {
                m_IntentIcon.sprite = ResolveIntentIcon(intent);
                m_IntentIcon.preserveAspect = true;
            }

            if (m_IntentValue == null)
            {
                return;
            }

            // VM 已经算好文本（含力量/易伤/敏捷）：直接用，视图不再重算
            if (m_HasIntentOverride && ReferenceEquals(m_IntentOverrideFor, intent))
            {
                m_IntentValue.text = m_IntentOverrideText;
                m_IntentValue.color = m_IntentOverrideModified &&
                                      (intent.Intent == EnemyIntentType.Attack ||
                                       intent.Intent == EnemyIntentType.Defend)
                    ? ModifiedIntentColor
                    : IntentColor(intent.Intent);
                RefreshExtraIntent(intent);
                return;
            }

            switch (intent.Intent)
            {
                case EnemyIntentType.Attack:
                    m_IntentValue.text = intent.Hits > 1
                        ? $"{intent.Value}\u00d7{intent.Hits}"
                        : intent.Value.ToString();
                    m_IntentValue.color = new Color(1f, 0.72f, 0.62f);
                    break;
                case EnemyIntentType.Defend:
                    m_IntentValue.text = intent.Value.ToString();
                    m_IntentValue.color = new Color(0.66f, 0.84f, 1f);
                    break;
                case EnemyIntentType.Buff:
                    m_IntentValue.text = "+" + intent.Value;
                    m_IntentValue.color = new Color(0.75f, 1f, 0.7f);
                    break;
                case EnemyIntentType.Debuff:
                case EnemyIntentType.ApplyBuff:
                    bool toPlayer = intent.Intent == EnemyIntentType.Debuff ||
                                    intent.BuffTarget == BuffTarget.Player;
                    m_IntentValue.text = (toPlayer ? "-" : "+") + intent.Value;
                    m_IntentValue.color = toPlayer
                        ? new Color(1f, 0.72f, 0.86f)
                        : new Color(0.75f, 1f, 0.7f);
                    if (m_IntentIcon != null)
                    {
                        m_IntentIcon.sprite = ResolveIntentIcon(intent,
                            toPlayer ? EnemyIntentType.Debuff : EnemyIntentType.Buff);
                    }

                    break;

                // 晕眩 / 强制翻面：数值没有意义，只留图标（专属图标待美术，见标准 §6）
                case EnemyIntentType.Stun:
                case EnemyIntentType.FlipSelf:
                    m_IntentValue.text = string.Empty;
                    m_IntentValue.color = new Color(1f, 0.85f, 0.55f);
                    break;

                // 回血 / 全体强化：用增益色，图标借「增益」那张
                case EnemyIntentType.Heal:
                    m_IntentValue.text = "+" + intent.Value;
                    m_IntentValue.color = new Color(0.62f, 1f, 0.72f);
                    if (m_IntentIcon != null)
                    {
                        m_IntentIcon.sprite = ResolveIntentIcon(intent, EnemyIntentType.Heal);
                    }

                    break;

                case EnemyIntentType.BuffAllies:
                    m_IntentValue.text = "+" + intent.Value;
                    m_IntentValue.color = new Color(0.75f, 1f, 0.7f);
                    if (m_IntentIcon != null)
                    {
                        m_IntentIcon.sprite = ResolveIntentIcon(intent, EnemyIntentType.Buff);
                    }

                    break;

                // 召唤：和其它非攻击 / 防御意图一样只留图标（召几只、召谁看悬停说明）
                case EnemyIntentType.Summon:
                    m_IntentValue.text = string.Empty;
                    m_IntentValue.color = new Color(0.85f, 0.76f, 1f);
                    break;
                default:
                    m_IntentValue.text = intent.Value.ToString();
                    m_IntentValue.color = new Color(1f, 0.85f, 0.55f);
                    break;
            }

            RefreshExtraIntent(intent);
        }

        /// <summary>
        /// 附加意图：这条招式除了主效果外还附带 buff（如浮士德「攻击并 +1 贪婪」），
        /// 就在主图标右侧再显示一个「强化」图标 + 层数，形成双意图。
        /// </summary>
        // 一条意图做多件事：主图标 + 数值 + 效果图标排在同一行，背景九宫格拉伸
        private readonly System.Collections.Generic.List<Image> m_IntentExtras =
            new System.Collections.Generic.List<Image>();
        private Sprite m_IntentSlicedSprite;

        private void RefreshExtraIntent(EnemyIntentDefinition intent)
        {
            if (m_ExtraIntentRoot != null)
            {
                m_ExtraIntentRoot.SetActive(false);
            }

            // 只有攻击 / 防御显示数字，其它意图只显示图标
            bool showValue = intent != null &&
                (intent.Intent == EnemyIntentType.Attack ||
                 intent.Intent == EnemyIntentType.Defend);
            if (m_IntentValue != null)
            {
                m_IntentValue.gameObject.SetActive(showValue);
            }

            var sprites = new System.Collections.Generic.List<Sprite>();
            if (intent != null)
            {
                if (intent.BuffId != 0 && intent.Intent != EnemyIntentType.ApplyBuff &&
                    intent.Intent != EnemyIntentType.BuffAllies)
                {
                    sprites.Add(ResolveIntentIcon(intent, EnemyIntentType.Buff));
                }

                CollectEffectIcons(intent.Effects, sprites);
            }

            int count = Mathf.Min(sprites.Count, 3);
            Transform parent = m_IntentRoot != null ? m_IntentRoot.transform : transform;
            while (m_IntentExtras.Count < count)
            {
                var iconGo = new GameObject("EffectIcon", typeof(RectTransform), typeof(Image));
                var iconRect = (RectTransform)iconGo.transform;
                iconRect.SetParent(parent, false);
                var image = iconGo.GetComponent<Image>();
                image.preserveAspect = true;
                image.raycastTarget = false;
                m_IntentExtras.Add(image);
            }

            for (int i = 0; i < m_IntentExtras.Count; i++)
            {
                Image icon = m_IntentExtras[i];
                bool active = i < count;
                icon.gameObject.SetActive(active);
                if (active)
                {
                    icon.sprite = sprites[i];
                }
            }

            LayoutIntentRow(count, showValue);
        }

        /// <summary>主图标 / 数值 / 效果图标统一尺寸，排成一行，底板九宫格按内容拉伸。</summary>
        private void LayoutIntentRow(int extraCount, bool showValue)
        {
            if (m_IntentRoot == null)
            {
                return;
            }

            const float pad = 8f;
            const float gap = 4f;
            const float iconSize = 40f;

            var root = (RectTransform)m_IntentRoot.transform;
            var background = m_IntentRoot.GetComponent<Image>();
            if (background != null)
            {
                Sprite sliced = SlicedIntentSprite();
                if (sliced != null)
                {
                    background.sprite = sliced;
                    background.type = Image.Type.Sliced;
                }
            }

            float valueWidth = 0f;
            if (showValue && m_IntentValue != null)
            {
                m_IntentValue.ForceMeshUpdate();
                valueWidth = Mathf.Max(16f, m_IntentValue.preferredWidth);
            }

            // 先算内容宽度，再按最终气泡宽度把内容整体居中
            float content = iconSize;
            if (showValue)
            {
                content += gap + valueWidth;
            }

            content += extraCount * (gap + iconSize);
            float width = Mathf.Max(96f, content + pad * 2f);
            root.sizeDelta = new Vector2(width, root.sizeDelta.y);

            float x = (width - content) * 0.5f;
            if (m_IntentIcon != null)
            {
                var rect = (RectTransform)m_IntentIcon.transform;
                rect.anchorMin = new Vector2(0f, 0.5f);
                rect.anchorMax = new Vector2(0f, 0.5f);
                rect.pivot = new Vector2(0f, 0.5f);
                rect.sizeDelta = new Vector2(iconSize, iconSize);
                rect.anchoredPosition = new Vector2(x, 0f);
            }

            x += iconSize;
            if (showValue && m_IntentValue != null)
            {
                x += gap;
                var rect = (RectTransform)m_IntentValue.transform;
                rect.anchorMin = new Vector2(0f, 0.5f);
                rect.anchorMax = new Vector2(0f, 0.5f);
                rect.pivot = new Vector2(0f, 0.5f);
                rect.sizeDelta = new Vector2(valueWidth, rect.sizeDelta.y);
                rect.anchoredPosition = new Vector2(x, 0f);
                x += valueWidth;
            }

            for (int i = 0; i < extraCount && i < m_IntentExtras.Count; i++)
            {
                x += gap;
                var rect = (RectTransform)m_IntentExtras[i].transform;
                rect.anchorMin = new Vector2(0f, 0.5f);
                rect.anchorMax = new Vector2(0f, 0.5f);
                rect.pivot = new Vector2(0f, 0.5f);
                rect.sizeDelta = new Vector2(iconSize, iconSize);
                rect.anchoredPosition = new Vector2(x, 0f);
                x += iconSize;
            }
        }
        /// <summary>运行时给意图底板生成一个带 4px 边距的九宫格 Sprite。</summary>
        private Sprite SlicedIntentSprite()
        {
            if (m_IntentSlicedSprite != null)
            {
                return m_IntentSlicedSprite;
            }

            var background = m_IntentRoot != null ? m_IntentRoot.GetComponent<Image>() : null;
            if (background == null || background.sprite == null)
            {
                return null;
            }

            Sprite source = background.sprite;
            m_IntentSlicedSprite = Sprite.Create(
                source.texture,
                source.rect,
                new Vector2(0.5f, 0.5f),
                source.pixelsPerUnit,
                0,
                SpriteMeshType.FullRect,
                new Vector4(4f, 4f, 4f, 4f));
            return m_IntentSlicedSprite;
        }
        /// <summary>把附加效果串拆成图标：翻面/护甲/伤害/治疗/buff/减益。</summary>
        private void CollectEffectIcons(string effects,
            System.Collections.Generic.List<Sprite> sprites)
        {
            if (string.IsNullOrWhiteSpace(effects))
            {
                return;
            }

            foreach (string raw in effects.Split(';'))
            {
                string token = raw.Trim();
                if (token.Length == 0)
                {
                    continue;
                }

                string key = token;
                string[] args = System.Array.Empty<string>();
                int colon = token.IndexOf(':');
                if (colon >= 0)
                {
                    key = token.Substring(0, colon).Trim();
                    args = token.Substring(colon + 1).Split(',');
                }

                Sprite icon = null;
                switch (key.ToLowerInvariant())
                {
                    case "flip_self":
                        icon = LoadIntentSprite("intent_flip_self");
                        break;
                    case "armor":
                    case "armor_self":
                        icon = LoadIntentSprite("intent_defend");
                        break;
                    case "damage":
                    case "damage_times":
                        icon = LoadIntentSprite("intent_attack");
                        break;
                    case "heal":
                        icon = LoadIntentSprite("intent_heal");
                        break;
                    case "buff":
                    case "buff_self":
                    {
                        bool toPlayer = args.Length >= 4 &&
                                        args[3].Trim().Equals("player",
                                            System.StringComparison.OrdinalIgnoreCase);
                        int buffId = args.Length > 0 && int.TryParse(args[0], out int bid) ? bid : 0;
                        bool debuff = toPlayer && EnemyIntentText.IsDebuffBuff(buffId);
                        icon = LoadIntentSprite(debuff ? "intent_debuff" : "intent_buff");
                        break;
                    }
                }

                if (icon != null)
                {
                    sprites.Add(icon);
                }
            }
        }

        /// <summary>
        /// 血量横幅：数字 + 用 RectMask2D 的裁剪窗口按比例露出实心条。
        /// 实心条本身尺寸不变（不会被拉扁），只是被裁掉右侧。
        /// </summary>
        private void RefreshHp()
        {
            EnemyForm form = Enemy.Form;
            float ratio = form.MaxHp <= 0 ? 0f : Mathf.Clamp01(Enemy.Hp / (float)form.MaxHp);

            if (m_HpClip != null)
            {
                // 裁剪窗口从左往右按比例伸缩：满血 1，空血 0
                Vector2 anchorMax = m_HpClip.anchorMax;
                anchorMax.x = ratio;
                m_HpClip.anchorMax = anchorMax;
            }
            else if (m_HpFill != null)
            {
                // 没有裁剪窗口时的兜底：退回 Image.Filled 的写法
                m_HpFill.fillAmount = ratio;
            }

            if (m_HpText != null)
            {
                m_HpText.text = Enemy.Hp + "/" + form.MaxHp;
            }
        }

        private void RefreshArmor()
        {
            bool hasArmor = Enemy.Armor > 0;
            if (m_ArmorRoot != null)
            {
                m_ArmorRoot.SetActive(hasArmor);
            }

            if (hasArmor && m_ArmorText != null)
            {
                m_ArmorText.text = Enemy.Armor.ToString();
            }

            if (hasArmor)
            {
                EnsureArmorIcon();
            }
        }

        /// <summary>
        /// 护甲角标统一用「防御意图」那张盾牌，和玩家 HUD 的护甲徽标是同一张图
        /// （都取 <see cref="IntentIconSet"/> 的 Defend）。
        ///
        /// 预制体里 goArmor 只有一个深色底 + 数字，没有图标；这里补一个图标子节点，
        /// 并把数字挪到右边，避免「玩家是盾牌+数字、怪物只有数字」。
        /// </summary>
        private void EnsureArmorIcon()
        {
            if (m_ArmorRoot == null)
            {
                return;
            }

            if (m_ArmorIcon == null)
            {
                Transform existing = m_ArmorRoot.transform.Find("imgArmorIcon");
                m_ArmorIcon = existing != null ? existing.GetComponent<Image>() : null;
            }

            if (m_ArmorIcon == null)
            {
                var go = new GameObject("imgArmorIcon", typeof(RectTransform), typeof(Image));
                var rect = (RectTransform)go.transform;
                rect.SetParent(m_ArmorRoot.transform, false);
                rect.anchorMin = new Vector2(0f, 0.5f);
                rect.anchorMax = new Vector2(0f, 0.5f);
                rect.pivot = new Vector2(0f, 0.5f);
                rect.sizeDelta = new Vector2(24f, 24f);
                rect.anchoredPosition = new Vector2(3f, 0f);

                m_ArmorIcon = go.GetComponent<Image>();
                m_ArmorIcon.raycastTarget = false;
                m_ArmorIcon.preserveAspect = true;

                // 数字挪到图标右边，别压在盾牌上；底框加宽一点
                if (m_ArmorText != null)
                {
                    var textRect = (RectTransform)m_ArmorText.transform;
                    textRect.anchorMin = new Vector2(0f, 0f);
                    textRect.anchorMax = new Vector2(1f, 1f);
                    textRect.offsetMin = new Vector2(27f, 0f);
                    textRect.offsetMax = new Vector2(-1f, 0f);
                }

                var rootRect = (RectTransform)m_ArmorRoot.transform;
                rootRect.sizeDelta = new Vector2(rootRect.sizeDelta.x + 24f, rootRect.sizeDelta.y);
            }

            // 统一规格：角标贴到血条左端（和玩家 HUD 同一套），数字框够放两位
            RectTransform hpBar = m_HpClip != null ? m_HpClip.parent as RectTransform : null;
            HpArmorBadge.Apply(m_ArmorRoot, m_ArmorText, hpBar);

            if (m_ArmorIcon != null && m_ArmorIcon.sprite == null)
            {
                IntentIconSet set = LoadIntentIconSet();
                if (set != null)
                {
                    m_ArmorIcon.sprite = set.Get(EnemyIntentType.Defend);
                }
            }
        }

        /// <summary>
        /// 意图图标解析，优先级从高到低：
        /// <list type="number">
        /// <item>意图行自己的 <c>icon</c>（字符串覆盖，特例用）；</item>
        /// <item><c>Resources/UI/Enemy/IntentIconSet</c> 里按枚举配的 Sprite（**主要配置入口**）；</item>
        /// <item>内置的 4 张基础图按类型回退。</item>
        /// </list>
        /// </summary>
        private static Sprite ResolveIntentIcon(EnemyIntentDefinition intent,
            EnemyIntentType? overrideType = null)
        {
            EnemyIntentType type = overrideType ?? (intent != null ? intent.Intent : EnemyIntentType.Attack);

            // 1) 行级覆盖
            if (intent != null && !string.IsNullOrEmpty(intent.Icon))
            {
                Sprite configured = LoadIntentSprite(intent.Icon);
                if (configured != null)
                {
                    return configured;
                }
            }

            // 2) 枚举 → Sprite 的配置表
            IntentIconSet set = LoadIntentIconSet();
            if (set != null)
            {
                Sprite fromSet = set.Get(type);
                if (fromSet != null)
                {
                    return fromSet;
                }
            }

            // 3) 内置回退
            return IntentSprite(type);
        }

        private static IntentIconSet LoadIntentIconSet()
        {
            if (!s_IntentIconSetLoaded)
            {
                s_IntentIconSet = Resources.Load<IntentIconSet>(IntentIconSetResource);
                s_IntentIconSetLoaded = true;
            }

            return s_IntentIconSet;
        }

        /// <summary>
        /// 意图图标：按 <c>intent_&lt;枚举名小写&gt;</c> 从 <c>Resources/Art/UI/enemy/</c> 找图，
        /// 找不到就回退到四张基础图。美术新画一张 <c>intent_stun.png</c> 丢进去即可生效，不用改代码。
        /// </summary>
        private static Sprite IntentSprite(EnemyIntentType type)
        {
            // 数组长度跟着枚举走，新加意图类型时不用手动改这里的数字
            if (s_IntentSprites == null || s_IntentSprites.Length != IntentTypeCount)
            {
                s_IntentSprites = new Sprite[IntentTypeCount];
            }

            int index = (int)type;
            if (index < 0 || index >= s_IntentSprites.Length)
            {
                return null;
            }

            if (s_IntentSprites[index] != null)
            {
                return s_IntentSprites[index];
            }

            // 下标与 EnemyIntentType 顺序一致；没有专属图的类型留空，交给下面的缺图回退
            string[] names =
            {
                "intent_attack", "intent_defend", "intent_buff", "intent_debuff",
                "intent_applybuff", "intent_stun", "intent_flip", "intent_heal",
                null, null, "intent_summon", "intent_flee",
            };

            string name = index < names.Length ? names[index] : null;
            Sprite sprite = string.IsNullOrEmpty(name) ? null : LoadIntentSprite(name);

            // 缺图回退：施加 buff 用减益图，其余用防御图
            if (sprite == null)
            {
                sprite = type == EnemyIntentType.ApplyBuff
                    ? LoadIntentSprite("intent_debuff")
                    : LoadIntentSprite("intent_defend");
            }

            s_IntentSprites[index] = sprite;
            return sprite;
        }

        private static Sprite LoadIntentSprite(string name)
        {
            var tex = Resources.Load<Texture2D>("Art/UI/enemy/" + name);
            if (tex == null)
            {
                return null;
            }

            return Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>指针悬停时的轻微放大，相对自身基准缩放。</summary>
        public void SetHighlight(bool highlighted)
        {
            transform.localScale = Vector3.one * (m_BaseScale * (highlighted ? 1.04f : 1f));
        }

        /// <summary>
        /// 敌人攻击动作：先轻微上抬蓄力，再向下轻撞，然后回位。
        /// 撞击那一下回调 <paramref name="onImpact"/>，调用方在那里结算这一段伤害。
        /// </summary>
        public void PlayAttack(Action onImpact = null, float chargeHeight = 16f,
            float slamHeight = 12f, float chargeTime = 0.14f, float slamTime = 0.07f)
        {
            RectTransform rect = Rect;
            if (rect == null)
            {
                onImpact?.Invoke();
                return;
            }

            // 连击时不叠加，直接打断上一次动作
            if (m_AttackTween != null)
            {
                m_AttackTween.Kill();
                m_AttackTween = null;
            }

            Vector2 home = rect.anchoredPosition;

            Sequence seq = DOTween.Sequence();
            seq.Append(rect.DOAnchorPos(home + new Vector2(0f, chargeHeight), chargeTime)
                .SetEase(Ease.OutQuad));
            seq.Append(rect.DOAnchorPos(home - new Vector2(0f, slamHeight), slamTime)
                .SetEase(Ease.InQuad));
            seq.AppendCallback(() => onImpact?.Invoke());
            seq.Append(rect.DOAnchorPos(home, 0.12f).SetEase(Ease.OutQuad));
            seq.OnComplete(() =>
            {
                rect.anchoredPosition = home;
                m_AttackTween = null;
            });

            m_AttackTween = seq;
        }

        // ---------------------------------------------------------------- 翻面

        /// <summary>战斗表现层的入口：翻到敌人当前形态那一面。</summary>
        public void PlayFlip(float duration, AudioSource audio, Action onCompleted = null)
        {
            CardFaceSide target = Enemy.Side;
            PlayFlipTo(target, duration, audio, onCompleted);
        }

        public void PlayFlipTo(CardFaceSide side, float duration, AudioSource audio = null,
            Action onCompleted = null)
        {
            m_FlipQueue.Enqueue(new QueuedFlip
            {
                Side = side,
                Duration = duration,
                Done = onCompleted,
                Audio = audio,
            });

            if (!IsFlipping)
            {
                StartNextFlip();
            }
        }

        public void ApplySide(CardFaceSide side, bool animate, float duration, AudioSource audio,
            Action onCompleted)
        {
            if (!animate)
            {
                // 直接摆面：先掐掉正在跑的动画，否则两者会互相抢角度
                m_FlipTween?.Kill();
                IsFlipping = false;

                m_ShownSide = side;
                if (m_Body != null)
                {
                    m_Body.localEulerAngles = new Vector3(0f, side == CardFaceSide.Back ? 180f : 0f, 0f);
                    m_Body.localScale = new Vector3(m_BodyBaseScale, m_BodyBaseScale, 1f);
                }

                RefreshArt(side);
                onCompleted?.Invoke();
                return;
            }

            PlayFlipTo(side, duration, audio, onCompleted);
        }

        private void StartNextFlip()
        {
            if (m_FlipQueue.Count == 0)
            {
                IsFlipping = false;
                return;
            }

            QueuedFlip queued = m_FlipQueue.Dequeue();
            IsFlipping = true;

            if (m_Body == null)
            {
                m_ShownSide = queued.Side;
                IsFlipping = false;
                queued.Done?.Invoke();
                StartNextFlip();
                return;
            }

            float targetY = queued.Side == CardFaceSide.Back ? 180f : 0f;

            // 已经停在目标面（连翻两次会回到原点）：先摆到对侧再翻，
            // 否则会「角度相同」直接结束，看不见任何动画。
            if (Mathf.Approximately(NormalizeAngle(m_Body.localEulerAngles.y), targetY))
            {
                float oppositeY = queued.Side == CardFaceSide.Back ? 0f : 180f;
                m_Body.localEulerAngles = new Vector3(0f, oppositeY, 0f);
                m_ShownSide = queued.Side == CardFaceSide.Back ? CardFaceSide.Front : CardFaceSide.Back;
                RefreshArt(m_ShownSide);
            }

            if (queued.Audio != null && queued.Audio.clip != null)
            {
                queued.Audio.PlayOneShot(queued.Audio.clip);
            }

            // 与玩家卡完全一致的「三段式」：抬起 → 翻转（带 Z 轴甩动）→ 落下。
            // 参数必须和 CardView.ApplySide 保持一致，否则两种卡翻面手感不同（Docs/03 第 5 节）。
            float from = NormalizeAngle(m_Body.localEulerAngles.y);
            float to = targetY;
            float scaleBase = m_BodyBaseScale;
            float tiltSign = to > from ? -1f : 1f;

            m_FlipTween?.Kill();
            m_FlipTween = DOTween.To(() => 0f, t =>
                {
                    float y = Mathf.Lerp(from, to, t);
                    float lift = Mathf.Sin(t * Mathf.PI);   // 0 → 1 → 0

                    m_Body.localEulerAngles = new Vector3(0f, y, lift * 7f * tiltSign);
                    float s = scaleBase * (1f + 0.06f * lift);
                    m_Body.localScale = new Vector3(s, s, 1f);

                    // 转过 90° 就换面：此时卡面近乎侧对镜头，切换不可见
                    float angle = NormalizeAngle(y);
                    CardFaceSide visible = angle < 90f || angle > 270f
                        ? CardFaceSide.Front
                        : CardFaceSide.Back;
                    if (visible != m_ShownSide)
                    {
                        m_ShownSide = visible;
                        RefreshArt(visible);
                    }
                }, 1f, Mathf.Max(0.01f, queued.Duration))
                .SetEase(Ease.InOutQuad)
                .OnComplete(() =>
                {
                    m_Body.localEulerAngles = new Vector3(0f, to, 0f);
                    m_Body.localScale = new Vector3(scaleBase, scaleBase, 1f);
                    m_ShownSide = queued.Side;
                    RefreshArt(queued.Side);

                    IsFlipping = false;
                    queued.Done?.Invoke();
                    StartNextFlip();
                });
        }

        /// <summary>清空未播完的翻面队列（战斗结束 / 界面关闭时用），与 CardView 同名同义。</summary>
        public void ClearFlipQueue()
        {
            m_FlipQueue.Clear();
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

        private void OnDestroy()
        {
            m_FlipTween?.Kill();
            m_FlipQueue.Clear();
        }
    }
}
