// NEW HORIZON — Beyond the Last Wave
// Процедурный скайбокс для DayNightCycle (URP 17, Unity 6). Без текстур, один проход.
// Все параметры выставляет DayNightCycle.cs; вручную их менять не нужно.
Shader "NewHorizon/DayNightSky"
{
    Properties
    {
        _ZenithColor     ("Zenith Color", Color) = (0.10, 0.33, 0.80, 1)
        _HorizonColor    ("Horizon Color", Color) = (0.66, 0.80, 0.95, 1)
        _GroundColor     ("Ground Color", Color) = (0.25, 0.30, 0.35, 1)
        _HorizonFalloff  ("Horizon Falloff", Range(0.1, 2.0)) = 0.5

        _GlowColor       ("Twilight Glow Color", Color) = (1, 0.5, 0.25, 1)
        _GlowStrength    ("Twilight Glow Strength", Range(0, 4)) = 0
        _GlowPower       ("Twilight Glow Spread", Range(0.5, 16)) = 3
        _GlowFalloff     ("Twilight Glow Height Falloff", Range(1, 30)) = 7

        _SunColor        ("Sun Color", Color) = (1, 0.95, 0.85, 1)
        _SunDir          ("Sun Direction", Vector) = (0, 1, 0, 0)
        _SunSize         ("Sun Size (deg)", Range(0.1, 10)) = 1.6
        _SunIntensity    ("Sun Disc Intensity", Range(0, 60)) = 14
        _SunHalo         ("Sun Halo", Range(0, 3)) = 0.6

        _MoonColor       ("Moon Color", Color) = (0.85, 0.9, 1, 1)
        _MoonDir         ("Moon Direction", Vector) = (0, -1, 0, 0)
        _MoonSize        ("Moon Size (deg)", Range(0.2, 15)) = 4
        _MoonIntensity   ("Moon Intensity", Range(0, 20)) = 3
        _MoonPhase       ("Moon Phase (0 new, 0.5 full)", Range(0, 1)) = 0.5
        _MoonVisibility  ("Moon Visibility", Range(0, 1)) = 1

        _StarsIntensity  ("Stars Intensity", Range(0, 6)) = 1.4
        _StarsScale      ("Stars Grid Scale", Range(10, 120)) = 40
        _StarsAmount     ("Stars Amount", Range(0, 0.5)) = 0.12
        _MilkyWay        ("Milky Way Intensity", Range(0, 3)) = 0.5
        _NightFactor     ("Night Factor", Range(0, 1)) = 0

        _Exposure        ("Exposure", Range(0, 4)) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Background"
            "Queue" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }
        Cull Off
        ZWrite Off

        Pass
        {
            Name "DayNightSky"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _ZenithColor;
            float4 _HorizonColor;
            float4 _GroundColor;
            float  _HorizonFalloff;

            float4 _GlowColor;
            float  _GlowStrength;
            float  _GlowPower;
            float  _GlowFalloff;

            float4 _SunColor;
            float4 _SunDir;
            float  _SunSize;
            float  _SunIntensity;
            float  _SunHalo;

            float4 _MoonColor;
            float4 _MoonDir;
            float  _MoonSize;
            float  _MoonIntensity;
            float  _MoonPhase;
            float  _MoonVisibility;

            float  _StarsIntensity;
            float  _StarsScale;
            float  _StarsAmount;
            float  _MilkyWay;
            float  _NightFactor;

            float  _Exposure;
            float4x4 _StarsMatrix; // задаётся из скрипта (SetMatrix)

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir        : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            // ---------- hash / noise ----------
            float hash21(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float hash31(float3 p3)
            {
                p3 = frac(p3 * 0.1031);
                p3 += dot(p3, p3.zyx + 31.32);
                return frac((p3.x + p3.y) * p3.z);
            }

            float vnoise3(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = hash31(i);
                float n100 = hash31(i + float3(1, 0, 0));
                float n010 = hash31(i + float3(0, 1, 0));
                float n110 = hash31(i + float3(1, 1, 0));
                float n001 = hash31(i + float3(0, 0, 1));
                float n101 = hash31(i + float3(1, 0, 1));
                float n011 = hash31(i + float3(0, 1, 1));
                float n111 = hash31(i + float3(1, 1, 1));
                return lerp(lerp(lerp(n000, n100, f.x), lerp(n010, n110, f.x), f.y),
                            lerp(lerp(n001, n101, f.x), lerp(n011, n111, f.x), f.y), f.z);
            }

            // ---------- звёзды: сетка на гранях куба (равноугольная развёртка) ----------
            float3 Stars(float3 sd, float pxCells)
            {
                float3 a = abs(sd);
                float2 uv;
                float face;
                if (a.x >= a.y && a.x >= a.z)
                {
                    uv = sd.yz / a.x;
                    face = sd.x > 0 ? 0.0 : 1.0;
                }
                else if (a.y >= a.z)
                {
                    uv = sd.xz / a.y;
                    face = sd.y > 0 ? 2.0 : 3.0;
                }
                else
                {
                    uv = sd.xy / a.z;
                    face = sd.z > 0 ? 4.0 : 5.0;
                }

                uv = atan(uv) * (4.0 / 3.14159265);
                float2 p = uv * _StarsScale;
                float2 id = floor(p);
                float2 f = frac(p) - 0.5;

                float h = hash31(float3(id, face));
                if (h > _StarsAmount) return 0;

                float3 r = float3(hash21(id + face * 17.3 + 0.7),
                                  hash21(id.yx + face * 31.1 + 1.9),
                                  hash31(float3(id.yx, face + 9.0)));

                float2 off = (r.xy - 0.5) * 0.6;
                float mag = 0.15 + 0.85 * pow(r.z, 4.0);

                float radius = 0.05 + 0.08 * mag;
                float rad = max(radius, pxCells * 0.7);
                float energy = (radius / rad);
                energy *= energy;

                float d = length(f - off);
                float s = saturate(1.0 - d / rad);
                s *= s;

                float twinkle = 0.75 + 0.25 * sin(_Time.y * (2.0 + r.x * 4.0) + r.y * 40.0);
                float3 tint = lerp(float3(0.65, 0.78, 1.0), float3(1.0, 0.82, 0.62), r.x);
                return tint * s * mag * energy * 2.5 * twinkle;
            }

            float3 MilkyWay(float3 sd)
            {
                float band = abs(dot(sd, normalize(float3(0.3, 0.8, 0.5))));
                float mask = exp(-band * band * 18.0);
                float n = vnoise3(sd * 6.0) * 0.55 + vnoise3(sd * 14.0) * 0.30 + vnoise3(sd * 32.0) * 0.15;
                float mw = mask * smoothstep(0.25, 0.9, n);
                return lerp(float3(0.35, 0.40, 0.60), float3(0.60, 0.50, 0.45), n) * mw * _MilkyWay * 0.35;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float3 sunDir = normalize(_SunDir.xyz);
                float3 moonDir = normalize(_MoonDir.xyz);
                float h = dir.y;

                // размер пикселя в клетках звёздной сетки (считаем вне ветвлений)
                float pxCells = length(fwidth(dir)) * _StarsScale * 1.3;

                // ---- базовый градиент ----
                float t = pow(saturate(h), _HorizonFalloff);
                float3 col = lerp(_HorizonColor.rgb, _ZenithColor.rgb, t);
                float below = saturate(-h * 6.0);
                col = lerp(col, _GroundColor.rgb, below * below * (3.0 - 2.0 * below));

                // ---- свечение рассвета / заката ----
                float3 sd2 = normalize(float3(sunDir.x, 0.0, sunDir.z) + 1e-5);
                float3 dd2 = normalize(float3(dir.x, 0.0, dir.z) + 1e-5);
                float az = dot(dd2, sd2);
                float heightFall = exp(-abs(h) * _GlowFalloff);
                float glow = pow(saturate(az), _GlowPower) * heightFall;
                float anti = pow(saturate(-az), 2.0) * heightFall * 0.35;
                col += _GlowColor.rgb * glow * _GlowStrength;
                col += _GlowColor.rgb * float3(0.75, 0.55, 0.9) * anti * _GlowStrength;

                // ---- солнце ----
                float cosS = dot(dir, sunDir);
                float cosR = cos(radians(_SunSize * 0.5));
                float disc = smoothstep(cosR - (1.0 - cosR) * 0.7, cosR, cosS);
                float sunMask = saturate((h + 0.015) * 40.0);
                float halo = pow(saturate(cosS), 220.0) * _SunHalo
                           + pow(saturate(cosS), 12.0) * _SunHalo * 0.12;
                col += _SunColor.rgb * (disc * _SunIntensity + halo) * sunMask;

                // ---- луна (диск + фаза + «моря») ----
                float mcos = dot(dir, moonDir);
                float mrad = tan(radians(_MoonSize * 0.5));
                float3 pj = dir / max(mcos, 1e-3) - moonDir;
                float3 mr = normalize(cross(abs(moonDir.y) > 0.98 ? float3(0, 0, 1) : float3(0, 1, 0), moonDir));
                float3 mu = cross(moonDir, mr);
                float2 q = float2(dot(pj, mr), dot(pj, mu)) / mrad;
                float r = length(q);
                float edge = fwidth(r) + 1e-4;
                float moonAlpha = saturate((1.0 - r) / edge) * step(0.1, mcos);

                float3 nrm = float3(q, sqrt(max(0.0, 1.0 - r * r)));
                float pa = _MoonPhase * 6.2831853;
                float3 L = normalize(float3(sin(pa), 0.0, -cos(pa)));
                float lit = smoothstep(-0.03, 0.18, dot(nrm, L));
                float nz = vnoise3(float3(q * 2.2, 3.7)) * 0.6 + vnoise3(float3(q * 5.5, 8.1)) * 0.4;
                float albedo = lerp(0.45, 1.0, smoothstep(0.35, 0.65, nz));
                float3 moonCol = _MoonColor.rgb * albedo * (lit + 0.025) * _MoonIntensity;

                float moonVis = _MoonVisibility;
                col = lerp(col, moonCol, moonAlpha * moonVis);

                float full = 1.0 - abs(_MoonPhase * 2.0 - 1.0);
                float moonHalo = pow(saturate(mcos), 350.0) * 0.35 + pow(saturate(mcos), 18.0) * 0.03;
                col += _MoonColor.rgb * moonHalo * (0.2 + 0.8 * full) * moonVis;

                // ---- звёзды и Млечный Путь ----
                float starVis = _NightFactor * saturate(h * 5.0 + 0.3);
                if (starVis > 0.001)
                {
                    float3 sd = mul((float3x3)_StarsMatrix, dir);
                    float3 stars = Stars(sd, pxCells) * _StarsIntensity + MilkyWay(sd);
                    col += stars * starVis * (1.0 - moonAlpha * moonVis);
                }

                return half4(col * _Exposure, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
