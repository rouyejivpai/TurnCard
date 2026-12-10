using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using TurnCard.Game;
using TurnCard.Game.Battle;
using TurnCard.Game.Data;
using TurnCard.Game.Run;
using TurnCard.Game.UI;
using TurnCard.Game.UI.Fx;
using UnityGameFramework.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Window.BattleForm
{
    /// <summary>
    /// 战斗界面。静态部分来自 BattleForm.prefab（UIBind 绑定），
    /// 手牌、敌人、箭头与牌堆面板在运行时创建。
    /// </summary>
    public partial class BattleForm
    {
        private const float FlipDuration = 0.35f;
        /// <summary>手牌之间想要的间隙（实际会按可用宽度自适应压缩）。</summary>
        private const float HandGap = 14f;

        /// <summary>手牌区左右各留出的余量（给两侧牌堆）。</summary>
        private const float HandSidePadding = 80f;

        private BattleState m_State;
        private BattleContent m_Content;
        private RectTransform m_FormRect;

        /// <summary>调试台指定的下一场阵容（null = 按池子随机抽）。</summary>
        public static TurnCard.Game.Data.EnemyDefinition[] DebugPendingLineup;

        /// <summary>
        /// 调试台指定的下一场初始手牌（卡牌 id，null = 正常抽牌）。
        /// 只替换手牌，不改牌组与抽牌堆；给测试新卡用。
        /// </summary>
        public static int[] DebugPendingOpeningHand;

        /// <summary>打开界面后先进选关（「开始新游戏」用）。</summary>
        public static bool PendingRouteSelect;

        /// <summary>
        /// 「开始新游戏」进来时先选初始牌组：幕布关着、桌上摆两个牌盒，选完再建这一局。
        /// 和 <see cref="PendingRouteSelect"/> 一样是一次性开关。
        /// </summary>
        public static bool PendingStarterSelect;

        /// <summary>
        /// 商店 / 火堆这类「不改战斗、只在舞台区摆内容」的流程用这个挂入口。
        /// 设置后在 OnShow 里被调用一次（参数是窗口本身），不会进入战斗。
        /// </summary>
        public static System.Action<BattleForm> PendingStageFlow;

        /// <summary>这一场要用哪个池子（普通 / 精英 / 首领），null 表示普通。</summary>
        private TurnCard.Game.Data.EnemyPool? m_PendingPool;

        /// <summary>选关时预先抽好的遭遇（enemy id）；为空则进战斗时再随机。</summary>
        private int[] m_PendingEncounterIds;
        private RectTransform m_FxLayer;
        private RectTransform m_HandRoot;
        private RectTransform m_ArrowLayer;
        private BezierArrow m_Arrow;
        private readonly List<EnemyCardView> m_EnemyCardViews = new List<EnemyCardView>();
        private RectTransform m_EnemyArea;
        private EnemyInstance m_LastHitEnemy;
        private bool m_HandDirty;

        private BattleStageView m_Stage;

        // 玩家 HUD：血条（与敌人卡同样的 RectMask2D 裁剪）+ 独立的 buff 区
        private RectTransform m_HpClip;
        private TextMeshProUGUI m_HpText;
        private RectTransform m_BuffArea;

        // 护甲徽标：直接复用「防御意图」的图标
        private GameObject m_ArmorRoot;
        private Image m_ArmorIcon;
        private TextMeshProUGUI m_ArmorText;
        private static IntentIconSet s_IconSet;

        private CardGridScreen m_RewardScreen;
        private bool m_RewardPicked;
        private bool m_VictoryHandled;
        private int m_BattleRound;

        /// <summary>当前手牌是否正显示成 0 费（贪婪），用于避免每帧重刷。</summary>
        private bool m_CostFreeShown;

        /// <summary>开幕/关幕协程。</summary>
        private Coroutine m_BattleIntro;

        /// <summary>选牌流程是否已完成（PlayCardRoutine 等这个）。</summary>
        private bool m_ChoiceDone;

        /// <summary>选牌后继续出牌的返回值。</summary>
        private PlayResult m_ChoiceResult = PlayResult.Ok;

        /// <summary>玩家血条下方的 buff 图标条（每场战斗重建，退出时销毁）。</summary>
        private BuffIconStrip m_PlayerBuffStrip;

        /// <summary>牌离场前的世界坐标：牌没了以后，它的特效仍要能从这个位置出发。</summary>
        private readonly Dictionary<CardInstance, Vector3> m_CardLastWorldPos =
            new Dictionary<CardInstance, Vector3>();

        /// <summary>UI 需要重刷（同一帧多次事件只刷一次，帧末统一 FlushRender）。</summary>
        private bool m_RenderDirty;

        /// <summary>战斗界面的 ViewModel：把 BattleState 的数值换算成显示快照。</summary>
        private readonly BattleViewModel m_Vm = new BattleViewModel();

        /// <summary>拖牌时指着的目标：手牌上的伤害预览按这个敌人的易伤重算。</summary>
        private EnemyInstance m_HoverTarget;

        /// <summary>选择模式：等玩家选一张手牌并点确认。</summary>
        /// <summary>正在播放的翻面动画数量（同牌串行、跨牌并行）。</summary>
        private int m_FlipAnimating;

        private bool m_ChoiceMode;
        private Button m_BtnConfirmChoice;
        private CardView m_ChoiceView;

        /// <summary>选牌层：提示 + 勾按钮，被选中的牌临时挂到它上面（永远在最上层）。</summary>
        private RectTransform m_ChoiceLayer;
        private CanvasGroup m_ChoiceGroup;

        /// <summary>选牌遮罩：单独一层，插到手牌前面，只压暗战场 / 敌人 / HUD。</summary>
        private RectTransform m_ChoiceScrimRect;
        private Image m_ChoiceScrim;
        private CanvasGroup m_ChoiceScrimGroup;

        private TextMeshProUGUI m_ChoiceHint;
        private CanvasGroup m_ChoiceButtonGroup;

        /// <summary>选中的牌飞回手牌的时长（秒）。</summary>
        private const float ChoiceReturnSeconds = 0.16f;

        /// <summary>选中的牌在屏幕中央的放大倍率。</summary>
        private const float ChoiceFocusScale = 1.25f;

        private CardListViewScreen m_ListView;
        private AudioSource m_Audio;
        private readonly List<CardView> m_HandViews = new List<CardView>();
        private bool m_Busy;

        // ---------------------------------------------------------------- 输入排队
        // 动画播的时候玩家照样能点/拖，操作先排进这里，等表现层静默了再按顺序执行；
        // 执行时不合法（能量不够 / 牌已离手 / 目标已死 / 已不是玩家回合）就静默丢弃。
        // 规则见 Docs/45-输入排队调研.md。

        private enum QueuedActionKind
        {
            PlayCard,
            EndTurn,
        }

        private struct QueuedAction
        {
            public QueuedActionKind Kind;

            /// <summary>要打的牌（模型引用，不是 CardView —— 视图会随离手被销毁）。</summary>
            public CardInstance Card;

            /// <summary>目标（可为空：不需要目标的牌 / 结束回合）。</summary>
            public EnemyInstance Target;
        }

        private readonly Queue<QueuedAction> m_InputQueue = new Queue<QueuedAction>();
        private Coroutine m_InputPump;
        private TextMeshProUGUI m_EndTurnCaption;
        private const string EndTurnCaption = "结束回合";
        private const string EndTurnQueuedCaption = "排队中…";

        protected override void OnCreate()
        {
            UnityEngine.Debug.Log("[战斗] C OnCreate 开始");
            InitComponents();
            UnityEngine.Debug.Log("[战斗] D InitComponents 完成");

            m_FormRect = RectTransform;

            m_FxLayer = UiFactory.CreateRect(m_FormRect, "FxLayer");
            m_FxLayer.anchorMin = Vector2.zero;
            m_FxLayer.anchorMax = Vector2.one;
            m_FxLayer.offsetMin = Vector2.zero;
            m_FxLayer.offsetMax = Vector2.zero;
            m_HandRoot = goHand != null ? (RectTransform)goHand.transform : m_FormRect;

            // 舞台区：这个窗口的绑定是 UIBind 索引式的，手工改预制体会打乱绑定，
            // 所以舞台区在运行时搭（和 EnemyArea 的兜底逻辑同一条路子），
            // 宝箱/路线选项本身仍然是预制体。
            EnsureStage();
            ResolvePlayerHud();

            EnsureFonts();
            UnityEngine.Debug.Log("[战斗] E 字体完成");
            BuildRuntime();
            UnityEngine.Debug.Log("[战斗] F BuildRuntime 完成");
        }

        /// <summary>
        /// 玩家 HUD 的引用：血条裁剪窗口、血量文字、buff 区容器。
        /// 预制体里的层级：goPlayerHud / goHpBar / goHpClip / imgHpFill，goBuffArea 是血条下方的独立子节点。
        /// </summary>
        private void ResolvePlayerHud()
        {
            Transform hud = m_FormRect.Find("goPlayerHud");
            if (hud == null)
            {
                return;
            }

            m_HpClip = hud.Find("goHpBar/goHpClip") as RectTransform;
            m_HpText = hud.Find("goHpBar/txtHp") == null
                ? null
                : hud.Find("goHpBar/txtHp").GetComponent<TextMeshProUGUI>();
            m_BuffArea = hud.Find("goBuffArea") as RectTransform;

            // 护甲徽标：早期版本直接挂在 goPlayerHud 下，现在挪到了 goHpBar 里（方便手调位置），
            // 两处都认，最后再兜一次递归找，避免预制体再挪就静默丢显示。
            Transform armor = hud.Find("goArmor");
            if (armor == null)
            {
                armor = hud.Find("goHpBar/goArmor");
            }

            if (armor == null)
            {
                foreach (Transform child in hud.GetComponentsInChildren<Transform>(true))
                {
                    if (child.name == "goArmor")
                    {
                        armor = child;
                        break;
                    }
                }
            }

            if (armor == null)
            {
                Debug.LogError("[战斗] goPlayerHud 下缺少 goArmor（护甲徽标），" +
                               "请在 BattleFormWindow.prefab 里补上");
            }

            if (armor != null)
            {
                m_ArmorRoot = armor.gameObject;
                var icon = armor.Find("imgArmorIcon");
                m_ArmorIcon = icon == null ? null : icon.GetComponent<Image>();
                var value = armor.Find("txtArmor") != null
                    ? armor.Find("txtArmor").GetComponent<TextMeshProUGUI>()
                    : null;
                m_ArmorText = value;
            }

            if (s_IconSet == null)
            {
                s_IconSet = Resources.Load<IntentIconSet>("Config/IntentIconSet");
            }

            if (m_ArmorIcon != null && s_IconSet != null)
            {
                // 护甲就用「防御意图」那张图标
                m_ArmorIcon.sprite = s_IconSet.Get(EnemyIntentType.Defend);
                m_ArmorIcon.preserveAspect = true;
            }

            if (m_ArmorRoot != null)
            {
                m_ArmorRoot.SetActive(false);
            }
        }

        /// <summary>
        /// 搭舞台区：与 EnemyArea 同区域，里面放「宝箱」和「路线选项」两个容器。
        /// 只在运行时建一次；敌人区仍然由 <see cref="BuildEnemyArea"/> 管理。
        /// </summary>
        private void EnsureStage()
        {
            if (m_Stage != null)
            {
                return;
            }

            m_Stage = GetComponentInChildren<BattleStageView>(true);
            if (m_Stage != null)
            {
                return;
            }

            // 以 EnemyArea 的矩形为准（没有就以窗体中心上方为基准）
            RectTransform anchorRect = m_EnemyArea;
            if (anchorRect == null)
            {
                Transform authored = m_FormRect.Find("EnemyArea");
                anchorRect = authored as RectTransform;
            }

            var stageGo = new GameObject("StageArea", typeof(RectTransform), typeof(BattleStageView));
            var stageRect = (RectTransform)stageGo.transform;
            stageRect.SetParent(m_FormRect, false);
            stageRect.anchorMin = new Vector2(0.5f, 1f);
            stageRect.anchorMax = new Vector2(0.5f, 1f);
            stageRect.pivot = new Vector2(0.5f, 1f);
            stageRect.anchoredPosition = new Vector2(0f, -203.98f);
            stageRect.sizeDelta = new Vector2(900f, 347f);

            if (anchorRect != null)
            {
                stageRect.anchorMin = anchorRect.anchorMin;
                stageRect.anchorMax = anchorRect.anchorMax;
                stageRect.pivot = anchorRect.pivot;
                stageRect.anchoredPosition = anchorRect.anchoredPosition;
                stageRect.sizeDelta = anchorRect.sizeDelta;
                stageRect.SetSiblingIndex(anchorRect.GetSiblingIndex());
            }

            RectTransform chest = CreateStageContainer(stageRect, "goChest");
            RectTransform routes = CreateStageContainer(stageRect, "goRoutes");

            m_Stage = stageGo.GetComponent<BattleStageView>();
            m_Stage.Initialize(chest, routes);
        }

        private static RectTransform CreateStageContainer(RectTransform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            go.SetActive(false);
            return rect;
        }

        // ------------------------------------------------------------ 幕 / 场牌匾
        // 左上角显示「第一幕 · 第 2 场」。预制体里原来那块「关卡 1 / 5」占位文本
        // 会被收起，牌匾在运行时搭（和舞台区同样的理由：不手改 UIBind 预制体）。

        private RectTransform m_ActBadge;
        private TextMeshProUGUI m_ActBadgeText;

        private const string ActPlaquePath = "Art/UI/Act/act_plaque";
        private const string ActOrnamentPath = "Art/UI/Act/act_ornament";

        private void EnsureActBadge()
        {
            if (m_ActBadge != null || m_FormRect == null)
            {
                return;
            }

            // 沿用占位文本的位置与尺寸，免得和金币 HUD / 敌人区打架
            Vector2 position = new Vector2(180f, -60f);
            Vector2 size = new Vector2(320f, 44f);
            Transform placeholder = m_FormRect.Find("Stage");
            if (placeholder != null)
            {
                var placeholderRect = (RectTransform)placeholder;
                position = placeholderRect.anchoredPosition;
                size = placeholderRect.sizeDelta;
                placeholder.gameObject.SetActive(false);
            }

            RectTransform badge = UiFactory.CreateRect(m_FormRect, "goActBadge");
            badge.anchorMin = new Vector2(0f, 1f);
            badge.anchorMax = new Vector2(0f, 1f);
            badge.pivot = new Vector2(0.5f, 0.5f);
            badge.anchoredPosition = position;
            badge.sizeDelta = new Vector2(Mathf.Max(size.x, 300f), Mathf.Max(size.y, 54f));

            var plaque = badge.gameObject.AddComponent<Image>();
            Sprite plaqueSprite = Resources.Load<Sprite>(ActPlaquePath);
            if (plaqueSprite != null)
            {
                plaque.sprite = plaqueSprite;
                plaque.type = Image.Type.Sliced;
                plaque.pixelsPerUnitMultiplier = 1f;
                plaque.color = Color.white;
            }
            else
            {
                // 美术资源缺失时退回纯色底，至少能看清字
                plaque.color = new Color(0.16f, 0.11f, 0.09f, 0.92f);
                Debug.LogWarning("[幕/场] 缺少牌匾素材 " + ActPlaquePath + "，暂用纯色底");
            }

            // 场次板同时是「设置」入口：点一下弹出设置（和 Esc 同一个界面）
            plaque.raycastTarget = true;
            var badgeButton = badge.gameObject.AddComponent<Button>();
            badgeButton.transition = Selectable.Transition.None;
            badgeButton.targetGraphic = plaque;
            badgeButton.onClick.AddListener(() => SettingsOverlay.Toggle());

            Sprite ornament = Resources.Load<Sprite>(ActOrnamentPath);
            CreateBadgeOrnament(badge, "imgActOrnamentLeft", ornament, new Vector2(0f, 0.5f),
                new Vector2(24f, 0f));
            CreateBadgeOrnament(badge, "imgActOrnamentRight", ornament, new Vector2(1f, 0.5f),
                new Vector2(-24f, 0f));

            m_ActBadgeText = UiFactory.CreateLabel(badge, "txtActFloor", string.Empty, 26,
                new Color(0.98f, 0.90f, 0.72f), badge.sizeDelta, new Vector2(0.5f, 0.5f),
                Vector2.zero);
            m_ActBadgeText.enableWordWrapping = false;
            m_ActBadgeText.overflowMode = TextOverflowModes.Overflow;

            m_ActBadge = badge;
        }

        private static void CreateBadgeOrnament(RectTransform parent, string name, Sprite sprite,
            Vector2 anchor, Vector2 position)
        {
            if (sprite == null)
            {
                return;
            }

            RectTransform rect = UiFactory.CreateRect(parent, name);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(14f, 14f);

            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = new Color(0.83f, 0.68f, 0.36f);
            image.raycastTarget = false;
            image.preserveAspect = true;
        }

        /// <summary>刷新牌匾文案；牌匾还没搭就先搭。</summary>
        private void RefreshActBadge(RunState run)
        {
            EnsureActBadge();
            if (m_ActBadgeText == null || run == null)
            {
                return;
            }

            m_ActBadgeText.text = run.ActFloorText;
        }

        /// <summary>
        /// 战斗界面关闭 = 战斗状态机退出。这里必须把整场战斗的东西清干净，
        /// 否则手牌、buff、待结算队列、静态预览源会泄露到下一场或其它界面。
        /// </summary>
        protected override void OnClose(bool isShutdown, object userData)
        {
            ReleaseBattleState();
            base.OnClose(isShutdown, userData);
        }

        /// <summary>清空一切与「这一场战斗」有关的状态（不包括 RunState 这种整局数据）。</summary>
        private void ReleaseBattleState()
        {
            // 血条不再跟整局血量走（界面要关了，别留事件订阅）
            UnbindRunHp();

            // 预览面板挂在根 Canvas 上，不随战斗界面销毁；退出战斗前必须主动收起
            CardInspectService.DismissAll();

            // 商店 / 火堆的浮层也是独立窗口，关战斗界面时要一起收掉
            CloseStageServiceScreens();

            StopAllCoroutines();
            m_BattleIntro = null;

            // 界面上的临时对象与缓存
            m_HandViews.Clear();
            m_EnemyCardViews.Clear();
            m_CardLastWorldPos.Clear();
            m_HoverTarget = null;
            m_ChoiceView = null;
            m_Busy = false;
            m_HandDirty = false;
            m_RenderDirty = false;
            m_FlipAnimating = 0;

            // 静态引用（最容易泄露的地方）
            CardPreviewSource.State = null;
            CardPreviewSource.Target = null;
            DebugPendingLineup = null;
            DebugPendingOpeningHand = null;
            PendingRouteSelect = false;
            m_PendingPool = null;
            m_PendingEncounterIds = null;

            if (m_PlayerBuffStrip != null)
            {
                Destroy(m_PlayerBuffStrip.gameObject);
                m_PlayerBuffStrip = null;
            }

            // ViewModel 里还握着上一场的 CardInstance / EnemyInstance
            m_Vm.Update(null, null);

            if (m_State != null)
            {
                m_State.Clear();
                m_State = null;
            }

            // 教程协程已被 StopAllCoroutines 终止，这里只清引用
            ReleaseTutorial();
        }

        protected override void OnShow()
        {
            UnityEngine.Debug.Log("[战斗] G OnShow 开始");

            // 血条绑定整局血量：每次打开界面（含读档后的「继续游戏」）都重新绑定并初始化一次
            BindRunHp();

            // 商店 / 火堆：同一个窗口、只换舞台内容，不进入战斗
            if (PendingStageFlow != null)
            {
                System.Action<BattleForm> flow = PendingStageFlow;
                PendingStageFlow = null;
                flow(this);
                return;
            }

            // 「开始新游戏」走选关：先只显示路线选项，选中战斗节点才开打
            if (PendingStarterSelect)
            {
                PendingStarterSelect = false;
                BeginStarterSelect();
                return;
            }

            if (PendingRouteSelect)
            {
                PendingRouteSelect = false;
                EnterRouteSelect();
                return;
            }

            StartBattle();
        }

        /// <summary>
        /// 开局选初始牌组：幕布关着，桌上摆两个牌盒，选完才开始建这一局。
        /// 选完直接进路线选择（新局的第一步就是选关），和原来的「开始新游戏」一致。
        /// </summary>
        private void BeginStarterSelect()
        {
            CurtainView.CloseAll();

            // 桌上只留牌盒：手牌 / 敌人 / 玩家血条 / 结束回合 / 状态文字都先收起来
            if (m_HandRoot != null)
            {
                m_HandRoot.gameObject.SetActive(false);
            }

            if (m_EnemyArea != null)
            {
                m_EnemyArea.gameObject.SetActive(false);
            }

            if (btnEndTurn != null)
            {
                btnEndTurn.gameObject.SetActive(false);
            }

            Transform playerHud = m_FormRect != null ? m_FormRect.Find("goPlayerHud") : null;
            if (playerHud != null)
            {
                playerHud.gameObject.SetActive(false);
            }

            // 能量球也是战斗态的东西，选牌阶段先收起来
            Transform energy = m_FormRect != null ? m_FormRect.Find("energy") : null;
            if (energy != null)
            {
                energy.gameObject.SetActive(false);
            }

            if (txtStatus != null)
            {
                txtStatus.text = string.Empty;
            }

            // 提示文字本来在屏幕中间，会和牌盒打架；挪到上方
            if (txtHint != null)
            {
                txtHint.text = "选择一套初始牌组开始这一局";
                var hintRect = txtHint.rectTransform;
                hintRect.anchorMin = new Vector2(0.5f, 1f);
                hintRect.anchorMax = new Vector2(0.5f, 1f);
                hintRect.pivot = new Vector2(0.5f, 1f);
                hintRect.anchoredPosition = new Vector2(0f, -120f);
            }

            StarterDeckPickBar.Create(m_FormRect, preset =>
            {
                if (m_HandRoot != null)
                {
                    m_HandRoot.gameObject.SetActive(true);
                }

                if (m_EnemyArea != null)
                {
                    m_EnemyArea.gameObject.SetActive(true);
                }

                if (btnEndTurn != null)
                {
                    btnEndTurn.gameObject.SetActive(true);
                }

                if (playerHud != null)
                {
                    playerHud.gameObject.SetActive(true);
                }

                if (energy != null)
                {
                    energy.gameObject.SetActive(true);
                }

                // 选的是哪套就按哪套开局，然后进选关
                TurnCard.Game.Run.RunState.NewRun(preset);

                // NewRun 换掉的是 RunState.Current 这个实例；血条是订阅在具体实例上的，
                // 不重新绑定的话会继续读开局前的旧对象，血量就永远停在满血。
                BindRunHp();
                EnterRouteSelect();
            });
        }

        private void EnsureFonts()
        {
            // 预制体里标成像素字的数字（血量 / 护甲 / 牌堆数 / 能量）会被 EnsureFont 跳过
            UiFactory.EnsureFont(transform);
        }

        private void BuildRuntime()
        {
            var canvas = GetComponentInParent<Canvas>();

            // 左上角金币 HUD（goGoldHud）已经做进预制体，由 GoldHud 组件自己刷新数字


            m_ArrowLayer = new GameObject("ArrowLayer", typeof(RectTransform))
                .GetComponent<RectTransform>();
            m_ArrowLayer.SetParent(m_FormRect, false);
            m_ArrowLayer.anchorMin = Vector2.zero;
            m_ArrowLayer.anchorMax = Vector2.one;
            m_ArrowLayer.offsetMin = Vector2.zero;
            m_ArrowLayer.offsetMax = Vector2.zero;

            var arrowGo = new GameObject("Arrow", typeof(RectTransform), typeof(BezierArrow));
            arrowGo.transform.SetParent(m_ArrowLayer, false);
            var arrowRect = (RectTransform)arrowGo.transform;
            arrowRect.anchorMin = Vector2.zero;
            arrowRect.anchorMax = Vector2.one;
            arrowRect.offsetMin = Vector2.zero;
            arrowRect.offsetMax = Vector2.zero;
            m_Arrow = arrowGo.GetComponent<BezierArrow>();
            // 像素色板在 BezierArrow 里；这里给白色，表示不做整体染色
            m_Arrow.color = Color.white;
            arrowGo.SetActive(false);



            m_Audio = gameObject.AddComponent<AudioSource>();
            m_Audio.playOnAwake = false;

            BuildChoiceLayer();
            BuildChoiceButton();

            btnEndTurn.onClick.AddListener(OnEndTurnClicked);
            btnDrawPile.onClick.AddListener(OpenDrawPile);
            btnDiscardPile.onClick.AddListener(OpenDiscardPile);
            HookExhaustPileButton();

            // 输入泵：排队中的操作由它逐条执行（见 Docs/45-输入排队调研.md）
            if (m_InputPump == null)
            {
                m_InputPump = StartCoroutine(InputPumpRoutine());
            }

            BuildDeckSign();

            // 左上角幕 / 场牌匾（战斗与选关都看得到）
            EnsureActBadge();
            if (TurnCard.Game.Run.RunState.HasRun)
            {
                RefreshActBadge(TurnCard.Game.Run.RunState.Current);
            }

            // 新手教程：独立预制体，挂在窗口最上层，开局后按需显示
            EnsureTutorialOverlay();
        }

        /// <summary>右上角挂一块「牌组」木牌，点开就是玩家的牌组。</summary>
        private void BuildDeckSign()
        {
            if (m_FormRect == null)
            {
                return;
            }

            DeckSign.Create(m_FormRect, OpenDeck);
        }

        /// <summary>
        /// 按池子挑一个阵容，返回按 order 排好的敌人定义列表。
        /// 找不到阵容时退回该池子的单个敌人，保证能进战斗。
        /// </summary>
        private TurnCard.Game.Data.EnemyDefinition[] ResolveEncounter(TurnCard.Game.Data.EnemyPool pool)
        {
            // 选关刷新时抽好的组合会走 m_PendingEncounterIds，这里只处理
            // 「没有预抽」的入口（调试台直接开战、旧路线等）。
            if (TurnCard.Game.Run.EncounterResolver.TryDraw(m_Content, pool, out int[] enemyIds))
            {
                var stored = TurnCard.Game.Run.EncounterResolver.Resolve(m_Content, enemyIds);
                if (stored != null && stored.Length > 0)
                {
                    return stored;
                }
            }

            return new[] { PickEnemy(pool) };
        }

        /// <summary>
        /// 敌人区：横向布局组，多个怪物自动排开、整体居中。
        /// </summary>
        private const float EnemySpacing = 36f;

        /// <summary>
        /// 敌人卡尺寸：读自预制体 EnemyCard，代码不再写死。
        /// 48×64 网格 ×4 = 192×256 这个规格见 <c>Docs/21-敌人卡面.md</c>，
        /// 但真值在预制体里，改预制体即生效。
        /// </summary>
        private static float EnemyCardWidth => EnemyCardView.DefaultSize.x;

        private static float EnemyCardHeight => EnemyCardView.DefaultSize.y;

        /// <summary>
        /// 手牌卡牌尺寸：直接用 CardView 预制体里定的尺寸（CardWidth/CardHeight）。
        /// 以前这里有一个 HandCardScale = 1.5，只在手牌区放大，导致牌堆/牌组里的同一张牌小一圈；
        /// 现在 1.5 已经烘焙进 CardView.prefab，所有界面看到的卡牌大小一致，手牌不再单独缩放。
        /// </summary>
        private static float HandCardWidth => CardView.CardWidth;

        /// <summary>
        /// 敌人区：优先使用预制体里的 EnemyArea 节点（位置与站位都可以手动编辑）。
        ///
        /// 预制体结构：
        /// <code>
        /// EnemyArea          锚点 / 位置 / 尺寸自己调
        /// ├─ Slot1          第 1 个敌人的站位（空 RectTransform，不显示）
        /// ├─ Slot2
        /// └─ Slot3
        /// </code>
        /// 代码只把敌人卡塞进对应 Slot 的坐标，不改容器尺寸与站位；
        /// 没有 Slot 时退回「按数量自动横排居中」的旧行为。
        /// </summary>
        private void BuildEnemyArea()
        {
            if (m_EnemyArea == null)
            {
                Transform authored = m_FormRect.Find("EnemyArea");
                if (authored != null)
                {
                    m_EnemyArea = (RectTransform)authored;
                }
                else
                {
                    // 预制体没有 EnemyArea 时的运行时兜底
                    var go = new GameObject("EnemyArea", typeof(RectTransform));
                    m_EnemyArea = (RectTransform)go.transform;
                    m_EnemyArea.SetParent(m_FormRect, false);
                    m_EnemyArea.anchorMin = new Vector2(0.5f, 1f);
                    m_EnemyArea.anchorMax = new Vector2(0.5f, 1f);
                    m_EnemyArea.pivot = new Vector2(0.5f, 1f);
                    m_EnemyArea.anchoredPosition = new Vector2(0f, -96f);
                }
            }

            // 只清敌人卡，保留 Slot 标记（倒序删：Destroy 帧末才生效）
            for (int c = m_EnemyArea.childCount - 1; c >= 0; c--)
            {
                Transform child = m_EnemyArea.GetChild(c);
                if (child.GetComponent<EnemyCardView>() != null)
                {
                    Destroy(child.gameObject);
                }
            }

            m_EnemyCardViews.Clear();

            int count = m_State.Enemies.Count;

            // 预制体配了 Slot 就按 Slot 摆，否则按数量自动横排
            bool hasSlots = m_EnemyArea.Find("Slot1") != null;

            float cardW = EnemyCardWidth;
            float width = count * cardW + Mathf.Max(0, count - 1) * EnemySpacing;

            if (!hasSlots)
            {
                m_EnemyArea.sizeDelta = new Vector2(width, EnemyCardHeight);
            }

            float left = -width * 0.5f + cardW * 0.5f;

            for (int i = 0; i < count; i++)
            {
                EnemyCardView view = EnemyCardView.Create(m_EnemyArea, m_State.Enemies[i]);
                if (view == null)
                {
                    continue;
                }

                var rect = view.Rect;
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);

                // 横向始终按「卡宽 + 间距」自动居中排开：卡牌尺寸是固定的（192×256），
                // 让站位跟着卡宽走才不会因为改尺寸而错位。
                // Slot 只贡献纵向位置，美术/策划仍然可以在预制体里调整整排的高度。
                var slot = hasSlots ? m_EnemyArea.Find("Slot" + (i + 1)) as RectTransform : null;
                float y = slot != null ? slot.anchoredPosition.y : 0f;
                rect.anchoredPosition = new Vector2(left + i * (cardW + EnemySpacing), y);

                m_EnemyCardViews.Add(view);
            }

            // Slot 只是站位标记，不显示
            for (int c = 0; c < m_EnemyArea.childCount; c++)
            {
                Transform child = m_EnemyArea.GetChild(c);
                if (child.name.StartsWith("Slot"))
                {
                    child.gameObject.SetActive(false);
                }
            }

            // 敌人区要在背景之上、手牌之下
            m_EnemyArea.transform.SetSiblingIndex(1);
        }

        /// <summary>
        /// 从指定池子里随机抽一个敌人。
        /// 池子为空时退回全部敌人，避免配置漏项直接进不了战斗。
        /// </summary>
        private TurnCard.Game.Data.EnemyDefinition PickEnemy(TurnCard.Game.Data.EnemyPool pool)
        {
            var poolList = new List<TurnCard.Game.Data.EnemyDefinition>();
            foreach (var e in m_Content.Enemies)
            {
                // 占位怪（HP 还是 1 的半成品）不进随机池
                if (e != null && e.Pool == pool && !e.Disabled)
                {
                    poolList.Add(e);
                }
            }

            if (poolList.Count == 0)
            {
                foreach (var e in m_Content.Enemies)
                {
                    if (e != null && !e.Disabled)
                    {
                        poolList.Add(e);
                    }
                }
            }

            if (poolList.Count == 0)
            {
                return m_Content.Enemies.Length > 0 ? m_Content.Enemies[0] : null;
            }

            return poolList[UnityEngine.Random.Range(0, poolList.Count)];
        }

        /// <summary>
        /// 开一场战斗的完整时序：
        /// 清场 → 关幕（倒放）→ 停在关幕帧 → 初始化怪物 → 战斗初始化 → 开幕。
        /// </summary>
        private void StartBattle()
        {
            m_Content = Resources.Load<BattleContent>("BattleContent");
            if (m_Content == null || m_Content.Cards.Length == 0)
            {
                txtHint.text = "缺少 BattleContent，请先生成数据表";
                return;
            }

            // 1) 清场：上一场的手牌/敌人卡/结算文字/buff 条/舞台全部清掉
            ResetBattleState();

            if (m_BattleIntro != null)
            {
                StopCoroutine(m_BattleIntro);
            }

            m_BattleIntro = StartCoroutine(BattleIntroRoutine());
        }

        private System.Collections.IEnumerator BattleIntroRoutine()
        {
            // 1) 战斗开始前：播放关幕动画（倒放），并停在关幕帧。
            //    本来就是关着的（第一场）就保持关幕，不播动画，免得闪一下。
            bool closing = CurtainView.CloseAnimatedAll();
            if (closing)
            {
                float close = CurtainView.CloseDuration;
                if (close > 0f)
                {
                    yield return new WaitForSecondsRealtime(close);
                }
            }

            // 2) 初始化怪物 + 战斗初始化
            BuildBattle();

            // 3) 保持在关幕帧，让「关 → 开」看得出来
            float hold = FlowSettings.Current.CurtainHold;
            if (hold > 0f)
            {
                yield return new WaitForSecondsRealtime(hold);
            }

            // 4) 开幕
            CurtainView.PlayAll();

            // 5) 等幕布真正拉开再判定新手教程：
            //    教程盖在最上层，提前显示会压在关着的幕布上。
            //    幕布状态异常时最多等 3 秒，避免开场卡死。
            float curtainWait = 0f;
            while (CurtainView.AnyPlaying && curtainWait < 3f)
            {
                curtainWait += Time.unscaledDeltaTime;
                yield return null;
            }

            yield return new WaitForSecondsRealtime(0.15f);
            NotifyTutorialIntroFinished();

            m_BattleIntro = null;
        }

        private void BuildBattle()
        {
            UnityEngine.Debug.Log("[战斗] 1 创建 BattleState");
            m_State = new BattleState();
            HookState(m_State);

            // 悬停预览 / 牌组列表也要用同一套数值预览
            CardPreviewSource.State = m_State;
            CardPreviewSource.Target = null;

            // 玩家 buff 图标条：挂在血条下方的 buff 区里，订阅容器事件自动刷新
            Transform buffRoot = m_BuffArea != null ? m_BuffArea : (txtStatus != null ? txtStatus.transform : null);
            if (buffRoot != null)
            {
                // 上一场留下的条先拆掉，避免每场战斗都在同一个节点下挂一条
                if (m_PlayerBuffStrip != null)
                {
                    Destroy(m_PlayerBuffStrip.gameObject);
                    m_PlayerBuffStrip = null;
                }

                m_PlayerBuffStrip = BuffIconStrip.Attach((RectTransform)buffRoot, m_State.PlayerBuffs,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero);
            }

            // 有全局进度时用牌组，没有（直接运行本场景调试）就用全部卡牌
            TurnCard.Game.Data.CardDefinition[] deck =
                TurnCard.Game.Run.RunState.Current.ResolveDeck(m_Content);
            if (deck == null || deck.Length == 0)
            {
                deck = m_Content.Cards;
            }

            // 阵容来自配置表：同一 group 的多行按 order 从左到右排开
            UnityEngine.Debug.Log("[战斗] 2 解析阵容");
            TurnCard.Game.Data.EnemyPool pool = m_PendingPool ?? TurnCard.Game.Data.EnemyPool.Normal;
            m_PendingPool = null;

            // 选关时预抽好的遭遇：优先用它，保证和卡片上展示的首个怪物一致
            int[] pendingEncounter = m_PendingEncounterIds;
            m_PendingEncounterIds = null;

            TurnCard.Game.Data.EnemyDefinition[] lineup = DebugPendingLineup;
            DebugPendingLineup = null;

            if (lineup == null || lineup.Length == 0)
            {
                lineup = TurnCard.Game.Run.EncounterResolver.Resolve(m_Content, pendingEncounter);
            }

            if (lineup == null || lineup.Length == 0)
            {
                lineup = ResolveEncounter(pool);
            }

            UnityEngine.Debug.Log("[战斗] 3 阵容人数=" + lineup.Length);

            // 血量从整局进度带入，战斗结束由 SyncRunHp / 结算写回。
            // 必须**先记下来**：Setup 里 PlayerHp 会被置成满血，而 HookState 已经把
            // PlayerHpChanged 接到 SyncRunHp 上，等于 Setup 会先把 RunState.Hp 刷成满血。
            int runHpBeforeBattle = TurnCard.Game.Run.RunState.Current.Hp;

            m_State.Setup(deck, lineup);

            m_State.BeginPlayerHp(runHpBeforeBattle);
            UnityEngine.Debug.Log("[战斗] 4 Setup 完成");

            // 敌人的 buff 变化同样会影响意图数值的显示
            foreach (EnemyInstance enemy in m_State.Enemies)
            {
                if (enemy != null)
                {
                    enemy.Buffs.Changed += _ => MarkPreviewDirty();
                }
            }

            BuildEnemyArea();
            UnityEngine.Debug.Log("[战斗] 5 敌人区完成");

            m_HandRoot.SetAsLastSibling();
            m_ArrowLayer.SetAsLastSibling();

            UnityEngine.Debug.Log("[战斗] 6 开始玩家回合");
            m_State.StartPlayerTurn();
            UnityEngine.Debug.Log("[战斗] 7 抽牌完成 手牌=" + m_State.Hand.Count);

#if UNITY_EDITOR
            // 测试开关（Tools/TurnCard/测试/新卡初始手牌）：每场战斗都从 35–38 开局
            if (UnityEditor.EditorPrefs.GetBool("TurnCard.TestOpeningHand", false))
            {
                m_State.DebugReplaceHand(ResolveCards(new[] { 35, 36, 37, 38 }));
            }
#endif

            // 调试台指定了初始手牌：直接替换（原来抽到的牌进弃牌堆）。
            // 放在测试开关之后，testhand 带参数时以参数为准。
            if (DebugPendingOpeningHand != null)
            {
                int[] openingHand = DebugPendingOpeningHand;
                DebugPendingOpeningHand = null;
                m_State.DebugReplaceHand(ResolveCards(openingHand));
            }

            BuildHand();
            UnityEngine.Debug.Log("[战斗] 8 手牌视图完成");

            RefreshHud();
            UnityEngine.Debug.Log("[战斗] 9 刷新完成");

            // 手牌与敌人卡刚建好，先把数值预览刷一遍
            RefreshAllPreviews();
        }

        /// <summary>战斗状态退出时的清场：手牌、敌人卡、buff 条、结算文字、舞台全部复位。</summary>
        private void ResetBattleState()
        {
            // 新一场开打前，把可能开着的商店 / 火堆浮层收掉
            CloseStageServiceScreens();

            // 上一场残留的排队操作不能带进新战斗
            ClearInputQueue();

            ClearHand();

            if (m_EnemyArea != null)
            {
                for (int c = m_EnemyArea.childCount - 1; c >= 0; c--)
                {
                    Transform child = m_EnemyArea.GetChild(c);
                    if (child.GetComponent<EnemyCardView>() != null)
                    {
                        Destroy(child.gameObject);
                    }
                }
            }

            m_EnemyCardViews.Clear();
            m_LastHitEnemy = null;

            if (m_BuffArea != null)
            {
                for (int i = m_BuffArea.childCount - 1; i >= 0; i--)
                {
                    Transform child = m_BuffArea.GetChild(i);
                    if (child.name == "BuffStrip")
                    {
                        Destroy(child.gameObject);
                    }
                }
            }

            if (txtResult != null)
            {
                txtResult.text = string.Empty;
            }

            if (txtHint != null)
            {
                txtHint.text = string.Empty;
            }

            if (m_Stage != null)
            {
                m_Stage.ClearRoutes();
                m_Stage.HideChest();
                m_Stage.ShowBattle();
            }

            if (btnEndTurn != null)
            {
                btnEndTurn.interactable = true;
                btnEndTurn.gameObject.SetActive(true);
            }

            m_State = null;
            CardPreviewSource.State = null;
            CardPreviewSource.Target = null;
            m_Busy = false;
            m_HandDirty = false;
            m_ResultShown = false;
            m_RewardPicked = false;
            m_VictoryHandled = false;
            m_CostFreeShown = false;

            // 新一场：收起上一场可能还开着的教程，等这次的幕布拉开再判定
            ResetTutorialForBattle();
        }

        private void Update()
        {
            if (!m_RenderDirty || m_State == null)
            {
                return;
            }

            FlushRender();
        }

        /// <summary>
        /// 统一渲染入口：从 ViewModel 取快照，写进各个控件。
        /// 所有刷新都走这里（脏位 + 帧末合并），不再由业务代码零散调用。
        /// </summary>
        private void FlushRender()
        {
            m_RenderDirty = false;

            if (m_State == null)
            {
                return;
            }

            m_Vm.Update(m_State, m_HoverTarget);

            ApplyPlayerHud();
            ApplyEnemyViews();
            ApplyHandViews();
        }

        /// <summary>兼容旧调用：立即刷一次。</summary>
        public void RefreshAllPreviews()
        {
            FlushRender();
        }

        private void MarkRenderDirty()
        {
            m_RenderDirty = true;
        }

        private void MarkPreviewDirty()
        {
            m_RenderDirty = true;
        }

        private void ApplyPlayerHud()
        {
            // 血条以「整局血量」RunState 为唯一数据源：
            // 战斗内 SyncRunHp 每次掉血/回血都会写回 RunState，战斗外（选关/商店/火堆）
            // 直接就是真值；加载存档后只要 BindRunHp 一次就完成初始化。
            if (m_HpRun != null)
            {
                ApplyRunHp();
            }
            else
            {
                // 没有整局数据（直接跑场景调试）时退回战斗状态里的值
                if (m_HpClip != null)
                {
                    Vector2 anchorMax = m_HpClip.anchorMax;
                    anchorMax.x = m_Vm.PlayerHpRatio;
                    m_HpClip.anchorMax = anchorMax;
                }

                if (m_HpText != null)
                {
                    m_HpText.text = m_Vm.PlayerHp + "/" + m_Vm.PlayerHpMax;
                }
            }

            if (m_ArmorRoot != null)
            {
                m_ArmorRoot.SetActive(m_Vm.PlayerArmor > 0);
            }

            if (m_ArmorText != null)
            {
                m_ArmorText.text = m_Vm.PlayerArmor.ToString();
            }

            if (txtStatus != null)
            {
                txtStatus.text = $"{m_Vm.Energy}/{m_Vm.MaxEnergy}";
            }

            if (txtDrawCount != null)
            {
                txtDrawCount.text = m_Vm.DrawCount.ToString();
            }

            if (txtDiscardCount != null)
            {
                txtDiscardCount.text = m_Vm.DiscardCount.ToString();
            }

            if (txtExhaustCount != null)
            {
                txtExhaustCount.text = m_Vm.ExhaustCount.ToString();
            }

            // buff 图标也走 VM：state → ViewModel → 视图
            if (m_PlayerBuffStrip != null)
            {
                m_PlayerBuffStrip.Apply(m_Vm.PlayerBuffs);
            }
        }

        private void ApplyEnemyViews()
        {
            for (int i = m_EnemyCardViews.Count - 1; i >= 0; i--)
            {
                EnemyCardView view = m_EnemyCardViews[i];
                if (view == null)
                {
                    m_EnemyCardViews.RemoveAt(i);
                    continue;
                }

                view.RefreshVisual();
            }

            foreach (BattleViewModel.EnemyVm vm in m_Vm.Enemies)
            {
                EnemyCardView view = ViewFor(vm.Enemy);
                if (view != null)
                {
                    view.ApplyVm(vm.Hp, vm.HpMax, vm.Armor, vm.Name, vm.Buffs,
                        vm.Intent, vm.IntentText, vm.IntentType, vm.IntentModified,
                        vm.AbilityName, vm.AbilityDescription, vm.AbilityIcon);
                }
            }
        }

        private void ApplyHandViews()
        {
            foreach (BattleViewModel.HandVm vm in m_Vm.Hand)
            {
                CardView view = FindView(vm.Card);
                if (view != null)
                {
                    view.SetValuePreview(vm.Damage, vm.Armor, true, vm.Tokens);   // 只给和原值不同的数字染色
                    view.SetCostPreview(vm.Cost);
                    DrainFx.SetHandMark(view.Rect, m_State != null && view.Card != null &&
                        view.Card.FreePlayed && m_State.HasPriceBuff);   // 费用由 VM 按 buff / 光环算好，普通牌也用 VM 值
                }
            }

            RefreshHandCosts();
            RefreshInteractivity();
            RefreshPlayableStates();
        }

        /// <summary>
        /// 订阅战斗状态事件。UI 只通过事件被动刷新，
        /// 不主动去「猜」状态什么时候变了。
        /// </summary>
        /// <summary>
        /// 战斗中每次掉血/回血都立刻写回整局血量（<see cref="RunState.Hp"/>）。
        ///
        /// 以前只在战斗结束时「延迟 1.1 秒的事件」里写一次 —— 那 1.1 秒是给玩家看
        /// 胜利/失败字样用的，界面在这期间被关掉或流程被切走，写回就丢了，
        /// 下一次进火堆看到的还是开局满血。现在改成实时同步，战斗结束那次写回
        /// 只是兜底，不再依赖它。
        /// </summary>
        private static void SyncRunHp(int hp)
        {
            RunState run = RunState.Current;
            if (run == null || run.Hp == hp)
            {
                return;
            }

            run.SetHp(hp);
        }

        /// <summary>血条订阅的整局进度（RunState）。</summary>
        private RunState m_HpRun;

        /// <summary>
        /// 订阅整局血量并立刻初始化一次。
        ///
        /// 只在 OnShow 调：界面每次打开（含「继续游戏」读档后）都会重新绑定，
        /// 保证血条一出现就是存档里的血量，而不是等某次战斗事件才刷新。
        /// </summary>
        private void BindRunHp()
        {
            RunState run = RunState.Current;
            if (m_HpRun != run)
            {
                UnbindRunHp();
                m_HpRun = run;
                if (m_HpRun != null)
                {
                    m_HpRun.HpChanged += OnRunHpChanged;
                }
            }

            ApplyRunHp();
        }

        private void UnbindRunHp()
        {
            if (m_HpRun == null)
            {
                return;
            }

            m_HpRun.HpChanged -= OnRunHpChanged;
            m_HpRun = null;
        }

        private void OnRunHpChanged(int hp)
        {
            ApplyRunHp();
            MarkPreviewDirty();
        }

        /// <summary>把整局血量刷到血条上（裁剪宽度 + 文字）。</summary>
        private void ApplyRunHp()
        {
            if (m_HpRun == null)
            {
                return;
            }

            int hp = m_HpRun.Hp;
            int max = m_HpRun.MaxHp;

            if (m_HpClip != null)
            {
                Vector2 anchorMax = m_HpClip.anchorMax;
                anchorMax.x = max > 0 ? Mathf.Clamp01(hp / (float)max) : 0f;
                m_HpClip.anchorMax = anchorMax;
            }

            if (m_HpText != null)
            {
                m_HpText.text = hp + "/" + max;
            }
        }

        /// <summary>「代价」吸血：敌卡紫雾 + 从玩家血条抽向它的光束。</summary>
        private void PlayLifestealFx(EnemyInstance enemy, CardInstance card)
        {
            EnemyCardView caster = ViewFor(enemy);
            if (caster == null)
            {
                return;
            }

            Transform hpBar = m_FormRect != null ? m_FormRect.Find("goPlayerHud/goHpBar") : null;
            DrainFx.Play(caster, hpBar as RectTransform);
        }
        private void HookState(BattleState state)
        {
            // 模型层的统一变化事件：任何数值/意图/手牌变化都会把 UI 标脏，帧末统一刷新
            state.Changed += MarkRenderDirty;

            // 任何 buff 变化都可能改变显示数值 → 标记数值预览需要重刷
            state.PlayerBuffs.Changed += _ => MarkPreviewDirty();

            state.DamageApplied += (enemy, amount) =>
            {
                m_LastHitEnemy = enemy;
                PlayHitFeedback(amount);

                // 伤害一落地就把**所有**血条刷一遍：
                // 单刷新被打的那张，在连击/瞬发/翻面继承等情况下会和实际血量差一拍。
                RefreshAllHpBars();
                MarkPreviewDirty();
            };
            state.LifestealTriggered += PlayLifestealFx;

            // 敌人回血：在它自己头上弹「+N」，并让血条立刻跟上
            state.EnemyHealed += PlayEnemyHealFeedback;

            // 失去生命是独立事件：弹「-N」但不播受击抖动/弹道
            state.EnemyHpLost += PlayEnemyHpLostFeedback;
            state.PlayerHpLost += PlayPlayerHpLostFeedback;

            // 兜底：每场战斗开始时重新对一次整局血量的订阅，
            // 防止中途有谁换了 RunState.Current（例如开始新游戏时 NewRun）导致血条读到旧对象。
            BindRunHp();

            state.PlayerHpChanged += hp => { RefreshHud(); MarkPreviewDirty(); SyncRunHp(hp); };
            state.PlayerArmorChanged += _ => { RefreshHud(); MarkPreviewDirty(); };
            state.EnergyChanged += _ => { RefreshHud(); MarkPreviewDirty(); };

            // 抽牌只标脏，帧末统一重建一次。
            // 逐张重建会让手牌视图反复销毁/创建（抽 5 张要重建 5 次），
            // 销毁时打断正在跑的 tween，既刷警告也容易卡住。
            state.CardDrawn += _ => m_HandDirty = true;
            state.CardRecovered += card =>
            {
                m_RecoveredCards.Add(card);
                m_HandDirty = true;
            };

            // 触发式能力生效：让手牌里的能力牌弹一下
            state.PowerTriggered += () => PlayPowerTriggerPulse();

            // 弃牌：由 CardDiscarded 驱动「上弹 + 弧线飞入弃牌堆」的动画，
            // 播完自己销毁；手牌列表由 HandRemoveAt 的事件同步。
            state.CardDiscarded += PlayDiscardAnimation;
            state.CardExhausted += _ => m_HandDirty = true;
            state.CardDiscarded += _ => MarkPreviewDirty();
            state.TurnStarted += _ =>
            {
                BuildHand();
                MarkPreviewDirty();
            };

            state.EnemyFlipped += enemy =>
            {
                EnemyCardView flipView = ViewFor(enemy);
                if (flipView != null)
                {
                    flipView.PlayFlip(BattleFxSettings.Current.FlipDuration, null);
                }
            };

            state.EnemyDied += OnEnemyDied;
            state.EnemyFled += OnEnemyFled;

            // 召唤：敌人区是按 m_State.Enemies 一次性建卡的，中途多出来一个就得整排重建
            state.EnemySummoned += _ =>
            {
                BuildEnemyArea();
                MarkRenderDirty();
            };

            state.BattleEnded += victory =>
            {
                // 战斗已经结束：立刻把战斗态清干净，别让它影响奖励界面的数值
                ResetBattleRuntimeAfterEnd();

                if (victory)
                {
                    // 胜利不再弹结果面板，交给舞台区走「宝箱 → 选卡 → 路线」。
                    // 先等斩杀动画播完再开宝箱，否则敌人还在碎裂时宝箱就弹出来了。
                    StartCoroutine(BeginVictoryFlowDelayed(EnemyDeathFx.TotalDuration));
                    return;
                }

                if (!m_ResultShown)
                {
                    m_ResultShown = true;
                    StartCoroutine(ShowResultDelayed(false));
                }
            };
        }

        /// <summary>
        /// 战斗结束（胜或负）时清掉「战斗中」才成立的东西：
        /// 玩家 buff / 护甲 / 待结算队列 / 数值预览源。
        /// 奖励界面就在这场战斗里打开，不清的话卡面数字会带上力量、虚弱这些战斗 buff。
        /// </summary>
        private void ResetBattleRuntimeAfterEnd()
        {
            CardPreviewSource.State = null;
            CardPreviewSource.Target = null;
            m_HoverTarget = null;

            if (m_State != null)
            {
                m_State.PlayerBuffs.Clear();
                m_State.LosePlayerArmor(int.MaxValue);
                m_State.ClearPendingHits();
                m_State.ClearPendingInstants();

                // 血量写回整局进度：新流程（宝箱→选卡→选路）在同一界面里连打多场，
                // 不经过 ProcedureBattle，兜底写回一次（实时同步见 SyncRunHp）。
                TurnCard.Game.Run.RunState run = TurnCard.Game.Run.RunState.Current;
                if (run != null && run.Hp != m_State.PlayerHp)
                {
                    run.SetHp(m_State.PlayerHp);
                }
            }

            m_RenderDirty = true;

            // 手牌数据已清空 → 帧末把手牌视图也拆掉，
            // 否则残留在界面上的牌还带着战斗中的 buff 数值
            m_HandDirty = true;
        }

        /// <summary>
        /// 在舞台区摆一个可点的「摄位」（商店摊位 / 火堆），点下去由调用方弹列表。
        /// 复用现有的路线选项预制体，不新拼布局。
        /// </summary>
        public void ShowStagePlaque(string label, TurnCard.Game.Run.MapNodeType type,
            string hint, System.Action onPick)
        {
            if (btnEndTurn != null)
            {
                btnEndTurn.gameObject.SetActive(false);
            }

            ShowHint(hint);

            if (m_Stage == null)
            {
                // 兜底：没有舞台就去掉提示，避免卡死流程
                UnityEngine.Debug.LogWarning("[舞台] 缺少舞台区，摄位无法显示：" + label);
                return;
            }

            // 商店 / 火堆：舞台上是真的摆一个商人 / 营火，不是又一张剧本卡。
            // 预制体没生成就退回剧本卡，别把流程卡死。
            string serviceProp = ServicePropPrefab(type);
            if (!string.IsNullOrEmpty(serviceProp) &&
                m_Stage.ShowProp(serviceProp, label, () => onPick?.Invoke()))
            {
                return;
            }

            var nodes = new[]
            {
                new TurnCard.Game.Run.MapNode(type, label),
            };

            m_Stage.ShowRoutes(nodes, _ => onPick?.Invoke());
        }

        /// <summary>
        /// 商店 / 火堆的舞台道具预制体路径（Resources 下，无扩展名）。
        ///
        /// 尺寸 / 落点 / 阴影 / 标题位置全在预制体里，代码不再管坐标 ——
        /// 想挪位置就在 Inspector 里拖 StageMerchant / StageCampfire 的 RectTransform。
        /// </summary>
        private static string ServicePropPrefab(TurnCard.Game.Run.MapNodeType type)
        {
            switch (type)
            {
                case TurnCard.Game.Run.MapNodeType.Shop:
                    return "UI/Stage/StageMerchant";
                case TurnCard.Game.Run.MapNodeType.Rest:
                    return "UI/Stage/StageCampfire";
                default:
                    return null;
            }
        }

        /// <summary>
        /// 等斩杀动画播完再进入胜利流程（宝箱）。
        /// 等待时长直接取 <see cref=EnemyDeathFx.TotalDuration/>，改动画时长这里会自动跟上。
        /// </summary>
        /// <summary>还在播的斩杀动画数量（胜利流程要等它们全部播完）。</summary>
        private int m_DeathFxPlaying;

        /// <summary>
        /// 等斩杀动画播完再进入胜利流程（宝箱）。
        /// 不是「等一个固定时长」，而是真的等动画回调结束，
        /// 所以两者时间天然一致；最长兜底一个动画时长，避免回调丢失卡死流程。
        /// </summary>
        private IEnumerator BeginVictoryFlowDelayed(float maxWait)
        {
            float timeout = Time.realtimeSinceStartup + Mathf.Max(0.1f, maxWait) + 0.5f;

            while (m_DeathFxPlaying > 0 && Time.realtimeSinceStartup < timeout)
            {
                yield return null;
            }

            BeginVictoryFlow();
        }

        private IEnumerator ShowResultDelayed(bool victory)
        {
            yield return new WaitForSeconds(0.6f);
            ShowResult(victory);
        }

        private bool m_ResultShown;

        private void LateUpdate()
        {
            // ① 事件流优先：状态层把手牌的增删都变成了事件，视图按序消费。
            //    这是正常的同步路径，不需要任何「对账」。
            if (m_State != null && m_State.Events.Count > 0)
            {
                ConsumeHandEvents();
                m_HandDirty = false;
                EvaluateTutorialTriggers();
                return;
            }

            // ② 演出中不做任何结构变更（翻面动画正在改同一批视图）
            if (m_FlipAnimating > 0)
            {
                return;
            }

            // ③ 兜底对账：只在静默点跑，且开发期把它当断言——
            //    diff 非空说明事件流有缺口，必须修事件，而不是靠它修画面。
            if (!m_HandDirty)
            {
                EvaluateTutorialTriggers();
                return;
            }

            m_HandDirty = false;
            if (m_State != null)
            {
                ReportHandGapIfAny("兜底对账");
                BuildHand();
            }

            // 手牌视图已经同步完，这是触发「初次见到能力牌」的安全点
            EvaluateTutorialTriggers();
        }

        /// <summary>演出队列：所有动画按序播放，队列空才算静默点。</summary>
        private readonly PresentationSequencer m_Sequencer = new PresentationSequencer();

        /// <summary>正在飞的丢弃牌数量（演出队列据此等待这一段播完）。</summary>
        private int m_DiscardAnimating;

        /// <summary>
        /// 一步演出：把手牌事件落到视图上（抽牌飞入 / 弃牌飞出），
        /// 然后等这段动画播完，才轮到队列里的下一步。
        /// </summary>
        private IEnumerator PlayHandEventStep()
        {
            if (m_State == null || m_State.Events.Count == 0)
            {
                yield break;
            }

            // 取一份快照并清空：处理期间可能又有新事件（例如翻面派生），
            // 那些留给下一轮，避免边遍历边改队列。
            var events = new List<BattleState.PresentEvent>(m_State.Events);
            m_State.ClearEvents();

            var fresh = new HashSet<CardView>();
            bool layoutDirty = false;

            for (int i = 0; i < events.Count; i++)
            {
                BattleState.PresentEvent evt = events[i];

                if (BattleState.TraceEvents)
                {
                    Debug.Log($"[事件流] 消费 {i}/{events.Count - 1} {evt.Kind}"
                        + $" card={(evt.Card != null ? evt.Card.Definition.Id.ToString() : "-")}"
                        + $" side={evt.Side}");
                }

                switch (evt.Kind)
                {
                    case BattleState.PresentKind.CardDrawn:
                        if (evt.Card != null && FindView(evt.Card) == null)
                        {
                            CardView created = CreateHandView(evt.Card);
                            if (created != null)
                            {
                                fresh.Add(created);
                                layoutDirty = true;

                                // 立刻补位并发牌：不能等到整步结束，
                                // 否则后面还有翻面动画要等，新牌会停在抽牌堆「半空」。
                                ReorderHandViews();
                                ApplyHandLayout(fresh);
                                fresh.Clear();
                            }
                        }

                        break;

                    case BattleState.PresentKind.CardFlipped:
                    {
                        // 逐张翻面：这一张播完才轮到下一条事件
                        CardView flipView = FindView(evt.Card);
                        if (flipView != null)
                        {
                            yield return FlipAnimStep(flipView, evt.Side, FlipDuration);
                        }

                        break;
                    }

                    case BattleState.PresentKind.CardLeftHand:
                        if (evt.Card != null && RemoveHandView(evt.Card))
                        {
                            layoutDirty = true;
                        }

                        // 丢弃动画播完，才继续下一条
                        yield return WaitDiscardAnimations();
                        break;

                    case BattleState.PresentKind.HandCleared:
                        ClearHand();
                        layoutDirty = true;
                        break;
                }
            }

            if (layoutDirty)
            {
                ReorderHandViews();
                ApplyHandLayout(fresh);
                RefreshInteractivity();
            }

            yield return WaitDiscardAnimations();
            ReportHandGapIfAny("事件消费后");
        }

        /// <summary>等所有「飞向弃牌堆」的动画播完（带超时兜底）。</summary>
        private IEnumerator WaitDiscardAnimations()
        {
            float guard = 0f;
            while (m_DiscardAnimating > 0)
            {
                guard += Time.unscaledDeltaTime;
                if (guard > 3f)
                {
                    Debug.LogWarning("[演出] 丢弃动画超时，继续下一步");
                    m_DiscardAnimating = 0;
                    break;
                }

                yield return null;
            }
        }

        private void ConsumeHandEvents()
        {
            IReadOnlyList<BattleState.PresentEvent> events = m_State.Events;
            var fresh = new HashSet<CardView>();
            bool changed = false;

            for (int i = 0; i < events.Count; i++)
            {
                BattleState.PresentEvent evt = events[i];
                if (TraceHand)
                {
                    Debug.Log($"[手势追踪] 事件 {evt.Kind} card={(evt.Card != null ? evt.Card.Definition.Id.ToString() : "-")} count={evt.Count}");
                }

                switch (evt.Kind)
                {
                    case BattleState.PresentKind.CardDrawn:
                        if (evt.Card != null && FindView(evt.Card) == null)
                        {
                            CardView created = CreateHandView(evt.Card);
                            if (created != null)
                            {
                                fresh.Add(created);
                                changed = true;
                            }
                        }

                        break;

                    case BattleState.PresentKind.CardLeftHand:
                        if (evt.Card != null && RemoveHandView(evt.Card))
                        {
                            changed = true;
                        }

                        break;

                    case BattleState.PresentKind.HandCleared:
                        ClearHand();
                        changed = true;
                        break;
                }
            }

            m_State.ClearEvents();

            // 注意：即使一条事件都没能改动视图，也要重排一次。
            // 弃牌动画会先把视图自己从 m_HandViews 摘掉（好让它飞出去），
            // 等到 CardLeftHand 事件消费时已经找不到视图了 —— 如果这里按
            // 「没有变化就 return」，空出来的位置就永远不会被补上。
            ReorderHandViews();
            ApplyHandLayout(fresh);
            RefreshInteractivity();
            ReportHandGapIfAny("事件消费后");
        }

        /// <summary>
        /// 临时诊断开关：排查「打出后卡牌消失」时打开。
        /// 打开后会在事件消费、视图移除、翻面找不到视图这三处打日志。
        /// </summary>
        private const bool TraceHand = true;

        /// <summary>建一张手牌视图并接管它的交互回调。</summary>
        private CardView CreateHandView(CardInstance card)
        {
            if (card == null)
            {
                return null;
            }

            CardView view = CardView.Create(m_HandRoot, card);
            view.Clicked += OnCardClicked;
            view.DragMoved += OnCardDragMoved;
            view.DragFinished += OnCardDragFinished;
            m_HandViews.Add(view);
            return view;
        }

        /// <summary>移掉一张手牌视图。返回是否真的移除了。</summary>
        private bool RemoveHandView(CardInstance card)
        {
            for (int i = 0; i < m_HandViews.Count; i++)
            {
                CardView view = m_HandViews[i];
                if (view == null)
                {
                    continue;
                }

                if (ReferenceEquals(view.Card, card))
                {
                    if (TraceHand)
                    {
                        Debug.Log($"[手势追踪] 移除视图 id={card.Definition.Id} 面={card.Side} 剩余={m_HandViews.Count - 1}");
                    }

                    Unsubscribe(view);
                    m_HandViews.RemoveAt(i);
                    Destroy(view.gameObject);
                    return true;
                }
            }

            return false;
        }

        /// <summary>把视图列表排成与状态层手牌一致的顺序。</summary>
        private void ReorderHandViews()
        {
            IReadOnlyList<CardInstance> hand = m_State.Hand;
            var ordered = new List<CardView>(hand.Count);
            for (int i = 0; i < hand.Count; i++)
            {
                CardView view = FindView(hand[i]);
                if (view != null)
                {
                    ordered.Add(view);
                }
            }

            m_HandViews.Clear();
            m_HandViews.AddRange(ordered);
        }

        /// <summary>
        /// 开发期断言：视图与状态必须一一对应且顺序一致。
        /// 只在编辑器里报错，发布版静默——它负责「证明没有缺口」，不负责修。
        /// </summary>
        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        private void ReportHandGapIfAny(string where)
        {
            if (m_State == null)
            {
                return;
            }

            IReadOnlyList<CardInstance> hand = m_State.Hand;
            int expected = hand.Count;
            int actual = 0;
            for (int i = 0; i < m_HandViews.Count; i++)
            {
                if (m_HandViews[i] != null)
                {
                    actual++;
                }
            }

            if (actual != expected)
            {
                Debug.LogError($"[事件流缺口] {where}：手牌视图 {actual} 个，状态 {expected} 张");
                return;
            }

            for (int i = 0; i < m_HandViews.Count; i++)
            {
                if (!ReferenceEquals(m_HandViews[i].Card, hand[i]))
                {
                    Debug.LogError($"[事件流缺口] {where}：第 {i} 张视图与状态不一致");
                    return;
                }
            }
        }

        /// <summary>
        /// 让视图和手牌数据保持一致：
        /// 只**补建新抽到的牌**、移除已离手的牌，然后把所有牌平滑推到新位置。
        /// 旧实现是整组销毁重建，所以手牌一变就会看到一轮「全部飞入」，没有位移过渡。
        ///
        /// 注意：保留的牌仍然在 m_State.Hand 里，会命中已有视图，走 TweenHome 而不是
        /// Create + PlayDeal —— 不会看起来像重新抽了一次。
        /// </summary>
        private void BuildHand()
        {
            IReadOnlyList<CardInstance> hand = m_State.Hand;

            // 1) 移除已经不在手牌里的视图（打出/弃牌会自己播飞出动画并先摘掉自己）
            for (int i = m_HandViews.Count - 1; i >= 0; i--)
            {
                CardView view = m_HandViews[i];
                if (view == null)
                {
                    m_HandViews.RemoveAt(i);
                    continue;
                }

                bool still = false;
                for (int k = 0; k < hand.Count; k++)
                {
                    if (ReferenceEquals(hand[k], view.Card))
                    {
                        still = true;
                        break;
                    }
                }

                if (!still)
                {
                    Unsubscribe(view);
                    m_HandViews.RemoveAt(i);
                    Destroy(view.gameObject);
                }
            }

            // 2) 按手牌顺序整理视图，缺的补建（新牌从抽牌堆飞入）
            var ordered = new List<CardView>(hand.Count);
            var fresh = new HashSet<CardView>();
            for (int i = 0; i < hand.Count; i++)
            {
                CardView view = FindView(hand[i]);
                if (view == null)
                {
                    view = CardView.Create(m_HandRoot, hand[i]);
                    view.Clicked += OnCardClicked;
                    view.DragMoved += OnCardDragMoved;
                    view.DragFinished += OnCardDragFinished;
                    fresh.Add(view);
                }

                ordered.Add(view);
            }

            m_HandViews.Clear();
            m_HandViews.AddRange(ordered);

            // 3) 统一布局：新牌飞入，老牌平滑位移
            ApplyHandLayout(fresh);

            // 整体对账已经把状态同步到位，历史事件作废（否则下一帧会被重放）
            if (m_State != null)
            {
                m_State.ClearEvents();
            }

            RefreshInteractivity();
        }

        /// <summary>按当前手牌数量算位置并过渡过去（新牌用发牌动画，老牌用补间）。</summary>
        private void ApplyHandLayout(HashSet<CardView> fresh = null)
        {
            int count = m_HandViews.Count;
            if (count == 0)
            {
                return;
            }

            // 间距自适应：手牌多了就压缩间隙，避免压到两侧牌堆或互相遮挡。
            // 尺寸取卡牌预制体里的实际宽度，手牌不再单独放大。
            HandLayoutSettings cfg = HandLayoutSettings.Current;
            float cardW = HandCardWidth;
            float maxWidth = Mathf.Max(cardW * 2f, m_HandRoot.rect.width - HandSidePadding * 2f);

            float spacing = cardW + HandGap;
            if (count > 1)
            {
                float fit = (maxWidth - cardW) / (count - 1);
                spacing = Mathf.Min(spacing, Mathf.Max(cardW * cfg.MinSpacingRatio, fit));
            }

            float startX = -(count - 1) * spacing * 0.5f;

            for (int i = 0; i < count; i++)
            {
                CardView view = m_HandViews[i];
                if (view == null)
                {
                    continue;
                }

                // 取整，避免像素级错位（像素风尤其明显）
                var target = new Vector2(Mathf.Round(startX + i * spacing), 0f);

                view.SetHomeSilent(target);
                view.transform.SetSiblingIndex(i);

                if (fresh != null && fresh.Contains(view))
                {
                    // 新牌：默认从抽牌堆飞入；从弃牌堆捡回来的那张要从弃牌堆飞出
                    bool fromDiscard = view.Card != null && m_RecoveredCards.Remove(view.Card);
                    Vector2 from = fromDiscard ? HandLocalOfDiscardPile() : HandLocalOfDrawPile();
                    view.PlayDeal(from, 0.3f, i * 0.045f);
                }
                else
                {
                    // 老牌：往新位置滑过去，稍微错峰一点点避免整排一起动
                    view.TweenHome(cfg.LayoutDuration, i * cfg.LayoutStagger);
                }
            }
        }

        private void Unsubscribe(CardView view)
        {
            view.Clicked -= OnCardClicked;
            view.DragMoved -= OnCardDragMoved;
            view.DragFinished -= OnCardDragFinished;
        }

        private void ClearHand()
        {
            foreach (CardView view in m_HandViews)
            {
                if (view == null)
                {
                    continue;
                }

                view.Clicked -= OnCardClicked;
                view.DragMoved -= OnCardDragMoved;
                view.DragFinished -= OnCardDragFinished;
                Destroy(view.gameObject);
            }

            m_HandViews.Clear();
        }

        /// <summary>
        /// 回合结束时手牌飞向弃牌堆再销毁（规则：回合结束手牌全部弃掉，Q2）。
        /// 注意这只在回合结束发生，出牌本身不会移除卡牌。
        /// </summary>
        /// <summary>
        /// 一张牌被弃掉时的表现：从当前位置飞向弃牌堆并缩小淡出。
        /// 由 <c>CardDiscarded</c> 事件驱动，出牌效果弃牌与回合结束弃牌共用。
        /// </summary>
        /// <summary>从弃牌堆捡回来的牌（动画起点用），处理完就移除。</summary>
        private readonly HashSet<CardInstance> m_RecoveredCards = new HashSet<CardInstance>();

        private Vector2 HandLocalOfDiscardPile()
        {
            return btnDiscardPile != null
                ? HandLocalOf(btnDiscardPile.transform.position)
                : new Vector2(-820f, -130f);
        }

        /// <summary>触发式能力生效时，把手牌里所有能力牌轻轻向上弹一下。</summary>
        private void PlayPowerTriggerPulse()
        {
            foreach (CardView view in m_HandViews)
            {
                if (view == null || view.Card == null)
                {
                    continue;
                }

                // 所有能力牌都是「朝上持续生效」的光环，回合结束触发时都可以弹一下
                if (view.Card.Face.Type == CardType.Power)
                {
                    view.PlayPulse();
                }
            }
        }

        private void PlayDiscardAnimation(CardInstance card)
        {
            CardView view = FindView(card);
            if (view == null)
            {
                return;
            }

            RememberCardPosition(card);
            m_HandViews.Remove(view);
            view.Interactable = false;

            // 牌离开了手牌 → 剩下的牌要让位，帧末统一重排（带补间）
            m_HandDirty = true;

            Vector2 target = btnDiscardPile != null
                ? LocalTargetForView(view, btnDiscardPile.transform.position)
                : new Vector2(820f, -130f);

            Debug.Log($"[弃牌追踪] 卡={card?.Definition.Id} 当前={view.Rect.anchoredPosition}"
                + $" 目标={target}"
                + $" 弃牌堆世界={(btnDiscardPile != null ? btnDiscardPile.transform.position.ToString() : "null")}"
                + $" 根pivot={m_HandRoot.pivot} 根尺寸={m_HandRoot.rect.size}"
                + $" 卡pivot={view.Rect.pivot} 卡锚点={view.Rect.anchorMin}");

            // 0.55s + 240 的弧高：够慢能看清「抛出去 → 划一道弧 → 落进弃牌堆」
            view.PlayOut(target, null, BattleFxSettings.Current.DiscardDuration, BattleFxSettings.Current.DiscardArc, BattleFxSettings.Current.DiscardPop);
        }

        /// <summary>
        /// 回合结束时把「已经不在手牌里」的残留视图飞向弃牌堆。
        ///
        /// 注意：**保留的牌还在 m_State.Hand 里，不能一起飞走**。
        /// 之前这里无条件清空 m_HandViews，导致保留牌失去视图；下回合 BuildHand
        /// 只能重新 Create + PlayDeal，看起来像被重新抽了一次。
        /// </summary>
        private void ScatterHandToDiscard()
        {
            if (m_HandViews.Count == 0)
            {
                return;
            }

            var kept = new List<CardView>(m_HandViews.Count);
            var scatter = new List<CardView>();
            foreach (CardView view in m_HandViews)
            {
                if (view == null)
                {
                    continue;
                }

                // 牌还在手牌里（保留 / 未弃）→ 视图留着，下回合只做位移，不重新发牌
                if (view.Card != null && m_State != null && m_State.IsInHand(view.Card))
                {
                    kept.Add(view);
                    continue;
                }

                scatter.Add(view);
            }

            m_HandViews.Clear();
            m_HandViews.AddRange(kept);

            if (scatter.Count == 0)
            {
                return;
            }

            foreach (CardView view in scatter)
            {
                RememberCardPosition(view.Card);
            }

            BattleFxSettings fx = BattleFxSettings.Current;
            int scatterIndex = 0;
            foreach (CardView view in scatter)
            {
                view.Interactable = false;
                Vector2 discardLocal = btnDiscardPile != null
                    ? LocalTargetForView(view, btnDiscardPile.transform.position)
                    : new Vector2(820f, -130f);

                // 每张错峰一点，形成「刷一下收走」的扫动感
                view.PlayOut(discardLocal, null, fx.DiscardDuration, fx.DiscardArc,
                    fx.DiscardPop, scatterIndex * fx.DiscardStagger);
                scatterIndex++;
            }
        }

        // ---------------------------------------------------------------- 输入排队

        /// <summary>
        /// 现在是否接收「排队」操作：玩家回合、没打完、不在选牌/教程/结算里。
        /// 注意它**不看 m_Busy** —— 动画期间正是要收操作的时候。
        /// </summary>
        private bool AcceptsInput =>
            m_State != null && m_State.IsPlayerTurn && !m_State.IsBattleOver &&
            !m_ChoiceMode && !m_TutorialActive && !m_ResultShown;

        /// <summary>泵可以开始执行队列了吗：和 AcceptsInput 同义，但预算好是给协程用的。</summary>
        private bool CanDispatchQueued => !m_Busy && AcceptsInput;

        /// <summary>还能不能往队列里塞「出牌」：结束回合一旦排队，它后面的出牌一律不收（会被丢掉）。</summary>
        private bool AcceptsNewPlay => AcceptsInput && !QueueHasEndTurn();

        private void EnqueuePlay(CardInstance card, EnemyInstance target)
        {
            if (card == null || !AcceptsNewPlay)
            {
                return;
            }

            // 不设上限：玩家连点多少就排多少，执行时用 CanPlay 兜底逐条丢弃。
            m_InputQueue.Enqueue(new QueuedAction
            {
                Kind = QueuedActionKind.PlayCard,
                Card = card,
                Target = target,
            });
        }

        private void EnqueueEndTurn()
        {
            if (!AcceptsInput || QueueHasEndTurn())
            {
                return;
            }

            m_InputQueue.Enqueue(new QueuedAction { Kind = QueuedActionKind.EndTurn });
            RefreshEndTurnButton();
        }

        private bool QueueHasEndTurn()
        {
            foreach (QueuedAction action in m_InputQueue)
            {
                if (action.Kind == QueuedActionKind.EndTurn)
                {
                    return true;
                }
            }

            return false;
        }

        private void ClearInputQueue()
        {
            if (m_InputQueue.Count == 0)
            {
                return;
            }

            m_InputQueue.Clear();
            RefreshEndTurnButton();
        }

        /// <summary>
        /// 输入泵：一帧检查一次，队列里排着东西、而且表现层已经静默（不是 m_Busy），
        /// 就取一条执行。执行期间 m_Busy 会被 PlayCardRoutine / EndTurnRoutine 重新置位，
        /// 所以这一条跑完才会轮到下一条。
        /// </summary>
        private IEnumerator InputPumpRoutine()
        {
            while (true)
            {
                if (CanDispatchQueued && m_InputQueue.Count > 0)
                {
                    QueuedAction action = m_InputQueue.Dequeue();
                    RefreshEndTurnButton();
                    yield return ExecuteQueuedAction(action);
                    continue;
                }

                yield return null;
            }
        }

        private IEnumerator ExecuteQueuedAction(QueuedAction action)
        {
            if (action.Kind == QueuedActionKind.EndTurn)
            {
                // 结束回合 = 这一轮排队的终点：后面排的牌一律作废
                ClearInputQueue();
                yield return EndTurnRoutine();
                yield break;
            }

            // 用模型引用重新找视图：排队期间这张牌可能已经离手（被弃/被消耗）
            CardView view = FindView(action.Card);
            if (view == null)
            {
                yield break;
            }

            // 权威校验：能量、牌是否还在手、目标是否已死、是否还是玩家回合
            if (m_State.CanPlay(action.Card, action.Target) != PlayResult.Ok)
            {
                yield break;
            }

            yield return PlayCardRoutine(view, action.Target);
        }

        /// <summary>结束回合按钮：排着队时显示「排队中…」并禁用，避免重复入队。</summary>
        private void RefreshEndTurnButton()
        {
            if (btnEndTurn == null)
            {
                return;
            }

            if (m_EndTurnCaption == null)
            {
                Transform caption = btnEndTurn.transform.Find("Caption");
                m_EndTurnCaption = caption != null
                    ? caption.GetComponent<TextMeshProUGUI>()
                    : btnEndTurn.GetComponentInChildren<TextMeshProUGUI>(true);
            }

            bool queued = QueueHasEndTurn();
            if (m_EndTurnCaption != null)
            {
                m_EndTurnCaption.text = queued ? EndTurnQueuedCaption : EndTurnCaption;
            }

            btnEndTurn.interactable = !queued;
        }

        private void OnCardClicked(CardView view)
        {
            if (m_ChoiceMode)
            {
                SelectCardForChoice(view);
                return;
            }

            if (!AcceptsInput || view == null || view.Card == null)
            {
                return;
            }

            // 出牌是全局状态切换，先把可能还钉着的预览收掉
            CardInspectService.DismissAll();
            EnqueuePlay(view.Card, null);
        }

        /// <summary>选择模式：点一张手牌把它挪到屏幕中央（还没确认）。</summary>
        private void SelectCardForChoice(CardView view)
        {
            if (view == null || view.Card == null || m_State == null)
            {
                return;
            }

            if (!m_State.SelectForChoice(view.Card))
            {
                return;
            }

            if (m_ChoiceView != null && !ReferenceEquals(m_ChoiceView, view))
            {
                m_ChoiceView.SetChoiceSelected(false);
                m_ChoiceView.UnfocusFromChoice(ChoiceReturnSeconds);
            }

            m_ChoiceView = view;
            view.SetChoiceSelected(true);
            view.FocusForChoice(m_ChoiceLayer, Vector2.zero, ChoiceFocusScale);

            SetConfirmState(true);

            TurnCard.Game.Audio.Sfx.Flip(view.Card.Side == CardFaceSide.Back);
        }

        /// <summary>点勾：确认选择，然后播放翻面与后续结算。</summary>
        private void OnConfirmChoiceClicked()
        {
            if (!m_ChoiceMode || m_State == null)
            {
                return;
            }

            // 丢弃类选择：被选中的牌会从画面中央飞进弃牌堆，先把它挂回手牌层级，
            // 否则选牌层淡出时会把飞行动画一起藏掉
            if (m_State.PendingChoice == ChoiceKind.DiscardHandCard && m_ChoiceView != null)
            {
                m_ChoiceView.DetachChoiceFocus();
            }

            if (!m_State.ConfirmChoice())
            {
                return;
            }

            // 选牌只是「把选择交回去」，真正的翻面/瞬发由 PlayCardRoutine 继续驱动，
            // 保证顺序是：选牌 → 翻面 → 瞬发。
            m_ChoiceDone = true;
        }

        /// <summary>等玩家完成一次选牌（手牌点选 + √，或牌堆点一下）。</summary>
        /// <summary>
        /// 放逐 / 重整旗鼓的逐张推进：
        /// 每张都是「请求翻到正面 → 派发动画 → 等播完 → 执行正面效果 → 播它的伤害」，
        /// 顺序与卡面描述一致。
        /// </summary>
        private IEnumerator PlayExileSteps(EnemyInstance target)
        {
            int guard = 0;
            while (m_State.HasPendingExile && guard < 20)
            {
                guard++;

                // 1) 翻面（数据要等动画开始才翻，避免视觉上「先跳成正面」）
                if (m_State.RequestExileFlip())
                {
                    CommitAndDispatchFlips();
                    yield return WaitForFlipAnimations();
                }

                // 2) 这张翻完之后执行它的正面效果
                bool more = m_State.AdvanceExile();

                // 3) 把这一步产生的伤害/表现播完，再处理下一张
                yield return PlayDamageQueue(target, HitOrigin.Play);

                if (!more)
                {
                    break;
                }
            }
        }

        private IEnumerator RunChoiceRoutine()
        {
            m_ChoiceDone = false;
            EnterChoiceMode();

            while (!m_ChoiceDone)
            {
                yield return null;
            }

            // 先把选中的牌送回手牌，再进入结算：翻面从手牌位置开始，不会和归位补间抢同一张牌
            if (m_ChoiceView != null)
            {
                m_ChoiceView.SetChoiceSelected(false);
                m_ChoiceView.UnfocusFromChoice(ChoiceReturnSeconds);
                yield return new WaitForSeconds(ChoiceReturnSeconds);
            }

            ExitChoiceMode();
        }

        private IEnumerator FinishChoiceRoutine()
        {
            ExitChoiceMode();

            m_Busy = true;
            RefreshHud();

            CommitAndDispatchFlips();
            yield return PlayDamageQueue(m_State.FirstAliveEnemy(), HitOrigin.Play);
            yield return WaitForFlipAnimations();

            if (m_State.HasPendingInstants)
            {
                m_State.ResolvePendingInstants();
                RefreshEnemyCardViews();
                yield return PlayDamageQueue(m_State.FirstAliveEnemy(), HitOrigin.Instant);
            }

            m_ChoiceView = null;
            m_Busy = false;
            RefreshHud();
            BuildHand();
        }

        /// <summary>进入选择模式：压暗战场、弹出提示与勾按钮。</summary>
        private void EnterChoiceMode()
        {
            if (m_ChoiceMode)
            {
                return;
            }

            // 进入选牌态时，所有悬停预览都必须让位
            CardInspectService.DismissAll();

            m_ChoiceMode = true;
            m_ChoiceView = null;

            // 牌堆类选择：直接打开对应牌堆，点一张就拿（不需要二次确认）
            if (m_State.PendingChoice == ChoiceKind.PickFromDrawPile ||
                m_State.PendingChoice == ChoiceKind.PickFromDiscardPile)
            {
                OpenPileForChoice(m_State.PendingChoice);
                return;
            }

            ShowChoiceLayer(true);

            if (m_ChoiceHint != null)
            {
                switch (m_State.PendingChoice)
                {
                    case ChoiceKind.RetainHandCard:
                        m_ChoiceHint.text = "选择一张状态牌，让它获得【保留】";
                        break;
                    case ChoiceKind.DiscardHandCard:
                        m_ChoiceHint.text = "选择一张手牌丢弃";
                        break;
                    default:
                        m_ChoiceHint.text = "选择一张手牌翻面";
                        break;
                }
            }

            if (m_BtnConfirmChoice != null)
            {
                m_BtnConfirmChoice.gameObject.SetActive(true);
                SetConfirmState(false);
            }

            RefreshInteractivity();
        }

        /// <summary>牌堆类选择：开牌堆列表，点一张直接选中并确认。</summary>
        private void OpenPileForChoice(ChoiceKind kind)
        {
            IReadOnlyList<CardInstance> pile = kind == ChoiceKind.PickFromDrawPile
                ? m_State.DrawPile
                : m_State.DiscardPile;

            var list = new List<CardInstance>();
            for (int i = 0; i < pile.Count; i++)
            {
                list.Add(pile[i]);
            }

            ClosePileList();

            CardListViewScreen screen = UIHost.Shared.Open<CardListViewScreen>(
                CardListViewScreen.ResourcePath);
            if (screen == null)
            {
                m_ChoiceDone = true;
                return;
            }

            m_ListView = screen;
            screen.SetHeader(
                kind == ChoiceKind.PickFromDrawPile ? "从抽牌堆选一张" : "从弃牌堆选一张",
                "点一张牌，直接置入手牌");
            screen.ShowCards(list, card =>
            {
                m_State.SelectForChoice(card);
                m_State.ConfirmChoice();
                ClosePileList();
                m_ChoiceDone = true;
            });

            // 关掉列表 = 放弃这次选牌：清掉选择态并结束等待，
            // 不然 PlayCardRoutine 会一直停在等 m_ChoiceDone，整个战斗卡死。
            screen.OnCloseRequested = () =>
            {
                ClosePileList();
                m_State.ClearChoice();
                m_ChoiceDone = true;
            };
        }

        private void ExitChoiceMode()
        {
            m_ChoiceMode = false;
            CardInspectService.DismissAll();

            if (m_ChoiceView != null)
            {
                m_ChoiceView.SetChoiceSelected(false);
                m_ChoiceView.UnfocusFromChoice(0f);
                m_ChoiceView = null;
            }

            if (m_BtnConfirmChoice != null)
            {
                m_BtnConfirmChoice.gameObject.SetActive(false);
            }

            ShowChoiceLayer(false);
            RefreshInteractivity();
        }

        /// <summary>
        /// 选牌层：压暗战场 + 居中提示 + 勾按钮。
        /// 遮罩单独放在「手牌下面」，所以手牌始终是亮的、看上去就能点；
        /// 被选中的牌会临时挂到最上层的 ChoiceLayer 里飞到屏幕中央。
        /// </summary>
        private void BuildChoiceLayer()
        {
            // 遮罩：只压暗战场 / 敌人 / HUD，手牌在它上面
            m_ChoiceScrimRect = UiFactory.CreateRect(m_FormRect, "ChoiceScrim");
            m_ChoiceScrimRect.anchorMin = Vector2.zero;
            m_ChoiceScrimRect.anchorMax = Vector2.one;
            m_ChoiceScrimRect.offsetMin = Vector2.zero;
            m_ChoiceScrimRect.offsetMax = Vector2.zero;
            m_ChoiceScrim = m_ChoiceScrimRect.gameObject.AddComponent<Image>();
            m_ChoiceScrim.color = new Color(0f, 0f, 0f, 0.62f);
            // 挡掉遮罩下面的一切点击（战场、敌人、HUD、牌堆按钮、牌组木牌）；
            // 手牌和选牌层在遮罩上面，不受影响
            m_ChoiceScrim.raycastTarget = true;
            m_ChoiceScrimGroup = m_ChoiceScrimRect.gameObject.AddComponent<CanvasGroup>();
            m_ChoiceScrimRect.gameObject.SetActive(false);

            m_ChoiceLayer = UiFactory.CreateRect(m_FormRect, "ChoiceLayer");
            m_ChoiceLayer.anchorMin = Vector2.zero;
            m_ChoiceLayer.anchorMax = Vector2.one;
            m_ChoiceLayer.offsetMin = Vector2.zero;
            m_ChoiceLayer.offsetMax = Vector2.zero;
            m_ChoiceGroup = m_ChoiceLayer.gameObject.AddComponent<CanvasGroup>();

            // 提示条：顶部装饰很亮，加一层很淡的暗底保证字看得清
            RectTransform hintBg = UiFactory.CreateRect(m_ChoiceLayer, "ChoiceHintBg");
            hintBg.anchorMin = new Vector2(0.5f, 1f);
            hintBg.anchorMax = new Vector2(0.5f, 1f);
            hintBg.pivot = new Vector2(0.5f, 0.5f);
            hintBg.anchoredPosition = new Vector2(0f, -86f);
            hintBg.sizeDelta = new Vector2(640f, 54f);
            var hintBgImage = hintBg.gameObject.AddComponent<Image>();
            hintBgImage.color = new Color(0f, 0f, 0f, 0.38f);
            hintBgImage.raycastTarget = false;

            m_ChoiceHint = UiFactory.CreateLabel(m_ChoiceLayer, "ChoiceHint", string.Empty, 34f,
                new Color(0.98f, 0.94f, 0.84f), new Vector2(1100f, 54f),
                new Vector2(0.5f, 1f), new Vector2(0f, -86f), TextAlignmentOptions.Center);
            m_ChoiceHint.fontStyle = FontStyles.Bold;

            m_ChoiceLayer.gameObject.SetActive(false);
        }

        private void ShowChoiceLayer(bool show)
        {
            if (m_ChoiceLayer == null || m_ChoiceGroup == null || m_ChoiceScrimRect == null)
            {
                return;
            }

            m_ChoiceGroup.DOKill();
            m_ChoiceScrimGroup.DOKill();

            if (show)
            {
                // 遮罩插到手牌前面：它之后（手牌、选牌层）画在上面，手牌不会被压暗。
                // SetSiblingIndex 用的是「移除之后」的最终下标，所以当遮罩原本就在手牌前面时，
                // 要再减 1，否则会插到手牌后面（卡牌会被压暗）。
                if (m_HandRoot != null)
                {
                    int handIndex = m_HandRoot.GetSiblingIndex();
                    int scrimIndex = m_ChoiceScrimRect.GetSiblingIndex();
                    int target = scrimIndex < handIndex ? handIndex - 1 : handIndex;
                    m_ChoiceScrimRect.SetSiblingIndex(Mathf.Max(0, target));
                }

                m_ChoiceScrimRect.gameObject.SetActive(true);
                m_ChoiceScrimGroup.alpha = 0f;
                m_ChoiceScrimGroup.DOFade(1f, 0.15f).SetEase(Ease.OutQuad);

                // 选牌层永远盖在最上面：牌组木牌、结束回合、手牌都在它下面
                m_ChoiceLayer.SetAsLastSibling();
                m_ChoiceLayer.gameObject.SetActive(true);
                m_ChoiceGroup.alpha = 0f;
                m_ChoiceGroup.DOFade(1f, 0.15f).SetEase(Ease.OutQuad);
            }
            else
            {
                if (m_ChoiceScrimRect.gameObject.activeSelf)
                {
                    m_ChoiceScrimGroup.DOFade(0f, 0.12f).SetEase(Ease.InQuad).OnComplete(() =>
                    {
                        if (m_ChoiceScrimRect != null)
                        {
                            m_ChoiceScrimRect.gameObject.SetActive(false);
                        }
                    });
                }

                if (m_ChoiceLayer.gameObject.activeSelf)
                {
                    m_ChoiceGroup.DOFade(0f, 0.12f).SetEase(Ease.InQuad).OnComplete(() =>
                    {
                        if (m_ChoiceLayer != null)
                        {
                            m_ChoiceLayer.gameObject.SetActive(false);
                        }
                    });
                }
            }
        }

        /// <summary>勾按钮的可用态：还没选牌时整体压暗。</summary>
        private void SetConfirmState(bool enabled)
        {
            if (m_BtnConfirmChoice != null)
            {
                m_BtnConfirmChoice.interactable = enabled;
            }

            if (m_ChoiceButtonGroup != null)
            {
                m_ChoiceButtonGroup.alpha = enabled ? 1f : 0.55f;
            }
        }

        /// <summary>勾按钮：屏幕右侧的像素确认键（金色边框 + 绿色勾），参考杀戮尖塔。</summary>
        private void BuildChoiceButton()
        {
            Sprite plateSprite = Resources.Load<Sprite>("Art/UI/battle/btn_confirm");
            Sprite pressedSprite = Resources.Load<Sprite>("Art/UI/battle/btn_confirm_pressed");
            Sprite checkSprite = Resources.Load<Sprite>("Art/UI/battle/icon_check");
            if (plateSprite == null || checkSprite == null)
            {
                Debug.LogError("[BattleForm] 缺少选牌确认按钮素材（Resources/Art/UI/battle/btn_confirm）");
            }

            RectTransform box = UiFactory.CreateRect(m_ChoiceLayer, "BtnConfirmChoice");
            box.anchorMin = new Vector2(0.5f, 0.5f);
            box.anchorMax = new Vector2(0.5f, 0.5f);
            box.pivot = new Vector2(0.5f, 0.5f);
            box.sizeDelta = new Vector2(120f, 80f);
            box.anchoredPosition = new Vector2(312f, -8f);

            var plate = box.gameObject.AddComponent<Image>();
            plate.sprite = plateSprite;
            plate.type = Image.Type.Sliced;
            plate.color = Color.white;

            m_BtnConfirmChoice = box.gameObject.AddComponent<Button>();
            m_BtnConfirmChoice.targetGraphic = plate;
            m_BtnConfirmChoice.onClick.AddListener(OnConfirmChoiceClicked);
            m_BtnConfirmChoice.colors = new ColorBlock
            {
                normalColor = Color.white,
                highlightedColor = new Color(1.1f, 1.06f, 0.96f),
                pressedColor = new Color(0.9f, 0.86f, 0.8f),
                selectedColor = new Color(1.1f, 1.06f, 0.96f),
                disabledColor = Color.white,
                colorMultiplier = 1f,
                fadeDuration = 0.08f,
            };
            m_BtnConfirmChoice.spriteState = new SpriteState { pressedSprite = pressedSprite };

            var buttonGroup = box.gameObject.AddComponent<CanvasGroup>();
            m_ChoiceButtonGroup = buttonGroup;

            RectTransform icon = UiFactory.CreateRect(box, "Check");
            icon.anchorMin = new Vector2(0.5f, 0.5f);
            icon.anchorMax = new Vector2(0.5f, 0.5f);
            icon.pivot = new Vector2(0.5f, 0.5f);
            icon.anchoredPosition = Vector2.zero;
            icon.sizeDelta = new Vector2(60f, 48f);
            var iconImage = icon.gameObject.AddComponent<Image>();
            iconImage.sprite = checkSprite;
            iconImage.raycastTarget = false;

            box.gameObject.SetActive(false);
        }

        private void OnCardDragMoved(CardView view, PointerEventData eventData)
        {
            if (view == null || m_State == null)
            {
                return;
            }

            EnemyCardView hovered = ViewUnder(eventData.position);
            foreach (EnemyCardView enemyView in m_EnemyCardViews)
            {
                if (enemyView != null)
                {
                    enemyView.SetHighlight(ReferenceEquals(enemyView, hovered));
                }
            }

            // 指着某个敌人时，手牌伤害按这个目标的易伤重算
            EnemyInstance hoveredEnemy = hovered != null && !hovered.Enemy.IsDead ? hovered.Enemy : null;
            if (!ReferenceEquals(hoveredEnemy, m_HoverTarget))
            {
                m_HoverTarget = hoveredEnemy;
                CardPreviewSource.Target = hoveredEnemy;
                MarkPreviewDirty();
            }

            // 拖着牌就一直显示箭头：没悬停敌人时指向鼠标，悬停时吸附到那只敌人。
            // 动画期间同样显示 —— 拖拽只是「排队」，不会立刻结算。
            Vector2 to = hovered != null ? (Vector2)hovered.Rect.position : eventData.position;
            ShowArrow(((RectTransform)view.transform).position, to);
        }

        private void OnCardDragFinished(CardView view, PointerEventData eventData)
        {
            if (view == null || m_State == null)
            {
                return;
            }

            foreach (EnemyCardView enemyView in m_EnemyCardViews)
            {
                if (enemyView != null)
                {
                    enemyView.SetHighlight(false);
                }
            }

            HideArrow();

            // 松手后不再对着某个目标，手牌恢复成只算玩家自身 buff 的数值
            if (m_HoverTarget != null)
            {
                m_HoverTarget = null;
                CardPreviewSource.Target = null;
                MarkPreviewDirty();
            }

            EnemyCardView hovered = ViewUnder(eventData.position);

            // 松手先把手牌归位：真正出牌要等队列轮到它（动画期间点的那张不会当场飞出去）
            view.SetLifted(false);
            view.SnapHome();

            if (hovered != null && !hovered.Enemy.IsDead)
            {
                EnqueuePlay(view.Card, hovered.Enemy);
            }
        }

        /// <summary>按 CardInstance 找对应的手牌视图。</summary>
        private CardView FindView(CardInstance card)
        {
            foreach (CardView v in m_HandViews)
            {
                if (v != null && ReferenceEquals(v.Card, card))
                {
                    return v;
                }
            }

            return null;
        }

        /// <summary>
        /// 提交并播放翻面队列：翻面本身会触发瞬发，瞬发可能继续入队。
        /// 出牌和「选择确认」都走这里，保证规则一致。
        /// </summary>
        /// <summary>
        /// 逐个翻面：翻一张 → 播动画 → 动画播完 → 结算这一张的派生（火炮）→ 播派生弹道
        /// → 再翻下一张。顺序和逻辑层的「翻面 → 派生」一一对应。
        /// </summary>
        private IEnumerator PlayFlipsAndDerived(EnemyInstance target)
        {
            BattleFxSettings fx = BattleFxSettings.Current;
            int guard = 0;

            // 卡牌自身效果和第一次翻面之间也留间隔，否则效果刚播完就直接翻
            yield return new WaitForSeconds(fx.StepGap);

            while (guard++ < 32)
            {
                BattleState.FlipStep? step = m_State.CommitNextFlip();
                if (step == null)
                {
                    break;
                }

                CardView view = FindView(step.Value.Card);
                if (view != null)
                {
                    m_FlipAnimating++;
                    bool done = false;
                    view.PlayFlipTo(step.Value.To, fx.FlipDuration, null, () =>
                    {
                        done = true;
                        m_FlipAnimating = Mathf.Max(0, m_FlipAnimating - 1);
                    });

                    float waited = 0f;
                    while (!done)
                    {
                        waited += Time.unscaledDeltaTime;
                        if (waited > 6f)
                        {
                            Debug.LogWarning("[翻面] 动画超时，继续下一步");
                            m_FlipAnimating = Mathf.Max(0, m_FlipAnimating - 1);
                            break;
                        }

                        yield return null;
                    }

                    TurnCard.Game.Audio.Sfx.Flip(step.Value.To == CardFaceSide.Back);
                }

                // 翻面动画 → 它的派生效果之间也留一段间隔
                yield return new WaitForSeconds(fx.StepGap);

                // 翻面动画播完之后，才结算这次翻面的派生效果（自动火炮）
                m_State.ResolveFlipDerived(step.Value.Card);
                yield return PlayDamageQueue(target, HitOrigin.Instant);

                // 派生演出 → 下一张翻面之间同样留间隔（可在 BattleFxSettings 里调）
                yield return new WaitForSeconds(fx.StepGap);
            }
        }

        /// <summary>
        /// 提交翻面请求并把动画分发给各自的 CardView（同一张牌内部串行，不同牌并行）。
        /// 这里不等待动画结束，调用方用 <see cref="WaitForFlipAnimations"/> 等。
        /// </summary>
        private void CommitAndDispatchFlips()
        {
            BattleFxSettings fx = BattleFxSettings.Current;

            while (m_State.IsResolvingFlips)
            {
                BattleState.FlipStep? step = m_State.CommitNextFlip();
                if (step == null)
                {
                    continue;
                }

                CardView view = FindView(step.Value.Card);
                if (view == null)
                {
                    if (TraceHand)
                    {
                        Debug.Log($"[手势追踪] 翻面时找不到视图 id={step.Value.Card.Definition.Id}（视图已被销毁）");
                    }

                    continue;   // 牌已经被弃掉，只结算逻辑
                }

                if (TraceHand)
                {
                    Debug.Log($"[手势追踪] 翻面 id={step.Value.Card.Definition.Id} → {step.Value.To}  scale={view.transform.localScale.x:F2}");
                }

                m_FlipAnimating++;
                CardView flipView = view;
                CardFaceSide flipTo = step.Value.To;
                float flipDuration = fx.FlipDuration;
                if (BattleState.TraceEvents)
                {
                    Debug.Log($"[事件流] 翻面派发（PendingFlips） id={step.Value.Card.Definition.Id} → {step.Value.To}");
                }

                m_Sequencer.Enqueue(FlipAnimStep(flipView, flipTo, flipDuration));
                TurnCard.Game.Audio.Sfx.Flip(step.Value.To == CardFaceSide.Back);
            }
        }

        /// <summary>一步演出：把一张牌翻到指定面，等动画播完（带超时兜底）。</summary>
        private IEnumerator FlipAnimStep(CardView view, CardFaceSide to, float duration)
        {
            if (view == null)
            {
                m_FlipAnimating = Mathf.Max(0, m_FlipAnimating - 1);
                yield break;
            }

            bool done = false;
            view.PlayFlipTo(to, duration, null, () =>
            {
                done = true;
                m_FlipAnimating = Mathf.Max(0, m_FlipAnimating - 1);
            });

            float guard = 0f;
            while (!done)
            {
                guard += Time.unscaledDeltaTime;
                if (guard > 6f)
                {
                    Debug.LogWarning($"[演出] 翻面动画超时 id={view.Card?.Definition.Id}，继续下一步");
                    m_FlipAnimating = Mathf.Max(0, m_FlipAnimating - 1);
                    yield break;
                }

                yield return null;
            }
        }

        /// <summary>等所有翻面动画播完（带超时兜底，避免回调丢失时永久卡死）。</summary>
        private IEnumerator WaitForFlipAnimations()
        {
            float guard = 0f;
            while (m_FlipAnimating > 0)
            {
                guard += Time.unscaledDeltaTime;
                if (guard > 8f)
                {
                    Debug.LogError($"[翻面] 等待超时，剩余计数={m_FlipAnimating}，强制归零以免卡死");
                    m_FlipAnimating = 0;
                    break;
                }

                yield return null;
            }
        }

        /// <summary>把排队的伤害逐发打出去，命中才扣血。</summary>
        /// <summary>取队首中指定来源的那条伤害；没有就返回 false。</summary>
        private bool TryPeekHit(HitOrigin origin, out BattleState.PendingHit hit)
        {
            foreach (BattleState.PendingHit pending in m_State.PendingHits)
            {
                if (pending.Origin == origin)
                {
                    hit = pending;
                    return true;
                }
            }

            hit = default;
            return false;
        }

        /// <summary>
        /// 算一发伤害的起点：优先用来源卡当前的视图；
        /// 牌已经离场（弃掉/用完即弃）就用它离场前的位置快照。
        /// </summary>
        private bool TryGetHitOrigin(CardInstance card, out Vector2 local)
        {
            local = Vector2.zero;
            if (card == null)
            {
                return false;
            }

            CardView view = FindView(card);
            if (view != null)
            {
                local = m_FxLayer.InverseTransformPoint(view.transform.position);
                return true;
            }

            if (m_CardLastWorldPos.TryGetValue(card, out Vector3 world))
            {
                local = m_FxLayer.InverseTransformPoint(world);
                return true;
            }

            return false;
        }

        /// <summary>牌要离场了：记下它最后的位置，后续特效还能从这里出发。</summary>
        private void RememberCardPosition(CardInstance card)
        {
            if (card == null)
            {
                return;
            }

            CardView view = FindView(card);
            if (view != null)
            {
                m_CardLastWorldPos[card] = view.transform.position;
            }
        }

        private IEnumerator PlayDamageQueue(EnemyInstance target, HitOrigin origin)
        {
            if (m_State == null)
            {
                yield break;
            }

            BattleFxSettings fx = BattleFxSettings.Current;

            while (m_State.IsResolving)
            {
                // 队列按来源分流：Play 与翻面动画并行，Instant 等动画播完再播
                if (!TryPeekHit(origin, out BattleState.PendingHit next))
                {
                    yield break;
                }

                int amount = next.Amount;

                // 每一发都按自己的来源卡算起点：瞬发/邻牌的效果不会从被出的那张牌飞出去
                Vector2 from;
                if (!TryGetHitOrigin(next.Source, out from))
                {
                    from = (Vector2)m_FxLayer.InverseTransformPoint(m_FormRect.position);
                }

                CardFace sourceFace = next.Source != null ? next.Source.Face : default;
                bool cannon = IsCannon(sourceFace, amount);

                TurnCard.Game.Audio.Sfx.Attack(amount);

                bool hit = false;
                EnemyCardView hitTargetView = ViewFor(next.Enemy) ?? ViewFor(target);
                Vector2 to = hitTargetView != null
                    ? (Vector2)m_FxLayer.InverseTransformPoint(hitTargetView.Rect.position)
                    : (Vector2)m_FxLayer.InverseTransformPoint(m_FormRect.position);

                TurnCard.Game.UI.Fx.ProjectileView.Play(m_FxLayer, from, to, cannon, () =>
                {
                    TurnCard.Game.Audio.Sfx.Hit();
                    m_State.CommitNextHit();
                    hit = true;
                }, fx.FlightFor(cannon));

                yield return new WaitUntil(() => hit);

                if (m_State.IsBattleOver)
                {
                    m_State.ClearPendingHits();
                    break;
                }

                if (m_State.IsResolving)
                {
                    yield return new WaitForSeconds(fx.HitInterval + fx.ImpactHold);
                }
            }
        }

        private IEnumerator PlayCardRoutine(CardView view, EnemyInstance target)
        {

            PlayResult result = m_State.BeginPlay(view.Card, target,
                out EnemyInstance flippedEnemy, out bool battleEnded);

            if (result == PlayResult.NeedsChoice)
            {
                // 效果要求先选牌：此时**还没翻面、没结算瞬发**。
                // 等玩家选完再调 CompletePlay 继续（见 OnConfirmChoiceClicked）。
                m_Busy = true;
                HideArrow();
                view.SetLifted(false);
                view.SnapHome();
                RefreshHud();

                yield return RunChoiceRoutine();

                m_ChoiceResult = m_State.CompletePlay(out flippedEnemy, out battleEnded);
                if (m_ChoiceResult != PlayResult.Ok)
                {
                    m_Busy = false;
                    RefreshInteractivity();
                    yield break;
                }
            }

            if (result != PlayResult.Ok && result != PlayResult.NeedsChoice)
            {
                ShowHint(DescribeFailure(result));
                view.SetLifted(false);
                view.SnapHome();
                yield break;
            }

            // 不需要选牌的普通出牌：这里必须补上第二段，
            // 否则牌不翻面、瞬发不触发，还会把 m_PlayInProgress 卡住（下一回合都结算不了）。
            if (result == PlayResult.Ok)
            {
                m_ChoiceResult = m_State.CompletePlay(out flippedEnemy, out battleEnded);
                if (m_ChoiceResult != PlayResult.Ok)
                {
                    m_Busy = false;
                    RefreshInteractivity();
                    yield break;
                }
            }

            m_Busy = true;
            HideArrow();

            if (TraceHand && view != null && view.Card != null)
            {
                Debug.Log($"[手势追踪] 出牌结算后 id={view.Card.Definition.Id} 面={view.Card.Side}"
                    + $" 在手={m_State.IsInHand(view.Card)} 视图在手={m_HandViews.Contains(view)}"
                    + $" 手牌={m_State.Hand.Count}/{m_HandViews.Count}");
            }

            // 自弃的牌在 CompletePlay 里已经被丢向弃牌堆，不能再 SnapHome，
            // 否则会把飞出去的牌瞬间拉回手牌位置，看起来像没弃掉。
            if (m_HandViews.Contains(view))
            {
                view.SetLifted(false);
                view.SnapHome();
            }

            RefreshHud();

            // 顺序：
            //   ① 提交翻面并启动动画（同牌串行、跨牌并行）
            //   ② 立刻播「出牌自身」的伤害弹道 —— 与翻面动画同时进行
            //   ③ 等翻面动画结束
            //   ④ 执行翻面收集到的瞬发，再播瞬发弹道
            //   ⑤ 瞬发若又引发翻面（双面火炮），回到 ①
            m_State.BeginDeferDamage();
            try
            {
                int guard = 0;
                while (true)
                {
                    guard++;
                    if (guard > 24)
                    {
                        m_State.ClearPendingHits();
                        m_State.ClearPendingInstants();
                        break;
                    }

                    // 先播「出牌自身」的伤害，再逐个翻面 → 派生 → 派生弹道
                    yield return PlayDamageQueue(target, HitOrigin.Play);
                    yield return PlayFlipsAndDerived(target);

                    // 伤害触发的翻面：先派发动画，再回来看有没有因此产生新的伤害/瞬发。
                    if (m_State.IsResolvingFlips)
                    {
                        continue;
                    }

                    if (!m_State.IsBattleOver && m_State.HasPendingInstants)
                    {
                        m_State.ResolvePendingInstants();

                        if (m_State.LastInstantFlipEnemy != null)
                        {
                            EnemyCardView flippedView = ViewFor(m_State.LastInstantFlipEnemy);
                            m_State.ClearLastInstantFlipEnemy();
                            if (flippedView != null)
                            {
                                flippedView.PlayFlip(FlipDuration, null);
                            }
                        }

                        RefreshEnemyCardViews();

                        yield return PlayDamageQueue(target, HitOrigin.Instant);
                        continue;
                    }

                    if (m_State.IsResolving)
                    {
                        yield return PlayDamageQueue(target, HitOrigin.Instant);
                        continue;
                    }

                    break;
                }

                // 放逐 / 重整旗鼓：逐张「翻面 → 执行正面」
                if (m_State.HasPendingExile)
                {
                    yield return PlayExileSteps(target);
                }

                // 翻面链路已经全部播完：现在才结算「翻面之后」的东西（自弃的弃牌）。
                // 它必须排在翻面派生效果之后 —— 自动火炮那类监听要先看到这张牌翻面。
                if (view != null && view.Card != null)
                {
                    m_State.ResolvePostFlip(view.Card);
                }
            }
            finally
            {
                m_State.EndDeferDamage();
            }

            // 规则：使用后只翻面，卡牌留在手上（Q1、Q8）。
            // 这里不做任何移除，下一次可用背面继续出牌，直到能量耗尽。
            m_Busy = false;
            RefreshHud();

            if (m_State.HasPendingChoice)
            {
                EnterChoiceMode();
            }

            if (battleEnded)
            {
                // 同样要等斩杀动画播完（BattleEnded 事件那条路也会触发，BeginVictoryFlow 内部去重）
                StartCoroutine(BeginVictoryFlowDelayed(EnemyDeathFx.TotalDuration));
            }
        }

        // ---------------------------------------------------------------- 胜利后的舞台流程
        // 胜利 → 宝箱（自动出现，等玩家点）→ 0.5s → 三选一 → 舞台区路线选项 → 同一界面重开下一场。
        // 不再弹「战斗胜利」结果面板，也不再切场景。

        private const int GoldReward = 25;

        /// <summary>胜利后进入奖励房：舞台区放宝箱。</summary>
        private void BeginVictoryFlow()
        {
            if (m_VictoryHandled)
            {
                return;
            }

            m_VictoryHandled = true;

            // 兜底再清一次：胜利可能来自调试/异常路径，BattleEnded 不一定先到。
            // 宝箱一出来就可能在它上面开奖励界面，那时主角的 buff 必须已经清干净。
            ResetBattleRuntimeAfterEnd();

            if (btnEndTurn != null)
            {
                btnEndTurn.interactable = false;
            }

            // 开发者模式：跳过宝箱 → 三选一 → 选路，直接报胜利让流程回开发者界面
            if (DeveloperModeSession.ReturnAfterBattle)
            {
                ShowResult(true);
                return;
            }

            if (m_Stage == null)
            {
                // 预制体没挂舞台区时退回旧行为，避免卡死流程
                ShowResult(true);
                return;
            }

            m_RewardPicked = false;
            m_Stage.ShowChest(OnChestOpened);
        }

        /// <summary>宝箱被点开：等 FlowSettings 里的延迟再弹选卡界面。</summary>
        private void OnChestOpened()
        {
            float delay = FlowSettings.Current.ChestOpenDelay;
            DG.Tweening.DOVirtual.DelayedCall(Mathf.Max(0f, delay), OpenRewardSelection);
        }

        private void OpenRewardSelection()
        {
            TurnCard.Game.Run.RunState run = TurnCard.Game.Run.RunState.Current;

            // 金币奖励带 ±5 浮动，避免每场都拿一模一样的数
            int goldReward = GoldReward + UnityEngine.Random.Range(-5, 6);
            run.AddGold(goldReward);

            CardGridScreen screen = UIHost.Shared.Open<CardGridScreen>(CardGridScreen.ResourcePath);
            if (screen == null)
            {
                ShowRoutes();
                return;
            }

            m_RewardScreen = screen;
            m_RewardPicked = false;

            screen.SetBackground("Art/UI/Flow/bg_reward");
            screen.SetHeader("战斗胜利",
                $"获得 {goldReward} 金币    当前金币 {run.Gold}",
                "点击一张牌拿走；也可以跳过");

            List<CardDefinition> offer = PickRewardCards();
            screen.ShowCards(offer, 1f, offer.Count, card =>
            {
                if (m_RewardPicked)
                {
                    return;
                }

                m_RewardPicked = true;
                if (card != null)
                {
                    run.AddCard(card.Id);
                }

                CloseRewardSelection();
                ShowRoutes();
            });

            screen.AddButton("跳过", () =>
            {
                if (m_RewardPicked)
                {
                    return;
                }

                m_RewardPicked = true;
                CloseRewardSelection();
                ShowRoutes();
            }, true, null, true);
        }

        private void CloseRewardSelection()
        {
            if (m_RewardScreen == null)
            {
                return;
            }

            var form = m_RewardScreen.GetComponent<UnityGameFramework.Runtime.UIForm>();
            if (form != null)
            {
                UIHost.Shared.Close(form);
            }

            m_RewardScreen = null;
        }

        /// <summary>清场并显示这一步的路线选项（普通战斗 / 精英战斗 / 火堆 / 商店）。</summary>
        private void ShowRoutes()
        {
            if (m_Stage == null)
            {
                return;
            }

            RunState run = RunState.Current;

            // 上一场（战斗 / 商店 / 火堆）结算完，推进到下一场；
            // 打完第 3 幕首领时这里会返回 true，直接进通关结算，不再刷路线。
            if (run.SettleNode(FlowSettings.Current.ActHealPercent))
            {
                FinishRunVictory();
                return;
            }

            run.RollRouteOptions(m_Content);
            RefreshActBadge(run);
            m_Stage.ShowRoutes(run.RouteOptions, OnRoutePicked);
        }

        /// <summary>
        /// 第 3 幕首领打完：这一局通关。
        ///
        /// 仍走「结果面板 → BattleFinishedEvent」，让 ProcedureBattle 把血量写回存档；
        /// ProcedureReward 看到 IsVictory 会直接去结算界面（见它的提前返回）。
        /// </summary>
        private void FinishRunVictory()
        {
            m_VictoryHandled = true;

            if (m_Stage != null)
            {
                m_Stage.HideChest();
                m_Stage.ClearRoutes();
            }

            ShowResult(true, "通关");
        }

        /// <summary>玩家选中了一个路线节点。</summary>
        private void OnRoutePicked(int index)
        {
            RunState run = RunState.Current;
            TurnCard.Game.Run.MapNode node = run.ChooseRoute(index);
            if (node == null)
            {
                return;
            }

            m_BattleRound++;
            m_Stage.ShowBattle();

            switch (node.Type)
            {
                case TurnCard.Game.Run.MapNodeType.Elite:
                    StartBattleWithPool(TurnCard.Game.Data.EnemyPool.Elite, node.EnemyIds);
                    break;

                case TurnCard.Game.Run.MapNodeType.Rest:
                    StartServiceStage(TurnCard.Game.Run.MapNodeType.Rest);
                    break;

                case TurnCard.Game.Run.MapNodeType.Shop:
                    StartServiceStage(TurnCard.Game.Run.MapNodeType.Shop);
                    break;

                case TurnCard.Game.Run.MapNodeType.Boss:
                    // 首领也在刷路线时抽好遭遇，卡片剪影与进战斗一致
                    StartBattleWithPool(TurnCard.Game.Data.EnemyPool.Boss, node.EnemyIds);
                    break;

                default:
                    StartBattleWithPool(TurnCard.Game.Data.EnemyPool.Normal, node.EnemyIds);
                    break;
            }
        }

        /// <summary>用指定池子开一场战斗（普通 / 精英 / 首领）。</summary>
        private void StartBattleWithPool(TurnCard.Game.Data.EnemyPool pool, int[] encounterIds = null)
        {
            m_PendingPool = pool;
            m_PendingEncounterIds = encounterIds;
            StartBattle();
        }

        /// <summary>商店 / 火堆的进场协程。</summary>
        private Coroutine m_ServiceIntro;

        /// <summary>
        /// 进入商店 / 火堆：和开一场战斗走同一条时序 ——
        /// 关幕 → 幕布后面把舞台摆好 → 停一下 → 开幕。
        ///
        /// 不这么做的话，立绘会直接「啪」一下出现在拉开的幕布前面，
        /// 和战斗进场的手感对不上。
        /// </summary>
        private void StartServiceStage(TurnCard.Game.Run.MapNodeType type)
        {
            if (m_ServiceIntro != null)
            {
                StopCoroutine(m_ServiceIntro);
            }

            m_ServiceIntro = StartCoroutine(ServiceStageIntroRoutine(type));
        }

        private System.Collections.IEnumerator ServiceStageIntroRoutine(
            TurnCard.Game.Run.MapNodeType type)
        {
            // 1) 关幕：本来就是关着的（刚开过战）就不播，免得闪一下
            bool closing = CurtainView.CloseAnimatedAll();
            if (closing)
            {
                float close = CurtainView.CloseDuration;
                if (close > 0f)
                {
                    yield return new WaitForSecondsRealtime(close);
                }
            }

            // 2) 幕布后面布置：摆立绘 / 剧本卡、抽好货架
            if (type == TurnCard.Game.Run.MapNodeType.Rest)
            {
                BeginRestStage();
            }
            else
            {
                BeginShopStage();
            }

            // 3) 停在关幕帧，让「关 → 开」看得出来
            float hold = FlowSettings.Current.CurtainHold;
            if (hold > 0f)
            {
                yield return new WaitForSecondsRealtime(hold);
            }

            // 4) 开幕
            CurtainView.PlayAll();

            m_ServiceIntro = null;
        }

        /// <summary>进入选关：不打架，只显示这一步的路线选项。</summary>
        public void EnterRouteSelect()
        {
            m_Content = Resources.Load<BattleContent>("BattleContent");
            if (m_Content == null || m_Content.Cards.Length == 0)
            {
                txtHint.text = "缺少 BattleContent，请先生成数据表";
                return;
            }

            ResetBattleState();
            if (txtStatus != null)
            {
                txtStatus.text = string.Empty;
            }

            ShowRoutes();

            // 选关时幕布是拉开的
            CurtainView.PlayAll();
        }

        /// <summary>同一界面重开一场：清场与重建都交给 StartBattle 的时序。</summary>
        private void RestartBattle()
        {
            StartBattle();
        }

        // ---------------- 调试台入口（不进正式逻辑分支） ----------------

        /// <summary>用指定阵容重开一场；传 null 表示按池子随机。</summary>
        public void DebugRestartWith(TurnCard.Game.Data.EnemyDefinition[] lineup)
        {
            DebugPendingLineup = lineup;
            RestartBattle();
        }

        /// <summary>往本场抽牌堆塞一张牌（同时已经加进 RunState 牌组）。</summary>
        public bool DebugAddCardToBattle(TurnCard.Game.Data.CardDefinition def)
        {
            if (m_State == null || def == null)
            {
                return false;
            }

            m_State.DebugAddToDrawPile(def);
            RefreshHud();
            return true;
        }

        /// <summary>调试台用：把当前手牌直接换成指定 id 的一组牌。</summary>
        public bool DebugReplaceHand(int[] ids)
        {
            if (m_State == null || m_Content == null)
            {
                return false;
            }

            m_State.DebugReplaceHand(ResolveCards(ids));
            BuildHand();
            RefreshHud();
            return true;
        }

        private List<TurnCard.Game.Data.CardDefinition> ResolveCards(int[] ids)
        {
            var result = new List<TurnCard.Game.Data.CardDefinition>();
            if (ids == null || m_Content == null)
            {
                return result;
            }

            foreach (int id in ids)
            {
                bool found = false;
                foreach (TurnCard.Game.Data.CardDefinition card in m_Content.Cards)
                {
                    if (card != null && card.Id == id)
                    {
                        result.Add(card);
                        found = true;
                        break;
                    }
                }

                if (!found)
                {
                    UnityEngine.Debug.LogWarning("[调试] 没有 id=" + id + " 的卡牌");
                }
            }

            return result;
        }

        public bool DebugSetEnergy(int value)
        {
            if (m_State == null)
            {
                return false;
            }

            m_State.DebugSetEnergy(value);
            RefreshHud();
            return true;
        }

        public bool DebugKillAll()
        {
            if (m_State == null || m_State.Enemies.Count == 0)
            {
                return false;
            }

            bool killed = false;
            var snapshot = new List<EnemyInstance>(m_State.Enemies);
            foreach (EnemyInstance enemy in snapshot)
            {
                // 敌人血量归零会先翻面（双形态），所以要多打几轮才真的死
                for (int i = 0; i < 8 && enemy != null && !enemy.IsDead; i++)
                {
                    m_State.DamageEnemy(enemy, 9999);
                    killed = true;
                }
            }

            RefreshAllHpBars();
            return killed;
        }

        private static List<CardDefinition> PickRewardCards()
        {
            var result = new List<CardDefinition>();
            BattleContent content = Resources.Load<BattleContent>("BattleContent");
            if (content == null || content.Cards.Length == 0)
            {
                return result;
            }

            // 初始牌（初始牌组里用到的）和诅咒/状态牌不参与奖励抽取，
            // 另外设计者模式里取消勾选「出现在奖励」的卡也排除。
            var starterIds = new HashSet<int>();
            if (content.StarterDeck != null)
            {
                foreach (StarterDeckEntry entry in content.StarterDeck)
                {
                    if (entry != null)
                    {
                        starterIds.Add(entry.CardId);
                    }
                }
            }

            var pool = new List<CardDefinition>();
            foreach (CardDefinition card in content.Cards)
            {
                if (card == null || card.RewardExcluded)
                {
                    continue;
                }

                // 只有「正面就是状态牌」的才是诅咒 / 状态牌；
                // 很多正常卡是「翻面后变成疲惫/磨损」的状态背面，不能因此被排除
                if (card.Front.Type == CardType.Status)
                {
                    continue;
                }

                if (starterIds.Contains(card.Id))
                {
                    continue;   // 初始牌不进奖励
                }

                pool.Add(card);
            }

            for (int i = 0; i < 3 && pool.Count > 0; i++)
            {
                int index = UnityEngine.Random.Range(0, pool.Count);
                result.Add(pool[index]);
                pool.RemoveAt(index);
            }

            return result;
        }

        /// <summary>
        /// 这一下该用炮弹还是箭矢。
        /// 规则：伤害够大（≥8）用炮；「随机 / 全体」这类间接伤害也用炮（比如 装填→开火）。
        /// 以后如果要给某张卡指定特效，可以在表里加一列明确写死，不必靠猜。
        /// </summary>
        private static bool IsCannon(CardFace sourceFace, int damage)
        {
            if (damage >= 8)
            {
                return true;
            }

            // 看「真正产生伤害的那张牌」当前这一面（瞬发卡 / 邻牌 / 被出的牌）
            return IsIndirect(sourceFace);
        }

        /// <summary>是否是「随机 / 全体」这类间接伤害（用炮弹表现）。</summary>
        private static bool IsIndirect(CardFace face)
        {
            string effects = face.Effects;
            if (string.IsNullOrEmpty(effects))
            {
                return false;
            }

            return effects.IndexOf("random", System.StringComparison.OrdinalIgnoreCase) >= 0
                || effects.IndexOf("all", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void OnEndTurnClicked()
        {
            // 动画期间也能点：排进队列，当前这轮表现播完就立刻结束回合
            EnqueueEndTurn();
        }

        /// <summary>
        /// 敌人出招的表现：攻击放弹道（每段一发），防御/强化/削弱放提示。
        /// 伤害本身仍由 ResolveEnemyTurn 结算，这里只负责「看得见」。
        /// </summary>
        private IEnumerator PlayEnemyIntent(EnemyCardView enemyView, EnemyIntentDefinition intent, BattleFxSettings fx)
        {
            if (enemyView == null)
            {
                yield break;
            }

            Vector3 popupAt = txtStatus.rectTransform.position + new Vector3(0f, 10f, 0f);
            Vector2 to = (Vector2)m_FxLayer.InverseTransformPoint(popupAt);

            switch (intent.Intent)
            {
                case EnemyIntentType.Attack:
                    // 攻击动作由 PlayEnemyAttack 负责（卡牌蓄力 + 撞击，不走弹道）
                    break;

                case EnemyIntentType.Defend:
                    PopDamage(popupAt, "护甲 +" + intent.Value, new Color(0.65f, 0.85f, 1f));
                    yield return new WaitForSeconds(0.35f);
                    break;

                case EnemyIntentType.Buff:
                    PopDamage(popupAt, "攻击 +" + intent.Value, new Color(1f, 0.85f, 0.45f));
                    yield return new WaitForSeconds(0.35f);
                    break;

                case EnemyIntentType.Debuff:
                    PopDamage(popupAt, "易伤 +" + intent.Value, new Color(1f, 0.6f, 0.85f));
                    yield return new WaitForSeconds(0.35f);
                    break;

                case EnemyIntentType.Heal:
                    // 回血跳字在结算之后按「实际回复量」弹（HealEnemy → EnemyHealed）。
                    // 不在这里提前弹：治疗量会被血上限截断，提前弹的数字会和实际不符。
                    break;

                default:
                    // 施加 buff / 晕眩 / 翻面：场上有图标和别的提示，不弹数字
                    break;
            }
        }

        /// <summary>
        /// 敌人的攻击：卡牌抬起来蓄力 → 向下撞一下 → 回位；
        /// 撞击那一下结算这一段伤害，并**立即刷新所有血条**（多段时每段都刷）。
        /// </summary>
        private IEnumerator PlayEnemyAttack(EnemyCardView enemyView, BattleFxSettings fx)
        {
            if (enemyView == null || m_State == null)
            {
                yield break;
            }

            int perHit = m_State.EnemyAttackPerHit(enemyView.Enemy);
            int hits = m_State.ConsumeEnemyHitCount(enemyView.Enemy);
            UnityEngine.Debug.Log("[敌人攻击] " + enemyView.Enemy.Form.DisplayName
                + " 意图=" + (enemyView.Enemy.CurrentIntent == null ? "-" : enemyView.Enemy.CurrentIntent.Id.ToString())
                + " 每段=" + perHit + " 段数=" + hits);
            Vector3 popupAt = txtStatus.rectTransform.position + new Vector3(0f, 10f, 0f);

            for (int hit = 0; hit < hits; hit++)
            {
                bool impacted = false;
                TurnCard.Game.Audio.Sfx.Attack(perHit);

                enemyView.PlayAttack(() =>
                {
                    int lost = m_State.ApplyEnemyAttackHit(enemyView.Enemy, perHit);
                    TurnCard.Game.Audio.Sfx.Hit();

                    if (lost > 0)
                    {
                        PopDamage(popupAt, "-" + lost, new Color(1f, 0.45f, 0.45f));
                        m_FormRect.DOShakePosition(0.16f, 6f, 12, 80f, false, true);
                    }

                    // 每一段打完立刻刷新玩家血条与所有敌人卡（不等整轮结算）
                    RefreshAllHpBars();
                    impacted = true;
                });

                yield return new WaitUntil(() => impacted);

                if (m_State.IsBattleOver)
                {
                    yield break;
                }

                if (hit + 1 < hits)
                {
                    yield return new WaitForSeconds(fx.HitInterval);
                }
            }
        }

        private IEnumerator EndTurnRoutine()
        {
            m_Busy = true;
            btnEndTurn.interactable = false;
            CardInspectService.DismissAll();

            // 结束回合是这一轮的终点：队列里剩下的操作全部作废
            ClearInputQueue();

            RefreshPlayableStates();

            // 先把还没播完的出牌伤害/翻面动画结算干净，再进入弃牌阶段
            int guard = 0;
            while (m_State.IsResolving && guard < 8)
            {
                guard++;
                CommitAndDispatchFlips();
                yield return PlayDamageQueue(m_State.FirstAliveEnemy(), HitOrigin.Play);
                yield return WaitForFlipAnimations();
            }

            // 第一段：跑「回合结束」触发（佯攻 / 损伤这类能力牌在这一步生效）
            m_State.BeginEndTurn();

            // 让手牌里的能力牌弹一下，并等它播完再弃牌 —— 否则牌先飞走了，看不到触发
            PlayPowerTriggerPulse();
            yield return new WaitForSeconds(0.28f);

            // 第二段：弃手牌 → 进敌人回合
            m_State.FinishEndTurn();
            ScatterHandToDiscard();
            UnityEngine.Debug.Log("[回合] 3 散牌动画启动");   // 没被事件接管的残留视图也一并飞走
            RefreshHud();

            yield return new WaitForSeconds(0.35f);

            BattleFxSettings fx = BattleFxSettings.Current;

            // 敌人出招：从左到右逐个播动作，全部播完再统一结算
            // （结算顺序同样是列表顺序，即地图上的从左到右）
            UnityEngine.Debug.Log("[回合] 4 敌人开始出招");
            foreach (EnemyCardView enemyView in m_EnemyCardViews)
            {
                if (enemyView == null || enemyView.Enemy.IsDead)
                {
                    continue;
                }

                EnemyIntentDefinition intent = enemyView.Enemy.CurrentIntent;
                if (intent == null)
                {
                    continue;
                }

                if (intent.Intent == EnemyIntentType.Attack)
                {
                    // 攻击：卡牌蓄力 + 撞击，每段命中立刻扣血并刷血条
                    yield return PlayEnemyAttack(enemyView, fx);
                }
                else
                {
                    yield return PlayEnemyIntent(enemyView, intent, fx);
                }
            }

            UnityEngine.Debug.Log("[回合] 5 敌人出招播完，结算非攻击部分");
            int hpBefore = m_State.PlayerHp;

            // 攻击伤害已经在表现里逐段结算，这里只补防御/强化/晕眩/回血等
            m_State.ResolveEnemyTurn(true);
            UnityEngine.Debug.Log("[回合] 6 敌人结算完成 hp=" + m_State.PlayerHp);

            RefreshEnemyCardViews();

            int hpLost = hpBefore - m_State.PlayerHp;
            if (hpLost > 0)
            {
                m_FormRect.DOShakePosition(0.22f, 9f, 10, 90f, false, true);
                PopDamage(txtStatus.rectTransform.position + new Vector3(0f, 10f, 0f),
                    "-" + hpLost, new Color(1f, 0.45f, 0.45f));
            }

            RefreshAllHpBars();
            yield return new WaitForSeconds(0.5f);

            if (m_State.IsBattleOver)
            {
                // 敌人逃跑也会让战斗在结算末尾结束，这时是**胜利**，不能当失败处理：
                // 胜利流程由 BattleEnded 事件里的 BeginVictoryFlowDelayed 负责，这里直接退出。
                if (!m_State.IsVictory)
                {
                    ShowResult(false);
                }

                yield break;
            }

            UnityEngine.Debug.Log("[回合] 7 开始新回合");
            m_State.StartPlayerTurn();
            UnityEngine.Debug.Log("[回合] 8 抽牌完成 手牌=" + m_State.Hand.Count);
            BuildHand();
            UnityEngine.Debug.Log("[回合] 9 手牌视图对齐完成（保留牌不重新发牌）");
            m_Busy = false;
            RefreshHud();
            RefreshEndTurnButton();
        }

        /// <summary>
        /// 刷新每张手牌的「当前可打出」光边：
        /// 玩家回合 + 不在结算中 + 能量足够，三个条件同时满足才亮。
        /// </summary>
        /// <summary>
        /// 可打出高亮：完全由 ViewModel 驱动（HandVm.Playable 在 Update 里算好），
        /// 视图不再自己读 BattleState 判断回合/能量/条件。
        /// </summary>
        private void RefreshPlayableStates()
        {
            foreach (CardView view in m_HandViews)
            {
                if (view == null || view.Card == null)
                {
                    continue;
                }

                bool playable = false;
                foreach (BattleViewModel.HandVm vm in m_Vm.Hand)
                {
                    if (ReferenceEquals(vm.Card, view.Card))
                    {
                        playable = vm.Playable;
                        break;
                    }
                }

                view.SetPlayable(playable && !m_Busy && !m_ChoiceMode);
            }
        }

        /// <summary>
        /// 把所有血条立刻刷到最新：玩家血条 + 每个敌人卡（含意图、护甲角标）。
        /// 伤害每次落地都调用，保证视觉和数值同步。
        /// </summary>
        private void RefreshAllHpBars()
        {
            MarkRenderDirty();

            for (int i = m_EnemyCardViews.Count - 1; i >= 0; i--)
            {
                EnemyCardView view = m_EnemyCardViews[i];
                if (view == null)
                {
                    m_EnemyCardViews.RemoveAt(i);
                    continue;
                }

                view.RefreshVisual();
            }
        }

        /// <summary>
        /// 只标脏：真正的写入在 <see cref=FlushRender/>（从 ViewModel 取快照）。
        /// 保留这个名字是为了让旧调用点语义不变。
        /// </summary>
        private void RefreshHud()
        {
            MarkRenderDirty();
        }

        /// <summary>
        /// 贪婪生效时把手牌费用显示成 0（免额度用掉后恢复原价）。
        /// 只在状态切换时刷一次，避免每帧重刷整手牌。
        /// </summary>
        /// <summary>
        /// 费用显示现在由 ViewModel（<see cref="BattleViewModel.HandVm.Cost"/>）驱动，
        /// 每次状态变化 FlushRender → ApplyHandViews 就会重画，不再需要单独的覆盖逻辑。
        /// </summary>
        private void RefreshHandCosts()
        {
            // 保留空实现：调用点在 ApplyHandViews 里，语义已并入 VM
        }

        private void RefreshInteractivity()
        {
            foreach (CardView view in m_HandViews)
            {
                if (view == null)
                {
                    continue;
                }

                if (m_ChoiceMode && m_State != null)
                {
                    // 选牌模式：能选的亮、不能选的暗；都不能「打出」。
                    // ChoiceMode 让「需要目标」的牌也能点一下就被选中（不走拖拽）。
                    view.ChoiceMode = true;
                    bool selectable = m_State.CanSelectForChoice(view.Card);
                    view.Interactable = selectable;
                    view.SetChoiceDimmed(!selectable);
                    continue;
                }

                view.ChoiceMode = false;
                view.SetChoiceDimmed(false);

                bool playable = false;
                foreach (BattleViewModel.HandVm vm in m_Vm.Hand)
                {
                    if (ReferenceEquals(vm.Card, view.Card))
                    {
                        playable = vm.Playable;
                        break;
                    }
                }

                // 平时只有「现在就能打」的牌可点；动画期间（m_Busy）任意手牌都接受排队，
                // 合法性推迟到执行时用 CanPlay 判定（见 Docs/45-输入排队调研.md）。
                // 结束回合已经排队后不再收新出牌。
                view.Interactable = playable || (m_Busy && AcceptsNewPlay);
            }
        }

        private void ShowResult(bool victory, string overrideText = null)
        {
            // 调试台 kill 可能在教程播放中触发，先收掉遮罩，避免盖住结算文字
            HideTutorialImmediate();

            // 战斗结束：队列里剩下的排队操作全部作废
            ClearInputQueue();

            txtResult.text = !string.IsNullOrEmpty(overrideText)
                ? overrideText
                : (victory ? "胜利" : "失败");
            txtResult.color = victory ? new Color(0.60f, 1f, 0.70f) : new Color(1f, 0.45f, 0.45f);
            btnEndTurn.interactable = false;

            // 让玩家看清结果，再通知流程往下走
            int remainingHp = m_State != null ? m_State.PlayerHp : 0;
            DG.Tweening.DOVirtual.DelayedCall(1.1f, () =>
            {
                TurnCard.Game.EventBus.Publish(
                    new TurnCard.Game.Run.BattleFinishedEvent
                    {
                        Victory = victory,
                        RemainingHp = remainingHp,
                    });
            });
        }

        /// <summary>消耗堆按钮来自 BattleFormWindow.prefab（UIBind 绑定的 btnExhaustPile），不再运行时生成。</summary>
        private void HookExhaustPileButton()
        {
            if (btnExhaustPile == null)
            {
                return;
            }

            btnExhaustPile.onClick.RemoveAllListeners();
            btnExhaustPile.onClick.AddListener(OpenExhaustPile);
        }

        private void OpenExhaustPile()
        {
            if (m_State == null)
            {
                return;
            }

            OpenPileList("消耗堆", m_State.ExhaustPile);
        }

        private void OpenDrawPile()
        {
            if (m_State == null)
            {
                return;
            }

            OpenPileList("抽牌堆", m_State.DrawPile);
        }

        private void OpenDiscardPile()
        {
            if (m_State == null)
            {
                return;
            }

            OpenPileList("弃牌堆", m_State.DiscardPile);
        }

        /// <summary>
        /// 打开玩家的牌组：优先用 Run 里的牌组（这一局真正拥有的牌），
        /// 调试战斗没有 Run 时退回本场的抽牌堆 / 手牌 / 弃牌堆 / 消耗堆。
        /// </summary>
        private void OpenDeck()
        {
            RunState run = RunState.Current;
            if (run != null && m_Content != null && run.Deck.Count > 0)
            {
                OpenDefinitionList("牌组", run.ResolveDeck(m_Content));
                return;
            }

            if (m_State == null)
            {
                return;
            }

            var all = new List<CardInstance>();
            all.AddRange(m_State.DrawPile);
            all.AddRange(m_State.Hand);
            all.AddRange(m_State.DiscardPile);
            all.AddRange(m_State.ExhaustPile);

            OpenPileList("牌组", all);
        }

        /// <summary>用通用的卡牌列表界面展示牌堆（遮罩 + 滚动网格）。</summary>
        private void OpenPileList(string title, IReadOnlyList<CardInstance> pile)
        {
            ClosePileList();

            // 传真实实例：牌堆里必须能看到牌的正反面与标记。
            // 之前这里降级成 CardDefinition，界面再重建实例，于是全是"重置态"。
            var cards = new List<CardInstance>(pile);

            CardListViewScreen screen = OpenListScreen(title, cards.Count);
            if (screen == null)
            {
                return;
            }

            screen.ShowCards(cards, null);
        }

        /// <summary>
        /// 按卡牌定义展示（牌组这类没有运行时实例的清单）。
        /// 面板和牌堆共用同一个预制体，只是喂进去的是定义。
        /// </summary>
        private void OpenDefinitionList(string title, IList<CardDefinition> cards)
        {
            ClosePileList();

            CardListViewScreen screen = OpenListScreen(title, cards != null ? cards.Count : 0);
            if (screen == null)
            {
                return;
            }

            screen.ShowCards(cards, null);
        }

        /// <summary>打开卡牌列表窗口并挂好关闭回调。</summary>
        private CardListViewScreen OpenListScreen(string title, int count)
        {
            CardListViewScreen screen = UIHost.Shared.Open<CardListViewScreen>(
                CardListViewScreen.ResourcePath);
            if (screen == null)
            {
                return null;
            }

            m_ListView = screen;
            screen.SetHeader(title, $"共 {count} 张");
            screen.OnCloseRequested = ClosePileList;
            return screen;
        }

        private void ClosePileList()
        {
            if (m_ListView == null)
            {
                return;
            }

            UIForm form = m_ListView.GetComponent<UIForm>();
            if (form != null)
            {
                UIHost.Shared.Close(form);
            }

            m_ListView = null;
        }

        private void ShowArrow(Vector2 fromScreen, Vector2 toScreen)
        {
            Camera uiCamera = UiSpace.ScreenCamera(m_ArrowLayer);

            RectTransformUtility.ScreenPointToLocalPointInRectangle(m_ArrowLayer, fromScreen, uiCamera,
                out Vector2 from);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(m_ArrowLayer, toScreen, uiCamera,
                out Vector2 to);

            m_Arrow.SetPoints(from, to);
            m_Arrow.gameObject.SetActive(true);
        }

        private void HideArrow()
        {
            if (m_Arrow != null)
            {
                m_Arrow.gameObject.SetActive(false);
            }
        }

        /// <summary>把世界坐标换算到手牌容器的本地坐标。</summary>
        private Vector2 HandLocalOf(Vector3 worldPosition)
        {
            if (m_HandRoot == null)
            {
                return worldPosition;
            }

            // 同样避开 ScreenPointToLocalPointInRectangle 的摄像机依赖：
            // 直接变换到父空间，再折算成子物体 anchoredPosition（锚点取中心）。
            Vector3 localPos = m_HandRoot.InverseTransformPoint(worldPosition);

            Vector2 anchorPoint = new Vector2(
                (0.5f - m_HandRoot.pivot.x) * m_HandRoot.rect.width,
                (0.5f - m_HandRoot.pivot.y) * m_HandRoot.rect.height);

            return new Vector2(localPos.x, localPos.y) - anchorPoint;
        }

        /// <summary>
        /// 把世界坐标换算成某张牌自身的 anchoredPosition 目标。
        ///
        /// 不用 RectTransformUtility.ScreenPointToLocalPointInRectangle —— 它在摄像机
        /// 不匹配时会返回 false 并把 out 参数留成 (0,0)，目标就退化成「卡牌自己」。
        /// 这里直接做父空间的坐标变换，不依赖摄像机，也天然包含缩放。
        /// </summary>
        private Vector2 LocalTargetForView(CardView view, Vector3 worldPosition)
        {
            if (view == null || view.Rect == null || view.Rect.parent == null)
            {
                return HandLocalOf(worldPosition);
            }

            var parent = view.Rect.parent as RectTransform;
            if (parent == null)
            {
                return HandLocalOf(worldPosition);
            }

            // 世界坐标 → 父节点本地坐标
            Vector3 localPos = parent.InverseTransformPoint(worldPosition);

            // 本地坐标 → anchoredPosition：
            // anchoredPosition = localPosition - 锚点相对父级 pivot 的偏移
            Vector2 anchorCenter = (view.Rect.anchorMin + view.Rect.anchorMax) * 0.5f;
            Vector2 anchorPoint = new Vector2(
                (anchorCenter.x - parent.pivot.x) * parent.rect.width,
                (anchorCenter.y - parent.pivot.y) * parent.rect.height);

            return new Vector2(localPos.x, localPos.y) - anchorPoint;
        }

        /// <summary>抽牌堆在手牌容器里的位置（发牌动画的起点）。</summary>
        private Vector2 HandLocalOfDrawPile()
        {
            return btnDrawPile != null ? HandLocalOf(btnDrawPile.transform.position)
                : new Vector2(-820f, -130f);
        }


        /// <summary>找到某个敌人对应的视图。</summary>
        private EnemyCardView ViewFor(EnemyInstance enemy)
        {
            if (enemy == null)
            {
                return null;
            }

            foreach (EnemyCardView view in m_EnemyCardViews)
            {
                if (view != null && ReferenceEquals(view.Enemy, enemy))
                {
                    return view;
                }
            }

            return null;
        }

        /// <summary>屏幕坐标下命中的敌人视图（用于拖拽选目标）。</summary>
        private EnemyCardView ViewUnder(Vector2 screenPosition)
        {
            // 目标判定的相机必须跟画布模式一致：Overlay 传 null，相机模式传 worldCamera。
            // 传错的话整个判定区域会偏移，表现为「明明指着敌人却选不中」。
            Camera uiCamera = UiSpace.ScreenCamera(m_FormRect);

            foreach (EnemyCardView view in m_EnemyCardViews)
            {
                if (view == null || view.Enemy.IsDead)
                {
                    continue;
                }

                if (RectTransformUtility.RectangleContainsScreenPoint(view.Rect, screenPosition, uiCamera))
                {
                    return view;
                }
            }

            return null;
        }

        /// <summary>
        /// 敌人死亡：从视图中摘除 → 播死亡动画 → 销毁 → 重排剩余敌人。
        /// 逻辑层的 <c>m_State.Enemies</c> 不动（结算与选目标都靠 IsDead 过滤）。
        /// </summary>
        private void OnEnemyDied(TurnCard.Game.Battle.EnemyInstance enemy)
        {
            EnemyCardView view = ViewFor(enemy);
            if (view == null)
            {
                return;
            }

            // 先摘掉，避免动画期间被选中/被刷新
            m_EnemyCardViews.Remove(view);

            m_DeathFxPlaying++;

            EnemyDeathFx.Play(view, () =>
            {
                m_DeathFxPlaying = Mathf.Max(0, m_DeathFxPlaying - 1);

                if (view != null)
                {
                    Destroy(view.gameObject);
                }

                LayoutEnemyRow();
            });
        }

        /// <summary>
        /// 敌人逃跑：不播斩杀，改成「向左淡出 + 缩小」的渐隐表现。
        /// 仍然占着 <see cref="m_DeathFxPlaying"/>，所以胜利流程会等它播完。
        /// </summary>
        private void OnEnemyFled(TurnCard.Game.Battle.EnemyInstance enemy)
        {
            EnemyCardView view = ViewFor(enemy);
            if (view == null)
            {
                return;
            }

            m_EnemyCardViews.Remove(view);
            m_DeathFxPlaying++;
            StartCoroutine(FleeFadeRoutine(view));
        }

        private System.Collections.IEnumerator FleeFadeRoutine(EnemyCardView view)
        {
            const float duration = 0.5f;
            const float drift = 60f;
            const float shrink = 0.15f;

            CanvasGroup group = view.GetComponent<CanvasGroup>();
            if (group == null)
            {
                group = view.gameObject.AddComponent<CanvasGroup>();
            }

            RectTransform rect = view.Rect;
            Vector2 from = rect.anchoredPosition;
            float elapsed = 0f;

            while (elapsed < duration && view != null)
            {
                elapsed += Time.deltaTime;
                float k = Mathf.Clamp01(elapsed / duration);
                group.alpha = 1f - k;
                rect.anchoredPosition = from + new Vector2(-drift * k, 0f);
                rect.localScale = Vector3.one * (1f - shrink * k);
                yield return null;
            }

            m_DeathFxPlaying = Mathf.Max(0, m_DeathFxPlaying - 1);

            if (view != null)
            {
                Destroy(view.gameObject);
            }

            LayoutEnemyRow();
        }

        /// <summary>把存活的敌人重新横向居中；带 0.2s 过渡，避免瞬移。</summary>
        private void LayoutEnemyRow()
        {
            for (int i = m_EnemyCardViews.Count - 1; i >= 0; i--)
            {
                if (m_EnemyCardViews[i] == null)
                {
                    m_EnemyCardViews.RemoveAt(i);
                }
            }

            int count = m_EnemyCardViews.Count;
            if (count == 0)
            {
                return;
            }

            float cardW = EnemyCardWidth;
            float width = count * cardW + Mathf.Max(0, count - 1) * EnemySpacing;
            float left = -width * 0.5f + cardW * 0.5f;

            for (int i = 0; i < count; i++)
            {
                EnemyCardView view = m_EnemyCardViews[i];
                RectTransform rect = view.Rect;
                float y = rect.anchoredPosition.y;
                rect.DOKill();
                rect.DOAnchorPos(new Vector2(left + i * (cardW + EnemySpacing), y), 0.2f)
                    .SetEase(Ease.OutQuad);
            }
        }

        /// <summary>刷新所有敌人的显示。</summary>
        private void RefreshEnemyCardViews()
        {
            foreach (EnemyCardView view in m_EnemyCardViews)
            {
                if (view != null)
                {
                    view.RefreshVisual();
                }
            }
        }

        /// <summary>命中反馈：敌人抖动 + 伤害飘字。</summary>
        private void PlayHitFeedback(int damage)
        {
            TurnCard.Game.Audio.Sfx.Hit();

            EnemyCardView view = m_LastHitEnemy != null ? ViewFor(m_LastHitEnemy) : null;
            RectTransform enemyRect = view != null ? view.Rect : m_FormRect;
            if (enemyRect == null)
            {
                return;
            }

            enemyRect.DOKill();
            enemyRect.DOShakePosition(0.28f, 14f, 12, 90f, false, true);

            // 0 伤害 = 被「吸收」吃掉了：弹「吸收」而不是「-0」
            if (damage <= 0)
            {
                PopDamage(enemyRect.position + new Vector3(0f, 40f, 0f), "吸收",
                    new Color(0.62f, 0.86f, 1f));
                return;
            }

            PopDamage(enemyRect.position + new Vector3(0f, 40f, 0f), "-" + damage,
                new Color(1f, 0.55f, 0.45f));
        }

        /// <summary>
        /// 敌人回血：在它自己头上弹「+N」。
        /// 位置与伤害同一条（卡牌上方 40px），但不抖动 —— 抖动会让人以为挨打了。
        /// </summary>
        private void PlayEnemyHealFeedback(EnemyInstance enemy, int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            EnemyCardView view = ViewFor(enemy);
            RectTransform enemyRect = view != null ? view.Rect : null;
            if (enemyRect == null)
            {
                return;
            }

            PopDamage(enemyRect.position + new Vector3(0f, 40f, 0f), "+" + amount,
                new Color(0.55f, 1f, 0.62f));

            // 血条立刻跟上，不等回合末的统一刷新
            RefreshAllHpBars();
        }

        /// <summary>
        /// 敌人**失去生命**（不是伤害）：头顶弹一个偏紫的「-N」，不抖、不闪、不播弹道。
        /// 和真实受击（<see cref="PlayHitFeedback"/>）用颜色区分，玩家能一眼看出「这不是挨打」。
        /// </summary>
        private void PlayEnemyHpLostFeedback(EnemyInstance enemy, int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            EnemyCardView view = ViewFor(enemy);
            RectTransform enemyRect = view != null ? view.Rect : null;
            if (enemyRect == null)
            {
                return;
            }

            PopDamage(enemyRect.position + new Vector3(0f, 40f, 0f), "-" + amount, HpLostColor);
            RefreshAllHpBars();
        }

        /// <summary>玩家失去生命：血条上方弹「-N」，不抖屏（抖屏只留给真实挨打）。</summary>
        private void PlayPlayerHpLostFeedback(int amount)
        {
            if (amount <= 0 || txtStatus == null)
            {
                return;
            }

            Vector3 at = txtStatus.rectTransform.position + new Vector3(0f, 10f, 0f);
            PopDamage(at, "-" + amount, HpLostColor);
        }

        /// <summary>失去生命的跳字颜色（偏紫），和伤害的红橙色区分。</summary>
        private static readonly Color HpLostColor = new Color(0.82f, 0.62f, 1f);

        /// <summary>在界面某处弹出一段上浮淡出的文字。</summary>
        private void PopDamage(Vector3 worldPosition, string text, Color color)
        {
            TextMeshProUGUI label = UiFactory.CreateLabel(m_FormRect, "Popup", text, 46, color,
                new Vector2(240f, 64f), new Vector2(0.5f, 0.5f), Vector2.zero);
            label.raycastTarget = false;

            RectTransform rt = label.rectTransform;
            Camera uiCamera = UiSpace.ScreenCamera(m_FormRect);
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(uiCamera, worldPosition);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(m_FormRect, screen, uiCamera,
                out Vector2 local);
            rt.anchoredPosition = local;

            rt.DOAnchorPos(local + new Vector2(0f, 90f), 0.8f).SetEase(Ease.OutCubic);
            label.DOFade(0f, 0.8f).SetDelay(0.2f)
                .OnComplete(() => Destroy(label.gameObject));
        }

        private void ShowHint(string message)
        {            txtHint.text = message;
            CancelInvoke(nameof(ClearHint));
            Invoke(nameof(ClearHint), 1.6f);
        }

        private void ClearHint()
        {
            txtHint.text = string.Empty;
        }

        private static string DescribeFailure(PlayResult result)
        {
            switch (result)
            {
                case PlayResult.NotEnoughEnergy:
                    return "能量不足";
                case PlayResult.NeedsTarget:
                    return "这张牌需要拖到敌人身上使用";
                case PlayResult.NotPlayerTurn:
                    return "现在不是你的回合";
                case PlayResult.BattleOver:
                    return "战斗已经结束";
                case PlayResult.Busy:
                    return "结算中，稍候";
                default:
                    return "无法使用这张牌";
            }
        }
    }
}
