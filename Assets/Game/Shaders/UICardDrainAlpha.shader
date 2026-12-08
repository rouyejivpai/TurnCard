// 卡面雾气（Alpha 混合版）：压暗卡面、提供体积感；亮部丝状由加法版负责。
// 用法：一张铺满卡面的 Image，材质实例由 DrainFx 创建并驱动 _Progress / _Intensity。
Shader "TurnCard/UICardDrainAlpha"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _NoiseTex ("Noise (RGBA)", 2D) = "gray" {}
        _ColorA ("Core (dark)", Color) = (0.16, 0.01, 0.02, 1)
        _ColorB ("Edge (bright)", Color) = (1.0, 0.30, 0.20, 1)
        _Phase ("Phase (layer offset)", Float) = 0
        _Intensity ("Intensity", Range(0, 2)) = 1
        _Progress ("Sweep Progress (-1 = off)", Range(-1, 1)) = -1
        _EdgeOnly ("Edge Only", Range(0, 1)) = 0
        _NoiseScale ("Noise Scale", Float) = 1.0
        _FlowSpeed ("Flow Speed", Float) = 0.18
        _Warp ("Warp", Range(0, 1)) = 0.45
        _Softness ("Softness", Range(0.01, 1)) = 0.35
        _Threshold ("Sparse Threshold", Range(0, 1)) = 0.35
        _Stretch ("Vertical Stretch", Range(0.2, 4)) = 1.8
        _CardEdge ("Card Edge (xy ratio to quad)", Vector) = (1, 1, 0, 0)
        _InnerFalloff ("Inner Falloff (x card half)", Range(0.05, 1.5)) = 0.55
        _OuterFalloff ("Outer Falloff (x padding)", Range(0.05, 2)) = 0.9
        _FarStart ("Far Fade Start", Range(0, 1)) = 0.5
        _FarEnd ("Far Fade End", Range(0, 1)) = 0.95
        _CenterStart ("Center Falloff Start", Range(0, 1.5)) = 0.1
        _CenterEnd ("Center Falloff End", Range(0.2, 2)) = 1.15

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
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
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 uv       : TEXCOORD0;
            };

            sampler2D _MainTex;
            sampler2D _NoiseTex;
            fixed4 _ColorA;
            fixed4 _ColorB;
            float _Intensity;
            float _Progress;
            float _EdgeOnly;
            float _NoiseScale;
            float _FlowSpeed;
            float _Warp;
            float _Softness;
            float _Threshold;
            float _Stretch;
            float _Phase;
            float4 _CardEdge;
            float _InnerFalloff;
            float _OuterFalloff;
            float _FarStart;
            float _FarEnd;
            float _CenterStart;
            float _CenterEnd;

            v2f vert(appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float t = _Time.y + _Phase;

                // 向上飘 + 横向缓慢摆动
                float2 flow = float2(sin(t * 0.35) * 0.02, -t * _FlowSpeed);

                // 域扭曲：先取一层低频噪声扰动 UV，再取细节层
                float2 n0 = tex2D(_NoiseTex, uv * _NoiseScale * 0.55 + flow * 0.6).rg;
                float2 warp = (n0 - 0.5) * _Warp * 2.0;

                // 纵向拉伸 + 两套互不同步的采样：相乘会咬出破洞，避免「一整片均匀」
                float2 baseUv = uv * float2(_NoiseScale, _NoiseScale * _Stretch);
                float2 uvA = baseUv + flow * 1.6 + warp;
                float2 uvB = baseUv * 2.3 - flow * 2.1 - warp * 1.7 + float2(t * 0.09, -t * 0.13);

                float sampA = tex2D(_NoiseTex, uvA).r;
                float sampB = tex2D(_NoiseTex, uvB).g;
                float mist = sampA * (0.45 + 0.55 * sampB);
                // 先抬一档再稀疏化：乘法后大多数值在 0.3 左右，不抬的话会被阈值全筛掉
                mist = saturate(mist * 1.8);
                mist = smoothstep(_Threshold, _Threshold + 0.55, mist);

                // 中心强、边缘弱：按到卡面中心的归一化距离衰减
                float2 q = (uv - 0.5) * 2.0;
                float2 b = max(_CardEdge.xy, 0.001);
                float2 e = q / b;                    // 卡边 = 1
                float r = length(e);

                float pad = max(0.001, max(1.0 - b.x, 1.0 - b.y));
                float centerMask = 1.0 - smoothstep(_CenterStart, _CenterEnd, r);
                // 挂点外沿再兜一道，保证到边界时已经是 0
                float outerLimit = 1.0 + pad / max(0.001, min(b.x, b.y)) * 1.2;
                float outerFade = 1.0 - smoothstep(outerLimit * 0.8, outerLimit, r);

                float mask = centerMask * outerFade;
                float farFade = 1.0;

                // 一次性扫描带（_Progress < 0 时不生效）
                float band = 0.0;
                if (_Progress >= 0.0)
                {
                    band = 1.0 - smoothstep(0.0, 0.16, abs(uv.y - _Progress));
                }

                float alpha = (0.12 + 0.88 * mist) * mask * _Intensity * (0.55 + 0.9 * band) * farFade;
                alpha *= i.color.a;

                // 常驻标记的呼吸感（幅度小，不影响扫过时的亮度）
                alpha *= 0.82 + 0.18 * sin(t * 1.6 + uv.y * 3.0);

                // 加法混合下颜色要往亮走：稠密处更亮，不要压暗
                float3 rgb = _ColorB.rgb * (0.55 + 0.9 * mist);
                return fixed4(rgb, saturate(alpha));
            }
            ENDCG
        }
    }
}
