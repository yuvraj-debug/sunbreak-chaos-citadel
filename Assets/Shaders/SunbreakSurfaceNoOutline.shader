Shader "Sunbreak/SurfaceNoOutline"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.85, 0.80, 0.72, 1)
        _BaseMap ("Base Map", 2D) = "white" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0, 2)) = 0.95
        _ShadowColor ("Shadow Bounce Color", Color) = (0.38, 0.48, 0.64, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.16
        _Metallic ("Metallic", Range(0, 1)) = 0.0
        [HDR] _FlashColor ("Flash Color", Color) = (1.8, 1.4, 0.9, 1)
        _FlashAmount ("Flash Amount", Range(0, 1)) = 0
        _Tiling ("UV Tiling", Vector) = (1, 1, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _BumpScale;
                float4 _ShadowColor;
                float _Smoothness;
                float _Metallic;
                float4 _FlashColor;
                float _FlashAmount;
                float4 _Tiling;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posWS : TEXCOORD0;
                float3 normWS : TEXCOORD1;
                float4 tanWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float fogCoord : TEXCOORD4;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pi = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs ni = GetVertexNormalInputs(v.normalOS, v.tangentOS);
                o.positionCS = pi.positionCS;
                o.posWS = pi.positionWS;
                o.normWS = ni.normalWS;
                o.tanWS = float4(ni.tangentWS, v.tangentOS.w);
                o.uv = v.uv * _Tiling.xy + _Tiling.zw;
                o.fogCoord = ComputeFogFactor(pi.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                float3 N = normalize(i.normWS);
                float3 T = normalize(i.tanWS.xyz);
                float3 B = normalize(cross(N, T) * i.tanWS.w);
                float3 normalWS = normalize(nTS.x * T + nTS.y * B + nTS.z * N);

                float4 sc = TransformWorldToShadowCoord(i.posWS);
                Light sun = GetMainLight(sc);
                float ndl = saturate(dot(normalWS, sun.direction));
                float att = sun.shadowAttenuation * sun.distanceAttenuation;
                float lit = smoothstep(0.02, 0.72, ndl) * att;

                half3 shBounce = lerp(half3(0.40, 0.52, 0.78), _ShadowColor.rgb * 1.38, 0.48);
                half3 sh = albedo * shBounce + half3(0.014, 0.024, 0.050);
                half3 hi = albedo * sun.color * 1.08;
                half3 col = lerp(sh, hi, lit) + SampleSH(normalWS) * albedo * 0.22;

                float3 V = normalize(GetWorldSpaceViewDir(i.posWS));
                float3 H = normalize(sun.direction + V);
                float spec = pow(saturate(dot(normalWS, H)), lerp(8.0, 88.0, _Smoothness)) * lerp(0.14, 1.2, _Metallic) * lit;
                col += lerp(sun.color, albedo * sun.color * 1.3, _Metallic) * spec * (_Smoothness + 0.12);

                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                for (uint li = 0u; li < count; ++li)
                {
                    Light al = GetAdditionalLight(li, i.posWS);
                    col += albedo * al.color * saturate(dot(normalWS, al.direction)) * al.distanceAttenuation * 0.45;
                }
                #endif

                col = lerp(col, _FlashColor.rgb, _FlashAmount);
                return half4(MixFog(col, i.fogCoord), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back
            HLSLPROGRAM
            #pragma vertex VertS
            #pragma fragment FragS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float3 _LightDirection;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings VertS(Attributes v)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, _LightDirection));
                #if UNITY_REVERSED_Z
                o.positionCS.z = min(o.positionCS.z, o.positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #else
                o.positionCS.z = max(o.positionCS.z, o.positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #endif
                return o;
            }
            half4 FragS(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
