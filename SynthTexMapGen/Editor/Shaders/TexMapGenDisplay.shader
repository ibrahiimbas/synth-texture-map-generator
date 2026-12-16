Shader "Hidden/Synth/TexMapGen/Display"
{
    // Used by the editor window to draw preview textures as raw values.
    // The built-in preview path can apply an extra linear -> sRGB conversion
    // in Linear color space projects, which made dark values look too bright.
    // Transparent pixels show a checkerboard.
    // With _Compare on, the part left of _Split shows the saved "before" texture.
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _PinTex ("Before", 2D) = "black" {}
        _Encode ("Encode to sRGB (source textures)", Float) = 0
        _Compare ("Compare", Float) = 0
        _Split ("Split", Float) = 0.5
    }

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _PinTex;
            float _Encode;
            float _Compare;
            float _Split;

            float4 frag(v2f_img i) : SV_Target
            {
                float4 c = tex2D(_MainTex, i.uv);
                if (_Compare > 0.5 && i.uv.x < _Split)
                    c = tex2D(_PinTex, i.uv);

                float3 rgb = c.rgb;

                // Color textures are sampled as linear in a Linear project, bring them back for display.
                #ifndef UNITY_COLORSPACE_GAMMA
                if (_Encode > 0.5) rgb = pow(saturate(rgb), 0.4545);
                #endif

                float2 q = floor(i.pos.xy / 8.0);
                float ck = fmod(q.x + q.y, 2.0) < 0.5 ? 0.20 : 0.28;
                rgb = lerp(float3(ck, ck, ck), rgb, c.a);

                return float4(rgb, 1.0);
            }
            ENDCG
        }
    }
}