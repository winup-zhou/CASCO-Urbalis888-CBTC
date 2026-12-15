using System;
using System.Drawing;

using BveTypes.ClassWrappers;
using Zbx1425.DXDynamicTexture;

namespace Urbalis888.Map
{
    /// <summary>
    /// 站台 TDT 结构模型贴图管理：TDT 模型只有一种，注册模型上的 TDT.png 动态贴图。
    /// 所有 TDT 结构实例共享这一张贴图，显示当前车站的倒计时/H。
    /// </summary>
    internal sealed class TdtTextureSet : IDisposable
    {
        private readonly TextureHandle handle;
        private readonly GDIHelper gdi;
        private string lastText;
        private bool readyLogged;
        private bool paintLogged;

        public TdtTextureSet(Scenario scenario)
        {
            if (scenario?.Map?.StructureModels == null) return;
            Model model;
            if (!scenario.Map.StructureModels.TryGetValue("tdt", out model) || model == null)
            {
                MapLog.Write("TDT: 未找到结构模型 tdt");
                return;
            }
            try
            {
                handle = model.Register("TDT.png");
                if (handle == null) return;
                gdi = new GDIHelper(handle.Width, handle.Height);
                lastText = "";
                MapLog.Write($"TDT: 已注册结构模型 TDT 动态贴图 {handle.Width}x{handle.Height}, created={handle.IsCreated}");
            }
            catch (Exception ex)
            {
                MapLog.Write($"TDT: 注册贴图失败: {ex.Message}");
                return;
            }

        }

        public void Update(string text)
        {
            var display = text ?? "";
            if (handle == null || gdi == null || !handle.IsCreated) return;
            if (!readyLogged)
            {
                readyLogged = true;
                MapLog.Write("TDT: 动态贴图已创建，开始更新");
            }
            if (lastText == display) return;
            Paint(display);
        }

        private void Paint(string text)
        {
            try
            {
                var graphics = gdi.Graphics;
                graphics.Clear(Color.Black);
                if (!string.IsNullOrEmpty(text))
                {
                    var fontSize = Math.Max(8f, handle.Height * 0.55f);
                    using (var font = new Font("Arial", fontSize, FontStyle.Bold, GraphicsUnit.Pixel))
                    using (var brush = new SolidBrush(Color.Red))
                    using (var format = new StringFormat
                           {
                               Alignment = StringAlignment.Center,
                               LineAlignment = StringAlignment.Center,
                           })
                    {
                        graphics.DrawString(text, font, brush,
                            new RectangleF(0, 0, handle.Width, handle.Height), format);
                    }
                }
                handle.Update(gdi);
                lastText = text;
                if (!paintLogged)
                {
                    paintLogged = true;
                    MapLog.Write($"TDT: 贴图首次绘制 '{text}'");
                }
            }
            catch (Exception ex)
            {
                MapLog.Write($"TDT: 更新贴图失败: {ex.Message}");
            }
        }

        public void Dispose()
        {
            try { handle?.Dispose(); } catch { }
            try { gdi?.Dispose(); } catch { }
            lastText = null;
            readyLogged = false;
            paintLogged = false;
        }
    }
}
