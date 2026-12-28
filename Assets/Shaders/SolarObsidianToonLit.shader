Shader "SolarObsidian/ToonLit"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.91, 0.89, 0.84, 1)
        _BaseMap ("Base Map", 2D) = "white" {}
        _ShadowTint ("Shadow Tint", Color) = (0.18, 0.21, 0.34, 1)
        _ShadowThreshold ("Shadow Threshold", Range(0, 1)) = 0.42
        _ShadowSmooth ("Shadow Smoothness", Range(0.005, 0.25)) = 0.045
        _MidBandThreshold ("Mid Band Threshold", Range(0, 1)) = 0.72
        _MidBandStrength ("Mid Band Strength", Range(0, 1)) = 0.35
        _RimColor ("Rim Color", Color) = (0.17, 0.90, 1.0, 1)
        _RimPower ("Rim Power", Range(0.5, 8.0)) = 3.2
        _RimStrength ("Rim Strength", Range(0, 2)) = 0.55
        _SpecColorCustom ("Spec Color", Color) = (1, 0.95, 0.82, 1)
        _SpecThreshold ("Spec Threshold", Range(0.5, 0.999)) = 0.92
        _SpecStrength ("Spec Strength", Range(0, 2)) = 0.35
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0, 2)) = 0.6
        _EmissionMap ("Emission Map", 2D) = "black" {}
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        _OutlineColor ("Outline Color", Color) = (0.055, 0.067, 0.102, 1)
        _OutlineWidth ("Outline Width", Range(0, 0.08)) = 0.022
        [HDR] _FlashColor ("Flash Color", Color) = (1, 0.96, 0.82, 1)
        _FlashAmount ("Flash Amount", Range(0, 1)) = 0
        _FrozenAmount ("Frozen Amount", Range(0, 1)) = 0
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
            float _MidBandThreshold;
            float _MidBandStrength;
            float4 _RimColor;
            float _RimPower;
            float _RimStrength;
            float4 _SpecColorCustom;
            float _SpecThreshold;
            float _SpecStrength;
            float _BumpScale;
            float4 _EmissionColor;
            float4 _OutlineColor;
            float _OutlineWidth;
            float4 _FlashColor;
            float _FlashAmount;
            float _FrozenAmount;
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
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fogCoord = ComputeFogFactor(posInputs.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 baseTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                half3 albedo = baseTex * _BaseColor.rgb;

                // Tangent-space normal perturbation
                half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                float3 N = normalize(i.normalWS);
                float3 T = normalize(i.tangentWS.xyz);
                float3 B = normalize(cross(N, T) * i.tangentWS.w);
                float3 normalWS = normalize(nTS.x * T + nTS.y * B + nTS.z * N);

                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));

                // Main light + quantized toon bands
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float NdotL = dot(normalWS, mainLight.direction) * 0.5 + 0.5;
                float atten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                float litInput = NdotL * lerp(0.55, 1.0, atten);

                float band1 = smoothstep(_ShadowThreshold - _ShadowSmooth, _ShadowThreshold + _ShadowSmooth, litInput);
                float band2 = smoothstep(_MidBandThreshold - _ShadowSmooth, _MidBandThreshold + _ShadowSmooth, litInput);

                // Cool-indigo tinted shadows + warm lit band
                half3 shColor = albedo * _ShadowTint.rgb * 1.15;
                half3 midColor = albedo * lerp(_ShadowTint.rgb * 1.25, mainLight.color, 0.72);
                half3 hiColor = albedo * mainLight.color * 1.08;

                half3 color = lerp(shColor, midColor, band1);
                color = lerp(color, hiColor, band2 * _MidBandStrength);

                // Subtle spherical-harmonics ambient lift so undersides stay rich & alive
                half3 shAmbient = SampleSH(normalWS);
                color += albedo * shAmbient * 0.28;

                // Crisp cel specular pill
                float3 halfDir = normalize(mainLight.direction + viewDir);
                float NdotH = saturate(dot(normalWS, halfDir));
                float spec = smoothstep(_SpecThreshold - 0.02, _SpecThreshold + 0.02, NdotH) * band1;
                color += _SpecColorCustom.rgb * spec * _SpecStrength;

                // Additional point lights (beacons, chakram glow, flashes)
                #if defined(_ADDITIONAL_LIGHTS)
                uint addCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < addCount; ++li)
                {
                    Light addL = GetAdditionalLight(li, i.positionWS);
                    float aNdotL = saturate(dot(normalWS, addL.direction));
                    float aBand = smoothstep(0.15, 0.35, aNdotL) * addL.distanceAttenuation * addL.shadowAttenuation;
                    color += albedo * addL.color * aBand * 0.55;
                }
                #endif

                // Fresnel rim highlight
                float fresnel = pow(1.0 - saturate(dot(normalWS, viewDir)), _RimPower);
                float rimMask = smoothstep(0.35, 0.65, fresnel) * lerp(0.35, 1.0, band1);
                color += _RimColor.rgb * rimMask * _RimStrength;

                // Emission (HDR Bloom-ready)
                half3 emTex = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, i.uv).rgb;
                color += (dot(emTex, half3(1,1,1)) > 0.001 ? emTex * _EmissionColor.rgb : _EmissionColor.rgb);

                // Frost / Freeze tint
                half3 iceColor = half3(0.22, 0.85, 1.0);
                color = lerp(color, lerp(color * 0.65, iceColor, 0.55), _FrozenAmount);

                // Hit flash override
                color = lerp(color, _FlashColor.rgb, _FlashAmount);

                // Fog
                color = MixFog(color, i.fogCoord);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        // Inverted-hull dark-indigo outline pass (SRPDefaultUnlit runs natively in URP!)
        Pass
        {
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex VertOutline
            #pragma fragment FragOutline
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float fogCoord : TEXCOORD0;
            };

            Varyings VertOutline(Attributes v)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 normWS = normalize(TransformObjectToWorldNormal(v.normalOS));
                float dist = length(_WorldSpaceCameraPos - posWS);
                float width = _OutlineWidth * clamp(dist * 0.065, 0.45, 2.2);
                posWS += normWS * width;
                o.positionCS = TransformWorldToHClip(posWS);
                o.fogCoord = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 FragOutline(Varyings i) : SV_Target
            {
                half3 col = MixFog(_OutlineColor.rgb, i.fogCoord);
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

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

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex VertDepth
            #pragma fragment FragDepth

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings VertDepth(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }

            half4 FragDepth(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
