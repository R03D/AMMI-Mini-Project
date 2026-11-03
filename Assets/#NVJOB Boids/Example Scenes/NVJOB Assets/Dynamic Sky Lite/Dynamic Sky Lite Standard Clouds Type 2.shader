// URP compatibility port of #NVJOB Dynamic Sky Lite Clouds Type 2.
// Original shader copyright (c) 2016 Unity Technologies; NVJOB (MIT licenses).
// Retains original ShaderLab shader name and property names for material compatibility.
// Cloud density is an approximation of the original Built-in surface shader look.
Shader "#NVJOB/Dynamic Sky Lite (Standard)/Clouds Type 2"
{
    Properties
    {
        [Header(R Channel)]
        _TextureUvR("R Uv Scale", Float) = 1
        _IntensityR("R Intensity", Range(-10, 10)) = 1.5
        _TextureVR("R Motion Vector", Vector) = (0.9, 1, 0, 0)
        [NoScaleOffset]_TextureR("Texture R", 2D) = "white" {}
        [Header(G Channel)]
        _TextureUvG("G Uv Scale", Float) = 1
        _IntensityG("G Intensity", Range(-10, 10)) = 1.5
        _TextureVG("G Motion Vector", Vector) = (1.3, 1.2, 0, 0)
        [NoScaleOffset]_TextureG("Texture G", 2D) = "white" {}
        [Header(B Channel)]
        _TextureUvB("B Uv Scale", Float) = 1
        _IntensityB("B Intensity", Range(-10, 10)) = -0.5
        _TextureVB("B Motion Vector", Vector) = (-1, -1, 0, 0)
        [NoScaleOffset]_TextureB("Texture B", 2D) = "white" {}
        [Header(General)]
        _Color("Main Color", Color) = (1, 1, 1, 1)
        _IntensityInput("Intensity Input", Range(-20, 20)) = 1.6
        _Fluffiness("Fluffiness", Range(-1, 1)) = 0.75
        _IntensityOutput("Intensity Output", Range(-20, 20)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-90" "RenderType"="Transparent" }
        Pass
        {
            Name "CloudUnlit"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_TextureR); SAMPLER(sampler_TextureR);
            TEXTURE2D(_TextureG); SAMPLER(sampler_TextureG);
            TEXTURE2D(_TextureB); SAMPLER(sampler_TextureB);
            CBUFFER_START(UnityPerMaterial)
                float _TextureUvR;
                float _IntensityR;
                float4 _TextureVR;
                float _TextureUvG;
                float _IntensityG;
                float4 _TextureVG;
                float _TextureUvB;
                float _IntensityB;
                float4 _TextureVB;
                half4 _Color;
                float _IntensityInput;
                float _Fluffiness;
                float _IntensityOutput;
            CBUFFER_END
            // Values written by the original DynamicSkyLite MonoBehaviour.
            float _SkyShaderUvX;
            float _SkyShaderUvZ;
            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };
            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv * 1.0 - 1.0;
                return OUT;
            }
            half4 frag(Varyings IN) : SV_Target
            {
                float2 animatedR = IN.uv + float2(_SkyShaderUvX * _TextureVR.x, _SkyShaderUvZ * _TextureVR.y);
                float2 animatedG = IN.uv + float2(_SkyShaderUvX * _TextureVG.x, _SkyShaderUvZ * _TextureVG.y);
                float2 animatedB = IN.uv + float2(_SkyShaderUvX * _TextureVB.x, _SkyShaderUvZ * _TextureVB.y);
                float r = SAMPLE_TEXTURE2D(_TextureR, sampler_TextureR, animatedR * _TextureUvR).r;
                float g = SAMPLE_TEXTURE2D(_TextureG, sampler_TextureG, animatedG * _TextureUvG).g;
                float b = SAMPLE_TEXTURE2D(_TextureB, sampler_TextureB, animatedB * _TextureUvB).b;
                // Weighted cloud-density blend: negative B intensity subtracts detail.
                float noise = (r * _IntensityR + g * _IntensityG + b * _IntensityB) * max(0, _IntensityInput);
                float threshold = lerp(1.3, 0.25, saturate((_Fluffiness + 1.0) * 0.5));
                float density = smoothstep(threshold - 0.12, threshold + 0.18, noise) * max(0, _IntensityOutput);
                return half4(_Color.rgb, saturate(_Color.a * density));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
