Shader "UI/IrisUI"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Radius ("Radius", Range(0, 1.5)) = 0
        _Center ("Center", Vector) = (0.5,0.5,0,0)
        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
        [HideInInspector] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _Color;
            float4 _ClipRect;
            float _Radius;
            float4 _Center;

            struct AppData
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 vertex : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                float4 screenPosition : TEXCOORD2;
            };

            Varyings vert(AppData input)
            {
                Varyings output;
                output.worldPosition = input.vertex;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.screenPosition = ComputeScreenPos(output.vertex);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.color = input.color * _Color;
                return output;
            }

            float JarakNormal(float2 uv)
            {
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 delta = uv - _Center.xy;
                delta.x *= aspect;

                float2 kiriBawah = float2(-_Center.x * aspect, -_Center.y);
                float2 kiriAtas = float2(-_Center.x * aspect, (1.0 - _Center.y));
                float2 kananBawah = float2((1.0 - _Center.x) * aspect, -_Center.y);
                float2 kananAtas = float2((1.0 - _Center.x) * aspect, (1.0 - _Center.y));

                float batas = max(
                    max(length(kiriBawah), length(kiriAtas)),
                    max(length(kananBawah), length(kananAtas))
                );
                return length(delta) / max(batas, 0.0001);
            }

            float4 frag(Varyings input) : SV_Target
            {
                float4 warna = tex2D(_MainTex, input.uv) * input.color;
                float2 uvLayar = input.screenPosition.xy / input.screenPosition.w;
                float jarak = JarakNormal(uvLayar);
                float feather = max(1.0 / max(_ScreenParams.x, _ScreenParams.y), 0.0005);
                float alphaIris = _Radius <= 0.00001
                    ? 1.0
                    : smoothstep(_Radius, _Radius + feather, jarak);
                warna.a *= alphaIris;

                #ifdef UNITY_UI_CLIP_RECT
                warna.a *= UnityGet2DClipping(input.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(warna.a - 0.001);
                #endif

                return warna;
            }
            ENDHLSL
        }
    }
}
