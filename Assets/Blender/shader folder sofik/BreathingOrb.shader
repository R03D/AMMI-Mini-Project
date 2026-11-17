Shader "Custom/BreathingOrb"
{
    Properties
    {
        _Glow ("Glow", Range(0, 4)) = 1.2
        _Speed ("Flow Speed", Range(0, 2)) = 0.35
        _PatternScale ("Pattern Scale", Range(0.5, 6)) = 2.7
        _VeinScale ("Vein Spread", Range(0.3, 3)) = 1.2
        _SparkleScale ("Sparkle Density", Range(5, 60)) = 26
        _RimPower ("Rim Power", Range(0.5, 8)) = 3
    }

    // ------------------------------------------------------------------
    // Universal Render Pipeline (URP)
    // ------------------------------------------------------------------
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        Pass
        {
            Name "OrbUnlit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "OrbCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Glow;
                float _Speed;
                float _PatternScale;
                float _VeinScale;
                float _SparkleScale;
                float _RimPower;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posOS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.posOS = IN.positionOS.xyz;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = _WorldSpaceCameraPos - posWS;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 c = OrbColor(IN.posOS, IN.normalWS, IN.viewDirWS,
                                    _Time.y * _Speed, _PatternScale, _VeinScale,
                                    _SparkleScale, _RimPower, _Glow);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }

    // ------------------------------------------------------------------
    // Built-in Render Pipeline
    // ------------------------------------------------------------------
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        Pass
        {
            Name "OrbUnlit"
            Tags { "LightMode"="ForwardBase" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "OrbCommon.hlsl"

            float _Glow;
            float _Speed;
            float _PatternScale;
            float _VeinScale;
            float _SparkleScale;
            float _RimPower;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 posOS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float3 posWS = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.posOS = v.vertex.xyz;
                o.normalWS = UnityObjectToWorldNormal(v.normal);
                o.viewDirWS = _WorldSpaceCameraPos - posWS;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 c = OrbColor(i.posOS, i.normalWS, i.viewDirWS,
                                    _Time.y * _Speed, _PatternScale, _VeinScale,
                                    _SparkleScale, _RimPower, _Glow);
                return fixed4(c, 1);
            }
            ENDHLSL
        }
    }
}
