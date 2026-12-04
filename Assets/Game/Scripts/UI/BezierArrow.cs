using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TurnCard.Game.UI
{
    /// <summary>箭头的绘制风格。</summary>
    public enum ArrowStyle
    {
        /// <summary>平滑三角带（旧版，保留用于对照/回退）。</summary>
        Smooth,

        /// <summary>红色像素阶梯 + 面包屑虚线。</summary>
        Pixel,
    }

    /// <summary>
    /// 二次贝塞尔曲线箭头。用于拖拽有目标卡牌时指示目标。
    /// 坐标是自身 RectTransform 的局部坐标，外部通过 <see cref="SetPoints"/> 传入。
    ///
    /// Pixel 风格不是贴图，而是把曲线栅格化成「虚拟像素格子」再逐格画 quad：
    /// 采样曲线 → 取整到格子 → 虚线断点 → 线身加厚 → 箭头三角形填格 →
    /// 外扩 1 格描边。所有格子落在同一张 6 单位网格上，比卡牌的 4 单位网格更粗。
    ///
    /// 曲线是二次贝塞尔；箭头头部默认取弦方向（指着目标），不与曲线的末端切线绑定。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BezierArrow : MaskableGraphic
    {
        [Header("形态")]
        [SerializeField] private ArrowStyle m_Style = ArrowStyle.Pixel;
        [SerializeField] private float m_Width = 14f;
        [SerializeField] private float m_HeadLength = 34f;
        [SerializeField] private float m_HeadWidth = 32f;
        [SerializeField] private float m_Curve = 0.22f;
        [SerializeField] private int m_Segments = 24;

        [Header("像素栅格")]
        [Tooltip("一个虚拟像素的边长（UI 单位，1920 参考分辨率）")]
        [SerializeField] private float m_PixelSize = 6f;
        [Tooltip("线身厚度，单位是像素格")]
        [SerializeField] private int m_BodyPixels = 4;
        [Tooltip("箭头长度，单位是像素格")]
        [SerializeField] private int m_HeadPixels = 11;
        [Tooltip("箭头半张角（度）")]
        [SerializeField] private float m_HeadHalfAngle = 24f;
        [Tooltip("箭头朝向量化到 45° 的整数倍。会偏离目标方向最多 22.5°，默认关闭")]
        [SerializeField] private bool m_SnapHead45 = false;
        [SerializeField] private bool m_Outline = true;
        [SerializeField] private Color m_FillColor = new Color32(214, 58, 50, 255);
        [SerializeField] private Color m_EdgeColor = new Color32(48, 10, 10, 255);

        [Header("面包屑虚线")]
        [SerializeField] private bool m_Dashed = true;
        [Tooltip("实心几格")]
        [SerializeField] private int m_DashOn = 4;
        [Tooltip("留空几格（会被描边吃掉 2 格，实际视觉空隙 = 该值 - 2）")]
        [SerializeField] private int m_DashOff = 5;

        private Vector2 m_Start;
        private Vector2 m_End;
        // 箭身末端的点与切线，供箭头定位/定向
        private Vector2 m_TailPoint;
        private Vector2 m_TailDirection;

        // 每帧重建时复用，避免拖拽期间产生 GC
        private readonly List<Vector2> m_Path = new List<Vector2>(1024);
        private readonly List<Vector2Int> m_Cache = new List<Vector2Int>(2048);
        private readonly HashSet<Vector2Int> m_Body = new HashSet<Vector2Int>();
        private readonly HashSet<Vector2Int> m_Head = new HashSet<Vector2Int>();
        private readonly HashSet<Vector2Int> m_Edge = new HashSet<Vector2Int>();

        public float Width
        {
            get => m_Width;
            set { m_Width = value; SetVerticesDirty(); }
        }

        public float Curve
        {
            get => m_Curve;
            set { m_Curve = value; SetVerticesDirty(); }
        }

        public ArrowStyle Style
        {
            get => m_Style;
            set { m_Style = value; SetVerticesDirty(); }
        }

        /// <summary>一个虚拟像素的边长（UI 单位）。</summary>
        public float PixelSize
        {
            get => m_PixelSize;
            set { m_PixelSize = Mathf.Max(1f, value); SetVerticesDirty(); }
        }

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
        }

        public void SetPoints(Vector2 start, Vector2 end)
        {
            m_Start = start;
            m_End = end;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();

            if ((m_End - m_Start).magnitude < 2f)
            {
                return;
            }

            if (m_Style == ArrowStyle.Pixel)
            {
                PopulatePixel(vh);
            }
            else
            {
                PopulateSmooth(vh);
            }
        }

        // ---------------------------------------------------------------- 平滑风格

        private void PopulateSmooth(VertexHelper vh)
        {
            // 控制点沿弦的中垂线偏移，并强制取「朝上」那一侧，
            // 这样无论指针在哪个方位，弧线都是向上凸起。
            Vector2 control = ComputeControl(m_Start, m_End, m_Curve);

            int segments = Mathf.Max(2, m_Segments);
            var points = new Vector2[segments + 1];
            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                points[i] = Quadratic(m_Start, control, m_End, t);
            }

            // 线身
            int baseIndex = 0;
            for (int i = 0; i <= segments; i++)
            {
                Vector2 previous = points[Mathf.Max(0, i - 1)];
                Vector2 next = points[Mathf.Min(segments, i + 1)];
                Vector2 tangent = next - previous;
                Vector2 normal = tangent.sqrMagnitude > 0.000001f
                    ? new Vector2(-tangent.y, tangent.x).normalized
                    : Vector2.up;

                float half = m_Width * 0.5f;
                vh.AddVert(points[i] + normal * half, color, Vector2.zero);
                vh.AddVert(points[i] - normal * half, color, Vector2.zero);
            }

            for (int i = 0; i < segments; i++)
            {
                int a = baseIndex + i * 2;
                int b = a + 1;
                int c = a + 2;
                int d = a + 3;
                vh.AddTriangle(a, c, b);
                vh.AddTriangle(b, c, d);
            }

            // 箭头：沿曲线末端切线
            int headIndex = (segments + 1) * 2;
            Vector2 tipTangent = (points[segments] - points[segments - 1]).normalized;
            Vector2 headNormal = new Vector2(-tipTangent.y, tipTangent.x);
            Vector2 headBase = m_End - tipTangent * m_HeadLength;

            vh.AddVert(m_End, color, Vector2.zero);
            vh.AddVert(headBase + headNormal * (m_HeadWidth * 0.5f), color, Vector2.zero);
            vh.AddVert(headBase - headNormal * (m_HeadWidth * 0.5f), color, Vector2.zero);
            vh.AddTriangle(headIndex, headIndex + 1, headIndex + 2);
        }

        // ---------------------------------------------------------------- 像素风格

        private void PopulatePixel(VertexHelper vh)
        {
            m_Body.Clear();
            m_Head.Clear();
            m_Edge.Clear();

            float pixel = Mathf.Max(1f, m_PixelSize);
            Vector2 control = ComputeControl(m_Start, m_End, m_Curve);

            BuildPath(control, pixel);
            float pathLength = MeasurePath();

            float headLength = Mathf.Min(m_HeadPixels * pixel, pathLength * 0.6f);
            // 箭身正好停在箭头底边，不塞进箭头里（塞进去的话箭身的描边会从箭头两侧冒出来）
            float dashStop = Mathf.Max(0f, pathLength - headLength);

            m_TailPoint = m_End;
            m_TailDirection = m_End - m_Start;
            StrokeDashedPath(pixel, dashStop);
            DilateBody(pixel);

            if (m_HeadPixels > 0)
            {
                // 箭头坐在箭身末端，朝向 = 箭身末端切线：箭身和箭头永远是一条线
                Vector2 axis = m_TailDirection.sqrMagnitude > 0.000001f
                    ? m_TailDirection
                    : m_End - m_Start;
                axis.Normalize();
                RasterizeHead(m_TailPoint + axis * headLength, axis, pixel, headLength);
            }

            if (m_Outline)
            {
                BuildOutline();
                EmitCells(vh, m_Edge, Tint(m_EdgeColor), pixel);
            }

            Color fill = Tint(m_FillColor);
            EmitCells(vh, m_Body, fill, pixel);
            EmitCells(vh, m_Head, fill, pixel);
        }

        /// <summary>
        /// 色板乘上 Graphic.color，外部仍可用 color 做整体染色/淡出，默认白色等于原色。
        /// （uGUI 不会把 Graphic.color 推到 CanvasRenderer，自定义网格必须自己乘。）
        /// </summary>
        private Color Tint(Color palette)
        {
            return new Color(
                palette.r * color.r,
                palette.g * color.g,
                palette.b * color.b,
                palette.a * color.a);
        }

        private void BuildPath(Vector2 control, float pixel)
        {
            m_Path.Clear();

            float distance = (m_End - m_Start).magnitude;
            // 步长小于半格，保证相邻采样跨不过一个格子
            int samples = Mathf.Clamp(Mathf.CeilToInt(distance / (pixel * 0.3f)), 8, 1200);
            for (int i = 0; i <= samples; i++)
            {
                m_Path.Add(Quadratic(m_Start, control, m_End, i / (float)samples));
            }
        }

        private float MeasurePath()
        {
            float length = 0f;
            for (int i = 1; i < m_Path.Count; i++)
            {
                length += Vector2.Distance(m_Path[i - 1], m_Path[i]);
            }

            return length;
        }

        /// <summary>
        /// 沿曲线铺 1 格宽的像素骨架，按 m_DashOn/m_DashOff 的节奏断开；
        /// 同一条实线段内用 Bresenham 补格，保证 4 邻域连通。
        /// </summary>
        private void StrokeDashedPath(float pixel, float stopAt)
        {
            // m_DashOn <= 0 视为不要虚线，整条铺满
            int on = m_DashOn > 0 ? m_DashOn : 0;
            int period = m_Dashed && on > 0 ? on + Mathf.Max(1, m_DashOff) : 0;

            float traveled = 0f;
            bool hasPrevious = false;
            Vector2Int previous = default;

            for (int i = 1; i < m_Path.Count; i++)
            {
                traveled += Vector2.Distance(m_Path[i - 1], m_Path[i]);
                if (traveled > stopAt)
                {
                    break;
                }

                if (period > 0)
                {
                    // 相位从箭头底部往回排，保证最后一颗面包屑一定贴住箭头
                    int phase = (int)((stopAt - traveled) / pixel) % period;
                    if (phase >= on)
                    {
                        hasPrevious = false;
                        continue;
                    }
                }

                Vector2Int cell = ToCell(m_Path[i], pixel);
                if (hasPrevious && cell != previous)
                {
                    StrokeLine(previous, cell);
                }
                else
                {
                    m_Body.Add(cell);
                }

                m_TailPoint = m_Path[i];
                m_TailDirection = m_Path[i] - m_Path[i - 1];
                previous = cell;
                hasPrevious = true;
            }
        }

        /// <summary>
        /// 线身加厚：把 1 格宽的骨架按方形刷子膨胀成 m_BodyPixels 格厚。
        /// 刷子左右 / 上下各取「少一边」，所以偶数和奇数厚度都能画出来
        /// （厚度 3 → 3×3，厚度 4 → 4×4）。
        /// </summary>
        private void DilateBody(float pixel)
        {
            int thickness = Mathf.Max(1, m_BodyPixels);
            if (thickness <= 1 || m_Body.Count == 0)
            {
                return;
            }

            int low = -(thickness - 1) / 2;
            int high = thickness / 2;

            m_Cache.Clear();
            m_Cache.AddRange(m_Body);
            for (int i = 0; i < m_Cache.Count; i++)
            {
                Vector2Int cell = m_Cache[i];
                for (int dy = low; dy <= high; dy++)
                {
                    for (int dx = low; dx <= high; dx++)
                    {
                        if (dx == 0 && dy == 0)
                        {
                            continue;
                        }

                        m_Body.Add(new Vector2Int(cell.x + dx, cell.y + dy));
                    }
                }
            }
        }

        /// <summary>箭头：底边中心坐在 tip - direction * headLength 上，把三角形逐格填满。</summary>
        private void RasterizeHead(Vector2 tip, Vector2 axis, float pixel, float headLength)
        {
            Vector2 direction = axis;
            if (direction.sqrMagnitude < 0.000001f)
            {
                return;
            }

            direction.Normalize();

            // 量化到 45°：像素三角只走 8 个方向，边缘不会出现半格台阶。
            // 代价是箭头会偏离目标方向最多 22.5°，所以默认关闭。
            if (m_SnapHead45)
            {
                const float step = Mathf.PI * 0.25f;
                float angle = Mathf.Round(Mathf.Atan2(direction.y, direction.x) / step) * step;
                direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }

            float halfWidth = headLength * Mathf.Tan(m_HeadHalfAngle * Mathf.Deg2Rad);
            Vector2 normal = new Vector2(-direction.y, direction.x);
            Vector2Int tipCell = ToCell(tip, pixel);
            int radius = Mathf.CeilToInt(headLength / pixel) + 2;

            for (int cy = tipCell.y - radius; cy <= tipCell.y + radius; cy++)
            {
                for (int cx = tipCell.x - radius; cx <= tipCell.x + radius; cx++)
                {
                    Vector2 offset = CellCenter(cx, cy, pixel) - tip;
                    float along = Vector2.Dot(offset, direction);
                    if (along > 0f || along < -headLength)
                    {
                        continue;
                    }

                    float allowed = (-along / headLength) * halfWidth;
                    if (Mathf.Abs(Vector2.Dot(offset, normal)) <= allowed)
                    {
                        m_Head.Add(new Vector2Int(cx, cy));
                    }
                }
            }
        }

        /// <summary>描边：4 邻域里贴着实体格子、自身不是实体的那一圈。</summary>
        private void BuildOutline()
        {
            m_Cache.Clear();
            m_Cache.AddRange(m_Body);
            m_Cache.AddRange(m_Head);

            for (int i = 0; i < m_Cache.Count; i++)
            {
                Vector2Int cell = m_Cache[i];
                AddEdgeIfEmpty(cell, 1, 0);
                AddEdgeIfEmpty(cell, -1, 0);
                AddEdgeIfEmpty(cell, 0, 1);
                AddEdgeIfEmpty(cell, 0, -1);
            }
        }

        private void AddEdgeIfEmpty(Vector2Int cell, int dx, int dy)
        {
            var neighbour = new Vector2Int(cell.x + dx, cell.y + dy);
            if (!m_Body.Contains(neighbour) && !m_Head.Contains(neighbour))
            {
                m_Edge.Add(neighbour);
            }
        }

        private void EmitCells(VertexHelper vh, HashSet<Vector2Int> cells, Color color, float pixel)
        {
            if (cells.Count == 0)
            {
                return;
            }

            float half = pixel * 0.5f;
            foreach (Vector2Int cell in cells)
            {
                Vector2 center = CellCenter(cell.x, cell.y, pixel);
                int index = vh.currentVertCount;
                vh.AddVert(new Vector3(center.x - half, center.y - half, 0f), color, Vector2.zero);
                vh.AddVert(new Vector3(center.x - half, center.y + half, 0f), color, Vector2.zero);
                vh.AddVert(new Vector3(center.x + half, center.y + half, 0f), color, Vector2.zero);
                vh.AddVert(new Vector3(center.x + half, center.y - half, 0f), color, Vector2.zero);
                vh.AddTriangle(index, index + 1, index + 2);
                vh.AddTriangle(index, index + 2, index + 3);
            }
        }

        private static Vector2Int ToCell(Vector2 point, float pixel)
        {
            return new Vector2Int(
                Mathf.RoundToInt(point.x / pixel),
                Mathf.RoundToInt(point.y / pixel));
        }

        private static Vector2 CellCenter(int cellX, int cellY, float pixel)
        {
            return new Vector2(cellX * pixel, cellY * pixel);
        }

        /// <summary>Bresenham：把两个格子之间补齐，保证实线段不断开。</summary>
        private void StrokeLine(Vector2Int from, Vector2Int to)
        {
            int dx = Mathf.Abs(to.x - from.x);
            int dy = -Mathf.Abs(to.y - from.y);
            int stepX = from.x < to.x ? 1 : -1;
            int stepY = from.y < to.y ? 1 : -1;
            int error = dx + dy;
            Vector2Int cell = from;

            while (true)
            {
                m_Body.Add(cell);
                if (cell == to)
                {
                    return;
                }

                int doubled = error * 2;
                if (doubled >= dy)
                {
                    error += dy;
                    cell.x += stepX;
                }

                if (doubled <= dx)
                {
                    error += dx;
                    cell.y += stepY;
                }
            }
        }

        // ---------------------------------------------------------------- 几何

        private static Vector2 Quadratic(Vector2 a, Vector2 b, Vector2 c, float t)
        {
            float u = 1f - t;
            return u * u * a + 2f * u * t * b + t * t * c;
        }

        /// <summary>
        /// 计算二次贝塞尔的控制点：沿弦的中垂线偏移，并强制取朝上的一侧，
        /// 保证弧线在任何方位下都是「上突」的。抽成静态方法便于单独验证。
        /// </summary>
        public static Vector2 ComputeControl(Vector2 start, Vector2 end, float curve)
        {
            Vector2 delta = end - start;
            float distance = delta.magnitude;
            if (distance < 0.0001f)
            {
                return (start + end) * 0.5f;
            }

            Vector2 direction = delta / distance;
            Vector2 perpendicular = new Vector2(-direction.y, direction.x);

            // 中垂线有两个方向，取朝上的那个
            if (perpendicular.y < 0f)
            {
                perpendicular = -perpendicular;
            }

            // 目标接近正上方时中垂线接近水平，向垂直方向混合，避免弧线朝两侧歪
            perpendicular = (perpendicular + Vector2.up * 0.45f).normalized;

            return (start + end) * 0.5f + perpendicular * (distance * curve);
        }
    }
}
