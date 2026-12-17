using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Urbalis888.Map
{
    internal static class BerTdtPanel
    {
        private const int Columns = 64, Rows = 32;
        private static readonly Color Black = Color.FromArgb(4, 8, 11);

        public static string Format(string raw)
        {
            if (raw == "H") return "H";
            if (String.IsNullOrEmpty(raw) || raw.Length > 3) return "";
            foreach (char c in raw)
                if (c < '0' || c > '9') return "";
            string digits = raw.TrimStart('0');
            return digits.Length == 0 ? "000" : digits;
        }

        // Keep the original 18 x 30 masks and the right-aligned three-slot layout.
        private static bool[,] Mask(string display)
        {
            var mask = new bool[Rows, Columns];
            string cells = display == "H" ? " H " : display.PadLeft(3);
            for (int slot = 0; slot < 3; slot++)
                for (int y = 0; y < 30; y++)
                    for (int x = 0; x < 18; x++)
                        mask[y+1, 2+slot*21+x] = BerTdtGlyphs.Pixel(cells[slot], x, y);
            return mask;
        }

        // Short and long falloff on unlit cells only. A max filter keeps the
        // space between neighboring digits dark even when both sides are lit.
        private static readonly int[,] Falloff = MakeKernel();
        private static int[,] MakeKernel()
        {
            var kernel = new int[13,13];
            for (int y=-6; y<=6; y++)
                for (int x=-6; x<=6; x++)
                {
                    double r2=x*x+y*y;
                    kernel[y+6,x+6]=(int)Math.Round(84*Math.Exp(-r2/1.55)+53*Math.Exp(-r2/12));
                }
            return kernel;
        }

        public static void Draw(Graphics g, int width, int height, string display, bool overtime)
        {
            // The 512 x 256 model maps its inner 256 x 128 rectangle to the
            // original screen. Older models have no transparent margin.
            var saved = g.Save();
            try
            {
                bool red = overtime || display == "H";
                if (width == 512 && height == 256)
                {
                    g.Clear(Color.Transparent);
                    if (!String.IsNullOrEmpty(display))
                        DrawSpill(g, display, red);
                    g.TranslateTransform(128, 64);
                    width = 256;
                    height = 128;
                }
                using (var background = new SolidBrush(Black))
                    g.FillRectangle(background, 0, 0, width, height);
                if (!String.IsNullOrEmpty(display))
                    DrawDigits(g, width, height, display, red);
            }
            finally { g.Restore(saved); }
        }

        private static void DrawSpill(Graphics g, string display, bool red)
        {
            Color hue = red ? Color.FromArgb(255, 26, 6) : Color.FromArgb(0, 255, 79);
            string slots = display == "H" ? " H " : display.PadLeft(3);
            for (int i=0; i<slots.Length; i++)
            {
                if (slots[i] == ' ') continue;
                using (var path = new GraphicsPath())
                {
                    // First cell is x=2, glyph width is 18, pitch is 4 pixels.
                    int cx = 128 + 4*(11+21*i);
                    path.AddEllipse(cx-106, 4, 212, 248);
                    using (var brush = new PathGradientBrush(path))
                    {
                        brush.CenterColor = Color.FromArgb(177, hue);
                        brush.SurroundColors = new[] {Color.FromArgb(0, hue)};
                        g.FillPath(brush, path);
                    }
                }
            }
        }

        private static void DrawDigits(Graphics g, int width, int height, string display, bool red)
        {
            var mask = Mask(display);
            var glow = new int[Rows, Columns];
            for (int y=0; y<Rows; y++)
                for (int x=0; x<Columns; x++)
                {
                    if (!mask[y,x]) continue;
                    for (int j=Math.Max(0,y-6); j<=Math.Min(Rows-1,y+6); j++)
                        for (int i=Math.Max(0,x-6); i<=Math.Min(Columns-1,x+6); i++)
                            glow[j,i]=Math.Max(glow[j,i],Falloff[j-y+6,i-x+6]);
                }

            var state = g.Save();
            try
            {
                float dx = width / (float)Columns, dy = height / (float)Rows;
                // Continuous luminous strokes survive the cab's sub-cell sampling.
                // Small highlights retain the diode pattern on closer views.
                using (var brush = new SolidBrush(Black))
                {
                    g.SmoothingMode = SmoothingMode.None;
                    for (int y=0; y<Rows; y++)
                        for (int x=0; x<Columns; x++)
                        {
                            int a = glow[y,x];
                            if (a==0) continue;
                            if (mask[y,x])
                                brush.Color = red ? Color.FromArgb(255,61,41) : Color.FromArgb(42,255,103);
                            else
                                brush.Color = red ? Color.FromArgb(4+a,8+a/12,11+a/24)
                                                  : Color.FromArgb(4,8+a,11+a/3);
                            g.FillRectangle(brush, x*dx, y*dy, dx, dy);
                        }
                    if (Math.Min(dx,dy)<3) return;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    brush.Color = red ? Color.FromArgb(255,156,117) : Color.FromArgb(159,255,183);
                    for (int y=0; y<Rows; y++)
                        for (int x=0; x<Columns; x++)
                            if (mask[y,x])
                                g.FillEllipse(brush, (x+.12f)*dx, (y+.12f)*dy, .76f*dx, .76f*dy);
                }
            }
            finally { g.Restore(state); }
        }
    }
}
