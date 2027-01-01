using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

using BveEx.Extensions.Native;
using BveEx.Extensions.Native.Input;
using BveEx.PluginHost;
using BveEx.PluginHost.Input;
using BveTypes.ClassWrappers;

using Urbalis888.Display;
using MapPlugin = Urbalis888.Map.UrbalisMapPlugin;

namespace Urbalis888
{
    public static partial class Urbalis888Ats
    {
        // ───────────────────────────── 运行期状态 ─────────────────────────────

        public static bool doorOpen;
        public static VehicleSpec vehicleSpec = new VehicleSpec(0, 0, 0, 0, 0);
        public static double location = -114514;

        public static List<string> debugMessages = new List<string>();
        /// <summary>调试窗口速度曲线使用的历史采样（位置 m, 速度 km/h）。</summary>
        internal static readonly List<KeyValuePair<double, double>> debugSpeedHistory =
            new List<KeyValuePair<double, double>>();

        // 卡斯柯特有的信息提示栏 类型：时间 信息 优先级
        public static List<Tuple<int, int, int>> Messages = new List<Tuple<int, int, int>>();
        public static int msgpos = 2;
        public static int nowNextStationNumber = 0;

        // 0: AM; 1: CM; 2: RM; 3: EUM
        public static DrivingMode driveMode = DrivingMode.CM;
        // 0: IXL; 1: BM（点式）; 2: CBTC（连续式）
        public static OperationLevel signalMode = OperationLevel.CBTC;
        // 1: MM; 2: AM; 3: AA
        public static DoorMode doorMode = DoorMode.MM;
        public static bool localised = false;
        // 0: 没有 CBTC/BM; 1: 只有点式 BM; 2: 正常
        public static DeviceCapability deviceCapability = DeviceCapability.Full;

        // 定位策略：连续 2 个应答器才算定位成功（照 TGMT-CBTC-EX）
        public static int BaliseCount = 0;
        // ── 记忆定位 / 快速初始化（库内虚拟站台列位） ──────────────────
        /// <summary>本场景已启动记忆定位会话（车站 JSON memoryLocalization=true）。</summary>
        public static bool memoryLocalizationActive;
        /// <summary>已读取过轨旁 StartMemoryLocalization，会话启动判定仅执行一次。</summary>
        public static bool memoryLocalizationInitialized;
        /// <summary>本次 Started 为 BVE 跳站；跳站后按目的位置决定是否重新开始记忆定位会话。</summary>
        private static bool memoryLocalizationJumpPending;
        /// <summary>96805 快速初始化信标已成功升级 CBTC。</summary>
        private static bool memoryLocalizationQuickInitialized;
        /// <summary>会话期间曾进入进路闭塞区（离开后隐藏 L 图标）。</summary>
        private static bool memoryLocalizationEnteredRouteBlockZone;
        /// <summary>记忆定位会话保持 IXL 时忽略 96801/96802 的 BM 升级日志只记录一次。</summary>
        private static bool memoryLocalizationBmHoldLogged;
        /// <summary>已记录过隐藏 L 图标日志。</summary>
        private static bool memoryLocalizationHiddenLogged;
        /// <summary>BM 停车点（推荐速度使用）与防护点（紧急制动干预使用）。</summary>
        public static double BMStopPoint = -1;
        public static double BMProtectionPoint = -1;
        public static double BMMainStopPoint = -1;
        public static double BMMainProtectionPoint = -1;
        public static double BMFillStopPoint = -1;
        public static double BMFillProtectionPoint = -1;
        public static double BMMainSignalLocation = -1;
        public static double BMFillSignalLocation = -1;
        public static double BMSignalLocation = -1;
        public static bool BMMainValid = false;
        public static bool BMFillValid = false;
        /// <summary>BM 主应答器在信号关闭时被越过；需保持紧急制动直到司机转 RM。</summary>
        public static bool BMSignalOverrun = false;
        /// <summary>BM 推荐速度曲线使用的停车点终点。</summary>
        public static SpeedLimit stoppingEndpoint = SpeedLimit.inf;

        //按钮是否可以被点按？
        public static bool upbuttonClickable = false;
        public static bool downbuttonClickable = false;

        public static EbState ebState = EbState.None;

    public static bool RMstatus = false;
    public static bool BMstatus = false;
    /// <summary>本次 BM 预选是否允许自动升级（在 RM 下重新选择 BM 时置位）。</summary>
    public static bool BMPreselectedInRm = false;
    public static bool RMsel = false;
        public static bool BMsel = false;
        public static int BMselStartTime = 0;
        /// <summary>最近一次写入 BVE AtsPanelArray 的原版面板输出值，供调试窗口检查。</summary>
        public static int PanelRMOutput = 0;
        public static int PanelATOOutput = 0;
        public static int PanelCBTCOutput = 0;
        public static int PanelATBOutput = 0;
        public static int PanelAtcRestartOutput = 0;
        public static int PanelAtcBypassOutput = 0;

        /// <summary>是否选择了强制 BM（强制=红色 AM-BM，非强制=闪烁）。</summary>
        public static bool BMforced = false;
        public static bool Touch = false;
        public static bool wheelslip = false;
        public static int destination = 0;
        public static int trainNumber = 0000;
        public static bool CREWIDsel = false;
        public static bool MenuOpen = false;
        public static int MenuPage = 0;
        public static List<int> CrewID = new List<int>();
        public static List<int> lastCrewID = new List<int>();
        public static float nowSpeed = 0;

        public static double reverseStartLocation = Config.LessInf;

        public static TrackLimit trackLimit = new TrackLimit();

        public static Form debugWindow;
        public static int cabOffScreenWakeStart = -1;
        public static DateTime scenarioDate = DateTime.MinValue;
        private static bool scenarioDateInitialized;
        private static int lastTimeOfDayForDate = -1;
        internal static bool atbCompletedStandby;
        internal static bool atbArrivalEmergencyBrake;
        internal const int atbActivationEbFlashMs = 2000;
        internal const int atbActivationInitDelayMs = 500;
        internal static int atbActivationEbFlashStartTime = -1;
        internal static int atbActivationRequestTime = -1;
        internal static bool atbActivationInitStarted;
        // ── ATC 重启 / 旁路（系统键盘触发） ──
        internal static int atcRestartRequestTime = -1;
        internal static int atcRestartStartTime = -1;
        internal static bool atcRestartRequested;
        internal static bool atcBypassToggleRequested;
        internal static bool atcRestartFromHold;
        private static bool atcRestartKeyHeld;
        private static bool atcBypassKeyHeld;
        // ATC 旁路开关状态：重启期间单独保留，使 ATC 旁路打开时仍可执行 ATC 重启；
        // 旁路打开时 ATC 输出按手动旁路透传（不施加紧急制动），重启完成后仍回到旁路。
        internal static bool AtcBypassActive;
        private static Form systemKeyForm;
        private static readonly List<int> pendingAtsSounds = new List<int>();
        private static readonly object pendingAtsSoundLock = new object();
        internal static bool modeAvailableMessageShown = false;
        private static bool scenarioReadyForJumpDetection;
        private static bool jumpInitDirectCompleted;
        private static bool jumpInitDirectSuccessPending;
        private static bool atoInitScenarioIsJump;
        private static bool atoInitInitialHandlesNeb;
        private static bool atoInitFirstActivationHandled;
        private static bool atoInitTestCompleted;
        private static bool atoInitDirectStartPending;
        private static bool atoInitDirectSuccessPending;
        private static bool atoInitBlockedByAtb;
        private static bool cmAmPromptAfterOffPending;
        private static bool cmAmPromptAfterOffSeenOff;

        // ───────────────────────────── BveEX 侧对象 ─────────────────────────────

        internal static PluginMain Plugin;
        internal static INative Native;
        internal static IBveHacker Hacker;
        internal static Scenario Scenario;
        internal static MapPlugin mapPlugin;
        internal static bool MapPluginAvailable = false;

        /// <summary>屏幕（DMI + TDT）渲染与触控后端。</summary>
        internal static ScreenHost ScreenHost;

        private static readonly object ClickLock = new object();
        private static int PendingClickX = int.MinValue;
        private static int PendingClickY = int.MinValue;

        internal static AtsPlugin AtsPlugin => Scenario?.Vehicle?.Instruments?.AtsPlugin;

        static Urbalis888Ats()
        {
            Config.Load(Path.Combine(Config.PluginDir, "UrbalisConfig.ini"));
        }

        // ───────────────────────────── 插件生命周期 ─────────────────────────────

        internal static void Load(PluginMain plugin)
        {
            Plugin = plugin;
            Native = plugin.NativeExtension;
            Hacker = plugin.Hacker;
            if (plugin.PluginSet != null)
            {
                plugin.PluginSet.AllPluginsLoaded += OnAllPluginsLoaded;
            }

            PluginLog.Enabled = Config.LogFile;
            if (PluginLog.Enabled)
            {
                PluginLog.Reset();
                PluginLog.Write($"Load: dir={Config.PluginDir}, native={(Native != null)}, hacker={(Hacker != null)}");
            }

            SoundManager.Initialize();

            if (Config.Debug)
            {
                // WinForms 必须运行在 STA 线程上，否则创建窗口会抛异常并拖垮游戏进程
                var debugThread = new Thread(() =>
                {
                    try
                    {
                        debugWindow = new DebugWindow();
                        Application.Run(debugWindow);
                    }
                    catch (Exception ex)
                    {
                        PluginLog.Exception("DebugWindow", ex);
                    }
                })
                {
                    IsBackground = true,
                    Name = "Urbalis888.DebugWindow",
                };
                debugThread.SetApartmentState(ApartmentState.STA);
                debugThread.Start();
            }

            if (Native != null)
            {
                Native.Opened += OnNativeOpened;
                Native.VehicleSpecLoaded += OnVehicleSpecLoaded;
                Native.Started += OnStarted;
                Native.Closed += OnClosed;
                Native.DoorOpened += OnDoorOpened;
                Native.DoorClosed += OnDoorClosed;
                Native.HornBlown += OnHornBlown;
                Native.SignalUpdated += OnSignalUpdated;
                Native.BeaconPassed += OnBeaconPassed;
            }
            else
            {
                Log("BveEx.Extensions.Native 不可用，面板与车辆状态将无法读取。");
            }

            if (Hacker != null)
            {
                Hacker.ScenarioCreated += OnScenarioCreated;
                Hacker.ScenarioClosed += OnScenarioClosed;
            }

            // BveEX 的 AtsKeys 在插件构造时即可用；不依赖可能已经错过的 Native.Opened
            SubscribeKeys();
            SubscribeSystemKeys();
        }

        internal static void DisposePlugin()
        {
            if (Plugin?.PluginSet != null)
            {
                Plugin.PluginSet.AllPluginsLoaded -= OnAllPluginsLoaded;
            }
            mapPlugin = null;
            MapPluginAvailable = false;
            AtcBypassActive = false;
            if (Native != null)
            {
                Native.Opened -= OnNativeOpened;
                Native.VehicleSpecLoaded -= OnVehicleSpecLoaded;
                Native.Started -= OnStarted;
                Native.Closed -= OnClosed;
                Native.DoorOpened -= OnDoorOpened;
                Native.DoorClosed -= OnDoorClosed;
                Native.HornBlown -= OnHornBlown;
                Native.SignalUpdated -= OnSignalUpdated;
                Native.BeaconPassed -= OnBeaconPassed;
                UnsubscribeKeys();
                Native = null;
            }

            if (Hacker != null)
            {
            Hacker.ScenarioCreated -= OnScenarioCreated;
            Hacker.ScenarioClosed -= OnScenarioClosed;
            UnsubscribeSystemKeys();
            Hacker = null;
            }

            DisposeScreen();
            SoundManager.Dispose();

            if (debugWindow != null)
            {
                try { debugWindow.Close(); } catch { /* 关闭调试窗口失败不影响卸载 */ }
                debugWindow = null;
            }

            Messages.Clear();
            debugMessages.Clear();
            debugSpeedHistory.Clear();
            Scenario = null;
            Plugin = null;
        }

        // ───────────────────────────── BVE 事件 ─────────────────────────────

        private static void OnAllPluginsLoaded(object sender, EventArgs e)
        {
            mapPlugin = null;
            MapPluginAvailable = false;
            try
            {
                var plugins = Plugin?.PluginSet;
                if (plugins == null) return;
                foreach (var pair in plugins.MapPlugins)
                {
                    if (pair.Value is MapPlugin mp)
                    {
                        mapPlugin = mp;
                        MapPluginAvailable = true;
                        break;
                    }
                }
                PluginLog.Write($"MapPlugin: available={MapPluginAvailable}");
            }
            catch (Exception ex)
            {
                PluginLog.Exception("OnAllPluginsLoaded", ex);
            }
        }

        /// <summary>
        /// ATS プラグイン相当の機能が使えるようになった直後に呼ばれる。
        /// <see cref="INative.AtsKeys"/> はシナリオ実行中しか取得できないため、ここで購読する。
        /// </summary>
        private static void OnNativeOpened(object sender, EventArgs e)
        {
            SubscribeKeys();
            SubscribeSystemKeys();
        }

        private static void SubscribeKeys()
        {
            UnsubscribeKeys();
            var keys = Native?.AtsKeys;
            if (keys == null) return;
            keys.AnyKeyPressed += OnAnyKeyPressed;
            keys.AnyKeyReleased += OnAnyKeyReleased;
        }

        private static void UnsubscribeKeys()
        {
            var keys = Native?.AtsKeys;
            if (keys == null) return;
            keys.AnyKeyPressed -= OnAnyKeyPressed;
            keys.AnyKeyReleased -= OnAnyKeyReleased;
        }

        /// <summary>
        /// ATC 重启/旁路使用系统键盘按键（Windows Forms Keys），不占用 BVE ATS 键。
        /// 事件只置请求标志，由 Tick 结合当前场景时间消费，避免在 BVE 消息线程直接改状态。
        /// </summary>
        private static void SubscribeSystemKeys()
        {
            var form = Hacker?.MainFormSource;
            if (form == null) return;
            if (ReferenceEquals(systemKeyForm, form)) return;
            UnsubscribeSystemKeys();
            systemKeyForm = form;
            form.KeyDown += OnSystemKeyDown;
            form.KeyUp += OnSystemKeyUp;
        }

        private static void UnsubscribeSystemKeys()
        {
            if (systemKeyForm == null) return;
            try
            {
                systemKeyForm.KeyDown -= OnSystemKeyDown;
                systemKeyForm.KeyUp -= OnSystemKeyUp;
            }
            catch { }
            systemKeyForm = null;
        }

        private static void OnSystemKeyDown(object sender, KeyEventArgs e)
        {
            if (Config.AtcRestartKey != Keys.None && e.KeyCode == Config.AtcRestartKey)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                if (atcRestartKeyHeld) return;
                atcRestartKeyHeld = true;
                atcRestartRequested = true;
                Log("ATC重启: 系统键按下");
            }
            else if (Config.AtcBypassKey != Keys.None && e.KeyCode == Config.AtcBypassKey)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                if (atcBypassKeyHeld) return;
                atcBypassKeyHeld = true;
                atcBypassToggleRequested = true;
                Log("ATC旁路: 系统键按下");
            }
        }

        private static void OnSystemKeyUp(object sender, KeyEventArgs e)
        {
            if (Config.AtcRestartKey != Keys.None && e.KeyCode == Config.AtcRestartKey)
            {
                atcRestartKeyHeld = false;
                e.Handled = true;
            }
            else if (Config.AtcBypassKey != Keys.None && e.KeyCode == Config.AtcBypassKey)
            {
                atcBypassKeyHeld = false;
                e.Handled = true;
            }
        }

        private static void OnVehicleSpecLoaded(object sender, EventArgs e)
        {
            var spec = Native?.VehicleSpec;
            if (spec == null) return;
            vehicleSpec = spec;
        }

        private static void OnStarted(object sender, StartedEventArgs e)
        {
            // 首次场景启动时 OnStarted 先于 ScenarioCreated；ScenarioCreated 之后
            // 再次收到 Started 就是 BVE 跳站（或重新初始化）。
            bool isJump = scenarioReadyForJumpDetection;
            // 对应旧 ATS 插件的 Initialize(int brake)
            ResetState();
            memoryLocalizationJumpPending = isJump;
            atoInitScenarioIsJump = isJump;
            if (isJump)
            {
                // 初始手柄是否 N+EB 由 OnStarted 传入的初始制动位置决定。
                atoInitInitialHandlesNeb = e.DefaultBrakePosition == BrakePosition.Emergency;
                jumpInitDirectCompleted = !atoInitInitialHandlesNeb;
                PluginLog.Write($"BVE跳站: 初始制动={e.DefaultBrakePosition}, "
                    + $"初始N+EB={atoInitInitialHandlesNeb}, "
                    + $"ATC初始化直接完成={jumpInitDirectCompleted}");
            }
            else
            {
                atoInitInitialHandlesNeb = e.DefaultBrakePosition == BrakePosition.Emergency;
                PluginLog.Write($"ATC初始化: 场景启动 初始制动={e.DefaultBrakePosition}, "
                    + $"初始N+EB={atoInitInitialHandlesNeb}");
            }
            // Native.Opened 可能在插件 Load 之前已经触发过，这里再订阅一次确保 ATS 按键可用
            SubscribeKeys();

            // 每节车厢的车门关闭请求（原 TR.BVEConductorChecker 的替代）
            ScreenHost?.OnScenarioStarted();
        }

        private static void OnClosed(object sender, EventArgs e)
        {
            UnsubscribeKeys();

        }

        private static void OnDoorOpened(object sender, EventArgs e)
        {
            doorOpen = true;
            doorOpenTime = time;
        }

        private static void OnDoorClosed(object sender, EventArgs e)
        {
            doorOpen = false;
            doorCloseTime = time;
        }

        private static void OnHornBlown(object sender, HornBlownEventArgs e)
        {
            HornBlow((int)e.HornType);
        }

        private static void OnSignalUpdated(object sender, SignalUpdatedEventArgs e)
        {
            SetSignal(e.SignalIndex);
        }

        private static void OnBeaconPassed(object sender, BeaconPassedEventArgs e)
        {
            SetBeaconData(e);
        }

        private static void OnAnyKeyPressed(object sender, AtsKeyEventArgs e)
        {
            KeyDown(e.KeyName);
        }

        private static void OnAnyKeyReleased(object sender, AtsKeyEventArgs e)
        {
            KeyUp(e.KeyName);
        }

        private static void OnScenarioCreated(ScenarioCreatedEventArgs e)
        {
            Scenario = e.Scenario;
            SubscribeSystemKeys();
            UrbalisState.AtcState = AtcOperatingState.Normal;
            atcRestartRequestTime = -1;
            atcRestartStartTime = -1;
            atcRestartRequested = false;
            atcBypassToggleRequested = false;
            atcRestartFromHold = false;
            atcRestartKeyHeld = false;
            atcBypassKeyHeld = false;
            AtcBypassActive = false;
            ResetMemoryLocalizationSession();
            localised = false;
            modeAvailableMessageShown = false;
            scenarioDate = DateTime.MinValue;
            scenarioDateInitialized = false;
            lastTimeOfDayForDate = -1;
            atoInitTestTriggered = false;
            atoInitFirstActivationHandled = false;
            atoInitTestCompleted = false;
            atoInitDirectStartPending = false;
            atoInitDirectSuccessPending = false;
            atoInitBlockedByAtb = false;
            cmAmPromptAfterOffPending = false;
            cmAmPromptAfterOffSeenOff = false;
            atoInitSuccessShown = false;
            atoInitTestStartTime = 0;
            scenarioReadyForJumpDetection = true;
            jumpInitDirectCompleted = false;
            jumpInitDirectSuccessPending = false;
            autoDoorOpenStopPosition = double.NaN;
            autoDoorOpenHandled = false;
            autoDoorOpenZeroSpeedSince = -1;
            lastAutoTurnbackAvailable = false;
            atbCompletedStandby = false;
            atbArrivalEmergencyBrake = false;
            atbActivationEbFlashStartTime = -1;
            atbActivationRequestTime = -1;
            atbActivationInitStarted = false;
            driverEbRequested = false;
            manualEbRequested = false;
            otherPluginEbRequested = false;
            manualEbLatched = false;

            PluginLog.Write($"===== ScenarioCreated {DateTime.Now:yyyy-MM-dd HH:mm:ss} =====");

            try
            {
                ScreenHost?.Dispose();
                ScreenHost = new ScreenHost(Hacker);
                ScreenHost.Initialize(e.Scenario);
                PluginLog.Write("ScreenHost initialized");
            }
            catch (Exception ex)
            {
                PluginLog.Exception("ScreenHost", ex);
                Log("屏幕后端初始化失败: " + ex);
                ScreenHost?.Dispose();
                ScreenHost = null;
            }
        }

        private static void OnScenarioClosed(EventArgs e)
        {
            DisposeScreen();
            SoundManager.ResetScenarioState();
            scenarioReadyForJumpDetection = false;
            Scenario = null;
        }

        private static void DisposeScreen()
        {
            try { ScreenHost?.Dispose(); } catch (Exception ex) { Log("屏幕后端释放失败: " + ex); }
            ScreenHost = null;
        }

        private static void ResetState()
        {
            ResetMemoryLocalizationSession();
            a1Down = b1Down = rmKeyDown = bmKeyDown = doorModeKeyDown = atbKeyDown = false;
            atcRestartKeyHeld = false;
            atcBypassKeyHeld = false;
            atcRestartRequested = false;
            atcBypassToggleRequested = false;
            atcRestartFromHold = false;
            atcRestartRequestTime = -1;
            atcRestartStartTime = -1;
            AtcBypassActive = false;
            time = 0;
            doorOpenTime = 0;
            doorCloseTime = 0;
            doorOpen = false;
            location = -114514;
            nowSpeed = 0;
            nowNextStationNumber = 0;
            msgpos = 2;
            BaliseCount = 0;
            deviceCapability = DeviceCapability.Full;
            doorMode = DoorMode.MM;
            driveMode = DrivingMode.CM;
            signalMode = OperationLevel.CBTC;
            localised = false;

            upbuttonClickable = false;
            downbuttonClickable = false;
            RMstatus = false;
            RMsel = false;
            PanelRMOutput = 0;
            PanelATOOutput = 0;
            PanelCBTCOutput = 0;
            PanelATBOutput = 0;
            PanelAtcRestartOutput = 0;
            PanelAtcBypassOutput = 0;
            Touch = false;
            destination = 0;
            trainNumber = 0;
            CrewID.Clear();
            lastCrewID.Clear();
            debugSpeedHistory.Clear();

            lastAcc = 0;
            lastSpeed = 0;
            lastlocation = 0;
            lastJudgeTime = 0;
            MsglastShowTime = 0;
            lastCbtcTickLocation = double.NaN;
            cbtcTouchedTerritories.Clear();
            PendingClickX = int.MinValue;
            PendingClickY = int.MinValue;
            ClearPressed();
            RecordHoverMiss();
            trackLimit.Reset();

            lastDrawTime = 0;
            movementEndpoint = SpeedLimit.inf;
            nextLimit = null;
            modeAvailableMessageShown = false;
            jumpInitDirectCompleted = false;
            jumpInitDirectSuccessPending = false;
            // BVE 跳站会触发 Started（对应旧 ATS 的 Initialize）；重新允许显示
            // ATC 初始化测试，避免跳站后消息列表为空、DMI 没有初始化显示。
            atoInitTestTriggered = false;
            atoInitSuccessShown = false;
            atoInitTestStartTime = 0;
            atoInitFirstActivationHandled = false;
            atoInitTestCompleted = false;
            atoInitDirectStartPending = false;
            atoInitDirectSuccessPending = false;
            atoInitBlockedByAtb = false;
            cmAmPromptAfterOffPending = false;
            cmAmPromptAfterOffSeenOff = false;
            atoInitInitialHandlesNeb = false;
            atoInitScenarioIsJump = false;
            reverseStartLocation = Config.LessInf;

            ebState = EbState.None;
            localised = false;
            wheelslip = false;
            BMStopPoint = -1;
            BMProtectionPoint = -1;
            BMMainStopPoint = -1;
            BMMainProtectionPoint = -1;
            BMFillStopPoint = -1;
            BMFillProtectionPoint = -1;
            BMMainSignalLocation = -1;
            BMFillSignalLocation = -1;
            BMSignalLocation = -1;
            BMMainValid = false;
            BMFillValid = false;
            BMSignalOverrun = false;
            // 恢复全局无限速对象，避免共享对象被改写后残留到下一次运行。
            SpeedLimit.inf.Limit = Config.LessInf;
            SpeedLimit.inf.Location = Config.LessInf;
            stoppingEndpoint = SpeedLimit.inf;
            CREWIDsel = false;
            MenuOpen = false;
            MenuPage = 0;
            BMsel = false;
        BMselStartTime = 0;
        BMstatus = false;
        BMforced = false;
        BMPreselectedInRm = false;
        tractionInterlock = false;
            waysideInitialLevelApplied = false;
            cabOffScreenWakeStart = -1;
            reverseOverrunLatched = false;
            atbCompletedStandby = false;
            atbArrivalEmergencyBrake = false;
            atbActivationEbFlashStartTime = -1;
            atbActivationRequestTime = -1;
            atbActivationInitStarted = false;
            driverEbRequested = false;
            manualEbRequested = false;
            otherPluginEbRequested = false;
            manualEbLatched = false;
        autoDoorOpenStopPosition = double.NaN;
        autoDoorOpenHandled = false;
        autoDoorOpenZeroSpeedSince = -1;
        lastAutoTurnbackAvailable = false;
        communicationBmLossFallback = false;
        bmHeadIdentificationPending = false;
        bmHeadIdentificationSignalLocation = double.NaN;
        lock (pendingAtsSoundLock) pendingAtsSounds.Clear();
            atoEngaged = false;
            atoWasMoving = false;
            atoStopHold = false;
            lastAtoControllingLogged = false;
            lastAtoHoldBrakeLogged = false;
            lastDepartureIndicationLogged = DepartureIndicationState.None;
            tractionCutoff = false;
            ebAccelLastSpeed = 0;
            ebAccelLastTime = 0;
            ebMeasuredAccel = 0;
            wheelSlipModerate = false;

            Messages.Clear();
            debugMessages.Clear();

            UrbalisState.Reset();
            mapPlugin?.ResetTransientState();
            StationManager.ResetScenarioState();
            SoundManager.ResetScenarioState();
            ATO.ResetCache();
            FixIncompatibleModes();
        }

        /// <summary>
        /// 复位记忆定位会话锁存。场景创建与 BVE 跳站（Started）都会调用，
        /// 确保跳站到普通站不会沿用库内会话，跳站到记忆定位站则重新等待确认。
        /// </summary>
        private static void ResetMemoryLocalizationSession()
        {
            memoryLocalizationActive = false;
            memoryLocalizationInitialized = false;
            memoryLocalizationJumpPending = false;
            memoryLocalizationQuickInitialized = false;
            memoryLocalizationEnteredRouteBlockZone = false;
            memoryLocalizationBmHoldLogged = false;
            memoryLocalizationHiddenLogged = false;
            // 跳站/复位时同步清除显示状态，避免旧会话的 L 图标残留。
            UrbalisState.MemoryLocalization = MemoryLocalizationState.None;
            UrbalisState.MemoryLocalizationVisible = false;
        }

        /// <summary>
        /// ATC 重启开始/旁路进入与恢复时使用的 ATC 运行态复位（不重置场景时间、位置、亮度、音量、
        /// 站台物理状态或完整 StationManager，也不同于整场景 ResetState）。
        /// 清定位/识别/轨旁会话/ATC 初始化/EB/ATO/手柄锁存，使恢复后必须重新做定位初始化。
        /// 记忆定位仅在当前位于 memoryLocalization 起始站时重新开启会话；主线走普通 FB 定位。
        /// </summary>
        internal static void ResetAtcForReinitialization(bool clearMessages)
        {
            // 定位、记忆定位会话与轨旁识别
            localised = false;
            BaliseCount = 0;
            lastCbtcTickLocation = double.NaN;
            cbtcTouchedTerritories.Clear();
            ResetMemoryLocalizationSession();
            if (mapPlugin != null && mapPlugin.StartMemoryLocalization
                && mapPlugin.WaysideStationMemoryLocalization)
            {
                // 起点仍在记忆定位站：下一正常帧重新进入 Pending，等待 96804/96805 或 FB 重新定位。
                memoryLocalizationInitialized = false;
            }
            else
            {
                // 正线/非记忆站：不重放 96804/96805，按普通 FB 定位 + 头部识别恢复。
                memoryLocalizationInitialized = true;
            }
            waysideInitialLevelApplied = false;
            bmHeadIdentificationPending = false;
            bmHeadIdentificationSignalLocation = double.NaN;
            BMSignalOverrun = false;
            communicationBmLossFallback = false;
            BMStopPoint = -1;
            BMProtectionPoint = -1;
            BMMainStopPoint = -1;
            BMMainProtectionPoint = -1;
            BMFillStopPoint = -1;
            BMFillProtectionPoint = -1;
            BMMainSignalLocation = -1;
            BMFillSignalLocation = -1;
            BMSignalLocation = -1;
            BMMainValid = false;
            BMFillValid = false;
            BMstatus = false;
            BMforced = false;
            BMPreselectedInRm = false;
            BMsel = false;
            BMselStartTime = 0;
            RMstatus = false;
            RMsel = false;
            movementEndpoint = SpeedLimit.inf;
            stoppingEndpoint = SpeedLimit.inf;
            nextLimit = null;
            trackLimit.Reset();

            // 默认恢复上电状态：CM-CBTC、未定位，由司机按 RM/IXL 去重新定位；不保留旧级别/预选。
            signalMode = OperationLevel.CBTC;
            driveMode = DrivingMode.CM;
            autoDoorOpenStopPosition = double.NaN;
            autoDoorOpenHandled = false;
            autoDoorOpenZeroSpeedSince = -1;
            lastAutoTurnbackAvailable = false;
            atbCompletedStandby = false;
            atbArrivalEmergencyBrake = false;
            atbActivationEbFlashStartTime = -1;
            atbActivationRequestTime = -1;
            atbActivationInitStarted = false;

            // ATO / EB / 牵引与换向锁存
            atoEngaged = false;
            atoWasMoving = false;
            atoStopHold = false;
            lastAtoControllingLogged = false;
            lastAtoHoldBrakeLogged = false;
            lastDepartureIndicationLogged = DepartureIndicationState.None;
            ATO.ResetCache();
            ebState = EbState.None;
            manualEbLatched = false;
            reverseOverrunLatched = false;
            tractionInterlock = false;
            tractionCutoff = false;
            wheelSlipModerate = false;
            wheelslip = false;
            lastAcc = 0;
            lastSpeed = 0;
            lastlocation = 0;
            lastJudgeTime = 0;
            ebAccelLastSpeed = 0;
            ebAccelLastTime = 0;
            ebMeasuredAccel = 0;
            reverseStartLocation = Config.LessInf;
            driverEbRequested = false;
            manualEbRequested = false;
            otherPluginEbRequested = false;

            // 重新执行 ATC 初始化测试与定位初始化
            atoInitTestTriggered = false;
            atoInitSuccessShown = false;
            atoInitTestCompleted = false;
            atoInitTestStartTime = 0;
            atoInitFirstActivationHandled = false;
            atoInitDirectStartPending = false;
            atoInitDirectSuccessPending = false;
            atoInitBlockedByAtb = false;
            atoInitSuccessJustShown = false;
            atoInitInitialHandlesNeb = true;
            atoInitScenarioIsJump = false;
            jumpInitDirectCompleted = false;
            jumpInitDirectSuccessPending = false;
            modeAvailableMessageShown = false;
            cmAmPromptAfterOffPending = false;
            cmAmPromptAfterOffSeenOff = false;

            // 对话框/触控/消息
            MenuOpen = false;
            MenuPage = 0;
            CREWIDsel = false;
            CrewID = new List<int>(lastCrewID);
            UrbalisState.Overlay = ScreenOverlay.None;
            Touch = false;
            upbuttonClickable = false;
            downbuttonClickable = false;
            ClearPressed();
            if (clearMessages)
            {
                Messages.Clear();
                msgpos = 2;
                MsglastShowTime = 0;
            }

            // 显示模型（保留亮度/音量/心跳/AtcState，由调用方设置）
            UrbalisState.Level = OperationLevel.CBTC;
            UrbalisState.Driving = DrivingMode.CM;
            UrbalisState.Door = doorMode;
            UrbalisState.Localised = false;
            UrbalisState.RadioAvailable = false;
            UrbalisState.RadioFailure = false;
            UrbalisState.TrainIdentified = false;
            UrbalisState.IdentityAvailable = false;
            UrbalisState.CmAmAvailable = false;
            UrbalisState.LocalisedMovementAuthorityValid = false;
            UrbalisState.CommunicationBm = false;
            UrbalisState.BMRequestPending = false;
            UrbalisState.BMForced = false;
            UrbalisState.BMActive = false;
            UrbalisState.MovementAuthorityEnd = Config.LessInf;
            UrbalisState.EnforceBM = EnforceBMMode.AM_CBTC;
            UrbalisState.EnforceBMRequested = EnforceBMMode.None;
            UrbalisState.EnforceBMDisplay = EnforceBMMode.AM_CBTC;
            UrbalisState.EnforceBMRed = false;
            UrbalisState.ShowTargetInfo = false;
            UrbalisState.TargetSpeedKmh = 0;
            UrbalisState.TargetDistanceM = 0;
            UrbalisState.TargetDistanceBar = 0;
            UrbalisState.TargetDistanceColor = UrbalisState.DistanceGreen;
            UrbalisState.HmiPage = 0;
            UrbalisState.EbLevel = EbLevelState.None;
            UrbalisState.ATOActive = false;
            UrbalisState.ATOState = ATOControlState.NotActive;
            UrbalisState.DoorRelease = DoorReleaseState.Closed;
            UrbalisState.StopWindow = StopWindowState.None;
            UrbalisState.DepartureIndication = DepartureIndicationState.None;
            UrbalisState.RecommendSpeedKmh = -1;
            UrbalisState.EbPatternSpeedKmh = -1;
            UrbalisState.EbState = 4;
            UrbalisState.SpecialState = SpecialStateKind.Normal;
            UrbalisState.AckBlink = false;
            UrbalisState.MessageIndex0 = 0;
            UrbalisState.MessageIndex1 = 0;
            UrbalisState.MessageIndex2 = 0;
            UrbalisState.NewMessageFlag = 0;
            UrbalisState.AutoTurnbackAvailable = false;
            UrbalisState.AtbActive = false;
            UrbalisState.AtbEndChange = false;
            UrbalisState.PlatformDoorOpen = false;
            UrbalisState.CabActive = false;
            UrbalisState.RMRMode = false;
            UrbalisState.OffMode = false;
            UrbalisState.Overlay = ScreenOverlay.None;
            UrbalisState.SignalOpen = false;
            UrbalisState.MemoryLocalization = MemoryLocalizationState.None;
            UrbalisState.MemoryLocalizationVisible = false;

            VehicleInterface.ResetOutputs();
            StationManager.ResetScenarioState();
            mapPlugin?.ClearAtbSignalTransient();
            mapPlugin?.ResetTransientState();
            lastDrawTime = 0;
        }

        // ───────────────────────────── 触控 ─────────────────────────────

        /// <summary>
        /// 由渲染后端在检测到屏幕被点按后调用，坐标已换算到 DMI 的像素坐标系（800×600）。
        /// 事件来自 BVE 主窗体的消息循环，因此先缓存，在下一次 Tick 里处理。
        /// </summary>
        public static void QueueScreenClick(int x, int y)
        {
            lock (ClickLock)
            {
                PendingClickX = x;
                PendingClickY = y;
            }
        }

        private static void DrainScreenClick()
        {
            int x, y;
            lock (ClickLock)
            {
                if (PendingClickX == int.MinValue) return;
                x = PendingClickX;
                y = PendingClickY;
                PendingClickX = int.MinValue;
            }

            OnScreenClick(x, y);
        }

        /// <summary>
        /// DMI 上的点按命中判定。渲染器按文档版面网格（530×592）绘制，
        /// 这里先把画面像素换算回该网格，再按网格坐标判定。
        /// </summary>
        // ── 按钮按下状态（供绘制层显示按下效果） ──────────────────────
        public static class ButtonIds
        {
        public const int None = 0, Crew = 1, Menu = 2, Up = 3, Down = 4, BMForce = 5, BMNormal = 6;
        public const int Speaker = 7, Brightness = 8;
        public const int OverlayClose = 9, OverlayMinus = 10, OverlayPlus = 11, LightAuto = 12;
        public const int MenuEntryBase = 100;
        public const int CrewKeyBase = 200;
        public const int CrewClear = 300;
        }

        private static readonly bool[] ButtonEnabled = { true, true, true, true, true, true, true };

        /// <summary>设置按钮可用状态（不可用时绘制为禁用配色且不响应）。</summary>
        public static void SetEnabled(int id, bool enabled)
        {
            if (id > 0 && id < ButtonEnabled.Length) ButtonEnabled[id] = enabled;
        }

        public static bool IsEnabled(int id) =>
            id > 0 && id < ButtonEnabled.Length && ButtonEnabled[id];
        // ── 调试：鼠标悬停命中点（十字准星用） ──────────────────────────
        /// <summary>最近一次鼠标命中的纹理坐标（调试准星用）。</summary>
        public static float HoverX { get; private set; }
        public static float HoverY { get; private set; }
        public static bool HoverValid { get; private set; }
        public static long HoverTick { get; private set; }

        public static void RecordHover(int texX, int texY)
        {
            ConvertScreenToDmi(ref texX, ref texY);
            HoverX = texX;
            HoverY = texY;
            HoverValid = true;
            HoverTick = Environment.TickCount;
        }

        public static void RecordHoverMiss()
        {
            HoverValid = false;
            HoverTick = Environment.TickCount;
        }

        /// <summary>命中点是否仍然值得显示（1.5 秒内的悬停）。</summary>
        public static bool ShowHover =>
            HoverValid && unchecked(Environment.TickCount - (int)HoverTick) < 1500;
        private static int pressedButton;
        private static long pressedAt;

        public static void MarkPressed(int id)
        {
            pressedButton = id;
            pressedAt = Environment.TickCount;
        }

        /// <summary>
        /// 是否处于按下状态。直接跟随物理鼠标左键：
        /// 即使 MouseUp 事件丢失，只要松开鼠标就会自动恢复弹起，不会卡住。
        /// </summary>
        public static bool IsPressed(int id)
        {
            if (pressedButton != id) return false;
            if ((Control.MouseButtons & MouseButtons.Left) == 0)
            {
                pressedButton = ButtonIds.None;
                return false;
            }

            return true;
        }
        /// <summary>鼠标松开时调用：立即回到弹起状态。</summary>
        public static void ClearPressed()
        {
            pressedButton = ButtonIds.None;
        }

        /// <summary>鼠标按下时调用：命中按钮则立即进入按下视觉状态。</summary>
        public static void QueueScreenPress(int x, int y)
        {
            ConvertScreenToDmi(ref x, ref y);
            var id = HitTestButton(x, y);
            if (id != ButtonIds.None) MarkPressed(id);
        }

        private static int HitTestButton(int x, int y)
        {
            if (MenuOpen)
            {
                var entries = DmiLayout.MenuEntries(MenuPage);
                for (var i = 0; i < entries.Length; i++)
                {
                    if (DmiLayout.MenuButtonRect(i, entries.Length).Contains(x, y))
                    {
                        return ButtonIds.MenuEntryBase + i;
                    }
                }
                return ButtonIds.None;
            }

            if (CREWIDsel && UrbalisState.CabActive)
            {
                if (DmiLayout.CrewClearRect.Contains(x, y)) return ButtonIds.CrewClear;
                for (var i = 0; i < DmiLayout.CrewKeyLabels.Length; i++)
                {
                    if (DmiLayout.CrewKeyRect(i).Contains(x, y)) return ButtonIds.CrewKeyBase + i;
                }
                return ButtonIds.None;
            }

            if (BMsel)
            {
                if (DmiLayout.BMForceRect.Contains(x, y)) return ButtonIds.BMForce;
                if (DmiLayout.BMNormalRect.Contains(x, y)) return ButtonIds.BMNormal;
                return ButtonIds.None;
            }

            if (UrbalisState.Overlay != ScreenOverlay.None)
            {
                if (DmiLayout.OverlayCloseRect.Contains(x, y)) return ButtonIds.OverlayClose;
                if (DmiLayout.OverlayMinusRect.Contains(x, y)) return ButtonIds.OverlayMinus;
                if (DmiLayout.OverlayPlusRect.Contains(x, y)) return ButtonIds.OverlayPlus;
                if (UrbalisState.Overlay == ScreenOverlay.Brightness
                    && DmiLayout.OverlayAutoRect.Contains(x, y)) return ButtonIds.LightAuto;
                return ButtonIds.None;
            }

            if (UrbalisState.CabActive && DmiLayout.CrewButtonRect.Contains(x, y)) return ButtonIds.Crew;
            if (DmiLayout.MenuButtonRectMain.Contains(x, y)) return ButtonIds.Menu;
            if (DmiLayout.UpButtonRect.Contains(x, y)) return ButtonIds.Up;
            if (DmiLayout.DownButtonRect.Contains(x, y)) return ButtonIds.Down;
            if (DmiLayout.SpeakerButtonRect.Contains(x, y)) return ButtonIds.Speaker;
            if (DmiLayout.BrightnessButtonRect.Contains(x, y)) return ButtonIds.Brightness;
            return ButtonIds.None;
        }
        private static void OnScreenClick(int x, int y)
        {
            if (UrbalisState.AtcState == AtcOperatingState.Restarting)
                return;

            var wasStandby = IsCabScreenStandby();
            if (wasStandby)
            {
                WakeCabOffScreen();
                return;
            }

            // RestartStandby 兜底待激活状态：点屏只唤醒/延长页面显示（caboffwakeseconds），
            // 到期自动回屏保；唤醒期间仍不响应任何功能按钮。正常重启完成已直接回 Normal。
            if (UrbalisState.AtcState == AtcOperatingState.RestartStandby)
            {
                WakeCabOffScreen();
                return;
            }

            if (!UrbalisState.CabActive)
            {
                WakeCabOffScreen();
            }

            // 渲染器把原版 800×600 版面缩放到 16:9 纹理，这里换算回版面坐标
            ConvertScreenToDmi(ref x, ref y);

            // OFF 模式下物理 ATS 按键不响应，但 DMI 触摸屏按钮仍需可用。

            if (MenuOpen)
            {
                HandleMenuClick(x, y);
                return;
            }

            if (BMsel)
            {
                if (DmiLayout.BMForceRect.Contains(x, y))
                {
                    MarkPressed(ButtonIds.BMForce);
                    Touch = true;
                    BMstatus = true;
                    BMforced = true;
                    // 已处于 RM-IXL 时，模式选择只记录预选，不改变当前 IXL 级别。
                    if (signalMode > OperationLevel.IXL)
                    {
                        signalMode = OperationLevel.BM;
                        RMstatus = false;
                        BMPreselectedInRm = false;
                    }
                    else BMPreselectedInRm = true;
                    FixIncompatibleModes();
                    BMsel = false;
                    // 强制 BM 不参与下一次头部识别的 CBTC 自动升级门控。
                    bmHeadIdentificationPending = false;
                    bmHeadIdentificationSignalLocation = double.NaN;
                }
                else if (DmiLayout.BMNormalRect.Contains(x, y))
                {
                    MarkPressed(ButtonIds.BMNormal);
                    Touch = true;
                    BMstatus = true;
                    BMforced = false;
                    if (signalMode > OperationLevel.IXL)
                    {
                        signalMode = OperationLevel.BM;
                        RMstatus = false;
                        BMPreselectedInRm = false;
                    }
                    else BMPreselectedInRm = true;
                    FixIncompatibleModes();
                    BMsel = false;
                }
            }
            else if (CREWIDsel)
            {
                HandleCrewClick(x, y);
            }
            else if (UrbalisState.Overlay != ScreenOverlay.None)
            {
                HandleOverlayClick(x, y);
            }
            else
            {
                // 消息翻页按钮
                if (DmiLayout.UpButtonRect.Contains(x, y))
                {
                    MarkPressed(ButtonIds.Up);
                    if (upbuttonClickable) Touch = true;
                    msgpos += 1;
                }
                else if (DmiLayout.DownButtonRect.Contains(x, y))
                {
                    MarkPressed(ButtonIds.Down);
                    if (downbuttonClickable) Touch = true;
                    msgpos -= 1;
                }
                // 菜单按钮
                else if (DmiLayout.MenuButtonRectMain.Contains(x, y))
                {
                    MarkPressed(ButtonIds.Menu);
                    if (UrbalisState.AtcState == AtcOperatingState.Normal
                        && (UrbalisState.Driving == DrivingMode.RM || UrbalisState.OffMode))
                    {
                        MenuOpen = !MenuOpen;
                        MenuPage = 0;
                        Touch = true;
                    }
                }
                else if (DmiLayout.SpeakerButtonRect.Contains(x, y))
                {
                    MarkPressed(ButtonIds.Speaker);
                    UrbalisState.Overlay = UrbalisState.Overlay == ScreenOverlay.Volume
                        ? ScreenOverlay.None : ScreenOverlay.Volume;
                    Touch = true;
                }
                else if (DmiLayout.BrightnessButtonRect.Contains(x, y))
                {
                    MarkPressed(ButtonIds.Brightness);
                    UrbalisState.Overlay = UrbalisState.Overlay == ScreenOverlay.Brightness
                        ? ScreenOverlay.None : ScreenOverlay.Brightness;
                    Touch = true;
                }
                // F 区：强制 / 非强制 BM
                if (UrbalisState.AtcState == AtcOperatingState.Normal
                    && x >= 300 && x <= 450 && y >= 330 && y <= 390 && !(nowSpeed > 0))
                {
                    BMforced = true;
                    BMsel = true;
                    BMselStartTime = time;
                    Touch = true;
                    return;
                }
                if (UrbalisState.AtcState == AtcOperatingState.Normal
                    && x >= 470 && x <= 620 && y >= 330 && y <= 390 && !(nowSpeed > 0))
                {
                    BMforced = false;
                    BMsel = true;
                    BMselStartTime = time;
                    Touch = true;
                    return;
                }

                // T3 工号按钮（右上角）
                else if (UrbalisState.CabActive
                         && !UrbalisState.AtbEndChange && DmiLayout.CrewButtonRect.Contains(x, y))
                {
                    MarkPressed(ButtonIds.Crew);
                    Touch = true;
                    MenuOpen = false;
                    lastCrewID = new List<int>(CrewID);
                    CREWIDsel = true;
                }
            }
        }

        internal static void QueueAtsSound(int index)
        {
            if (index < 0) return;
            lock (pendingAtsSoundLock) pendingAtsSounds.Add(index);
        }

        private static void FlushAtsSounds()
        {
            lock (pendingAtsSoundLock)
            {
                if (pendingAtsSounds.Count == 0) return;
                var sound = Native?.AtsSoundArray;
                if (sound == null) return;
                foreach (var index in pendingAtsSounds)
                {
                    if (index >= 0 && index < sound.Count) sound[index] = 1;
                }
                pendingAtsSounds.Clear();
            }
        }

        /// <summary>驾驶室未激活且未处于点按唤醒时段时，DMI 显示橙字屏保；钥匙激活后 OFF 模式不熄屏。</summary>
        public static bool IsCabScreenStandby()
        {
            if (UrbalisState.AtcRestarting || UrbalisState.AtcBypassed
                || UrbalisState.AtcState == AtcOperatingState.Bypassed) return false;
            if (UrbalisState.AtbActive && !atbCompletedStandby) return false;
            var baseStandby = !UrbalisState.CabActive
                              || atbCompletedStandby
                              || UrbalisState.AtcState == AtcOperatingState.RestartStandby;
            if (!baseStandby) return false;
            if (cabOffScreenWakeStart < 0) return true;
            int duration = Math.Max(0, Config.CabOffWakeSeconds) * 1000;
            return TimeOfDay.ElapsedMs(cabOffScreenWakeStart, time) >= duration;
        }

        /// <summary>屏保状态下点按 DMI，显示正常页面一段时间。</summary>
        public static void WakeCabOffScreen()
        {
            cabOffScreenWakeStart = time;
        }

        private static void HandleOverlayClick(int x, int y)
        {
            Touch = false;
            if (DmiLayout.OverlayCloseRect.Contains(x, y))
            {
                MarkPressed(ButtonIds.OverlayClose);
                Touch = true;
                UrbalisState.Overlay = ScreenOverlay.None;
                return;
            }
            if (DmiLayout.OverlayMinusRect.Contains(x, y))
            {
                MarkPressed(ButtonIds.OverlayMinus);
                Touch = true;
                if (UrbalisState.Overlay == ScreenOverlay.Brightness)
                {
                    UrbalisState.Brightness = Math.Max(10, UrbalisState.Brightness - 10);
                }
                else
                {
                    UrbalisState.Volume = Math.Max(0, UrbalisState.Volume - 10);
                    SoundManager.PlayVolumeFeedback();
                }
                return;
            }
            if (DmiLayout.OverlayPlusRect.Contains(x, y))
            {
                MarkPressed(ButtonIds.OverlayPlus);
                Touch = true;
                if (UrbalisState.Overlay == ScreenOverlay.Brightness)
                {
                    UrbalisState.Brightness = Math.Min(100, UrbalisState.Brightness + 10);
                }
                else
                {
                    UrbalisState.Volume = Math.Min(100, UrbalisState.Volume + 10);
                    SoundManager.PlayVolumeFeedback();
                }
                return;
            }
            if (UrbalisState.Overlay == ScreenOverlay.Brightness
                && DmiLayout.OverlayAutoRect.Contains(x, y))
            {
                // 按一下 Auto：按当前面板亮度一次性映射到合适的 DMI 亮度
                MarkPressed(ButtonIds.LightAuto);
                Touch = true;
                ApplyAutoBrightnessChoice();
                return;
            }
            if (!DmiLayout.OverlayPanelRect.Contains(x, y))
            {
                UrbalisState.Overlay = ScreenOverlay.None;
            }
        }

        private static void HandleMenuClick(int x, int y)
        {
            Touch = false;
            var entries = DmiLayout.MenuEntries(MenuPage);
            for (var i = 0; i < entries.Length; i++)
            {
                if (!DmiLayout.MenuButtonRect(i, entries.Length).Contains(x, y)) continue;

                MarkPressed(ButtonIds.MenuEntryBase + i);
                Touch = true;
                if (entries[i] == "关闭")
                {
                    if (MenuPage == 0) MenuOpen = false;
                    else MenuPage = 0;
                }
                else if (MenuPage == 4 && entries[i] == "确认重启")
                {
                    // DMI 菜单“重启 → 确认重启”作为 ATC 重启的一个确认入口，
                    // 与系统键共用同一请求标志和 5 秒延时状态机。
                    MenuOpen = false;
                    MenuPage = 0;
                    atcRestartRequested = true;
                    Log("ATC重启: DMI菜单确认重启");
                }
                else if (MenuPage == 0)
                {
                    switch (entries[i])
                    {
                        case "语言": MenuPage = 1; break;
                        case "测试": MenuPage = 2; break;
                        case "状态": MenuPage = 5; break;
                        case "设置": MenuPage = 3; break;
                        case "重启": MenuPage = 4; break;
                    }
                }
                return;
            }
        }

        /// <summary>
        /// BM 在关闭信号机主应答器处越界后，记录前方信号机；
        /// 通过该信号机并重新完成头部识别前，不允许升级 CBTC。
        /// </summary>
        private static void ArmBmHeadIdentificationHold(string reason = "BM 越过信号机")
        {
            if (mapPlugin == null) return;
            var nextSignal = mapPlugin.NextSignalLocation;
            if (nextSignal <= -Config.LessInf + 1 || nextSignal >= Config.LessInf - 1) return;
            bmHeadIdentificationPending = true;
            bmHeadIdentificationSignalLocation = nextSignal;
            var message = $"{reason}：等待通过前方信号机 {nextSignal:F1} 并重新完成头部识别";
            Log(message);
            PluginLog.Write(message);
        }

        private static void HandleCrewClick(int x, int y)
        {
            Touch = false;
            if (!UrbalisState.CabActive)
            {
                CREWIDsel = false;
                return;
            }
            if (DmiLayout.CrewClearRect.Contains(x, y))
            {
                MarkPressed(ButtonIds.CrewClear);
                Touch = true;
                CrewID.Clear();
                return;
            }

            for (var i = 0; i < DmiLayout.CrewKeyLabels.Length; i++)
            {
                if (!DmiLayout.CrewKeyRect(i).Contains(x, y)) continue;

                MarkPressed(ButtonIds.CrewKeyBase + i);
                Touch = true;
                var digit = DmiLayout.CrewKeyDigits[i];
                if (digit >= 0)
                {
                    if (CrewID.Count < 4) CrewID.Add(digit);
                }
                else if (digit == -1)
                {
                    CrewID = new List<int>(lastCrewID);
                    CREWIDsel = false;
                }
                else if (digit == -2)
                {
                    if (CrewID.Count > 0) lastCrewID = new List<int>(CrewID);
                    else CrewID = new List<int>(lastCrewID);
                    CREWIDsel = false;
                }
                return;
            }
        }

        // ───────────────────────────── 模式约束 ─────────────────────────────

        /// <summary>
        /// 把信号级别、设备能力、定位状态与驾驶模式整理成互相自洽的组合。
        /// </summary>
        /// <remarks>
        /// Urbalis 没有 TGMT 的「司机预选控制级别」概念：DMI 上那个位置显示的是 BM 的
        /// 强制/非强制状态，而不是预选模式；也不存在「降级需要司机确认」的提示。
        /// 这里只按设备能力、定位和应答器计数推导级别与驾驶模式。
        /// </remarks>
        internal static void FixIncompatibleModes()
        {
            if (BaliseCount >= 2) { localised = true; BaliseCount = 0; }

            if (deviceCapability == DeviceCapability.None) signalMode = OperationLevel.IXL;                   // 没有 Urbalis 设备
            if (deviceCapability == DeviceCapability.BaliseOnly && signalMode > OperationLevel.BM && !UrbalisState.RadioFailure) signalMode = OperationLevel.BM; // 没有无线电 → 只能点式（无线故障流程中保持 CBTC 直到 EB 停车后由司机转 RM）
            if (BMstatus && BMforced && signalMode > OperationLevel.BM) signalMode = OperationLevel.BM;           // 强制 BM 不自动升级
            if (signalMode > OperationLevel.IXL && driveMode == DrivingMode.RM) driveMode = DrivingMode.CM;         // 有信号就至少 CM
            // IXL 只能与 RM 组合（不存在 CM IXL）：级别落入 IXL 时驾驶模式必须是 RM；
            // 从 CBTC/BM 进入 IXL/RM 仍由司机按 RM 按钮触发，进入 RM 后再升级则回到 CM。
            if (signalMode == OperationLevel.IXL && driveMode != DrivingMode.RM
                && driveMode != DrivingMode.EUM) driveMode = DrivingMode.RM;
        }

        private static void ActivateAtb()
        {
            if (UrbalisState.AtbActive) return;
            if (UrbalisState.AtcState != AtcOperatingState.Normal)
            {
                const string message = "ATB 激活失败: ATC 重启/旁路中";
                Log(message);
                PluginLog.Write(message);
                return;
            }
            if (UrbalisState.CabActive || VehicleInterface.KeySwitchOn)
            {
                const string message = "ATB 激活失败: 驾驶室未退激活";
                Log(message);
                PluginLog.Write(message);
                return;
            }
            if (doorOpen || UrbalisState.PlatformDoorOpen)
            {
                const string message = "ATB 激活失败: 车门/站台门未关闭";
                Log(message);
                PluginLog.Write(message);
                return;
            }
            if (!UrbalisState.AutoTurnbackAvailable || signalMode != OperationLevel.CBTC)
            {
                var message = $"ATB 激活失败: 当前不在有效 ATB 范围 (有效={UrbalisState.AutoTurnbackAvailable}, 级别={signalMode})";
                Log(message);
                PluginLog.Write(message);
                return;
            }
            if (!localised)
            {
                const string message = "ATB 激活失败: 尚未定位";
                Log(message);
                PluginLog.Write(message);
                return;
            }
            UrbalisState.AtbActive = true;
            VehicleInterface.AtbActive = true;
            atbCompletedStandby = false;
            atbArrivalEmergencyBrake = false;
            atoEngaged = false;
            atoWasMoving = false;
            atoStopHold = false;
            driveMode = DrivingMode.AM;
            atbActivationEbFlashStartTime = -1;
            atbActivationRequestTime = time;
            atbActivationInitStarted = false;
            // ATB 激活本身不产生 ATC 初始化信息；若此前尚未完成初始化，
            // 则抑制其触发，避免退出 ATB 时误触发初始化测试。
            if (!atoInitSuccessShown) atoInitBlockedByAtb = true;
            modeAvailableMessageShown = true;
            Log("ATB 已激活");
            PluginLog.Write("ATB 已激活");
        }

        private static void DeactivateAtb()
        {
            if (!UrbalisState.AtbActive) return;
            UrbalisState.AtbActive = false;
            VehicleInterface.AtbActive = false;
            atoEngaged = false;
            atoWasMoving = false;
            atoStopHold = false;
            atbCompletedStandby = false;
            atbActivationEbFlashStartTime = -1;
            atbActivationRequestTime = -1;
            atbActivationInitStarted = false;
            mapPlugin?.ClearAtbSignalTransient();
            modeAvailableMessageShown = false;
            if (driveMode == DrivingMode.AM) driveMode = DrivingMode.CM;
            Log("ATB 已退出");
            PluginLog.Write("ATB 已退出");
        }

        private static void CompleteAtbArrival()
        {
            if (!UrbalisState.AtbActive || atbCompletedStandby) return;
            atoEngaged = false;
            atoWasMoving = false;
            atoStopHold = false;
            atbCompletedStandby = true;
            atbArrivalEmergencyBrake = true;
            cabOffScreenWakeStart = -1;
            Log("ATB 已到达虚拟站台，施加紧急制动，DMI 返回屏保");
        }

        // ───────────────────────────── 工具 ─────────────────────────────

        public static int ConvertTime(int human)
        {
            var hrs = human / 10000;
            var min = human / 100 % 100;
            var sec = human % 100;
            return hrs * 3600 + min * 60 + sec;
        }

        private static void ConvertScreenToDmi(ref int x, ref int y)
        {
            var scale = Math.Min(Config.HmiWidth / 800.0, Config.HmiHeight / 600.0);
            if (scale <= 0) return;
            var offsetX = (Config.HmiWidth - 800.0 * scale) / 2.0;
            var offsetY = (Config.HmiHeight - 600.0 * scale) / 2.0;
            x = (int)Math.Round((x - offsetX) / scale);
            y = (int)Math.Round((y - offsetY) / scale);
        }

        /// <summary>玩家列车车长 [m]：完全由插件配置 safety.trainlength 决定，不读取 BVE 车辆参数。</summary>
        internal static double GetTrainLength()
        {
            return Config.TrainLength > 0 ? Config.TrainLength : 160;
        }

        /// <summary>
        /// 列车是否仍占用站台区域。停车点为车头停车位置，站台区域由停车点向后延伸 platformLength；
        /// platformLength 未下发时按列车长度兜底。
        /// </summary>
        internal static bool IsTrainOnPlatform(double head, double tail, double trainLength,
            double stopPosition, double platformLength)
        {
            if (stopPosition <= -Config.LessInf || stopPosition >= Config.LessInf) return false;
            var length = platformLength > 0 ? platformLength : trainLength;
            var platformStart = stopPosition - length;
            return head >= platformStart && tail <= stopPosition;
        }

        public static void Log(string msg)
        {
            if (msg == null) return;
            var t = time / 1000;
            var hrs = t / 3600 % 60;
            var min = t / 60 % 60;
            var sec = t % 60;
            debugMessages.Add(string.Format("{0:D2}:{1:D2}:{2:D2} {3}", hrs, min, sec, msg));
            while (debugMessages.Count > 400) debugMessages.RemoveAt(0);
        }
    }
}
