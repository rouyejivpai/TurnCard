using System;
using UnityEditor;
using UnityEngine;

namespace TurnCard.EditorTools
{
    /// <summary>
    /// 让选关选项的像素素材按 Sprite 导入，且保持 Point 过滤 / 不压缩。
    /// 重新跑 Tools/ArtPipeline/ui/gen_route_options.py 覆盖 PNG 后，
    /// 这套设置会自动重新应用，不会退回默认的 Texture + Bilinear。
    /// </summary>
    public sealed class RouteArtImporter : AssetPostprocessor
    {
        private const string Folder = "Assets/Game/Resources/Art/UI/Route/";

        private void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            if (!path.StartsWith(Folder, StringComparison.OrdinalIgnoreCase))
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
            importer.spriteBorder = Vector4.zero;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 512;
        }
    }
}
