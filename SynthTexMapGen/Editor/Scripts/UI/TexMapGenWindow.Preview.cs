using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using static Synth.TexMapGen.RenderTextureUtil;

namespace Synth.TexMapGen
{
    /// <summary>Preview rendering: map previews, the lit view, environment, before/after snapshots.</summary>
    public partial class TexMapGenWindow
    {
        void Tick()
        {
            // A different source texture makes the saved before image meaningless.
            if (_source != _pinSource)
            {
                _pinSource = _source;
                _pinValid = false;
                _compare = false;
            }

            if (_checkSourceStamp)
            {
                _checkSourceStamp = false;
                if (_source != null && (_srcTex == null || SourceLoader.SourceStamp(AssetDatabase.GetAssetPath(_source)) != _srcStamp))
                    _dirty = true;
            }

            if (_source == null)
            {
                _dirty = false;
                _litDirty = false;
                _mapsReady = false;
                return;
            }

            // Auto-rotation
            double now = EditorApplication.timeSinceStartup;
            if (_autoRotate && _view == PreviewView.Lit && Is3DShape && _visible && _mapsReady)
            {
                double dt = now - _lastRotTime;
                if (dt >= 1.0 / 30.0)
                {
                    _rotY = Mathf.Repeat(_rotY + _rotSpeed * (float)dt, 360f);
                    _lastRotTime = now;
                    _litDirty = true;
                }
            }
            else
            {
                _lastRotTime = now;
            }

            if (_dirty)
            {
                _dirty = false;

                if (!_pipeline.EnsureMaterial()) return;
                if (!EnsurePreviewSource()) return;

                ExportService.ComputeOutputSize(_o, _srcTex.width, _srcTex.height, out int outW, out int outH);

                float previewScale = Mathf.Min(1f, PreviewMaxSize / (float)Mathf.Max(outW, outH));
                int w = Mathf.Max(1, Mathf.RoundToInt(outW * previewScale));
                int h = Mathf.Max(1, Mathf.RoundToInt(outH * previewScale));

                // Blur radii and strength follow the resolution change, so a smaller output keeps the same look.
                float scale = previewScale * (outW / (float)Mathf.Max(1, _srcTex.width));

                Ensure(ref _pvHeight, w, h);
                Ensure(ref _pvNormal, w, h);
                Ensure(ref _pvSmooth, w, h);
                Ensure(ref _pvAO, w, h);
                Ensure(ref _pvMetal, w, h);

                EnsureLitTarget(outW, outH);

                var targets = new MapTargets
                {
                    height = _pvHeight,
                    normal = _pvNormal,
                    smooth = _pvSmooth,
                    ao = _pvAO,
                    metal = _pvMetal
                };

                _pipeline.Render(_srcTex, w, h, scale, _s, _o, targets);

                _mapsReady = true;
                _litDirty = true;
                Repaint();
            }

            if (_litDirty && _mapsReady)
            {
                _litDirty = false;

                // Shape changes between 2D and 3D resize the lit target (square for 3D, source aspect for the plane).
                // Ensure is a no-op when the size already matches, so this is cheap on drag frames.
                if (_srcTex != null)
                {
                    ExportService.ComputeOutputSize(_o, _srcTex.width, _srcTex.height, out int outW, out int outH);
                    EnsureLitTarget(outW, outH);
                }

                RenderLit();
                Repaint();
            }

            // Save the current look as the "before" image once everything is up to date.
            if (_pinRequested && _mapsReady && !_dirty && !_litDirty)
            {
                _pinRequested = false;
                CapturePin();
                Repaint();
            }
        }

        bool EnsureLitMaterial()
        {
            if (_litMat != null) return true;

            var sh = Shader.Find(LitShaderName);
            if (sh == null || !sh.isSupported)
            {
                if (!_litShaderWarned)
                {
                    _litShaderWarned = true;
                    Debug.LogError("Synth TexMapGen lit preview shader is missing or has errors: " + LitShaderName);
                }
                return false;
            }

            _litMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            return true;
        }

        /// <summary>Material that draws textures as raw values (null = fall back to the default drawing).</summary>
        Material GetDisplayMaterial()
        {
            if (_dispMat != null) return _dispMat;

            var sh = Shader.Find(DisplayShaderName);
            if (sh == null || !sh.isSupported) return null;

            _dispMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            return _dispMat;
        }

        static void SetColorVector(Material m, string name, Color c)
        {
            // SetVector keeps the raw values (SetColor may convert to linear in a Linear project).
            m.SetVector(name, new Vector4(c.r, c.g, c.b, 1f));
        }

        /// <summary>
        /// Lights the generated maps. Cheap (one pass), so dragging the light stays smooth.
        /// Only the maps that are switched on for export take part in the lighting.
        /// </summary>
        void RenderLit()
        {
            if (_pvLit == null || _srcTex == null) return;
            if (_pvNormal == null || _pvSmooth == null || _pvAO == null || _pvMetal == null) return;
            if (!EnsureLitMaterial()) return;

            var m = _litMat;

            // Sample the maps the way Unity would with the chosen filter mode.
            FilterMode mapFilter = _o.filterMode == FilterMode.Point ? FilterMode.Point : FilterMode.Bilinear;
            _pvNormal.filterMode = mapFilter;
            _pvSmooth.filterMode = mapFilter;
            _pvAO.filterMode = mapFilter;
            _pvMetal.filterMode = mapFilter;
            m.SetFloat("_UseAlpha", _o.keepAlpha ? 1f : 0f);

            m.SetTexture("_NormalTex", _pvNormal);
            m.SetTexture("_SmoothTex", _pvSmooth);
            m.SetTexture("_AOTex", _pvAO);
            m.SetTexture("_MetalTex", _pvMetal);
            m.SetFloat("_SmoothIsRough", _o.exportAsRoughness ? 1f : 0f);

            m.SetFloat("_UseNormal", UsesNormal() ? 1f : 0f);
            m.SetFloat("_UseSmooth", UsesSmooth() ? 1f : 0f);
            m.SetFloat("_UseAO", UsesAO() ? 1f : 0f);
            m.SetFloat("_UseMetal", UsesMetal() ? 1f : 0f);

            m.SetVector("_LightPos", new Vector4(_lightX, 1f - _lightY, _lightHeight, 0f));
            m.SetFloat("_LightIntensity", _lightIntensity);

            GetEnvironment(out Color sky, out Color eq, out Color ground, out float style);
            SetColorVector(m, "_AmbSky", sky);
            SetColorVector(m, "_AmbEq", eq);
            SetColorVector(m, "_AmbGround", ground);
            m.SetFloat("_AmbIntensity", _envMode == EnvMode.Dark ? 0f : _envIntensity);
            m.SetFloat("_EnvStyle", style);

            m.SetFloat("_Aspect", (float)_pvLit.width / _pvLit.height);
            m.SetFloat("_Tiling", Mathf.Clamp(_previewTiling, 1, 3));
            m.SetFloat("_Shape", (float)(int)_shape);
            m.SetFloat("_RotY", _rotY * Mathf.Deg2Rad);
            m.SetFloat("_RotX", _rotX * Mathf.Deg2Rad);
            SetColorVector(m, "_BgColor", PreviewBg);

            FilterMode previousFilter = _srcTex.filterMode;
            _srcTex.filterMode = _o.filterMode;
            try
            {
                Graphics.Blit(_srcTex, _pvLit, m, 0);
            }
            finally
            {
                _srcTex.filterMode = previousFilter;
            }
        }

        bool UsesNormal() { return _o.genNormal; }

        bool UsesSmooth() { return _o.genSmooth || _o.genPacked; } // the packed map carries smoothness too

        bool UsesAO() { return _o.genAO; }

        bool UsesMetal() { return _o.genPacked; }

        /// <summary>Colors are linear. style: 0 = gradient only, 1 = studio softboxes, 2 = sun.</summary>
        void GetEnvironment(out Color sky, out Color eq, out Color ground, out float style)
        {
            style = 0f;

            if (_envMode == EnvMode.Dark)
            {
                sky = eq = ground = Color.black;
                return;
            }

            if (_envMode == EnvMode.Scene && TryGetSceneEnvironment(out sky, out eq, out ground))
                return;

            if (_envMode == EnvMode.Sky)
            {
                sky = new Color(0.25f, 0.42f, 0.75f);
                eq = new Color(0.60f, 0.66f, 0.72f);
                ground = new Color(0.15f, 0.13f, 0.11f);
                style = 2f;
                return;
            }

            // Studio (also the fallback when the scene has no usable environment)
            sky = new Color(0.30f, 0.33f, 0.38f);
            eq = new Color(0.14f, 0.14f, 0.15f);
            ground = new Color(0.05f, 0.045f, 0.04f);
            style = 1f;
        }

        /// <summary>Reads Lighting > Environment of the currently open scene.</summary>
        bool TryGetSceneEnvironment(out Color sky, out Color eq, out Color ground)
        {
            sky = eq = ground = Color.black;

            try
            {
                bool linear = PlayerSettings.colorSpace == ColorSpace.Linear;
                var mode = RenderSettings.ambientMode;

                if (mode == UnityEngine.Rendering.AmbientMode.Flat)
                {
                    Color c = RenderSettings.ambientLight;
                    if (linear) c = c.linear;
                    sky = eq = ground = c;
                    return true;
                }

                if (mode == UnityEngine.Rendering.AmbientMode.Trilight)
                {
                    sky = RenderSettings.ambientSkyColor;
                    eq = RenderSettings.ambientEquatorColor;
                    ground = RenderSettings.ambientGroundColor;
                    if (linear)
                    {
                        sky = sky.linear;
                        eq = eq.linear;
                        ground = ground.linear;
                    }
                    return true;
                }

                // Skybox / custom: sample the ambient probe (already linear).
                var probe = RenderSettings.ambientProbe;
                var dirs = new[] { Vector3.up, Vector3.down, Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
                var cols = new Color[6];
                probe.Evaluate(dirs, cols);

                sky = cols[0];
                ground = cols[1];
                eq = (cols[2] + cols[3] + cols[4] + cols[5]) * 0.25f;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Copies every preview view into its "before" slot. Runs from Tick, outside OnGUI.</summary>
        void CapturePin()
        {
            for (int i = 0; i < _pin.Length; i++)
            {
                var view = (PreviewView)i;
                if (view == PreviewView.Source) continue;

                var current = GetViewTexture(view) as RenderTexture;
                if (current == null) continue;

                Ensure(ref _pin[i], current.width, current.height);
                Graphics.Blit(current, _pin[i]);
            }

            _pinValid = true;
            _pinSource = _source;
        }

        /// <summary>The saved before image for the current view, or null when there is nothing to compare.</summary>
        Texture CompareTexture(Texture current)
        {
            if (!_compare || !_pinValid || _view == PreviewView.Source)
                return null;

            if (_view != PreviewView.Lit && _previewTiling != 1)
                return null;

            RenderTexture pin = _pin[(int)_view];
            if (pin == null || pin.width != current.width || pin.height != current.height)
                return null;

            return pin;
        }

        void ResetLight()
        {
            _lightX = 0.35f;
            _lightY = 0.35f;
            _litDirty = true;
            Repaint();
        }

        void ResetView()
        {
            _rotY = DefaultRotY;
            _rotX = DefaultRotX;
            ResetLight();
        }

        Texture GetViewTexture()
        {
            return GetViewTexture(_view);
        }

        Texture GetViewTexture(PreviewView view)
        {
            if (_source == null) return null;

            switch (view)
            {
                case PreviewView.Lit: return _mapsReady ? _pvLit : null;
                case PreviewView.Source: return _srcTex != null ? _srcTex : _source;
                case PreviewView.Normal: return _pvNormal;
                case PreviewView.Smoothness: return _pvSmooth;
                case PreviewView.Occlusion: return _pvAO;
                case PreviewView.Metallic: return _pvMetal;
                default: return _pvHeight;
            }
        }

        string ViewTitle()
        {
            switch (_view)
            {
                case PreviewView.Lit: return "Lit preview · " + _shape;
                case PreviewView.Source: return "Source texture";
                case PreviewView.Normal: return "Normal map";
                case PreviewView.Smoothness: return _o.exportAsRoughness ? "Roughness map" : "Smoothness map";
                case PreviewView.Occlusion: return "Occlusion map";
                case PreviewView.Metallic: return "Metallic map";
                default: return "Base detail";
            }
        }

        /// <summary>The maps that currently take part in the lit preview.</summary>
        string LitMapList()
        {
            var parts = new List<string> { "texture" };
            if (UsesNormal()) parts.Add("Normal");
            if (UsesSmooth()) parts.Add(_o.exportAsRoughness ? "Roughness" : "Smoothness");
            if (UsesAO()) parts.Add("Occlusion");
            if (UsesMetal()) parts.Add("Metallic");
            return string.Join(" · ", parts);
        }
        
        /// <summary>
        /// Sizes the lit preview target. 3D shapes get a square target so they fit the view;
        /// the plane keeps the source texture's aspect ratio so the texture shows 1:1.
        /// </summary>
        void EnsureLitTarget(int outW, int outH)
        {
            int litW, litH;
            if (Is3DShape)
            {
                litW = litH = PreviewMaxSize;
            }
            else
            {
                float litScale = PreviewMaxSize / (float)Mathf.Max(outW, outH);
                litW = Mathf.Max(1, Mathf.RoundToInt(outW * litScale));
                litH = Mathf.Max(1, Mathf.RoundToInt(outH * litScale));
            }
            Ensure(ref _pvLit, litW, litH);
        }
    }
}
