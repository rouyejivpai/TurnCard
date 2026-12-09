using System;
using UnityEditor;
using UnityEngine;

namespace TurnCard.EditorTools
{
    /// <summary>
    /// 幕 / 场牌匾素材的导入设置：
    /// 底板要是 <b>Sprite 且带九宫格边</b>（12px），否则运行时 <c>Image.Type.Sliced</c> 会把整张图
    /// 当普通贴图拉长，四角铆钉和边线就会被拉变形。
    ///
    /// 对应生成脚本：<c>Tools/ArtPipeline/ui/gen_act_badge.py</c>。
    /// </summary>
    public sealed class ActArtImporter : AssetPostprocessor
    {
        private const string Folder = "Assets/Game/Resources/Art/UI/Act/";

        /// <summary>和生成脚本里的 BORDER 保持一致。</summary>
        private const int PlaqueBorder = 12;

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

            bool isPlaque = path.EndsWith("act_plaque.png", StringComparison.OrdinalIgnoreCase);

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.spriteBorder = isPlaque
                ? new Vector4(PlaqueBorder, PlaqueBorder, PlaqueBorder, PlaqueBorder)
                : Vector4.zero;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 256;
        }
    }
}
