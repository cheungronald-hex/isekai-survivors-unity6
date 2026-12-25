Shader "IsekaiSurvivors/URP/AnimeToon"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _ShadowColor ("Shadow Tint", Color) = (0.58, 0.56, 0.72, 1)
        _ShadowThreshold ("Shadow Threshold", Range(-0.5, 0.5)) = 0.05
        _ShadowSmoothness ("Shadow Smoothness", Range(0.001, 0.25)) = 0.025

        [Header(Rim Lighting)]
        _RimColor ("Rim Color", Color) = (0.65, 0.92, 1.0, 1)
        _RimPower ("Rim Power", Range(0.5, 8.0)) = 3.5
        _RimIntensity ("Rim Intensity", Range(0.0, 2.0)) = 0.45

        [Header(Emissive Mana Core)]
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)

        [Header(Inverted Hull Outline)]
        _OutlineColor ("Outline Color", Color) = (0.08, 0.07, 0.14, 1)
        _OutlineWidth ("Outline Screen Width (px)", Range(0.0, 4.0)) = 1.6
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _ShadowColor;
            half _ShadowThreshold;
            half _ShadowSmoothness;
            half4 _RimColor;
            half _RimPower;
            half _RimIntensity;
            half4 _EmissionColor;
            half4 _OutlineColor;
            float _OutlineWidth;
        CBUFFER_END
        ENDHLSL

        // Pass 1: 2-Tone Anime Cel-Shading
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _SHADOWS_SOFT

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float4 shadowCoord : TEXCOORD3;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.shadowCoord = GetShadowCoord(posInputs);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                half3 normalWS = normalize(IN.normalWS);
                half3 viewDirWS = normalize(GetWorldSpaceViewDir(IN.positionWS));

                Light mainLight = GetMainLight(IN.shadowCoord);
                half ndotl = dot(normalWS, mainLight.direction);
                half litAtten = ndotl * mainLight.shadowAttenuation;

                // Hard 2-tone cel ramp
                half toonRamp = smoothstep(_ShadowThreshold - _ShadowSmoothness, _ShadowThreshold + _ShadowSmoothness, litAtten);
                half3 shadedColor = lerp(albedo.rgb * _ShadowColor.rgb, albedo.rgb * mainLight.color, toonRamp);

                // Soft Fresnel rim lighting biased toward light side
                half fresnel = pow(1.0 - saturate(dot(normalWS, viewDirWS)), _RimPower);
                half3 rim = _RimColor.rgb * fresnel * _RimIntensity * saturate(toonRamp + 0.35);

                half3 ambient = SampleSH(normalWS) * albedo.rgb * 0.25;
                half3 finalColor = shadedColor + rim + ambient + _EmissionColor.rgb;
                return half4(finalColor, 1.0);
            }
            ENDHLSL
        }

        // Pass 2: Screen-Space Clamped Inverted-Hull Outline (1px-2px)
        Pass
        {
            Name "AnimeOutline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex VertOutline
            #pragma fragment FragOutline

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings VertOutline(Attributes IN)
            {
                Varyings OUT;
                float4 clipPos = TransformObjectToHClip(IN.positionOS.xyz);
                float3 normalVS = mul((float3x3)UNITY_MATRIX_IT_MV, IN.normalOS);
                float2 clipNormal = normalize(mul((float3x3)UNITY_MATRIX_P, normalVS).xy + 1e-5);

                // Extrude in clip space by consistent pixel width regardless of isometric distance
                float2 pixelOffset = (clipNormal * _OutlineWidth * 2.0) / _ScreenParams.xy;
                clipPos.xy += pixelOffset * clipPos.w;
                OUT.positionCS = clipPos;
                return OUT;
            }

            half4 FragOutline(Varyings IN) : SV_Target
            {
                return _OutlineColor;
            }
            ENDHLSL
        }

        // Pass 3: Shadow Caster
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }
    }
}
