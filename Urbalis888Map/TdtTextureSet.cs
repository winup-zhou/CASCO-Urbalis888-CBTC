using System;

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
        private bool lastOvertime;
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
                lastText = null;
                MapLog.Write($"TDT: 已注册结构模型 TDT 动态贴图 {handle.Width}x{handle.Height}, created={handle.IsCreated}");
            }
            catch (Exception ex)
            {
                MapLog.Write($"TDT: 注册贴图失败: {ex.Message}");
                return;
            }

        }

        public void Update(string text, bool overtime)
        {
            var display = BerTdtPanel.Format(text);
            if (handle == null || gdi == null || !handle.IsCreated) return;
            if (!readyLogged)
            {
                readyLogged = true;
                MapLog.Write("TDT: 动态贴图已创建，开始更新");
            }
            if (lastText == display && lastOvertime == overtime) return;
            Paint(display, overtime);
        }

        private void Paint(string text, bool overtime)
        {
            try
            {
                BerTdtPanel.Draw(gdi.Graphics, handle.Width, handle.Height, text, overtime);
                handle.Update(gdi);
                lastText = text;
                lastOvertime = overtime;
                if (!paintLogged)
                {
                    paintLogged = true;
                    MapLog.Write($"TDT: BER LED 首次绘制 '{text}'");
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
