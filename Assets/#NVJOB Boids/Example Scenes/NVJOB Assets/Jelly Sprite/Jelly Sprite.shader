// Copyright (c) 2016 Unity Technologies. MIT license - license_unity.txt
// #NVJOB 2D Set Jelly Sprite. MIT license - license_nvjob.txt
// Copyright (c) 2016 #NVJOB Nicholas Veselov - https://nvjob.github.io
// #NVJOB 2D Set Jelly Sprite V1.1 - https://nvjob.github.io/unity/nvjob-2dset-jelly-sprite.html
// You can become one of the patrons, or make a sponsorship donation - https://nvjob.github.io/patrons


Shader "#NVJOB/2D Set/Jelly Sprite" {


//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////


Properties{
//----------------------------------------------

[PerRendererData] _MainTex("Sprite Texture", 2D) = "white" {}
_Color("Tint", Color) = (1,1,1,1)
[MaterialToggle] PixelSnap("Pixel snap", Float) = 0
[Header(Jelly Settings)][Space(5)]
_JellyX("Jelly X Amplitude", Range(-50, 50)) = 0.1
_JellyXs("Jelly X Amp Speed", Range(-50, 50)) = 1
[Space(10)]
_JellyXB("Jelly X Bias", Range(-50, 50)) = 0.1
_JellyXBs("Jelly X Bias Speed", Range(-50, 50)) = 1
[Space(10)]
_JellyY("Jelly Y Amplitude", Range(-50, 50)) = 0.1
_JellyYs("Jelly Y Speed", Range(-50, 50)) = 1
[Space(10)]
_JellyYB("Jelly Y Bias", Range(-50, 50)) = 0.1
_JellyYBs("Jelly Y Bias Speed", Range(-50, 50)) = 1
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
            Name "JellySpriteURP"
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_AlphaTex); SAMPLER(sampler_AlphaTex);
            float _AlphaSplitEnabled;
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _JellyX, _JellyXs, _JellyXB, _JellyXBs;
                float _JellyY, _JellyYs, _JellyYB, _JellyYBs;
                float _Saturation, _Brightness, _Contrast;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 p = IN.positionOS.xyz;
                p.x += sign(p.x) * sin(_Time.w * _JellyXs) * _JellyX + sin(_Time.w * _JellyXBs) * _JellyXB;
                p.y += sign(p.y) * cos(_Time.w * _JellyYs) * _JellyY + sin(_Time.w * _JellyYBs) * _JellyYB;
                OUT.positionCS = TransformObjectToHClip(p);
                OUT.uv = IN.uv;
                OUT.color = IN.color * _Color;
                return OUT;
            }
            half4 frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv) * IN.color;
                if (_AlphaSplitEnabled > 0.5) tex.a *= SAMPLE_TEXTURE2D(_AlphaTex, sampler_AlphaTex, IN.uv).r;
                half lum = dot(tex.rgb, half3(0.2126, 0.7152, 0.0722));
                half3 rgb = (lerp(lum.xxx, tex.rgb, _Saturation) * _Brightness - 0.5h) * _Contrast + 0.5h;
                return half4(rgb * tex.a, tex.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
