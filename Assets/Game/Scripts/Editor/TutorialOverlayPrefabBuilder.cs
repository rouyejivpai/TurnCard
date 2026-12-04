using System.IO;
using TMPro;
using TurnCard.Game.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace TurnCard.EditorTools
{
    /// <summary>
    /// 生成新手教程遮罩预制体 <c>Resources/UI/Battle/TutorialOverlay</c>。
    ///
    /// 结构与文案都按 Docs/40：四块黑边 + 金色聚焦框 + 顶部文本框 + 「继续」。
    /// 和其它物件生成器一样：已存在就跳过，不覆盖手工调整；要重做用「重建」菜单。
    /// </summary>
    public static class TutorialOverlayPrefabBuilder
    {
        private const string PrefabFolder = "Assets/Game/Resources/UI/Battle";
        private const string PrefabPath = PrefabFolder + "/TutorialOverlay.prefab";

        private const string PanelSpritePath =
            "Assets/Game/Art/UI/PixelCardKit/Panels/Ancient/brown.png";
        private const string ButtonSpritePath =
            "Assets/Game/Art/UI/PixelCardKit/Panels/Colored/green.png";

        private static readonly Color ScrimColor = new Color(0f, 0f, 0f, 0.62f);
        private static readonly Color FrameColor = new Color(1f, 0.84f, 0.36f, 1f);
        private static readonly Color TitleColor = new Color(1f, 0.87f, 0.52f, 1f);
        private static readonly Color BodyColor = new Color(0.97f, 0.94f, 0.87f, 1f);
        private static readonly Color StepColor = new Color(0.78f, 0.76f, 0.70f, 1f);

        [MenuItem("Tools/TurnCard/生成新手引导预制体", priority = 214)]
        public static void Build()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
            {
                Debug.Log("[教程] 预制体已存在，跳过（不会覆盖手工修改）：" + PrefabPath);
                return;
            }

            BuildInternal();
        }

        [MenuItem("Tools/TurnCard/重建新手引导预制体", priority = 214)]
        public static void Rebuild()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
            {
                AssetDatabase.DeleteAsset(PrefabPath);
            }

            BuildInternal();
        }

        /// <summary>
        /// 脚本编译后如果还没有预制体，自动生成一次。
        /// 这样拉下代码直接进 play 就能测，不必记得先点菜单。
        /// </summary>
        [InitializeOnLoadMethod]
        private static void AutoBuildIfMissing()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    return;
                }

                if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
                {
                    return;
                }

                BuildInternal();
            };
        }

        private static void BuildInternal()
        {
            if (!Directory.Exists(PrefabFolder))
            {
                Directory.CreateDirectory(PrefabFolder);
                AssetDatabase.Refresh();
            }

            var root = new GameObject("TutorialOverlay",
                typeof(RectTransform), typeof(CanvasGroup), typeof(TutorialOverlayView));
            var rootRect = (RectTransform)root.transform;
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            rootRect.pivot = new Vector2(0.5f, 0.5f);

            var group = root.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            // ---- 遮罩四边 ----
            Image scrimTop = CreateImage(root.transform, "ScrimTop", ScrimColor, true);
            Image scrimBottom = CreateImage(root.transform, "ScrimBottom", ScrimColor, true);
            Image scrimLeft = CreateImage(root.transform, "ScrimLeft", ScrimColor, true);
            Image scrimRight = CreateImage(root.transform, "ScrimRight", ScrimColor, true);

            // ---- 聚焦框 ----
            RectTransform focusFrame = UiFactory.CreateRect(root.transform, "FocusFrame");
            Stretch(focusFrame);
            var focusGroup = focusFrame.gameObject.AddComponent<CanvasGroup>();
            focusGroup.alpha = 0.55f;

            Image frameTop = CreateBar(focusFrame, "FrameTop");
            Image frameBottom = CreateBar(focusFrame, "FrameBottom");
            Image frameLeft = CreateBar(focusFrame, "FrameLeft");
            Image frameRight = CreateBar(focusFrame, "FrameRight");

            // ---- 点击拦截：洞里的区域也要吃点击 ----
            CreateImage(root.transform, "Blocker", new Color(0f, 0f, 0f, 0f), true);

            // ---- 顶部文本框 ----
            RectTransform panel = UiFactory.CreateRect(root.transform, "Panel");
            panel.anchorMin = new Vector2(0.5f, 1f);
            panel.anchorMax = new Vector2(0.5f, 1f);
            panel.pivot = new Vector2(0.5f, 1f);
            panel.anchoredPosition = new Vector2(0f, -16f);
            panel.sizeDelta = new Vector2(1100f, 220f);

            var panelImage = panel.gameObject.AddComponent<Image>();
            panelImage.sprite = LoadSprite(PanelSpritePath);
            panelImage.type = Image.Type.Sliced;
            panelImage.color = Color.white;
            panelImage.raycastTarget = true;

            TextMeshProUGUI title = CreateLabel(panel, "txtTitle", "怎么出牌", 34, TitleColor);
            PlaceTopLeft(title, 28f, -16f, 820f, 44f);
            title.fontStyle = FontStyles.Bold;

            TextMeshProUGUI stepLabel = CreateLabel(panel, "txtStep", "1 / 3", 20, StepColor);
            PlaceTopRight(stepLabel, 28f, 20f, 150f, 28f);

            TextMeshProUGUI body = CreateLabel(panel, "txtBody",
                "需要指定敌人的牌：按住卡牌，拖到正前方的敌人身上，再松开。", 26, BodyColor);
            PlaceTopLeft(body, 28f, -66f, 1044f, 96f);
            body.alignment = TextAlignmentOptions.TopLeft;
            body.enableWordWrapping = true;
            body.overflowMode = TextOverflowModes.Overflow;

            RectTransform buttonRect = UiFactory.CreateRect(panel, "btnNext");
            buttonRect.anchorMin = new Vector2(1f, 0f);
            buttonRect.anchorMax = new Vector2(1f, 0f);
            buttonRect.pivot = new Vector2(1f, 0f);
            buttonRect.anchoredPosition = new Vector2(-24f, 16f);
            buttonRect.sizeDelta = new Vector2(200f, 54f);

            var buttonImage = buttonRect.gameObject.AddComponent<Image>();
            buttonImage.sprite = LoadSprite(ButtonSpritePath);
            buttonImage.type = Image.Type.Sliced;
            buttonImage.color = Color.white;

            var button = buttonRect.gameObject.AddComponent<Button>();
            button.targetGraphic = buttonImage;
            var colors = button.colors;
            colors.highlightedColor = new Color(0.96f, 0.96f, 0.90f);
            colors.pressedColor = new Color(0.78f, 0.78f, 0.70f);
            button.colors = colors;

            TextMeshProUGUI caption = CreateLabel(buttonRect, "Caption", "继续", 28, Color.white);
            caption.alignment = TextAlignmentOptions.Center;
            caption.fontStyle = FontStyles.Bold;

            // ---- 绑定 ----
            var view = root.GetComponent<TutorialOverlayView>();
            var serialized = new SerializedObject(view);
            Wire(serialized, "m_Rect", rootRect);
            Wire(serialized, "m_Group", group);
            Wire(serialized, "m_ScrimTop", scrimTop);
            Wire(serialized, "m_ScrimBottom", scrimBottom);
            Wire(serialized, "m_ScrimLeft", scrimLeft);
            Wire(serialized, "m_ScrimRight", scrimRight);
            Wire(serialized, "m_FocusFrame", focusFrame);
            Wire(serialized, "m_FocusGroup", focusGroup);
            Wire(serialized, "m_FrameTop", frameTop);
            Wire(serialized, "m_FrameBottom", frameBottom);
            Wire(serialized, "m_FrameLeft", frameLeft);
            Wire(serialized, "m_FrameRight", frameRight);
            Wire(serialized, "m_Title", title);
            Wire(serialized, "m_Body", body);
            Wire(serialized, "m_Step", stepLabel);
            Wire(serialized, "m_ButtonCaption", caption);
            Wire(serialized, "m_BtnNext", button);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            UnityEngine.Object.DestroyImmediate(root);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[教程] 已生成 " + PrefabPath);
        }

        private static Image CreateImage(Transform parent, string name, Color color, bool raycast)
        {
            RectTransform rect = UiFactory.CreateRect(parent, name);
            Stretch(rect);

            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        private static Image CreateBar(Transform parent, string name)
        {
            RectTransform rect = UiFactory.CreateRect(parent, name);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(100f, 3f);

            var image = rect.gameObject.AddComponent<Image>();
            image.color = FrameColor;
            image.raycastTarget = false;
            return image;
        }

        private static TextMeshProUGUI CreateLabel(Transform parent, string name, string content,
            float size, Color color)
        {
            TextMeshProUGUI label = UiFactory.CreateLabel(parent, name, content, size, color,
                new Vector2(200f, 40f), new Vector2(0f, 1f), Vector2.zero,
                TextAlignmentOptions.Left);
            label.overflowMode = TextOverflowModes.Overflow;
            return label;
        }

        private static void PlaceTopLeft(TextMeshProUGUI label, float x, float y, float width,
            float height)
        {
            RectTransform rect = label.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void PlaceTopRight(TextMeshProUGUI label, float right, float top,
            float width, float height)
        {
            RectTransform rect = label.rectTransform;
            rect.anchorMin = new Vector2(1f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-right, -top);
            rect.sizeDelta = new Vector2(width, height);
            label.alignment = TextAlignmentOptions.Right;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static Sprite LoadSprite(string path)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                Debug.LogWarning("[教程] 素材缺失：" + path + "（会用白块显示）");
            }

            return sprite;
        }

        private static void Wire(SerializedObject serialized, string field, Object value)
        {
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null)
            {
                Debug.LogError("[教程] TutorialOverlayView 缺少字段：" + field);
                return;
            }

            property.objectReferenceValue = value;
        }

        [MenuItem("Tools/TurnCard/清除新手教程标记", priority = 215)]
        public static void ClearTutorialFlags()
        {
            TutorialFlags.ResetAll();
            Debug.Log("[教程] 已清除新手教程标记（战斗 + 能力牌）");
        }
    }
}
