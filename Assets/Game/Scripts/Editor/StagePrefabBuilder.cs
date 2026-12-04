using System.IO;
using TMPro;
using TurnCard.Game.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace TurnCard.EditorTools
{
    /// <summary>
    /// 生成舞台区的两个预制体：<c>UI/Stage/Chest</c> 与 <c>UI/Stage/RouteOption</c>。
    /// RouteOption 是像素剧本页：羊皮纸 + 红幕头 + 金框 + 舞台聚光，
    /// 中间按节点类型放剪影（美术见 Tools/ArtPipeline/ui/gen_route_options.py）。
    /// </summary>
    public static class StagePrefabBuilder
    {
        private const string StageDir = "Assets/Game/Resources/UI/Stage";
        private const string RouteArtDir = "Assets/Game/Resources/Art/UI/Route";
        private const string MaterialDir = "Assets/Game/Resources/Materials";
        private const string SilhouetteMaterialPath = MaterialDir + "/RouteSilhouette.mat";

        private static readonly Color Cream = new Color(0.996f, 0.949f, 0.82f);
        private static readonly Color Gold = new Color(0.769f, 0.588f, 0.227f);
        private static readonly Color GoldHi = new Color(0.984f, 0.71f, 0.325f);
        private static readonly Color InkSoft = new Color(0.29f, 0.20f, 0.14f, 0.92f);

        [MenuItem("Tools/TurnCard/生成舞台预制体", priority = 210)]
        public static void Build()
        {
            EnsureFolder();
            BuildChest();
            BuildRouteOption();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[舞台] 预制体生成完成：" + StageDir);
        }

        /// <summary>只重建选关选项，不改宝箱。</summary>
        [MenuItem("Tools/TurnCard/生成选关选项预制体", priority = 211)]
        public static void BuildRouteOptionOnly()
        {
            EnsureFolder();
            BuildRouteOption();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[舞台] 选关选项预制体已生成：" + StageDir + "/RouteOption.prefab");
        }

        private static void EnsureFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Game/Resources/UI"))
            {
                AssetDatabase.CreateFolder("Assets/Game/Resources", "UI");
            }

            if (!AssetDatabase.IsValidFolder(StageDir))
            {
                AssetDatabase.CreateFolder("Assets/Game/Resources/UI", "Stage");
            }
        }

        private static void BuildChest()
        {
            // 根只做容器 + 按钮，两张图各占一个子节点，美术替换时不容易搞错
            var root = new GameObject("Chest", typeof(RectTransform), typeof(CanvasGroup),
                typeof(Button), typeof(ChestView));
            var rect = (RectTransform)root.transform;
            rect.sizeDelta = new Vector2(220f, 220f);

            RectTransform closed = UiFactory.CreateRect(rect, "imgClosed");
            Stretch(closed, 8f);
            var closedImage = closed.gameObject.AddComponent<Image>();
            closedImage.color = new Color(0.42f, 0.30f, 0.16f);   // 占位：闭箱
            // 关闭态这张图同时是点击热区：Button 需要一张可命中的 Graphic
            closedImage.raycastTarget = true;

            RectTransform open = UiFactory.CreateRect(rect, "imgOpen");
            Stretch(open, 8f);
            var openImage = open.gameObject.AddComponent<Image>();
            openImage.color = new Color(0.86f, 0.68f, 0.28f);     // 占位：开箱
            openImage.raycastTarget = false;
            open.gameObject.SetActive(false);

            TextMeshProUGUI label = UiFactory.CreateLabel(rect, "txtHint", "点击打开", 34f,
                new Color(1f, 0.96f, 0.86f), new Vector2(260f, 60f),
                new Vector2(0.5f, 0f), new Vector2(0f, -46f));
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;

            var button = root.GetComponent<Button>();
            button.targetGraphic = closedImage;

            var view = root.GetComponent<ChestView>();
            var so = new SerializedObject(view);
            so.FindProperty("m_ClosedArt").objectReferenceValue = closedImage;
            so.FindProperty("m_OpenArt").objectReferenceValue = openImage;
            so.FindProperty("m_Button").objectReferenceValue = button;
            so.FindProperty("m_Hint").objectReferenceValue = label.gameObject;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, StageDir + "/Chest.prefab");
            Object.DestroyImmediate(root);
        }

        private static void BuildRouteOption()
        {
            var root = new GameObject("RouteOption", typeof(RectTransform), typeof(CanvasGroup),
                typeof(Button), typeof(RouteOptionView));
            var rect = (RectTransform)root.transform;
            rect.sizeDelta = new Vector2(280f, 330f);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;

            var group = root.GetComponent<CanvasGroup>();
            group.alpha = 1f;
            group.blocksRaycasts = true;

            // 剧本页底图：同时是按钮的点击热区
            RectTransform bgRect = UiFactory.CreateRect(rect, "imgPlaybill");
            Stretch(bgRect);
            var background = bgRect.gameObject.AddComponent<Image>();
            background.sprite = LoadSprite("route_playbill");
            background.type = Image.Type.Simple;
            background.color = Color.white;
            background.raycastTarget = true;

            var button = root.GetComponent<Button>();
            button.targetGraphic = background;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 0.97f, 0.90f);
            colors.pressedColor = new Color(0.82f, 0.78f, 0.70f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.65f, 0.62f, 0.58f, 0.6f);
            button.colors = colors;

            // 红幕头里的两行字
            TextMeshProUGUI kicker = CreateOneLine(rect, "txtKicker", "下一幕 · 遭遇", 13, Gold);
            PlaceTopCenter(kicker, 6f, 240f, 16f);

            TextMeshProUGUI label = CreateOneLine(rect, "txtLabel", "普通战斗", 30, Cream);
            label.fontStyle = FontStyles.Bold;
            PlaceTopCenter(label, 22f, 252f, 38f);

            // 幕头下沿的类型色细线
            RectTransform underlineRect = UiFactory.CreateRect(rect, "imgUnderline");
            underlineRect.anchorMin = new Vector2(0.5f, 1f);
            underlineRect.anchorMax = new Vector2(0.5f, 1f);
            underlineRect.pivot = new Vector2(0.5f, 1f);
            underlineRect.anchoredPosition = new Vector2(0f, -62f);
            underlineRect.sizeDelta = new Vector2(160f, 2f);
            var underline = underlineRect.gameObject.AddComponent<Image>();
            underline.color = Gold;
            underline.raycastTarget = false;

            // 舞台窗口里的剪影
            RectTransform silRect = UiFactory.CreateRect(rect, "imgSilhouette");
            silRect.anchorMin = new Vector2(0.5f, 0.5f);
            silRect.anchorMax = new Vector2(0.5f, 0.5f);
            silRect.pivot = new Vector2(0.5f, 0.5f);
            silRect.anchoredPosition = new Vector2(0f, -22f);
            silRect.sizeDelta = new Vector2(128f, 128f);
            var silhouette = silRect.gameObject.AddComponent<Image>();
            silhouette.sprite = LoadSprite("sil_normal");
            silhouette.preserveAspect = true;

            // 真实怪物原画也走同一张 Image，由 UISilhouette 材质压成墨色剪影
            Material silhouetteMaterial = EnsureSilhouetteMaterial();
            if (silhouetteMaterial != null)
            {
                silhouette.material = silhouetteMaterial;
            }
            silhouette.raycastTarget = false;

            // 左下蜡封
            RectTransform sealRect = UiFactory.CreateRect(rect, "imgSeal");
            sealRect.anchorMin = Vector2.zero;
            sealRect.anchorMax = Vector2.zero;
            sealRect.pivot = Vector2.zero;
            sealRect.anchoredPosition = new Vector2(16f, 14f);
            sealRect.sizeDelta = new Vector2(32f, 32f);
            var seal = sealRect.gameObject.AddComponent<Image>();
            seal.sprite = LoadSprite("route_seal");
            seal.color = new Color(0.55f, 0.12f, 0.12f);
            seal.preserveAspect = true;
            seal.raycastTarget = false;

            TextMeshProUGUI hint = CreateOneLine(rect, "txtHint", "点击揭幕", 16, InkSoft);
            hint.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            hint.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            hint.rectTransform.pivot = new Vector2(0.5f, 0f);
            hint.rectTransform.anchoredPosition = new Vector2(14f, 14f);
            hint.rectTransform.sizeDelta = new Vector2(190f, 22f);

            var view = root.GetComponent<RouteOptionView>();
            var so = new SerializedObject(view);
            Wire(so, "m_Button", button);
            Wire(so, "m_Background", background);
            Wire(so, "m_Silhouette", silhouette);
            Wire(so, "m_Kicker", kicker);
            Wire(so, "m_Label", label);
            Wire(so, "m_Hint", hint);
            Wire(so, "m_Seal", seal);
            Wire(so, "m_Underline", underline);
            Wire(so, "m_NormalSilhouette", LoadSprite("sil_normal"));
            Wire(so, "m_EliteSilhouette", LoadSprite("sil_elite"));
            Wire(so, "m_BossSilhouette", LoadSprite("sil_boss"));
            Wire(so, "m_RestSilhouette", LoadSprite("sil_rest"));
            Wire(so, "m_ShopSilhouette", LoadSprite("sil_shop"));
            Wire(so, "m_SilhouetteMaterial", silhouetteMaterial);
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, StageDir + "/RouteOption.prefab");
            Object.DestroyImmediate(root);
        }

        private static Material EnsureSilhouetteMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(SilhouetteMaterialPath);
            if (material != null)
            {
                return material;
            }

            Shader shader = Shader.Find("TurnCard/UISilhouette");
            if (shader == null)
            {
                Debug.LogError("[舞台] 找不到 TurnCard/UISilhouette，请先等 Shader 编译完成");
                return null;
            }

            if (!AssetDatabase.IsValidFolder(MaterialDir))
            {
                Directory.CreateDirectory(MaterialDir);
                AssetDatabase.Refresh();
            }

            material = new Material(shader);
            material.name = "RouteSilhouette";
            AssetDatabase.CreateAsset(material, SilhouetteMaterialPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[舞台] 已生成剪影材质 " + SilhouetteMaterialPath);
            return material;
        }

        private static TextMeshProUGUI CreateOneLine(Transform parent, string name, string text,
            float size, Color color)
        {
            TextMeshProUGUI label = UiFactory.CreateLabel(parent, name, text, size, color,
                new Vector2(240f, 40f), new Vector2(0.5f, 1f), Vector2.zero,
                TextAlignmentOptions.Center);
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Overflow;
            return label;
        }

        private static void PlaceTopCenter(TextMeshProUGUI label, float top, float width,
            float height)
        {
            RectTransform rect = label.rectTransform;
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -top);
            rect.sizeDelta = new Vector2(width, height);
            label.alignment = TextAlignmentOptions.Center;
        }

        private static Sprite LoadSprite(string fileName)
        {
            string path = RouteArtDir + "/" + fileName + ".png";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                Debug.LogWarning("[舞台] 选关选项素材缺失：" + path + "（会用白块显示）");
            }

            return sprite;
        }

        private static void Wire(SerializedObject serialized, string field, Object value)
        {
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null)
            {
                Debug.LogError("[舞台] RouteOptionView 缺少字段：" + field);
                return;
            }

            property.objectReferenceValue = value;
        }

        private static void Stretch(RectTransform rect, float inset = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }
    }
}
