// Copyright (c) 2016 Unity Technologies. MIT license - license_unity.txt
// #NVJOB Simple Boids. MIT license - license_nvjob.txt
// #NVJOB NX Shaders. MIT license - license_nvjob.txt
// #NVJOB Nicholas Veselov - https://nvjob.github.io
// #NVJOB Simple Boids v1.1.1 - https://nvjob.github.io/unity/nvjob-boids
// Based on #NVJOB NX Shaders v1.1 - https://nvjob.github.io/unity/nvjob-nx-shaders
// You can become one of the patrons, or make a sponsorship donation - https://nvjob.github.io/patrons


Shader "#NVJOB/NX Shaders/Boids/Fish" {


//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////



Properties{
//----------------------------------------------

[Header(Basic Settings)][Space(5)]
[HDR]_Color("Main Color", Color) = (1,1,1,1)
_MainTex("Base (RGB) Gloss (A)", 2D) = "white" {}
_Saturation("Saturation", Range(0, 5)) = 1
_Brightness("Brightness", Range(0, 5)) = 1
_Contrast("Contrast", Range(0, 5)) = 1
[Header(Specular Settings)][Space(5)]
_SpecMap("Base (RGB) Gloss (A)", 2D) = "white" {}
_SpecMapUV("Specularmap Uv", float) = 1
[HDR]_SpecColor("Specular Color", Color) = (0.5, 0.5, 0.5, 1)
_Shininess("Shininess", Range(0.03, 2)) = 0.078125
_SpecMapInts("Intensity SpecularMap", Range(0, 5)) = 1
[Header(Occlusion Settings)][Space(5)]
_OcclusionMap("Occlusionmap", 2D) = "white" {}
_OcclusionMapUv("Occlusionmap Uv", Range(0.01, 50)) = 1
_IntensityOc("Intensity Occlusion", Range(-20, 20)) = 1
[Header(Normalmap Settings)][Space(5)]
_BumpMap("Normalmap", 2D) = "bump" {}
_IntensityNm("Intensity Normalmap", Range(-20, 20)) = 1
_BumpMapD("Normalmap Detail", 2D) = "bump" {}
_BumpMapDUV("Normalmap Detail Uv", float) = 1
_IntensityNmD("Intensity Normalmap Detail", Range(-20, 20)) = 1
[Header(Reflection Settings)][Space(5)]
[HDR]_ReflectColor("Reflection Color", Color) = (1,1,1,0.5)
_EmissionTex("Emission (RGB) Gloss (A)", 2D) = "white" {}
_Cube("Reflection Cubemap", Cube) = "" {}
_IntensityRef("Intensity Reflection", Range(0, 20)) = 1
_SaturationRef("Saturation Reflection", Range(0, 5)) = 1
_ContrastRef("Contrast Reflection", Range(0, 5)) = 1
_BiasNormal("Bias Normal", Range(-5, 5)) = 1
[Header(Swimming Fish)][Space(5)]
_SwimmingPower("Swimming Power", Range(0, 50)) = 1
_SwimmingScale("Swimming Scale", Range(0.001, 50)) = 1
_SwimmingSpeed("Swimming Speed", Range(0, 50)) = 2
_WaveBody("Wave Body", Range(-10, 10)) = 0.3
_Wobble("Wobble", Range(-50, 50)) = 1
_WaveY("Wave Y", Range(0, 30)) = 0.3
_WaveYSpeed("Wave Y Speed", Range(0, 30)) = 1
[HideInInspector] _ScriptControl("Script Control", float) = 0

//----------------------------------------------
}



//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////



// URP compatibility adaptation (lightweight/mobile oriented).
// Original licensing and material-property names have been retained.
SubShader
{
    Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
    Cull Off
    ZWrite On

    HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        TEXTURE2D(_SpecMap); SAMPLER(sampler_SpecMap);
        TEXTURE2D(_OcclusionMap); SAMPLER(sampler_OcclusionMap);

        // The original material property names are kept so the existing .mat assets work.
        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            float4 _Color;
            float4 _SpecColor;
            float4 _ReflectColor;
            float _Saturation;
            float _Brightness;
            float _Contrast;
            float _SpecMapUV;
            float _Shininess;
            float _SpecMapInts;
            float _OcclusionMapUv;
            float _IntensityOc;
            float _IntensityNm;
            float _BumpMapDUV;
            float _IntensityNmD;
            float _IntensityRef;
            float _SaturationRef;
            float _ContrastRef;
            float _BiasNormal;

            float _SwimmingPower;
            float _SwimmingScale;
            float _SwimmingSpeed;
            float _WaveBody;
            float _Wobble;
            float _WaveY;
            float _WaveYSpeed;
            float _ScriptControl;
        CBUFFER_END

        float3 AnimateBoid(float3 p)
        {

            float3 anchorWS = TransformObjectToWorld(float3(1, 1, 1));
            float t = _Time.y;
            float sinT = sin((t + sin(anchorWS.y * 0.5) + _ScriptControl)
                * _SwimmingSpeed);
            float flap = sinT * _SwimmingPower;
            float zf = (p.z * p.z) - (p.z * _WaveBody);
            p.x += sin(zf / max(_SwimmingScale, 0.001)) * flap;
            p.y += sin(zf / 10.0) * flap * _Wobble;
            p.y += sin((t + sin((anchorWS.x + anchorWS.y) * _WaveY * 0.6))
                * _WaveYSpeed) * _WaveY;
            return p;
        }

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            float3 positionWS : TEXCOORD2;
            float4 shadowCoord : TEXCOORD3;
        };

        Varyings ForwardVertex(Attributes input)
        {
            UNITY_SETUP_INSTANCE_ID(input);
            Varyings output;
            VertexPositionInputs position = GetVertexPositionInputs(AnimateBoid(input.positionOS.xyz));
            output.positionCS = position.positionCS;
            output.positionWS = position.positionWS;
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.uv = input.uv * _MainTex_ST.xy + _MainTex_ST.zw;
            output.shadowCoord = GetShadowCoord(position);
            return output;
        }

        half4 ForwardFragment(Varyings input) : SV_Target
        {
            half4 sampleColor = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * _Color;
            half luminance = dot(sampleColor.rgb, half3(0.2126, 0.7152, 0.0722));
            half3 albedo = lerp(luminance.xxx, sampleColor.rgb, _Saturation);
            albedo = (albedo * _Brightness - 0.5) * _Contrast + 0.5;
            half occlusion = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap,
                input.uv * _OcclusionMapUv).r;
            occlusion = saturate((occlusion - 0.5) * _IntensityOc + 0.5);
            albedo *= occlusion;

            half3 n = normalize(input.normalWS);
            Light mainLight = GetMainLight(input.shadowCoord);
            half ndotl = saturate(dot(n, mainLight.direction));
            half3 lighting = SampleSH(n) + mainLight.color * ndotl *
                mainLight.distanceAttenuation * mainLight.shadowAttenuation;
            half3 finalColor = albedo * lighting;

            // Low-cost specular approximation. Original detailed normal/cubemap
            // reflection effects are not reproduced by this mobile-oriented port.
            half3 viewDir = SafeNormalize(GetWorldSpaceViewDir(input.positionWS));
            half3 halfDir = SafeNormalize(mainLight.direction + viewDir);
            half shininess = saturate(_Shininess / 2.0);
            half specPower = lerp(8.0, 96.0, shininess);
            half specMask = SAMPLE_TEXTURE2D(_SpecMap, sampler_SpecMap,
                input.uv * _SpecMapUV).g;
            specMask = saturate((specMask - 0.5) * _SpecMapInts + 0.5);
            half spec = pow(saturate(dot(n, halfDir)), specPower) * specMask;
            finalColor += spec * _SpecColor.rgb * mainLight.color *
                mainLight.shadowAttenuation;
            return half4(finalColor, sampleColor.a);
        }

        struct DepthVaryings
        {
            float4 positionCS : SV_POSITION;
        };

        DepthVaryings DepthVertex(Attributes input)
        {
            UNITY_SETUP_INSTANCE_ID(input);
            DepthVaryings output;
            output.positionCS = TransformObjectToHClip(AnimateBoid(input.positionOS.xyz));
            return output;
        }

        half4 DepthFragment(DepthVaryings input) : SV_Target
        {
            return half4(0, 0, 0, 0);
        }
    ENDHLSL

    Pass
    {
        Name "BoidForward"
        Tags { "LightMode"="UniversalForwardOnly" }
        HLSLPROGRAM
        #pragma target 3.0
        #pragma vertex ForwardVertex
        #pragma fragment ForwardFragment
        #pragma multi_compile_instancing
        #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
        
        ENDHLSL
    }

    Pass
    {
        Name "BoidDepthOnly"
        Tags { "LightMode"="DepthOnly" }
        ZWrite On
        ColorMask 0
        HLSLPROGRAM
        #pragma target 3.0
        #pragma vertex DepthVertex
        #pragma fragment DepthFragment
        #pragma multi_compile_instancing
        
        ENDHLSL
    }
}
FallBack Off
}
