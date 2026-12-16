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
                    // Only paths are collected (no texture is loaded), so selecting a big folder stays cheap.
                    foreach (string g in AssetDatabase.FindAssets("t:Texture2D", new[] { path }))
                        AddBatchPath(AssetDatabase.GUIDToAssetPath(g));
                }
                else if (AssetDatabase.GetMainAssetTypeAtPath(path) == typeof(Texture2D))
                {
                    AddBatchPath(path);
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

        /// <summary>How many textures Generate will process: the whole selection when several are selected, otherwise one.</summary>
        int BatchCount()
        {
            if (_source == null || _batchPaths.Count < 2) return 1;
            return _batchPathSet.Contains(AssetDatabase.GetAssetPath(_source)) ? _batchPaths.Count : 1;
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
            if (_userChangedPixelSettings) return; // the user picked a filter / compression, don't override it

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

            Texture2D tex = null;
            foreach (var o in DragAndDrop.objectReferences)
            {
                if (o is Texture2D t)
                {
                    tex = t;
                    break;
                }
            }

            if (tex == null) return;

            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            if (e.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                _source = tex;
                _dirty = true;
                _mapsReady = false;
            }
            e.Use();
        }
    }
}
