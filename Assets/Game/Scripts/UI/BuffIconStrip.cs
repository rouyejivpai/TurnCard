using System.Collections.Generic;
using TurnCard.Game.Battle;
using TurnCard.Game.Data;
using UnityEngine;
using UnityEngine.UI;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 一排 buff 图标：图标 + 层数。
    ///
    /// 玩家 HUD 和敌人卡片共用同一个组件，订阅 <see cref="BuffContainer.Changed"/>
    /// 自动刷新，不需要谁去手动同步。
    /// </summary>
    public sealed class BuffIconStrip : MonoBehaviour
    {
        private const float IconSize = 30f;
        private const float Spacing = 4f;

        private RectTransform m_Root;
        private BuffContainer m_Container;
        private readonly List<GameObject> m_Icons = new List<GameObject>();
        private readonly Dictionary<string, Sprite> m_SpriteCache = new Dictionary<string, Sprite>();

        public static BuffIconStrip Attach(RectTransform parent, BuffContainer container,
            Vector2 anchor, Vector2 pivot, Vector2 position)
        {
            var go = new GameObject("BuffStrip", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(200f, IconSize);

            var strip = go.AddComponent<BuffIconStrip>();
            strip.Bind(rect, container);
            return strip;
        }

        private void Bind(RectTransform root, BuffContainer container)
        {
            m_Root = root;

            if (m_Container != null)
            {
                m_Container.Changed -= OnChanged;
            }

            m_Container = container;
            if (m_Container != null)
            {
                m_Container.Changed += OnChanged;
            }

            Rebuild();
        }

        private void OnDestroy()
        {
            if (m_Container != null)
            {
                m_Container.Changed -= OnChanged;
            }
        }

        private void OnChanged(BuffContainer container)
        {
            Rebuild();
        }

        /// <summary>
        /// 由 ViewModel 驱动：拿一份 buff 快照重画图标条。
        /// 这样视图不再订阅 BuffContainer，数据流统一成 state → VM → 视图。
        /// </summary>
        public void Apply(IReadOnlyList<BattleViewModel.BuffVm> buffs,
            string abilityName = null, string abilityDescription = null, Sprite abilityIcon = null)
        {
            foreach (GameObject icon in m_Icons)
            {
                if (icon != null)
                {
                    Destroy(icon);
                }
            }

            m_Icons.Clear();

            if (m_Root == null)
            {
                return;
            }

            int index = 0;
            if (!string.IsNullOrWhiteSpace(abilityDescription))
            {
                CreateAbilityIcon(abilityName, abilityDescription, abilityIcon, index);
                index++;
            }

            if (buffs == null)
            {
                FitAndBlockRaycasts();
                return;
            }

            for (int i = 0; i < buffs.Count; i++)
            {
                BattleViewModel.BuffVm vm = buffs[i];
                if (vm.Definition == null || vm.Stacks <= 0 || vm.Definition.IsAbility)
                {
                    continue;
                }

                CreateIcon(vm.Definition, vm.Stacks, index);
                index++;
            }

            FitAndBlockRaycasts();
        }

        /// <summary>
        /// 把图标条收窄到实际图标宽度，并铺一层透明命中层。
        /// 否则鼠标落在图标之间的空白处会「穿透」到敌人卡上，
        /// 触发整张卡的悬停提示（那会把所有 buff 的说明一起弹出来）。
        /// </summary>
        private void FitAndBlockRaycasts()
        {
            if (m_Root == null)
            {
                return;
            }

            float width = Mathf.Max(IconSize, m_Icons.Count * (IconSize + Spacing) - Spacing);
            m_Root.sizeDelta = new Vector2(width, IconSize);

            if (!m_Root.TryGetComponent(out Image blocker))
            {
                blocker = m_Root.gameObject.AddComponent<Image>();
                blocker.color = new Color(0f, 0f, 0f, 0f);
            }

            blocker.raycastTarget = true;
        }

        private void CreateAbilityIcon(string abilityName, string abilityDescription,
            Sprite abilityIcon, int index)
        {
            BuffIconView prefab = Prefab;
            if (prefab == null)
            {
                Debug.LogError("[buff] 找不到预制体 Resources/UI/Battle/BuffIcon，能力图标无法显示");
                return;
            }

            BuffIconView view = Instantiate(prefab, m_Root, false);
            view.name = "Ability";

            RectTransform rect = view.Rect;
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(IconSize, IconSize);
            rect.anchoredPosition = new Vector2(index * (IconSize + Spacing), 0f);
            rect.gameObject.SetActive(true);

            view.BindAbility(abilityIcon, new Color(0.95f, 0.78f, 0.45f, 0.95f));
            AbilityIconHover.Attach(view.gameObject, rect, abilityName, abilityDescription);
            m_Icons.Add(view.gameObject);
        }

        private void Rebuild()
        {
            foreach (GameObject icon in m_Icons)
            {
                if (icon != null)
                {
                    Destroy(icon);
                }
            }

            m_Icons.Clear();

            if (m_Container == null || m_Root == null)
            {
                return;
            }

            int index = 0;
            foreach (BuffInstance buff in m_Container.Buffs)
            {
                if (buff == null || buff.Definition == null || buff.Stacks <= 0)
                {
                    continue;
                }

                // 纯结算用的 buff / 卡面能力不占普通图标位；能力由首图标单独显示
                if (buff.Definition.Hidden || buff.Definition.IsAbility)
                {
                    continue;
                }

                CreateIcon(buff, index);
                index++;
            }

            FitAndBlockRaycasts();
        }

        private void CreateIcon(BuffInstance buff, int index)
        {
            CreateIcon(buff.Definition, buff.Stacks, index);
        }

        private void CreateIcon(BuffDefinition definition, int stacks, int index)
        {
            BuffIconView prefab = Prefab;
            if (prefab == null)
            {
                Debug.LogError("[buff] 找不到预制体 Resources/UI/Battle/BuffIcon，buff 图标无法显示");
                return;
            }

            // 图标节点结构一律来自预制体，这里只摆位置、填数据
            BuffIconView view = Instantiate(prefab, m_Root, false);
            view.name = "Buff_" + definition.Name;

            RectTransform rect = view.Rect;
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(IconSize, IconSize);
            rect.anchoredPosition = new Vector2(index * (IconSize + Spacing), 0f);
            rect.gameObject.SetActive(true);

            view.Bind(LoadIcon(definition.Icon), stacks, ColorFor(definition.Name));

            // 悬浮弹说明，复用关键词提示面板（容器可能为空：VM 驱动时只按 id 取定义）
            BuffIconHover.Attach(view.gameObject, rect, m_Container, definition.Id);

            m_Icons.Add(view.gameObject);
        }

        private static BuffIconView s_Prefab;

        private static BuffIconView Prefab
        {
            get
            {
                if (s_Prefab == null)
                {
                    s_Prefab = Resources.Load<BuffIconView>("UI/Battle/BuffIcon");
                }

                return s_Prefab;
            }
        }

        private static Color ColorFor(string buffName)
        {
            switch (buffName)
            {
                case "Vulnerable":
                    return new Color(0.85f, 0.45f, 0.45f, 0.9f);
                case "Strength":
                    return new Color(0.95f, 0.75f, 0.35f, 0.9f);
                case "Weak":
                    return new Color(0.55f, 0.55f, 0.75f, 0.9f);
                default:
                    return new Color(0.6f, 0.7f, 0.6f, 0.9f);
            }
        }

        private Sprite LoadIcon(string iconName)
        {
            if (string.IsNullOrEmpty(iconName))
            {
                return null;
            }

            if (m_SpriteCache.TryGetValue(iconName, out Sprite cached))
            {
                return cached;
            }

            var tex = Resources.Load<Texture2D>("Art/UI/buffs/" + iconName);
            Sprite sprite = null;
            if (tex != null)
            {
                sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f), 100f);
            }

            m_SpriteCache[iconName] = sprite;
            return sprite;
        }
    }
}
