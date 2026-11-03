// Copyright (c) 2016 Unity Technologies. MIT license - license_unity.txt
// #NVJOB SkyBox Two Colors. MIT license - license_nvjob.txt
// Copyright (c) 2016 #NVJOB Nicholas Veselov - https://nvjob.github.io
// SkyBox Two Colors V1.2 - https://nvjob.github.io/unity/skybox-two-colors
// You can become one of the patrons, or make a sponsorship donation - https://nvjob.github.io/patrons


Shader "#NVJOB/SkyBox/Two Colors" {


//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////


Properties{
//----------------------------------------------

[Header(Color A Settings)][Space(5)]
_ColorA("Color A", Color) = (0.0, 0.0, 0.0, 0)
_IntensityA("Intensity A", Float) = 1.1
_DirA("Direction A", Vector) = (0.18, -1.64, -0.19, 0)
[Header(Color B Settings)][Space(5)]
_ColorB("Color B", Color) = (0.0, 0.4, 0.4, 0)
_IntensityB("Intensity B", Float) = 1.1
_DirB("Direction B", Vector) = (1.42, -2.26, -0.50, 0)
[Header(Noise Mix)][Space(5)]
_NoiseScale("Noise Scale", Float) = 250
_NoiseIntensity("Noise Intensity", Float) = 1

//----------------------------------------------
}


//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" }
        Pass
        {
            Name "SkyboxTwoColorsURP"
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _ColorA, _ColorB;
                float4 _DirA, _DirB;
                float _IntensityA, _IntensityB, _NoiseScale, _NoiseIntensity;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 texcoord : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; float4 clipPos : TEXCOORD1; };
            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.direction = IN.texcoord;
                OUT.clipPos = OUT.positionCS;
                return OUT;
            }
            half4 frag(Varyings IN) : SV_Target
            {
                float2 wc = IN.clipPos.xy / max(IN.clipPos.w, 0.0001) * _NoiseScale;
                float dt = dot(float2(171.0, 231.0), wc);
                half3 noise = frac(dt / float3(103.0, 71.0, 97.0)) - 0.5;
                float3 dir = normalize(IN.direction);
                float da = dot(dir, _DirA.xyz) * (0.11 + _DirA.w) + _IntensityA;
                float db = dot(dir, _DirB.xyz) * (0.11 + _DirB.w) + _IntensityB;
                half4 col = lerp(_ColorA, _ColorB, saturate(pow(da * db, 2.0)));
                col.rgb += noise * (_NoiseIntensity / 255.0);
                return half4(col.rgb, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
