using System;
using UnityEngine;
using Object = UnityEngine.Object;
using static Synth.TexMapGen.RenderTextureUtil;

namespace Synth.TexMapGen
{
    /// <summary>
    /// The GPU side of the tool: turns a source texture into the maps.
    /// </summary>
    internal sealed class MapPipeline : IDisposable
    {
        const string ShaderName = "Hidden/Synth/TexMapGen/Generator";

        const int PassHeight = 0, PassBlur = 1, PassNormal = 2, PassAO = 3, PassSmooth = 4, PassMetal = 5, PassPack = 6, PassGray = 7, PassAlpha = 8;

        Material _mat;

        public bool EnsureMaterial()
        {
            if (_mat != null) return true;

            var sh = Shader.Find(ShaderName);
            if (sh == null)
            {
                Debug.LogError("SynthTexMapGen shader not found: " + ShaderName);
                return false;
            }

            _mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            return true;
        }

        public void Dispose()
        {
            if (_mat != null)
                Object.DestroyImmediate(_mat);

            _mat = null;
        }

        static RenderTexture Acquire(MapTargets t, MapKind kind)
        {
            if (t.acquire != null)
                return t.acquire(kind);

            switch (kind)
            {
                case MapKind.Height: return t.height;
                case MapKind.Normal: return t.normal;
                case MapKind.Smoothness: return t.smooth;
                case MapKind.Occlusion: return t.ao;
                case MapKind.Metallic: return t.metal;
                case MapKind.Packed: return t.packed;
                default: return null;
            }
        }

        static void Finish(MapTargets t, MapKind kind, RenderTexture rt)
        {
            if (t.finish != null)
                t.finish(kind, rt);
        }

        public void Render(Texture2D src, int w, int h, float scale, MapSettings s, OutputSettings o, MapTargets t)
        {
            var wrap = o.tileable ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;

            FilterMode previousFilter = src.filterMode;
            // Trilinear uses the mip chain, so large sources shrink cleanly. Point stays crisp for pixel art.
            src.filterMode = o.filterMode == FilterMode.Point ? FilterMode.Point : FilterMode.Trilinear;

            RenderTexture raw = null, tmp = null, height = null, tempMetal = null, alphaRT = null;

            try
            {
                raw = Temp(w, h, wrap);
                tmp = Temp(w, h, wrap);
                height = Temp(w, h, wrap);

                _mat.SetFloat("_Channel", (float)s.channel);
                _mat.SetFloat("_Contrast", s.contrast);
                _mat.SetFloat("_Brightness", s.brightness);
                _mat.SetFloat("_Invert", s.invertHeight ? 1f : 0f);

                if (o.keepAlpha)
                {
                    alphaRT = Temp(w, h, wrap);
                    Graphics.Blit(src, alphaRT, _mat, PassAlpha);
                    _mat.SetTexture("_AlphaTex", alphaRT);
                    _mat.SetFloat("_UseAlpha", 1f);
                }
                else
                {
                    _mat.SetFloat("_UseAlpha", 0f);
                }

                Graphics.Blit(src, raw, _mat, PassHeight);

                Blur(raw, height, tmp, s.heightBlur * scale);

                // Every output is requested right when its pass runs. For an export this keeps
                // only one output texture in memory at a time.
                RenderTexture rt = Acquire(t, MapKind.Height);
                if (rt != null)
                {
                    Graphics.Blit(height, rt, _mat, PassGray);
                    Finish(t, MapKind.Height, rt);
                }

                rt = Acquire(t, MapKind.Normal);
                if (rt != null)
                {
                    // Compensate for preview downscaling.
                    _mat.SetFloat("_Strength", s.normalStrength * scale);
                    _mat.SetFloat("_FlipY", o.flipY ? 1f : 0f);
                    Graphics.Blit(height, rt, _mat, PassNormal);
                    Finish(t, MapKind.Normal, rt);
                }

                rt = Acquire(t, MapKind.Smoothness);
                if (rt != null)
                {
                    SetSmoothUniforms(s, s.invertSmooth ^ o.exportAsRoughness);
                    Graphics.Blit(raw, rt, _mat, PassSmooth);
                    Finish(t, MapKind.Smoothness, rt);
                }

                rt = Acquire(t, MapKind.Occlusion);
                if (rt != null)
                {
                    RenderTexture wide = Temp(w, h, wrap);
                    try
                    {
                        Blur(height, wide, tmp, s.aoRadius * scale);
                        _mat.SetTexture("_BlurTex", wide);
                        _mat.SetFloat("_AOIntensity", s.aoIntensity);
                        Graphics.Blit(height, rt, _mat, PassAO);
                    }
                    finally
                    {
                        RenderTexture.ReleaseTemporary(wide);
                    }
                    Finish(t, MapKind.Occlusion, rt);
                }

                // Metallic: shown in the preview, and the base of the packed URP map
                RenderTexture metalOut = Acquire(t, MapKind.Metallic);
                RenderTexture packedOut = Acquire(t, MapKind.Packed);
                if (metalOut != null || packedOut != null)
                {
                    RenderTexture metalRT = metalOut;
                    if (metalRT == null)
                    {
                        tempMetal = Temp(w, h, wrap);
                        metalRT = tempMetal;
                    }

                    _mat.SetFloat("_MetalValue", s.metallicValue);
                    _mat.SetFloat("_MetalFromDetail", s.metallicFromDetail ? 1f : 0f);
                    _mat.SetFloat("_MetalThreshold", s.metallicThreshold);
                    _mat.SetFloat("_MetalSoftness", s.metallicSoftness);
                    _mat.SetFloat("_MetalInvert", s.invertMetallic ? 1f : 0f);
                    Graphics.Blit(height, metalRT, _mat, PassMetal);

                    if (packedOut != null)
                    {
                        // URP Lit reads smoothness from alpha, never roughness.
                        RenderTexture smoothForPack = Temp(w, h, wrap);
                        try
                        {
                            SetSmoothUniforms(s, s.invertSmooth);
                            Graphics.Blit(raw, smoothForPack, _mat, PassSmooth);
                            _mat.SetTexture("_SmoothTex", smoothForPack);
                            Graphics.Blit(metalRT, packedOut, _mat, PassPack);
                        }
                        finally
                        {
                            RenderTexture.ReleaseTemporary(smoothForPack);
                        }
                        Finish(t, MapKind.Packed, packedOut);
                    }

                    if (metalOut != null)
                        Finish(t, MapKind.Metallic, metalOut);
                }
            }
            finally
            {
                if (raw != null) RenderTexture.ReleaseTemporary(raw);
                if (tmp != null) RenderTexture.ReleaseTemporary(tmp);
                if (height != null) RenderTexture.ReleaseTemporary(height);
                if (tempMetal != null) RenderTexture.ReleaseTemporary(tempMetal);
                if (alphaRT != null) RenderTexture.ReleaseTemporary(alphaRT);

                src.filterMode = previousFilter;
            }
        }

        void SetSmoothUniforms(MapSettings s, bool invert)
        {
            _mat.SetFloat("_SmoothMin", s.smoothMin);
            _mat.SetFloat("_SmoothMax", s.smoothMax);
            _mat.SetFloat("_SmoothGamma", Mathf.Max(0.01f, s.smoothCurve));
            _mat.SetFloat("_SmoothInvert", invert ? 1f : 0f);
        }

        void Blur(RenderTexture src, RenderTexture dst, RenderTexture tmp, float radius)
        {
            _mat.SetFloat("_BlurRadius", radius);
            _mat.SetVector("_BlurDir", new Vector4(1, 0, 0, 0));
            Graphics.Blit(src, tmp, _mat, PassBlur);
            _mat.SetVector("_BlurDir", new Vector4(0, 1, 0, 0));
            Graphics.Blit(tmp, dst, _mat, PassBlur);
        }
    }
}
