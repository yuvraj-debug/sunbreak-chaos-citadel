Shader "Sunbreak/BannerCloth"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _BaseMap ("Banner Texture", 2D) = "white" {}
        _ShadowColor ("Shadow Color", Color) = (0.36, 0.34, 0.44, 1)
        _WindSpeed ("Wind Speed", Range(0, 8)) = 3.2
        _WindAmp ("Wind Amplitude", Range(0, 0.6)) = 0.22
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Cull Off ZWrite On

        Pass
        {
            Name "ClothForward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _BaseMap_ST;
                float4 _ShadowColor;
                float _WindSpeed;
                float _WindAmp;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 posWS : TEXCOORD0; float3 normWS : TEXCOORD1; float2 uv : TEXCOORD2; float fogCoord : TEXCOORD3; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                // Bottom edge waves more than pinned top bar (uv.y = 1 pinned!)
                float weight = saturate(1.0 - v.uv.y);
                weight = weight * weight;
                float t = _Time.y * _WindSpeed;
                float flutter = sin(t + v.positionOS.y * 1.4 + v.positionOS.x * 2.1) * _WindAmp * weight;
                float ripple = cos(t * 1.7 + v.positionOS.y * 2.8) * (_WindAmp * 0.35) * weight;
                v.positionOS.z += flutter + ripple;
                v.positionOS.x += ripple * 0.4;

                VertexPositionInputs pi = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pi.positionCS;
                o.posWS = pi.positionWS;
                o.normWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fogCoord = ComputeFogFactor(pi.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                Light sun = GetMainLight();
                float wrap = abs(dot(normalize(i.normWS), sun.direction)) * 0.65 + 0.35;
                half3 col = lerp(albedo * _ShadowColor.rgb * 1.3, albedo * sun.color * 1.05, wrap);
                // Subtle warm sunlight translucency through thin crimson cloth!
                col += albedo * half3(0.28, 0.08, 0.05) * (1.0 - abs(dot(normalize(i.normWS), normalize(GetWorldSpaceViewDir(i.posWS)))));
                return half4(MixFog(col, i.fogCoord), 1.0);
            }
            ENDHLSL
        }
    }
}
