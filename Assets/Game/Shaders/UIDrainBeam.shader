// 抽血光束：从玩家血条飞向敌人卡的一条流动紫光。
// 一张拉伸的 quad，uv.x 横跨、uv.y 沿长度；边缘羽化 + 噪声流动 + 头部亮斑。
Shader "TurnCard/UIDrainBeam"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _NoiseTex ("Noise (RGBA)", 2D) = "gray" {}
        _ColorA ("Color A (tail)", Color) = (0.45, 0.10, 0.75, 1)
        _ColorB ("Color B (head)", Color) = (1.0, 0.45, 1.0, 1)
        _Intensity ("Intensity", Range(0, 3)) = 1
        _Progress ("Head Progress (0..1)", Range(0, 1)) = 1
        _Thickness ("Thickness", Range(0.05, 1)) = 0.55
        _Softness ("Softness", Range(0.01, 1)) = 0.45
        _FlowSpeed ("Flow Speed", Float) = 0.9
        _Wobble ("Wobble", Range(0, 0.2)) = 0.04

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
            float _Thickness;
            float _Softness;
            float _FlowSpeed;
            float _Wobble;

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

                // 横向摆动，让光束不是一条直尺
                float wobble = sin(uv.y * 6.2831 + t * 2.2) * _Wobble;

                // 横截面：中心亮、边缘羽化
                float across = abs(uv.x - 0.5 + wobble) * 2.0;
                float core = 1.0 - smoothstep(0.0, _Thickness, across);
                float halo = 1.0 - smoothstep(_Thickness * 0.6, 1.0, across);

                // 沿长度滚动的噪声，做出「流动的丝」
                float n = tex2D(_NoiseTex, float2(uv.x * 2.0 + t * 0.15, uv.y * 3.0 - t * _FlowSpeed)).r;
                float streak = lerp(1.0, 0.45 + 0.9 * n, _Softness);

                // 生长：uv.y > _Progress 的部分还没长出来
                float grow = 1.0 - smoothstep(_Progress - 0.06, _Progress, uv.y);

                // 头部亮斑
                float head = exp(-pow((uv.y - _Progress) * 14.0, 2.0));

                float alpha = (core * 1.15 + halo * 0.45) * streak * grow * _Intensity;
                alpha += head * core * 0.9 * _Intensity;

                float3 rgb = lerp(_ColorB.rgb, _ColorA.rgb, saturate(uv.y * 0.9 + head));
                rgb += head * 0.35;

                return fixed4(rgb, saturate(alpha) * i.color.a);
            }
            ENDCG
        }
    }
}
