Shader "Sunbreak/GoldenHourSky"
{
    Properties
    {
        _ZenithColor ("Zenith Blue", Color) = (0.31, 0.50, 0.72, 1)
        _MidColor ("Mid Cerulean", Color) = (0.58, 0.72, 0.82, 1)
        _HorizonColor ("Horizon Apricot", Color) = (0.95, 0.83, 0.68, 1)
        _LowerMist ("Valley Mist Below", Color) = (0.76, 0.78, 0.82, 1)
        _SunDir ("Sun Direction", Vector) = (-0.52, 0.34, 0.78, 0)
        [HDR] _SunColor ("Sun Disc Color", Color) = (2.1, 1.75, 1.25, 1)
        _SunGlow ("Sun Haze Color", Color) = (1.0, 0.82, 0.58, 1)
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
                float4 _LowerMist;
                float4 _SunDir;
                float4 _SunColor;
                float4 _SunGlow;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings Vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.dir = v.positionOS.xyz; return o; }

            float CloudNoise(float2 p)
            {
                float c = sin(p.x * 1.4 + cos(p.y * 1.1)) * 0.5 + 0.5;
                c = c * 0.65 + (sin(p.x * 3.1 - p.y * 2.2) * 0.5 + 0.5) * 0.35;
                return c;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float h = d.y;
                half3 sky;
                if (h >= 0.0)
                {
                    sky = lerp(_HorizonColor.rgb, _MidColor.rgb, smoothstep(0.0, 0.24, h));
                    sky = lerp(sky, _ZenithColor.rgb, smoothstep(0.18, 0.72, h));
                    // Soft sunlit wispy painted clouds!
                    float2 cuv = d.xz / (h + 0.22) * 1.35 + float2(_Time.y * 0.008, 0.0);
                    float cloud = smoothstep(0.56, 0.86, CloudNoise(cuv)) * smoothstep(0.02, 0.16, h) * (1.0 - smoothstep(0.45, 0.85, h));
                    sky = lerp(sky, half3(1.0, 0.94, 0.84), cloud * 0.58);
                }
                else
                {
                    // Layered sunlit Mediterranean sea-of-clouds valley below the sky-citadel!
                    float depth = saturate(-h * 2.2);
                    float2 luv = d.xz / (-h + 0.28) * 1.15 + float2(_Time.y * 0.005, 0.0);
                    float billow = CloudNoise(luv) * 0.6 + CloudNoise(luv * 2.3 + float2(1.7, 3.1)) * 0.4;
                    half3 valleyBlue = lerp(_LowerMist.rgb * 0.88, half3(0.36, 0.50, 0.68), depth);
                    half3 cloudTop = lerp(half3(0.96, 0.86, 0.72), half3(0.84, 0.89, 0.94), depth * 0.65);
                    half3 cloudMix = lerp(valleyBlue, cloudTop, smoothstep(0.30, 0.76, billow));
                    sky = lerp(_HorizonColor.rgb, cloudMix, smoothstep(0.0, -0.18, h));
                }

                float3 sd = normalize(_SunDir.xyz);
                float sDot = dot(d, sd);
                float sunHalo = pow(saturate(sDot), 7.0) * 0.42;
                float sunTight = pow(saturate(sDot), 42.0) * 0.55;
                float disc = smoothstep(0.9965, 0.9985, sDot);
                sky += _SunGlow.rgb * (sunHalo + sunTight) + _SunColor.rgb * disc;

                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }
}
