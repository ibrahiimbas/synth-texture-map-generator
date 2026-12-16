using System;
using UnityEngine;

namespace Synth.TexMapGen
{
    public enum OutputFormat { PNG, TGA }
    public enum OutputCompression { HighQuality, None, UnityDefault }
    public enum SpriteMaskSource { None, Occlusion, Smoothness }

    /// <summary>
    /// Per-texture / per-project choices. Not part of presets.
    /// </summary>
    [Serializable]
    public class OutputSettings
    {
        public bool tileable = true;
        public FilterMode filterMode = FilterMode.Bilinear;

        /// <summary>Longest side of the output in pixels. 0 = same as the source. Never larger than the source.</summary>
        public int maxSize = 0;
        public bool powerOfTwo = false; // rounds down, never enlarges

        public OutputFormat format = OutputFormat.PNG;
        public OutputCompression compression = OutputCompression.HighQuality;
        public string nameTemplate = "{name}_{map}";

        public bool keepAlpha = false;           // copy the source alpha into the maps (not the packed one)
        public bool alphaIsTransparency = true;  // importer flag for those maps

        public bool warnBeforeOverwrite = true;

        // Use the maps in the project
        public bool createMaterial = false;        // URP Lit material (3D)
        public bool useSpriteSecondary = false;    // Sprite secondary textures (2D lights)
        public SpriteMaskSource spriteMask = SpriteMaskSource.None;

        public bool flipY = false;
        public bool exportAsRoughness = false;

        public bool genNormal = true;
        public bool genSmooth = true;
        public bool genAO = true;
        public bool genHeight = false;
        public bool genPacked = false; // Metallic (RGB) + Smoothness (A) for URP Lit
    }
}
