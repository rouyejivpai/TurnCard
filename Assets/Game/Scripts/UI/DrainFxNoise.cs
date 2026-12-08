using UnityEngine;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 程序化噪声：生成一张可平铺的 fbm 贴图（R=fbm、G=偏移 fbm、B=细节层）。
    /// 不依赖美术资源，避免把二进制图塞进仓库；只在第一次用到时生成一次。
    /// </summary>
    public static class DrainFxNoise
    {
        private const int Size = 256;
        private static Texture2D s_Texture;

        public static Texture2D Texture
        {
            get
            {
                if (s_Texture == null)
                {
                    s_Texture = Build();
                }

                return s_Texture;
            }
        }

        private static Texture2D Build()
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true)
            {
                name = "DrainFxFbm",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
            };

            float[] r = Contrast(ZoomCrop(Fbm(4, 5, 11), 2f), 0.52f, 0.86f);
            float[] g = Contrast(ZoomCrop(Fbm(6, 4, 977), 2f), 0.5f, 0.85f);
            float[] b = ZoomCrop(Fbm(16, 3, 4241), 2f);

            var pixels = new Color32[Size * Size];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = new Color32(
                    (byte)Mathf.Clamp(r[i] * 255f, 0f, 255f),
                    (byte)Mathf.Clamp(g[i] * 255f, 0f, 255f),
                    (byte)Mathf.Clamp(b[i] * 255f, 0f, 255f),
                    255);
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>
        /// 取一张噪声的中心局部放大成整张：局部细节被放大后频率变低，
        /// 雾看起来是大团而不是细密颗粒。
        /// </summary>
        private static float[] ZoomCrop(float[] source, float zoom)
        {
            int cropSize = Mathf.Clamp(Mathf.RoundToInt(Size / Mathf.Max(1f, zoom)), 2, Size);
            int offset = (Size - cropSize) / 2;
            var result = new float[Size * Size];

            for (int y = 0; y < Size; y++)
            {
                float sy = offset + (y + 0.5f) * cropSize / Size - 0.5f;
                int y0 = Mathf.Clamp(Mathf.FloorToInt(sy), 0, Size - 1);
                int y1 = Mathf.Clamp(y0 + 1, 0, Size - 1);
                float ty = Mathf.Clamp01(sy - y0);

                for (int x = 0; x < Size; x++)
                {
                    float sx = offset + (x + 0.5f) * cropSize / Size - 0.5f;
                    int x0 = Mathf.Clamp(Mathf.FloorToInt(sx), 0, Size - 1);
                    int x1 = Mathf.Clamp(x0 + 1, 0, Size - 1);
                    float tx = Mathf.Clamp01(sx - x0);

                    float top = Mathf.Lerp(source[y0 * Size + x0], source[y0 * Size + x1], tx);
                    float bottom = Mathf.Lerp(source[y1 * Size + x0], source[y1 * Size + x1], tx);
                    result[y * Size + x] = Mathf.Lerp(top, bottom, ty);
                }
            }

            return result;
        }

        /// <summary>
        /// 稀疏化：把中间调压掉，只留下少数高值区域。
        /// 不做这一步，fbm 大部分像素都在中间灰，转成 alpha 就是一整片有色面积。
        /// </summary>
        private static float[] Contrast(float[] source, float low, float high)
        {
            var result = new float[source.Length];
            for (int i = 0; i < source.Length; i++)
            {
                float t = Mathf.InverseLerp(low, high, source[i]);
                result[i] = t * t * (3f - 2f * t);
            }

            return result;
        }

        private static float[] Fbm(int baseCells, int octaves, int seed)
        {
            var total = new float[Size * Size];
            float amp = 1f;
            float norm = 0f;
            int cells = baseCells;

            for (int o = 0; o < octaves; o++)
            {
                float[] layer = ValueNoise(cells, seed + o * 131);
                for (int i = 0; i < total.Length; i++)
                {
                    total[i] += layer[i] * amp;
                }

                norm += amp;
                amp *= 0.5f;
                cells *= 2;
            }

            for (int i = 0; i < total.Length; i++)
            {
                total[i] = Mathf.Clamp01(total[i] / norm);
            }

            return total;
        }

        private static float[] ValueNoise(int cells, int seed)
        {
            var rng = new System.Random(seed);
            var grid = new float[cells * cells];
            for (int i = 0; i < grid.Length; i++)
            {
                grid[i] = (float)rng.NextDouble();
            }

            var result = new float[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                float fy = y / (float)Size * cells;
                int y0 = Mathf.FloorToInt(fy);
                float ty = fy - y0;
                ty = ty * ty * (3f - 2f * ty);
                int y1 = (y0 + 1) % cells;

                for (int x = 0; x < Size; x++)
                {
                    float fx = x / (float)Size * cells;
                    int x0 = Mathf.FloorToInt(fx);
                    float tx = fx - x0;
                    tx = tx * tx * (3f - 2f * tx);
                    int x1 = (x0 + 1) % cells;

                    float g00 = grid[y0 * cells + x0];
                    float g10 = grid[y0 * cells + x1];
                    float g01 = grid[y1 * cells + x0];
                    float g11 = grid[y1 * cells + x1];

                    float top = Mathf.Lerp(g00, g10, tx);
                    float bottom = Mathf.Lerp(g01, g11, tx);
                    result[y * Size + x] = Mathf.Lerp(top, bottom, ty);
                }
            }

            return result;
        }
    }
}
