using System;
using System.Collections.Generic;
using DG.Tweening;
using TurnCard.Game.Data;
using UnityEngine;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 舞台区：同一块区域按流程阶段换内容。
    ///
    /// <code>
    /// 战斗   → 敌人卡（EnemyArea，仍由 BattleForm 管理）
    /// 奖励房 → 宝箱（关闭 → 点击 → 打开）
    /// 路线   → 若干「下一幕」选项
    /// </code>
    ///
    /// 宝箱与选项都用预制体实例化，不在这里拼布局。
    /// </summary>
    public sealed class BattleStageView : MonoBehaviour
    {
        [Header("阶段容器（预制体里已经摆好，与 EnemyArea 同区域）")]
        [SerializeField] private RectTransform m_ChestRoot;
        [SerializeField] private RectTransform m_RouteRoot;

        [Tooltip("宝箱：预制体里已经摆好就直接用，没摆才按 Resources 实例化")]
        [SerializeField] private ChestView m_Chest;

        private readonly List<RouteOptionView> m_Routes = new List<RouteOptionView>();

        /// <summary>商店 / 火堆摆在舞台上的道具（商人 / 营火）。</summary>
        private StagePropView m_Prop;

        /// <summary>运行时搭舞台区时用：注入两个容器（预制体里则是序列化好的）。</summary>
        public void Initialize(RectTransform chestRoot, RectTransform routeRoot)
        {
            m_ChestRoot = chestRoot;
            m_RouteRoot = routeRoot;
        }

        /// <summary>回到战斗：收起宝箱、道具和路线选项。</summary>
        public void ShowBattle()
        {
            HideChest();
            ClearProp();
            ClearRoutes();

            if (m_ChestRoot != null)
            {
                m_ChestRoot.gameObject.SetActive(false);
            }

            if (m_RouteRoot != null)
            {
                m_RouteRoot.gameObject.SetActive(false);
            }
        }

        /// <summary>舞台区在预制体里可能是隐藏的，显示内容前先把自己打开。</summary>
        private void EnsureVisible()
        {
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }
        }

        /// <summary>
        /// 显示宝箱（关闭态），等玩家点击。
        /// 点击后切到打开态并回调，延迟由调用方控制（见 FlowSettings.ChestOpenDelay）。
        /// </summary>
        public void ShowChest(Action onOpened)
        {
            EnsureVisible();
            ClearProp();
            ClearRoutes();

            if (m_RouteRoot != null)
            {
                m_RouteRoot.gameObject.SetActive(false);
            }

            if (m_ChestRoot == null)
            {
                Debug.LogError("[舞台] 预制体缺少 goChest 容器");
                return;
            }

            m_ChestRoot.gameObject.SetActive(true);

            if (m_Chest == null)
            {
                // 优先用预制体里已经摆好的那张宝箱
                m_Chest = m_ChestRoot.GetComponentInChildren<ChestView>(true);
            }

            if (m_Chest == null)
            {
                m_Chest = CreatePrefab<ChestView>(ChestView.PrefabResourcePath, m_ChestRoot);
            }

            if (m_Chest == null)
            {
                return;
            }

            m_Chest.gameObject.SetActive(true);
            m_Chest.Bind(onOpened);
            m_Chest.PlayAppear(FlowSettings.Current.ChestAppear);
        }

        public void HideChest()
        {
            if (m_Chest != null)
            {
                m_Chest.gameObject.SetActive(false);
            }
        }

        // ------------------------------------------------------------ 服务道具

        /// <summary>
        /// 在舞台区摆一个可点的道具（商店的商人 / 火堆的营火）。
        ///
        /// 尺寸、落点、阴影都来自预制体本身（<c>Resources/UI/Stage/StageMerchant</c> 等），
        /// 这里只负责实例化到 StageArea 下、挂标题、绑点击。
        /// StageArea 是一块 900×322 的舞台内容区，底边就是木地板线。
        ///
        /// 返回 false 表示预制体没生成（缺资源），调用方应退回剧本卡，别把流程卡死。
        /// </summary>
        public bool ShowProp(string prefabPath, string caption, Action onPick)
        {
            EnsureVisible();
            HideChest();
            ClearRoutes();

            var prefab = Resources.Load<StagePropView>(prefabPath);
            if (prefab == null)
            {
                Debug.LogError("[舞台] 道具预制体缺失：" + prefabPath +
                               "（跑一下 Tools/TurnCard/生成服务道具预制体）");
                return false;
            }

            if (m_ChestRoot != null)
            {
                m_ChestRoot.gameObject.SetActive(false);
            }

            if (m_RouteRoot != null)
            {
                m_RouteRoot.gameObject.SetActive(false);
            }

            // 和 goRoutes / goChest 同级：都挂在 StageArea 下，坐标系一致
            Transform parent = m_RouteRoot != null ? m_RouteRoot.parent : transform;

            ClearProp();
            m_Prop = Instantiate(prefab, parent, false);
            m_Prop.gameObject.SetActive(true);
            m_Prop.Bind(caption, onPick);

            // 不做「落下淡入」：这段是幕布关着的时候摆的，
            // 由开幕动画负责揭示，立绘应该在开幕前就稳稳站在台上。
            return true;
        }

        public void ClearProp()
        {
            if (m_Prop != null)
            {
                Destroy(m_Prop.gameObject);
                m_Prop = null;
            }
        }

        /// <summary>显示路线节点；onPick 收到的是选项下标。</summary>
        public void ShowRoutes(IReadOnlyList<TurnCard.Game.Run.MapNode> nodes, Action<int> onPick)
        {
            EnsureVisible();
            HideChest();
            ClearProp();

            if (m_RouteRoot == null)
            {
                Debug.LogError("[舞台] 预制体缺少 goRoutes 容器");
                return;
            }

            m_RouteRoot.gameObject.SetActive(true);
            ClearRoutes();

            if (nodes == null || nodes.Count == 0)
            {
                return;
            }

            int count = nodes.Count;
            for (int i = 0; i < count; i++)
            {
                RouteOptionView option = CreatePrefab<RouteOptionView>(
                    RouteOptionView.PrefabResourcePath, m_RouteRoot);
                if (option == null)
                {
                    return;
                }

                TurnCard.Game.Run.MapNode node = nodes[i];
                option.gameObject.SetActive(true);
                option.Bind(i, node.Label, node.Type, FrontArtFor(node), AccentFor(node.Type), onPick);

                var rect = (RectTransform)option.transform;
                // 剧本页 280 宽、3 张刚好落在 900 宽的舞台区里。
                // y 抬高 50：舞台前景的底框会盖住卡片页脚，抬高后整页落在画框开口内。
                rect.anchoredPosition = new Vector2(
                    (i - (count - 1) * 0.5f) * 300f, 50f);

                m_Routes.Add(option);

                // 依次淡入，避免几个按钮同时蹦出来
                var group = option.GetComponent<CanvasGroup>();
                if (group == null)
                {
                    group = option.gameObject.AddComponent<CanvasGroup>();
                }

                group.alpha = 0f;
                group.DOFade(1f, 0.18f).SetDelay(i * 0.06f);
            }
        }

        /// <summary>
        /// 普通 / 精英节点：取预抽遭遇里第一个怪的正面原画。
        /// 卡片上的剪影由 UISilhouette 材质把这张原画压成墨色剪影；
        /// 取不到（旧路线 / 原画缺失）时返回 null，由 RouteOptionView 退回固定剪影。
        /// </summary>
        private static Sprite FrontArtFor(TurnCard.Game.Run.MapNode node)
        {
            if (node == null || !node.HasEncounter ||
                (node.Type != TurnCard.Game.Run.MapNodeType.Battle &&
                 node.Type != TurnCard.Game.Run.MapNodeType.Elite))
            {
                return null;
            }

            var content = Resources.Load<BattleContent>("BattleContent");
            if (content == null)
            {
                return null;
            }

            int firstEnemyId = node.EnemyIds[0];
            foreach (EnemyDefinition enemy in content.Enemies)
            {
                if (enemy != null && enemy.Id == firstEnemyId)
                {
                    return enemy.Front.Art;
                }
            }

            return null;
        }

        /// <summary>不同节点类型给个颜色区分：只染蜡封与标题下划线，主标题保持米白。</summary>
        private static Color AccentFor(TurnCard.Game.Run.MapNodeType type)
        {
            switch (type)
            {
                case TurnCard.Game.Run.MapNodeType.Elite:
                    return new Color(1f, 0.72f, 0.45f);
                case TurnCard.Game.Run.MapNodeType.Rest:
                    return new Color(0.72f, 1f, 0.78f);
                case TurnCard.Game.Run.MapNodeType.Shop:
                    return new Color(1f, 0.92f, 0.55f);
                case TurnCard.Game.Run.MapNodeType.Boss:
                    return new Color(1f, 0.55f, 0.55f);
                default:
                    return new Color(0.85f, 0.9f, 1f);
            }
        }

        public void ClearRoutes()
        {
            foreach (RouteOptionView option in m_Routes)
            {
                if (option != null)
                {
                    Destroy(option.gameObject);
                }
            }

            m_Routes.Clear();
        }

        private static T CreatePrefab<T>(string resourcePath, Transform parent) where T : Component
        {
            var prefab = Resources.Load<T>(resourcePath);
            if (prefab == null)
            {
                Debug.LogError("[舞台] 预制体缺失：" + resourcePath);
                return null;
            }

            return Instantiate(prefab, parent, false);
        }
    }
}
