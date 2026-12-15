using System;
using System.Drawing;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;

using BveTypes.ClassWrappers;
using SlimDX;
using SlimDX.Direct3D9;

using Matrix = SlimDX.Matrix;
using Vector2 = System.Numerics.Vector2;
using Vector3 = SlimDX.Vector3;

namespace Urbalis888.Display
{
    /// <summary>
    /// 面板空间 ↔ 屏幕空间的投影与反投影。
    /// </summary>
    /// <remarks>
    /// 移植自 JREMonitors 的 <c>ProjectionHelper</c>（MIT），
    /// 去掉了依赖 BVE 内部私有类型的驾驶室晃动补偿项。
    /// </remarks>
    public static class ProjectionMath
    {
        /// <summary>
        /// 把 BVE 窗口内的鼠标位置换算成面板坐标（Panel 文件坐标系）。
        /// </summary>
        private const BindingFlags VibrationFlags =
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        private static readonly FieldInfo FieldK = typeof(f).GetField("k", VibrationFlags);
        private static readonly FieldInfo FieldF = typeof(fj).GetField("f", VibrationFlags);
        private static readonly FieldInfo FieldA = typeof(al).GetField("a", VibrationFlags);

        /// <summary>
        /// 取 BVE 的驾驶室视角摇晃矩阵（司机视角摇晃开启时非单位阵）。
        /// </summary>
        /// <remarks>与 JREMonitors 的 <c>ProjectionHelper.GetCameraVibrationMatrix</c> 相同：
        /// 沿 Vehicle.Src → f.k (fj) → fj.f (al) → al.a (Matrix) 反射。
        /// </remarks>
        private static Matrix GetCameraVibrationMatrix(Vehicle vehicle)
        {
            try
            {
                if (!(vehicle?.Src is f vehicleSrc) || FieldK == null || FieldF == null || FieldA == null)
                    return Matrix.Identity;
                if (!(FieldK.GetValue(vehicleSrc) is fj fjInstance)) return Matrix.Identity;
                if (!(FieldF.GetValue(fjInstance) is al alInstance)) return Matrix.Identity;
                return FieldA.GetValue(alInstance) is Matrix matrix ? matrix : Matrix.Identity;
            }
            catch
            {
                return Matrix.Identity;
            }
        }
        public static Vector2 ProjectMouseToPanel(Vehicle vehicle, float xWin, float yWin, float windowWidth,
            float windowHeight)
        {
            var xNorm = xWin / windowWidth;
            var yNorm = yWin / windowHeight;

            var plane = vehicle.CameraLocation.Plane;
            var xPlane = plane.X + xNorm * plane.Width;
            var yPlane = plane.Y + yNorm * plane.Height;

            var vCamLocal = new Vector3(xPlane, yPlane, 1.0f);

            var mRel = vehicle.CameraLocation.TransformFromCameraHomePosition;
            var mInv = Matrix.Invert(mRel);
            // 司机视角摇晃：反投影前先乘摇晃矩阵的逆，否则开启摇晃后点击位置会偏移
            var mVibInv = Matrix.Invert(GetCameraVibrationMatrix(vehicle));
            var mCorrected = mInv * mVibInv;

            var vHome = Vector3.TransformCoordinate(vCamLocal, mCorrected);
            var originX = vehicle.Panel.Origin.X;
            var originY = vehicle.Panel.Origin.Y;

            if (Math.Abs(vHome.Z) < 1e-6f) return new Vector2(originX, originY);

            var xProjected = vHome.X / vHome.Z;
            var yProjected = vHome.Y / vHome.Z;

            var deltaX = xProjected * (float)vehicle.Panel.Resolution;
            var deltaY = -yProjected * (float)vehicle.Panel.Resolution;

            return new Vector2(originX + deltaX, originY + deltaY);
        }

        /// <summary>
        /// 把面板上的一个点反投影到驾驶台局部坐标系，用于构造投影网格。
        /// </summary>
        public static Vector2? UnprojectPanelToLocal(Vector2 panelPos, Matrix rotation3D, Vector2 origin,
            VehiclePanel panel)
        {
            var rp = (float)(panel.Resolution * panel.Perspective);
            var deltaX = panelPos.X - panel.Origin.X;
            var deltaY = panelPos.Y - panel.Origin.Y;

            var v = new Vector3(deltaX, -deltaY, rp);
            var b = new Vector3(panel.Origin.X, -panel.Origin.Y, -rp);

            var m = rotation3D * Matrix.Translation(origin.X, -origin.Y, 0f);
            var n = Matrix.Invert(m);

            var vn = Vector3.TransformNormal(v, n);
            var bn = Vector3.TransformCoordinate(b, n);
            if (Math.Abs(vn.Z) < 1e-6f) return null;
            var lambda = -bn.Z / vn.Z;
            if (lambda <= 0f || lambda > 100000f) return null;
            var result = bn + lambda * vn;
            return new Vector2(result.X, result.Y);
        }
    }

    /// <summary>
    /// BVE 面板网格的顶点格式。
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct PanelVertex
    {
        public Vector3 Position;
        public Vector3 Normal;
        public SlimDX.Vector2 TexCoord;

        public const VertexFormat Format = VertexFormat.Position | VertexFormat.Normal | VertexFormat.Texture1;
    }

    /// <summary>
    /// 由面板四边形生成用于显示动态纹理的 <see cref="Mesh"/> 与 <see cref="Model"/>。
    /// </summary>
    public static class PanelMeshFactory
    {
        /// <summary>
        /// 生成覆盖 <paramref name="quad"/> 的两个三角形。
        /// 顶点使用以 <paramref name="origin"/> 为原点的驾驶台局部坐标（Y 轴向上）。
        /// </summary>
        public static Mesh CreateMonitorMesh(Quad quad, Vector2 origin)
        {
            var tl = new Vector3(quad.TopLeft.X - origin.X, -(quad.TopLeft.Y - origin.Y), 0);
            var tr = new Vector3(quad.TopRight.X - origin.X, -(quad.TopRight.Y - origin.Y), 0);
            var br = new Vector3(quad.BottomRight.X - origin.X, -(quad.BottomRight.Y - origin.Y), 0);
            var bl = new Vector3(quad.BottomLeft.X - origin.X, -(quad.BottomLeft.Y - origin.Y), 0);
            var normal = new Vector3(0, 0, -1);

            var mesh = new Mesh(Direct3DProvider.Instance.Device, 2, 4, MeshFlags.Managed, PanelVertex.Format);
            using (var vertexStream = mesh.LockVertexBuffer(LockFlags.None))
            {
                var vertices = new[]
                {
                    new PanelVertex { Position = tl, Normal = normal, TexCoord = new SlimDX.Vector2(0, 0) },
                    new PanelVertex { Position = tr, Normal = normal, TexCoord = new SlimDX.Vector2(1, 0) },
                    new PanelVertex { Position = bl, Normal = normal, TexCoord = new SlimDX.Vector2(0, 1) },
                    new PanelVertex { Position = br, Normal = normal, TexCoord = new SlimDX.Vector2(1, 1) },
                };
                vertexStream.WriteRange(vertices);
                mesh.UnlockVertexBuffer();
            }

            using (var indexStream = mesh.LockIndexBuffer(LockFlags.None))
            {
                short[] indices = { 0, 1, 2, 2, 1, 3 };
                indexStream.WriteRange(indices);
                mesh.UnlockIndexBuffer();
            }

            return mesh;
        }

        /// <summary>
        /// 生成带细分的透视网格：每个顶点的 panel 坐标由单应性矩阵映射得到。
        /// </summary>
        /// <remarks>
        /// 只给四个角做三角形时，GPU 对 UV 只做仿射插值，画出来会是「折痕」而不是透视；
        /// 细分到 N×N 后逐顶点单应性映射 + 片元线性插值即可逼近真实透视。
        /// </remarks>
        public static Mesh CreateProjectiveMesh(Quad quad, Vector2 origin, int divisions = 16)
        {
            if (divisions < 1) divisions = 1;

            var h = quad.ToHomographyMatrix(1f, 1f);   // (u,v)∈[0,1]² → panel
            var count = divisions + 1;
            var vertexCount = count * count;

            var mesh = new Mesh(Direct3DProvider.Instance.Device, divisions * divisions * 2,
                vertexCount, MeshFlags.Managed, PanelVertex.Format);

            using (var vertexStream = mesh.LockVertexBuffer(LockFlags.None))
            {
                var vertices = new PanelVertex[vertexCount];
                var normal = new Vector3(0, 0, -1);
                var i = 0;
                for (var row = 0; row < count; row++)
                {
                    var v = row / (float)divisions;
                    for (var col = 0; col < count; col++)
                    {
                        var u = col / (float)divisions;

                        // 单应性：panel = H · (u, v, 0, 1)，再做透视除法
                        var w = h.M14 * u + h.M24 * v + h.M44;
                        var px = (h.M11 * u + h.M21 * v + h.M41) / w;
                        var py = (h.M12 * u + h.M22 * v + h.M42) / w;

                        vertices[i++] = new PanelVertex
                        {
                            Position = new Vector3(px - origin.X, -(py - origin.Y), 0),
                            Normal = normal,
                            TexCoord = new SlimDX.Vector2(u, v),
                        };
                    }
                }

                vertexStream.WriteRange(vertices);
                mesh.UnlockVertexBuffer();
            }

            using (var indexStream = mesh.LockIndexBuffer(LockFlags.None))
            {
                var indices = new short[divisions * divisions * 6];
                var k = 0;
                for (var row = 0; row < divisions; row++)
                {
                    for (var col = 0; col < divisions; col++)
                    {
                        short a = (short)(row * count + col);
                        short b = (short)(a + 1);
                        short c = (short)(a + count);
                        short d = (short)(c + 1);
                        indices[k++] = a; indices[k++] = b; indices[k++] = c;
                        indices[k++] = c; indices[k++] = b; indices[k++] = d;
                    }
                }

                indexStream.WriteRange(indices);
                mesh.UnlockIndexBuffer();
            }

            return mesh;
        }
        /// <summary>按行把 BGRA 像素从 D3D11 staging 纹理拷进 D3D9 纹理。</summary>
        public static unsafe void CopyRows(IntPtr source, IntPtr destination, int sourcePitch, int destinationPitch,
            int width, int height)
        {
            var rowBytes = Math.Min(Math.Min(sourcePitch, destinationPitch), width * 4);
            var src = (byte*)source;
            var dst = (byte*)destination;
            for (var y = 0; y < height; y++)
            {
                Buffer.MemoryCopy(src + y * sourcePitch, dst + y * destinationPitch, rowBytes, rowBytes);
            }
        }
    }
}
