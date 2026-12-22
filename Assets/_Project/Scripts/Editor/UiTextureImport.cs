using UnityEditor;

namespace BaseGame.EditorTools
{
    /// <summary>Import settings for the pictures in UI/: sharp at any size, no mipmaps, clean see-through edges.</summary>
    internal sealed class UiTextureImport : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/_Project/UI/") || !assetImporter.importSettingsMissing) return;
            var importer = (TextureImporter)assetImporter;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}
