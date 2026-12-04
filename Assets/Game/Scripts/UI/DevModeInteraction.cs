using TurnCard.Game.Data;
using UnityEngine;
using UnityEngine.EventSystems;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 开发者模式里的拖动源：只负责把事件转给 <see cref="DevModeScreen"/>，
    /// 落点判定、增删、排序都在界面里统一做。
    ///
    /// 玩家卡挂在 CardView 同一个物体上（CardView 自己也实现拖拽接口，
    /// 但它在 ChoiceMode 下会直接返回）；敌人卡挂在 cell 根节点上，
    /// 事件从立绘子节点冒泡上来能找到它。
    /// </summary>
    public sealed class DevModeDragHandle : MonoBehaviour, IBeginDragHandler, IDragHandler,
        IEndDragHandler
    {
        private DevModeScreen m_Screen;
        private bool m_IsEnemy;
        private bool m_FromRight;
        private int m_Index;

        /// <summary>被拖动的卡片单元格（做幽灵和压暗用）。</summary>
        public RectTransform Cell { get; private set; }

        public bool IsEnemy => m_IsEnemy;
        public bool FromRight => m_FromRight;
        public int Index => m_Index;

        public void Bind(DevModeScreen screen, RectTransform cell, bool isEnemy, bool fromRight,
            int index)
        {
            m_Screen = screen;
            Cell = cell;
            m_IsEnemy = isEnemy;
            m_FromRight = fromRight;
            m_Index = index;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (m_Screen != null)
            {
                m_Screen.BeginDrag(this, eventData);
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (m_Screen != null)
            {
                m_Screen.UpdateDrag(eventData);
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (m_Screen != null)
            {
                m_Screen.EndDrag(this, eventData);
            }
        }
    }

    /// <summary>
    /// 敌人卡的点击源。玩家卡有自己的 Clicked 事件，不需要它；
    /// 敌人卡没有，所以单独挂一个只处理左键点击的组件。
    /// </summary>
    public sealed class DevModeClickHandle : MonoBehaviour, IPointerClickHandler
    {
        private DevModeScreen m_Screen;
        private EnemyDefinition m_Definition;
        private bool m_FromRight;

        public void Bind(DevModeScreen screen, EnemyDefinition definition, bool fromRight)
        {
            m_Screen = screen;
            m_Definition = definition;
            m_FromRight = fromRight;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (m_Screen == null || eventData.button != PointerEventData.InputButton.Left)
            {
                return;
            }

            m_Screen.EnemyClicked(m_Definition, m_FromRight);
        }
    }
}
