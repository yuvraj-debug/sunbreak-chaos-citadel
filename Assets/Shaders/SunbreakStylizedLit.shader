Shader "Sunbreak/StylizedSunLit"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.85, 0.80, 0.72, 1)
        _BaseMap ("Base Map", 2D) = "white" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0, 2)) = 0.85
        _ShadowColor ("Shadow Bounce Color", Color) = (0.34, 0.43, 0.58, 1)
        _ShadowThreshold ("Shadow Wrap", Range(0, 1)) = 0.48
        _ShadowSoftness ("Shadow Softness", Range(0.02, 0.45)) = 0.14
        _Smoothness ("Smoothness", Range(0.0, 1.0)) = 0.25
        _Metallic ("Metallic", Range(0.0, 1.0)) = 0.0
        _RimColor ("Sun Rim Color", Color) = (1.0, 0.90, 0.72, 1)
        _RimStrength ("Rim Strength", Range(0, 1.5)) = 0.28
        _OutlineColor ("Ink Outline Color", Color) = (0.18, 0.15, 0.14, 1)
        _OutlineWidth ("Outline Width", Range(0, 0.03)) = 0.006
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        [HDR] _FlashColor ("Flash Color", Color) = (1.8, 1.5, 1.1, 1)
        _FlashAmount ("Flash Amount", Range(0, 1)) = 0
        _FrozenAmount ("Frozen Amount", Range(0, 1)) = 0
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
            float _BumpScale;
            float4 _ShadowColor;
            float _ShadowThreshold;
            float _ShadowSoftness;
            float _Smoothness;
            float _Metallic;
            float4 _RimColor;
            float _RimStrength;
            float4 _OutlineColor;
            float _OutlineWidth;
            float4 _EmissionColor;
            float4 _FlashColor;
            float _FlashAmount;
            float _FrozenAmount;
            float4 _Tiling;
        CBUFFER_END
        ENDHLSL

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

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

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

                float3 V = normalize(GetWorldSpaceViewDir(i.posWS));
                float4 shadowCoord = TransformWorldToShadowCoord(i.posWS);
                Light sun = GetMainLight(shadowCoord);

                float ndl = dot(normalWS, sun.direction) * 0.5 + 0.5;
                float shadow = sun.shadowAttenuation * sun.distanceAttenuation;
                float lit = ndl * lerp(0.38, 1.0, shadow);

                // Painterly soft-wrapped warm-vs-cool stylized daylight ramp with crisp slate-blue sky-bounce!
                float band = smoothstep(_ShadowThreshold - _ShadowSoftness, _ShadowThreshold + _ShadowSoftness, lit);
                half3 shBounce = lerp(half3(0.40, 0.52, 0.78), _ShadowColor.rgb * 1.38, 0.48);
                half3 shTerm = albedo * shBounce + half3(0.012, 0.022, 0.046);
                half3 hiTerm = albedo * sun.color * 1.08;
                // Gentle micro hemisphere lift from real sky SH
                half3 ambient = SampleSH(normalWS) * albedo * 0.24;
                half3 col = lerp(shTerm, hiTerm, band) + ambient;

                // Tactile GGX-like sheen highlight (critical for hammered bronze & ceramic!)
                float3 H = normalize(sun.direction + V);
                float ndh = saturate(dot(normalWS, H));
                float shininess = lerp(10.0, 96.0, _Smoothness);
                float spec = pow(ndh, shininess) * lerp(0.18, 1.15, _Metallic) * band * shadow;
                half3 specTint = lerp(sun.color, albedo * sun.color * 1.4, _Metallic);
                col += specTint * spec * (_Smoothness + 0.15);

                // Subtle sky-reflection fresnel sheen on bronze & edges
                float fresnel = pow(1.0 - saturate(dot(normalWS, V)), 3.6);
                col += _RimColor.rgb * fresnel * _RimStrength * lerp(0.35, 1.0, band);

                // Soft additional point lights
                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                for (uint li = 0u; li < count; ++li)
                {
                    Light al = GetAdditionalLight(li, i.posWS);
                    float aN = saturate(dot(normalWS, al.direction));
                    col += albedo * al.color * aN * al.distanceAttenuation * 0.6;
                }
                #endif

                col += _EmissionColor.rgb;
                col = lerp(col, lerp(col * 0.72, half3(0.65, 0.88, 1.0), 0.55), _FrozenAmount);
                col = lerp(col, _FlashColor.rgb, _FlashAmount);
                col = MixFog(col, i.fogCoord);
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        // Ultra-subtle hairline tinted outline (NOT thick neon cartoon!)
        Pass
        {
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front ZWrite On
            HLSLPROGRAM
            #pragma vertex VertO
            #pragma fragment FragO
            #pragma multi_compile_fog
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float fogCoord : TEXCOORD0; };
            Varyings VertO(Attributes v)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 normWS = normalize(TransformObjectToWorldNormal(v.normalOS));
                float dist = length(_WorldSpaceCameraPos - posWS);
                posWS += normWS * (_OutlineWidth * clamp(dist * 0.055, 0.45, 1.8));
                o.positionCS = TransformWorldToHClip(posWS);
                o.fogCoord = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 FragO(Varyings i) : SV_Target { return half4(MixFog(_OutlineColor.rgb, i.fogCoord), 1.0); }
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

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull Back
            HLSLPROGRAM
            #pragma vertex VertD
            #pragma fragment FragD
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings VertD(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
            half4 FragD(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
