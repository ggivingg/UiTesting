using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UiNity.Editor
{
    /// <summary>Applies deterministic import settings only to uiNity art folders.</summary>
    public sealed class UiArtTextureImporter : AssetPostprocessor
    {
        [Serializable]
        private sealed class Provenance
        {
            public string filtering;
            public string alpha;
            public int[] nine_slice;
        }

        private void OnPreprocessTexture()
        {
            if (assetPath.IndexOf("/UiNityArt/", StringComparison.Ordinal) < 0 &&
                assetPath.IndexOf("/MainMenu/Art/", StringComparison.Ordinal) < 0) return;

            var importer = (TextureImporter)assetImporter;
            var metadataPath = assetPath + ".uinity-art.json";
            var metadata = File.Exists(metadataPath) ? JsonUtility.FromJson<Provenance>(File.ReadAllText(metadataPath)) : null;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = metadata == null || metadata.alpha != "opaque";
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = metadata != null && metadata.filtering == "point" ? FilterMode.Point : FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false;
            importer.isReadable = false;
            var borders = metadata?.nine_slice;
            if (borders != null && borders.Length == 4)
                importer.spriteBorder = new Vector4(borders[0], borders[3], borders[1], borders[2]);
        }
    }
}
