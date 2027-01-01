using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;

using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.DXGI;
using Vortice.Mathematics;

using BveEx.Extensions.Native;

namespace Urbalis888.Display
{
    /// <summary>
    /// DMI 绘制：800×600（4:3）版面，纯色底 + 分层绘制。
    /// 速度表、刻度、标签、按钮由 Direct2D 绘制；状态图标全部使用内嵌图标素材；
        /// 站名来自线路 JSON 的车站名称；提示文本使用内置文本。
    /// </summary>
    public sealed class DmiRenderer : IDisposable
    {
        private const float LayoutWidth = 800f;
        private const float LayoutHeight = 600f;

        private readonly GraphicsDevice Device;
        private readonly Dictionary<string, ID2D1Bitmap> Bitmaps = new Dictionary<string, ID2D1Bitmap>();
        private readonly Dictionary<ulong, ID2D1SolidColorBrush> Brushes =
            new Dictionary<ulong, ID2D1SolidColorBrush>();
        private readonly Dictionary<string, IDWriteTextFormat> Formats = new Dictionary<string, IDWriteTextFormat>();
        private readonly Random standbyRandom = new Random();
        private bool standbyPositionSet;
        private int standbyPositionTime;
        private float standbyX;
        private float standbyY;
        private bool disposed;

        public DmiRenderer(GraphicsDevice device)
        {
            Device = device ?? throw new ArgumentNullException(nameof(device));
        }

        public void DrawDmi(ID2D1DeviceContext dc, Size size, VehicleState state)
        {
            // 800×600 版面在画布内等比缩放居中（4:3 时正好铺满）
            var scale = Math.Min(size.Width / LayoutWidth, size.Height / LayoutHeight);
            var offsetX = (size.Width - LayoutWidth * scale) / 2f;
            var offsetY = (size.Height - LayoutHeight * scale) / 2f;
            var background = new Color4(3f / 255f, 17f / 255f, 34f / 255f, 1f);
            dc.Clear(background);
            dc.Transform = System.Numerics.Matrix3x2.CreateScale(scale)
                           * System.Numerics.Matrix3x2.CreateTranslation(offsetX, offsetY);
            try
            {
                bool standby = Urbalis888Ats.IsCabScreenStandby();
                if (standby)
                {
                    int now = Urbalis888Ats.time;
                    int moveIntervalMs = (int)Math.Round(Math.Max(0, Config.SoftwareVersionMoveSeconds) * 1000);
                    if (!standbyPositionSet
                        || (moveIntervalMs > 0
                            && TimeOfDay.ElapsedMs(standbyPositionTime, now) >= moveIntervalMs))
                    {
                        standbyX = standbyRandom.Next(40, 560);
                        standbyY = standbyRandom.Next(40, 550);
                        standbyPositionTime = now;
                        standbyPositionSet = true;
                    }
                    DrawCabStandby(dc);
                }
                else
                {
                    standbyPositionSet = false;
                    DrawDial(dc);
                    DrawStaticIcons(dc);
                    DrawTextLayer(dc, state);
                    DrawDialogs(dc);
                }
                // 亮度百分比 10%~100% 直接对应 BVE 原始亮度 10%~100%
                var actualBrightness = Math.Max(10f, Math.Min(100f, UrbalisState.Brightness));
                if (actualBrightness < 100f)
                {
                    var alpha = (100f - actualBrightness) / 100f * 0.85f;
                    Fill(dc, 0, 0, LayoutWidth, LayoutHeight, new Color4(0f, 0f, 0f, alpha));
                }
                if (!standby) DrawDebugCrosshair(dc);
            }
            finally
            {
                dc.Transform = System.Numerics.Matrix3x2.Identity;
            }
        }

        private void DrawCabStandby(ID2D1DeviceContext dc)
        {
            var versionText = FormatSoftwareVersion();
            var text = "软件版本 " + versionText;
            DrawText(dc, text, standbyX, standbyY, 18, new Color4(1f, 0.5f, 0f, 1f));
        }

        private static string FormatSoftwareVersion()
        {
            var raw = (Config.SoftwareVersion ?? string.Empty).Trim();
            if (int.TryParse(raw, out var number))
            {
                number = Math.Max(0, Math.Min(999, number));
                return number.ToString("D3");
            }

            var version = typeof(DmiRenderer).Assembly.GetName().Version;
            int fallback = version == null ? 0 : version.Major * 100 + version.Minor * 10 + version.Build;
            fallback = Math.Max(0, Math.Min(999, fallback));
            return fallback.ToString("D3");
        }

        /// <summary>调试准星：画出鼠标命中的纹理坐标，用于验证透视/命中是否准确。</summary>
        private void DrawDebugCrosshair(ID2D1DeviceContext dc)
        {
            if (!Urbalis888Ats.ShowHover) return;

            var x = Urbalis888Ats.HoverX;
            var y = Urbalis888Ats.HoverY;
            var red = new Color4(1f, 0.15f, 0.15f, 1f);
            var brush = GetBrush(dc, red);

            dc.DrawLine(new System.Numerics.Vector2(x - 18, y), new System.Numerics.Vector2(x + 18, y), brush, 2f);
            dc.DrawLine(new System.Numerics.Vector2(x, y - 18), new System.Numerics.Vector2(x, y + 18), brush, 2f);

            const int seg = 24;
            var prev = new System.Numerics.Vector2(x + 6, y);
            for (var i = 1; i <= seg; i++)
            {
                var a = Math.PI * 2 * i / seg;
                var cur = new System.Numerics.Vector2(x + (float)(Math.Cos(a) * 6), y + (float)(Math.Sin(a) * 6));
                dc.DrawLine(prev, cur, brush, 1.5f);
                prev = cur;
            }

            using var layout = Device.DWriteFactory.CreateTextLayout(
                $"({x:F0},{y:F0})", GetFormat(14, true), 200, 20);
            dc.DrawTextLayout(new System.Numerics.Vector2(x + 10, y + 8), layout, brush);
        }
        private enum ButtonStyle
        {
            Gray,
            LightMenu,
            LightSpeaker,
            DarkMenu,
            DarkArrow,
        }

        private static readonly Color4 Background = new Color4(3f / 255f, 17f / 255f, 34f / 255f, 1f);

        private void DrawDial(ID2D1DeviceContext dc)
        {
            const float cx = 279, cy = 238;
            var rmr = UrbalisState.RMRMode && !UrbalisState.OffMode;
            // RMR 仍沿用正常表盘的角度映射，只是缩小到 0~5 对应的扇区
            var maxSpeed = Math.Max(1, Config.DialSpeedMax);
            var page = UrbalisState.OffMode ? 0 : Math.Max(0, Math.Min(1, UrbalisState.HmiPage));
            var maxTick = page == 1 ? Math.Min(Config.RMSpeed, maxSpeed) : maxSpeed;

            if (rmr)
            {
                // RMR 仪表仅显示 0 和 5 两个刻度，且不显示刻度数字
                foreach (var speed in new[] { 0.0, Math.Max(1, Config.RMRSpeed) })
                {
                    var angle = ((speed / maxSpeed * 288.0 - 144.0) / 180.0) * Math.PI;
                    DrawLine(dc, P(cx, cy, 124, 0, angle), P(cx, cy, 160, 0, angle), GreyText, 3f);
                }
            }
            else
            {
                for (var speed = 0.0; speed <= maxTick + 0.01; speed += 5)
                {
                    var angle = ((speed / maxSpeed * 288.0 - 144.0) / 180.0) * Math.PI;
                    var major = ((int)Math.Round(speed) % 20 == 0)
                                || (page == 1 && Math.Abs(speed - maxTick) < 0.01);
                    // 刻度外端保持 160；按参考图长刻度 36、短刻度 18
                    var inner = major ? 124.0 : 142.0;
                    DrawLine(dc, P(cx, cy, inner, 0, angle), P(cx, cy, 160, 0, angle), GreyText, major ? 3f : 2f);
                }

                if (page == 0)
                {
                    for (var speed = 0.0; speed <= maxSpeed + 0.01; speed += 20)
                    {
                        DrawDialLabel(dc, speed, maxSpeed);
                    }
                    if (maxSpeed > 0 && Math.Abs(maxSpeed % 20) > 0.01)
                    {
                        DrawDialLabel(dc, maxSpeed, maxSpeed);
                    }
                }
                else
                {
                    DrawDialLabel(dc, 0, maxSpeed);
                    DrawDialLabel(dc, maxTick, maxSpeed);
                }
            }

            if (Config.ShowKmh)
            {
                DrawAsciiCenteredRegular(dc, "km/h", cx, cy + 102, 32, GreyText);
            }
        }

        private void DrawDialLabel(ID2D1DeviceContext dc, double speed, double maxSpeed)
        {
            const float cx = 279, cy = 238;
            // 参考实机图：刻度数字半径约 0.52×外半径，字号约 30，且为 Arial 常规（不加粗）
            const float radius = 84f;
            const float fontSize = 30;
            var angle = ((speed / maxSpeed * 288.0 - 144.0) / 180.0) * Math.PI;
            var x = (float)(cx + radius * Math.Sin(angle));
            var y = (float)(cy - radius * Math.Cos(angle));
            DrawAsciiCenteredRegular(dc, ((int)Math.Round(speed)).ToString(CultureInfo.InvariantCulture),
                x, y, fontSize, GreyText);
        }

        private void DrawAsciiCenteredRegular(ID2D1DeviceContext dc, string text, float cx, float cy,
            float size, Color4 color)
        {
            if (string.IsNullOrEmpty(text)) return;
            using (var layout = Device.DWriteFactory.CreateTextLayout(text, GetFormat(size, true, false), 512, size * 2))
            {
                var w = layout.Metrics.WidthIncludingTrailingWhitespace;
                var h = layout.Metrics.Height;
                dc.DrawTextLayout(new System.Numerics.Vector2(cx - w / 2f, cy - h / 2f), layout,
                    GetBrush(dc, color));
            }
        }

        private void DrawAsciiCenteredRegularTop(ID2D1DeviceContext dc, string text, float cx, float y,
            float size, Color4 color)
        {
            if (string.IsNullOrEmpty(text)) return;
            using (var layout = Device.DWriteFactory.CreateTextLayout(text, GetFormat(size, true, false), 512, size * 2))
            {
                var w = layout.Metrics.WidthIncludingTrailingWhitespace;
                dc.DrawTextLayout(new System.Numerics.Vector2(cx - w / 2f, y), layout,
                    GetBrush(dc, color));
            }
        }

        private Color4 StyleBorder(ButtonStyle style)
        {
            switch (style)
            {
                case ButtonStyle.DarkMenu:
                case ButtonStyle.DarkArrow: return Black;
                default: return DarkGrey;
            }
        }

        private Color4 StyleFace(ButtonStyle style)
        {
            switch (style)
            {
                case ButtonStyle.LightMenu:
                case ButtonStyle.LightSpeaker: return GreyText;
                case ButtonStyle.DarkMenu: return DisabledMenuFace;
                case ButtonStyle.DarkArrow: return DisabledArrowFace;
                default: return GreyText;
            }
        }

        private Color4 StyleLight(ButtonStyle style)
        {
            switch (style)
            {
                case ButtonStyle.LightMenu:
                case ButtonStyle.LightSpeaker: return White;
                case ButtonStyle.DarkMenu: return DisabledMenuLight;
                case ButtonStyle.DarkArrow: return DisabledArrowLight;
                default: return White;
            }
        }

        private Color4 StyleDark(ButtonStyle style)
        {
            switch (style)
            {
                case ButtonStyle.LightMenu:
                case ButtonStyle.LightSpeaker: return MediumGrey;
                case ButtonStyle.DarkMenu: return DisabledMenuDark;
                case ButtonStyle.DarkArrow: return Black;
                default: return MediumGrey;
            }
        }

        private void DrawButtonShell(ID2D1DeviceContext dc, RectangleF rect, ButtonStyle style, bool pressed = false)
        {
            var r = pressed ? new RectangleF(rect.X, rect.Y + 1, rect.Width, rect.Height) : rect;
            Fill(dc, r.X, r.Y, r.Width, r.Height, StyleBorder(style));
            Fill(dc, r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4, StyleFace(style));

            var topLeft = pressed ? StyleDark(style) : StyleLight(style);
            var bottomRight = pressed ? StyleLight(style) : StyleDark(style);
            Fill(dc, r.X + 2, r.Y + 2, r.Width - 4, 2, topLeft);
            Fill(dc, r.X + 2, r.Y + 2, 2, r.Height - 4, topLeft);
            Fill(dc, r.X + 2, r.Bottom - 4, r.Width - 4, 2, bottomRight);
            Fill(dc, r.Right - 4, r.Y + 2, 2, r.Height - 4, bottomRight);
        }

        private void DrawButtons(ID2D1DeviceContext dc)
        {
            // 右侧菜单/工号面板会覆盖全部按钮，不再绘制被覆盖内容
            if (RightDialogOpen) return;

            // 工号按钮（仅壳体；文字在文字层绘制）
            if (!UrbalisState.AtbEndChange && UrbalisState.CabActive
                && !UrbalisState.AtcRestarting)
            {
                DrawButtonShell(dc, DmiLayout.CrewButtonRect, ButtonStyle.Gray,
                    Urbalis888Ats.IsPressed(Urbalis888Ats.ButtonIds.Crew));
            }

            // 右下角弹出面板覆盖翻页/菜单/喇叭/亮度按钮
            if (BottomOverlayOpen) return;

            // 翻页按钮：可用时灰色，不可用时深色
            var upEnabled = Urbalis888Ats.upbuttonClickable;
            var downEnabled = Urbalis888Ats.downbuttonClickable;
            DrawButtonShell(dc, DmiLayout.UpButtonRect,
                upEnabled ? ButtonStyle.Gray : ButtonStyle.DarkArrow,
                upEnabled && Urbalis888Ats.IsPressed(Urbalis888Ats.ButtonIds.Up));
            DrawButtonIcon(dc, "btn_up_icon.png", DmiLayout.UpButtonRect.X, DmiLayout.UpButtonRect.Y, IconKind.Up);
            DrawButtonShell(dc, DmiLayout.DownButtonRect,
                downEnabled ? ButtonStyle.Gray : ButtonStyle.DarkArrow,
                downEnabled && Urbalis888Ats.IsPressed(Urbalis888Ats.ButtonIds.Down));
            DrawButtonIcon(dc, "btn_down_icon.png", DmiLayout.DownButtonRect.X, DmiLayout.DownButtonRect.Y, IconKind.Down);

            // MENU：RM 下为可用浅色，其它模式为禁用深色
            var menuEnabled = UrbalisState.Driving == DrivingMode.RM || UrbalisState.OffMode;
            DrawButtonShell(dc, DmiLayout.MenuButtonRectMain,
                menuEnabled ? ButtonStyle.LightMenu : ButtonStyle.DarkMenu,
                menuEnabled && Urbalis888Ats.IsPressed(Urbalis888Ats.ButtonIds.Menu));
            DrawTextCentered(dc, "菜单",
                DmiLayout.MenuButtonRectMain.X + DmiLayout.MenuButtonRectMain.Width / 2f,
                DmiLayout.MenuButtonRectMain.Y + DmiLayout.MenuButtonRectMain.Height / 2f, 26, Black, true);

            // 喇叭 / 亮度：原版浅色按钮底 + 原版图标
            DrawButtonShell(dc, DmiLayout.SpeakerButtonRect, ButtonStyle.LightSpeaker,
                Urbalis888Ats.IsPressed(Urbalis888Ats.ButtonIds.Speaker));
            DrawButtonIcon(dc, "btn_speaker_icon.png",
                DmiLayout.SpeakerButtonRect.X, DmiLayout.SpeakerButtonRect.Y, IconKind.Speaker);
            DrawButtonShell(dc, DmiLayout.BrightnessButtonRect, ButtonStyle.LightSpeaker,
                Urbalis888Ats.IsPressed(Urbalis888Ats.ButtonIds.Brightness));
            DrawButtonIcon(dc, "btn_brightness_icon.png",
                DmiLayout.BrightnessButtonRect.X, DmiLayout.BrightnessButtonRect.Y, IconKind.Brightness);
        }

        private static bool RightDialogOpen =>
            Urbalis888Ats.MenuOpen || Urbalis888Ats.CREWIDsel;

        private static bool BottomOverlayOpen =>
            Urbalis888Ats.BMsel || UrbalisState.Overlay != ScreenOverlay.None;

        private enum IconKind { Up, Down, Speaker, Brightness }

        private void DrawButtonIcon(ID2D1DeviceContext dc, string file, float x, float y, IconKind fallback)
        {
            if (GetBitmap(file) != null)
            {
                Draw(dc, file, x, y);
                return;
            }

            // 缺少裁切素材时的兜底（尽量保持原版形状）
            var inner = new RectangleF(x + 12, y + 12, 38, 38);
            var cx = x + 31f;
            var cy = y + 31f;
            var brush = new Color4(0.08f, 0.08f, 0.08f, 1f);
            switch (fallback)
            {
                case IconKind.Up:
                    DrawLine(dc, new System.Numerics.Vector2(cx - 11, cy + 7),
                        new System.Numerics.Vector2(cx, cy - 8), brush, 5f);
                    DrawLine(dc, new System.Numerics.Vector2(cx, cy - 8),
                        new System.Numerics.Vector2(cx + 11, cy + 7), brush, 5f);
                    break;
                case IconKind.Down:
                    DrawLine(dc, new System.Numerics.Vector2(cx - 11, cy - 8),
                        new System.Numerics.Vector2(cx, cy + 7), brush, 5f);
                    DrawLine(dc, new System.Numerics.Vector2(cx, cy + 7),
                        new System.Numerics.Vector2(cx + 11, cy - 8), brush, 5f);
                    break;
                case IconKind.Speaker:
                    Fill(dc, inner.X + 2, inner.Y + 13, 7, 12, brush);
                    DrawLine(dc, new System.Numerics.Vector2(inner.X + 12, inner.Y + 12),
                        new System.Numerics.Vector2(inner.X + 20, inner.Y + 5), brush, 4f);
                    DrawLine(dc, new System.Numerics.Vector2(inner.X + 12, inner.Y + 26),
                        new System.Numerics.Vector2(inner.X + 20, inner.Y + 33), brush, 4f);
                    DrawLine(dc, new System.Numerics.Vector2(inner.X + 20, inner.Y + 5),
                        new System.Numerics.Vector2(inner.X + 20, inner.Y + 33), brush, 4f);
                    break;
                case IconKind.Brightness:
                    DrawCircle(dc, cx, cy, 9, brush, 3);
                    for (var i = 0; i < 8; i++)
                    {
                        var a = Math.PI * 2 * i / 8;
                        DrawLine(dc,
                            new System.Numerics.Vector2(cx + (float)(Math.Cos(a) * 14), cy + (float)(Math.Sin(a) * 14)),
                            new System.Numerics.Vector2(cx + (float)(Math.Cos(a) * 20), cy + (float)(Math.Sin(a) * 20)),
                            brush, 3f);
                    }
                    break;
            }
        }

        private void DrawBMSelection(ID2D1DeviceContext dc)
        {
            var panel = DmiLayout.BMSelectionRect;
            Fill(dc, panel.X, panel.Y, panel.Width, panel.Height, Background);
            // ACK 信息边框：1 秒周期闪烁（黄/黑各 500ms）
            var border = Urbalis888Ats.time % 1000 < 500 ? Yellow : Black;
            Stroke(dc, panel.X, panel.Y, panel.Width, panel.Height, border, 4);
            DrawTextCentered(dc, "强制后备模式?", 622, 491, 20, White, true);
            DrawButtonShell(dc, DmiLayout.BMForceRect, ButtonStyle.LightMenu,
                Urbalis888Ats.IsPressed(Urbalis888Ats.ButtonIds.BMForce));
            DrawTextCentered(dc, "强制",
                DmiLayout.BMForceRect.X + DmiLayout.BMForceRect.Width / 2f,
                DmiLayout.BMForceRect.Y + DmiLayout.BMForceRect.Height / 2f, 28, Black, true);
            DrawButtonShell(dc, DmiLayout.BMNormalRect, ButtonStyle.LightMenu,
                Urbalis888Ats.IsPressed(Urbalis888Ats.ButtonIds.BMNormal));
            DrawTextCentered(dc, "非强制",
                DmiLayout.BMNormalRect.X + DmiLayout.BMNormalRect.Width / 2f,
                DmiLayout.BMNormalRect.Y + DmiLayout.BMNormalRect.Height / 2f, 28, Black, true);
        }

        private void DrawScreenOverlay(ID2D1DeviceContext dc)
        {
            var panel = DmiLayout.OverlayPanelRect;
            Fill(dc, panel.X, panel.Y, panel.Width, panel.Height, Background);
            Stroke(dc, panel.X + 2, panel.Y + 2, panel.Width - 4, panel.Height - 4, Yellow, 4);

            var brightness = UrbalisState.Overlay == ScreenOverlay.Brightness;
            var value = brightness ? UrbalisState.Brightness : UrbalisState.Volume;

            // 使用现有喇叭/亮度按钮图标的白色版本（由原按钮图标提取形状）
            var iconFile = brightness ? "btn_brightness_icon_white.png" : "btn_speaker_icon_white.png";
            if (GetBitmap(iconFile) != null)
            {
                DrawBitmap(dc, iconFile, 460, 472, 56, 56, 0, 0, 62, 62);
            }
            else
            {
                DrawOverlayGlyph(dc, brightness ? IconKind.Brightness : IconKind.Speaker,
                    492, 499, White);
            }

            if (brightness)
            {
                var auto = DmiLayout.OverlayAutoRect;
                DrawButtonShell(dc, auto, ButtonStyle.LightMenu,
                    Urbalis888Ats.IsPressed(Urbalis888Ats.ButtonIds.LightAuto));
                DrawTextCentered(dc, "Auto", auto.X + auto.Width / 2f,
                    auto.Y + auto.Height / 2f, 20, Black);
            }

            var close = DmiLayout.OverlayCloseRect;
            DrawButtonShell(dc, close, ButtonStyle.LightMenu,
                Urbalis888Ats.IsPressed(Urbalis888Ats.ButtonIds.OverlayClose));
            var closeCx = close.X + close.Width / 2f;
            var closeCy = close.Y + close.Height / 2f;
            DrawLine(dc, new System.Numerics.Vector2(closeCx - 12, closeCy - 12),
                new System.Numerics.Vector2(closeCx + 12, closeCy + 12), Black, 5f);
            DrawLine(dc, new System.Numerics.Vector2(closeCx - 12, closeCy + 12),
                new System.Numerics.Vector2(closeCx + 12, closeCy - 12), Black, 5f);

            var minus = DmiLayout.OverlayMinusRect;
            DrawButtonShell(dc, minus, ButtonStyle.LightMenu,
                Urbalis888Ats.IsPressed(Urbalis888Ats.ButtonIds.OverlayMinus));
            var minusCx = minus.X + minus.Width / 2f;
            var minusCy = minus.Y + minus.Height / 2f;
            DrawLine(dc, new System.Numerics.Vector2(minusCx - 14, minusCy),
                new System.Numerics.Vector2(minusCx + 14, minusCy), Black, 6f);

            var plus = DmiLayout.OverlayPlusRect;
            DrawButtonShell(dc, plus, ButtonStyle.LightMenu,
                Urbalis888Ats.IsPressed(Urbalis888Ats.ButtonIds.OverlayPlus));
            var plusCx = plus.X + plus.Width / 2f;
            var plusCy = plus.Y + plus.Height / 2f;
            DrawLine(dc, new System.Numerics.Vector2(plusCx - 14, plusCy),
                new System.Numerics.Vector2(plusCx + 14, plusCy), Black, 6f);
            DrawLine(dc, new System.Numerics.Vector2(plusCx, plusCy - 14),
                new System.Numerics.Vector2(plusCx, plusCy + 14), Black, 6f);

            var bar = DmiLayout.OverlayBarRect;
            Fill(dc, bar.X, bar.Y, bar.Width, bar.Height, GreyText);
            // 10~100% 共 10 格，按百分比直接填充
            var minPercent = brightness ? 10 : 0;
            var ratio = Math.Max(minPercent, Math.Min(100, value)) / 100f;
            if (ratio > 0f)
            {
                Fill(dc, bar.X, bar.Y, bar.Width * ratio, bar.Height, Blue);
            }
            Stroke(dc, bar.X, bar.Y, bar.Width, bar.Height, Black, 2);
        }

        private void DrawOverlayGlyph(ID2D1DeviceContext dc, IconKind kind, float cx, float cy, Color4 color)
        {
            if (kind == IconKind.Speaker)
            {
                Fill(dc, cx - 21, cy - 9, 8, 18, color);
                FillPolygon(dc, new[]
                {
                    new System.Numerics.Vector2(cx - 14, cy - 17),
                    new System.Numerics.Vector2(cx + 10, cy - 30),
                    new System.Numerics.Vector2(cx + 10, cy + 30),
                    new System.Numerics.Vector2(cx - 14, cy + 17),
                }, color);
                return;
            }

            DrawCircle(dc, cx, cy, 14, color, 4);
            for (var i = 0; i < 8; i++)
            {
                var a = Math.PI * 2 * i / 8;
                DrawLine(dc,
                    new System.Numerics.Vector2(cx + (float)(Math.Cos(a) * 21),
                        cy + (float)(Math.Sin(a) * 21)),
                    new System.Numerics.Vector2(cx + (float)(Math.Cos(a) * 29),
                        cy + (float)(Math.Sin(a) * 29)),
                    color, 4f);
            }
        }

        private void DrawCrewDialog(ID2D1DeviceContext dc)
        {
            var panel = DmiLayout.CrewDialogRect;
            Fill(dc, panel.X, panel.Y, panel.Width, panel.Height, Background);
            Stroke(dc, panel.X + 2, panel.Y + 2, panel.Width - 4, panel.Height - 4, Yellow, 4);

            DrawTextCentered(dc, "请输入司机工号", 626.5f, 34f, 22, GreyText, true);

            var display = DmiLayout.CrewDisplayRect;
            Fill(dc, display.X, display.Y, display.Width, display.Height, StyleBorder(ButtonStyle.Gray));
            Fill(dc, display.X + 2, display.Y + 2, display.Width - 4, display.Height - 4, StyleFace(ButtonStyle.LightMenu));
            if (Urbalis888Ats.CrewID.Count > 0)
            {
                DrawTextCentered(dc, string.Concat(Urbalis888Ats.CrewID),
                    display.X + display.Width / 2f, display.Y + display.Height / 2f, 20, Black);
            }

            var clear = DmiLayout.CrewClearRect;
            DrawButtonShell(dc, clear, ButtonStyle.Gray, Urbalis888Ats.IsPressed(Urbalis888Ats.ButtonIds.CrewClear));
            DrawTextCentered(dc, "CLEAR", clear.X + clear.Width / 2f, clear.Y + clear.Height / 2f, 26, Black);

            for (var i = 0; i < DmiLayout.CrewKeyLabels.Length; i++)
            {
                var rect = DmiLayout.CrewKeyRect(i);
                var pressed = Urbalis888Ats.IsPressed(Urbalis888Ats.ButtonIds.CrewKeyBase + i);
                DrawButtonShell(dc, rect, ButtonStyle.Gray, pressed);

                if (i == 9)
                {
                    // 取消
                    var cx = rect.X + rect.Width / 2f;
                    var cy = rect.Y + rect.Height / 2f;
                    var red = new Color4(0.85f, 0.08f, 0.08f, 1f);
                    DrawLine(dc, new System.Numerics.Vector2(cx - 12, cy - 12),
                        new System.Numerics.Vector2(cx + 12, cy + 12), red, 5f);
                    DrawLine(dc, new System.Numerics.Vector2(cx - 12, cy + 12),
                        new System.Numerics.Vector2(cx + 12, cy - 12), red, 5f);
                }
                else if (i == 11)
                {
                    // 确认
                    var cx = rect.X + rect.Width / 2f;
                    var cy = rect.Y + rect.Height / 2f;
                    var green = new Color4(0.15f, 0.8f, 0.2f, 1f);
                    DrawLine(dc, new System.Numerics.Vector2(cx - 13, cy + 1),
                        new System.Numerics.Vector2(cx - 3, cy + 11), green, 5f);
                    DrawLine(dc, new System.Numerics.Vector2(cx - 3, cy + 11),
                        new System.Numerics.Vector2(cx + 15, cy - 11), green, 5f);
                }
                else
                {
                    DrawTextCentered(dc, DmiLayout.CrewKeyLabels[i],
                        rect.X + rect.Width / 2f, rect.Y + rect.Height / 2f, 28, Black);
                }
            }
        }

        private void DrawMenu(ID2D1DeviceContext dc)
        {
            var panel = DmiLayout.MenuDialogRect;
            Fill(dc, panel.X, panel.Y, panel.Width, panel.Height, Background);
            Stroke(dc, panel.X + 2, panel.Y + 2, panel.Width - 4, panel.Height - 4, Yellow, 4);

            DrawTextCentered(dc, DmiLayout.MenuTitle(Urbalis888Ats.MenuPage),
                panel.X + panel.Width / 2f, 34f, 28, GreyText, true);

            var entries = DmiLayout.MenuEntries(Urbalis888Ats.MenuPage);
            for (var i = 0; i < entries.Length; i++)
            {
                var rect = DmiLayout.MenuButtonRect(i, entries.Length);
                DrawButtonShell(dc, rect, ButtonStyle.LightMenu,
                    Urbalis888Ats.IsPressed(Urbalis888Ats.ButtonIds.MenuEntryBase + i));
                var size = entries[i].Length > 6 ? 22 : 26;
                DrawTextCentered(dc, entries[i], rect.X + rect.Width / 2f,
                    rect.Y + rect.Height / 2f, size, Black, true);
            }
        }

        private void DrawDialogs(ID2D1DeviceContext dc)
        {
            if (UrbalisState.AtcState == AtcOperatingState.Restarting) return;
            if (Urbalis888Ats.MenuOpen)
            {
                DrawMenu(dc);
            }
        else if (Urbalis888Ats.CREWIDsel && UrbalisState.CabActive)
        {
            DrawCrewDialog(dc);
        }
            else if (Urbalis888Ats.BMsel)
            {
                DrawBMSelection(dc);
            }
            else if (UrbalisState.Overlay != ScreenOverlay.None)
            {
                DrawScreenOverlay(dc);
            }
        }

        private void DrawStaticIcons(ID2D1DeviceContext dc)
        {
            // 顶部静态标签（字符串，不再烤在底图里）
            // 日志框（x=75，宽 375）内三等分，各列中心为 137.5 / 262.5 / 387.5
            // 按参考图定位：三列中心约为 147 / 250 / 356
            const float topCol1 = 147f, topCol2 = 250f, topCol3 = 356f;
            DrawTextCenter(dc, "下一站", topCol1, 8, 20, GreyText);
            DrawTextCenter(dc, "终点站", topCol2, 8, 20, GreyText);
            DrawTextCenter(dc, "发车时间", topCol3, 8, 20, GreyText);

            DrawButtons(dc);
            var atcRestarting = UrbalisState.AtcState == AtcOperatingState.Restarting;
            var atcBypassed = UrbalisState.AtcState == AtcOperatingState.Bypassed;
            var atcOffline = atcRestarting || atcBypassed;

            if (!RightDialogOpen)
            {
                // DEP 小窗：只有站内停准、通信正常、门关闭且有发车倒计时时显示
                // N.png 的 "DEP:" 内容中心约在帧内 x=73.5，放在右侧第 2 列中心
                if (!atcOffline && UrbalisState.ShowDepartureCountdown)
                    DrawFrame(dc, "N.png", DmiLayout.RightColumn2Center - 73.5f, 65, 64, 64, 1);
            }

            if (!atcOffline && UrbalisState.ShowTargetInfo) Draw(dc, "A2.png", 1, 148);

            // 站名：来自线路 JSON 的 stations[].name，未找到时回退为 N号站 / ---
            var commHealthy = UrbalisState.CommunicationHealthy;
            var identified = UrbalisState.Localised && UrbalisState.TrainIdentified;
            var identityAvailable = identified && commHealthy;
            // 钥匙激活后的 OFF 模式在已定位且有有效移动授权时，仍按正常识别状态显示
            // 停车窗、门使能、ATB、无线状态等信息；非通信 BM 暂不要求识别。
            var offModeInfoAvailable = UrbalisState.OffMode
                                       && UrbalisState.CabActive
                                       && UrbalisState.LocalisedMovementAuthorityValid;
            // IXL 按 BM 规则处理：下一站和终点站保持 ---，目的地保持 --，发车时间保持空白。
            // 只有 CBTC 且识别完成后才显示轨旁站点计划信息。
            var stationInfoAvailable = identityAvailable
                                       && UrbalisState.Level == OperationLevel.CBTC
                                       && !UrbalisState.OffMode
                                       && !UrbalisState.RMRMode
                                       && !atcOffline;
            // 车次号/目的地也必须完成定位、识别且通信有效后才显示。
            var vehicleInfoAvailable = identityAvailable && !atcOffline;
            // 虚拟站台在 CBTC 下以“停车点停稳 + TDT 点亮”作为解除占位符/更新下一站与发车时间的时机。
            // 仅 TDT 点亮（车头车尾刚压入站台闭塞、尚未停稳）时保持原“当前站”显示与空发车时间。
            var virtualTdtRevealed = stationInfoAvailable
                                     && UrbalisState.Level == OperationLevel.CBTC
                                     && StationManager.NextStation.Virtual
                                     && Urbalis888Ats.mapPlugin?.TdtVisible == true
                                     && (StationManager.VirtualStoppedAtStation || StationManager.Arrived);
            // 虚拟站台停稳在停车点（用于顶部发车时间：扣车期间停稳也显示，起步后隐藏）。
            var virtualAtStop = stationInfoAvailable
                                && UrbalisState.Level == OperationLevel.CBTC
                                && StationManager.NextStation.Virtual
                                && Math.Abs(StationManager.NextStation.StopPosition - Urbalis888Ats.location)
                                   < Config.DoorEnableWindow
                                && Math.Abs(UrbalisState.SpeedKmh) < 0.5
                                && !StationManager.Departed;
            // 现实逻辑：CBTC 刚停稳、开门前显示占位，开门后出现倒计时时才更新。
            var cbtcStopPlaceholder = stationInfoAvailable
                                      && UrbalisState.Level == OperationLevel.CBTC
                                      && StationManager.Stopped
                                      && !StationManager.Arrived
                                      && !virtualTdtRevealed;
            DrawStationNameCentered(dc,
                stationInfoAvailable && !cbtcStopPlaceholder ? Urbalis888Ats.nowNextStationNumber : 0, topCol1, 39);
            DrawTextCenter(dc,
                UrbalisState.OffMode || atcOffline
                    ? "---"
                    : stationInfoAvailable ? FormatTerminal(Urbalis888Ats.destination) : "---",
                topCol2, 39, 20, White);
            if (!RightDialogOpen
                && (UrbalisState.ShowDepartureCountdown
                    || (virtualTdtRevealed && virtualAtStop
                        && StationManager.NextStation.DepartureTime > 0)))
            {
                var depTop = TimeSpan.FromMilliseconds(StationManager.NextStation.DepartureTime);
                DrawTextCenter(dc,
                    string.Format("{0:D2}:{1:D2}:{2:D2}", (int)depTop.TotalHours % 24, depTop.Minutes, depTop.Seconds),
                    topCol3, 39, 20, White);
            }
            else if (!RightDialogOpen && !UrbalisState.AtbEndChange && cbtcStopPlaceholder)
            {
                DrawTextCenter(dc, "--:--:--", topCol3, 39, 20, White);
            }
            if (!RightDialogOpen)
            {
                var rightDestination = UrbalisState.OffMode || atcOffline
                    ? "--"
                    : vehicleInfoAvailable
                        ? FormatDestination(Urbalis888Ats.destination)
                        : "--";
                DrawTextCentered(dc, rightDestination, DmiLayout.TopDestinationCenter, 20, 20, White);
            }

            // 门模式帧按实际门模式开关位置计算；正常 EUM 下仍由 M7 绘制条件隐藏，
            // ATC 旁路（EUM）时按需求正常显示 M7。
            var doorFrame = (int)UrbalisState.Door - 1;
            if (doorFrame < 0 || doorFrame > 2) doorFrame = 3;
            // M1：AM > CM > RMF/RMR/RM2 > ATC切除 > 其它
            var modeFrame = UrbalisState.RMRMode ? (int)DrivingMode.RM : (int)UrbalisState.Driving;
            if (modeFrame < 0 || modeFrame > 3) modeFrame = 3;
            // M2：显示当前控制级别；RMR（限制人工后退）按 IXL 显示。
            var levelFrame = UrbalisState.RMRMode
                ? (int)OperationLevel.IXL
                : UrbalisState.Level == OperationLevel.BM
                ? (int)OperationLevel.BM
                : UrbalisState.Level == OperationLevel.CBTC
                    ? (int)OperationLevel.CBTC
                    : (int)OperationLevel.IXL;
            // M4：已定位且有设备能力时由 StopWindow 状态控制；未定位时状态本身为 None。
            // RMF（向前限制人工驾驶）不显示停车图标。
            var m4Frame = UrbalisState.Driving == DrivingMode.RM && !UrbalisState.RMRMode
                ? 0
                : (int)UrbalisState.StopWindow;
            // 右侧状态图标；右侧面板打开时不绘制
            if (!RightDialogOpen)
            {
                if (atcRestarting)
                {
                    // ATC 重启：M 区不显示（M1..M10 全部隐藏；C1/C2-C3/C4/C5 另行绘制）。
                }
                else if (atcBypassed)
                {
                    // ATC 旁路：M1=EUM；不显示 M2 级别；仅开门时 M5 无授权开门；
                    // M7 门模式正常显示；M9 无线电与 M10 定位状态正常显示；其余 M 图标不显示。
                    DrawFrame(dc, "M1.png", DmiLayout.RightColumn2Center - 66f, 132, 64, 64,
                        (int)DrivingMode.EUM);
                    if (Urbalis888Ats.doorOpen)
                        DrawFrame(dc, "M5.png", DmiLayout.RightColumn2Center - 65f, 266, 64, 64, 4);
                    DrawFrame(dc, "M7.png", DmiLayout.RightColumn2Center - 69.5f, 333, 64, 64, doorFrame);
                    DrawFrame(dc, "M9.png", DmiLayout.RightColumn2Center - 52.5f, 400, 64, 64,
                        UrbalisState.RadioFailure || !UrbalisState.RadioAvailable ? 0 : 1);
                    DrawFrame(dc, "M10_RM.png", DmiLayout.RightColumn3Center - 69f, 400, 64, 64,
                        UrbalisState.Localised ? 1 : 0);
                }
                else if (UrbalisState.OffMode && !offModeInfoAvailable)
                {
                    // OFF：只保留速度表；除 ATB 有效、未授权开门、紧急制动和无线电无效外不显示控车图标。
                    if (UrbalisState.AutoTurnbackAvailable
                        && Urbalis888Ats.time % 1000 < 500)
                        DrawFrame(dc, "M3.png", DmiLayout.RightColumn2Center - 42.5f, 199, 64, 64, 1);
                    if (UrbalisState.DoorRelease == DoorReleaseState.Released)
                        DrawFrame(dc, "M5.png", DmiLayout.RightColumn2Center - 65f, 266, 64, 64, 4);
                    if (UrbalisState.EbState == 0)
                        DrawFrame(dc, "M8.png", DmiLayout.RightColumn3Center - 70f, 333, 64, 64, 0);
                    if (!TryDrawMemoryLocalizationIcon(dc)
                        && (UrbalisState.SpecialState == SpecialStateKind.RmUnlocalised
                            || UrbalisState.SpecialState == SpecialStateKind.RmLocalised))
                        DrawFrame(dc, "M10_RM.png", DmiLayout.RightColumn3Center - 69f, 400, 64, 64,
                            (int)UrbalisState.SpecialState);
                }
                else if (identityAvailable)
                {
                    // M3：ATB 有效范围内绿色闪烁；ATB 激活后黄色常亮。
                    if (UrbalisState.AtbActive)
                        DrawFrame(dc, "M3.png", DmiLayout.RightColumn2Center - 42.5f, 199, 64, 64, 2);
                    else if (UrbalisState.AutoTurnbackAvailable
                             && Urbalis888Ats.time % 1000 < 500)
                        DrawFrame(dc, "M3.png", DmiLayout.RightColumn2Center - 42.5f, 199, 64, 64, 1);
                    DrawFrame(dc, "M4.png", DmiLayout.RightColumn3Center - 68.5f, 199, 64, 64, m4Frame);
                    DrawFrame(dc, "M5.png", DmiLayout.RightColumn2Center - 65f, 266, 64, 64, (int)UrbalisState.DoorRelease);
                    if (!UrbalisState.OffMode)
                        DrawFrame(dc, "M6.png", DmiLayout.RightColumn3Center - 69f, 266, 64, 64,
                            (int)UrbalisState.DepartureIndication);
                    DrawFrame(dc, "M8.png", DmiLayout.RightColumn3Center - 70f, 333, 64, 64, UrbalisState.EbState);
                    if (!TryDrawMemoryLocalizationIcon(dc))
                        DrawFrame(dc, "M10_RM.png", DmiLayout.RightColumn3Center - 69f, 400, 64, 64,
                            (int)UrbalisState.SpecialState);
                }
                else if (UrbalisState.Localised
                         && UrbalisState.DeviceCapability != DeviceCapability.None)
                {
                    // 非通信 BM 等已定位但尚未完成识别/通信的情况：
                    // 暂时不要求识别，停车窗、门使能和无线状态仍正常显示。
                    if (UrbalisState.AtbActive)
                        DrawFrame(dc, "M3.png", DmiLayout.RightColumn2Center - 42.5f, 199, 64, 64, 2);
                    else if (UrbalisState.AutoTurnbackAvailable
                             && Urbalis888Ats.time % 1000 < 500)
                        DrawFrame(dc, "M3.png", DmiLayout.RightColumn2Center - 42.5f, 199, 64, 64, 1);
                    DrawFrame(dc, "M4.png", DmiLayout.RightColumn3Center - 68.5f, 199, 64, 64, m4Frame);
                    DrawFrame(dc, "M5.png", DmiLayout.RightColumn2Center - 65f, 266, 64, 64, (int)UrbalisState.DoorRelease);
                    if (UrbalisState.EbState == 0)
                        DrawFrame(dc, "M8.png", DmiLayout.RightColumn3Center - 70f, 333, 64, 64, 0);
                    if (!TryDrawMemoryLocalizationIcon(dc)
                        && (UrbalisState.SpecialState == SpecialStateKind.RmUnlocalised
                            || UrbalisState.SpecialState == SpecialStateKind.RmLocalised))
                        DrawFrame(dc, "M10_RM.png", DmiLayout.RightColumn3Center - 69f, 400, 64, 64,
                            (int)UrbalisState.SpecialState);
                }
                else
                {
                    // 未完成识别/定位时，M 区只允许未授权开门、无线电无效和定位显示。
                    if (UrbalisState.AtbActive)
                        DrawFrame(dc, "M3.png", DmiLayout.RightColumn2Center - 42.5f, 199, 64, 64, 2);
                    if (UrbalisState.DoorRelease == DoorReleaseState.Released)
                        DrawFrame(dc, "M5.png", DmiLayout.RightColumn2Center - 65f, 266, 64, 64, 4);
                    if (UrbalisState.EbState == 0)
                        DrawFrame(dc, "M8.png", DmiLayout.RightColumn3Center - 70f, 333, 64, 64, 0);
                    if (!TryDrawMemoryLocalizationIcon(dc)
                        && (UrbalisState.SpecialState == SpecialStateKind.RmUnlocalised
                            || UrbalisState.SpecialState == SpecialStateKind.RmLocalised))
                        DrawFrame(dc, "M10_RM.png", DmiLayout.RightColumn3Center - 69f, 400, 64, 64,
                            (int)UrbalisState.SpecialState);
                }
                if (!atcOffline)
                {
                    // 无线状态始终显示：0=无线不可用/故障，1=无线可用。
                    DrawFrame(dc, "M9.png", DmiLayout.RightColumn2Center - 52.5f, 400, 64, 64,
                        UrbalisState.RadioFailure || !UrbalisState.RadioAvailable ? 0 : 1);
                    // 门模式显示的是门模式开关位置；RM/OFF/EUM/ATB 不显示。
                    if (!UrbalisState.OffMode && UrbalisState.Driving != DrivingMode.RM
                        && UrbalisState.Driving != DrivingMode.EUM && !UrbalisState.AtbActive)
                        DrawFrame(dc, "M7.png", DmiLayout.RightColumn2Center - 69.5f, 333, 64, 64, doorFrame);
                    // 驾驶模式与控制级别是基本模式信息，不依赖识别/定位状态；OFF 时不显示。
                    if (!UrbalisState.OffMode)
                    {
                        DrawFrame(dc, "M1.png", DmiLayout.RightColumn2Center - 66f, 132, 64, 64, modeFrame);
                        DrawFrame(dc, "M2.png", DmiLayout.RightColumn3Center - 68f, 132, 64, 64, levelFrame);
                    }
                }
                // 司机室激活状态图标与下方翻页按钮同中心线
                // C5：上三角=当前司机室，下三角=尾端；白=未激活，绿=激活，红=ATC 旁路。
                // 帧 0=两端未激活（ATC 重启），帧 2=本端激活，帧 7=两端红（ATC 旁路）。
                var c5Frame = atcBypassed ? 7 : atcRestarting ? 0 : (UrbalisState.CabActive ? 2 : 0);
                DrawFrame(dc, "C5.png",
                    DmiLayout.UpButtonRect.X + DmiLayout.UpButtonRect.Width / 2f - 16.5f, 400, 64, 64,
                    c5Frame);
            }

            // 牵引/制动状态始终显示；未接通状态退回惰行帧，避免隐藏 C1
            var c1Frame = atcRestarting ? (int)ATOControlState.Coast : (int)UrbalisState.ATOState;
            if (c1Frame != (int)ATOControlState.Power
                && c1Frame != (int)ATOControlState.Brake
                && c1Frame != (int)ATOControlState.Coast)
                c1Frame = (int)ATOControlState.Coast;
            DrawFrame(dc, "C1.png", 25, 400, 64, 64, c1Frame);
            // C2-C3 帧：0 空白 / 1 AM-CBTC / 2 AM-BM（BM 预选模式，OFF 模式也显示）
            var selFrame = atcRestarting ? 0
                : UrbalisState.EnforceBMDisplay == EnforceBMMode.AM_CBTC ? 1
                : UrbalisState.EnforceBMDisplay == EnforceBMMode.AM_BM ? 2 : 0;
            DrawFrame(dc, "C2-C3.png", 115, 400, 64, 64, selFrame);

            // C4 区（激活状态 C5 左侧）：车辆制动力减小图标，由车辆侧插件反馈决定是否显示。
            // 原始图标取自 DMI 手册 image16/image17（帧0=制动力降低，帧1=正常/无信息空白）；
            // 参考实车图在 EUM/ATC 旁路时仍按车辆反馈显示。
            if (VehicleInterface.BrakeForceReduced)
                DrawFrame(dc, "C4.png", 344, 400, 64, 64, 0);

            if (UrbalisState.NewMessageFlag == 1) Draw(dc, "NM.png", 41, 478);
            DrawFrame(dc, "Life.png", 7, 558, 40, 40, UrbalisState.Heartbeat);

        }

        /// <summary>
        /// 仅在“记忆定位待确认且尚未建立定位”时复用 DMI 既有 M10_RM.png 帧 1 显示闪烁 L
        /// （亮 500ms / 灭 500ms），替代正常未定位帧 0 的稳态打叉 L。
        /// 一旦已建立定位（96804 成功，或重新刷两个应答器完成定位）或进入 CBTC/CM 可用，
        /// 不再覆盖，交由既有 M10 逻辑按实际定位状态显示：已定位的 RM/IXL 显示 L，
        /// CBTC/CM 可用后隐藏；未定位时显示打叉 L。
        /// 返回 true 表示本次已按记忆定位待确认状态处理（含熄灭半周期不绘制）。
        /// </summary>
        private bool TryDrawMemoryLocalizationIcon(ID2D1DeviceContext dc)
        {
            var state = UrbalisState.MemoryLocalization;
            if (!UrbalisState.MemoryLocalizationVisible
                || state != MemoryLocalizationState.Pending
                || UrbalisState.Localised
                || UrbalisState.AtbEndChange
                || RightDialogOpen
                || BottomOverlayOpen
                || Urbalis888Ats.IsCabScreenStandby())
            {
                return false;
            }

            if (Urbalis888Ats.time % 1000 >= 500)
                return true; // 确认前 L 闪烁：亮 500ms / 灭 500ms，熄灭半周期不绘制

            DrawFrame(dc, "M10_RM.png", DmiLayout.RightColumn3Center - 69f, 400, 64, 64, 1);
            return true;
        }

        private void DrawTextLayer(ID2D1DeviceContext dc, VehicleState state)
        {
            // 超速/干预色块
            if (UrbalisState.EbLevel != EbLevelState.None)
            {
                var c = UrbalisState.EbLevel == EbLevelState.Intervention ? Red : OrangeRed;
                Fill(dc, 7, 2, 64, 64, c);
            }

            // 目标速度 + 距离条（仅 ShowTargetInfo）
            if (UrbalisState.ShowTargetInfo)
            {
                // 目标速度居中显示在目标距离条（条中心 x=57.5）正上方
                DrawAsciiCenteredRegularTop(dc, UrbalisState.TargetSpeedKmh.ToString(CultureInfo.InvariantCulture),
                    57.5f, 90, 36, White);
                var h = Math.Max(0, Math.Min(200, UrbalisState.TargetDistanceBar));
                Fill(dc, 45, 368 - h, 25, h, UrbalisState.TargetDistanceColor);
            }

            // 消息框：高优先级信息单独居中显示，其他信息隐藏；普通日志最新在最上面
            var messages = Urbalis888Ats.Messages;
            var highPriorityMessageId = 0;
            if (messages != null && messages.Count > 0)
            {
                var lastMessage = messages[messages.Count - 1];
                if (lastMessage.Item3 == 2) highPriorityMessageId = lastMessage.Item2;
            }

            if (highPriorityMessageId > 0)
            {
                if (!(highPriorityMessageId == 3 && !UrbalisState.CommunicationHealthy))
                {
                    var text = GetMessageText(highPriorityMessageId);
                    if (!string.IsNullOrEmpty(text))
                        DrawTextCentered(dc, text, 262.5f, 518.5f, 27, White);
                }
            }
            else if (messages != null && messages.Count > 0)
            {
                var ids = new[] { UrbalisState.MessageIndex0, UrbalisState.MessageIndex1, UrbalisState.MessageIndex2 };
                var rowCenters = new[] { 492f, 518f, 544f };
                for (var row = 0; row < 3; row++)
                {
                    if (ids[row] <= 0) continue;
                    if (ids[row] == 3 && !UrbalisState.CommunicationHealthy) continue;
                    var text = GetMessageText(ids[row]);
                    if (!string.IsNullOrEmpty(text))
                        DrawTextLeftCentered(dc, text, 138, rowCenters[row], 18, White);
                }

                if (messages[messages.Count - 1].Item3 != 2)
                {
                    var count = messages.Count;
                    var topIndex = count <= 3 ? count - 1 : Math.Min(Urbalis888Ats.msgpos, count - 1);
                    for (var row = 0; row < 3; row++)
                    {
                        var idx = topIndex - row;
                        if (idx < 0 || idx >= count) continue;
                        var t2 = TimeSpan.FromMilliseconds(messages[idx].Item1);
                        DrawTextLeftCentered(dc,
                            string.Format("{0:D2}:{1:D2}", (int)t2.TotalHours % 24, t2.Minutes),
                            82, rowCenters[row], 18, White);
                    }
                }
            }

            // 数字速度
            DrawTextCentered(dc, Convert.ToString(Math.Ceiling(Math.Abs(state.Speed))), 279, 238, 28, White);

            // 车次 / 日期时间
            if (!RightDialogOpen)
            {
                var atcOffline = UrbalisState.AtcState == AtcOperatingState.Restarting
                                 || UrbalisState.AtcState == AtcOperatingState.Bypassed;
                var serviceNumber = !atcOffline
                                    && UrbalisState.Localised && UrbalisState.TrainIdentified
                                    && UrbalisState.CommunicationHealthy
                                    && Urbalis888Ats.trainNumber > 0
                    ? Urbalis888Ats.trainNumber.ToString("D4")
                    : "---";
                DrawTextCentered(dc, serviceNumber,
                    DmiLayout.RightColumn1Center, 20, 20, White);
            }

            var atcRestartingForClock = UrbalisState.AtcState == AtcOperatingState.Restarting;
            DrawText(dc, FormatDateTimeText(atcRestartingForClock, Urbalis888Ats.scenarioDate,
                Urbalis888Ats.time), 93, 565, 20, GreyText);

            // 司机号按钮文字
            if (!RightDialogOpen && !UrbalisState.AtbEndChange && UrbalisState.CabActive
                && UrbalisState.AtcState != AtcOperatingState.Restarting)
            {
                var crew = Urbalis888Ats.CrewID.Count > 0
                    ? string.Concat(Urbalis888Ats.CrewID)
                    : "---";
                DrawTextCentered(dc, crew,
                    DmiLayout.CrewButtonRect.X + DmiLayout.CrewButtonRect.Width / 2f, 30, 20, Black);
            }

            // 离站倒计时：停准、通信正常、门关闭且存在发车时间
            if (!RightDialogOpen && UrbalisState.ShowDepartureCountdown
                && UrbalisState.AtcState != AtcOperatingState.Restarting
                && UrbalisState.AtcState != AtcOperatingState.Bypassed)
            {
            var remain = TimeOfDay.RemainingMs(Urbalis888Ats.time,
                StationManager.NextStation.DepartureTime) / 1000;
                var text = remain > 99
                    ? (Urbalis888Ats.time % 1000 < 500 ? "99" : "  ")
                    : Math.Max(0, remain).ToString();
                DrawTextCenter(dc, text, DmiLayout.RightColumn3Center, 75, 36, GreyText);

            }

            // 消息框边框
            var frame = DmiLayout.LogFrameRect;
            if (UrbalisState.AckBlink || highPriorityMessageId > 0)
            {
                var c = Urbalis888Ats.time % 1000 < 500 ? Yellow : Black;
                Stroke(dc, frame.X, frame.Y, frame.Width, frame.Height, c, 4);
            }
            else
            {
                Stroke(dc, frame.X, frame.Y, frame.Width, frame.Height, White, 4);
            }

            // BM 确认框
            if (Urbalis888Ats.RMsel && Urbalis888Ats.time % 1000 < 500)
            {
                Stroke(dc, 455, 467, 336, 130, Yellow, 4);
            }

            DrawNeedle(dc);
        }

        /// <summary>指针与速度三角：角度 = ((速度/100*288) - 144) 度，画笔尺寸/形状同原 TGMTPainter。</summary>
        private void DrawNeedle(ID2D1DeviceContext dc)
        {
            const float cx = 279, cy = 238;
            var dialMax = Math.Max(1, Config.DialSpeedMax);
            // 指针按 1 km/h 一档跳动；实际速度上取整，推荐/干预速度下取整
            var speedStep = Math.Ceiling(Math.Abs(UrbalisState.SpeedKmh));
            var angle = ((speedStep / dialMax * 288 - 144) / 180.0) * Math.PI;
            var color = UrbalisState.EbLevel == EbLevelState.Intervention ? Red
                : UrbalisState.EbLevel == EbLevelState.Warning ? OrangeRed : White;

            // ERA ERTMS 015560 Figure 34：圆盘直径50 cells、指针长80 cells（9 cells 宽主体，
            // 末端 15 cells 为 3 cells 宽的细头，中间 8 cells 渐变）。
            // 圆半径约 0.21×外半径；针尖与长刻度内端（半径 124）重合
            const float circleRadius = 33.5f;
            const float tipEnd = 124f;
            const float needleScale = (tipEnd - circleRadius) / 80f;
            const float bodyHalfWidth = 9f * needleScale / 2f;
            const float tipHalfWidth = 3f * needleScale / 2f;
            const float bodyEnd = circleRadius + 57f * needleScale;
            const float taperEnd = circleRadius + 65f * needleScale;
            FillPolygon(dc, new[]
            {
                P(cx, cy, circleRadius, -bodyHalfWidth, angle),
                P(cx, cy, bodyEnd, -bodyHalfWidth, angle),
                P(cx, cy, taperEnd, -tipHalfWidth, angle),
                P(cx, cy, tipEnd, -tipHalfWidth, angle),
                P(cx, cy, tipEnd, tipHalfWidth, angle),
                P(cx, cy, taperEnd, tipHalfWidth, angle),
                P(cx, cy, bodyEnd, bodyHalfWidth, angle),
                P(cx, cy, circleRadius, bodyHalfWidth, angle),
            }, color);
            DrawCircle(dc, cx, cy, circleRadius, color, 6);

            if (!UrbalisState.OffMode && UrbalisState.RecommendSpeedKmh >= 0)
            {
                var recommendSpeed = Math.Floor(UrbalisState.RecommendSpeedKmh);
                DrawLimitPointer(dc, recommendSpeed, dialMax, Yellow);
            }

            if (!UrbalisState.OffMode && UrbalisState.EbPatternSpeedKmh >= 0)
            {
                var limitSpeed = Math.Floor(UrbalisState.EbPatternSpeedKmh);
                DrawLimitPointer(dc, limitSpeed, dialMax, Red);
            }
        }

        /// <summary>
        /// 推荐/紧急制动限速三角指针。参考实机照片：宽底边在刻度外侧、尖端指向盘心，
        /// 底边宽度约等于指针长度，整体明显大于旧版细三角。
        /// </summary>
        private void DrawLimitPointer(ID2D1DeviceContext dc, double speed, double dialMax, Color4 color)
        {
            const float cx = 279, cy = 238;
            var angle = ((speed / dialMax * 288 - 144) / 180.0) * Math.PI;
            FillTriangle(dc, new[]
            {
                P(cx, cy, 146, 0, angle),
                P(cx, cy, 175, -15, angle),
                P(cx, cy, 175, 15, angle),
            }, color);
        }

        private void FillTriangle(ID2D1DeviceContext dc, System.Numerics.Vector2[] points, Color4 color)
        {
            FillPolygon(dc, points, color);
        }

        private void FillPolygon(ID2D1DeviceContext dc, System.Numerics.Vector2[] points, Color4 color)
        {
            if (points == null || points.Length < 3) return;
            using (var geometry = Device.D2D1Factory.CreatePathGeometry())
            {
                using (var sink = geometry.Open())
                {
                    sink.BeginFigure(points[0], FigureBegin.Filled);
                    for (var i = 1; i < points.Length; i++) sink.AddLine(points[i]);
                    sink.EndFigure(FigureEnd.Closed);
                    sink.Close();
                }
                dc.FillGeometry(geometry, GetBrush(dc, color));
            }
        }

        private static System.Numerics.Vector2 P(float cx, float cy, double r, double t, double theta)
        {
            return new System.Numerics.Vector2(
                (float)(cx + r * Math.Sin(theta) + t * Math.Cos(theta)),
                (float)(cy - r * Math.Cos(theta) + t * Math.Sin(theta)));
        }

        private void Fill(ID2D1DeviceContext dc, float x, float y, float w, float h, Color4 color)
        {
            if (w <= 0 || h <= 0) return;
            dc.FillRectangle(new RectangleF(x, y, w, h), GetBrush(dc, color));
        }

        private void Stroke(ID2D1DeviceContext dc, float x, float y, float w, float h, Color4 color, float width)
        {
            dc.DrawRectangle(new RectangleF(x, y, w, h), GetBrush(dc, color), width);
        }

        private void DrawLine(ID2D1DeviceContext dc, System.Numerics.Vector2 a, System.Numerics.Vector2 b, Color4 color,
            float width)
        {
            dc.DrawLine(a, b, GetBrush(dc, color), width);
        }

        private void DrawCircle(ID2D1DeviceContext dc, float cx, float cy, float r, Color4 color, float width)
        {
            const int seg = 48;
            var brush = GetBrush(dc, color);
            var prev = new System.Numerics.Vector2(cx + r, cy);
            for (var i = 1; i <= seg; i++)
            {
                var a = Math.PI * 2 * i / seg;
                var cur = new System.Numerics.Vector2(cx + (float)(Math.Cos(a) * r), cy + (float)(Math.Sin(a) * r));
                dc.DrawLine(prev, cur, brush, width);
                prev = cur;
            }
        }

        private void DrawTextRight(ID2D1DeviceContext dc, string text, float right, float y, float size, Color4 color)
        {
            DrawMixedText(dc, text, right, y, size, color, HorizontalAlign.Right, VerticalAlign.Top, true);
        }
        // ── 贴图 ────────────────────────────────────────────────────────
        private void Draw(ID2D1DeviceContext dc, string file, float x, float y)
        {
            var bmp = GetBitmap(file);
            if (bmp == null) return;
            var s = bmp.Size;
            dc.DrawBitmap(bmp, new RectangleF(x, y, s.Width, s.Height), 1f, BitmapInterpolationMode.Linear,
                new RectangleF(0, 0, s.Width, s.Height));
        }

        private void DrawFrame(ID2D1DeviceContext dc, string file, float x, float y, float w, float h, int frame)
        {
            if (frame < 0) return;

            // 素材帧纵向排列：源 Y = 帧号 × 帧高，源宽 = 素材宽度
            var bmp = GetBitmap(file);
            if (bmp == null) return;

            var size = bmp.Size;
            if ((frame + 1) * h > size.Height) return;

            dc.DrawBitmap(bmp, new RectangleF(x, y, size.Width, h), 1f, BitmapInterpolationMode.Linear,
                new RectangleF(0, frame * h, size.Width, h));
        }

        private void DrawBitmap(ID2D1DeviceContext dc, string file, float x, float y, float w, float h,
            float srcX, float srcY, float srcW, float srcH)
        {
            var bmp = GetBitmap(file);
            if (bmp == null) return;
            var s = bmp.Size;
            if (srcX + srcW > s.Width) return;
            dc.DrawBitmap(bmp, new RectangleF(x, y, w, h), 1f, BitmapInterpolationMode.Linear,
                new RectangleF(srcX, srcY, srcW, srcH));
        }

        private ID2D1Bitmap GetBitmap(string file)
        {
            if (Bitmaps.TryGetValue(file, out var cached)) return cached;

            ID2D1Bitmap bitmap = null;
            try
            {
                using (var stream = typeof(DmiRenderer).Assembly.GetManifestResourceStream(
                           "Urbalis888.Assets.Icons." + file))
                {
                    if (stream != null)
                    using (var src = new Bitmap(stream))
                    using (var converted = new Bitmap(src.Width, src.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                    {
                        using (var g = System.Drawing.Graphics.FromImage(converted))
                        {
                            g.DrawImage(src, 0, 0, src.Width, src.Height);
                        }

                        var data = converted.LockBits(new Rectangle(0, 0, converted.Width, converted.Height),
                            ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                        try
                        {
                            var props = new BitmapProperties(
                                new Vortice.DCommon.PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied),
                                96, 96);
                            bitmap = Device.D2D1Context.CreateBitmap(
                                new Size(converted.Width, converted.Height), data.Scan0, data.Stride, props);
                        }
                        finally
                        {
                            converted.UnlockBits(data);
                        }
                    }
                }
                if (bitmap == null)
                {
                    PluginLog.Write("DMI 内嵌素材缺失: " + file);
                }
            }
            catch (Exception ex)
            {
                PluginLog.Exception("DMI.GetBitmap(" + file + ")", ex);
            }

            Bitmaps[file] = bitmap;
            return bitmap;
        }

        // ── 文字 ────────────────────────────────────────────────────────
        // ERA ERTMS 015560 v4.0 Table 4 / Table 19 颜色
        private static readonly Color4 White = new Color4(1f, 1f, 1f, 1f);                       // #FFFFFF
        private static readonly Color4 Black = new Color4(0f, 0f, 0f, 1f);                       // #000000
        private static readonly Color4 GreyText = new Color4(195f / 255f, 195f / 255f, 195f / 255f, 1f); // #C3C3C3
        private static readonly Color4 MediumGrey = new Color4(150f / 255f, 150f / 255f, 150f / 255f, 1f);
        private static readonly Color4 DarkGrey = new Color4(85f / 255f, 85f / 255f, 85f / 255f, 1f);
        private static readonly Color4 Shadow = new Color4(8f / 255f, 24f / 255f, 57f / 255f, 1f);
        private static readonly Color4 PaspDark = new Color4(33f / 255f, 49f / 255f, 74f / 255f, 1f);
        private static readonly Color4 PaspLight = new Color4(41f / 255f, 74f / 255f, 107f / 255f, 1f);
        private static readonly Color4 Red = new Color4(191f / 255f, 0f, 2f / 255f, 1f);        // #BF0002
        private static readonly Color4 Orange = new Color4(234f / 255f, 145f / 255f, 0f, 1f);   // #EA9100
        private static readonly Color4 OrangeRed = Orange;
        private static readonly Color4 Yellow = new Color4(223f / 255f, 223f / 255f, 0f, 1f);    // #DFDF00
        private static readonly Color4 Green = new Color4(0f, 234f / 255f, 0f, 1f);              // Table 19 NTC green
        private static readonly Color4 Blue = new Color4(0f, 0f, 1f, 1f);
        // 禁用按钮沿用原版 DMI.png 的中性深灰，不使用蓝色 PASP 色
        private static readonly Color4 DisabledArrowFace = new Color4(35f / 255f, 35f / 255f, 35f / 255f, 1f);
        private static readonly Color4 DisabledArrowLight = new Color4(67f / 255f, 67f / 255f, 67f / 255f, 1f);
        private static readonly Color4 DisabledMenuFace = new Color4(53f / 255f, 53f / 255f, 53f / 255f, 1f);
        private static readonly Color4 DisabledMenuLight = new Color4(78f / 255f, 78f / 255f, 78f / 255f, 1f);
        private static readonly Color4 DisabledMenuDark = new Color4(27f / 255f, 27f / 255f, 27f / 255f, 1f);

        private ID2D1SolidColorBrush GetBrush(ID2D1DeviceContext dc, Color4 color)
        {
            var key = ((ulong)(uint)(color.R * 255) << 24) | ((ulong)(uint)(color.G * 255) << 16) |
                      ((ulong)(uint)(color.B * 255) << 8) | (uint)(color.A * 255);
            if (Brushes.TryGetValue(key, out var brush)) return brush;
            brush = dc.CreateSolidColorBrush(color);
            Brushes[key] = brush;
            return brush;
        }

        private enum HorizontalAlign { Left, Center, Right }

        private enum VerticalAlign { Top, Middle }

        private IDWriteTextFormat GetFormat(float size, bool ascii, bool bold = true, bool boldCjk = false)
        {
            var family = ascii ? Config.DmiNumberFont : Config.DmiFont;
            var weight = (ascii ? bold : boldCjk) ? FontWeight.Bold : FontWeight.Normal;
            var key = family + "|" + weight + "|" + ((int)size).ToString();
            if (Formats.TryGetValue(key, out var f)) return f;
            f = Device.DWriteFactory.CreateTextFormat(family, null, weight,
                Vortice.DirectWrite.FontStyle.Normal, FontStretch.Normal, size, "zh-CN");
            Formats[key] = f;
            return f;
        }

        private static bool IsAscii(char c) => c <= 0x7F;

        private void DrawMixedText(ID2D1DeviceContext dc, string text, float x, float y, float size,
            Color4 color, HorizontalAlign hAlign, VerticalAlign vAlign, bool boldCjk = false)
        {
            if (string.IsNullOrEmpty(text)) return;

            var runs = new List<string>();
            var start = 0;
            var ascii = IsAscii(text[0]);
            for (var i = 1; i < text.Length; i++)
            {
                var current = IsAscii(text[i]);
                if (current == ascii) continue;
                runs.Add(text.Substring(start, i - start));
                start = i;
                ascii = current;
            }
            runs.Add(text.Substring(start));

            var layouts = new List<(IDWriteTextLayout Layout, float Width)>();
            var totalWidth = 0f;
            var maxHeight = 0f;
            try
            {
                foreach (var run in runs)
                {
                    var layout = Device.DWriteFactory.CreateTextLayout(
                        run, GetFormat(size, IsAscii(run[0]), true, boldCjk), 4096, size * 2);
                    var metrics = layout.Metrics;
                    layouts.Add((layout, metrics.WidthIncludingTrailingWhitespace));
                    totalWidth += metrics.WidthIncludingTrailingWhitespace;
                    if (metrics.Height > maxHeight) maxHeight = metrics.Height;
                }

                var startX = hAlign == HorizontalAlign.Left ? x
                    : hAlign == HorizontalAlign.Center ? x - totalWidth / 2f
                    : x - totalWidth;
                var startY = vAlign == VerticalAlign.Top ? y : y - maxHeight / 2f;
                var cursorX = startX;
                foreach (var item in layouts)
                {
                    var runY = startY + (maxHeight - item.Layout.Metrics.Height) / 2f;
                    dc.DrawTextLayout(new System.Numerics.Vector2(cursorX, runY), item.Layout,
                        GetBrush(dc, color));
                    cursorX += item.Width;
                }
            }
            finally
            {
                foreach (var item in layouts) item.Layout.Dispose();
            }
        }

        private void DrawText(ID2D1DeviceContext dc, string text, float x, float y, float size, Color4 color,
            bool boldCjk = true)
        {
            DrawMixedText(dc, text, x, y, size, color, HorizontalAlign.Left, VerticalAlign.Top, boldCjk);
        }

        private void DrawTextCenter(ID2D1DeviceContext dc, string text, float cx, float y, float size, Color4 color,
            bool boldCjk = true)
        {
            DrawMixedText(dc, text, cx, y, size, color, HorizontalAlign.Center, VerticalAlign.Top, boldCjk);
        }

        private void DrawTextCentered(ID2D1DeviceContext dc, string text, float cx, float cy, float size, Color4 color,
            bool boldCjk = true)
        {
            DrawMixedText(dc, text, cx, cy, size, color, HorizontalAlign.Center, VerticalAlign.Middle, boldCjk);
        }

        private void DrawTextLeftCentered(ID2D1DeviceContext dc, string text, float x, float cy, float size,
            Color4 color, bool boldCjk = true)
        {
            DrawMixedText(dc, text, x, cy, size, color, HorizontalAlign.Left, VerticalAlign.Middle, boldCjk);
        }

        private void DrawStationName(ID2D1DeviceContext dc, int index, float x, float y)
        {
            var name = GetStationName(index);
            if (string.IsNullOrEmpty(name)) return;
            DrawText(dc, name, x, y, 20, White);
        }

        private void DrawStationNameCentered(ID2D1DeviceContext dc, int index, float cx, float y)
        {
            var name = GetStationName(index);
            if (string.IsNullOrEmpty(name)) return;
            DrawTextCenter(dc, name, cx, y, 20, White);
        }

        private static string GetStationName(int index)
        {
            var name = Urbalis888Ats.mapPlugin?.GetStationName(index);
            if (!string.IsNullOrEmpty(name)) return name;
            return index <= 0 ? "---" : index + "号站";
        }

        private static string FormatDestination(int index)
        {
            if (index <= 0) return "--";
            var name = Urbalis888Ats.mapPlugin?.GetStationName(index);
            return string.IsNullOrEmpty(name) ? "--" : name;
        }

        private static string FormatTerminal(int index)
        {
            if (index <= 0) return "---";
            var name = Urbalis888Ats.mapPlugin?.GetStationName(index);
            return string.IsNullOrEmpty(name) ? "---" : name;
        }

        /// <summary>
        /// 左下角日期时间文本：ATC 重启过程中固定显示占位符（日期、时间均为 --）；
        /// 其它状态按场景日期与运行时间显示，场景日期未知时仅日期为占位符。
        /// </summary>
        internal static string FormatDateTimeText(bool atcRestarting, DateTime scenarioDate, int timeMs)
        {
            if (atcRestarting) return "--/--/----    --:--:--";
            var scenarioDateText = scenarioDate == DateTime.MinValue
                ? "--/--/----"
                : scenarioDate.ToString("MM/dd/yyyy");
            var t = TimeSpan.FromMilliseconds(timeMs);
            return scenarioDateText + "    " +
                   string.Format("{0:D2}:{1:D2}:{2:D2}", (int)t.TotalHours % 24, t.Minutes, t.Seconds);
        }

        private static string GetMessageText(int id)
        {
            return DefaultMessageTexts.TryGetValue(id, out var text) ? text : string.Empty;
        }

        private static readonly Dictionary<int, string> DefaultMessageTexts = new Dictionary<int, string>
        {
            { 1, "CM/AM 模式可用" },
            { 2, "紧急制动: 车门未锁闭" },
            { 3, "紧急制动: PSD未锁闭" },
            { 4, "紧急制动: 扣车" },
            { 5, "紧急制动: 超速" },
            { 6, "紧急制动: 紧急停车区域触发" },
            { 7, "紧急制动: 重大故障" },
            { 8, "紧急制动: 没有采集到安全停稳信息" },
            { 9, "紧急制动: 越过信号机" },
            { 10, "紧急制动: 倒溜" },
            { 11, "紧急制动: 没有模式被选定" },
            { 12, "ATC 初始化测试进行中" },
            { 13, "ATC 初始化测试成功" },
            { 14, "ATC 初始化测试失败" },
            { 15, "ATC重启，进行维护" },
        };

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            foreach (var b in Bitmaps.Values) b?.Dispose();
            Bitmaps.Clear();
            foreach (var b in Brushes.Values) b.Dispose();
            Brushes.Clear();
            foreach (var f in Formats.Values) f.Dispose();
            Formats.Clear();
        }
    }
}
