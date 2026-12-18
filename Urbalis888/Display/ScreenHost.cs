using System;
using System.Drawing;
using System.Numerics;
using System.Windows.Forms;

using BveEx.PluginHost;
using BveEx.Extensions.Native;
using BveTypes.ClassWrappers;

namespace Urbalis888.Display
{
    /// <summary>
    /// 屏幕后端的总入口：持有 D3D11/D2D 设备、各块屏幕，并统一处理游戏内点击。
    /// </summary>
    /// <remarks>
    /// 对应 JREMonitors 的 <c>BveMonitorManagerBase</c>（MIT），裁剪到本项目所需的最小集合。
    /// 每帧在插件 <c>Tick</c> 里调用 <see cref="DrawContent"/> 完成重绘与纹理同步，
    /// 不需要再挂钩 <c>Scenario.Draw</c>。
    /// </remarks>
    public sealed class ScreenHost : IDisposable
    {
        private const float MaxMoveRange = 5f;

        private readonly IBveHacker Hacker;
        private readonly Form MainForm;
        private readonly object SyncRoot = new object();

        private GraphicsDevice device;
        private DmiRenderer renderer;
        private ScreenSurface hmiSurface;
        private ExternalDmiWindow externalWindow;
        private Scenario scenario;
        private bool disposed;
        private bool pendingAttach;
        private bool isMouseDown;
        private Vector2 mouseDownPosition;

        public ScreenHost(IBveHacker hacker)
        {
            Hacker = hacker;
            MainForm = hacker?.MainFormSource;

            if (MainForm != null)
            {
                MainForm.MouseDown += OnMouseDown;
                MainForm.MouseMove += OnMouseMove;
                MainForm.MouseUp += OnMouseUp;
            }
        }

        /// <summary>DMI 是否已经成功挂载。</summary>
        public bool IsDmiAvailable => hmiSurface != null && hmiSurface.IsAttached;

        public void Initialize(Scenario newScenario)
        {
            if (disposed) return;
            scenario = newScenario;

            PluginLog.Write($"ScreenHost.Initialize: scenario={(scenario != null)}, " +
                            $"vehicle={(scenario?.Vehicle != null)}, panel={(scenario?.Vehicle?.Panel != null)}, " +
                            $"hmiQuad={Config.HmiQuad}");

            try
            {
                device = device ?? GraphicsDevice.Create();
            }
            catch (Exception ex)
            {
                Urbalis888Ats.Log("创建 Direct3D11 设备失败，DMI 将不会显示: " + ex.Message);
                device = null;
                return;
            }

            renderer = renderer ?? new DmiRenderer(device);

            AttachSurface(ref hmiSurface, "DMI", new Size(Config.HmiWidth, Config.HmiHeight), Config.HmiQuad);

            if (Config.ExternalWindow)
            {
                try
                {
                    externalWindow = new ExternalDmiWindow(
                        Config.HmiWidth, Config.HmiHeight, Config.ExternalWindowTopMost);
                    PluginLog.Write($"External DMI window: visible={externalWindow.IsAvailable}");
                }
                catch (Exception ex)
                {
                    externalWindow = null;
                    PluginLog.Exception("External DMI window", ex);
                    Urbalis888Ats.Log("创建外置 DMI 窗口失败: " + ex.Message);
                }
            }

            if (hmiSurface == null && Config.ExternalWindow)
            {
                // 未配置驾驶台屏幕但启用了外置窗口：创建纯离屏画布用于回读。
                hmiSurface = new ScreenSurface(device, "DMI",
                    new Size(Config.HmiWidth, Config.HmiHeight), new Quad());
                PluginLog.Write("DMI: offscreen surface for external window created");
            }

            if (hmiSurface == null)
            {
                Urbalis888Ats.Log("未配置 hmiquad，DMI 不会显示。请在 UrbalisConfig.ini 中设置屏幕在面板上的四边形坐标。");
            }
        }

        private void AttachSurface(ref ScreenSurface surface, string id, Size size, Quad? quad)
        {
            if (!quad.HasValue || size.Width <= 0 || size.Height <= 0) return;

            surface?.Dispose();
            surface = null;

            try
            {
                surface = new ScreenSurface(device, id, size, quad.Value);
                PluginLog.Write($"{id}: surface created, attaching");
                pendingAttach = !surface.Attach(scenario);
                PluginLog.Write($"{id}: attached={!pendingAttach}");
            }
            catch (Exception ex)
            {
                PluginLog.Exception(id, ex);
                Urbalis888Ats.Log($"挂载 {id} 屏幕失败: {ex.Message}");
                surface?.Dispose();
                surface = null;
            }
        }

        public void OnScenarioStarted()
        {
        }

        /// <summary>在 <c>Tick</c> 中调用：重绘所有屏幕。</summary>
        /// <summary>按当前光标位置刷新命中点（每帧调用，不依赖鼠标事件）。</summary>
        private void TrackHoverFromCursor()
        {
            try
            {
                if (scenario?.Vehicle == null || MainForm == null) { Urbalis888Ats.RecordHoverMiss(); return; }
                if (!MainForm.IsDisposed && !MainForm.ContainsFocus) { /* 仍继续，光标可能在窗口内 */ }

                var screen = System.Windows.Forms.Control.MousePosition;
                var client = MainForm.PointToClient(screen);
                var cs = MainForm.ClientSize;
                if (cs.Width <= 0 || cs.Height <= 0) return;

                var pp = ProjectionMath.ProjectMouseToPanel(
                    scenario.Vehicle, client.X, client.Y, cs.Width, cs.Height);

                if (hmiSurface != null && hmiSurface.TryHitTest(pp, out var dmi))
                {
                    Urbalis888Ats.RecordHover((int)dmi.X, (int)dmi.Y);
                }
                else
                {
                    Urbalis888Ats.RecordHoverMiss();
                }
            }
            catch
            {
                Urbalis888Ats.RecordHoverMiss();
            }
        }
        public void DrawContent(VehicleState state)
        {
            if (disposed || device == null || scenario == null) return;

            // 窗口最小化 / 隐藏时 D3D9 设备处于丢失状态，继续写纹理会抛
            // D3DERR_INVALIDCALL 并把 BVE 打崩，这里直接跳过整个绘制循环。
            var externalVisible = externalWindow != null && externalWindow.IsAvailable;
            if (!externalVisible && MainForm != null &&
                (MainForm.IsDisposed || !MainForm.Visible ||
                 MainForm.WindowState == FormWindowState.Minimized))
            {
                return;
            }

            lock (SyncRoot)
            {
                TryAttachPending();

                // 每帧按光标位置刷新命中点（不依赖 MouseMove 事件，事件可能收不到）
                if (Config.ShowTouchCursor) TrackHoverFromCursor();
                else Urbalis888Ats.RecordHoverMiss();

                if (hmiSurface != null && renderer != null)
                {
                    try
                    {
                        var capture = externalVisible ? externalWindow.Bitmap : null;
                        hmiSurface.Render((dc, size) => renderer.DrawDmi(dc, size, state), capture);
                        externalWindow?.RefreshWindow();
                    }
                    catch (Exception ex)
                    {
                        PluginLog.Exception("Draw DMI", ex);
                        Urbalis888Ats.Log("绘制 DMI 失败: " + ex.Message);
                    }
                }

            }
        }

        /// <summary>
        /// 场景刚创建时车辆面板可能还没准备好，这里在每次绘制前补挂一次。
        /// </summary>
        private void TryAttachPending()
        {
            if (!pendingAttach) return;
            if (scenario?.Vehicle?.Panel == null) return;

            pendingAttach = false;
            try
            {
                hmiSurface?.Attach(scenario);
                PluginLog.Write("补挂屏幕完成");
            }
            catch (Exception ex)
            {
                PluginLog.Exception("TryAttachPending", ex);
            }
        }

        // ───────────────────────────── 游戏内点击 ─────────────────────────────

        private void OnMouseDown(object sender, MouseEventArgs e)
        {
            if (!Config.TouchEnabled || e.Button != MouseButtons.Left) return;
            isMouseDown = true;
            mouseDownPosition = new Vector2(e.X, e.Y);

            // 按下即进入高亮状态（不必等松开）
            try
            {
                if (scenario?.Vehicle != null && MainForm != null)
                {
                    var cs = MainForm.ClientSize;
                    if (cs.Width > 0 && cs.Height > 0)
                    {
                        var pp = ProjectionMath.ProjectMouseToPanel(
                            scenario.Vehicle, e.X, e.Y, cs.Width, cs.Height);
                        if (hmiSurface != null && hmiSurface.TryHitTest(pp, out var dmiHit))
                        {
                            Urbalis888Ats.QueueScreenPress((int)dmiHit.X, (int)dmiHit.Y);
                        }
                    }
                }
            }
            catch
            {
                // 场景切换中可能取不到 Vehicle，忽略
            }
        }

        /// <summary>追踪鼠标在 DMI 上的命中点（调试准星）。</summary>
        private void TrackHover(MouseEventArgs e)
        {
            try
            {
                if (scenario?.Vehicle == null || MainForm == null) return;
                var cs = MainForm.ClientSize;
                if (cs.Width <= 0 || cs.Height <= 0) return;

                var pp = ProjectionMath.ProjectMouseToPanel(scenario.Vehicle, e.X, e.Y, cs.Width, cs.Height);
                if (hmiSurface != null && hmiSurface.TryHitTest(pp, out var dmi))
                {
                    Urbalis888Ats.RecordHover((int)dmi.X, (int)dmi.Y);
                }
                else
                {
                    Urbalis888Ats.RecordHoverMiss();
                }
            }
            catch
            {
                // 场景切换中忽略
            }
        }
        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (Config.ShowTouchCursor) TrackHover(e);
            else Urbalis888Ats.RecordHoverMiss();

            if (!isMouseDown) return;
            if ((new Vector2(e.X, e.Y) - mouseDownPosition).LengthSquared() > MaxMoveRange * MaxMoveRange)
            {
                // 拖动视为视角操作，不当作点击
                isMouseDown = false;
                Urbalis888Ats.ClearPressed();
            }
        }

        private void OnMouseUp(object sender, MouseEventArgs e)
        {
            if (!isMouseDown) return;
            isMouseDown = false;
            Urbalis888Ats.ClearPressed();   // 松开立即恢复弹起状态
            if (!Config.TouchEnabled || e.Button != MouseButtons.Left) return;
            if (scenario == null || MainForm == null) return;

            Vector2 panelPosition;
            try
            {
                var clientSize = MainForm.ClientSize;
                if (clientSize.Width <= 0 || clientSize.Height <= 0) return;
                panelPosition = ProjectionMath.ProjectMouseToPanel(
                    scenario.Vehicle, e.X, e.Y, clientSize.Width, clientSize.Height);
            }
            catch
            {
                // 场景正在切换时可能取不到 Vehicle
                return;
            }

            if (hmiSurface != null && hmiSurface.TryHitTest(panelPosition, out var dmiPosition))
            {
                Urbalis888Ats.QueueScreenClick((int)dmiPosition.X, (int)dmiPosition.Y);
            }
        }

        // ───────────────────────────── 释放 ─────────────────────────────

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;

            if (MainForm != null)
            {
                MainForm.MouseDown -= OnMouseDown;
                MainForm.MouseMove -= OnMouseMove;
                MainForm.MouseUp -= OnMouseUp;
            }

            lock (SyncRoot)
            {
                try
                {
                    hmiSurface?.Detach(scenario);
                    hmiSurface?.Dispose();
                }
                catch (Exception ex)
                {
                    Urbalis888Ats.Log("释放 DMI 失败: " + ex.Message);
                }

                hmiSurface = null;
                try
                {
                    externalWindow?.Dispose();
                }
                catch (Exception ex)
                {
                    Urbalis888Ats.Log("释放外置 DMI 窗口失败: " + ex.Message);
                }
                externalWindow = null;

                renderer?.Dispose();
                renderer = null;
                device?.Dispose();
                device = null;
                scenario = null;
            }
        }
    }
}
