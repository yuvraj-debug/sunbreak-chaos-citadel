Shader "SolarObsidian/EnergyHex"
{
    Properties
    {
        [HDR] _Color ("Energy Color", Color) = (1.0, 0.36, 0.54, 1)
        _MainTex ("Hex Texture", 2D) = "white" {}
        _Opacity ("Opacity", Range(0, 1)) = 0.65
        _ScrollSpeed ("Scroll Speed", Vector) = (0.08, 0.14, 0, 0)
        _RimPower ("Rim Power", Range(0.5, 6.0)) = 2.2
        [HDR] _FlashColor ("Flash Color", Color) = (1.5, 1.4, 0.8, 1)
        _FlashAmount ("Flash Amount", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "EnergyForward"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float4 _MainTex_ST;
                float _Opacity;
                float4 _ScrollSpeed;
                float _RimPower;
                float4 _FlashColor;
                float _FlashAmount;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posWS : TEXCOORD0;
                float3 normWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pi = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pi.positionCS;
                o.posWS = pi.positionWS;
                o.normWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv + _Time.y * _ScrollSpeed.xy;
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                float3 viewDir = normalize(GetWorldSpaceViewDir(i.posWS));
                float fresnel = pow(1.0 - abs(dot(normalize(i.normWS), viewDir)), _RimPower);
                float pulse = 0.85 + 0.15 * sin(_Time.y * 5.0);
                half3 col = lerp(_Color.rgb, _FlashColor.rgb, _FlashAmount) * (0.65 + fresnel * 1.45) * pulse;
                float alpha = saturate((tex.a * 0.68 + fresnel * 0.65) * _Opacity + _FlashAmount * 0.45);
                return half4(col * (0.7 + tex.r * 0.8), alpha);
            }
            ENDHLSL
        }
    }
}
