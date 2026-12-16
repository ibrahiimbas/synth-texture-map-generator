using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Synth.TexMapGen
{
    /// <summary>Loads the original pixels of a source texture and detects pixel art.</summary>
    internal static class SourceLoader
    {
        /// <summary>
        /// Loads the original pixels from the file (png/jpg). Falls back to the imported asset
        /// for other formats. 'owned' = we created it and must destroy it.
        /// </summary>
        public static Texture2D LoadSource(Texture2D asset, out bool owned)
        {
            owned = false;
            string path = AssetDatabase.GetAssetPath(asset);

            if (!string.IsNullOrEmpty(path) && File.Exists(path))
            {
                string ext = Path.GetExtension(path).ToLowerInvariant();
                if (ext == ".png" || ext == ".jpg" || ext == ".jpeg")
                {
                    try
                    {
                        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                        bool linear = imp != null && !imp.sRGBTexture;

                        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear); // mip chain: clean downscaling
                        if (tex.LoadImage(File.ReadAllBytes(path), false))
                        {
                            tex.hideFlags = HideFlags.HideAndDontSave;
                            owned = true;
                            return tex;
                        }
                        Object.DestroyImmediate(tex);
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning("[Synth TexMapGen] Falling back to imported texture: " + e.Message);
                    }
                }
            }

            return asset;
        }

        /// <summary>Last change of the file or its import settings.</summary>
        public static DateTime SourceStamp(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return DateTime.MinValue;

            DateTime t = File.GetLastWriteTimeUtc(path);
            string meta = path + ".meta";
            if (File.Exists(meta))
            {
                DateTime m = File.GetLastWriteTimeUtc(meta);
                if (m > t) t = m;
            }
            return t;
        }

        /// <summary>
        /// Pixel art looks like muddy with smooth filtering and block compression, so small sprites
        /// (or textures that already use Point filtering) count as pixel art.
        /// </summary>
        public static bool LooksLikePixelArt(TextureImporter imp, int width, int height)
        {
            if (imp == null) return false;

            if (imp.filterMode == FilterMode.Point)
                return true;

            return imp.textureType == TextureImporterType.Sprite && Mathf.Max(width, height) <= 256;
        }
    }
}
