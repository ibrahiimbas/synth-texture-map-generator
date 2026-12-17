using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using static Synth.TexMapGen.RenderTextureUtil;

namespace Synth.TexMapGen
{
    /// <summary>Source texture handling: selection, batch paths, loading the original pixels, pixel art defaults.</summary>
    public partial class TexMapGenWindow
    {
        void RefreshBatch()
        {
            _batchPaths.Clear();
            _batchPathSet.Clear();

            foreach (string guid in Selection.assetGUIDs)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path)) continue;

                if (AssetDatabase.IsValidFolder(path))
                {
                    foreach (string g in AssetDatabase.FindAssets("t:Texture2D", new[] { path }))
                        AddBatchPath(AssetDatabase.GUIDToAssetPath(g));
                }
                else if (AssetDatabase.GetMainAssetTypeAtPath(path) == typeof(Texture2D))
                {
                    AddBatchPath(path);
                }
            }

            // Entering batch mode: point the preview at the first texture of the batch so the
            // source always belongs to the batch while in batch mode.
            if (_batchPaths.Count >= 2)
            {
                var first = AssetDatabase.LoadAssetAtPath<Texture2D>(_batchPaths[0]);
                if (first != null && first != _source)
                {
                    _source = first;
                    _dirty = true;
                    _mapsReady = false;
                }
            }
        }

        void AddBatchPath(string path)
        {
            if (_batchPaths.Count >= MaxBatch) return;
            if (string.IsNullOrEmpty(path)) return;
            if (ExportService.IsGeneratedMapName(Path.GetFileNameWithoutExtension(path))) return;
            if (!_batchPathSet.Add(path)) return; // already collected

            _batchPaths.Add(path);
        }

        /// <summary>How many textures Generate will process: the whole Project selection when several are selected, otherwise the source shown in the preview.</summary>
        int BatchCount()
        {
            return _batchPaths.Count >= 2 ? _batchPaths.Count : 1;
        }

        bool EnsurePreviewSource()
        {
            if (_source == null)
            {
                ReleaseSourceCache();
                return false;
            }

            string path = AssetDatabase.GetAssetPath(_source);
            var srcImporter = !string.IsNullOrEmpty(path) ? AssetImporter.GetAtPath(path) as TextureImporter : null;
            _sourceIsSprite = srcImporter != null && srcImporter.textureType == TextureImporterType.Sprite;

            DateTime stamp = SourceLoader.SourceStamp(path);
            bool sourceChanged = _srcOwner != _source;

            if (_srcTex != null && !sourceChanged && _srcStamp == stamp)
                return true;

            ReleaseSourceCache();
            _srcTex = SourceLoader.LoadSource(_source, out _srcOwned);
            _srcOwner = _source;
            _srcStamp = stamp;

            if (sourceChanged)
                AutoPickPixelArtDefaults(srcImporter);

            return _srcTex != null;
        }

        void ReleaseSourceCache()
        {
            if (_srcOwned && _srcTex != null)
                DestroyImmediate(_srcTex);

            _srcTex = null;
            _srcOwned = false;
            _srcOwner = null;
        }

        /// <summary>
        /// Pixel art looks like muddy with smooth filtering and block compression, so small sprites
        /// (or textures that already use Point filtering) start with Point and no compression.
        /// Normal textures keep the defaults. The user can change both afterwards.
        /// </summary>
        void AutoPickPixelArtDefaults(TextureImporter imp)
        {
            if (_srcTex == null) return;
            if (_userChangedPixelSettings) return;
            if (_batchPaths.Count >= 2) return; // batch mode: settings are user-controlled, don't auto-switch

            bool pixelArt = SourceLoader.LooksLikePixelArt(imp, _srcTex.width, _srcTex.height);

            if (pixelArt)
            {
                _o.filterMode = FilterMode.Point;
                _o.compression = OutputCompression.None;
                _autoPixelApplied = true;
                _pixelNote = "Point filter and no compression were picked because this looks like pixel art. You can change them.";
            }
            else if (_autoPixelApplied)
            {
                _o.filterMode = FilterMode.Bilinear;
                _o.compression = OutputCompression.HighQuality;
                _autoPixelApplied = false;
                _pixelNote = null;
            }
        }

        string SourceInfoLine()
        {
            if (_source == null) return "Select or drop a texture";

            Texture2D t = _srcTex != null ? _srcTex : _source;
            string path = AssetDatabase.GetAssetPath(_source);
            string ext = string.IsNullOrEmpty(path) ? "" : Path.GetExtension(path).TrimStart('.').ToUpperInvariant();

            return $"{t.width} × {t.height} px" + (ext.Length > 0 ? " · " + ext : "");
        }

        void HandleDrop(Rect r)
        {
            Event e = Event.current;
            if (e.type != EventType.DragUpdated && e.type != EventType.DragPerform) return;
            if (!r.Contains(e.mousePosition)) return;

            // Collect every texture from the drop: single textures and every texture inside dropped folders.
            var dropped = new List<string>();
            var seen = new HashSet<string>();

            foreach (var o in DragAndDrop.objectReferences)
            {
                if (o is Texture2D t)
                {
                    string p = AssetDatabase.GetAssetPath(t);
                    if (!string.IsNullOrEmpty(p) && seen.Add(p))
                        dropped.Add(p);
                }
                else if (o is DefaultAsset folder)
                {
                    string path = AssetDatabase.GetAssetPath(folder);
                    if (string.IsNullOrEmpty(path) || !AssetDatabase.IsValidFolder(path)) continue;

                    foreach (string g in AssetDatabase.FindAssets("t:Texture2D", new[] { path }))
                    {
                        string p = AssetDatabase.GUIDToAssetPath(g);
                        if (string.IsNullOrEmpty(p) || !seen.Add(p)) continue;
                        if (ExportService.IsGeneratedMapName(Path.GetFileNameWithoutExtension(p))) continue;
                        if (dropped.Count >= MaxBatch) break;
                        dropped.Add(p);
                    }
                }
            }

            if (dropped.Count == 0) return;

            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;

            if (e.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();

                // Fill the batch from the drop. Preview shows the first texture.
                _batchPaths.Clear();
                _batchPathSet.Clear();
                foreach (string p in dropped)
                {
                    if (_batchPaths.Count >= MaxBatch) break;
                    _batchPathSet.Add(p);
                    _batchPaths.Add(p);
                }

                _source = AssetDatabase.LoadAssetAtPath<Texture2D>(dropped[0]);
                _dirty = true;
                _mapsReady = false;
            }

            e.Use();
        }
    }
}
