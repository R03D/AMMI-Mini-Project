// Copyright (c) 2016 Unity Technologies. MIT license - license_unity.txt
// #NVJOB Water Shader - simple and fast. MIT license - license_nvjob.txt
// #NVJOB Water Shader - simple and fast V1.4.5 - https://nvjob.github.io/unity/nvjob-water-shader
// #NVJOB Nicholas Veselov - https://nvjob.github.io
// You can become one of the patrons, or make a sponsorship donation - https://nvjob.github.io/patrons


Shader "#NVJOB/Nature/Water Shader Type 2" {


//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////


Properties{
//----------------------------------------------

_Color("Main Color", Color) = (0.15,0.161,0.16,1)

_MainTex("Main Texture", 2D) = "white" {}
_Detail("Main Detail", 2D) = "gray" {}
_BumpMap("Normalmap", 2D) = "bump" {}
_BumpMapDetail("Normalmap Detail", 2D) = "bump" {}
_ParallaxMap("Heightmap", 2D) = "black" {}

_Glossiness("Smoothness", Range(0,1)) = 0.5
_Metallic("Metallic", Range(0,1)) = 0.0

_IntensityMt("Intensity Main Texture", Range(0.1, 5)) = 1
_ContrastMt("Contrast Main Texture", Range(-0.5, 3)) = 1
_MainDetailScale("Main Detail Uv", Range(0.001, 10)) = 1
_MainDetailFlow("Main Detail Flow", Range(0, 2)) = 1

_IntensityNm("Intensity Normalmap", Range(0.001, 10)) = 1
_NormalmapDetailScale("Normalmap Detail Uv", Range(0.001, 10)) = 0.5
_NormalmapDetailSpeed("Normalmap Detail Speed", Range(-1, 1)) = 0.5
_IntensityNmDetail("Intensity Normalmap Detail", Range(0.001, 10)) = 1

_MicrowaveScale("Microwave Uv", Range(0.5, 10)) = 1
_IntensityMicrowave("Intensity Microwave", Range(0.001, 1.5)) = 0.5

_ParallaxScale("Heightmap Uv", Range(0.001, 20)) = 1
_Parallax("Heightmap", Range(-0.2, 0.2)) = 0.1
_ReverseFlow("Reverse Flow", Range(-5, 5)) = 1

_SoftFactor("Soft Factor", Range(0.0001, 1)) = 0.5

//----------------------------------------------
    [Toggle(_NVJOB_WATER_DEPTH_FADE)] _NVJOBWaterDepthFade("Depth Edge Fade (requires depth texture)", Float) = 0
}



//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off
        Pass
        {
            Name "WaterTransparent"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _ _NVJOB_WATER_DEPTH_FADE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_Detail); SAMPLER(sampler_Detail);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_BumpMapDetail); SAMPLER(sampler_BumpMapDetail);
            TEXTURE2D(_ParallaxMap); SAMPLER(sampler_ParallaxMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _BumpMap_ST;
                half4 _Color;
                half _Glossiness;
                half _Metallic;
                half _IntensityMt;
                half _ContrastMt;
                half _MainDetailScale;
                half _MainDetailFlow;
                half _IntensityNm;
                half _NormalmapDetailScale;
                half _NormalmapDetailSpeed;
                half _IntensityNmDetail;
                half _MicrowaveScale;
                half _IntensityMicrowave;
                half _ParallaxScale;
                half _Parallax;
                half _ReverseFlow;
                half _SoftFactor;
                half _NVJOBWaterDepthFade;
            CBUFFER_END
            // Values written by existing Water.cs remain supported.
            float _WaterLocalUvX, _WaterLocalUvZ, _WaterLocalUvNX, _WaterLocalUvNZ;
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
                float3 tangentWS : TEXCOORD2;
                float3 bitangentWS : TEXCOORD3;
                float2 uv : TEXCOORD4;
                float2 uvNormal : TEXCOORD5;
                float eyeDepth : TEXCOORD6;
            };
            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                OUT.positionCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.eyeDepth = -TransformWorldToView(pos.positionWS).z;
                OUT.normalWS = n.normalWS;
                OUT.tangentWS = n.tangentWS;
                OUT.bitangentWS = n.bitangentWS;
                OUT.uv = IN.uv * _MainTex_ST.xy + _MainTex_ST.zw;
                OUT.uvNormal = IN.uv * _BumpMap_ST.xy + _BumpMap_ST.zw;
                return OUT;
            }
            half4 frag(Varyings IN) : SV_Target
            {
                float2 flow = float2(_WaterLocalUvX, _WaterLocalUvZ);
                float2 flowN = float2(_WaterLocalUvNX, _WaterLocalUvNZ);
                float h = SAMPLE_TEXTURE2D(_ParallaxMap, sampler_ParallaxMap,
                    IN.uvNormal * _ParallaxScale - flowN * _ReverseFlow).r;
                float2 parallax = (h - 0.5) * _Parallax * 0.04;
                float2 uvBase = IN.uv + flow + parallax;
                float2 uvDetail = (IN.uv + flow * _MainDetailFlow) * _MainDetailScale;
                half4 baseTex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uvBase) *
                    SAMPLE_TEXTURE2D(_Detail, sampler_Detail, uvDetail) * _Color;
                half3 albedo = (baseTex.rgb * _IntensityMt - 0.5h) * _ContrastMt + 0.5h;

                float2 uvN = IN.uvNormal + flowN + parallax;
                float2 uvND = (IN.uvNormal + flowN * _NormalmapDetailSpeed) * _NormalmapDetailScale;
                half3 n0 = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvN));
                half3 n1 = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMapDetail, sampler_BumpMapDetail, uvND));
                half3 n2 = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMapDetail, sampler_BumpMapDetail,
                    (uvN + uvND) * _MicrowaveScale * 2.0));
                half2 tilt = n0.xy * _IntensityNm + n1.xy * _IntensityNmDetail -
                    n2.xy * _IntensityMicrowave;
                half3 nTS = normalize(half3(tilt, 2.0h));
                half3 n = normalize(IN.normalWS * nTS.z +
                    IN.tangentWS * nTS.x + IN.bitangentWS * nTS.y);
                half3 v = SafeNormalize(GetWorldSpaceViewDir(IN.positionWS));
                Light light = GetMainLight(TransformWorldToShadowCoord(IN.positionWS));
                half diffuse = saturate(dot(n, light.direction));
                half3 ambient = SampleSH(n);
                half3 hDir = SafeNormalize(v + light.direction);
                half exponent = lerp(12.0h, 120.0h, saturate(_Glossiness));
                half sparkle = pow(saturate(dot(n, hDir)), exponent) *
                    lerp(0.2h, 1.0h, saturate(_Metallic));
                half3 color = albedo * (ambient + light.color * (0.25h + 0.55h * diffuse)) +
                    sparkle * light.color * light.shadowAttenuation;
                half alpha = saturate(baseTex.a);
                #if defined(_NVJOB_WATER_DEPTH_FADE)
                    // Enable this keyword only if the renderer provides a depth texture.
                    float2 screenUV = IN.positionCS.xy / _ScaledScreenParams.xy;
                    float rawDepth = SampleSceneDepth(screenUV);
                    float linearDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                    alpha *= saturate((linearDepth - IN.eyeDepth) * max(_SoftFactor, 0.0001));
                #endif
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
