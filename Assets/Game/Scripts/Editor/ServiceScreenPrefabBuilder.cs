using System.IO;
using TMPro;
using TurnCard.Game.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace TurnCard.EditorTools
{
    /// <summary>
    /// 给商店 / 火堆各生成一份**独立界面预制体**，不再和奖励三选一、主菜单共用同一张。
    ///
    /// 为什么要复制而不是新建：UIBind 是按**预制体文件名**推导脚本名的
    /// （<c>ShopScreenWindow</c> → <c>ShopScreen</c>），改名就必须再造一套
    /// <c>Xxx.Components.cs</c> 绑定字段。这里保持文件名不变、只换目录，
    /// 绑定表原样带过去，脚本仍然是 CardGridScreen / MenuScreen，零改动风险。
    ///
    /// 复制之后在副本上烘焙外观：背景图 + 标题木牌。
    /// 之后改商店长什么样，只动 <c>UI/Flow/Shop/CardGridScreenWindow.prefab</c>，
    /// 奖励三选一那边一个字都不会跟着变。
    /// </summary>
    public static class ServiceScreenPrefabBuilder
    {
        private const string FlowDir = "Assets/Game/Resources/UI/Flow";
        private const string ShopDir = FlowDir + "/Shop";
        private const string RestDir = FlowDir + "/Rest";

        private const string SourceGrid = FlowDir + "/CardGridScreenWindow.prefab";
        private const string SourceMenu = FlowDir + "/MenuScreenWindow.prefab";

        private const string ShopPrefab = ShopDir + "/CardGridScreenWindow.prefab";
        private const string RestPrefab = RestDir + "/MenuScreenWindow.prefab";

        private const string ShopBgPath = "Assets/Game/Resources/Art/UI/Shop/shop_bg.png";
        private const string RestBgPath = "Assets/Game/Resources/Art/UI/Rest/rest_bg.png";
        private const string PlaquePath = "Assets/Game/Resources/Art/UI/Service/plaque_title.png";
        private const string ShelfPath = "Assets/Game/Resources/Art/UI/Shop/shop_shelf.png";

        private const float PlaqueWidth = 480f;
        private const float PlaqueHeight = 112f;

        // 货架：撑住「卡牌底边(-192) → 背景柜台面(-379)」这段空白。
        // 显示 1098×192（美术 366×64 的 3 倍），顶边 -186、腿脚 -378。
        private const float ShelfWidth = 1098f;
        private const float ShelfHeight = 192f;
        private const float ShelfCenterY = -282f;

        [MenuItem("Tools/TurnCard/生成商店火堆界面预制体", priority = 213)]
        public static void Build()
        {
            EnsureFolder(ShopDir);
            EnsureFolder(RestDir);

            CopyIfMissing(SourceGrid, ShopPrefab);
            CopyIfMissing(SourceMenu, RestPrefab);

            StyleScreen(ShopPrefab, ShopBgPath, "商店");
            StyleScreen(RestPrefab, RestBgPath, "火堆");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[服务界面] 已生成：\n  " + ShopPrefab + "\n  " + RestPrefab);
        }

        private static void EnsureFolder(string path)
        {
            if (!AssetDatabase.IsValidFolder(path))
            {
                string parent = Path.GetDirectoryName(path).Replace('\\', '/');
                string name = Path.GetFileName(path);
                AssetDatabase.CreateFolder(parent, name);
            }
        }

        /// <summary>
        /// 复制源预制体。已经存在就**不覆盖**——副本一旦生成，外观就是你自己调的了，
        /// 重跑菜单只补外观节点，不会把手改的布局冲掉。
        /// </summary>
        private static void CopyIfMissing(string source, string target)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(target) != null)
            {
                Debug.Log("[服务界面] 已存在，跳过复制：" + target);
                return;
            }

            if (!AssetDatabase.CopyAsset(source, target))
            {
                Debug.LogError("[服务界面] 复制失败：" + source + " -> " + target);
                return;
            }

            Debug.Log("[服务界面] 已复制 " + target);
        }

        /// <summary>把背景和标题木牌烘焙进副本。可重复执行，不会叠加节点。</summary>
        private static void StyleScreen(string prefabPath, string bgPath, string label)
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            if (contents == null)
            {
                Debug.LogError("[服务界面] 打不开预制体：" + prefabPath);
                return;
            }

            try
            {
                // 1) 背景：根节点本来是一块纯色 Image，直接换图
                var background = contents.GetComponent<Image>();
                Sprite bg = AssetDatabase.LoadAssetAtPath<Sprite>(bgPath);
                if (background != null && bg != null)
                {
                    background.sprite = bg;
                    background.type = Image.Type.Simple;
                    background.color = Color.white;
                }
                else if (bg == null)
                {
                    Debug.LogWarning("[服务界面] 背景图缺失：" + bgPath);
                }

                // 2) 标题木牌：插在标题前面，牌在下、字在上
                StyleTitlePlaque(contents);

                // 3) 商店专属：卡牌下面垫一层货架
                if (prefabPath == ShopPrefab)
                {
                    AddShopShelf(contents);
                }

                PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
                Debug.Log("[服务界面] 已烘焙外观（" + label + "）：" + prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        /// <summary>
        /// 商店专属：卡牌下面垫一层展示货架。
        ///
        /// 位置是按卡牌几何算死的：卡牌底边在 -192，背景柜台面在 -379，
        /// 货架顶边压到 -186、腿脚落到 -378，正好把这段空白填成"卡牌立在架子上"。
        /// 节点插在 goCards 前面，所以卡牌压在货架上方（前面）绘制。
        /// </summary>
        private static void AddShopShelf(GameObject root)
        {
            Sprite shelfSprite = AssetDatabase.LoadAssetAtPath<Sprite>(ShelfPath);
            if (shelfSprite == null)
            {
                Debug.LogWarning("[服务界面] 货架素材缺失：" + ShelfPath +
                                 "（跑 python Tools/ArtPipeline/ui/gen_shop_shelf.py）");
                return;
            }

            Transform cards = null;
            foreach (RectTransform child in root.GetComponentsInChildren<RectTransform>(true))
            {
                if (child.gameObject.name == "goCards")
                {
                    cards = child;
                    break;
                }
            }

            if (cards == null)
            {
                Debug.LogWarning("[服务界面] 找不到 goCards，跳过货架");
                return;
            }

            Transform existing = root.transform.Find("imgShelf");
            RectTransform shelf;

            if (existing != null)
            {
                shelf = (RectTransform)existing;
            }
            else
            {
                var go = new GameObject("imgShelf", typeof(RectTransform), typeof(Image));
                shelf = (RectTransform)go.transform;
                shelf.SetParent(root.transform, false);
            }

            var image = shelf.GetComponent<Image>();
            if (image == null)
            {
                image = shelf.gameObject.AddComponent<Image>();
            }

            image.sprite = shelfSprite;
            image.type = Image.Type.Simple;
            image.color = Color.white;
            image.raycastTarget = false;   // 别挡住卡牌点击

            shelf.anchorMin = new Vector2(0.5f, 0.5f);
            shelf.anchorMax = new Vector2(0.5f, 0.5f);
            shelf.pivot = new Vector2(0.5f, 0.5f);
            shelf.sizeDelta = new Vector2(ShelfWidth, ShelfHeight);
            shelf.anchoredPosition = new Vector2(0f, ShelfCenterY);

            // 插在卡区前面：同级靠前的先画，卡牌压在上面
            shelf.SetSiblingIndex(cards.GetSiblingIndex());
        }

        private static void StyleTitlePlaque(GameObject root)
        {
            TextMeshProUGUI title = null;
            foreach (TextMeshProUGUI text in root.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (text.gameObject.name == "txtTitle")
                {
                    title = text;
                    break;
                }
            }

            if (title == null)
            {
                Debug.LogWarning("[服务界面] 找不到 txtTitle，跳过木牌");
                return;
            }

            Sprite plaqueSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PlaquePath);
            if (plaqueSprite == null)
            {
                Debug.LogWarning("[服务界面] 木牌素材缺失：" + PlaquePath);
                return;
            }

            Transform parent = title.transform.parent;
            Transform existing = parent.Find("imgTitlePlaque");
            RectTransform plaque;

            if (existing != null)
            {
                plaque = (RectTransform)existing;
            }
            else
            {
                var go = new GameObject("imgTitlePlaque", typeof(RectTransform), typeof(Image));
                plaque = (RectTransform)go.transform;
                plaque.SetParent(parent, false);

                var image = go.GetComponent<Image>();
                image.sprite = plaqueSprite;
                image.type = Image.Type.Sliced;
                image.raycastTarget = false;

                // 插到标题前面：同级靠前的先画，字压在上面
                plaque.SetSiblingIndex(title.transform.GetSiblingIndex());
            }

            RectTransform titleRect = title.rectTransform;
            plaque.anchorMin = titleRect.anchorMin;
            plaque.anchorMax = titleRect.anchorMax;
            plaque.pivot = new Vector2(0.5f, 0.5f);
            plaque.anchoredPosition = titleRect.anchoredPosition;
            plaque.sizeDelta = new Vector2(PlaqueWidth, PlaqueHeight);

            var plaqueImage = plaque.GetComponent<Image>();
            if (plaqueImage != null)
            {
                plaqueImage.sprite = plaqueSprite;
            }
        }
    }
}
