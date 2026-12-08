// 卡面紫色雾气：可平铺 fbm 噪声做域扭曲 + 上飘 + 边缘/中心遮罩 + 一次性扫描光带。
// 用法：一张铺满卡面的 Image，材质实例由 DrainFx 创建并驱动 _Progress / _Intensity。
Shader "TurnCard/UICardDrain"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _NoiseTex ("Noise (RGBA)", 2D) = "gray" {}
        _ColorA ("Color A (deep crimson)", Color) = (0.42, 0.02, 0.06, 1)
        _ColorB ("Color B (bright red)", Color) = (1.0, 0.22, 0.16, 1)
        _Intensity ("Intensity", Range(0, 2)) = 1
        _Progress ("Sweep Progress (-1 = off)", Range(-1, 1)) = -1
        _EdgeOnly ("Edge Only", Range(0, 1)) = 0
        _NoiseScale ("Noise Scale", Float) = 1.0
        _FlowSpeed ("Flow Speed", Float) = 0.18
        _Warp ("Warp", Range(0, 1)) = 0.22
        _Softness ("Softness", Range(0.01, 1)) = 0.35
        _CardEdge ("Card Edge (xy ratio to quad)", Vector) = (1, 1, 0, 0)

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
        Blend SrcAlpha One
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
            float4 _CardEdge;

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
                float t = _Time.y;

                // 向上飘 + 横向缓慢摆动
                float2 flow = float2(sin(t * 0.35) * 0.02, -t * _FlowSpeed);

                // 域扭曲：先取一层低频噪声扰动 UV，再取细节层
                float2 n0 = tex2D(_NoiseTex, uv * _NoiseScale * 0.7 + flow).rg;
                float2 warp = (n0 - 0.5) * _Warp;
                float2 uv2 = uv * _NoiseScale + flow * 1.6 + warp;

                float n1 = tex2D(_NoiseTex, uv2).r;
                float n2 = tex2D(_NoiseTex, uv2 * 2.3 + float2(t * 0.07, -t * 0.11)).g;
                float mist = n1 * 0.62 + n2 * 0.38;
                mist = smoothstep(0.5 - _Softness * 0.5, 0.5 + _Softness * 0.5, mist);

                // 卡面矩形 SDF：dist < 0 在卡内、0 在卡边、> 0 在卡外
                float2 q = abs(uv - 0.5) * 2.0;
                float2 b = max(_CardEdge.xy, 0.001);
                float2 d = abs(q) - b;
                float dist = length(max(d, 0.0)) + min(max(d.x, d.y), 0.0);

                float pad = max(0.001, max(1.0 - b.x, 1.0 - b.y));
                // 离卡边越近越不透明：在卡边达到峰值，向内/向外按距离衰减
                float falloff = max(0.001, pad * 0.8);
                float edgeAlpha = exp(-pow(dist / falloff, 2.0));
                // 外层再收一道，保证挂点边界处已经是 0
                float outerFade = 1.0 - smoothstep(0.0, pad, max(dist, 0.0));
                // 远离卡边的地方进一步压暗，越远越接近全透明
                float farFade = 1.0 - smoothstep(0.35, 0.95, abs(dist) / pad);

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

                float3 rgb = lerp(_ColorA.rgb, _ColorB.rgb, saturate(n2 * 1.4 + band * 0.8));
                return fixed4(rgb, saturate(alpha));
            }
            ENDCG
        }
    }
}
