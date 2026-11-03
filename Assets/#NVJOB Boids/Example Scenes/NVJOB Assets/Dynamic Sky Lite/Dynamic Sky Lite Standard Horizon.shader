// URP compatibility port of #NVJOB Dynamic Sky Lite Horizon.
// Original shader copyright (c) 2016 Unity Technologies; NVJOB (MIT licenses).
// Retains original ShaderLab shader name and property names for material compatibility.
Shader "#NVJOB/Dynamic Sky Lite (Standard)/Horizon"
{
    Properties
    {
        [Header(Top Horizon)]
        _Level1Color("Color", Color) = (0.65, 0.86, 0.63, 1)
        _Level1("Height Level", Float) = 10
        [Header(Bottom Horizon)]
        _Level0Color("Color", Color) = (0.37, 0.78, 0.92, 1)
        _Level0("Height Level", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-100" "RenderType"="Transparent" }
        Pass
        {
            Name "HorizonUnlit"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Level1Color;
                half4 _Level0Color;
                float _Level1;
                float _Level0;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float positionWSY : TEXCOORD0;
            };
            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.positionWSY = TransformObjectToWorld(IN.positionOS.xyz).y;
                return OUT;
            }
            half4 frag(Varyings IN) : SV_Target
            {
                // Defined for every height, unlike the original shader's uninitialized band.
                float t = saturate((IN.positionWSY - _Level0) / max(_Level1 - _Level0, 0.0001));
                return lerp(_Level0Color, _Level1Color, t);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
