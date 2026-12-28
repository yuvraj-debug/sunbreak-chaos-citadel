Shader "SolarObsidian/ToonSurfaceNoOutline"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.12, 0.13, 0.17, 1)
        _BaseMap ("Base Map", 2D) = "white" {}
        _ShadowTint ("Shadow Tint", Color) = (0.15, 0.18, 0.30, 1)
        _ShadowThreshold ("Shadow Threshold", Range(0, 1)) = 0.40
        _ShadowSmooth ("Shadow Smoothness", Range(0.005, 0.25)) = 0.06
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0, 2)) = 0.8
        _EmissionMap ("Emission Map", 2D) = "black" {}
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        _SpecColorCustom ("Spec Color", Color) = (1, 0.90, 0.65, 1)
        _SpecThreshold ("Spec Threshold", Range(0.5, 0.999)) = 0.93
        _SpecStrength ("Spec Strength", Range(0, 2)) = 0.22
        [HDR] _FlashColor ("Flash Color", Color) = (0.17, 0.90, 1.0, 1)
        _FlashAmount ("Flash Amount", Range(0, 1)) = 0
        _Tiling ("UV Tiling", Vector) = (1, 1, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        LOD 200

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _BaseMap_ST;
            float4 _ShadowTint;
            float _ShadowThreshold;
            float _ShadowSmooth;
            float _BumpScale;
            float4 _EmissionColor;
            float4 _SpecColorCustom;
            float _SpecThreshold;
            float _SpecStrength;
            float4 _FlashColor;
            float _FlashAmount;
            float4 _Tiling;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fog

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 tangentWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float fogCoord : TEXCOORD4;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs posInputs = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(v.normalOS, v.tangentOS);
                o.positionCS = posInputs.positionCS;
                o.positionWS = posInputs.positionWS;
                o.normalWS = normInputs.normalWS;
                o.tangentWS = float4(normInputs.tangentWS, v.tangentOS.w);
                o.uv = v.uv * _Tiling.xy + _Tiling.zw;
                o.fogCoord = ComputeFogFactor(posInputs.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                float3 N = normalize(i.normalWS);
                float3 T = normalize(i.tangentWS.xyz);
                float3 B = normalize(cross(N, T) * i.tangentWS.w);
                float3 normalWS = normalize(nTS.x * T + nTS.y * B + nTS.z * N);

                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float NdotL = dot(normalWS, mainLight.direction) * 0.5 + 0.5;
                float lit = NdotL * lerp(0.50, 1.0, mainLight.shadowAttenuation * mainLight.distanceAttenuation);
                float band = smoothstep(_ShadowThreshold - _ShadowSmooth, _ShadowThreshold + _ShadowSmooth, lit);

                half3 color = lerp(albedo * _ShadowTint.rgb * 1.2, albedo * mainLight.color * 1.12, band);
                color += albedo * SampleSH(normalWS) * 0.30;

                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                float3 halfDir = normalize(mainLight.direction + viewDir);
                float spec = smoothstep(_SpecThreshold - 0.02, _SpecThreshold + 0.02, saturate(dot(normalWS, halfDir))) * band;
                color += _SpecColorCustom.rgb * spec * _SpecStrength;

                #if defined(_ADDITIONAL_LIGHTS)
                uint addCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < addCount; ++li)
                {
                    Light addL = GetAdditionalLight(li, i.positionWS);
                    float aNdotL = saturate(dot(normalWS, addL.direction));
                    color += albedo * addL.color * smoothstep(0.05, 0.45, aNdotL) * addL.distanceAttenuation * 0.85;
                }
                #endif

                half3 emTex = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, i.uv).rgb;
                color += emTex * _EmissionColor.rgb;
                color = lerp(color, _FlashColor.rgb, _FlashAmount);
                color = MixFog(color, i.fogCoord);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back
            HLSLPROGRAM
            #pragma vertex VertShadow
            #pragma fragment FragShadow
            float3 _LightDirection;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings VertShadow(Attributes v)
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
            half4 FragShadow(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
