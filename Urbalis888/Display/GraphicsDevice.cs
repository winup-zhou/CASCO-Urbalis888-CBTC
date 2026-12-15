using System;
using System.Drawing;

using BveTypes.ClassWrappers;

using SharpGen.Runtime;
using Vortice.Direct2D1;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DirectWrite;
using Vortice.DXGI;
using Vortice.Mathematics;

using FeatureLevel = Vortice.Direct3D.FeatureLevel;
using Format = Vortice.DXGI.Format;
using AlphaMode = Vortice.DCommon.AlphaMode;
using PixelFormat = Vortice.DCommon.PixelFormat;

namespace Urbalis888.Display
{
    /// <summary>
    /// Direct3D 11 / Direct2D / DirectWrite 设备集合。
    /// </summary>
    /// <remarks>
    /// 移植自 JREMonitors 的 <c>MonitorContext</c>，去掉了与外屏、字体目录、
    /// 自定义 HLSL 效果相关的部分，只保留本项目需要的画布能力。
    /// BVE 本身使用 Direct3D 9，这里另外建一个 D3D11 设备只用于离屏绘制，
    /// 再把像素通过 CPU 回读送进 D3D9 纹理。
    /// </remarks>
    public sealed class GraphicsDevice : IDisposable
    {
        public ID3D11Device D3D11Device { get; private set; }
        public ID3D11DeviceContext D3D11Context { get; private set; }
        public ID2D1Factory1 D2D1Factory { get; private set; }
        public ID2D1Device D2D1Device { get; private set; }
        public ID2D1DeviceContext D2D1Context { get; private set; }
        public IDWriteFactory5 DWriteFactory { get; private set; }

        private GraphicsDevice()
        {
        }

        public static GraphicsDevice Create()
        {
            return Create(true);
        }

        /// <param name="matchBveAdapter">
        /// 是否尝试匹配 BVE 当前使用的显示适配器。离线预览工具传 <see langword="false"/>，
        /// 以免在 BVE 进程之外解析 BveTypes。
        /// </param>
        public static GraphicsDevice Create(bool matchBveAdapter)
        {
            var device = new GraphicsDevice();
            device.Initialize(matchBveAdapter);
            return device;
        }

        private void Initialize(bool matchBveAdapter)
        {
            var adapter = matchBveAdapter ? FindBveAdapter() : null;
            const DeviceCreationFlags creationFlags = DeviceCreationFlags.BgraSupport;

            ID3D11Device d3dDevice;
            ID3D11DeviceContext d3dContext;
            try
            {
                D3D11.D3D11CreateDevice(
                    adapter,
                    adapter == null ? DriverType.Hardware : DriverType.Unknown,
                    creationFlags,
                    new[] { FeatureLevel.Level_11_1 },
                    out d3dDevice,
                    out d3dContext);
            }
            catch (SharpGenException)
            {
                // 部分老显卡/驱动不支持 11_1 特性级别，退回 11_0 再试
                D3D11.D3D11CreateDevice(
                    adapter,
                    adapter == null ? DriverType.Hardware : DriverType.Unknown,
                    creationFlags,
                    new[] { FeatureLevel.Level_11_0 },
                    out d3dDevice,
                    out d3dContext);
            }
            finally
            {
                adapter?.Dispose();
            }

            using (var multithread = d3dDevice.QueryInterfaceOrNull<ID3D11Multithread>())
            {
                multithread?.SetMultithreadProtected(true);
            }

            D3D11Device = d3dDevice;
            D3D11Context = d3dContext;

            var dxgiDevice = d3dDevice.QueryInterface<IDXGIDevice>();
            try
            {
                D2D1Factory = global::Vortice.Direct2D1.D2D1.D2D1CreateFactory<ID2D1Factory1>(global::Vortice.Direct2D1.FactoryType.MultiThreaded);
                D2D1Device = D2D1Factory.CreateDevice(dxgiDevice);
                D2D1Context = D2D1Device.CreateDeviceContext();
                D2D1Context.Dpi = new SizeF(96, 96);
            }
            finally
            {
                dxgiDevice.Dispose();
            }

            DWriteFactory = DWrite.DWriteCreateFactory<IDWriteFactory5>();
        }

        /// <summary>
        /// 找到与 BVE 所使用显示适配器相同的 DXGI 适配器，避免两台显卡上跨卡拷贝。
        /// 找不到时返回 <see langword="null"/>，由 D3D11 选择默认硬件适配器。
        /// </summary>
        private static IDXGIAdapter1 FindBveAdapter()
        {
            int vendorId = 0, deviceId = 0;
            try
            {
                var provider = Direct3DProvider.Instance;
                var d3d9Device = provider?.Device;
                if (d3d9Device != null)
                {
                    var ordinal = d3d9Device.CreationParameters.AdapterOrdinal;
                    var identifier = provider.Direct3D.GetAdapterIdentifier(ordinal);
                    vendorId = identifier.VendorId;
                    deviceId = identifier.DeviceId;
                }
            }
            catch
            {
                // 拿不到 BVE 的适配器信息时退回默认适配器
            }

            if (vendorId == 0 || deviceId == 0) return null;

            try
            {
                using (var factory = DXGI.CreateDXGIFactory1<IDXGIFactory1>())
                {
                    for (var i = 0; ; i++)
                    {
                        if (factory.EnumAdapters1(i, out var candidate).Failure) break;

                        var desc = candidate.Description1;
                        if ((desc.Flags & AdapterFlags.Software) != AdapterFlags.None)
                        {
                            candidate.Dispose();
                            continue;
                        }

                        if (desc.VendorId == vendorId && desc.DeviceId == deviceId) return candidate;

                        candidate.Dispose();
                    }
                }
            }
            catch
            {
                // 枚举失败同样退回默认适配器
            }

            return null;
        }

        // ───────────────────────────── 纹理描述 ─────────────────────────────

        public static Texture2DDescription CreateRenderTargetDescription(int width, int height)
        {
            return new Texture2DDescription
            {
                Width = Math.Max(1, width),
                Height = Math.Max(1, height),
                MipLevels = 1,
                ArraySize = 1,
                Format = Format.B8G8R8A8_UNorm,
                SampleDescription = new SampleDescription(1, 0),
                Usage = ResourceUsage.Default,
                BindFlags = BindFlags.RenderTarget | BindFlags.ShaderResource,
            };
        }

        public static Texture2DDescription CreateStagingDescription(int width, int height)
        {
            return new Texture2DDescription
            {
                Width = Math.Max(1, width),
                Height = Math.Max(1, height),
                MipLevels = 1,
                ArraySize = 1,
                Format = Format.B8G8R8A8_UNorm,
                SampleDescription = new SampleDescription(1, 0),
                Usage = ResourceUsage.Staging,
                BindFlags = BindFlags.None,
                CPUAccessFlags = CpuAccessFlags.Read,
                MiscFlags = ResourceOptionFlags.None,
            };
        }

        private static BitmapProperties1? bitmapProperties;

        public static BitmapProperties1 BitmapProperties8Bit
        {
            get
            {
                if (bitmapProperties == null)
                {
                    bitmapProperties = new BitmapProperties1(
                        new PixelFormat(Format.B8G8R8A8_UNorm, AlphaMode.Premultiplied),
                        96, 96,
                        BitmapOptions.Target);
                }

                return bitmapProperties.Value;
            }
        }

        /// <summary>
        /// 创建一个可以直接用 <see cref="D2D1Context"/> 绘制的位图。
        /// </summary>
        public ID2D1Bitmap1 CreateD2DBitmapFromTexture(ID3D11Texture2D texture)
        {
            using (var surface = texture.QueryInterface<IDXGISurface>())
            {
                return D2D1Context.CreateBitmapFromDxgiSurface(surface, BitmapProperties8Bit);
            }
        }

        public void Dispose()
        {
            if (D2D1Context != null)
            {
                try { D2D1Context.Target = null; } catch { /* 设备已丢失时忽略 */ }
                D2D1Context.Dispose();
                D2D1Context = null;
            }

            D2D1Device?.Dispose();
            D2D1Device = null;
            D2D1Factory?.Dispose();
            D2D1Factory = null;

            DWriteFactory?.Dispose();
            DWriteFactory = null;

            if (D3D11Context != null)
            {
                D3D11Context.ClearState();
                D3D11Context.Flush();
                D3D11Context.Dispose();
                D3D11Context = null;
            }

            D3D11Device?.Dispose();
            D3D11Device = null;
        }
    }
}
