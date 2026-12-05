using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 给「克隆按钮模板」加出来的一堆按钮，在文字左边挂一枚像素图标。
    ///
    /// 按钮模板里只有一个居中文字，没有图标位，所以图标的位置要按文字实际宽度算：
    /// 先把 TMP 的排版刷一遍，取 preferredWidth，再把图标钉在文字左边缘外侧。
    /// 这样 260 宽的小按钮和 700 宽的大按钮都能对齐，不用为每种宽度写死偏移。
    /// </summary>
    public static class ButtonIcon
    {
        private const float IconSize = 28f;
        private const float Gap = 8f;

        public static void Attach(Transform button, TextMeshProUGUI caption, string resourcePath)
        {
            if (button == null || caption == null || string.IsNullOrEmpty(resourcePath))
            {
                return;
            }

            Sprite sprite = Resources.Load<Sprite>(resourcePath);
            if (sprite == null)
            {
                Debug.LogWarning("[按钮图标] 找不到图标：" + resourcePath);
                return;
            }

            caption.ForceMeshUpdate();
            var captionRect = (RectTransform)caption.transform;
            float textWidth = Mathf.Min(caption.preferredWidth, captionRect.sizeDelta.x);

            RectTransform rect = UiFactory.CreateRect(button, "imgIcon");
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.anchoredPosition = new Vector2(-textWidth * 0.5f - Gap, 0f);
            rect.sizeDelta = new Vector2(IconSize, IconSize);

            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
        }

        /// <summary>按钮禁用时把图标一起压暗——否则只有文字变灰，图标还是亮的。</summary>
        public static void Dim(Transform button)
        {
            if (button == null)
            {
                return;
            }

            Transform icon = button.Find("imgIcon");
            if (icon == null)
            {
                return;
            }

            var image = icon.GetComponent<Image>();
            if (image != null)
            {
                image.color = new Color(1f, 1f, 1f, 0.35f);
            }
        }
    }
}
