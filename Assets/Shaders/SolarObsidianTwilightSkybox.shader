Shader "SolarObsidian/TwilightSkybox"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.055, 0.075, 0.155, 1)
        _MidColor ("Mid Sky Color", Color) = (0.145, 0.135, 0.265, 1)
        _HorizonColor ("Horizon Plum", Color) = (0.38, 0.21, 0.34, 1)
        _GlowColor ("Sunset Glow", Color) = (0.86, 0.50, 0.27, 1)
        _GroundColor ("Abyss Below", Color) = (0.04, 0.048, 0.085, 1)
        _SunDir ("Sun Direction", Vector) = (0.55, 0.30, 0.78, 0)
        [HDR] _SunColor ("Sun Core Color", Color) = (2.4, 1.5, 0.72, 1)
        _SunSize ("Sun Angular Size", Range(0.02, 0.25)) = 0.085
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ZenithColor;
                float4 _MidColor;
                float4 _HorizonColor;
                float4 _GlowColor;
                float4 _GroundColor;
                float4 _SunDir;
                float4 _SunColor;
                float _SunSize;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float h = d.y;

                // Stepped stylized twilight gradient
                half3 sky = _GroundColor.rgb;
                if (h >= 0.0)
                {
                    float t1 = smoothstep(0.0, 0.16, h);
                    float t2 = smoothstep(0.08, 0.38, h);
                    float t3 = smoothstep(0.30, 0.85, h);
                    sky = lerp(_GlowColor.rgb * 0.85, _HorizonColor.rgb, t1);
                    sky = lerp(sky, _MidColor.rgb, t2);
                    sky = lerp(sky, _ZenithColor.rgb, t3);
                }
                else
                {
                    sky = lerp(_HorizonColor.rgb * 0.65, _GroundColor.rgb, smoothstep(0.0, -0.55, h));
                }

                // Stylized eclipse sun disc + halo ring
                float3 sunDir = normalize(_SunDir.xyz);
                float sDot = dot(d, sunDir);
                float sunDisc = smoothstep(1.0 - _SunSize * 0.08, 1.0 - _SunSize * 0.068, sDot);
                float eclipseCut = smoothstep(1.0 - _SunSize * 0.056, 1.0 - _SunSize * 0.048, dot(d, normalize(sunDir + float3(0, 0.014, 0))));
                float halo = pow(saturate(sDot), 18.0) * 0.55;
                float ring = smoothstep(0.008, 0.001, abs(acos(clamp(sDot, -1.0, 1.0)) - _SunSize * 3.1));

                sky += _GlowColor.rgb * halo;
                sky += _SunColor.rgb * (sunDisc * (1.0 - eclipseCut * 0.82) + ring * 0.38);

                // Subtle zenith stars
                if (h > 0.16)
                {
                    float2 starUV = floor(d.xz / (h + 0.15) * 95.0);
                    float st = Hash21(starUV);
                    if (st > 0.992)
                    {
                        float tw = smoothstep(0.16, 0.55, h);
                        sky += half3(0.75, 0.85, 1.0) * tw * 0.75;
                    }
                }

                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }
}
