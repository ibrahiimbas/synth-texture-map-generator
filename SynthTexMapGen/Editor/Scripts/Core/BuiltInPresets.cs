namespace Synth.TexMapGen
{
    /// <summary>
    /// Starting points only. They are tuned by eye for a typical source texture,
    /// not physically accurate material values.
    /// </summary>
    public static class BuiltInPresets
    {
        public class Entry
        {
            public string Name;
            public MapSettings Settings;
        }

        public static readonly Entry[] All =
        {
            new Entry { Name = "Default", Settings = new MapSettings() },

            // Medium contrast, visible surface detail
            new Entry { Name = "Wood", Settings = new MapSettings {
                heightBlur = 1f, contrast = 1.3f,
                normalStrength = 4f,
                smoothMin = 0.1f, smoothMax = 0.4f, smoothCurve = 1.2f,
                aoRadius = 8f, aoIntensity = 2f } },

            // Low height contrast, high smoothness, fully metallic
            new Entry { Name = "Metal", Settings = new MapSettings {
                heightBlur = 0.5f, contrast = 0.7f,
                normalStrength = 1.5f,
                smoothMin = 0.5f, smoothMax = 0.9f, smoothCurve = 1f,
                aoRadius = 6f, aoIntensity = 1f,
                metallicValue = 1f } },

            // High contrast, strong normal detail
            new Entry { Name = "Stone", Settings = new MapSettings {
                heightBlur = 1.5f, contrast = 1.7f,
                normalStrength = 8f,
                smoothMin = 0.05f, smoothMax = 0.35f, smoothCurve = 1.2f,
                aoRadius = 16f, aoIntensity = 3f } },

            // Slight blur, medium contrast
            new Entry { Name = "Concrete", Settings = new MapSettings {
                heightBlur = 2f, contrast = 1.2f,
                normalStrength = 3f,
                smoothMin = 0.05f, smoothMax = 0.25f, smoothCurve = 1f,
                aoRadius = 14f, aoIntensity = 2f } },

            // Controlled, soft surface transitions
            new Entry { Name = "Stylized", Settings = new MapSettings {
                heightBlur = 3f, contrast = 1f,
                normalStrength = 1.5f,
                smoothMin = 0.1f, smoothMax = 0.3f, smoothCurve = 1f,
                aoRadius = 20f, aoIntensity = 1f } },
        };
    }
}
