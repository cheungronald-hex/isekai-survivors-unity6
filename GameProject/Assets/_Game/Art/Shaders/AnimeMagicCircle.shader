Shader "IsekaiSurvivors/URP/AnimeMagicCircle"
{
    Properties
    {
        [MainTexture] _MainTex ("Magic Circle Mask", 2D) = "white" {}
        [HDR] _Color ("Spell Color", Color) = (0.2, 0.85, 1.0, 1.0)
        _RotationSpeed ("Rotation Speed (rad/s)", Float) = 1.4
        _PulseSpeed ("Pulse Speed", Float) = 4.0
        _EdgeGlow ("Ring Glow", Range(0.5, 4.0)) = 1.6
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
        }

        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "MagicCircle"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            // Global runtime opacity controlled by SpellOpacityController (0.10 to 1.00)
            float _PlayerVFXOpacity;

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                float _RotationSpeed;
                float _PulseSpeed;
                float _EdgeGlow;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.color = IN.color;
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float2 centered = IN.uv - 0.5;
                float angle = _Time.y * _RotationSpeed;
                float s = sin(angle);
                float c = cos(angle);
                float2 rotatedUV = float2(
                    centered.x * c - centered.y * s,
                    centered.x * s + centered.y * c
                ) + 0.5;

                // Procedural geometric magic ring fallback combined with texture mask
                float dist = length(centered) * 2.0;
                float outerRing = smoothstep(0.98, 0.92, dist) * smoothstep(0.80, 0.86, dist);
                float innerRing = smoothstep(0.62, 0.57, dist) * smoothstep(0.48, 0.53, dist);
                float texMask = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, rotatedUV).a;
                float pattern = saturate((outerRing + innerRing * 0.75) * texMask);

                float pulse = 0.85 + 0.15 * sin(_Time.y * _PulseSpeed);
                float globalOpacity = _PlayerVFXOpacity > 0.001 ? _PlayerVFXOpacity : 1.0;

                half3 rgb = _Color.rgb * IN.color.rgb * _EdgeGlow * pulse;
                half alpha = saturate(pattern * _Color.a * IN.color.a * globalOpacity);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
