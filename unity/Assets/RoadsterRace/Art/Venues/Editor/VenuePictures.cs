using System.IO;
using UnityEditor;
using UnityEngine;

namespace RoadsterRace.Editor
{
    /// <summary>
    /// Import rules for the pictures written by unity/Tools/venue-bake.mjs. The venue shader works on display values, so
    /// they are read as plain numbers; the loader sets the wrapping, which the bake file records.
    /// </summary>
    public sealed class VenuePictures : AssetPostprocessor
    {
        public override uint GetVersion() => 4;

        private bool Ours => assetPath.Contains("/Art/Venues/Resources/Venues/");

        private void OnPreprocessTexture()
        {
            if (!Ours) return;
            var picture = (TextureImporter)assetImporter;
            picture.textureType = TextureImporterType.Default;
            picture.sRGBTexture = false;
            picture.mipmapEnabled = true;
            // Unity stores a picture with mipmaps uncompressed for iOS when a side is not a power of two (OI-33). The bake
            // keeps its own sizes, so the import enlarges such a picture to the next one. Others are not touched.
            picture.npotScale = TextureImporterNPOTScale.ToLarger;
            picture.maxTextureSize = 2048;
            picture.textureCompression = TextureImporterCompression.CompressedHQ;
        }

        /// <summary>Unity's own enlargement blurs the asphalt visibly, so an enlarged picture is filled again, bicubic.</summary>
        private void OnPostprocessTexture(Texture2D picture)
        {
            if (!Ours) return;
            ((TextureImporter)assetImporter).GetSourceTextureWidthAndHeight(out int width, out int height);
            if (picture.width <= width && picture.height <= height) return;
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            try
            {
                source.LoadImage(File.ReadAllBytes(assetPath));
                var wide = Stretch(source.GetPixels32(), width, height, picture.width);
                var pixels = Stretch(wide, height, picture.width, picture.height);
                picture.SetPixels32(pixels, 0);
                for (int mip = 1; mip < picture.mipmapCount; mip++)
                {
                    pixels = Half(pixels, Mathf.Max(1, picture.width >> mip - 1), Mathf.Max(1, picture.height >> mip - 1));
                    picture.SetPixels32(pixels, mip);
                }
                picture.Apply(false);
            }
            finally { Object.DestroyImmediate(source); }
        }

        /// <summary>The next smaller copy. Unity's own rounds down each time, which darkens the picture from far away.</summary>
        private static Color32[] Half(Color32[] from, int width, int height)
        {
            int w = Mathf.Max(1, width / 2), h = Mathf.Max(1, height / 2);
            var to = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int right = Mathf.Min(2 * x + 1, width - 1), up = Mathf.Min(2 * y + 1, height - 1) * width, down = 2 * y * width;
                    Color32 p = from[down + 2 * x], q = from[down + right], r = from[up + 2 * x], s = from[up + right];
                    to[y * w + x] = new Color32((byte)(p.r + q.r + r.r + s.r + 2 >> 2), (byte)(p.g + q.g + r.g + s.g + 2 >> 2),
                        (byte)(p.b + q.b + r.b + s.b + 2 >> 2), (byte)(p.a + q.a + r.a + s.a + 2 >> 2));
                }
            return to;
        }

        /// <summary>Stretches each row to `size` and returns the picture turned on its side, so two calls do both ways.</summary>
        private static Color32[] Stretch(Color32[] from, int width, int height, int size)
        {
            var to = new Color32[size * height];
            for (int x = 0; x < size; x++)
            {
                float at = (x + .5f) * width / size - .5f;
                int first = Mathf.FloorToInt(at) - 1;
                float t = at - first - 1;
                // Catmull-Rom weights of the four pixels around this place.
                float a = ((2 - t) * t - 1) * t / 2, b = ((3 * t - 5) * t * t + 2) / 2, c = ((4 - 3 * t) * t + 1) * t / 2;
                float d = (t - 1) * t * t / 2;
                int Column(int i) => Mathf.Clamp(first + i, 0, width - 1);
                int i0 = Column(0), i1 = Column(1), i2 = Column(2), i3 = Column(3);
                for (int y = 0; y < height; y++)
                {
                    int row = y * width;
                    Color32 p = from[row + i0], q = from[row + i1], r = from[row + i2], s = from[row + i3];
                    byte Mix(byte k, byte l, byte m, byte n) => (byte)Mathf.Clamp(a * k + b * l + c * m + d * n + .5f, 0, 255);
                    to[x * height + y] = new Color32(Mix(p.r, q.r, r.r, s.r), Mix(p.g, q.g, r.g, s.g), Mix(p.b, q.b, r.b, s.b), Mix(p.a, q.a, r.a, s.a));
                }
            }
            return to;
        }
    }
}
