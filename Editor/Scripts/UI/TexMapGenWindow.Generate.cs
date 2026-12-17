using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using static Synth.TexMapGen.RenderTextureUtil;

namespace Synth.TexMapGen
{
    /// <summary>Generate button logic: confirmation, progress, writing files, result window.</summary>
    public partial class TexMapGenWindow
    {
        /// <summary>Asks before existing files are replaced. Returns false if the user cancels.</summary>
        bool ConfirmOverwrite(List<string> sources)
        {
            if (!_o.warnBeforeOverwrite)
                return true;

            var existing = new List<string>();
            foreach (string src in sources)
            {
                foreach (var p in ExportService.Plan(_o, src))
                    if (File.Exists(p.path)) existing.Add(p.path);

                string mat = ProjectIntegration.MaterialPath(_o, src);
                if (_o.createMaterial && mat != null && File.Exists(mat)) existing.Add(mat);
            }

            if (existing.Count == 0)
                return true;

            int choice = OverwriteDialog.Ask(existing);

            if (choice == OverwriteDialog.Cancel)
                return false;

            if (choice == OverwriteDialog.OverwriteNoAsk)
                _o.warnBeforeOverwrite = false; // until the window is reopened

            return true;
        }

        void GenerateAssets(List<string> sources)
        {
            if (sources.Count == 0 || !_pipeline.EnsureMaterial())
                return;

            if (!ExportService.AnyMapEnabled(_o))
            {
                EditorUtility.DisplayDialog("Generate", "Turn on at least one map to export.", "OK");
                return;
            }

            if (!ConfirmOverwrite(sources))
                return;

            _statMaterials = 0;
            _statSecondary = 0;
            var watch = System.Diagnostics.Stopwatch.StartNew();

            var written = new List<PlannedFile>();
            int ok = 0, failed = 0;
            bool cancelled = false;

            try
            {
                for (int i = 0; i < sources.Count; i++)
                {
                    string srcPath = sources[i];

                    if (sources.Count > 1 &&
                        EditorUtility.DisplayCancelableProgressBar("Generating maps",
                            Path.GetFileName(srcPath), (float)i / sources.Count))
                    {
                        cancelled = true;
                        break;
                    }

                    try
                    {
                        GenerateOne(srcPath, written);
                        ok++;
                    }
                    catch (Exception e)
                    {
                        failed++;
                        Debug.LogError($"[Synth TexMapGen] Failed for '{srcPath}': {e.Message}");
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            if (written.Count > 0)
            {
                // Register each file with the postprocessor so it applies the import settings
                // during the initial import. Each file is imported once instead of twice.
                foreach (var f in written)
                    PendingImports.Register(f.path, f.kind, _o);

                AssetDatabase.StartAssetEditing();
                try
                {
                    foreach (var f in written)
                        AssetDatabase.ImportAsset(f.path, ImportAssetOptions.ForceUpdate);
                }
                finally
                {
                    AssetDatabase.StopAssetEditing();
                    PendingImports.Clear(); // safety: anything the postprocessor did not consume
                }

                // Files are in the AssetDatabase now with their import settings applied.
                // Apply can find every map via LoadAssetAtPath.
                AssetDatabase.StartAssetEditing();
                try
                {
                    var applied = ProjectIntegration.Apply(_o, _s, written);
                    _statMaterials = applied.Materials;
                    _statSecondary = applied.Secondary;
                }
                finally
                {
                    AssetDatabase.StopAssetEditing();
                }

                AssetDatabase.SaveAssets();
            }

            Debug.Log($"[Synth TexMapGen] Done: {ok} texture(s) generated, {failed} failed{(cancelled ? ", cancelled" : "")}.");

            if (sources.Count > 20)
                EditorUtility.UnloadUnusedAssetsImmediate(); // big batches: give the memory back

            _lastSeconds = (float)watch.Elapsed.TotalSeconds;

            ShowResult(ok, failed, cancelled, written);
        }

void ShowResult(int ok, int failed, bool cancelled, List<PlannedFile> written)
{
    var lines = new List<string>();

    if (ok > 0 && written.Count > 0)
    {
        if (ok == 1)
        {
            var names = new List<string>();
            foreach (var f in written) names.Add(ExportService.DisplayName(_o, f.kind));

            lines.Add($"{written.Count} map(s) created next to '{Path.GetFileNameWithoutExtension(written[0].sourcePath)}':");
            lines.Add(string.Join(", ", names));
        }
        else
        {
            lines.Add($"{written.Count} map(s) created for {ok} textures.");
        }
    }

    if (ok > 0) lines.Add($"Took {_lastSeconds:0.0} s.");
    if (_statMaterials > 0) lines.Add($"URP Lit material: {_statMaterials} created or updated.");
    if (_statSecondary > 0) lines.Add($"Sprite secondary textures assigned: {_statSecondary}.");
    if (failed > 0) lines.Add($"{failed} texture(s) failed. See the Console for details.");
    if (cancelled) lines.Add("The batch was cancelled before it finished.");
    if (lines.Count == 0) lines.Add("Nothing was generated.");

    bool problems = failed > 0 || cancelled;
    string title = problems ? "Finished with problems" : "Generation complete";

    bool canShow = written.Count > 0;
    string firstPath = canShow ? written[0].path : null;

    EditorApplication.delayCall += () =>
    {
        bool showInProject = ResultDialog.Display(title, lines, problems, canShow);
        if (showInProject && firstPath != null)
        {
            var first = AssetDatabase.LoadAssetAtPath<Texture2D>(firstPath);
            if (first != null)
                EditorGUIUtility.PingObject(first);
        }
    };
}

        void GenerateOne(string srcPath, List<PlannedFile> written)
        {
            var asset = AssetDatabase.LoadAssetAtPath<Texture2D>(srcPath);
            if (asset == null)
                throw new InvalidOperationException("The texture could not be loaded.");

            var plan = ExportService.Plan(_o, srcPath);
            if (plan.Count == 0)
                throw new InvalidOperationException("Texture is not an asset in the project.");

            var pathByKind = new Dictionary<MapKind, string>();
            foreach (var p in plan)
                pathByKind[p.kind] = p.path;

            var src = SourceLoader.LoadSource(asset, out bool owned);
            var alive = new List<RenderTexture>();

            try
            {
                ExportService.ComputeOutputSize(_o, src.width, src.height, out int w, out int h);

                var targets = new MapTargets
                {
                    // One output texture at a time: created when its pass runs, written and freed right after.
                    acquire = kind =>
                    {
                        if (!pathByKind.ContainsKey(kind)) return null;
                        var rt = NewOut(w, h);
                        alive.Add(rt);
                        return rt;
                    },
                    finish = (kind, rt) =>
                    {
                        try
                        {
                            ExportService.WriteMap(_o, rt, pathByKind[kind]);
                            written.Add(new PlannedFile { kind = kind, path = pathByKind[kind], sourcePath = srcPath });
                        }
                        finally
                        {
                            alive.Remove(rt);
                            if (RenderTexture.active == rt)
                                RenderTexture.active = null;
                            rt.Release();
                            DestroyImmediate(rt);
                        }
                    }
                };

                _pipeline.Render(src, w, h, w / (float)Mathf.Max(1, src.width), _s, _o, targets);
            }
            finally
            {
                foreach (var rt in alive) // only left over after an error
                {
                    if (RenderTexture.active == rt)
                        RenderTexture.active = null;
                    rt.Release();
                    DestroyImmediate(rt);
                }

                if (owned && src != null)
                    DestroyImmediate(src);
            }
        }

        void GenerateSelection()
        {
            if (_batchPaths.Count >= 2)
                GenerateAssets(new List<string>(_batchPaths));
            else if (_source != null)
                GenerateAssets(new List<string> { AssetDatabase.GetAssetPath(_source) });
        }
    }
}
