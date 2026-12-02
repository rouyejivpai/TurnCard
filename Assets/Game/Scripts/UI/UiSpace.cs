using UnityEngine;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 给 <see cref="RectTransformUtility"/> 提供正确的相机。
    ///
    /// 规则很简单但很容易踩：
    /// <list type="bullet">
    /// <item>ScreenSpaceOverlay 画布 —— 必须传 <c>null</c>，屏幕坐标直接当画布坐标用。</item>
    /// <item>ScreenSpaceCamera 画布 —— 必须传画布的 <c>worldCamera</c>，否则换算整体偏移。</item>
    /// </list>
    ///
    /// 全项目原先一律传 <c>null</c>，是写死在「画布永远是 Overlay」这个前提上的。
    /// 复古后处理会把画布切到相机模式，一开启这些换算（拖拽选目标、指向箭头、飘字、悬停面板）
    /// 就会全部错位，所以统一走这里取相机。
    /// </summary>
    public static class UiSpace
    {
        /// <summary>取某个画布元素对应的屏幕相机：Overlay 返回 null，相机模式返回 worldCamera。</summary>
        public static Camera ScreenCamera(Component context)
        {
            if (context == null)
            {
                return null;
            }

            Canvas canvas = context.GetComponentInParent<Canvas>();
            if (canvas == null)
            {
                return null;
            }

            return canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        }
    }
}
