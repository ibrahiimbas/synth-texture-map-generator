using System.Collections.Generic;
using UnityEditor;

namespace Synth.TexMapGen
{
    /// <summary>
    /// Applies the tool's import settings during the initial import, so each map is
    /// imported once with the right settings instead of being imported twice.
    /// Only files registered by the tool right before an ImportAsset call are touched;
    /// every other import in the project is left alone.
    /// </summary>
    internal sealed class SynthTexMapGenPostprocessor : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!PendingImports.TryTake(assetPath, out MapKind kind, out OutputSettings settings))
                return;

            var ti = assetImporter as TextureImporter;
            if (ti == null) return;

            ExportService.ApplyImportSettings(ti, settings, kind);
        }
    }

    /// <summary>
    /// Path -> (kind, settings) for the files that are about to be imported. Consumed by
    /// the postprocessor during the same import pass. Static, so a script recompile in the
    /// middle of a big batch loses the pending entries for files not yet imported - those
    /// fall back to Unity's default settings, which is no worse than before.
    /// </summary>
    internal static class PendingImports
    {
        struct Entry
        {
            public MapKind kind;
            public OutputSettings settings;
        }

        static readonly Dictionary<string, Entry> _pending = new Dictionary<string, Entry>();

        public static void Register(string path, MapKind kind, OutputSettings o)
        {
            if (string.IsNullOrEmpty(path) || o == null) return;
            _pending[path.Replace('\\', '/')] = new Entry { kind = kind, settings = o };
        }

        public static bool TryTake(string path, out MapKind kind, out OutputSettings settings)
        {
            path = path.Replace('\\', '/');
            if (_pending.TryGetValue(path, out Entry entry))
            {
                _pending.Remove(path);
                kind = entry.kind;
                settings = entry.settings;
                return true;
            }
            kind = default;
            settings = null;
            return false;
        }

        public static void Clear() => _pending.Clear();
    }
}