using UnityEngine;
using Object = UnityEngine.Object;

namespace Synth.TexMapGen
{
    /// <summary>Small helpers for render textures.</summary>
    internal static class RenderTextureUtil
    {
        /// <summary>
        /// Intermediate textures only hold one channel (the detail image), so a
        /// single 16-bit channel uses a quarter of the memory of a full ARGBHalf.
        /// </summary>
        internal static RenderTextureFormat TempFormat()
        {
            return SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RHalf)
                ? RenderTextureFormat.RHalf
                : RenderTextureFormat.ARGBHalf;
        }

        internal static RenderTexture Temp(int w, int h, TextureWrapMode wrap)
        {
            var rt = RenderTexture.GetTemporary(w, h, 0, TempFormat(), RenderTextureReadWrite.Linear);
            rt.wrapMode = wrap;
            rt.filterMode = FilterMode.Bilinear;
            return rt;
        }

        internal static RenderTexture NewOut(int w, int h)
        {
            var rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            rt.Create();
            return rt;
        }

        internal static void Ensure(ref RenderTexture rt, int w, int h)
        {
            if (rt != null && rt.width == w && rt.height == h)
                return;

            Release(ref rt);
            rt = NewOut(w, h);
            rt.hideFlags = HideFlags.HideAndDontSave;
        }

        internal static void Release(ref RenderTexture rt)
        {
            if (rt == null)
                return;

            if (RenderTexture.active == rt)
                RenderTexture.active = null;

            rt.Release();
            Object.DestroyImmediate(rt);
            rt = null;
        }
    }
}
