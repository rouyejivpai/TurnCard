using System.Collections.Generic;
using TurnCard.Game.Battle;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 鼠标悬停在敌人卡上时，用它当前形态携带的能力（形态 buff）弹出说明，
    /// 并在旁边弹出「翻面后」的卡面预览。
    ///
    /// 点击卡面可以把这个预览**固定住**，再点一次（或敌人死亡）关闭。
    /// </summary>
    public sealed class EnemyAbilityHover : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        private static EnemyInspectPanel s_Inspect;

        /// <summary>当前被点击固定的敌人（同一时间只有一个）。</summary>
        private static EnemyInstance s_Pinned;

        private RectTransform m_Anchor;
        private EnemyInstance m_Enemy;

        public static void Attach(GameObject target, RectTransform anchor, EnemyInstance enemy)
        {
            if (target == null || anchor == null || enemy == null)
            {
                return;
            }

            var hover = target.GetComponent<EnemyAbilityHover>();
            if (hover == null)
            {
                hover = target.AddComponent<EnemyAbilityHover>();
            }

            // 换绑（同一个 view 复用时要先退订旧敌人）
            if (hover.m_Enemy != null && !ReferenceEquals(hover.m_Enemy, enemy))
            {
                hover.m_Enemy.HpChanged -= hover.OnEnemyHpChanged;
            }

            hover.m_Anchor = anchor;
            hover.m_Enemy = enemy;
            enemy.HpChanged -= hover.OnEnemyHpChanged;
            enemy.HpChanged += hover.OnEnemyHpChanged;

            // 整张卡必须能吃到射线，否则悬停不触发
            Graphic graphic = target.GetComponent<Graphic>();
            if (graphic != null)
            {
                graphic.raycastTarget = true;
            }
        }

        /// <summary>敌人死亡时由卡面调用：清掉固定状态并收起预览。</summary>
        public static void NotifyEnemyDied(EnemyInstance enemy)
        {
            if (enemy == null || !ReferenceEquals(s_Pinned, enemy))
            {
                return;
            }

            s_Pinned = null;
            if (s_Inspect != null)
            {
                s_Inspect.Hide();
            }
        }

        private void OnDestroy()
        {
            if (m_Enemy != null)
            {
                m_Enemy.HpChanged -= OnEnemyHpChanged;
            }

            if (ReferenceEquals(s_Pinned, m_Enemy))
            {
                s_Pinned = null;
            }
        }

        /// <summary>敌人死亡：收起预览并把固定状态清掉。</summary>
        private void OnEnemyHpChanged(EnemyInstance enemy)
        {
            if (enemy == null || !enemy.IsDead)
            {
                return;
            }

            if (ReferenceEquals(s_Pinned, enemy))
            {
                s_Pinned = null;
                HideAll();
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            // 别的卡被固定时，悬停其它卡不抢显示
            if (s_Pinned != null && !ReferenceEquals(s_Pinned, m_Enemy))
            {
                return;
            }

            Show();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            // 固定状态下移出鼠标不关闭
            if (ReferenceEquals(s_Pinned, m_Enemy))
            {
                return;
            }

            HideAll();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (m_Enemy == null)
            {
                return;
            }

            // 再点一次 → 取消固定并关闭
            if (ReferenceEquals(s_Pinned, m_Enemy))
            {
                s_Pinned = null;
                HideAll();
                return;
            }

            // 点另一张卡 → 固定到这一张
            s_Pinned = m_Enemy;
            Show();
        }

        private void OnDisable()
        {
            if (!ReferenceEquals(s_Pinned, m_Enemy))
            {
                HideAll();
            }
        }

        private void Show()
        {
            if (m_Enemy == null || m_Anchor == null || m_Enemy.IsDead)
            {
                return;
            }

            var entries = new List<TipEntry>();
            var seen = new HashSet<int>();

            // 卡面能力：这一面自己的被动，不依赖 buff 容器
            string ability = m_Enemy.Definition != null
                ? m_Enemy.Definition.GetAbility(m_Enemy.Side)
                : null;
            if (!string.IsNullOrWhiteSpace(ability))
            {
                entries.Add(new TipEntry("【" + m_Enemy.Form.DisplayName + "】：", ability));
            }

            foreach (BuffInstance buff in m_Enemy.Buffs.Buffs)
            {
                if (buff == null || buff.Definition == null)
                {
                    continue;
                }

                // 纯数值修正类（力量/敏捷/易伤/虚弱）不在这里重复，图标悬停已覆盖
                if (buff.Definition.Hidden || buff.Definition.IsAbility ||
                    !seen.Add(buff.Definition.Id))
                {
                    continue;
                }

                string description = buff.Definition.Description;
                if (string.IsNullOrWhiteSpace(description))
                {
                    continue;
                }

                entries.Add(new TipEntry(
                    buff.Definition.DisplayName + (buff.Stacks > 1 ? " ×" + buff.Stacks : string.Empty),
                    description));
            }

            Canvas canvas = m_Anchor.GetComponentInParent<Canvas>();
            if (canvas == null)
            {
                return;
            }

            // 代码实现的形态能力（特殊意图、悲鸣、秘蓝…）不在 buff 栏里，单独补上
            foreach (KeyValuePair<string, string> pair in
                EnemySpecialAbilities.Describe(m_Enemy.Definition.Id, m_Enemy.Side))
            {
                entries.Add(new TipEntry(pair.Key, pair.Value));
            }

            if (entries.Count == 0)
            {
                entries.Add(new TipEntry(m_Enemy.Form.DisplayName, "这一面没有被动能力"));
            }

            KeywordTooltipPanel.Ensure(canvas.transform).ShowEntries(m_Anchor, entries);

            // 同时弹出「翻面后」的卡面预览（和卡牌悬停看背面一致）
            EnemyInspectPanel panel = EnsureInspect(canvas);
            if (panel != null)
            {
                panel.Show(m_Enemy, m_Anchor);
            }
        }

        private static EnemyInspectPanel EnsureInspect(Canvas canvas)
        {
            if (s_Inspect != null)
            {
                return s_Inspect;
            }

            if (canvas == null)
            {
                return null;
            }

            Transform root = canvas.rootCanvas != null ? canvas.rootCanvas.transform : canvas.transform;
            s_Inspect = EnemyInspectPanel.Create(root);
            return s_Inspect;
        }

        private void HideAll()
        {
            if (s_Inspect != null)
            {
                s_Inspect.Hide();
            }

            Canvas canvas = m_Anchor != null ? m_Anchor.GetComponentInParent<Canvas>() : null;
            if (canvas == null)
            {
                return;
            }

            KeywordTooltipPanel.Ensure(canvas.transform).Hide();
        }
    }
}
