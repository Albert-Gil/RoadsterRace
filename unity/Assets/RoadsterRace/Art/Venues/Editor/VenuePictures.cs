using UnityEditor;

namespace RoadsterRace.Editor
{
    /// <summary>
    /// Import rules for the pictures written by unity/Tools/venue-bake.mjs. The venue shader works on display values, so
    /// they are read as plain numbers; the loader sets the wrapping, which the bake file records.
    /// </summary>
    public sealed class VenuePictures : AssetPostprocessor
    {
        public override uint GetVersion() => 1;

        private void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/Art/Venues/Resources/Venues/")) return;
            var picture = (TextureImporter)assetImporter;
            picture.textureType = TextureImporterType.Default;
            picture.sRGBTexture = false;
            picture.mipmapEnabled = true;
            picture.npotScale = TextureImporterNPOTScale.None;
            picture.maxTextureSize = 2048;
            picture.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
