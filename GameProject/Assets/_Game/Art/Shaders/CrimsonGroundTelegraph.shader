Shader "IsekaiSurvivors/URP/CrimsonGroundTelegraph"
{
    Properties
    {
        _BaseColor ("Telegraph Crimson", Color) = (1.0, 0.165, 0.294, 0.72) // #FF2A4B
        _FillProgress ("Fill Progress", Range(0.0, 1.0)) = 0.0
        [KeywordEnum(Radial, Linear)] _Shape ("Telegraph Shape", Float) = 0
        _BorderWidth ("Border Thickness", Range(0.01, 0.15)) = 0.045
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+50" // Always render cleanly above arena floor & player magic circles
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "CrimsonTelegraph"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _SHAPE_RADIAL _SHAPE_LINEAR
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _FillProgress;
                float _BorderWidth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float insideShape = 0.0;
                float border = 0.0;
                float fillMask = 0.0;

                #if defined(_SHAPE_LINEAR)
                    insideShape = 1.0;
                    float edgeX = min(IN.uv.x, 1.0 - IN.uv.x);
                    float edgeY = min(IN.uv.y, 1.0 - IN.uv.y);
                    border = 1.0 - smoothstep(_BorderWidth, _BorderWidth + 0.01, min(edgeX, edgeY));
                    fillMask = step(IN.uv.y, _FillProgress);
                #else
                    float dist = length(IN.uv - 0.5) * 2.0;
                    insideShape = 1.0 - smoothstep(0.98, 1.0, dist);
                    border = smoothstep(1.0 - _BorderWidth * 2.0, 1.0 - _BorderWidth, dist) * insideShape;
                    fillMask = (1.0 - smoothstep(_FillProgress - 0.02, _FillProgress + 0.01, dist)) * insideShape;
                #endif

                half baseAlpha = insideShape * 0.22;
                half fillAlpha = fillMask * 0.48;
                half borderAlpha = border * 0.95;

                // Brighten edge as attack nears completion
                half urgencyBoost = lerp(1.0, 1.45, _FillProgress * _FillProgress);
                half3 rgb = _BaseColor.rgb * urgencyBoost;
                half alpha = saturate((baseAlpha + fillAlpha + borderAlpha) * _BaseColor.a);

                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
