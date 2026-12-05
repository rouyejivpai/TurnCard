using System.IO;
using TMPro;
using TurnCard.UIBind;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace TurnCard.EditorTools
{
    /// <summary>
    /// 给商店 / 火堆各生成一份**独立界面预制体**，不再和奖励三选一、主菜单共用同一张。
    ///
    /// 命名约束：UIBind 按**预制体文件名**推导脚本名（<c>ShopScreenWindow</c> → <c>ShopScreen</c>），
    /// 所以这里保持文件名不变、只换目录，绑定表原样带过去，
    /// 脚本仍然是 CardGridScreen / MenuScreen，零改动风险。
    ///
    /// **为什么不用 AssetDatabase.CopyAsset + LoadPrefabContents**：
    /// UIBindMono 标了 [ExecuteAlways]，OnEnable 里 <c>if (PrefabInfo == null) Make()</c>，
    /// 而 PrefabInfo 不序列化（预制体 YAML 里没有这个字段），于是：
    ///   - LoadPrefabContents 打开的对象找不到预制体路径；
    ///   - Make() 返回 null → DestroyImmediate(this) → **整个绑定组件被删掉**；
    ///   - 保存出去就是一份没有绑定的空壳，运行时 btnTemplate 为 null。
    /// 正确做法是实例化到**场景**里改（场景实例能解析到源预制体路径，不会被自毁），
    /// 再用 SaveAsPrefabAsset 另存。
    /// </summary>
    public static class ServiceScreenPrefabBuilder
    {
        private const string FlowDir = "Assets/Game/Resources/UI/Flow";
        private const string ShopDir = FlowDir + "/Shop";
        private const string RestDir = FlowDir + "/Rest";

        private const string SourceGrid = FlowDir + "/CardGridScreenWindow.prefab";
        private const string SourceMenu = FlowDir + "/MenuScreenWindow.prefab";

        private const string ShopPrefab = ShopDir + "/ShopScreenWindow.prefab";
        private const string RestPrefab = RestDir + "/RestScreenWindow.prefab";

        private const string ShopBgPath = "Assets/Game/Resources/Art/UI/Shop/shop_bg_v1.png";
        private const string RestBgPath = "Assets/Game/Resources/Art/UI/Rest/rest_bg.png";
        private const string PlaquePath = "Assets/Game/Resources/Art/UI/Service/plaque_title.png";

        private const float PlaqueWidth = 480f;
        private const float PlaqueHeight = 112f;

        // 卡区在商店里的纵向位置：底图 63.2% 处是展示架横板，卡牌底边压进板面约 8px。
        private const float ShopCardsY = 10f;

        [MenuItem("Tools/TurnCard/生成商店火堆界面预制体", priority = 213)]
        public static void Build()
        {
            EnsureFolder(ShopDir);
            EnsureFolder(RestDir);

            BuildOne(SourceGrid, ShopPrefab, ShopBgPath, "商店", true);
            BuildOne(SourceMenu, RestPrefab, RestBgPath, "火堆", false);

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
        /// 实例化源预制体 → 在场景里改外观 → 另存成目标预制体 → 销毁实例。
        ///
        /// 每次都重建：手改过的专用预制体能被覆盖，所以调完外观就别再点这个菜单。
        /// </summary>
        private static void BuildOne(string sourcePath, string targetPath, string bgPath,
            string label, bool isShop)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            if (source == null)
            {
                Debug.LogError("[服务界面] 源预制体缺失：" + sourcePath);
                return;
            }

            GameObject instance = PrefabUtility.InstantiatePrefab(source) as GameObject;
            if (instance == null)
            {
                Debug.LogError("[服务界面] 实例化失败：" + sourcePath);
                return;
            }

            try
            {
                instance.name = Path.GetFileNameWithoutExtension(targetPath);

                // 1) 背景：根节点本来是一块纯色 Image，直接换图
                var background = instance.GetComponent<Image>();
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

                // 2) 标题木牌
                StyleTitlePlaque(instance);

                // 3) 商店：卡区对到画好的展示架上
                if (isShop)
                {
                    AlignShopCards(instance);
                }

                PrefabUtility.SaveAsPrefabAsset(instance, targetPath);
                Debug.Log("[服务界面] 已生成（" + label + "）：" + targetPath);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }

            Verify(targetPath);
        }

        /// <summary>生成后自检：绑定组件必须在，且每一项都非空。</summary>
        private static void Verify(string prefabPath)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                Debug.LogError("[服务界面] 自检失败：预制体不存在 " + prefabPath);
                return;
            }

            var mono = prefab.GetComponent<UIBindMono>();
            if (mono == null)
            {
                Debug.LogError("[服务界面] 自检失败：缺 UIBindMono（绑定会全丢）" + prefabPath);
                return;
            }

            int broken = 0;
            for (int i = 0; i < mono.UIObjectsArray.Count; i++)
            {
                if (mono.UIObjectsArray[i] == null)
                {
                    broken++;
                }
            }

            if (broken > 0 || mono.UIObjectsArray.Count == 0)
            {
                Debug.LogError("[服务界面] 绑定损坏：" + prefabPath + "（空 " + broken + "/" +
                               mono.UIObjectsArray.Count + "）");
                return;
            }

            Debug.Log("[服务界面] 绑定自检通过：" + prefabPath + "（" +
                      mono.UIObjectsArray.Count + " 项：" +
                      string.Join(",", mono.UIObjectsName.ToArray()) + "）");
        }

        /// <summary>把卡区对到背景里画好的展示架横板上（顶面在 63.2% 高度）。</summary>
        private static void AlignShopCards(GameObject root)
        {
            Transform cards = FindChildByName(root.transform, "goCards");
            if (cards == null)
            {
                Debug.LogWarning("[服务界面] 找不到 goCards，跳过卡区对位");
                return;
            }

            var rect = (RectTransform)cards;
            Vector2 pos = rect.anchoredPosition;
            rect.anchoredPosition = new Vector2(pos.x, ShopCardsY);
        }

        /// <summary>标题木牌：插在 txtTitle 前面，牌在下、字在上。</summary>
        private static void StyleTitlePlaque(GameObject root)
        {
            Transform titleTransform = FindChildByName(root.transform, "txtTitle");
            if (titleTransform == null)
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

            Transform parent = titleTransform.parent;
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

                plaque.SetSiblingIndex(titleTransform.GetSiblingIndex());
            }

            RectTransform titleRect = (RectTransform)titleTransform;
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

        private static Transform FindChildByName(Transform root, string name)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name)
                {
                    return child;
                }
            }

            return null;
        }
    }
}
