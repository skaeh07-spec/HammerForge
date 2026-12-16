using UnityEditor;
using UnityEngine;

namespace HammerForge.EditorTools
{
    /// Resources/Sprites 안의 PNG는 도트 그림으로 가져온다 (흐림 없이, 압축 없이)
    class PixelImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Resources/Sprites/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.filterMode = FilterMode.Point;
            ti.mipmapEnabled = false;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.alphaIsTransparency = true;
            ti.spritePixelsPerUnit = 100;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.wrapMode = assetPath.Contains("/tile_") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            if (assetPath.Contains("/frame")) ti.spriteBorder = new Vector4(3, 3, 3, 3);
            var st = new TextureImporterSettings();
            ti.ReadTextureSettings(st);
            st.spriteMeshType = SpriteMeshType.FullRect;
            ti.SetTextureSettings(st);
        }
    }
}
