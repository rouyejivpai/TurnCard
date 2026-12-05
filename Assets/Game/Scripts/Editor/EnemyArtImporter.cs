using System;
using UnityEditor;
using UnityEngine;

namespace TurnCard.EditorTools
{
    /// <summary>
    /// 敌人卡 UI 素材（意图气泡 / 血条 / 意图图标）按 Sprite + Point + 不压缩导入。
    /// 重新跑 gen_enemy_card_art.py 覆盖 PNG 后，设置不会退回 Bilinear。
    /// </summary>
    public sealed class EnemyArtImporter : AssetPostprocessor
    {
        private static readonly string[] Folders =
        {
            "Assets/Game/Art/UI/Enemy/",
            "Assets/Game/Resources/Art/UI/enemy/",
        };

        private void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            bool match = false;
            foreach (string folder in Folders)
            {
                if (path.StartsWith(folder, StringComparison.OrdinalIgnoreCase))
                {
                    match = true;
                    break;
                }
            }

            if (!match)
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
