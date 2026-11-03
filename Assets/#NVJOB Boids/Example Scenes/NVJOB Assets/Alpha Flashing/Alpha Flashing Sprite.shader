// Copyright (c) 2016 Unity Technologies. MIT license - license_unity.txt
// #NVJOB Alpha Flashing Text. MIT license - license_nvjob.txt
// Copyright (c) 2016 #NVJOB Nicholas Veselov - https://nvjob.github.io
// #NVJOB Alpha Flashing Text 2.1 - https://nvjob.github.io/unity/alpha-flashing-text
// You can become one of the patrons, or make a sponsorship donation - https://nvjob.github.io/patrons


Shader "#NVJOB/Alpha Flashing Sprite" {


//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////


Properties{
//----------------------------------------------

[PerRendererData] _MainTex("Sprite Texture", 2D) = "white" {}
[HDR]_Color("Tint 0", Color) = (1,1,1,1)
[Toggle(TINT_ONE_ON)]
_TintOneOn("Tint 1 On", int) = 1
[HDR]_Color1("Tint 1", Color) = (1,1,1,1)
[MaterialToggle] PixelSnap("Pixel snap", Float) = 0
[Header(Blink)][Space(5)]
_SpeedCC("Blink Color rate", float) = 1.0
_Speed("Blink rate", float) = 1.0
_VectorValue("Brightness Vector Value", Vector) = (0,0,0,0.2)
[Space(5)]
[Toggle(UNSCALED_TIME_ON)]
_UnscaledTime("Unscaled Time On", int) = 0
[Header(Other Settings)][Space(5)]
_Saturation("Saturation", Range(0, 5)) = 1
_Brightness("Brightness", Range(0, 5)) = 1
_Contrast("Contrast", Range(0, 5)) = 1

//----------------------------------------------
}


//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            Name "AlphaFlashingSpriteURP"
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _ TINT_ONE_ON
            #pragma shader_feature_local _ UNSCALED_TIME_ON
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_AlphaTex); SAMPLER(sampler_AlphaTex);
            float _AlphaSplitEnabled, _NV_AF_Time;
            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _Color1;
                float _Speed, _SpeedCC;
                float4 _VectorValue;
                float _Saturation, _Brightness, _Contrast;
                float _TintOneOn, _UnscaledTime, PixelSnap;
            CBUFFER_END
            float AnimTime()
            {
                #if defined(UNSCALED_TIME_ON)
                    return _NV_AF_Time;
                #else
                    return _Time.y;
                #endif
            }
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                #if defined(TINT_ONE_ON)
                    OUT.color = IN.color * (_Color + (_Color1 * sin(AnimTime() * _SpeedCC) * 0.5));
                #else
                    OUT.color = IN.color * _Color;
                #endif
                return OUT;
            }
            half4 frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv) * IN.color;
                if (_AlphaSplitEnabled > 0.5) tex.a *= SAMPLE_TEXTURE2D(_AlphaTex, sampler_AlphaTex, IN.uv).r;
                half lum = dot(tex.rgb, half3(0.2126, 0.7152, 0.0722));
                half3 rgb = (lerp(lum.xxx, tex.rgb, _Saturation) * _Brightness - 0.5h) * _Contrast + 0.5h;
                half vecOffset = sin(IN.uv.x) * _VectorValue.x + sin(IN.uv.y) * _VectorValue.y;
                half amount = abs(sin(vecOffset + AnimTime() * _Speed) * _VectorValue.w) + _VectorValue.z;
                half alpha = saturate(tex.a * amount);
                return half4(rgb * alpha, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
