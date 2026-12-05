using System;
using UnityEditor;
using UnityEngine;

namespace TurnCard.EditorTools
{
    /// <summary>
    /// 商店 / 火堆这条线的像素素材导入设置。
    ///
    /// 覆盖目录：
    ///   Resources/Art/UI/Stage/    舞台立绘（商人 / 营火）
    ///   Resources/Art/UI/Shop/     商店界面背景
    ///   Resources/Art/UI/Rest/     火堆界面背景
    ///   Resources/Art/UI/Service/  木牌 / 价格牌 / 图标（两条流程共用）
    ///
    /// 和 RouteArtImporter 的区别只有一处：木牌和价格牌要写九宫格边，
    /// 其余（Point / 不压缩 / PPU 100 / 无 Mipmap）完全一致。
    /// </summary>
    public sealed class ServiceArtImporter : AssetPostprocessor
    {
        private const string StageFolder = "Assets/Game/Resources/Art/UI/Stage/";
        private const string ShopFolder = "Assets/Game/Resources/Art/UI/Shop/";
        private const string RestFolder = "Assets/Game/Resources/Art/UI/Rest/";
        private const string ServiceFolder = "Assets/Game/Resources/Art/UI/Service/";

        // 九宫格边按「美术像素」写，和 png 原始尺寸同一套单位。
        // plaque_title 200x56，边 12；badge_plate 64x18，边 4。
        private static Vector4 BorderFor(string path)
        {
            switch (System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant())
            {
                case "plaque_title":
                    return new Vector4(12f, 12f, 12f, 12f);
                case "badge_plate":
                    return new Vector4(4f, 4f, 4f, 4f);
                default:
                    return Vector4.zero;
            }
        }

        private void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');

            bool inFolder =
                path.StartsWith(StageFolder, StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith(ShopFolder, StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith(RestFolder, StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith(ServiceFolder, StringComparison.OrdinalIgnoreCase);

            if (!inFolder)
            {
                return;
            }

            var importer = assetImporter as TextureImporter;
            if (importer == null)
            {
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 2048;

            importer.spriteBorder = BorderFor(path);
        }
    }
}
