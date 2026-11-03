// URP 17.x port. Original #NVJOB shader name and properties retained for materials.
// Copyright (c) 2016 Unity Technologies. MIT license - license_unity.txt
// #NVJOB SC Shaders. MIT license - license_nvjob.txt
// #NVJOB SC Shaders v1.3 - https://nvjob.github.io/unity/nvjob-sc-shaders
// #NVJOB Nicholas Veselov - https://nvjob.github.io
// You can become one of the patrons, or make a sponsorship donation - https://nvjob.github.io/patrons


Shader "#NVJOB/SC Shaders (Legacy)/For Water" {
	

//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////



Properties{
//----------------------------------------------

[Header(Basic Settings)][Space(5)]
_Color ("Main Color", Color) = (1,1,1,1)
_MainTex("Base (RGB) Gloss (A)", 2D) = "white" {}
_Saturation("Saturation", Range(0, 5)) = 1
_Brightness("Brightness", Range(0, 5)) = 1
_Contrast("Contrast", Range(0, 5)) = 1
[Header(Specular Settings)][Space(5)]
_SpecColor("Specular Color", Color) = (0.5, 0.5, 0.5, 1)
_Shininess("Shininess", Range(0.03, 1)) = 0.078125
[Header(Occlusion Settings)][Space(5)]
_OcclusionMap("Occlusionmap", 2D) = "white" {}
_OcclusionMapUv("Occlusionmap Uv", Range(0.01, 50)) = 1
_IntensityOc("Intensity Occlusion", Range(-20, 20)) = 1
_SpeedOcclusion("Speed Occlusion", float) = 1.0
[Header(Normalmap Settings)][Space(5)]
_BumpMap("Normalmap", 2D) = "bump" {}
_IntensityNm("Intensity Normalmap", Range(-20, 20)) = 1
[Header(Reflection Settings)][Space(5)]
_ReflectColor("Reflection Color", Color) = (1,1,1,0.5)
_Cube("Reflection Cubemap", Cube) = "" {}
_IntensityRef("Intensity Reflection", Range(0, 20)) = 1
_BiasNormal("Bias Normal", Range(-5, 5)) = 1

//----------------------------------------------
}



//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
        Cull Off
        Pass
        {
            Name "NVJOB_SC_URP"
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_OcclusionMap); SAMPLER(sampler_OcclusionMap);
            TEXTURECUBE(_Cube); SAMPLER(sampler_Cube);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _BumpMap_ST;
                half4 _Color;
                half4 _SpecColor;
                half4 _ReflectColor;
                half _Cutoff;
                half _Saturation;
                half _Brightness;
                half _Contrast;
                half _Shininess;
                half _IntensityNm;
                half _BiasNormal;
                half _IntensityRef;
                half _OcclusionMapUv;
                half _IntensityOc;
                half _SpeedOcclusion;
            CBUFFER_END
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
            };
            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs norm = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                OUT.positionCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS = norm.normalWS;
                OUT.tangentWS = norm.tangentWS;
                OUT.bitangentWS = norm.bitangentWS;
                OUT.uv = IN.uv * _MainTex_ST.xy + _MainTex_ST.zw;
                OUT.uvNormal = IN.uv * _BumpMap_ST.xy + _BumpMap_ST.zw;
                return OUT;
            }
            half4 frag(Varyings IN) : SV_Target
            {
                half4 sampleColor = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv) * _Color;
                
                half luminance = dot(sampleColor.rgb, half3(0.2126,0.7152,0.0722));
                half3 albedo = lerp(luminance.xxx, sampleColor.rgb, _Saturation);
                albedo = (albedo * _Brightness - 0.5h) * _Contrast + 0.5h;
                
                float2 ocUV1 = IN.uv * _OcclusionMapUv + float2(_Time.y * 0.1 * _SpeedOcclusion, 0);
                float2 ocUV2 = IN.uv * _OcclusionMapUv + float2(0, _Time.y * 0.13 * _SpeedOcclusion);
                half oc0 = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, ocUV1).r;
                half oc1 = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, ocUV2).r;
                half occlusion = saturate((oc0 + oc1) * 0.5 * _IntensityOc);

                albedo *= occlusion;

                half3 rawN = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uvNormal));
                rawN.xy *= _IntensityNm;
                rawN = normalize(rawN);
                half3 n = normalize(IN.normalWS);
                half3 t = normalize(IN.tangentWS);
                half3 b = normalize(IN.bitangentWS);
                half3 normalWS = normalize(t * rawN.x + b * rawN.y + n * rawN.z);
                half3 view = SafeNormalize(GetWorldSpaceViewDir(IN.positionWS));
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(IN.positionWS));
                half ndl = saturate(dot(normalWS, mainLight.direction));
                half3 lighting = SampleSH(normalWS) + mainLight.color * ndl *
                    mainLight.distanceAttenuation * mainLight.shadowAttenuation;
                half3 halfVector = SafeNormalize(mainLight.direction + view);
                half exponent = lerp(8.0h, 90.0h, saturate(_Shininess));
                half spec = pow(saturate(dot(normalWS, halfVector)), exponent) * saturate(sampleColor.a);
                half3 reflected = SAMPLE_TEXTURECUBE(_Cube, sampler_Cube, reflect(-view, normalWS)).rgb;
                half3 result = albedo * lighting +
                    spec * _SpecColor.rgb * mainLight.color * mainLight.shadowAttenuation +
                    reflected * _ReflectColor.rgb * max(0, _IntensityRef) * saturate(sampleColor.a);
                return half4(result, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
