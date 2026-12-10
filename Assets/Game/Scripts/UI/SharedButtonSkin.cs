using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 项目通用按钮外观：木质凹凸底图 + 悬停金边。
    ///
    /// 有些界面（结算、牌组列表）的按钮模板是预制体里一个**纯色矩形**，
    /// 这里在运行时把贴图换成与初始选牌界面同一套素材，不动预制体本身。
    /// </summary>
    public static class SharedButtonSkin
    {
        public const string NormalPath = "Art/UI/Flow/btn_wood";
        public const string HoverPath = "Art/UI/Flow/btn_wood_hover";

        /// <summary>深色木底上用浅色字（项目里的 menu_btn 是深棕 + 金边）。</summary>
        public static readonly Color InkColor = new Color(0.98f, 0.92f, 0.80f, 1f);

        private static Sprite s_Normal;
        private static Sprite s_Hover;

        public static Sprite Normal
        {
            get
            {
                if (s_Normal == null)
                {
                    s_Normal = Resources.Load<Sprite>(NormalPath);
                }

                return s_Normal;
            }
        }

        public static Sprite Hover
        {
            get
            {
                if (s_Hover == null)
                {
                    s_Hover = Resources.Load<Sprite>(HoverPath);
                }

                return s_Hover;
            }
        }

        /// <summary>把按钮换成通用素材；拿不到贴图时保持原样（不会变成白块）。</summary>
        public static void Apply(Button button)
        {
            if (button == null || Normal == null)
            {
                return;
            }

            var image = button.GetComponent<Image>();
            if (image != null)
            {
                image.enabled = true;             // 模板本体是关掉渲染的，克隆出来要复原
                image.sprite = Normal;
                image.color = Color.white;
                image.type = Image.Type.Sliced;   // 九宫格：拉宽时不拉伸边角
                image.preserveAspect = false;
                image.pixelsPerUnitMultiplier = 1f;
                image.raycastTarget = true;
            }

            // 切图属性表常被预制体写成 None / 只改颜色，这里统一成 SpriteSwap
            if (Hover != null)
            {
                button.transition = Selectable.Transition.SpriteSwap;
                var state = button.spriteState;
                state.highlightedSprite = Hover;
                state.pressedSprite = Hover;
                state.selectedSprite = Normal;
                state.disabledSprite = Normal;
                button.spriteState = state;
            }

            // 深色木底上用浅色字
            var caption = button.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
            if (caption != null)
            {
                caption.enabled = true;           // 同上：模板里文字是关掉的
                if (button.interactable)
                {
                    caption.color = InkColor;
                }
            }

            AddHoverSwap(button.gameObject);
        }

        /// <summary>
        /// SpriteSwap 在「不可交互」时会退回白色染色，这里再兜一层事件切换，
        /// 和初始选牌界面里的实现保持一致（悬停瞬间就能看到金边）。
        /// </summary>
        private static void AddHoverSwap(GameObject go)
        {
            if (go.GetComponent<HoverSwap>() != null)
            {
                return;
            }

            go.AddComponent<HoverSwap>();
        }

        private sealed class HoverSwap : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            private Image m_Image;

            private void Awake()
            {
                m_Image = GetComponent<Image>();
            }

            public void OnPointerEnter(PointerEventData eventData)
            {
                Swap(Hover);
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                Swap(Normal);
            }

            private void OnDisable()
            {
                Swap(Normal);
            }

            private void Swap(Sprite sprite)
            {
                if (m_Image != null && sprite != null)
                {
                    m_Image.sprite = sprite;
                }
            }
        }
    }
}
