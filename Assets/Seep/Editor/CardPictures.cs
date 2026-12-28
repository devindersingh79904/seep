using UnityEditor;
using UnityEngine;

namespace Seep.Editor
{
    /// <summary>The figures of the picture cards keep their size and stay sharp when a card is drawn small.</summary>
    internal sealed class CardPictures : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Seep/UI/Resources/Cards/")) return;
            var importer = (TextureImporter)assetImporter;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.mipMapBias = -0.6f;
            importer.filterMode = FilterMode.Trilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
