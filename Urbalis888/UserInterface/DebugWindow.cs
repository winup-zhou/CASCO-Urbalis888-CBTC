using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Text;
using System.Windows.Forms;

using BveTypes.ClassWrappers;
using Urbalis888.Map;

namespace Urbalis888
{
    /// <summary>
    /// 贴近 ATS 中央/现地工作站的调试窗口：
    /// 站场显示（线路、区段、信号机、站台、列车）、速度曲线、ZC/前车/站台信息与报警区。
    /// 不显示道岔表示。
    /// </summary>
    public partial class DebugWindow : Form
    {
        private static readonly Color ColBackground = Color.FromArgb(0, 12, 25);
        private static readonly Color ColPanel = Color.FromArgb(6, 22, 38);
        private static readonly Color ColPanelLine = Color.FromArgb(72, 104, 128);
        private static readonly Color ColText = Color.FromArgb(232, 238, 244);
        private static readonly Color ColDim = Color.FromArgb(155, 170, 185);
        private static readonly Color ColWhite = Color.FromArgb(255, 255, 255);
        // ATS 附件 B.3 推荐颜色
        private static readonly Color ColRed = Color.FromArgb(255, 0, 0);
        private static readonly Color ColYellow = Color.FromArgb(255, 255, 0);
        private static readonly Color ColGreen = Color.FromArgb(51, 255, 0);
        private static readonly Color ColBlue = Color.FromArgb(33, 150, 243);
        private static readonly Color ColPink = Color.FromArgb(224, 64, 251);
        private static readonly Color ColOrange = Color.FromArgb(240, 150, 30);
        private static readonly Color ColSignalOff = Color.FromArgb(117, 117, 117);
        private static readonly Color ColTrainBody = Color.FromArgb(84, 112, 135);

        private readonly Font fontTitle = new Font("Microsoft YaHei UI", 16f, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font fontPanel = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font fontText = new Font("Microsoft YaHei UI", 12f, GraphicsUnit.Pixel);
        private readonly Font fontSmall = new Font("Consolas", 11f, GraphicsUnit.Pixel);
        private readonly Font fontTrain = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel);

        private sealed class SignalInfo
        {
            public double Location;
            public int Index;
        }

        private sealed class OtherTrainInfo
        {
            public string Name;
            public double Location;
            public double Speed;
        }

        public DebugWindow()
        {
            InitializeComponent();
            Control.CheckForIllegalCrossThreadCalls = false;
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            fontTitle.Dispose();
            fontPanel.Dispose();
            fontText.Dispose();
            fontSmall.Dispose();
            fontTrain.Dispose();
            base.OnFormClosed(e);
        }

        private void timer1_Tick(object sender, EventArgs e)
        {
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(ColBackground);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            const float margin = 8f;
            const float titleH = 28f;
            const float menuH = 22f;
            const float bottomH = 104f;
            const float rightW = 350f;

            var w = (float)ClientSize.Width;
            var h = (float)ClientSize.Height;

            DrawTitleBar(g, w, titleH);
            DrawMenuBar(g, w, titleH, menuH);

            if (Urbalis888Ats.Scenario == null)
            {
                using (var b = new SolidBrush(ColText))
                    g.DrawString("等待 BVE 场景加载...", fontTitle, b, margin, titleH + menuH + 20);
                return;
            }

            try
            {
                var contentTop = titleH + menuH + margin;
                var contentBottom = h - bottomH - margin;
                var rightX = w - rightW - margin;
                var leftW = Math.Max(320f, rightX - margin * 2f);
                var leftX = margin;

                DrawCombinedView(g, new RectangleF(leftX, contentTop, leftW, contentBottom - contentTop));
                DrawSidebar(g, rightX, contentTop, rightW, contentBottom - contentTop);
                DrawAlarmView(g, new RectangleF(leftX, h - bottomH - margin, w - margin * 2f, bottomH));
            }
            catch (Exception ex)
            {
                using (var b = new SolidBrush(ColRed))
                    g.DrawString("调试画面异常: " + ex.Message, fontText, b, margin, h - 30);
            }
        }

        private void DrawTitleBar(Graphics g, float w, float h)
        {
            using (var b = new SolidBrush(Color.FromArgb(7, 35, 62)))
                g.FillRectangle(b, 0, 0, w, h);
            using (var p = new Pen(Color.FromArgb(70, 120, 160)))
                g.DrawLine(p, 0, h - 1, w, h - 1);
            using (var b = new SolidBrush(ColWhite))
            {
                g.DrawString("Urbalis 888 ATS 监控工作站", fontTitle, b, 10, 4);
                g.DrawString("中央/现地工作站 · 调试视图", fontText, b, 260, 7);
                    var time = (Urbalis888Ats.scenarioDate == DateTime.MinValue
                                   ? "----/--/--"
                                   : Urbalis888Ats.scenarioDate.ToString("yyyy/MM/dd"))
                               + " " + TimeSpan.FromMilliseconds(Urbalis888Ats.time).ToString(@"hh\:mm\:ss");
                var sz = g.MeasureString(time, fontText);
                g.DrawString(time, fontText, b, w - sz.Width - 10, 7);
            }
        }

        private void DrawMenuBar(Graphics g, float w, float top, float h)
        {
            using (var b = new SolidBrush(Color.FromArgb(24, 34, 45)))
                g.FillRectangle(b, 0, top, w, h);
            using (var b = new SolidBrush(ColDim))
                g.DrawString("视图   显示   报警   帮助", fontText, b, 12, top + 3);

            var level = UrbalisState.Level;
            var driving = UrbalisState.Driving;
            var mode = driving + " / " + level;
            using (var b = new SolidBrush(ColText))
            {
                var sz = g.MeasureString(mode, fontText);
                g.DrawString(mode, fontText, b, w - sz.Width - 12, top + 3);

                // ATS B.2.1 控制模式：当前调试环境为中央控制（中控，稳定绿色圆点）
                var controlText = "中控";
                var controlSize = g.MeasureString(controlText, fontText);
                var controlX = w - sz.Width - 12 - controlSize.Width - 26;
                g.DrawString(controlText, fontText, b, controlX + 14, top + 3);
                using (var dot = new SolidBrush(ColGreen))
                    g.FillEllipse(dot, controlX, top + 6, 9, 9);
            }
        }

        private void DrawPanel(Graphics g, RectangleF rect, string title)
        {
            using (var b = new SolidBrush(ColPanel))
                g.FillRectangle(b, rect);
            using (var p = new Pen(ColPanelLine))
                g.DrawRectangle(p, rect.X, rect.Y, rect.Width, rect.Height);
            using (var b = new SolidBrush(ColWhite))
                g.DrawString(title, fontPanel, b, rect.X + 8, rect.Y + 5);
            using (var p = new Pen(Color.FromArgb(40, 76, 100)))
                g.DrawLine(p, rect.X + 6, rect.Y + 25, rect.Right - 6, rect.Y + 25);
        }

        private void DrawCombinedView(Graphics g, RectangleF rect)
        {
            DrawPanel(g, rect, "速度曲线 / 站场线路信息（ATS）");

            var loc = Urbalis888Ats.location;
            if (loc < -10000 || loc > 1e7) loc = 0;

            const double pastSpan = 400.0;
            const double futureSpan = 1000.0;
            var totalSpan = pastSpan + futureSpan;
            var plotLeft = rect.X + 54f;
            var plotW = Math.Max(160f, rect.Width - 72f);
            var currentSpeed = Math.Abs(Urbalis888Ats.nowSpeed);

            float X(double location) =>
                plotLeft + (float)((location - (loc - pastSpan)) / totalSpan * plotW);

            using (var b = new SolidBrush(ColText))
            {
                var info = "实际 " + currentSpeed.ToString("F0") + " km/h   推荐 "
                           + (UrbalisState.RecommendSpeedKmh >= 0 ? UrbalisState.RecommendSpeedKmh.ToString("F0") : "--")
                           + "   EB干预 "
                           + (UrbalisState.EbPatternSpeedKmh >= 0 ? UrbalisState.EbPatternSpeedKmh.ToString("F0") : "--");
                var sz = g.MeasureString(info, fontText);
                g.DrawString(info, fontText, b, rect.Right - sz.Width - 10, rect.Y + 6);
            }

            // ── 上方：LKJ 风格速度曲线（高度压缩） ──
            var graphTop = rect.Y + 32f;
            var graphHeight = Math.Min(190f, Math.Max(120f, rect.Height * 0.28f));
            var graph = new RectangleF(plotLeft, graphTop, plotW, graphHeight);
            var yMax = Math.Max(140.0, Math.Ceiling((Math.Max(Config.MaxSpeed, currentSpeed) + 20) / 20.0) * 20.0);
            var ebLimits = BuildEbLimits();
            var recLimits = BuildRecommendLimits();
            var signalMode = Urbalis888Ats.signalMode;
            var cbtcSignalMode = Urbalis888Ats.mapPlugin?.CbtcSignalMode == true;
            float Y(double speed) => graph.Bottom - (float)(Math.Max(0, Math.Min(yMax, speed)) / yMax * graph.Height);

            using (var bg = new SolidBrush(Color.FromArgb(2, 16, 30)))
                g.FillRectangle(bg, graph);
            using (var grid = new Pen(Color.FromArgb(32, 64, 84), 1f))
            using (var labels = new SolidBrush(ColDim))
            {
                for (var s = 0.0; s <= yMax + 0.1; s += 20)
                {
                    var y = graph.Bottom - (float)(s / yMax * graph.Height);
                    g.DrawLine(grid, graph.Left, y, graph.Right, y);
                    g.DrawString(s.ToString("F0"), fontSmall, labels, graph.Left - 35, y - 7);
                }
                for (var d = -pastSpan; d <= futureSpan + 0.1; d += 200)
                {
                    var x = X(loc + d);
                    g.DrawLine(grid, x, graph.Top, x, graph.Bottom);
                    g.DrawString((loc + d).ToString("F0"), fontSmall, labels, x - 16, graph.Bottom + 2);
                }
            }
            using (var axis = new Pen(ColDim, 1f))
            {
                g.DrawLine(axis, graph.Left, graph.Bottom, graph.Right, graph.Bottom);
                g.DrawLine(axis, graph.Left, graph.Top, graph.Left, graph.Bottom);
            }
            using (var b = new SolidBrush(ColDim))
                g.DrawString("km/h", fontSmall, b, graph.Left - 42, graph.Top - 14);

            var oldClip = g.Clip;
            g.SetClip(graph);
            try
            {
                using (var p = new Pen(Color.FromArgb(120, ColWhite), 1f) { DashStyle = DashStyle.Dot })
                    g.DrawLine(p, X(loc), graph.Top, X(loc), graph.Bottom);

                using (var pen = new Pen(ColRed, 2.2f))
                {
                    PointF? prev = null;
                    for (var i = 0; i <= 200; i++)
                    {
                        var d = futureSpan * i / 200.0;
                        double v;
                        if (UrbalisState.RMRMode)
                            v = Config.RMRSpeed;
                        else if (signalMode == OperationLevel.IXL)
                            v = Config.RMSpeed;
                        else
                            v = Math.Min(Config.MaxSpeed, CurveValue(loc + d, Config.EbPatternDeceleration,
                                Config.RecommendSpeedOffset, ebLimits));
                        var p = new PointF(X(loc + d), Y(v));
                        if (prev.HasValue) g.DrawLine(pen, prev.Value, p);
                        prev = p;
                    }
                }

                if (!UrbalisState.RMRMode && Urbalis888Ats.driveMode == DrivingMode.CM
                    && signalMode > OperationLevel.IXL && Urbalis888Ats.localised)
                {
                    using (var pen = new Pen(ColYellow, 2f))
                    {
                        PointF? prev = null;
                        for (var i = 0; i <= 200; i++)
                        {
                            var d = futureSpan * i / 200.0;
                            var x = loc + d;
                            var eb = Math.Min(Config.MaxSpeed, CurveValue(x, Config.EbPatternDeceleration,
                                Config.RecommendSpeedOffset, ebLimits));
                            var rec = CurveValue(x, Config.RecommendDeceleration, 0, recLimits);
                            rec = Math.Min(rec, eb + Config.RecommendSpeedOffset);
                            var p = new PointF(X(x), Y(rec));
                            if (prev.HasValue) g.DrawLine(pen, prev.Value, p);
                            prev = p;
                        }
                    }
                }

                using (var pen = new Pen(ColWhite, 2.2f))
                {
                    PointF? prev = null;
                    foreach (var sample in Urbalis888Ats.debugSpeedHistory)
                    {
                        if (sample.Key < loc - pastSpan || sample.Key > loc + 0.5) continue;
                        var p = new PointF(X(sample.Key), Y(sample.Value));
                        if (prev.HasValue) g.DrawLine(pen, prev.Value, p);
                        prev = p;
                    }
                    var current = new PointF(X(loc), Y(currentSpeed));
                    if (prev.HasValue) g.DrawLine(pen, prev.Value, current);
                    using (var b = new SolidBrush(ColWhite))
                        g.FillEllipse(b, current.X - 4, current.Y - 4, 8, 8);
                }

                var ma0 = Urbalis888Ats.movementEndpoint?.Location ?? Config.LessInf;
                if (ma0 > loc - pastSpan && ma0 <= loc + futureSpan)
                {
                    var x = X(ma0);
                    using (var p = new Pen(ColOrange, 1.5f) { DashStyle = DashStyle.Dash })
                        g.DrawLine(p, x, graph.Top, x, graph.Bottom);
                }
            }
            finally
            {
                g.Clip = oldClip;
            }

            // ── 下方：ATS 风格站场线路信息 ──
            var trackTop = graph.Bottom + 26f;
            var trackBottom = rect.Bottom - 24f;
            var trackY = trackTop + Math.Max(36f, (trackBottom - trackTop) * 0.38f);

            using (var p = new Pen(Color.FromArgb(52, 138, 222), 4f))
                g.DrawLine(p, plotLeft, trackY, plotLeft + plotW, trackY);

            var sections = Urbalis888Ats.Scenario?.SectionManager?.Sections;
            var signalList = new List<SignalInfo>();
            if (sections != null)
            {
                for (var i = 0; i < sections.Count; i++)
                {
                    if (!(sections[i] is Section sec)) continue;
                    if (sec.Location < loc - pastSpan || sec.Location > loc + futureSpan) continue;
                    var s0 = sec.Location;
                    var s1 = i + 1 < sections.Count ? sections[i + 1].Location : loc + futureSpan;
                    if (s1 < loc - pastSpan || s0 > loc + futureSpan) continue;
                    var x0 = Math.Max(plotLeft, X(s0));
                    var x1 = Math.Min(plotLeft + plotW, X(s1));
                    if (x1 > x0)
                    {
                        var occupied = false;
                        try { occupied = sec.SectionIndexesTrainOn != null && sec.SectionIndexesTrainOn.Count > 0; }
                        catch { }
                        var color = occupied
                            ? (cbtcSignalMode ? ColRed : ColPink)
                            : ColBlue;
                        using (var b = new SolidBrush(color))
                            g.FillRectangle(b, x0, trackY - 4, x1 - x0 - 1, 8);
                    }
                    using (var p = new Pen(Color.FromArgb(210, 220, 230), 1f))
                        g.DrawLine(p, X(sec.Location), trackY - 11, X(sec.Location), trackY + 11);
                    using (var b = new SolidBrush(ColDim))
                    {
                        var label = "S" + i;
                        var sz = g.MeasureString(label, fontSmall);
                        var lx = X(sec.Location) - sz.Width / 2;
                        if (lx > plotLeft && lx + sz.Width < plotLeft + plotW)
                            g.DrawString(label, fontSmall, b, lx, trackY + 30);
                    }
                    if (sec.SignalIndexes == null || sec.SignalIndexes.Length == 0) continue;
                    var sigIndex = GetSignalAspect(sec, IsCbtcSignalDisplay(sec.Location));
                    if (sigIndex != int.MaxValue)
                        signalList.Add(new SignalInfo { Location = sec.Location, Index = sigIndex });
                }
            }

            signalList.Sort((a, b) => a.Location.CompareTo(b.Location));
            var lastSignalX = float.NaN;
            foreach (var sig in signalList)
            {
                var x = X(sig.Location);
                if (!float.IsNaN(lastSignalX) && x - lastSignalX < 14f) continue;
                lastSignalX = x;
                DrawSignalGlyph(g, x, trackY - 26, 14, sig.Index, IsCbtcSignalDisplay(sig.Location));
            }

            var stations = Urbalis888Ats.Scenario?.Map?.Stations;
            var nextStop = StationManager.NextStation.StopPosition;
            if (stations != null)
            {
                float lastLabelRight = plotLeft - 10;
                for (var i = 0; i < stations.Count; i++)
                {
                    if (!(stations[i] is Station station)) continue;
                    if (station.Location < loc - pastSpan || station.Location > loc + futureSpan) continue;
                    var x = X(station.Location);
                    var isNext = Math.Abs(station.Location - nextStop) < 1.0;
                    using (var p = new Pen(ColText, 1.6f))
                        g.DrawLine(p, x, trackY - 17, x, trackY + 17);
                    // 站台：灰色/黄色（有车停稳），顶部绿色/红色状态线
                    var stoppedHere = isNext && (StationManager.Stopped || StationManager.Arrived);
                    using (var b = new SolidBrush(stoppedHere ? ColYellow : Color.FromArgb(95, 100, 105)))
                        g.FillRectangle(b, x - 26, trackY + 4, 52, 9);
                    var topColor = isNext && UrbalisState.DoorRelease == DoorReleaseState.Released ? ColRed : ColGreen;
                    using (var p = new Pen(topColor, 3f))
                        g.DrawLine(p, x - 26, trackY + 3, x + 26, trackY + 3);
                    if (Urbalis888Ats.mapPlugin?.TrainHold == true && isNext)
                    {
                        using (var b = new SolidBrush(ColYellow))
                            g.DrawString("H", fontTrain, b, x + 30, trackY + 1);
                    }
                    if (StationManager.NextStation.Pass && isNext)
                    {
                        using (var b = new SolidBrush(ColGreen))
                            g.DrawString("S", fontTrain, b, x + 41, trackY + 1);
                    }
                    var name = string.IsNullOrEmpty(station.Name) ? "站" : station.Name;
                    using (var b = new SolidBrush(isNext ? ColYellow : ColText))
                    {
                        var sz = g.MeasureString(name, fontSmall);
                        var left = x - sz.Width / 2f;
                        if (left < lastLabelRight + 4f) continue;
                        g.DrawString(name, fontSmall, b, left, trackY + 17);
                        lastLabelRight = left + sz.Width;
                    }
                }
            }

            foreach (var train in GetOtherTrains())
            {
                if (train.Location < loc - pastSpan || train.Location > loc + futureSpan) continue;
                var x = X(train.Location);
                using (var b = new SolidBrush(Color.FromArgb(150, 165, 180)))
                    g.FillRectangle(b, x - 14, trackY - 6, 28, 12);
                using (var b = new SolidBrush(ColDim))
                    g.DrawString(train.Name, fontSmall, b, x - 14, trackY + 17);
            }

            // 本列车：ATS 车次窗（车体 + 激活端窄条 + 方向箭头 + 状态字母）
            var selfX = X(loc);
            var selfColor = DrivingColor(UrbalisState.Driving);
            using (var b = new SolidBrush(ColTrainBody))
            using (var p = new Pen(ColWhite, 1f))
            {
                g.FillRectangle(b, selfX - 28, trackY - 10, 56, 20);
                g.DrawRectangle(p, selfX - 28, trackY - 10, 56, 20);
            }
            var reverser = -99;
            try { reverser = (int)(Urbalis888Ats.AtsPlugin?.Handles?.ReverserPosition ?? 0); } catch { }
            var moving = Math.Abs(Urbalis888Ats.nowSpeed) > 0.1;
            using (var b = new SolidBrush(selfColor))
            {
                if (reverser > 0)
                {
                    g.FillRectangle(b, selfX + 28, trackY - 10, 3, 20);
                    if (moving) g.FillPolygon(b, new[]
                    {
                        new PointF(selfX + 31, trackY - 7),
                        new PointF(selfX + 39, trackY),
                        new PointF(selfX + 31, trackY + 7),
                    });
                }
                else if (reverser < 0)
                {
                    g.FillRectangle(b, selfX - 31, trackY - 10, 3, 20);
                    if (moving) g.FillPolygon(b, new[]
                    {
                        new PointF(selfX - 31, trackY - 7),
                        new PointF(selfX - 39, trackY),
                        new PointF(selfX - 31, trackY + 7),
                    });
                }
                else
                {
                    // 停车且方向不确定时，两端显示激活端，不显示方向箭头
                    g.FillRectangle(b, selfX + 28, trackY - 10, 3, 20);
                    g.FillRectangle(b, selfX - 31, trackY - 10, 3, 20);
                }
            }
            using (var p = new Pen(ColText, 1.2f))
                g.DrawLine(p, selfX, trackY - 17, selfX, trackY + 17);

            var letters = "";
            if (Urbalis888Ats.mapPlugin?.TrainHold == true) letters += "H";
            if (StationManager.NextStation.Pass || Urbalis888Ats.mapPlugin?.NextStaPass == true) letters += "S";
            if (!Urbalis888Ats.doorOpen) letters += "D";
            if (Urbalis888Ats.ebState != EbState.None) letters += "A";
            var charX = selfX - (letters.Length * 8f) / 2f;
            foreach (var ch in letters)
            {
                var c = ch == 'H' ? ColYellow : ch == 'S' ? ColGreen : ch == 'D' ? ColYellow : ColRed;
                using (var b = new SolidBrush(c))
                    g.DrawString(ch.ToString(), fontTrain, b, charX, trackY - 32);
                charX += 8f;
            }

            var ma = Urbalis888Ats.movementEndpoint?.Location ?? Config.LessInf;
            if (ma > loc - pastSpan && ma <= loc + futureSpan)
            {
                var x = X(ma);
                using (var p = new Pen(ColOrange, 1.5f) { DashStyle = DashStyle.Dash })
                    g.DrawLine(p, x, trackY - 38, x, trackY + 34);
                using (var b = new SolidBrush(ColOrange))
                    g.DrawString("MA", fontSmall, b, x + 3, trackY - 49);
            }

            // 站台/速度图例
            using (var b = new SolidBrush(ColDim))
            {
                g.DrawString("白:本车速度  黄:推荐速度  红:EB干预  橙:MA终点 | 信号:圆=非CBTC 方+X=CBTC 红/黄/绿/灰 | 区段:蓝空闲 粉=非CBTC占用 红=CBTC占用",
                    fontSmall, b, plotLeft, rect.Bottom - 16);
            }
        }

        private static int GetOriginalSignalIndex(Section target)
        {
            var signalIndexes = target.SignalIndexes;
            if (signalIndexes == null || signalIndexes.Length == 0) return int.MaxValue;
            var difference = signalIndexes.Length - 1;
            var trainOn = target.SectionIndexesTrainOn;
            if (trainOn != null)
            {
                for (var i = 0; ; i++)
                {
                    if (i >= trainOn.Count)
                    {
                        difference = signalIndexes.Length - 1;
                        break;
                    }
                    if (trainOn[i] >= target.SectionCount)
                    {
                        difference = Math.Min(trainOn[i] - target.SectionCount, signalIndexes.Length - 1);
                        break;
                    }
                }
            }
            if (difference < 0) difference = 0;
            if (difference >= signalIndexes.Length) difference = signalIndexes.Length - 1;
            return signalIndexes[difference];
        }

        /// <summary>
        /// ATS 显示取值：非 CBTC 使用点灯后的实际显示（含灭灯/禁止），
        /// CBTC 模式使用不受点灯方案影响的逻辑信号，并以方灯+X 表示。
        /// </summary>
        private static int GetSignalAspect(Section section, bool cbtc)
        {
            if (section == null) return int.MaxValue;
            if (cbtc) return GetOriginalSignalIndex(section);
            try
            {
                return section.CurrentSignalIndex;
            }
            catch
            {
                return GetOriginalSignalIndex(section);
            }
        }

        private static bool IsCbtcSignalDisplay(double location)
        {
            var mp = Urbalis888Ats.mapPlugin;
            return mp != null && mp.CbtcSignalMode && mp.IsInCBTCTerritory(location);
        }

        private void DrawTrackView(Graphics g, RectangleF rect)
        {
            DrawPanel(g, rect, "站场显示视图");

            var loc = Urbalis888Ats.location;
            if (loc < -10000 || loc > 1e7) loc = 0;

            var viewStart = loc - 220;
            var viewEnd = loc + 1200;
            var span = viewEnd - viewStart;
            var trackY = rect.Y + rect.Height * 0.56f;
            var plotLeft = rect.X + 18;
            var plotW = rect.Width - 36;

            float ToX(double location)
            {
                return plotLeft + (float)((location - viewStart) / span * plotW);
            }

            // 线路/区段
            var sections = Urbalis888Ats.Scenario?.SectionManager?.Sections;
            if (sections != null)
            {
                for (var i = 0; i < sections.Count; i++)
                {
                    if (!(sections[i] is Section sec)) continue;
                    var s0 = sec.Location;
                    var s1 = i + 1 < sections.Count ? sections[i + 1].Location : viewEnd;
                    if (s1 < viewStart || s0 > viewEnd) continue;
                    var x0 = Math.Max(plotLeft, ToX(s0));
                    var x1 = Math.Min(plotLeft + plotW, ToX(s1));
                    if (x1 <= x0) continue;

                    var occupied = false;
                    try
                    {
                        occupied = sec.SectionIndexesTrainOn != null && sec.SectionIndexesTrainOn.Count > 0;
                    }
                    catch { }
                    var col = occupied
                        ? (Urbalis888Ats.mapPlugin?.CbtcSignalMode == true ? ColRed : ColPink)
                        : ColBlue;
                    using (var b = new SolidBrush(Color.FromArgb(150, col)))
                        g.FillRectangle(b, x0, trackY + 17, x1 - x0 - 1, 8);
                    using (var p = new Pen(Color.FromArgb(90, 140, 170), 1f))
                        g.DrawLine(p, x0, trackY + 13, x0, trackY + 29);
                }
            }

            // 轨道
            using (var p = new Pen(Color.FromArgb(180, 190, 200), 2f))
            {
                g.DrawLine(p, plotLeft, trackY - 3, plotLeft + plotW, trackY - 3);
                g.DrawLine(p, plotLeft, trackY + 3, plotLeft + plotW, trackY + 3);
            }

            // 距离标尺
            using (var p = new Pen(Color.FromArgb(40, 74, 96), 1f))
            using (var b = new SolidBrush(ColDim))
            {
                var first = Math.Ceiling(viewStart / 100.0) * 100.0;
                for (var d = first; d <= viewEnd; d += 100)
                {
                    var x = ToX(d);
                    g.DrawLine(p, x, trackY + 32, x, trackY + 39);
                    if (((int)Math.Round(d) % 200) == 0)
                    {
                        var text = d.ToString("F0") + "m";
                        var sz = g.MeasureString(text, fontSmall);
                        g.DrawString(text, fontSmall, b, x - sz.Width / 2, trackY + 41);
                    }
                }
            }

            // 站台与站名
            var stations = Urbalis888Ats.Scenario?.Map?.Stations;
            var nextStop = StationManager.NextStation.StopPosition;
            if (stations != null)
            {
                for (var i = 0; i < stations.Count; i++)
                {
                    if (!(stations[i] is Station station)) continue;
                    if (station.Location < viewStart || station.Location > viewEnd) continue;
                    var x = ToX(station.Location);
                    var isNext = Math.Abs(station.Location - nextStop) < 1.0;
                    var platformColor = isNext
                        ? (StationManager.Arrived ? ColYellow : ColGreen)
                        : ColDim;
                    using (var b = new SolidBrush(Color.FromArgb(190, platformColor)))
                        g.FillRectangle(b, x - 28, trackY - 19, 56, 8);
                    using (var b = new SolidBrush(isNext ? ColYellow : ColText))
                    {
                        var name = string.IsNullOrEmpty(station.Name) ? "站点" : station.Name;
                        var sz = g.MeasureString(name, fontText);
                        g.DrawString(name, fontText, b, x - sz.Width / 2, trackY - 38);
                        if (isNext)
                        {
                            var state = StationManager.Arrived ? "停车/开门"
                                : StationManager.Stopped ? "停稳" : "下一站";
                            g.DrawString(state, fontSmall, b, x - sz.Width / 2, trackY - 53);
                        }
                    }
                    using (var p = new Pen(ColDim, 1f))
                        g.DrawLine(p, x, trackY - 11, x, trackY + 10);
                }
            }

            // 信号机
            var signalList = new List<SignalInfo>();
            if (sections != null)
            {
                for (var i = 0; i < sections.Count; i++)
                {
                    if (!(sections[i] is Section sec)) continue;
                    if (sec.SignalIndexes == null || sec.SignalIndexes.Length == 0) continue;
                    if (sec.Location < viewStart || sec.Location > viewEnd) continue;
                    var idx = GetSignalAspect(sec, IsCbtcSignalDisplay(sec.Location));
                    if (idx == int.MaxValue) continue;
                    signalList.Add(new SignalInfo { Location = sec.Location, Index = idx });
                }
            }
            signalList.Sort((a, b) => a.Location.CompareTo(b.Location));
            var lastSignalX = float.NaN;
            foreach (var sig in signalList.Take(60))
            {
                var x = ToX(sig.Location);
                if (!float.IsNaN(lastSignalX) && x - lastSignalX < 12f) continue;
                lastSignalX = x;
                DrawSignalGlyph(g, x, trackY - 54, 11, sig.Index, IsCbtcSignalDisplay(sig.Location));
                using (var p = new Pen(Color.FromArgb(100, ColDim), 1f))
                    g.DrawLine(p, x, trackY - 49, x, trackY - 7);
                using (var b = new SolidBrush(ColDim))
                    g.DrawString(SignalText(sig.Index), fontSmall, b, x - 12, trackY - 76);
            }

            // 移动授权终点
            var ma = Urbalis888Ats.movementEndpoint?.Location ?? Config.LessInf;
            if (ma > -Config.LessInf && ma < Config.LessInf && ma >= viewStart && ma <= viewEnd)
            {
                var x = ToX(ma);
                using (var p = new Pen(ColOrange, 2f) { DashStyle = DashStyle.Dash })
                    g.DrawLine(p, x, trackY - 36, x, trackY + 30);
                using (var b = new SolidBrush(ColOrange))
                {
                    var txt = "MA终点 " + ma.ToString("F0") + "m";
                    g.DrawString(txt, fontSmall, b, x - 8, trackY - 95);
                }
            }

            // 下一站停车标记
            if (nextStop > -Config.LessInf && nextStop < Config.LessInf
                && nextStop >= viewStart && nextStop <= viewEnd)
            {
                var x = ToX(nextStop);
                using (var p = new Pen(ColYellow, 2f))
                    g.DrawLine(p, x, trackY - 26, x, trackY + 28);
            }

            // 其他列车
            var otherTrains = GetOtherTrains();
            foreach (var train in otherTrains)
            {
                if (train.Location < viewStart || train.Location > viewEnd) continue;
                var x = ToX(train.Location);
                using (var b = new SolidBrush(Color.FromArgb(160, 170, 180)))
                    g.FillRectangle(b, x - 22, trackY - 9, 44, 18);
                using (var b = new SolidBrush(ColText))
                    g.DrawString(train.Name, fontSmall, b, x - 20, trackY - 27);
            }

            // 本列车
            var selfX = ToX(loc);
            var selfColor = DrivingColor(UrbalisState.Driving);
            using (var b = new SolidBrush(Color.FromArgb(220, selfColor)))
                g.FillRectangle(b, selfX - 30, trackY - 11, 60, 22);
            using (var b = new SolidBrush(ColBackground))
                g.DrawString(Urbalis888Ats.trainNumber > 0
                        ? Urbalis888Ats.trainNumber.ToString("D4") : "本车",
                    fontSmall, b, selfX - 17, trackY - 7);
            using (var p = new Pen(ColText, 1f))
                g.DrawRectangle(p, selfX - 30, trackY - 11, 60, 22);

            var statusText = new StringBuilder();
            if (Urbalis888Ats.mapPlugin?.TrainHold == true) statusText.Append("H ");
            if (StationManager.NextStation.Pass || Urbalis888Ats.mapPlugin?.NextStaPass == true) statusText.Append("S ");
            if (!Urbalis888Ats.doorOpen) statusText.Append("D ");
            if (Urbalis888Ats.ebState != EbState.None) statusText.Append("A");
            using (var b = new SolidBrush(ColYellow))
                g.DrawString(statusText.ToString(), fontTrain, b, selfX - 20, trackY - 30);

            // 图例
            using (var b = new SolidBrush(ColDim))
            {
                var legend = "站台/列车：蓝=空闲区段 红=CBTC占用 紫=非CBTC占用 | 信号：红=禁止 黄=注意 绿=开放 灰=灭灯/无";
                g.DrawString(legend, fontSmall, b, rect.X + 8, rect.Bottom - 19);
            }
        }

        private void DrawSpeedCurve(Graphics g, RectangleF rect)
        {
            DrawPanel(g, rect, "速度曲线视图（LKJ 风格）");

            var graph = new RectangleF(rect.X + 52, rect.Y + 34, rect.Width - 104, rect.Height - 70);
            if (graph.Width <= 10 || graph.Height <= 10) return;

            var loc = Urbalis888Ats.location;
            if (loc < -10000 || loc > 1e7) loc = 0;
            const double pastSpan = 400.0;
            const double futureSpan = 1000.0;
            var totalSpan = pastSpan + futureSpan;
            var currentSpeed = Math.Abs(Urbalis888Ats.nowSpeed);
            var yMax = Math.Max(140.0, Math.Ceiling((Math.Max(Config.MaxSpeed, currentSpeed) + 20) / 20.0) * 20.0);

            using (var b = new SolidBrush(ColText))
            {
                var info = "实际 " + currentSpeed.ToString("F0") + " km/h   推荐 "
                           + (UrbalisState.RecommendSpeedKmh >= 0 ? UrbalisState.RecommendSpeedKmh.ToString("F0") : "--")
                           + "   EB干预 "
                           + (UrbalisState.EbPatternSpeedKmh >= 0 ? UrbalisState.EbPatternSpeedKmh.ToString("F0") : "--");
                var sz = g.MeasureString(info, fontText);
                g.DrawString(info, fontText, b, rect.Right - sz.Width - 10, rect.Y + 6);
            }

            using (var bg = new SolidBrush(Color.FromArgb(2, 16, 30)))
                g.FillRectangle(bg, graph);
            using (var grid = new Pen(Color.FromArgb(32, 64, 84), 1f))
            using (var labelBrush = new SolidBrush(ColDim))
            {
                for (var s = 0.0; s <= yMax + 0.1; s += 20)
                {
                    var y = graph.Bottom - (float)(s / yMax * graph.Height);
                    g.DrawLine(grid, graph.Left, y, graph.Right, y);
                    g.DrawString(s.ToString("F0"), fontSmall, labelBrush, graph.Left - 35, y - 7);
                }
                for (var d = -pastSpan; d <= futureSpan + 0.1; d += 200)
                {
                    var x = graph.Left + (float)((d + pastSpan) / totalSpan * graph.Width);
                    g.DrawLine(grid, x, graph.Top, x, graph.Bottom);
                    g.DrawString(d.ToString("F0") + "m", fontSmall, labelBrush, x - 18, graph.Bottom + 3);
                }
            }
            using (var axis = new Pen(ColDim, 1f))
            {
                g.DrawLine(axis, graph.Left, graph.Bottom, graph.Right, graph.Bottom);
                g.DrawLine(axis, graph.Left, graph.Top, graph.Left, graph.Bottom);
                g.DrawString("km/h", fontSmall, new SolidBrush(ColDim), graph.Left - 44, graph.Top - 16);
            }

            var ebLimits = BuildEbLimits();
            var recLimits = BuildRecommendLimits();
            var signalMode = Urbalis888Ats.signalMode;

            float Y(double speed) => graph.Bottom - (float)(Math.Max(0, Math.Min(yMax, speed)) / yMax * graph.Height);
            float X(double location) => graph.Left + (float)((location - (loc - pastSpan)) / totalSpan * graph.Width);

            var oldClip = g.Clip;
            g.SetClip(graph);
            try
            {
                // EB 干预速度曲线
                using (var pen = new Pen(ColRed, 2.2f))
                {
                    PointF? prev = null;
                    for (var i = 0; i <= 200; i++)
                    {
                        var d = futureSpan * i / 200.0;
                        double v;
                        if (UrbalisState.RMRMode)
                            v = Config.RMRSpeed;
                        else if (signalMode == OperationLevel.IXL)
                            v = Config.RMSpeed;
                        else
                            v = Math.Min(Config.MaxSpeed, CurveValue(loc + d, Config.EbPatternDeceleration,
                                Config.RecommendSpeedOffset, ebLimits));
                        var p = new PointF(X(loc + d), Y(v));
                        if (prev.HasValue) g.DrawLine(pen, prev.Value, p);
                        prev = p;
                    }
                }

                // 推荐速度曲线
                if (!UrbalisState.RMRMode && Urbalis888Ats.driveMode == DrivingMode.CM
                    && signalMode > OperationLevel.IXL && Urbalis888Ats.localised)
                {
                    using (var pen = new Pen(ColYellow, 2f))
                    {
                        PointF? prev = null;
                        for (var i = 0; i <= 200; i++)
                        {
                            var d = futureSpan * i / 200.0;
                            var x = loc + d;
                            var eb = Math.Min(Config.MaxSpeed, CurveValue(x, Config.EbPatternDeceleration,
                                Config.RecommendSpeedOffset, ebLimits));
                    var rec = CurveValue(x, Config.RecommendDeceleration, 0, recLimits);
                            rec = Math.Min(rec, eb + Config.RecommendSpeedOffset);
                            var p = new PointF(X(x), Y(rec));
                            if (prev.HasValue) g.DrawLine(pen, prev.Value, p);
                            prev = p;
                        }
                    }
                }

                // 本车速度历史曲线（白色）
                using (var pen = new Pen(ColWhite, 2.2f))
                {
                    PointF? prev = null;
                    foreach (var sample in Urbalis888Ats.debugSpeedHistory)
                    {
                        if (sample.Key < loc - pastSpan || sample.Key > loc + 0.5) continue;
                        var p = new PointF(X(sample.Key), Y(sample.Value));
                        if (prev.HasValue) g.DrawLine(pen, prev.Value, p);
                        prev = p;
                    }
                    var current = new PointF(X(loc), Y(currentSpeed));
                    if (prev.HasValue) g.DrawLine(pen, prev.Value, current);
                    using (var b = new SolidBrush(ColWhite))
                        g.FillEllipse(b, current.X - 4, current.Y - 4, 8, 8);
                }

                // 当前列车位置
                using (var p = new Pen(Color.FromArgb(130, ColWhite), 1f) { DashStyle = DashStyle.Dot })
                    g.DrawLine(p, X(loc), graph.Top, X(loc), graph.Bottom);

                // MA 线
                var ma = Urbalis888Ats.movementEndpoint?.Location ?? Config.LessInf;
                if (ma > loc - pastSpan && ma <= loc + futureSpan)
                {
                    var x = X(ma);
                    using (var p = new Pen(ColOrange, 1.5f) { DashStyle = DashStyle.Dash })
                        g.DrawLine(p, x, graph.Top, x, graph.Bottom);
                }
            }
            finally
            {
                g.Clip = oldClip;
            }

            using (var b = new SolidBrush(ColDim))
            {
                g.DrawString("白:本车速度曲线  黄:推荐速度曲线  红:紧急制动干预曲线  橙:MA终点", fontSmall, b,
                    rect.X + 8, rect.Bottom - 18);
            }
        }

        private void DrawSidebar(Graphics g, float x, float top, float width, float height)
        {
            var y = top;
            var status = new[]
            {
                "驾驶模式: " + DrivingText(UrbalisState.Driving),
                "控制级别: " + LevelText(UrbalisState.Level),
                "ATC 定位: " + (Urbalis888Ats.localised ? "已定位" : "未定位"),
                "无线通信: " + (Urbalis888Ats.mapPlugin?.RadioAvailable == true ? "可用" : "不可用"),
                "ATO: " + (UrbalisState.ATOActive ? "接通" : "未接通")
                + "   钥匙: " + (VehicleInterface.KeySwitchOn ? "开" : "关")
                + "   门旁路: " + (VehicleInterface.DoorEnableBypass ? "开" : "关"),
                "EB 状态: " + EbText(Urbalis888Ats.ebState) + "   来源: " + EbSourceText(),
                "ATB: " + AtbStateText()
                + "   EB瞬态 " + FmtTransient(AtbActivationEbRemainingMs())
                + "   MA " + (Urbalis888Ats.mapPlugin?.AtbMaRetracted == true ? "回撤" : "--"),
                "车门: " + (Urbalis888Ats.doorOpen ? "打开" : "关闭") + "   司机号: " + CrewText(),
            };
            y = DrawInfoPanel(g, x, y, width, "主要设备状态", status, Math.Min(height * 0.24f, 160f));
            if (y >= top + height - 30) return;

            var panelLines = new[]
            {
                "RM[" + Config.PanelRM + "]=" + Urbalis888Ats.PanelRMOutput
                + "   ATO[" + Config.PanelATO + "]=" + Urbalis888Ats.PanelATOOutput
                + "   CBTC[" + Config.PanelCBTC + "]=" + Urbalis888Ats.PanelCBTCOutput,
                "ATB[" + Config.PanelATB + "]=" + Urbalis888Ats.PanelATBOutput
                + "   ATB有效=" + (UrbalisState.AutoTurnbackAvailable ? "是" : "否")
                + "   ATB激活=" + (UrbalisState.AtbActive ? "是" : "否"),
            };
            y = DrawInfoPanel(g, x, y, width, "原版 panel 输出", panelLines, 60f);
            if (y >= top + height - 30) return;

            var zc = new List<string>();
            if (Urbalis888Ats.mapPlugin != null)
            {
                var mp = Urbalis888Ats.mapPlugin;
                zc.Add("MA 终点: " + Fmt(mp.MovementAuthority) + "m");
                zc.Add("MA 距离: " + Fmt(mp.MovementAuthority - Urbalis888Ats.location) + "m");
                zc.Add("头部识别: " + Mark(mp.HeadIdentified) + "   识别完成: " + Mark(mp.TrainIdentified));
                zc.Add("进路开放: " + (mp.RouteOpen ? "是" : "否") + "   CBTC升级: " + (mp.CanUpgradeToCBTC ? "可" : "否"));
                zc.Add("扣车: " + (mp.TrainHold ? "是" : "否") + "   通信周期: " + MapConfig.CommunicationCycle + "ms");
                zc.Add("升级位置: " + Fmt(mp.CanUpgradeLocation) + "m   信号显示: "
                       + (mp.CbtcSignalMode ? "CBTC" : "非CBTC"));
                zc.Add("ATB瞬态: MA回撤 " + (mp.AtbMaRetracted ? "是" : "否")
                    + "  信号 " + (mp.AtbSignalActive
                        ? "点亮 剩余 " + FmtTransient(mp.AtbSignalRemainingMs)
                          + "  目标 " + Fmt(mp.AtbSignalTargetLocation) + "m"
                        : mp.AtbSignalDelayRemainingMs > 0
                            ? "等待 " + FmtTransient(mp.AtbSignalDelayRemainingMs)
                            : "无"));
            }
            else
            {
                zc.Add("MAP 插件不可用");
            }
            y = DrawInfoPanel(g, x, y, width, "ZC / 移动授权", zc.ToArray(), Math.Min(height * 0.21f, 155f));
            if (y >= top + height - 30) return;

            var trains = GetOtherTrains();
            var preLines = new List<string>();
            if (trains.Count > 0)
            {
                foreach (var t in trains.OrderBy(t => t.Location - Urbalis888Ats.location).Take(2))
                {
                    var dist = t.Location - Urbalis888Ats.location;
                    if (dist < -1) continue;
                    preLines.Add(t.Name + "  " + Fmt(t.Location) + "m  " + Fmt(t.Speed) + "km/h  距 " + Fmt(dist) + "m");
                }
            }
            preLines.Add("BVE 先行列车位置: " + Fmt(Urbalis888Ats.Scenario?.SectionManager?.PreTrainLocation ?? double.NaN));
            if (preLines.Count == 0) preLines.Add("无前车信息");
            y = DrawInfoPanel(g, x, y, width, "前车信息", preLines.ToArray(), Math.Min(height * 0.11f, 75f));
            if (y >= top + height - 30) return;

            var st = StationManager.NextStation;
            var stationLines = new List<string>
            {
                "下一站: " + NextStationName(),
                "停车点: " + Fmt(st.StopPosition) + "m   距离: " + Fmt(st.StopPosition - Urbalis888Ats.location) + "m",
                "类型: " + (st.Virtual ? "虚拟站台" : "实体站台")
                + "   跳停: " + (st.Pass ? "是" : "否"),
                "开门方向: " + DoorSideText(st) + "   到站: " + (StationManager.Arrived ? "是" : "否") + "  停稳: " + (StationManager.Stopped ? "是" : "否"),
                "计划发车: " + TimeText(st.DepartureTime) + "   进路开放: " + TimeText(st.RouteOpenTime),
                "ATB站: " + (st.AutoTurnback ? "是" : "否")
                + "   ATB有效: " + (UrbalisState.AutoTurnbackAvailable ? "是" : "否")
                + "   扣车: " + (Urbalis888Ats.mapPlugin?.TrainHold == true ? "是" : "否"),
                "自动开门: " + Urbalis888Ats.AutoDoorOpenDebugText(),
            };
            y = DrawInfoPanel(g, x, y, width, "站台信息", stationLines.ToArray(), Math.Min(height * 0.22f, 150f));

            // 信号机面板占据剩余高度
            var remain = Math.Max(54f, top + height - y);
            DrawSignalPanel(g, x, y, width, remain);
        }

        private float DrawInfoPanel(Graphics g, float x, float y, float width, string title, string[] lines, float height)
        {
            var rect = new RectangleF(x, y, width, height);
            DrawPanel(g, rect, title);
            using (var b = new SolidBrush(ColText))
            {
                var lineY = rect.Y + 29;
                foreach (var line in lines)
                {
                    if (lineY > rect.Bottom - 12) break;
                    g.DrawString(line, fontText, b, rect.X + 10, lineY);
                    lineY += 16.5f;
                }
            }
            return y + height + 5f;
        }

        private void DrawSignalPanel(Graphics g, float x, float y, float width, float height)
        {
            var rect = new RectangleF(x, y, width, height);
            DrawPanel(g, rect, "信号机显示（前方）");
            var signals = GetSignals();
            using (var b = new SolidBrush(ColText))
            using (var dim = new SolidBrush(ColDim))
            {
                var lineY = rect.Y + 30;
                foreach (var sig in signals.Take(7))
                {
                    if (lineY > rect.Bottom - 14) break;
                    DrawSignalGlyph(g, rect.X + 17, lineY + 7, 11, sig.Index,
                        IsCbtcSignalDisplay(sig.Location));
                    var dist = sig.Location - Urbalis888Ats.location;
                    var text = Fmt(sig.Location) + "m  距 " + Fmt(dist) + "m  " + SignalText(sig.Index);
                    g.DrawString(text, fontSmall, b, rect.X + 30, lineY);
                    lineY += 16.5f;
                }
                if (signals.Count == 0)
                    g.DrawString("前方无信号机数据", fontText, dim, rect.X + 12, rect.Y + 32);
            }
        }

        private void DrawAlarmView(Graphics g, RectangleF rect)
        {
            DrawPanel(g, rect, "报警显示和确认处理视图");
            var lines = Urbalis888Ats.debugMessages;
            using (var b = new SolidBrush(ColText))
            {
                var y = rect.Y + 29;
                if (lines == null || lines.Count == 0)
                {
                    g.DrawString("暂无报警/事件", fontText, b, rect.X + 10, y);
                    return;
                }
                foreach (var line in lines.Skip(Math.Max(0, lines.Count - 4)))
                {
                    if (y > rect.Bottom - 12) break;
                    using (var brush = new SolidBrush(line.Contains("紧急制动") ? ColOrange : ColText))
                        g.DrawString(line, fontSmall, brush, rect.X + 10, y);
                    y += 16f;
                }
            }
        }

        private List<OtherTrainInfo> GetOtherTrains()
        {
            var result = new List<OtherTrainInfo>();
            try
            {
                var trains = Urbalis888Ats.Scenario?.Trains;
                if (trains == null) return result;
                foreach (var pair in trains)
                {
                    var train = pair.Value;
                    if (train == null || !train.IsEnabled) continue;
                    if (Math.Abs(train.Location - Urbalis888Ats.location) < 1.0) continue;
                    result.Add(new OtherTrainInfo
                    {
                        Name = string.IsNullOrEmpty(pair.Key) ? "他车" : pair.Key,
                        Location = train.Location,
                        Speed = Math.Abs(train.Speed) * 3.6,
                    });
                }
            }
            catch { }
            result.Sort((a, b) => a.Location.CompareTo(b.Location));
            return result;
        }

        private List<SignalInfo> GetSignals()
        {
            var result = new List<SignalInfo>();
            try
            {
                var sections = Urbalis888Ats.Scenario?.SectionManager?.Sections;
                if (sections == null) return result;
                for (var i = 0; i < sections.Count; i++)
                {
                    if (!(sections[i] is Section sec)) continue;
                    if (sec.SignalIndexes == null || sec.SignalIndexes.Length == 0) continue;
                    if (sec.Location < Urbalis888Ats.location - 20) continue;
                    if (sec.Location > Urbalis888Ats.location + 1200) continue;
                    var idx = GetSignalAspect(sec, IsCbtcSignalDisplay(sec.Location));
                    if (idx == int.MaxValue) continue;
                    result.Add(new SignalInfo { Location = sec.Location, Index = idx });
                }
            }
            catch { }
            result.Sort((a, b) => a.Location.CompareTo(b.Location));
            return result;
        }

        private static List<SpeedLimit> BuildEbLimits()
        {
            var limits = new List<SpeedLimit>
            {
                Urbalis888Ats.trackLimit,
                Urbalis888Ats.movementEndpoint,
            };
            return limits;
        }

        private static List<SpeedLimit> BuildRecommendLimits()
        {
            var limits = new List<SpeedLimit>
            {
                StationManager.RecommendCurve(),
                Urbalis888Ats.movementEndpoint,
                Urbalis888Ats.trackLimit,
            };
            return limits;
        }

        private static double CurveValue(double location, double decel, double offset, IEnumerable<SpeedLimit> limits)
        {
            var value = double.PositiveInfinity;
            foreach (var limit in limits)
            {
                if (limit == null) continue;
                value = Math.Min(value, limit.AtLocation(location, decel, offset));
            }
            if (double.IsInfinity(value) || value > Config.MaxSpeed)
                value = Config.MaxSpeed;
            return Math.Max(0, value);
        }

        private static Color SignalColor(int index)
        {
            if (index >= 99) return ColSignalOff;
            if (index <= 0) return ColRed;
            if (index == 1) return ColYellow;
            return ColGreen;
        }

        private static string SignalText(int index)
        {
            if (index >= 99) return "灭灯/无";
            if (index <= 0) return "禁止";
            if (index == 1) return "开放侧向";
            return "开放直向";
        }

        /// <summary>
        /// ATS 附件 B.2.2 正线信号机图标：
        /// 非 CBTC 模式为单灯圆形，CBTC 模式为带黑色交叉的方灯。
        /// </summary>
        private static void DrawSignalGlyph(Graphics g, float cx, float cy, float size,
            int index, bool cbtc)
        {
            var color = SignalColor(index);
            using (var back = new SolidBrush(Color.Black))
            {
                var backSize = size + 4f;
                g.FillRectangle(back, cx - backSize / 2f, cy - backSize / 2f, backSize, backSize);
            }
            using (var b = new SolidBrush(color))
            {
                if (cbtc)
                {
                    g.FillRectangle(b, cx - size / 2f, cy - size / 2f, size, size);
                    using (var p = new Pen(Color.Black, Math.Max(1f, size * 0.14f)))
                    {
                        g.DrawLine(p, cx - size / 2f, cy - size / 2f, cx + size / 2f, cy + size / 2f);
                        g.DrawLine(p, cx + size / 2f, cy - size / 2f, cx - size / 2f, cy + size / 2f);
                    }
                }
                else
                {
                    g.FillEllipse(b, cx - size / 2f, cy - size / 2f, size, size);
                }
            }
        }

        private static Color DrivingColor(DrivingMode mode)
        {
            switch (mode)
            {
                case DrivingMode.AM: return ColGreen;
                case DrivingMode.CM: return ColYellow;
                case DrivingMode.RM: return ColRed;
                default: return Color.FromArgb(180, 190, 200);
            }
        }

        private static string DrivingText(DrivingMode mode)
        {
            switch (mode)
            {
                case DrivingMode.AM: return "AM";
                case DrivingMode.CM: return "CM";
                case DrivingMode.RM: return "RM";
                default: return "EUM";
            }
        }

        private static string LevelText(OperationLevel level)
        {
            switch (level)
            {
                case OperationLevel.CBTC: return "CBTC";
                case OperationLevel.BM: return "BM";
                default: return "IXL";
            }
        }

        private static string EbText(EbState state)
        {
            switch (state)
            {
                case EbState.Triggered: return "已触发";
                case EbState.Automatic: return "自动触发";
                default: return "无";
            }
        }

        private static int AtbActivationEbRemainingMs()
        {
            if (!UrbalisState.AtbActive || Urbalis888Ats.atbActivationEbFlashStartTime < 0)
                return 0;
            var elapsed = TimeOfDay.ElapsedMs(Urbalis888Ats.atbActivationEbFlashStartTime,
                Urbalis888Ats.time);
            return Math.Max(0, Urbalis888Ats.atbActivationEbFlashMs - elapsed);
        }

        private static string FmtTransient(double ms)
        {
            return ms > 0 ? ms.ToString("F0") + "ms" : "--";
        }

        private static string EbSourceText()
        {
            var arrival = Urbalis888Ats.atbArrivalEmergencyBrake;
            var activation = AtbActivationEbRemainingMs() > 0;
            if (arrival && activation) return "ATB到达+激活瞬态";
            if (arrival) return "ATB到达";
            if (activation) return "ATB激活瞬态";
            if (Urbalis888Ats.otherPluginEbRequested) return "其他插件";
            if (Urbalis888Ats.manualEbRequested) return "司机";
            if (Urbalis888Ats.driverEbRequested) return "车辆侧";
            if (Urbalis888Ats.ebState != EbState.None) return "ATP";
            return "无";
        }

        private static string AtbStateText()
        {
            if (!UrbalisState.AtbActive) return "未激活";
            if (!Urbalis888Ats.atbActivationInitStarted) return "等待换端初始化";
            if (AtbActivationEbRemainingMs() > 0) return "换端/初始化";
            return Urbalis888Ats.atbCompletedStandby ? "到达完成" : "激活运行";
        }

        private static string DoorSideText(StationManager.Station station)
        {
            if (station.OpenLeftDoors && station.OpenRightDoors) return "两侧";
            if (station.OpenLeftDoors) return "左侧";
            if (station.OpenRightDoors) return "右侧";
            return "—";
        }

        private static string CrewText()
        {
            return Urbalis888Ats.CrewID.Count > 0
                ? string.Concat(Urbalis888Ats.CrewID)
                : "---";
        }

        private static string NextStationName()
        {
            var st = StationManager.NextStation;
            var num = st.NextstationNumber > 0 ? st.NextstationNumber : Urbalis888Ats.nowNextStationNumber;
            var mapName = Urbalis888Ats.mapPlugin?.GetStationName(num);
            if (!string.IsNullOrEmpty(mapName)) return mapName;
            try
            {
                var stations = Urbalis888Ats.Scenario?.Map?.Stations;
                var idx = Urbalis888Ats.mapPlugin?.CurrentStaIndex ?? -1;
                if (stations != null && idx >= 0 && idx < stations.Count)
                {
                    var s = stations[idx] as Station;
                    if (s != null && !string.IsNullOrEmpty(s.Name)) return s.Name;
                }
            }
            catch { }
            return num > 0 ? num + "号站" : "---";
        }

        private static string TimeText(int milliseconds)
        {
            if (milliseconds <= 0) return "—";
            var t = TimeSpan.FromMilliseconds(milliseconds);
            return string.Format("{0:D2}:{1:D2}:{2:D2}",
                (int)t.TotalHours % 24, t.Minutes, t.Seconds);
        }

        private static string Mark(bool value) => value ? "√" : "×";

        private static string Fmt(double value)
        {
            if (double.IsNaN(value)) return "—";
            if (value <= -Config.LessInf) return "-Inf";
            if (value >= Config.LessInf) return "Inf";
            return value.ToString("F0");
        }
    }
}
