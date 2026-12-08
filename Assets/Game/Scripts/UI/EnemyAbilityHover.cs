using System.Collections.Generic;
using TurnCard.Game.Battle;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 鼠标悬停在敌人卡上时，用它当前形态携带的能力（形态 buff）弹出说明，
    /// 外观与避让完全复用关键词说明框（<see cref="KeywordTooltipPanel"/>）。
    ///
    /// 和 buff 图标悬停的区别：那个要精确指到某一个小图标，这个是整张敌人卡的范围，
    /// 用来回答「这只怪有什么被动」。
    /// </summary>
    public sealed class EnemyAbilityHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private static EnemyInspectPanel s_Inspect;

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

            hover.m_Anchor = anchor;
            hover.m_Enemy = enemy;

            // 整张卡必须能吃到射线，否则悬停不触发
            Graphic graphic = target.GetComponent<Graphic>();
            if (graphic != null)
            {
                graphic.raycastTarget = true;
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            Show();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            Hide();
        }

        private void OnDisable()
        {
            Hide();
        }

        private void Show()
        {
            if (m_Enemy == null || m_Anchor == null)
            {
                return;
            }

            var entries = new List<TipEntry>();
            var seen = new HashSet<int>();

            // 卡面能力：这一面自己的被动，不依赖 buff 容器（双生也不会共享）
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

        private void Hide()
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
