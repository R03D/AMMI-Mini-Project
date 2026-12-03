// Unity URP shader for the Blender glowing lily.
// Uses vertex colors baked by make_glowing_lily.py:
//   R = wind sway weight, G = petal flutter weight, B = random phase
// Put this in your Assets folder, create a Material from "Custom/GlowingLily",
// assign lily_albedo.png to Albedo and lily_emission.png to Emission,
// and TICK "Enable GPU Instancing" on the material.
Shader "Custom/GlowingLily"
{
    Properties
    {
        _BaseMap("Albedo", 2D) = "white" {}
        _Tint("Tint", Color) = (1,1,1,1)
        _EmissionMap("Emission Map", 2D) = "black" {}
        [HDR] _EmissionColor("Emission Tint", Color) = (1,1,1,1)
        _EmissionIntensity("Glow Intensity", Range(0, 20)) = 4
        _GlowPulseSpeed("Glow Pulse Speed", Range(0, 5)) = 0.8
        _GlowPulseAmount("Glow Pulse Amount", Range(0, 1)) = 0.3

        _WindDirection("Wind Direction (X, Z)", Vector) = (1, 0, 0.3, 0)
        _WindStrength("Wind Strength (meters)", Range(0, 0.5)) = 0.08
        _WindSpeed("Wind Speed", Range(0, 5)) = 1.2
        _WindScale("Wind Wave Scale", Range(0, 2)) = 0.15
        _FlutterStrength("Petal Flutter", Range(0, 0.05)) = 0.01
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);     SAMPLER(sampler_BaseMap);
            TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _Tint;
                float4 _EmissionColor;
                float  _EmissionIntensity;
                float  _GlowPulseSpeed;
                float  _GlowPulseAmount;
                float4 _WindDirection;
                float  _WindStrength;
                float  _WindSpeed;
                float  _WindScale;
                float  _FlutterStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                nointerpolation half glowPulse : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float3 posWS    = TransformObjectToWorld(IN.positionOS.xyz);
                float3 originWS = TransformObjectToWorld(float3(0, 0, 0)); // this lily's root

                float2 wdir = normalize(_WindDirection.xz + 1e-5);
                float  t    = _Time.y * _WindSpeed;
                float  wave = dot(originWS.xz, wdir) * _WindScale;   // wind travels across the field

                // main sway: gusts that lean mostly in the wind direction + a little sideways wobble
                float gust = sin(t + wave) * 0.6 + sin(t * 2.3 + wave * 1.7 + originWS.x * 0.3) * 0.3 + 0.35;
                float2 side = float2(-wdir.y, wdir.x);
                float2 bend = wdir * gust * _WindStrength
                            + side * sin(t * 1.3 + originWS.z) * 0.25 * _WindStrength;

                float w = IN.color.r;
                posWS.xz += bend * w;
                posWS.y  -= dot(bend, bend) * w * 2.0;               // keeps the stem from stretching

                // petal tip flutter
                float flutter = sin(t * 4.0 + IN.color.b * 6.2831 + originWS.x * 2.0);
                posWS.y += flutter * _FlutterStrength * IN.color.g;

                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS   = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv         = TRANSFORM_TEX(IN.uv, _BaseMap);
                float phase = originWS.x * 1.7 + originWS.z * 2.3;
                OUT.glowPulse = 1.0 + sin(_Time.y * _GlowPulseSpeed + phase) * _GlowPulseAmount;
                return OUT;
            }

            half4 frag(Varyings IN, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _Tint;

                // two-sided lighting: flip normal on back faces
                float3 n = normalize(IN.normalWS) * IS_FRONT_VFACE(facing, 1.0, -1.0);

                Light l = GetMainLight();
                half diff = saturate(dot(n, l.direction) * 0.5 + 0.5);   // soft wrap lighting
                half3 lit = albedo.rgb * (l.color * diff + SampleSH(n));

                half3 emis = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, IN.uv).rgb
                           * _EmissionColor.rgb * _EmissionIntensity * IN.glowPulse;

                return half4(lit + emis, 1);
            }
            ENDHLSL
        }
    }
}
