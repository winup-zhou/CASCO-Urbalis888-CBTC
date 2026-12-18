using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Numerics;

using BveTypes.ClassWrappers;
using SlimDX.Direct3D9;

using Vortice.Direct2D1;
using Vortice.Direct3D11;
using Vortice.Mathematics;

namespace Urbalis888.Display
{
    /// <summary>
    /// 一块显示在驾驶台上的屏幕：离屏 Direct2D 画布 + D3D11 纹理 + D3D9 纹理 + 面板网格。
    /// </summary>
    /// <remarks>
    /// 移植自 JREMonitors 的 <c>MonitorHolderBase</c>（MIT），做了大幅裁剪：
    /// 去掉了外置窗口、动态光照、残影、冻结检测、热重载与 D3D9Ex 共享纹理队列。
    /// 本项目每帧只在需要时把画面整体重绘一次，然后经 staging 纹理按行拷进 D3D9 纹理。
    /// </remarks>
    public sealed class ScreenSurface : IDisposable
    {
        private readonly GraphicsDevice Device;
        private readonly Size ContentSize;

        private ID3D11Texture2D colorTexture;
        private ID3D11Texture2D stagingTexture;
        private ID2D1Bitmap1 d2dTarget;
        private Texture d3d9Texture;
        private Device d3d9OwnerDevice;
        private Needle panelElement;
        private Model panelModel;
        private Vector2 panelOrigin;
        private Matrix4x4 inverseClickMatrix;
        private bool clickMatrixValid;
        private bool attached;
        private bool disposed;

        public ScreenSurface(GraphicsDevice device, string id, Size contentSize, Quad quad)
        {
            Device = device ?? throw new ArgumentNullException(nameof(device));
            Id = id;
            ContentSize = contentSize;
            Quad = quad;
            CreateTextures();
        }

        public string Id { get; }

        public Quad Quad { get; }

        public Size Size => ContentSize;

        /// <summary>屏幕当前是否已经挂到 BVE 的面板元素列表上。</summary>
        public bool IsAttached => attached;

        // ───────────────────────────── 资源 ─────────────────────────────

        private void CreateTextures()
        {
            DisposeTextures();

            colorTexture = Device.D3D11Device.CreateTexture2D(
                GraphicsDevice.CreateRenderTargetDescription(ContentSize.Width, ContentSize.Height));
            stagingTexture = Device.D3D11Device.CreateTexture2D(
                GraphicsDevice.CreateStagingDescription(ContentSize.Width, ContentSize.Height));
            d2dTarget = Device.CreateD2DBitmapFromTexture(colorTexture);
        }

        private void DisposeTextures()
        {
            d2dTarget?.Dispose();
            d2dTarget = null;
            stagingTexture?.Dispose();
            stagingTexture = null;
            colorTexture?.Dispose();
            colorTexture = null;
        }

        private void DisposeD3D9Texture()
        {
            if (panelModel != null && panelModel.Materials.Length > 0)
            {
                panelModel.Materials[0].Texture = null;
            }

            d3d9Texture?.Dispose();
            d3d9Texture = null;
            d3d9OwnerDevice = null;
        }

        /// <summary>确保 D3D9 纹理存在，且在 BVE 重建设备后能自动刷新。</summary>
        private void EnsureD3D9Texture()
        {
            // 只外置显示、未挂到驾驶台的离屏界面不需要 D3D9 纹理。
            if (panelModel == null) return;
            Device currentDevice;
            try
            {
                currentDevice = Direct3DProvider.Instance?.Device;
            }
            catch
            {
                // BVE 尚未初始化 D3D9 或正在重建设备
                return;
            }

            if (currentDevice == null) return;

            // 设备丢失/未重置期间不要创建或使用 D3D9 纹理（最小化/切换时常见）
            try
            {
                if (currentDevice.TestCooperativeLevel().IsFailure)
                {
                    DisposeD3D9Texture();
                    return;
                }
            }
            catch
            {
                DisposeD3D9Texture();
                return;
            }

            if (d3d9Texture != null && !ReferenceEquals(currentDevice, d3d9OwnerDevice))
            {
                // BVE 重建了 D3D9 设备，旧纹理作废
                DisposeD3D9Texture();
            }

            if (d3d9Texture != null) return;

            try
            {
                d3d9Texture = new Texture(
                    currentDevice,
                    ContentSize.Width,
                    ContentSize.Height,
                    1,
                    Usage.None,
                    Format.A8R8G8B8,
                    Pool.Managed);
                d3d9OwnerDevice = currentDevice;

                if (panelModel != null && panelModel.Materials.Length > 0)
                {
                    panelModel.Materials[0].Texture = d3d9Texture;
                }
            }
            catch (Exception ex)
            {
                Urbalis888Ats.Log($"创建 {Id} 的 D3D9 纹理失败: {ex.Message}");
                DisposeD3D9Texture();
            }
        }

        // ───────────────────────────── 挂载 ─────────────────────────────

        /// <summary>
        /// 把屏幕挂到车辆面板上。车辆尚未加载完成时返回 <see langword="false"/>，调用方可稍后重试。
        /// </summary>
        public bool Attach(Scenario scenario)
        {
            if (attached) return true;
            if (scenario?.Vehicle?.Panel == null || scenario.TimeManager == null)
            {
                PluginLog.Write($"{Id}.Attach: 车辆尚未加载，稍后重试");
                return false;
            }

            PluginLog.Write($"{Id}.Attach: elements={(scenario.Vehicle.Panel.Elements != null)}");

            panelOrigin = new Vector2(
                (Quad.TopLeft.X + Quad.TopRight.X + Quad.BottomRight.X + Quad.BottomLeft.X) / 4f,
                (Quad.TopLeft.Y + Quad.TopRight.Y + Quad.BottomRight.Y + Quad.BottomLeft.Y) / 4f);

            panelElement = new Needle(scenario.TimeManager)
            {
                Layer = double.MaxValue,
                ImageLocation = new Point(
                    (int)Math.Round(panelOrigin.X, MidpointRounding.AwayFromZero),
                    (int)Math.Round(panelOrigin.Y, MidpointRounding.AwayFromZero)),
            };

            NeedlePhysics.Inject(panelElement, scenario);

            // Model 接管 Mesh 的所有权，不能再单独 Dispose，否则模型里留下失效的网格
            var mesh = PanelMeshFactory.CreateProjectiveMesh(Quad, panelOrigin, 16);
            panelModel = Model.FromMesh(mesh);

            panelElement.DaytimeImageModel = panelModel;
            // 日夜切换时也保持同一张动态纹理，亮度由插件自行控制
            panelElement.NighttimeImageModel = panelModel;

            PluginLog.Write($"{Id}.Attach: model created");

            EnsureD3D9Texture();

            PluginLog.Write($"{Id}.Attach: d3d9={(d3d9Texture != null)}");

            scenario.Vehicle.Panel.Elements.Add(panelElement);
            attached = true;

            var homography = Quad.ToHomographyMatrix(ContentSize.Width, ContentSize.Height);
            clickMatrixValid = Matrix4x4.Invert(homography, out inverseClickMatrix);
            return true;
        }

        public void Detach(Scenario scenario)
        {
            if (!attached) return;
            attached = false;

            try
            {
                scenario?.Vehicle?.Panel?.Elements?.Remove(panelElement);
            }
            catch
            {
                // 场景已经在销毁时忽略
            }

            DisposeD3D9Texture();
            panelElement?.Dispose();
            panelElement = null;
            panelModel?.Dispose();
            panelModel = null;
        }

        // ───────────────────────────── 渲染 ─────────────────────────────

        /// <summary>
        /// 重绘整块屏幕，并把结果同步到 BVE 使用的 D3D9 纹理。
        /// </summary>
        public void Render(Action<ID2D1DeviceContext, Size> draw, Bitmap capture = null)
        {
            if (disposed || d2dTarget == null || draw == null) return;

            EnsureD3D9Texture();

            // 最小化/失去焦点过程中 BVE 的 D3D9 设备可能已经进入 lost 状态
            if (d3d9Texture != null)
            {
                try
                {
                    var currentDevice = Direct3DProvider.Instance?.Device;
                    if (currentDevice == null || currentDevice.TestCooperativeLevel().IsFailure) return;
                }
                catch
                {
                    return;
                }
            }

            var context = Device.D2D1Context;
            context.Target = d2dTarget;
            context.BeginDraw();
            context.Clear(new Color4(0f, 0f, 0f, 1f));
            try
            {
                draw(context, ContentSize);
            }
            finally
            {
                context.EndDraw();
                context.Target = null;
            }

            // D3D11 纹理 → staging → D3D9 纹理（按行拷贝）
            Device.D3D11Context.CopyResource(stagingTexture, colorTexture);
            var mapped = Device.D3D11Context.Map(stagingTexture, 0);
            try
            {
                SlimDX.DataRectangle locked = default;
                var d3d9Locked = false;
                if (d3d9Texture != null)
                {
                    try
                    {
                        locked = d3d9Texture.LockRectangle(0, LockFlags.None);
                        d3d9Locked = true;
                    }
                    catch
                    {
                        // 设备在检查之后瞬间丢失：丢弃纹理，恢复时由 EnsureD3D9Texture 重建
                        DisposeD3D9Texture();
                    }
                }
                try
                {
                    if (d3d9Locked)
                    {
                        PanelMeshFactory.CopyRows(
                            mapped.DataPointer,
                            locked.Data.DataPointer,
                            (int)mapped.RowPitch,
                            locked.Pitch,
                            ContentSize.Width,
                            ContentSize.Height);
                    }
                    if (capture != null)
                    {
                        var rect = new Rectangle(0, 0, ContentSize.Width, ContentSize.Height);
                        var bits = capture.LockBits(rect, ImageLockMode.WriteOnly,
                            System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                        try
                        {
                            PanelMeshFactory.CopyRows(
                                mapped.DataPointer,
                                bits.Scan0,
                                (int)mapped.RowPitch,
                                bits.Stride,
                                ContentSize.Width,
                                ContentSize.Height);
                        }
                        finally
                        {
                            capture.UnlockBits(bits);
                        }
                    }
                }
                finally
                {
                    if (d3d9Locked)
                    {
                        try { d3d9Texture?.UnlockRectangle(0); } catch { }
                    }
                }
            }
            finally
            {
                Device.D3D11Context.Unmap(stagingTexture, 0);
            }
        }

        // ───────────────────────────── 触控 ─────────────────────────────

        /// <summary>
        /// 判断面板坐标是否落在本屏幕上；是则输出对应的界面像素坐标。
        /// </summary>
        public bool TryHitTest(Vector2 panelPosition, out Vector2 screenPosition)
        {
            screenPosition = default;
            if (!attached || !clickMatrixValid || !Quad.Contains(panelPosition)) return false;

            var transformed = Vector4.Transform(new Vector4(panelPosition.X, panelPosition.Y, 0f, 1f),
                inverseClickMatrix);
            if (Math.Abs(transformed.W) < 1e-6f) return false;

            var x = transformed.X / transformed.W;
            var y = transformed.Y / transformed.W;
            if (x < 0 || y < 0 || x >= ContentSize.Width || y >= ContentSize.Height) return false;

            screenPosition = new Vector2(x, y);
            return true;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            DisposeD3D9Texture();
            panelElement?.Dispose();
            panelElement = null;
            panelModel?.Dispose();
            panelModel = null;
            DisposeTextures();
        }
    }
}
