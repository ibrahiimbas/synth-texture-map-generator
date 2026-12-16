using System;
using UnityEngine;

namespace Synth.TexMapGen
{
    /// <summary>The maps the tool can produce.</summary>
    public enum MapKind { Height, Normal, Smoothness, Occlusion, Packed, Metallic }

    /// <summary>A file that is about to be written (or was written) for one source texture.</summary>
    public class PlannedFile
    {
        public MapKind kind;
        public string path;
        public string sourcePath;
    }

    public class MapTargets
    {
        // Preview: ready made textures
        public RenderTexture height, normal, smooth, ao, metal, packed;

        // Export: one texture at a time, created right before its pass and written + freed right after
        public Func<MapKind, RenderTexture> acquire;
        public Action<MapKind, RenderTexture> finish;
    }
}
