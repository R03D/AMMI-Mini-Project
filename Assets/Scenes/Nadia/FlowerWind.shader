Shader "Garden/Flower Wind URP"
{
    Properties
    {
        _BaseMap ("Base Texture", 2D) = "white" {}
        _BaseColor ("Color", Color) = (1,1,1,1)
        _Cutoff ("Alpha Cutoff (0 = opaque)", Range(0,1)) = 0
        _WindStrength ("Wind Strength (local units)", Range(0,0.3)) = 0.035
        _WindSpeed ("Wind Speed", Range(0,5)) = 1.4
        _StemBase ("Stem Base Y", Float) = 0
        _FlowerHeight ("Flower Height (local units)", Float) = 0.5
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST, _BaseColor;
        float _Cutoff, _WindStrength, _WindSpeed, _StemBase, _FlowerHeight;
        CBUFFER_END
        float3 Bend(float3 p)
        {
            float3 root = TransformObjectToWorld(float3(0,0,0));
            float phase = dot(root.xz, float2(2.31,3.17));
            float t = _Time.y * _WindSpeed + phase;
            float h = saturate((p.y - _StemBase) / max(_FlowerHeight, 0.0001));
            p.xz += float2(sin(t) + 0.25*sin(t*2.1), 0.55*cos(t*0.83)) * (_WindStrength*h*h);
            return p;
        }
        struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float3 normalWS:TEXCOORD1; float3 positionWS:TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
        Varyings Vert(Attributes v)
        {
            Varyings o = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.positionWS = TransformObjectToWorld(Bend(v.positionOS.xyz));
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            o.uv = TRANSFORM_TEX(v.uv,_BaseMap);
            return o;
        }
        half4 BaseSample(float2 uv) { half4 c = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv)*_BaseColor; clip(c.a-_Cutoff); return c; }
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            half4 Frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 c = BaseSample(i.uv);
                half3 n = normalize(i.normalWS) * IS_FRONT_VFACE(face,1,-1);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                float4 sc = ComputeScreenPos(TransformWorldToHClip(i.positionWS));
                #else
                float4 sc = TransformWorldToShadowCoord(i.positionWS);
                #endif
                Light l = GetMainLight(sc);
                half3 lighting = max(SampleSH(n), half3(0.15,0.15,0.15)) + l.color * saturate(dot(n,l.direction)) * l.distanceAttenuation * l.shadowAttenuation;
                return half4(c.rgb*lighting,1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            half4 DepthFrag(Varyings i):SV_Target { BaseSample(i.uv); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection;
            float3 _LightPosition;
            Varyings ShadowVert(Attributes v)
            {
                Varyings o = Vert(v);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 direction = normalize(_LightPosition-o.positionWS);
                #else
                float3 direction = _LightDirection;
                #endif
                o.positionCS = TransformWorldToHClip(ApplyShadowBias(o.positionWS,o.normalWS,direction));
                #if UNITY_REVERSED_Z
                o.positionCS.z = min(o.positionCS.z,o.positionCS.w*UNITY_NEAR_CLIP_VALUE);
                #else
                o.positionCS.z = max(o.positionCS.z,o.positionCS.w*UNITY_NEAR_CLIP_VALUE);
                #endif
                return o;
            }
            half4 ShadowFrag(Varyings i):SV_Target { BaseSample(i.uv); return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
