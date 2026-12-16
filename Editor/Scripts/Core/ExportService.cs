using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Synth.TexMapGen
{
    /// <summary>
    /// File names, output size, writing the maps and setting their import options.
    /// </summary>
    internal static class ExportService
    {
        static readonly string[] GeneratedSuffixes = { "_Normal", "_Smoothness", "_Roughness", "_Occlusion", "_Height", "_MetallicSmoothness" };

        public static bool IsGeneratedMapName(string name)
        {
            foreach (string suffix in GeneratedSuffixes)
                if (name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        public static bool AnyMapEnabled(OutputSettings o)
        {
            return o.genNormal || o.genSmooth || o.genAO || o.genHeight || o.genPacked;
        }

        public static string MapToken(OutputSettings o, MapKind kind)
        {
            switch (kind)
            {
                case MapKind.Height: return "Height";
                case MapKind.Normal: return "Normal";
                case MapKind.Smoothness: return o.exportAsRoughness ? "Roughness" : "Smoothness";
                case MapKind.Occlusion: return "Occlusion";
                default: return "MetallicSmoothness";
            }
        }

        public static string DisplayName(OutputSettings o, MapKind kind)
        {
            switch (kind)
            {
                case MapKind.Height: return "Height";
                case MapKind.Normal: return "Normal";
                case MapKind.Smoothness: return o.exportAsRoughness ? "Roughness" : "Smoothness";
                case MapKind.Occlusion: return "Occlusion";
                default: return "Metallic + Smoothness";
            }
        }

        public static string Extension(OutputSettings o)
        {
            return o.format == OutputFormat.TGA ? ".tga" : ".png";
        }

        public static string BuildFileName(OutputSettings o, string baseName, string mapToken)
        {
            string template = string.IsNullOrWhiteSpace(o.nameTemplate) ? "{name}_{map}" : o.nameTemplate;

            if (!template.Contains("{name}")) template = "{name}_" + template;
            if (!template.Contains("{map}")) template += "_{map}";

            string result = template.Replace("{name}", baseName).Replace("{map}", mapToken);
            foreach (char c in Path.GetInvalidFileNameChars())
                result = result.Replace(c, '_');

            return result;
        }

        public static List<MapKind> EnabledKinds(OutputSettings o)
        {
            var kinds = new List<MapKind>();
            if (o.genNormal) kinds.Add(MapKind.Normal);
            if (o.genSmooth) kinds.Add(MapKind.Smoothness);
            if (o.genAO) kinds.Add(MapKind.Occlusion);
            if (o.genPacked) kinds.Add(MapKind.Packed);
            if (o.genHeight) kinds.Add(MapKind.Height);
            return kinds;
        }

        public static List<PlannedFile> Plan(OutputSettings o, string srcPath)
        {
            var list = new List<PlannedFile>();
            if (string.IsNullOrEmpty(srcPath)) return list;

            string dir = Path.GetDirectoryName(srcPath);
            string baseName = Path.GetFileNameWithoutExtension(srcPath);

            foreach (var kind in EnabledKinds(o))
            {
                string file = BuildFileName(o, baseName, MapToken(o, kind)) + Extension(o);
                list.Add(new PlannedFile
                {
                    kind = kind,
                    path = Path.Combine(dir, file).Replace('\\', '/'),
                    sourcePath = srcPath
                });
            }

            return list;
        }

        public static int FloorPowerOfTwo(int v)
        {
            int p = 1;
            while (p * 2 <= v) p *= 2;
            return p;
        }

        /// <summary>Output is never larger than the source.</summary>
        public static void ComputeOutputSize(OutputSettings o, int srcW, int srcH, out int w, out int h)
        {
            w = srcW;
            h = srcH;

            int srcMax = Mathf.Max(srcW, srcH);
            int target = o.maxSize;
            if (target > 0 && target < srcMax)
            {
                float s = target / (float)srcMax;
                w = Mathf.Max(1, Mathf.RoundToInt(srcW * s));
                h = Mathf.Max(1, Mathf.RoundToInt(srcH * s));
            }

            if (o.powerOfTwo)
            {
                w = FloorPowerOfTwo(w);
                h = FloorPowerOfTwo(h);
            }
        }

        public static void WriteMap(OutputSettings o, RenderTexture rt, string path)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = rt;

            Texture2D tex = null;
            try
            {
                tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false, true);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
            }
            finally
            {
                RenderTexture.active = prev;
            }

            byte[] bytes = o.format == OutputFormat.TGA ? tex.EncodeToTGA() : tex.EncodeToPNG();
            Object.DestroyImmediate(tex);

            File.WriteAllBytes(path, bytes);
        }

        /// <summary>
        /// Applies the tool's import settings to an importer. Called from the postprocessor
        /// during the initial import (Unity saves the importer automatically afterwards).
        /// Not called anywhere else.
        /// </summary>
        internal static void ApplyImportSettings(TextureImporter ti, OutputSettings o, MapKind kind)
        {
            bool isNormal = kind == MapKind.Normal;
            ti.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;

            if (!isNormal)
                ti.sRGBTexture = false; // Data maps should be linear.

            if (isNormal)
            {
                // Normal maps are data. The alpha channel (only kept when keepAlpha is on) is not transparency.
                ti.alphaSource = o.keepAlpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                ti.alphaIsTransparency = false;
            }
            else if (kind == MapKind.Packed)
            {
                // Smoothness lives in alpha. It is data, not transparency.
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.alphaIsTransparency = false;
            }
            else if (o.keepAlpha)
            {
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.alphaIsTransparency = o.alphaIsTransparency;
            }
            else
            {
                // No alpha to keep: don't carry a stale FromInput over from a previous import.
                ti.alphaSource = TextureImporterAlphaSource.None;
            }

            switch (o.compression)
            {
                case OutputCompression.HighQuality:
                    ti.textureCompression = TextureImporterCompression.CompressedHQ;
                    ti.crunchedCompression = false;
                    break;
                case OutputCompression.None:
                    ti.textureCompression = TextureImporterCompression.Uncompressed;
                    break;
            }

            ti.wrapMode = o.tileable ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            ti.filterMode = o.filterMode;
        }
    }
}
