// 复古像素感后处理（内置渲染管线 / 屏幕空间全屏 Blit）
//
// 设计原则：把「像素感」拆成 6 个互不依赖的图层，每层都有一个 0..1 的强度，
// 0 就等于该层完全关闭。这样可以逐层烘焙出自己想要的手感，而不是只能整体开关。
//
//   L1 扫描线 / 荫罩   —— CRT 的横向亮暗带 + RGB 荧光栅格
//   L2 像素格          —— 每个「逻辑像素」画一圈暗边，制造块状轮廓
//   L3 桶形畸变        —— 屏幕鼓起的球面感（附带边缘羽化，避免采样出界）
//   L4 色散            —— RGB 三通道水平错位，越靠边越明显
//   L5 Bloom           —— 亮部外溢，让金色/高光有「发光」的 CRT 味
//   L6 噪点            —— 动态颗粒，压掉大面积纯色的塑料感
//
// 注意：真正把画面「降采样成马赛克」的像素化（_PixelateStrength）默认关闭，
// 因为它会同时毁掉 TMP 的文字。想要更块状，优先加 L2 而不是开它。
Shader "TurnCard/RetroPixelPost"
{
    Properties
    {
        _MainTex ("Base (RGB)", 2D) = "white" {}

        [Header(Master)]
        _Intensity ("主强度 (0 = off)", Range(0, 1)) = 1

        [Header(L1 Scanline Grille)]
        _ScanlineDensity ("扫描线密度 (lines per screen height)", Range(0.1, 2)) = 0.75
        _ScanlineStrength ("扫描线强度", Range(0, 1)) = 0.35
        _GrilleStrength ("RGB 栅格强度", Range(0, 1)) = 0.25

        [Header(L2 Pixel Cell)]
        _CellStrength ("像素格强度", Range(0, 1)) = 0.0
        _CellCount ("像素格数量 (纵向)", Float) = 270

        [Header(L3 Barrel)]
        _Barrel ("畸变量", Range(0, 0.25)) = 0.03
        _Feather ("边缘羽化", Range(0.001, 0.3)) = 0.02

        [Header(L4 Chroma)]
        _Chroma ("色散强度 (像素)", Range(0, 6)) = 0.35

        [Header(L5 Bloom)]
        _Bloom ("Bloom 强度", Range(0, 1)) = 0.25
        _BloomThreshold ("Bloom 阈值", Range(0, 1)) = 0.7

        [Header(L6 Grain)]
        _Grain ("噪点强度", Range(0, 0.3)) = 0.04

        [Header(Tone)]
        _Contrast ("对比度", Range(0.5, 2)) = 1.05
        _Saturation ("饱和度", Range(0, 2)) = 1.0
        _Brightness ("亮度", Range(-0.3, 0.3)) = 0.0
        _Vignette ("暗角", Range(0, 1)) = 0.2

        [Header(Optional Pixelate)]
        _PixelateStrength ("像素化强度 (会毁字, 慎用)", Range(0, 1)) = 0
        _PixelateRes ("像素化纵向分辨率", Float) = 540
    }

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always
        Blend Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            // TC_LINEAR: 项目是 Linear 色彩空间时由 C# 打开。
            // 图片后处理里所有"调色"类运算都必须在感知(sRGB)空间做,
            // 否则像 (x-0.5)*contrast+0.5 这种以 0.5 为中点的曲线,
            // 作用在线性空间的暗部会算出负数, 直接把背景压成纯黑。
            #pragma multi_compile _ TC_LINEAR
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            float _Intensity;

            float _ScanlineDensity;
            float _ScanlineStrength;
            float _GrilleStrength;

            float _CellStrength;
            float _CellCount;

            float _Barrel;
            float _Feather;

            float _Chroma;

            float _Bloom;
            float _BloomThreshold;

            float _Grain;

            float _Contrast;
            float _Saturation;
            float _Brightness;
            float _Vignette;

            float _PixelateStrength;
            float _PixelateRes;

            static const float TAU = 6.28318530718;

            // 便宜好用的 2D 哈希, 噪点用
            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // 线性 <-> sRGB 近似转换 (正式公式, 不是 2.2 幂近似, 免得暗部偏色)
            float3 ToSrgb(float3 c)
            {
                c = max(c, 0.0);
                return lerp(c * 12.92, 1.055 * pow(c, 1.0 / 2.4) - 0.055, step(0.0031308, c));
            }

            float3 FromSrgb(float3 c)
            {
                c = max(c, 0.0);
                return lerp(c / 12.92, pow((c + 0.055) / 1.055, 2.4), step(0.04045, c));
            }

            // 统一把采样值搬到感知空间参与运算, 输出前再搬回去
            float3 ToWorking(float3 c)
            {
            #ifdef TC_LINEAR
                return ToSrgb(c);
            #else
                return c;
            #endif
            }

            float3 FromWorking(float3 c)
            {
            #ifdef TC_LINEAR
                return FromSrgb(c);
            #else
                return c;
            #endif
            }

            // 桶形畸变: 以中心为原点, r2 越大越往外拉
            float2 ApplyBarrel(float2 uv, float amount)
            {
                float2 c = uv * 2.0 - 1.0;
                float r2 = dot(c, c);
                c *= (1.0 - amount * r2);
                return c * 0.5 + 0.5;
            }

            // L1: 横向扫描带 (频率按设备像素算, 否则就变成全屏渐变)
            float ScanlineWave(float2 uv)
            {
                float rows = uv.y * max(_ScreenParams.y, 1.0) * _ScanlineDensity;
                return 0.5 + 0.5 * sin(rows * TAU);
            }

            // L1: 纵向 RGB 荧光栅格 (每 3 个设备像素一个 RGB 三元组)
            float3 GrilleWave(float2 uv)
            {
                float phase = uv.x * max(_ScreenParams.x, 1.0) * TAU / 3.0;
                return 0.5 + 0.5 * sin(phase + float3(0.0, TAU / 3.0, TAU * 2.0 / 3.0));
            }

            // L2: 每个逻辑像素画一圈暗边
            float CellEdge(float2 uv)
            {
                float aspect = _ScreenParams.x / max(_ScreenParams.y, 1.0);
                float2 cell = uv * float2(_CellCount * aspect, _CellCount);
                float2 f = frac(cell);
                float2 d = min(f, 1.0 - f);
                return smoothstep(0.0, 0.14, min(d.x, d.y));
            }

            float4 frag(v2f_img i) : SV_Target
            {
                float2 uv0 = i.uv;                 // 未畸变的原始坐标 (取"原图"用)

                // ---- L3 桶形畸变 ----
                float2 uv = ApplyBarrel(uv0, _Barrel);

                // ---- L4 色散: R/B 反向水平偏移 ----
                // 用 radial 而不是 (0.5+radial) 做系数: 屏幕中心为 0, 所以居中的文字完全不受影响,
                // 只有靠近边缘的内容才出现彩边 —— 这是 CRT 的真实行为, 也保住了文字可读性
                float2 fromCenter = uv * 2.0 - 1.0;
                float radial = dot(fromCenter, fromCenter);
                float2 chromaOffset = float2(_Chroma * _MainTex_TexelSize.x * radial, 0.0);

                // ---- 真·像素化: 把画面切成格子, 每格取块内平均 ----
                // 用块内 2x2 平均而不是点采样 —— 点采样在动态画面上会闪, 平均更接近
                // "先渲染低分辨率再放大"的真实观感
                float3 col;
                if (_PixelateStrength > 0.0001)
                {
                    float aspect = _ScreenParams.x / max(_ScreenParams.y, 1.0);
                    float2 res = float2(max(_PixelateRes * aspect, 1.0), max(_PixelateRes, 1.0));
                    float2 block = 1.0 / res;
                    float2 center = (floor(uv * res) + 0.5) * block;
                    float2 d = block * 0.25;

                    float3 blockCol = 0.0;
                    blockCol += tex2D(_MainTex, center + float2(-d.x, -d.y)).rgb;
                    blockCol += tex2D(_MainTex, center + float2( d.x, -d.y)).rgb;
                    blockCol += tex2D(_MainTex, center + float2(-d.x,  d.y)).rgb;
                    blockCol += tex2D(_MainTex, center + float2( d.x,  d.y)).rgb;
                    blockCol *= 0.25;

                    float3 direct;
                    direct.r = tex2D(_MainTex, uv + chromaOffset).r;
                    direct.g = tex2D(_MainTex, uv).g;
                    direct.b = tex2D(_MainTex, uv - chromaOffset).b;

                    col = lerp(direct, blockCol, _PixelateStrength);
                }
                else
                {
                    col.r = tex2D(_MainTex, uv + chromaOffset).r;
                    col.g = tex2D(_MainTex, uv).g;
                    col.b = tex2D(_MainTex, uv - chromaOffset).b;
                }
                col = ToWorking(col);

                // ---- L5 Bloom: 亮部外溢 ----
                if (_Bloom > 0.0001)
                {
                    float3 bl = 0.0;
                    float2 radius = _MainTex_TexelSize.xy * 7.0;
                    [unroll]
                    for (int k = 0; k < 8; k++)
                    {
                        float a = (float)k * (TAU / 8.0);
                        float2 o = float2(cos(a), sin(a)) * radius;
                        bl += max(0.0, ToWorking(tex2D(_MainTex, uv + o).rgb) - _BloomThreshold);
                    }
                    col += (bl / 8.0) * _Bloom * 1.6;
                }

                // ---- L1 扫描线 + 荫罩 ----
                if (_ScanlineStrength > 0.0001 || _GrilleStrength > 0.0001)
                {
                    // 两条波形的均值都归一化到 1, 所以强度只改观感不改整体亮度
                    float scan = lerp(1.0, 0.55 + 0.9 * ScanlineWave(uv), _ScanlineStrength);
                    float3 grille = lerp(float3(1.0, 1.0, 1.0), 0.5 + 1.0 * GrilleWave(uv), _GrilleStrength);
                    col *= scan * grille;
                }

                // ---- L2 像素格 ----
                if (_CellStrength > 0.0001)
                {
                    col *= lerp(1.0, CellEdge(uv), _CellStrength);
                }

                // ---- 调色 ----
                col = (col - 0.5) * _Contrast + 0.5 + _Brightness;
                float lum = dot(col, float3(0.299, 0.587, 0.114));
                col = lerp(lum.xxx, col, _Saturation);

                // ---- L6 噪点 ----
                // 按亮度加权: 纯黑背景保持干净, 颗粒只落在有内容的地方, 避免暗色 UI 变"脏"
                if (_Grain > 0.0001)
                {
                    float n = Hash21(uv0 * _ScreenParams.xy + frac(_Time.y) * 3571.0);
                    float grainMask = saturate(dot(col, float3(0.333, 0.333, 0.333)) * 2.5);
                    col += (n - 0.5) * _Grain * 2.0 * grainMask;
                }

                // ---- 暗角 ----
                if (_Vignette > 0.0001)
                {
                    float vig = 1.0 - _Vignette * pow(saturate(radial * 0.5), 1.5);
                    col *= vig;
                }

                // ---- 边缘羽化: 畸变后靠近边界的区域压黑, 避免采样出界 ----
                if (_Barrel > 0.0001)
                {
                    float2 c = abs(fromCenter);
                    float edge = (1.0 - smoothstep(1.0 - _Feather, 1.0, c.x))
                               * (1.0 - smoothstep(1.0 - _Feather, 1.0, c.y));
                    col *= edge;
                }

                // ---- 与原始画面按主强度混合 ----
                float3 original = ToWorking(tex2D(_MainTex, uv0).rgb);
                return float4(FromWorking(lerp(original, col, _Intensity)), 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
