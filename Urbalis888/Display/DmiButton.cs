using System;
using System.Drawing;

using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace Urbalis888.Display
{
    /// <summary>
    /// Direct2D 立体按钮（配色取自 images888/UP.png）。
    /// </summary>
    /// <remarks>
    /// 启用态：面 #949494、顶/左高光 #B6B6B6、右 #767676、底阴影 #565656（UP.png 实测值）。
    /// 禁用态：整按钮压暗为 #737373 / #B5B5B5 / #696969 / #4B4B4B，文字也变暗。
    /// </remarks>
    internal sealed class DmiButton : IDisposable
    {
        private readonly GraphicsDevice Device;
        private readonly ID2D1SolidColorBrush enableFace, enableLight, enableDark, enableBorder, enableText;
        private readonly ID2D1SolidColorBrush disableFace, disableLight, disableDark, disableBorder, disableText;
        private readonly ID2D1SolidColorBrush pressedFace;
        private IDWriteTextFormat format;
        private bool disposed;

        public DmiButton(GraphicsDevice device)
        {
            Device = device ?? throw new ArgumentNullException(nameof(device));
            var ctx = device.D2D1Context;

            // 启用态：UP.png 采样
            enableFace = ctx.CreateSolidColorBrush(new Color4(0.580f, 0.580f, 0.580f, 1f));    // #949494
            enableLight = ctx.CreateSolidColorBrush(new Color4(0.714f, 0.714f, 0.714f, 1f));   // #B6B6B6
            enableDark = ctx.CreateSolidColorBrush(new Color4(0.337f, 0.337f, 0.337f, 1f));    // #565656
            enableBorder = ctx.CreateSolidColorBrush(new Color4(0.396f, 0.396f, 0.396f, 1f));  // #656565
            enableText = ctx.CreateSolidColorBrush(new Color4(0.05f, 0.05f, 0.05f, 1f));

            // 禁用态：整体压暗
            disableFace = ctx.CreateSolidColorBrush(new Color4(0.286f, 0.286f, 0.286f, 1f));   // #494949 平面（加深）
            disableLight = ctx.CreateSolidColorBrush(new Color4(0.710f, 0.710f, 0.710f, 1f));  // #B5B5B5
            disableDark = ctx.CreateSolidColorBrush(new Color4(0.412f, 0.412f, 0.412f, 1f));   // #696969
            disableBorder = ctx.CreateSolidColorBrush(new Color4(0.196f, 0.196f, 0.196f, 1f)); // #323232
            disableText = ctx.CreateSolidColorBrush(new Color4(0.13f, 0.13f, 0.13f, 1f));      // #212121

            pressedFace = ctx.CreateSolidColorBrush(new Color4(0.478f, 0.478f, 0.478f, 1f));   // #7A7A7A
        }

        /// <summary>绘制按钮（enabled=false 时整体压暗且不响应按下）。</summary>
        public void Draw(ID2D1DeviceContext dc, RectangleF rect, string caption,
            bool pressed = false, bool enabled = true)
        {
            // 禁用态：平面按钮——没有高光/阴影，也就没有凸起感
            if (!enabled)
            {
                dc.FillRectangle(rect, disableBorder);
                dc.FillRectangle(new RectangleF(rect.X + 1, rect.Y + 1, rect.Width - 2, rect.Height - 2),
                    disableFace);
                if (!string.IsNullOrEmpty(caption)) DrawCaption(dc, rect, caption, disableText);
                return;
            }

            var isDown = pressed && enabled;
            var r = isDown ? new RectangleF(rect.X, rect.Y + 1, rect.Width, rect.Height) : rect;

            dc.FillRectangle(r, enableBorder);
            dc.FillRectangle(new RectangleF(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4),
                isDown ? pressedFace : enableFace);

            var topLeft = isDown ? enableDark : enableLight;
            var bottomRight = isDown ? enableLight : enableDark;

            dc.FillRectangle(new RectangleF(r.X + 2, r.Y + 2, r.Width - 4, 2), topLeft);
            dc.FillRectangle(new RectangleF(r.X + 2, r.Y + 2, 2, r.Height - 4), topLeft);
            dc.FillRectangle(new RectangleF(r.X + 2, r.Bottom - 4, r.Width - 4, 2), bottomRight);
            dc.FillRectangle(new RectangleF(r.Right - 4, r.Y + 2, 2, r.Height - 4), bottomRight);

            if (!string.IsNullOrEmpty(caption))
            {
                DrawCaption(dc, r, caption, enabled ? enableText : disableText);
            }
        }

        /// <summary>只画按钮壳体，内部图标由调用方绘制。</summary>
        public void DrawShell(ID2D1DeviceContext dc, RectangleF rect, bool pressed = false, bool enabled = true)
        {
            Draw(dc, rect, null, pressed, enabled);
        }

        /// <summary>画按钮 + 内部图标。</summary>
        public void DrawIconBody(ID2D1DeviceContext dc, RectangleF rect,
            Action<ID2D1DeviceContext, RectangleF> icon, bool pressed = false, bool enabled = true)
        {
            DrawShell(dc, rect, pressed, enabled);
            var inner = new RectangleF(rect.X + 6, rect.Y + 6, rect.Width - 12, rect.Height - 12);
            icon?.Invoke(dc, inner);
        }

        private void DrawCaption(ID2D1DeviceContext dc, RectangleF rect, string caption, ID2D1Brush brush)
        {
            format ??= Device.DWriteFactory.CreateTextFormat("Microsoft YaHei", null, FontWeight.Bold,
                Vortice.DirectWrite.FontStyle.Normal, FontStretch.Normal, Math.Max(12, rect.Height * 0.42f), "zh-CN");

            using var layout = Device.DWriteFactory.CreateTextLayout(caption, format,
                Math.Max(8, rect.Width - 8), Math.Max(8, rect.Height - 4));
            layout.TextAlignment = Vortice.DirectWrite.TextAlignment.Center;
            layout.ParagraphAlignment = Vortice.DirectWrite.ParagraphAlignment.Center;

            dc.DrawTextLayout(new System.Numerics.Vector2(rect.X + 4, rect.Y + 1), layout, brush);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            enableFace.Dispose(); enableLight.Dispose(); enableDark.Dispose();
            enableBorder.Dispose(); enableText.Dispose();
            disableFace.Dispose(); disableLight.Dispose(); disableDark.Dispose();
            disableBorder.Dispose(); disableText.Dispose();
            pressedFace.Dispose();
            format?.Dispose();
        }
    }
}
