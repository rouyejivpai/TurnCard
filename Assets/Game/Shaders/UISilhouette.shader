// 把一张怪物正面原画压成「墨色剪影」的 UI 材质。
//
// 怪物原画（Assets/Game/Art/Cards/*.png）是不透明底 + 外框的 96×128 像素图，
// 手绘 sil_*.png 则是透明底。两种图走不同分支，由 RouteOptionView 在运行时
// 通过 _UseAlpha 指定：
//   _UseAlpha = 1：直接按 alpha 出剪影（手绘剪影 / 火堆 / 商店）
//   _UseAlpha = 0：裁掉外框 + 取右侧上方底色做色键（怪物正面原画）
Shader "TurnCard/UISilhouette"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}

        [Header(Ink)]
        _Color ("Ink Color", Color) = (0.169, 0.118, 0.086, 1)
        _RimColor ("Top Rim", Color) = (0.52, 0.36, 0.16, 1)
        _RimDark ("Bottom Rim", Color) = (0.09, 0.06, 0.05, 1)

        [Header(Source)]
        _UseAlpha ("Use Alpha Only (0 = key background)", Range(0, 1)) = 1
        _KeyThreshold ("Background Key Threshold", Range(0, 0.5)) = 0.12
        _InsetX ("Border Inset X (uv)", Range(0, 0.25)) = 0.0833
        _InsetY ("Border Inset Y (uv)", Range(0, 0.25)) = 0.0625

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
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
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            fixed4 _RimColor;
            fixed4 _RimDark;
            float _UseAlpha;
            float _KeyThreshold;
            float _InsetX;
            float _InsetY;
            float4 _ClipRect;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = v.texcoord;
                OUT.color = v.color;
                return OUT;
            }

            // 返回 1 = 怪物，0 = 背景/框外
            float MaskAt(float2 uv, fixed3 keyA, fixed3 keyB)
            {
                fixed4 tex = tex2D(_MainTex, uv);

                // 手绘剪影 / 透明底图：直接看 alpha
                if (_UseAlpha > 0.5)
                {
                    return tex.a;
                }

                // 怪物原画：先裁掉外框，避免框线被当成怪物
                if (uv.x < _InsetX || uv.x > 1.0 - _InsetX ||
                    uv.y < _InsetY || uv.y > 1.0 - _InsetY)
                {
                    return 0.0;
                }

                // 底色键：只有和右侧上方底色接近的像素才当背景
                fixed3 dA = abs(tex.rgb - keyA);
                fixed3 dB = abs(tex.rgb - keyB);
                float distA = max(dA.r, max(dA.g, dA.b));
                float distB = max(dB.r, max(dB.g, dB.b));
                return (distA < _KeyThreshold || distB < _KeyThreshold) ? 0.0 : 1.0;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                fixed4 color = IN.color;

                // 右侧上方底色：Unity 贴图 UV 的 v=1 是顶部，
                // 所以取 0.94 而不是 0.06，避免误取到底部的角色/海面。
                fixed3 keyA = tex2D(_MainTex, float2(0.84, 0.94)).rgb;
                fixed3 keyB = keyA;

                float mask = MaskAt(IN.texcoord, keyA, keyB);

                // 边缘光：上/左受光，下/右背光
                float2 texel = _MainTex_TexelSize.xy;
                float up = MaskAt(IN.texcoord + float2(0.0, texel.y), keyA, keyB);
                float down = MaskAt(IN.texcoord - float2(0.0, texel.y), keyA, keyB);
                float left = MaskAt(IN.texcoord - float2(texel.x, 0.0), keyA, keyB);
                float right = MaskAt(IN.texcoord + float2(texel.x, 0.0), keyA, keyB);

                // 小洞填充：四周都是怪物时，把背景色的针孔补上
                if (mask < 0.5 && up > 0.5 && down > 0.5 && left > 0.5 && right > 0.5)
                {
                    mask = 1.0;
                }

                clip(mask - 0.5);

                fixed3 rgb = _Color.rgb;
                if (up < 0.5 || left < 0.5)
                {
                    rgb = _RimColor.rgb;
                }
                else if (down < 0.5 || right < 0.5)
                {
                    rgb = _RimDark.rgb;
                }

                fixed4 outColor = fixed4(rgb * color.rgb, _Color.a * color.a);

                // 裁切窗口的边缘做 2px 软过渡，避免出现生硬的方形底
                if (_UseAlpha < 0.5)
                {
                    float2 edgeDist = min(IN.texcoord - float2(_InsetX, _InsetY),
                                          1.0 - float2(_InsetX, _InsetY) - IN.texcoord);
                    float edge = smoothstep(0.0, 0.02, min(edgeDist.x, edgeDist.y));
                    outColor.a *= edge;
                }

                #ifdef UNITY_UI_CLIP_RECT
                outColor.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(outColor.a - 0.001);
                #endif

                return outColor;
            }
            ENDCG
        }
    }
}
