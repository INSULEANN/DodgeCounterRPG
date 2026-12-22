using UnityEditor;
using UnityEngine;

namespace DodgeCounter.EditorTools
{
    /// <summary>
    /// First import of anything in Resources/Art: a crisp, uncompressed pixel-art sprite. Settings changed by hand
    /// afterwards are kept.
    /// </summary>
    public sealed class ArtImporter : AssetPostprocessor
    {
        private const string Folder = "Assets/Game/Resources/Art/";

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder) || !assetImporter.importSettingsMissing) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}
