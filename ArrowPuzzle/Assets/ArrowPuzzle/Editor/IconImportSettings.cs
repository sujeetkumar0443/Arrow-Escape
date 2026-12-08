using UnityEditor;

namespace ArrowPuzzle.EditorTools
{
    /// <summary>The PNGs in Resources/Icons are UI sprites: sharp edges, no mipmaps, no compression artefacts.</summary>
    public class IconImportSettings : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/ArrowPuzzle/Resources/Icons/")) return;
            var t = (TextureImporter)assetImporter;
            t.textureType = TextureImporterType.Sprite;
            t.spriteImportMode = SpriteImportMode.Single;
            t.mipmapEnabled = false;
            t.alphaIsTransparency = true;
            t.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}
