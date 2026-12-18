using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace Urbalis888.Display
{
    /// <summary>
    /// 可选的外置 DMI 显示窗口。画面由 ScreenHost 主渲染流程回读，
    /// 鼠标点击与悬停直接转换为 DMI 纹理坐标，与驾驶台内 DMI 共用同一套按钮逻辑。
    /// </summary>
    public sealed class ExternalDmiWindow : IDisposable
    {
        private readonly ExternalForm form;
        private readonly DmiCanvas canvas;
        private readonly Bitmap bitmap;
        private readonly ContextMenuStrip contextMenu;
        private readonly ToolStripMenuItem hideTitleItem;
        private bool disposed;
        private bool titleHidden;

        public ExternalDmiWindow(int width, int height, bool topMost)
        {
            bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            canvas = new DmiCanvas(bitmap)
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Black,
                TabStop = false,
            };
            form = new ExternalForm
            {
                Text = "Urbalis 888 DMI",
                ClientSize = new Size(width, height),
                StartPosition = FormStartPosition.Manual,
                BackColor = Color.Black,
                TopMost = topMost,
                MinimizeBox = false,
            };
            form.Controls.Add(canvas);
            contextMenu = new ContextMenuStrip();
            hideTitleItem = new ToolStripMenuItem("隐藏标题");
            hideTitleItem.Click += OnToggleTitle;
            contextMenu.Items.Add(hideTitleItem);
            contextMenu.Items.Add(new ToolStripSeparator());
            var closeItem = new ToolStripMenuItem("关闭");
            closeItem.Click += (sender, args) => form.Close();
            contextMenu.Items.Add(closeItem);
            canvas.MouseDown += OnMouseDown;
            canvas.MouseMove += OnMouseMove;
            canvas.MouseUp += OnMouseUp;
            canvas.MouseLeave += OnMouseLeave;
            form.Show();
            try
            {
                var area = Screen.PrimaryScreen.WorkingArea;
                form.Location = new Point(
                    area.Left + Math.Max(0, (area.Width - form.Width) / 2),
                    area.Top + Math.Max(0, (area.Height - form.Height) / 2));
            }
            catch
            {
                // 多屏/远程桌面下取不到工作区时保留系统位置
            }
        }

        public Bitmap Bitmap => bitmap;

        public bool IsAvailable => !disposed && form != null && !form.IsDisposed && form.Visible;

        public void RefreshWindow()
        {
            if (disposed || form == null || form.IsDisposed || !form.Visible) return;
            canvas.Invalidate();
        }

        private void OnToggleTitle(object sender, EventArgs e)
        {
            if (disposed || form == null || form.IsDisposed) return;
            var center = new Point(form.Left + form.Width / 2, form.Top + form.Height / 2);
            var clientSize = form.ClientSize;
            titleHidden = !titleHidden;
            form.SuspendLayout();
            form.FormBorderStyle = titleHidden ? FormBorderStyle.None : FormBorderStyle.Sizable;
            form.ClientSize = clientSize;
            form.ResumeLayout(false);
            form.Location = new Point(center.X - form.Width / 2, center.Y - form.Height / 2);
            hideTitleItem.Checked = titleHidden;
        }

        private void OnMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (!TryMap(e.Location, out var x, out var y)) return;
            Urbalis888Ats.RecordHover(x, y);
            Urbalis888Ats.QueueScreenPress(x, y);
        }

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (TryMap(e.Location, out var x, out var y))
            {
                Urbalis888Ats.RecordHover(x, y);
            }
            else
            {
                Urbalis888Ats.RecordHoverMiss();
            }
        }

        private void OnMouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                contextMenu.Show(canvas, e.Location);
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            Urbalis888Ats.ClearPressed();
            if (!TryMap(e.Location, out var x, out var y)) return;
            Urbalis888Ats.QueueScreenClick(x, y);
        }

        private void OnMouseLeave(object sender, EventArgs e)
        {
            Urbalis888Ats.RecordHoverMiss();
        }

        private bool TryMap(Point point, out int x, out int y)
        {
            x = y = 0;
            if (disposed || bitmap == null) return false;
            var client = canvas.ClientSize;
            if (client.Width <= 0 || client.Height <= 0) return false;
            var scale = Math.Min(client.Width / (double)bitmap.Width,
                client.Height / (double)bitmap.Height);
            if (scale <= 0) return false;
            var drawWidth = bitmap.Width * scale;
            var drawHeight = bitmap.Height * scale;
            var offsetX = (client.Width - drawWidth) / 2.0;
            var offsetY = (client.Height - drawHeight) / 2.0;
            x = (int)Math.Floor((point.X - offsetX) / scale);
            y = (int)Math.Floor((point.Y - offsetY) / scale);
            return x >= 0 && y >= 0 && x < bitmap.Width && y < bitmap.Height;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            try
            {
                canvas.MouseDown -= OnMouseDown;
                canvas.MouseMove -= OnMouseMove;
                canvas.MouseUp -= OnMouseUp;
                canvas.MouseLeave -= OnMouseLeave;
                form.Close();
                form.Dispose();
            }
            catch
            {
                // BVE 退出时窗口可能已经销毁，忽略
            }
            contextMenu.Dispose();
            bitmap.Dispose();
        }

        private sealed class ExternalForm : Form
        {
            // 不抢占 BVE 主窗口焦点；用户点击窗口后仍可正常交互。
            protected override bool ShowWithoutActivation => true;
        }

        private sealed class DmiCanvas : Control
        {
            private readonly Bitmap image;

            public DmiCanvas(Bitmap source)
            {
                image = source;
                DoubleBuffered = true;
                ResizeRedraw = true;
                SetStyle(ControlStyles.AllPaintingInWmPaint
                         | ControlStyles.UserPaint
                         | ControlStyles.OptimizedDoubleBuffer, true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.Clear(Color.Black);
                if (image == null) return;
                var client = ClientSize;
                if (client.Width <= 0 || client.Height <= 0) return;
                var scale = Math.Min(client.Width / (double)image.Width,
                    client.Height / (double)image.Height);
                var drawWidth = (int)Math.Round(image.Width * scale);
                var drawHeight = (int)Math.Round(image.Height * scale);
                var left = (client.Width - drawWidth) / 2;
                var top = (client.Height - drawHeight) / 2;
                e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                e.Graphics.DrawImage(image, new Rectangle(left, top, drawWidth, drawHeight));
            }
        }
    }
}
