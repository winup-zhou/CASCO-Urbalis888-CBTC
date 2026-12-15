using System;
using System.Numerics;

namespace Urbalis888.Display
{
    /// <summary>
    /// 面板坐标系中的四边形。四个顶点按左上、右上、右下、左下的顺序。
    /// </summary>
    /// <remarks>
    /// 移植自 JREMonitors 的 <c>Quad2D</c>（MIT）。坐标单位与 BVE 的 Panel 文件一致。
    /// </remarks>
    public struct Quad
    {
        public Vector2 TopLeft;
        public Vector2 TopRight;
        public Vector2 BottomRight;
        public Vector2 BottomLeft;

        public Quad(Vector2 topLeft, Vector2 topRight, Vector2 bottomRight, Vector2 bottomLeft)
        {
            TopLeft = topLeft;
            TopRight = topRight;
            BottomRight = bottomRight;
            BottomLeft = bottomLeft;
        }

        public Vector2[] Corners => new[] { TopLeft, TopRight, BottomRight, BottomLeft };

        /// <summary>生成一个轴对齐矩形四边形。</summary>
        public static Quad FromRect(float x, float y, float width, float height)
        {
            return new Quad(
                new Vector2(x, y),
                new Vector2(x + width, y),
                new Vector2(x + width, y + height),
                new Vector2(x, y + height));
        }

        public float Width
        {
            get
            {
                GetAabb(out var minX, out var maxX, out var minY, out var maxY, out _, out _);
                return maxX - minX;
            }
        }

        public float Height
        {
            get
            {
                GetAabb(out var minX, out var maxX, out var minY, out var maxY, out _, out _);
                return maxY - minY;
            }
        }

        public void GetAabb(out float minX, out float maxX, out float minY, out float maxY, out int width, out int height)
        {
            minX = Math.Min(Math.Min(TopLeft.X, TopRight.X), Math.Min(BottomLeft.X, BottomRight.X));
            maxX = Math.Max(Math.Max(TopLeft.X, TopRight.X), Math.Max(BottomLeft.X, BottomRight.X));
            minY = Math.Min(Math.Min(TopLeft.Y, TopRight.Y), Math.Min(BottomLeft.Y, BottomRight.Y));
            maxY = Math.Max(Math.Max(TopLeft.Y, TopRight.Y), Math.Max(BottomLeft.Y, BottomRight.Y));
            width = (int)Math.Ceiling(maxX - minX);
            height = (int)Math.Ceiling(maxY - minY);
        }

        private const float Epsilon = 1e-6f;

        /// <summary>
        /// 计算把 (0,0)-(srcWidth,srcHeight) 的源矩形映射到本四边形的单应性矩阵。
        /// </summary>
        public Matrix4x4 ToHomographyMatrix(float srcWidth, float srcHeight)
        {
            var p0 = TopLeft;
            var p1 = TopRight;
            var p2 = BottomRight;
            var p3 = BottomLeft;

            var dx1 = p1.X - p2.X;
            var dx2 = p3.X - p2.X;
            var dy1 = p1.Y - p2.Y;
            var dy2 = p3.Y - p2.Y;
            var sumX = p0.X - p1.X + p2.X - p3.X;
            var sumY = p0.Y - p1.Y + p2.Y - p3.Y;

            float a, b, c, d, e, f, g, h;
            if (Math.Abs(sumX) < Epsilon && Math.Abs(sumY) < Epsilon)
            {
                a = p1.X - p0.X;
                b = p2.X - p1.X;
                c = p0.X;
                d = p1.Y - p0.Y;
                e = p2.Y - p1.Y;
                f = p0.Y;
                g = 0f;
                h = 0f;
            }
            else
            {
                var det = dx1 * dy2 - dx2 * dy1;
                if (Math.Abs(det) < Epsilon) return Matrix4x4.Identity;

                g = (sumX * dy2 - sumY * dx2) / det;
                h = (dx1 * sumY - dy1 * sumX) / det;

                a = p1.X - p0.X + g * p1.X;
                b = p3.X - p0.X + h * p3.X;
                c = p0.X;

                d = p1.Y - p0.Y + g * p1.Y;
                e = p3.Y - p0.Y + h * p3.Y;
                f = p0.Y;
            }

            return new Matrix4x4(
                a / srcWidth, d / srcWidth, 0f, g / srcWidth,
                b / srcHeight, e / srcHeight, 0f, h / srcHeight,
                0f, 0f, 1f, 0f,
                c, f, 0f, 1f);
        }

        /// <summary>判断四边形是否为凸四边形。</summary>
        public bool IsConvex()
        {
            var p0 = TopLeft;
            var p1 = TopRight;
            var p2 = BottomRight;
            var p3 = BottomLeft;
            var e0 = p1 - p0;
            var e1 = p2 - p1;
            var e2 = p3 - p2;
            var e3 = p0 - p3;
            var c0 = e0.X * e1.Y - e0.Y * e1.X;
            var c1 = e1.X * e2.Y - e1.Y * e2.X;
            var c2 = e2.X * e3.Y - e2.Y * e3.X;
            var c3 = e3.X * e0.Y - e3.Y * e0.X;
            return (c0 > Epsilon && c1 > Epsilon && c2 > Epsilon && c3 > Epsilon) ||
                   (c0 < -Epsilon && c1 < -Epsilon && c2 < -Epsilon && c3 < -Epsilon);
        }

        /// <summary>判断点是否在凸四边形内部。</summary>
        public bool Contains(Vector2 p)
        {
            var p0 = TopLeft;
            var p1 = TopRight;
            var p2 = BottomRight;
            var p3 = BottomLeft;

            var d0 = (p1.X - p0.X) * (p.Y - p0.Y) - (p1.Y - p0.Y) * (p.X - p0.X);
            var d1 = (p2.X - p1.X) * (p.Y - p1.Y) - (p2.Y - p1.Y) * (p.X - p1.X);
            var d2 = (p3.X - p2.X) * (p.Y - p2.Y) - (p3.Y - p2.Y) * (p.X - p2.X);
            var d3 = (p0.X - p3.X) * (p.Y - p3.Y) - (p0.Y - p3.Y) * (p.X - p3.X);

            return (d0 >= -Epsilon && d1 >= -Epsilon && d2 >= -Epsilon && d3 >= -Epsilon) ||
                   (d0 <= Epsilon && d1 <= Epsilon && d2 <= Epsilon && d3 <= Epsilon);
        }

        public override string ToString()
        {
            return $"({TopLeft})-({TopRight})-({BottomRight})-({BottomLeft})";
        }
    }
}
