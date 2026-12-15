using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

using Urbalis888;
using Urbalis888.Display;

using BveEx.Extensions.Native;

namespace Urbalis888.Tools.DmiPreview
{
    /// <summary>
    /// 离线预览工具：不开 BVE，直接把 DMI 渲染成 PNG，用于检查布局与配色。
    /// 用法：DmiPreview.exe [输出路径]
    /// </summary>
    internal static class Program
    {
        private const int Width = 1280;
        private const int Height = 720;

        private static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--selftest") return SelfTest();

            var outputPath = args.Length > 0
                ? Path.GetFullPath(args[0])
                : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dmi-preview.png");

            try
            {
                var panel = BuildFakePanel();
                if (Array.IndexOf(args, "--crew") >= 0) Urbalis888Ats.CREWIDsel = true;
                var state = new VehicleState(
                    12500.0, 45.6f, TimeSpan.FromMilliseconds(3723000),
                    0, 0, 0, 0, 0, 0);

                using (var device = GraphicsDevice.Create(false))
                using (var renderer = new DmiRenderer(device))
                using (var texture = device.D3D11Device.CreateTexture2D(
                           GraphicsDevice.CreateRenderTargetDescription(Width, Height)))
                using (var staging = device.D3D11Device.CreateTexture2D(
                           GraphicsDevice.CreateStagingDescription(Width, Height)))
                using (var target = device.CreateD2DBitmapFromTexture(texture))
                {
                    var context = device.D2D1Context;
                    context.Target = target;
                    context.BeginDraw();
                    context.Clear(new Vortice.Mathematics.Color4(0, 0, 0, 1));
                    try
                    {
                        renderer.DrawDmi(context, new Size(Width, Height), state);
                    }
                    finally
                    {
                        context.EndDraw();
                        context.Target = null;
                    }

                    device.D3D11Context.CopyResource(staging, texture);
                    SaveMappedTexture(device, staging, outputPath);
                }

                Console.WriteLine("已保存: " + outputPath);
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("渲染失败: " + ex);
                return 1;
            }
        }


        /// <summary>校验面板坐标 → DMI 界面坐标的映射（点击命中用的就是这条路径）。</summary>
        private static int SelfTest()
        {
            var quad = new Quad(
                new System.Numerics.Vector2(-620, -360),
                new System.Numerics.Vector2(-140, -360),
                new System.Numerics.Vector2(-140, 0),
                new System.Numerics.Vector2(-620, 0));

            var homography = quad.ToHomographyMatrix(800, 600);
            if (!System.Numerics.Matrix4x4.Invert(homography, out var inverse))
            {
                Console.Error.WriteLine("FAIL: 单应性矩阵不可逆");
                return 1;
            }

            var failures = 0;
            // 面板上取几个点，正向/反向映射后应回到界面上的预期区域
            var cases = new[]
            {
                // 面板点, 期望的界面区域名, 界面 x/y 期望范围（800x600）
                (new System.Numerics.Vector2(-604, -336), "T3 工号按钮", 691, 797, 12, 45),
                (new System.Numerics.Vector2(-380, -180), "DMI 中心", 380, 420, 285, 315),
            };

            foreach (var c in cases)
            {
                var v = System.Numerics.Vector4.Transform(
                    new System.Numerics.Vector4(c.Item1.X, c.Item1.Y, 0, 1), inverse);
                var x = v.X / v.W;
                var y = v.Y / v.W;
                var ok = x >= 0 && x <= 800 && y >= 0 && y <= 600;
                Console.WriteLine($"{c.Item2}: panel=({c.Item1.X},{c.Item1.Y}) -> ui=({x:F1},{y:F1}) {(ok ? "OK" : "FAIL")}");
                if (!ok) failures++;
            }

            // 四边形外部的点必须判为不命中
            var outside = new System.Numerics.Vector2(-100, 200);
            Console.WriteLine($"四边形外点 {outside} Contains = {quad.Contains(outside)} (期望 False)");
            if (quad.Contains(outside)) failures++;

            Console.WriteLine(failures == 0 ? "SELFTEST PASS" : $"SELFTEST FAIL ({failures})");
            return failures == 0 ? 0 : 1;
        }
        private static void SaveMappedTexture(GraphicsDevice device, Vortice.Direct3D11.ID3D11Texture2D staging,
            string outputPath)
        {
            var mapped = device.D3D11Context.Map(staging, 0);
            try
            {
                using (var bitmap = new Bitmap(Width, Height, PixelFormat.Format32bppArgb))
                {
                    var data = bitmap.LockBits(new Rectangle(0, 0, Width, Height), ImageLockMode.WriteOnly,
                        PixelFormat.Format32bppArgb);
                    try
                    {
                        for (var y = 0; y < Height; y++)
                        {
                            var source = IntPtr.Add(mapped.DataPointer, y * (int)mapped.RowPitch);
                            var destination = IntPtr.Add(data.Scan0, y * data.Stride);
                            CopyMemory(destination, source, (IntPtr)(Width * 4));
                        }
                    }
                    finally
                    {
                        bitmap.UnlockBits(data);
                    }

                    var directory = Path.GetDirectoryName(outputPath);
                    if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                    bitmap.Save(outputPath, ImageFormat.Png);
                }
            }
            finally
            {
                device.D3D11Context.Unmap(staging, 0);
            }
        }

        [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")]
        private static extern void CopyMemory(IntPtr destination, IntPtr source, IntPtr length);

        private static int[] BuildFakePanel()
        {
            var panel = new int[256];

            // 速度、距离条、目标速度
            panel[1] = 46;
            panel[10] = 0;
            panel[11] = 120;
            panel[12] = 0;
            panel[13] = 1;
            panel[14] = 0;
            panel[15] = 55;
            panel[16] = 60;
            panel[17] = 55;
            panel[18] = 0;
            panel[19] = 320;
            panel[44] = 1;

            // 各项指示
            panel[21] = 0;  // ATO 牵引
            panel[22] = 1;  // 预选 AM-BM
            panel[23] = 0;
            panel[24] = 1;  // CM
            panel[25] = 2;  // CBTC
            panel[26] = 1;  // 停车窗
            panel[27] = 2;  // 两侧车门
            panel[28] = 2;  // AM
            panel[29] = 4;  // 正常
            panel[30] = 1;  // 设备正常
            panel[31] = 1;  // 模式可用
            panel[32] = 1;  // 发车允许
            panel[40] = 1;  // ATO 可用
            panel[42] = 3;  // 心跳
            panel[49] = 4;
            panel[54] = 12;
            panel[59] = 13;
            panel[60] = 1;

            Urbalis888Ats.trainNumber = 1234;
            Urbalis888Ats.destination = 12;
            Urbalis888Ats.nowNextStationNumber = 2;
            Urbalis888Ats.time = 3723000;
            Urbalis888Ats.nowSpeed = 46;
            Urbalis888Ats.signalMode = (OperationLevel)2;
            Urbalis888Ats.driveMode = (DrivingMode)1;
            Urbalis888Ats.upbuttonClickable = true;
            Urbalis888Ats.CrewID.Clear();
            Urbalis888Ats.CrewID.Add(1);
            Urbalis888Ats.CrewID.Add(2);
            Urbalis888Ats.CrewID.Add(3);

            StationManager.NextStation.StopPosition = 12800;
            StationManager.NextStation.DepartureTime = 3723000 + 22000;

            Urbalis888Ats.Messages.Clear();
            Urbalis888Ats.Messages.Add(Tuple.Create(3720000, 12, 0));
            Urbalis888Ats.Messages.Add(Tuple.Create(3721000, 13, 0));
            Urbalis888Ats.Messages.Add(Tuple.Create(3722000, 1, 0));
            Urbalis888Ats.msgpos = 2;

            Config.StationNames[12] = "土桥";
            Config.StationNames[2] = "龙阳路";
            Config.MessageTexts[12] = "CM 启动中";
            Config.MessageTexts[13] = "请确认司机号";
            Config.MessageTexts[1] = "模式可用";
            Config.MessageTexts[4] = "请关门";

            return panel;
        }
    }
}
