using System;

namespace Synth.TexMapGen
{
    public enum HeightChannel { Luminance, Red, Green, Blue }

    [Serializable]
    public class MapSettings
    {
        // Surface Detail (shared source for all maps)
        public HeightChannel channel = HeightChannel.Luminance;
        public float heightBlur = 1f;
        public float contrast = 1f;
        public float brightness = 0f;
        public bool invertHeight = false;

        // Normal
        public float normalStrength = 3f;

        // Smoothness / Roughness
        public float smoothMin = 0f;
        public float smoothMax = 1f;
        public float smoothCurve = 1f;
        public bool invertSmooth = false;

        // Occlusion
        public float aoRadius = 12f;
        public float aoIntensity = 2f;

        // Metallic (used for the packed URP map and the Metallic preview)
        public float metallicValue = 0f;
        public bool metallicFromDetail = false;
        public float metallicThreshold = 0.5f;
        public float metallicSoftness = 0.1f;
        public bool invertMetallic = false; // flips the mask (only used with 'Mask by detail')

        public MapSettings Clone()
        {
            return (MapSettings)MemberwiseClone(); // all fields are value types
        }
    }
}
