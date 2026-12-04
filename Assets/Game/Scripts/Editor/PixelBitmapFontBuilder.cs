using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace TurnCard.EditorTools
{
    /// <summary>
    /// 用像素 TTF 生成一张「位图」TMP 字体资产（不是 SDF），给战斗 HUD 的能量数字用。
    ///
    /// 为什么不用 SDF：ArkPixel 是按 12px 设计的，项目里原来的 <c>ArkPixel12 SDF</c> 也是按 12px 采样；
    /// 放大到 24/28 号时细笔画会被插值糊断，看起来「花」。位图版按 24px 栅格化，
    /// 显示字号取 36（24 × 1.5，2560 宽下每格 4 个屏像素），笔画就是完整的硬边像素。
    /// </summary>
    public static class PixelBitmapFontBuilder
    {
        private const string TtfPath = "Assets/Game/Art/Fonts/Pixel/ark-pixel-12px-proportional-zh_hans.ttf";
        private const string OutPath = "Assets/Game/Resources/Fonts/ArkPixel24 Bitmap.asset";
        private const int SamplingSize = 24;   // 12 的 2 倍

        [MenuItem("Tools/TurnCard/字体/生成像素位图字体", priority = 320)]
        public static void Build()
        {
            Debug.Log(Run());
        }

        public static string Run()
        {
            var ttf = AssetDatabase.LoadAssetAtPath<Font>(TtfPath);
            if (ttf == null)
            {
                return "找不到 TTF：" + TtfPath;
            }

            TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(
                ttf, SamplingSize, 2, GlyphRenderMode.SMOOTH, 1024, 1024,
                AtlasPopulationMode.Dynamic, true);

            if (asset == null)
            {
                return "CreateFontAsset 失败";
            }

            asset.name = "ArkPixel24 Bitmap";
            AssetDatabase.DeleteAsset(OutPath);
            AssetDatabase.CreateAsset(asset, OutPath);

            if (asset.material != null)
            {
                asset.material.name = "ArkPixel24 Bitmap Material";
                AssetDatabase.AddObjectToAsset(asset.material, asset);
            }

            if (asset.atlasTextures != null)
            {
                for (int i = 0; i < asset.atlasTextures.Length; i++)
                {
                    if (asset.atlasTextures[i] == null)
                    {
                        continue;
                    }

                    asset.atlasTextures[i].name = "ArkPixel24 Bitmap Atlas " + i;
                    asset.atlasTextures[i].filterMode = FilterMode.Point;
                    AssetDatabase.AddObjectToAsset(asset.atlasTextures[i], asset);
                }
            }

            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var sb = new StringBuilder();
            sb.AppendLine("生成 " + OutPath);
            sb.AppendLine("  shader=" + (asset.material != null ? asset.material.shader.name : "null"));
            sb.AppendLine("  pointSize=" + asset.faceInfo.pointSize);
            return sb.ToString();
        }
    }
}
