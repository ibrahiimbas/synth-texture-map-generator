Shader "Hidden/Synth/TexMapGen/Generator"
{
    // Editor-only utility shader. Used with Graphics.Blit, so it does not depend
    // on URP/HDRP/Built-in. That is why it works for both URP 2D and URP 3D projects.
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
    }

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        CGINCLUDE
        #include "UnityCG.cginc"

        sampler2D _MainTex;
        float4 _MainTex_TexelSize;
        sampler2D _BlurTex;
        sampler2D _SmoothTex;

        float _Channel;      // 0 = luminance, 1 = R, 2 = G, 3 = B
        float _Contrast;
        float _Brightness;
        float _Invert;

        float _BlurRadius;   // in texels
        float4 _BlurDir;

        float _Strength;
        float _FlipY;

        float _AOIntensity;

        float _SmoothMin;
        float _SmoothMax;
        float _SmoothGamma;
        float _SmoothInvert;

        float _MetalValue;
        float _MetalFromDetail;
        float _MetalThreshold;
        float _MetalSoftness;
        float _MetalInvert;

        sampler2D _AlphaTex;
        float _UseAlpha;

        float OutAlpha(float2 uv)
        {
            return _UseAlpha > 0.5 ? tex2D(_AlphaTex, uv).r : 1.0;
        }

        // ---------- Pass 0: source texture -> height ----------
        float4 fragHeight(v2f_img i) : SV_Target
        {
            float3 c = tex2D(_MainTex, i.uv).rgb;

            float h;
            if (_Channel < 0.5)      h = dot(c, float3(0.2126, 0.7152, 0.0722));
            else if (_Channel < 1.5) h = c.r;
            else if (_Channel < 2.5) h = c.g;
            else                     h = c.b;

            // In a Linear color space project the texture is sampled as linear.
            // Convert back so "brightness" matches what the artist sees.
            #ifndef UNITY_COLORSPACE_GAMMA
            h = pow(saturate(h), 0.4545);
            #endif

            h = (h - 0.5) * _Contrast + 0.5 + _Brightness;
            h = saturate(h);
            h = lerp(h, 1.0 - h, _Invert);
            return float4(h, h, h, 1);
        }

        // ---------- Pass 1: separable blur ----------
        float4 fragBlur(v2f_img i) : SV_Target
        {
            float4 c0 = tex2D(_MainTex, i.uv);
            if (_BlurRadius < 0.05) return c0;

            float2 stepUV = _BlurDir.xy * _MainTex_TexelSize.xy * (_BlurRadius / 8.0);
            float4 sum = 0;
            float wsum = 0;

            [unroll]
            for (int k = -8; k <= 8; k++)
            {
                float w = exp(-2.0 * k * k / 64.0);
                sum += tex2D(_MainTex, i.uv + stepUV * k) * w;
                wsum += w;
            }
            return sum / wsum;
        }

        // ---------- Pass 2: height -> normal (Sobel) ----------
        float H(float2 uv) { return tex2D(_MainTex, uv).r; }

        float4 fragNormal(v2f_img i) : SV_Target
        {
            float2 t = _MainTex_TexelSize.xy;
            float a = H(i.uv + float2(-t.x,  t.y));
            float b = H(i.uv + float2( 0.0,  t.y));
            float c = H(i.uv + float2( t.x,  t.y));
            float d = H(i.uv + float2(-t.x,  0.0));
            float e = H(i.uv + float2( t.x,  0.0));
            float f = H(i.uv + float2(-t.x, -t.y));
            float g = H(i.uv + float2( 0.0, -t.y));
            float h = H(i.uv + float2( t.x, -t.y));

            float dx = (c + 2.0 * e + h) - (a + 2.0 * d + f);
            float dy = (a + 2.0 * b + c) - (f + 2.0 * g + h);

            float flip = lerp(1.0, -1.0, _FlipY);
            float3 n = normalize(float3(-dx * _Strength, -dy * _Strength * flip, 1.0));
            return float4(n * 0.5 + 0.5, OutAlpha(i.uv));
        }

        // ---------- Pass 3: height + wide-blurred height -> occlusion ----------
        float4 fragAO(v2f_img i) : SV_Target
        {
            float h = tex2D(_MainTex, i.uv).r;
            float b = tex2D(_BlurTex, i.uv).r;
            float ao = 1.0 - saturate((b - h) * _AOIntensity);
            return float4(ao, ao, ao, OutAlpha(i.uv));
        }

        // ---------- Pass 4: height -> smoothness ----------
        float4 fragSmooth(v2f_img i) : SV_Target
        {
            float h = tex2D(_MainTex, i.uv).r;
            h = lerp(h, 1.0 - h, _SmoothInvert);
            h = pow(saturate(h), _SmoothGamma);
            h = lerp(_SmoothMin, _SmoothMax, h);
            return float4(h, h, h, OutAlpha(i.uv));
        }

        // ---------- Pass 5: height -> metallic (constant or masked by surface detail) ----------
        float4 fragMetallic(v2f_img i) : SV_Target
        {
            float h = tex2D(_MainTex, i.uv).r;
            float mask = smoothstep(_MetalThreshold - _MetalSoftness,
                                    _MetalThreshold + _MetalSoftness + 0.0001, h);
            mask = lerp(mask, 1.0 - mask, _MetalInvert);
            float m = lerp(_MetalValue, _MetalValue * mask, _MetalFromDetail);
            return float4(m, m, m, OutAlpha(i.uv));
        }

        // ---------- Pass 6: pack metallic (RGB) + smoothness (A) for URP Lit ----------
        float4 fragPack(v2f_img i) : SV_Target
        {
            float m = tex2D(_MainTex, i.uv).r;
            float s = tex2D(_SmoothTex, i.uv).r;
            return float4(m, m, m, s);
        }

        // ---------- Pass 7: single channel -> gray (for the one-channel temp textures) ----------
        float4 fragGray(v2f_img i) : SV_Target
        {
            float v = tex2D(_MainTex, i.uv).r;
            return float4(v, v, v, OutAlpha(i.uv));
        }

        // ---------- Pass 8: source alpha -> single channel ----------
        float4 fragAlpha(v2f_img i) : SV_Target
        {
            float a = tex2D(_MainTex, i.uv).a;
            return float4(a, a, a, 1);
        }
        ENDCG

        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragHeight
        ENDCG }

        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragBlur
        ENDCG }

        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragNormal
        ENDCG }

        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragAO
        ENDCG }

        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragSmooth
        ENDCG }

        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragMetallic
        ENDCG }

        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragPack
        ENDCG }

        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragGray
        ENDCG }

        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragAlpha
        ENDCG }
    }
}