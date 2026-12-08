// 卡面紫色雾气：可平铺 fbm 噪声做域扭曲 + 上飘 + 边缘/中心遮罩 + 一次性扫描光带。
// 用法：一张铺满卡面的 Image，材质实例由 DrainFx 创建并驱动 _Progress / _Intensity。
Shader "TurnCard/UICardDrain"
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
                // 稀疏化：只留高值区域，中间调直接压成透明
                mist = smoothstep(_Threshold, _Threshold + 0.4, mist);

                // 卡面矩形 SDF：dist < 0 在卡内、0 在卡边、> 0 在卡外
                float2 q = abs(uv - 0.5) * 2.0;
                float2 b = max(_CardEdge.xy, 0.001);
                float2 d = abs(q) - b;
                float dist = length(max(d, 0.0)) + min(max(d.x, d.y), 0.0);

                float pad = max(0.001, max(1.0 - b.x, 1.0 - b.y));
                // 向内、向外用不同的衰减宽度：
                //   向外只有垫出来的那一圈（pad），要快；
                //   向内是整张卡，太窄会导致「贴着卡边就透明」。
                float innerWidth = max(0.001, min(b.x, b.y) * _InnerFalloff);
                float outerWidth = max(0.001, pad * _OuterFalloff);
                float width = dist >= 0.0 ? outerWidth : innerWidth;

                float edgeAlpha = exp(-pow(dist / width, 2.0));
                // 外层再收一道，保证挂点边界处已经是 0
                float outerFade = 1.0 - smoothstep(0.0, pad, max(dist, 0.0));
                // 只有卡外才继续压暗；卡内不压，避免边缘一圈被「掏空」
                float farFade = dist > 0.0
                    ? 1.0 - smoothstep(_FarStart, _FarEnd, dist / pad)
                    : 1.0;

                float mask = edgeAlpha * outerFade;

                // 一次性扫描带（_Progress < 0 时不生效）
                float band = 0.0;
                if (_Progress >= 0.0)
                {
                    band = 1.0 - smoothstep(0.0, 0.16, abs(uv.y - _Progress));
                }

                float alpha = (0.03 + 0.97 * mist) * mask * _Intensity * (0.55 + 0.9 * band) * farFade;
                alpha *= i.color.a;

                // 常驻标记的呼吸感（幅度小，不影响扫过时的亮度）
                alpha *= 0.82 + 0.18 * sin(t * 1.6 + uv.y * 3.0);

                // 颜色分层：稠密处压暗（烟芯），稀薄处提亮（边缘受光）
                float3 rgb = lerp(_ColorB.rgb, _ColorA.rgb, saturate(mist * 1.15));
                return fixed4(rgb, saturate(alpha));
            }
            ENDCG
        }
    }
}
