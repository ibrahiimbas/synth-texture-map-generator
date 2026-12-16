Shader "Hidden/Synth/TexMapGen/Lit"
{
    // Editor-only lit preview. Renders a flat plane or a ray-marched shape
    // (sphere, cube, cylinder, capsule, torus) with the generated maps.
    // Render pipeline independent, used with Graphics.Blit.
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
    }

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;     // source texture
            sampler2D _NormalTex;
            sampler2D _SmoothTex;
            sampler2D _AOTex;
            sampler2D _MetalTex;

            float4 _LightPos;       // xy = position in view (0..1, y up), z = height
            float _LightIntensity;
            float4 _AmbSky;
            float4 _AmbEq;
            float4 _AmbGround;
            float _AmbIntensity;
            float _EnvStyle;        // 0 = gradient only, 1 = studio softboxes, 2 = sun
            float _Aspect;          // width / height of the preview texture
            float _Tiling;
            float _Shape;           // 0 plane, 1 sphere, 2 cube, 3 cylinder, 4 capsule, 5 torus
            float _RotY;            // radians
            float _RotX;            // radians
            float _SmoothIsRough;
            float _UseNormal;       // 0 = ignore the map and use a flat normal
            float _UseSmooth;       // 0 = ignore the map and use 0.5 (URP Lit default)
            float _UseAO;           // 0 = ignore the map and use 1
            float _UseMetal;        // 0 = ignore the map and use 0
            float _UseAlpha;        // 1 = the source alpha makes parts of the surface transparent
            float4 _BgColor;

            // ---------------- Environment ----------------
            float3 EnvGradient(float3 d)
            {
                return d.y >= 0.0 ? lerp(_AmbEq.rgb, _AmbSky.rgb, saturate(d.y))
                                  : lerp(_AmbEq.rgb, _AmbGround.rgb, saturate(-d.y));
            }

            // Environment seen along direction d. Lights inside it get blurrier as the surface gets rougher.
            float3 EnvSpecular(float3 d, float rough)
            {
                float3 c = EnvGradient(d);
                float expo = lerp(600.0, 5.0, rough);
                float bright = lerp(4.0, 0.7, rough);

                if (_EnvStyle > 0.5 && _EnvStyle < 1.5)
                {
                    float3 key = normalize(float3(-0.45, 0.60, 0.65));
                    float3 fill = normalize(float3(0.70, 0.15, 0.70));
                    c += float3(1.0, 0.98, 0.95) * pow(saturate(dot(d, key)), expo) * bright;
                    c += float3(0.8, 0.9, 1.0) * pow(saturate(dot(d, fill)), expo) * bright * 0.35;
                }
                else if (_EnvStyle > 1.5)
                {
                    float3 sun = normalize(float3(0.45, 0.75, 0.55));
                    c += float3(1.0, 0.92, 0.80) * pow(saturate(dot(d, sun)), expo * 2.0) * bright * 3.0;
                }
                return c;
            }

            // ---------------- Shading ----------------
            float3 Shade(float3 alb, float3 N, float sm, float ao, float mt, float3 P, float3 Lpos, float distScale)
            {
                float3 V = float3(0, 0, 1);
                float3 Lv = Lpos - P;
                float d2 = dot(Lv, Lv);
                float3 L = Lv * rsqrt(max(d2, 0.00001));
                float3 Hh = normalize(L + V);

                float att = 1.0 / (1.0 + 2.0 * d2 * distScale);
                float ndl = saturate(dot(N, L));
                float ndv = saturate(dot(N, V));

                float shin = exp2(10.0 * sm + 1.0);
                float spec = pow(saturate(dot(N, Hh)), shin) * (shin + 8.0) / 25.1327 * ndl;
                spec = min(spec, 6.0);

                float3 specCol = lerp(float3(0.04, 0.04, 0.04), alb, mt);
                float3 diffCol = alb * (1.0 - mt);

                float3 irr = EnvGradient(N) * _AmbIntensity;
                float3 R = reflect(-V, N);
                float3 envSpec = EnvSpecular(R, 1.0 - sm) * _AmbIntensity;

                float fres = pow(1.0 - ndv, 5.0);
                float3 F = specCol + (max(float3(sm, sm, sm), specCol) - specCol) * fres;

                float3 col = diffCol * (ndl * att * _LightIntensity * lerp(1.0, ao, 0.5) + irr * ao);
                col += specCol * spec * att * _LightIntensity * 0.25 * ao;
                col += F * envSpec * ao;
                return col;
            }

            // ---------------- Shapes (signed distance functions, object space) ----------------
            float Map(float3 p)
            {
                if (_Shape < 1.5)
                    return length(p) - 1.0; // sphere

                if (_Shape < 2.5)
                {
                    float3 q = abs(p) - 0.66; // rounded cube, half size 0.72
                    return length(max(q, 0.0)) + min(max(q.x, max(q.y, q.z)), 0.0) - 0.06;
                }

                if (_Shape < 3.5)
                {
                    float2 d = abs(float2(length(p.xz), p.y)) - float2(0.70, 0.70); // rounded cylinder, radius and half height 0.75
                    return min(max(d.x, d.y), 0.0) + length(max(d, 0.0)) - 0.05;
                }

                if (_Shape < 4.5)
                {
                    p.y -= clamp(p.y, -0.5, 0.5); // capsule, total half height 1.0
                    return length(p) - 0.5;
                }

                float2 q2 = float2(length(p.xz) - 0.65, p.y); // torus
                return length(q2) - 0.3;
            }

            float3 MapNormal(float3 p)
            {
                float2 e = float2(0.002, 0.0);
                float3 n = float3(Map(p + e.xyy) - Map(p - e.xyy),
                                  Map(p + e.yxy) - Map(p - e.yxy),
                                  Map(p + e.yyx) - Map(p - e.yyx));
                return normalize(n);
            }

            bool Trace(float3 ro, float3 rd, out float t)
            {
                t = 1.0;
                [loop]
                for (int i = 0; i < 72; i++)
                {
                    float d = Map(ro + rd * t);
                    if (d < 0.0015) return true;
                    t += d;
                    if (t > 5.0) break;
                }
                return false;
            }

            float3x3 RotY(float a)
            {
                float c = cos(a);
                float s = sin(a);
                return float3x3(c, 0, s,
                                0, 1, 0,
                                -s, 0, c);
            }

            float3x3 RotX(float a)
            {
                float c = cos(a);
                float s = sin(a);
                return float3x3(1, 0, 0,
                                0, c, -s,
                                0, s, c);
            }

            // ---------------- UV layouts (what a regular mesh of the shape would have) ----------------
            // Direction around the Y axis, used as the U tangent of the round shapes.
            float3 AroundTangent(float3 p)
            {
                float3 t = float3(p.z, 0.0, -p.x);
                float l = length(t);
                return l > 0.0001 ? t / l : float3(1, 0, 0);
            }

            // uv: where on the texture this point lies. T: direction of increasing U (object space).
            void ShapeMapping(float3 p, float3 n, out float2 uv, out float3 T)
            {
                float3 a = abs(n);
                uv = float2(0, 0);
                T = float3(1, 0, 0);

                if (_Shape < 1.5)
                {
                    // Sphere: wraps once around, pole to pole
                    float3 s = normalize(p);
                    uv = float2(atan2(s.x, s.z) / 6.2831853 + 0.5,
                                asin(clamp(s.y, -1.0, 1.0)) / 3.1415926 + 0.5);
                    T = AroundTangent(p);
                }
                else if (_Shape < 2.5)
                {
                    // Cube: every face shows the whole texture
                    if (a.x >= a.y && a.x >= a.z)
                    {
                        if (n.x > 0.0) { uv = float2(-p.z, p.y); T = float3(0, 0, -1); }
                        else           { uv = float2(p.z, p.y);  T = float3(0, 0, 1); }
                    }
                    else if (a.y >= a.z)
                    {
                        if (n.y > 0.0) uv = float2(p.x, -p.z);
                        else           uv = float2(p.x, p.z);
                        T = float3(1, 0, 0);
                    }
                    else
                    {
                        if (n.z > 0.0) { uv = float2(p.x, p.y);  T = float3(1, 0, 0); }
                        else           { uv = float2(-p.x, p.y); T = float3(-1, 0, 0); }
                    }
                    uv = uv / 1.44 + 0.5;
                }
                else if (_Shape < 3.5)
                {
                    // Cylinder: side wraps once, caps show the whole texture
                    if (a.y > length(n.xz))
                    {
                        if (n.y > 0.0) uv = float2(p.x, -p.z);
                        else           uv = float2(p.x, p.z);
                        T = float3(1, 0, 0);
                        uv = uv / 1.5 + 0.5;
                    }
                    else
                    {
                        uv = float2(atan2(p.x, p.z) / 6.2831853 + 0.5, p.y / 1.5 + 0.5);
                        T = AroundTangent(p);
                    }
                }
                else if (_Shape < 4.5)
                {
                    // Capsule: wraps once around, end to end
                    uv = float2(atan2(p.x, p.z) / 6.2831853 + 0.5, p.y / 2.0 + 0.5);
                    T = AroundTangent(p);
                }
                else
                {
                    // Torus: U around the ring, V around the tube
                    uv = float2(atan2(p.x, p.z) / 6.2831853 + 0.5,
                                atan2(p.y, length(p.xz) - 0.65) / 6.2831853 + 0.5);
                    T = AroundTangent(p);
                }
            }

            void SampleShape(float3 pObj, float3 nObj,
                             out float3 alb, out float alpha, out float3 nOut,
                             out float sm, out float ao, out float mt)
            {
                float2 uv;
                float3 T;
                ShapeMapping(pObj, nObj, uv, T);

                // Tangent frame from the mapping direction
                float3 Tp = T - nObj * dot(T, nObj);
                T = dot(Tp, Tp) > 0.000001 ? normalize(Tp) : float3(1, 0, 0);
                float3 B = cross(nObj, T);

                uv = saturate(uv);
                float2 tuv = _Tiling > 1.5 ? frac(uv * _Tiling) : uv;
                float4 t4 = float4(tuv, 0, 0);

                float4 c = tex2Dlod(_MainTex, t4);
                alb = c.rgb;
                alpha = c.a;

                float3 nt = float3(0, 0, 1);
                if (_UseNormal > 0.5) nt = tex2Dlod(_NormalTex, t4).rgb * 2.0 - 1.0;
                nt = normalize(nt);
                nOut = normalize(T * nt.x + B * nt.y + nObj * nt.z);

                sm = 0.5;
                if (_UseSmooth > 0.5)
                {
                    sm = tex2Dlod(_SmoothTex, t4).r;
                    sm = lerp(sm, 1.0 - sm, _SmoothIsRough);
                }

                ao = 1.0;
                if (_UseAO > 0.5) ao = tex2Dlod(_AOTex, t4).r;

                mt = 0.0;
                if (_UseMetal > 0.5) mt = tex2Dlod(_MetalTex, t4).r;
            }

            float4 frag(v2f_img i) : SV_Target
            {
                float3 col;
                float alpha = 1.0;

                if (_Shape < 0.5)
                {
                    // ---- Plane ----
                    float2 uv = i.uv;
                    float4 t4 = float4(frac(uv * _Tiling), 0, 0);

                    float4 c = tex2Dlod(_MainTex, t4);
                    float3 alb = c.rgb;
                    alpha = c.a;

                    float3 nt = float3(0, 0, 1);
                    if (_UseNormal > 0.5) nt = tex2Dlod(_NormalTex, t4).rgb * 2.0 - 1.0;
                    nt = normalize(nt);

                    float sm = 0.5;
                    if (_UseSmooth > 0.5)
                    {
                        sm = tex2Dlod(_SmoothTex, t4).r;
                        sm = lerp(sm, 1.0 - sm, _SmoothIsRough);
                    }

                    float ao = 1.0;
                    if (_UseAO > 0.5) ao = tex2Dlod(_AOTex, t4).r;

                    float mt = 0.0;
                    if (_UseMetal > 0.5) mt = tex2Dlod(_MetalTex, t4).r;

                    float3 P = float3(uv.x * _Aspect, uv.y, 0.0);
                    float3 Lpos = float3(_LightPos.x * _Aspect, _LightPos.y, _LightPos.z);
                    col = Shade(alb, nt, sm, ao, mt, P, Lpos, 1.0);
                }
                else
                {
                    // ---- 3D shape, orthographic camera looking down -Z ----
                    float2 p = (i.uv - 0.5) * 2.0 * 1.35;
                    p.x *= _Aspect;

                    float3x3 R = mul(RotX(_RotX), RotY(_RotY)); // object -> view
                    float3x3 Rt = transpose(R);                 // view -> object

                    float3 ro = mul(Rt, float3(p, 3.0));
                    float3 rd = mul(Rt, float3(0.0, 0.0, -1.0));

                    float t;
                    if (!Trace(ro, rd, t))
                        return _BgColor;

                    float3 pObj = ro + rd * t;
                    float3 nObj = MapNormal(pObj);

                    float3 alb;
                    float3 nMapped;
                    float sm;
                    float ao;
                    float mt;
                    SampleShape(pObj, nObj, alb, alpha, nMapped, sm, ao, mt);

                    float3 N = normalize(mul(R, nMapped));
                    float3 P = float3(p, 3.0 - t);

                    // Light stays outside every shape, whatever the height slider says.
                    float2 lp = (_LightPos.xy - 0.5) * 2.0 * 1.35;
                    lp.x *= _Aspect;
                    float3 Lpos = float3(lp, 1.25 + _LightPos.z * 2.0);

                    col = Shade(alb, N, sm, ao, mt, P, Lpos, 0.25);
                }

                col = saturate(col);
                #ifndef UNITY_COLORSPACE_GAMMA
                col = pow(col, 0.4545);
                #endif

                if (_UseAlpha > 0.5)
                {
                    // Checkerboard shows through transparent parts
                    float2 q = floor(i.pos.xy / 8.0);
                    float ck = fmod(q.x + q.y, 2.0) < 0.5 ? 0.20 : 0.28;
                    col = lerp(float3(ck, ck, ck), col, alpha);
                }

                return float4(col, 1);
            }
            ENDCG
        }
    }
}