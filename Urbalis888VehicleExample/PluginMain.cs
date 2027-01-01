using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Windows.Forms;

using BveTypes.ClassWrappers;

using BveEx.PluginHost;
using BveEx.PluginHost.Plugins;
using BveEx.Extensions.ConductorPatch;
using BveEx.Extensions.Native;

using Urbalis888;

namespace Urbalis888.VehicleExample
{
    /// <summary>
    /// 车辆侧接口示例插件。
    /// 键盘操作使用 System.Windows.Forms.Keys（不是 BVE ATS 键），
    /// 通过 Urbalis888.VehicleInterface 与 Urbalis 车辆插件交换状态。
    /// </summary>
    [Plugin(PluginType.VehiclePlugin)]
    public sealed class PluginMain : AssemblyPluginBase
    {
        private readonly ExampleConfig config;
        private readonly IConductorPatchFactory conductorPatchFactory;
        private readonly INative native;
        private readonly AssistantText assistantText;

        private ExampleConductor conductor;
        private ConductorPatch conductorPatch;
        private bool conductorSyncedOnce;
        private int lastBveStationIndex = int.MinValue;
        private int firstChanceIndexExceptionCount;
        private double lastObservedLocation = double.NaN;
        private bool reverserInitialized;
        private ReverserPosition lastReverserPosition;
        private int lastReverserRejectLogMs = -1000;
        private bool lastAtoValid;
        private int lastAtoPowerNotch;
        private int lastAtoBrakeNotch;

        private bool keySwitchOn;
        private bool bypassOn;
        private bool brakeForceReduced;
        private bool previousAutoLeft;
        private bool previousAutoRight;
        private bool previousAutoCloseLeft;
        private bool previousAutoCloseRight;

        private bool keySwitchKeyHeld;
        private bool startedInitialNeb;
        private bool bypassKeyHeld;
        private bool brakeForceReduceKeyHeld;
        private bool leftOpenKeyHeld;
        private bool leftCloseKeyHeld;
        private bool rightOpenKeyHeld;
        private bool rightCloseKeyHeld;
        private bool wasAnyDoorTargetOpen;
        private int doorOpenStartedTimeMs = -1;
        private readonly List<int> pendingAtsSounds = new List<int>();
        private readonly object pendingAtsSoundLock = new object();

        public PluginMain(PluginBuilder builder) : base(builder)
        {
            config = ExampleConfig.Load();
            conductorPatchFactory = Extensions.GetExtension<IConductorPatchFactory>();
            native = Extensions.GetExtension<INative>();
            if (native != null) native.Started += OnStarted;

            BveHacker.ScenarioCreated += OnScenarioCreated;
            BveHacker.ScenarioClosed += OnScenarioClosed;
            AppDomain.CurrentDomain.FirstChanceException += OnFirstChanceException;
            if (BveHacker.MainFormSource != null)
            {
                BveHacker.MainFormSource.KeyDown += OnKeyDown;
                BveHacker.MainFormSource.KeyUp += OnKeyUp;
            }

            if (config.ShowDebug)
            {
                assistantText = new AssistantText(new Mackoy.Bvets.AssistantSettings
                {
                    Scale = 32,
                });
                BveHacker.Assistants.Items.Add(assistantText);
            }
        }

        public override void Dispose()
        {
            BveHacker.ScenarioCreated -= OnScenarioCreated;
            BveHacker.ScenarioClosed -= OnScenarioClosed;
            AppDomain.CurrentDomain.FirstChanceException -= OnFirstChanceException;
            if (BveHacker.MainFormSource != null)
            {
                BveHacker.MainFormSource.KeyDown -= OnKeyDown;
                BveHacker.MainFormSource.KeyUp -= OnKeyUp;
            }
            if (native != null) native.Started -= OnStarted;

            UnpatchConductor();
            if (assistantText != null) BveHacker.Assistants.Items.Remove(assistantText);

            VehicleInterface.KeySwitchOn = true;
            VehicleInterface.DoorEnableBypass = false;
            VehicleInterface.BrakeForceReduced = false;
        }

        private void OnScenarioCreated(ScenarioCreatedEventArgs e)
        {
            UnpatchConductor();

            keySwitchOn = config.InitialKeyOn;
            bypassOn = config.InitialBypass;
            brakeForceReduced = config.InitialBrakeForceReduced;
            brakeForceReduceKeyHeld = false;
            previousAutoLeft = false;
            previousAutoRight = false;
            previousAutoCloseLeft = false;
            previousAutoCloseRight = false;
            wasAnyDoorTargetOpen = false;
            doorOpenStartedTimeMs = -1;
            lock (pendingAtsSoundLock) pendingAtsSounds.Clear();
            SyncInterfaceInputs();

        conductor = new ExampleConductor(e.Scenario.Vehicle.Conductor, Log);
        conductorPatch = conductorPatchFactory.Patch(conductor, DeclarationPriority.Sequentially);
        conductor.Sync();
            conductorSyncedOnce = false;
            lastBveStationIndex = int.MinValue;
            firstChanceIndexExceptionCount = 0;
            lastObservedLocation = double.NaN;
            reverserInitialized = false;
            lastAtoValid = false;
            lastAtoPowerNotch = 0;
            lastAtoBrakeNotch = 0;
            LogBveStations(e.Scenario);
        Log($"场景创建: key={keySwitchOn}, bypass={bypassOn}, brakeForceReduced={brakeForceReduced}");
        }

        private void OnStarted(object sender, StartedEventArgs e)
        {
            startedInitialNeb = e.DefaultBrakePosition == BrakePosition.Emergency;
            Log($"Started: 初始制动={e.DefaultBrakePosition}, 初始N+EB={startedInitialNeb}");
            if (!startedInitialNeb || !keySwitchOn) return;

            // Started 传入的初始位置为 N+EB 时，示例车辆钥匙恢复未激活状态。
            keySwitchOn = false;
            SyncInterfaceInputs();
            conductor?.Sync();
            Log("Started: 初始位置为 N+EB，钥匙恢复未激活");
            LogDoorState("Started 钥匙恢复后车门");
        }

        private void OnScenarioClosed(EventArgs e)
        {
            UnpatchConductor();
        conductor = null;
        conductorSyncedOnce = false;
        lastBveStationIndex = int.MinValue;
            lastObservedLocation = double.NaN;
            reverserInitialized = false;
            lastAtoValid = false;
            lastAtoPowerNotch = 0;
            lastAtoBrakeNotch = 0;
            previousAutoLeft = false;
            previousAutoRight = false;
            previousAutoCloseLeft = false;
            previousAutoCloseRight = false;
            wasAnyDoorTargetOpen = false;
            doorOpenStartedTimeMs = -1;
            brakeForceReduceKeyHeld = false;
            lock (pendingAtsSoundLock) pendingAtsSounds.Clear();
        }

        private void UnpatchConductor()
        {
            if (conductorPatch == null) return;
            conductorPatchFactory.Unpatch(conductorPatch);
            conductorPatch = null;
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == config.KeySwitch)
            {
                if (keySwitchKeyHeld) return;
                keySwitchKeyHeld = true;
                var speed = native?.VehicleState?.Speed ?? 0f;
                if (Math.Abs(speed) > 0.01f)
                {
                    Log("无法操作钥匙：列车运行中");
                    return;
                }
                // ATB 激活时允许直接打开钥匙退出 ATB，不受 N/EB 手柄联锁限制。
                if (!VehicleInterface.AtbActive && !IsKeySwitchHandlePositionAllowed())
                {
                    Log("无法操作钥匙：手柄不在指定的 off_brake 位置");
                    return;
                }
                keySwitchOn = !keySwitchOn;
                SyncInterfaceInputs();
                conductor?.Sync();
                LogDoorState("钥匙切换后车门");
                QueueAtsSound(keySwitchOn ? config.SoundKeyOn : config.SoundKeyOff);
                Log("钥匙开关: " + (keySwitchOn ? "ON" : "OFF"));
            }
            else if (e.KeyCode == config.DoorBypass)
            {
                if (bypassKeyHeld) return;
                bypassKeyHeld = true;
                bypassOn = !bypassOn;
                SyncInterfaceInputs();
                QueueAtsSound(config.SoundBypassToggle);
                Log("门使能旁路: " + (bypassOn ? "ON" : "OFF"));
            }
            else if (e.KeyCode == config.BrakeForceReduce)
            {
                if (brakeForceReduceKeyHeld) return;
                brakeForceReduceKeyHeld = true;
                brakeForceReduced = !brakeForceReduced;
                SyncInterfaceInputs();
                Log("制动力减小反馈: " + (brakeForceReduced ? "ON" : "OFF"));
            }
            else if (e.KeyCode == config.LeftOpen)
            {
                if (leftOpenKeyHeld) return;
                leftOpenKeyHeld = true;
                if (!keySwitchOn) { Log("拒绝开门: 驾驶室未激活"); return; }
                if (!bypassOn && VehicleInterface.AutomaticDoorOpenMode)
                {
                    Log("忽略开门按钮: 当前为自动开门模式");
                    return;
                }
                QueueAtsSound(config.SoundButtonPress);
                TryOpenDoor(DoorSide.Left, false);
            }
            else if (e.KeyCode == config.LeftClose)
            {
                if (leftCloseKeyHeld) return;
                leftCloseKeyHeld = true;
                if (!keySwitchOn) { Log("拒绝关门: 驾驶室未激活"); return; }
                if (!bypassOn && VehicleInterface.AutomaticDoorCloseMode)
                {
                    Log("忽略关门按钮: 当前为自动关门模式");
                    return;
                }
                QueueAtsSound(config.SoundButtonPress);
                CloseDoor(DoorSide.Left);
            }
            else if (e.KeyCode == config.RightOpen)
            {
                if (rightOpenKeyHeld) return;
                rightOpenKeyHeld = true;
                if (!keySwitchOn) { Log("拒绝开门: 驾驶室未激活"); return; }
                if (!bypassOn && VehicleInterface.AutomaticDoorOpenMode)
                {
                    Log("忽略开门按钮: 当前为自动开门模式");
                    return;
                }
                QueueAtsSound(config.SoundButtonPress);
                TryOpenDoor(DoorSide.Right, false);
            }
            else if (e.KeyCode == config.RightClose)
            {
                if (rightCloseKeyHeld) return;
                rightCloseKeyHeld = true;
                if (!keySwitchOn) { Log("拒绝关门: 驾驶室未激活"); return; }
                if (!bypassOn && VehicleInterface.AutomaticDoorCloseMode)
                {
                    Log("忽略关门按钮: 当前为自动关门模式");
                    return;
                }
                QueueAtsSound(config.SoundButtonPress);
                CloseDoor(DoorSide.Right);
            }
        }

        private void OnKeyUp(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == config.KeySwitch) keySwitchKeyHeld = false;
            if (e.KeyCode == config.DoorBypass) bypassKeyHeld = false;
            if (e.KeyCode == config.BrakeForceReduce) brakeForceReduceKeyHeld = false;
            if (e.KeyCode == config.LeftOpen && leftOpenKeyHeld)
            {
                leftOpenKeyHeld = false;
                if (keySwitchOn) QueueAtsSound(config.SoundButtonRelease);
            }
            if (e.KeyCode == config.LeftClose && leftCloseKeyHeld)
            {
                leftCloseKeyHeld = false;
                if (keySwitchOn) QueueAtsSound(config.SoundButtonRelease);
            }
            if (e.KeyCode == config.RightOpen && rightOpenKeyHeld)
            {
                rightOpenKeyHeld = false;
                if (keySwitchOn) QueueAtsSound(config.SoundButtonRelease);
            }
            if (e.KeyCode == config.RightClose && rightCloseKeyHeld)
            {
                rightCloseKeyHeld = false;
                if (keySwitchOn) QueueAtsSound(config.SoundButtonRelease);
            }
        }

        private void SyncInterfaceInputs()
        {
            VehicleInterface.KeySwitchOn = keySwitchOn;
            VehicleInterface.DoorEnableBypass = bypassOn;
            VehicleInterface.BrakeForceReduced = brakeForceReduced;
        }

        public override void Tick(TimeSpan elapsed)
        {
            try
            {
                if (BveHacker.Scenario == null) return;

                var currentLocation = BveHacker.Scenario.VehicleLocation?.Location ?? double.NaN;
                if (!double.IsNaN(lastObservedLocation)
                    && !double.IsNaN(currentLocation)
                    && Math.Abs(currentLocation - lastObservedLocation) > 100)
                {
                    HandleStationJump();
                }
                lastObservedLocation = currentLocation;

                if (!conductorSyncedOnce)
                {
                    conductorSyncedOnce = true;
                    conductor?.Sync();
                    LogDoorState("首帧同步后车门");
                }

                var stationIndex = BveHacker.Scenario.Vehicle.Conductor?.Stations.CurrentIndex;
                if (stationIndex.HasValue && stationIndex.Value != lastBveStationIndex)
                {
                    lastBveStationIndex = stationIndex.Value;
                    Log($"车掌车站索引: {stationIndex.Value}");
                }

                ApplyKeyInterlock();
                ApplyReverserInterlock();
                HandleAutomaticDoors();
                UpdatePanelOutputs();
                UpdateLeverText();
                UpdateAssistantText();
                UpdateAtoObservation();
                FlushAtsSounds();
            }
            catch (Exception ex)
            {
                Log("Tick exception: " + ex);
            }
        }

        private void LogBveStations(BveTypes.ClassWrappers.Scenario scenario)
        {
            var stations = scenario?.Map?.Stations;
            if (stations != null)
            {
                for (int i = 0; i < stations.Count; i++)
                {
                    if (!(stations[i] is Station station)) continue;
                    Log($"BVE车站 {i}: doorSide={station.DoorSideNumber}, pass={station.Pass}");
                }
            }

            LogDoorState("初始车门", scenario);
        }

        private void LogDoorState(string label, BveTypes.ClassWrappers.Scenario scenario = null)
        {
            var doors = (scenario ?? BveHacker.Scenario)?.Vehicle?.Conductor?.Doors;
            if (doors == null) return;
            Log($"{label}: L={doors.GetSide(DoorSide.Left).IsOpen}, R={doors.GetSide(DoorSide.Right).IsOpen}");
        }

        private void QueueAtsSound(int index)
        {
            if (index < 0) return;
            lock (pendingAtsSoundLock) pendingAtsSounds.Add(index);
        }

        private void FlushAtsSounds()
        {
            if (native == null || !native.IsAvailable) return;
            lock (pendingAtsSoundLock)
            {
                if (pendingAtsSounds.Count == 0) return;
                var sound = native.AtsSoundArray;
                if (sound == null) return;
                foreach (var index in pendingAtsSounds)
                {
                    if (index >= 0 && index < sound.Count) sound[index] = 1;
                }
                pendingAtsSounds.Clear();
            }
        }

        private void UpdatePanelOutputs()
        {
            if (native == null || !native.IsAvailable) return;
            var panel = native.AtsPanelArray;
            if (panel == null) return;

            var doors = BveHacker.Scenario.Vehicle.Conductor?.Doors;
            if (doors == null) return;
            int now = BveHacker.Scenario.TimeManager.TimeMilliseconds;
            bool anyDoorTargetOpen = AnyDoorTargetOpen(doors);
            if (anyDoorTargetOpen)
            {
                if (!wasAnyDoorTargetOpen) doorOpenStartedTimeMs = now;
            }
            else
            {
                doorOpenStartedTimeMs = -1;
            }
            wasAnyDoorTargetOpen = anyDoorTargetOpen;

            bool openAllowed = VehicleInterface.DoorEnableLeft
                               || VehicleInterface.DoorEnableRight
                               || VehicleInterface.DoorEnableBypass;
            bool fullyOpen = anyDoorTargetOpen
                             && doorOpenStartedTimeMs >= 0
                             && now - doorOpenStartedTimeMs >= config.DoorOpenCompleteMs;
            bool fullyClosed = doors.AreAllClosed;

            SetPanel(panel, config.PanelDoorOpenAllowed, openAllowed);
            SetPanel(panel, config.PanelDoorOpen, fullyOpen);
            SetPanel(panel, config.PanelDoorClose, fullyClosed);
            SetPanel(panel, config.PanelKeySwitch, keySwitchOn);
            SetPanel(panel, config.PanelDoorBypass, bypassOn);
            SetPanel(panel, config.PanelBrakeForceReduced, brakeForceReduced);
        }

        private static bool AnyDoorTargetOpen(DoorSet doors)
        {
            foreach (var side in new[] { DoorSide.Left, DoorSide.Right })
            {
                var sideDoors = doors.GetSide(side);
                if (sideDoors == null) continue;
                foreach (var door in sideDoors.CarDoors)
                {
                    if (door.State == DoorState.Open) return true;
                }
            }
            return false;
        }

        private static void SetPanel(IList<int> panel, int index, bool active)
        {
            if (index < 0 || index >= panel.Count) return;
            panel[index] = active ? 1 : 0;
        }

        private void UpdateLeverText()
        {
            var items = BveHacker.MainForm?.Assistants?.Items;
            if (items == null) return;
            var leverText = items.OfType<LeverText>().FirstOrDefault();
            if (leverText == null) return;

            var baseText = StripLeverActivation(leverText.Text ?? string.Empty);
            var stateText = keySwitchOn ? "驾驶室已激活" : "驾驶室未激活";
            var text = string.IsNullOrEmpty(baseText)
                ? stateText
                : baseText + " " + stateText;
            if (leverText.Text != text) leverText.Text = text;
        }

        private static string StripLeverActivation(string text)
        {
            var labels = new[] { "驾驶室已激活", "驾驶室未激活" };
            foreach (var label in labels)
            {
                foreach (var prefix in new[] { "\r\n", "\n", " " })
                {
                    var suffix = prefix + label;
                    if (text.EndsWith(suffix, StringComparison.Ordinal))
                        return text.Substring(0, text.Length - suffix.Length);
                }
                if (text == label) return string.Empty;
            }
            return text;
        }

        /// <summary>
        /// BVE 跳站后：初始位置为 N+EB 时恢复钥匙为未激活；否则视为驾驶室已激活。
        /// 初始位置以 StartedEventArgs.DefaultBrakePosition 为准。
        /// </summary>
        private void HandleStationJump()
        {
            reverserInitialized = false;
            if (startedInitialNeb)
            {
                if (!keySwitchOn) return;
                keySwitchOn = false;
                SyncInterfaceInputs();
                conductor?.Sync();
                Log("跳站: Started 初始位置为 N+EB，钥匙恢复未激活");
                LogDoorState("跳站钥匙恢复后车门");
                return;
            }
            if (keySwitchOn) return;

            keySwitchOn = true;
            SyncInterfaceInputs();
            conductor?.Sync();
            Log("跳站: Started 初始位置不是 N+EB，驾驶室视为已激活");
            LogDoorState("跳站激活后车门");
        }

        private void ApplyKeyInterlock()
        {
            if (VehicleInterface.KeySwitchOn) return;

            var handles = BveHacker.Scenario.Vehicle.Instruments.Cab?.Handles;
            if (handles == null) return;

            if (handles.PowerNotch != 0) handles.PowerNotch = 0;
            if (handles.ReverserPosition != ReverserPosition.N) handles.ReverserPosition = ReverserPosition.N;

            var notchInfo = handles.NotchInfo;
            if (notchInfo == null) return;
            var targetBrake = ResolveOffBrakeNotch(notchInfo);
            if (handles.BrakeNotch != targetBrake) handles.BrakeNotch = targetBrake;
        }

        private void ApplyReverserInterlock()
        {
            var handles = BveHacker.Scenario?.Vehicle.Instruments.Cab?.Handles;
            if (handles == null) return;

            var current = handles.ReverserPosition;
            if (VehicleInterface.AtbActive)
            {
                lastReverserPosition = current;
                reverserInitialized = true;
                return;
            }
            if (!reverserInitialized)
            {
                lastReverserPosition = current;
                reverserInitialized = true;
                return;
            }
            if (current == lastReverserPosition) return;

            if (!VehicleInterface.KeySwitchOn)
            {
                lastReverserPosition = current;
                return;
            }

            var notchInfo = handles.NotchInfo;
            if (notchInfo == null)
            {
                lastReverserPosition = current;
                return;
            }

            var targetBrake = ResolveReverserBrakeNotch(notchInfo);
            if (handles.BrakeNotch != targetBrake)
            {
                handles.ReverserPosition = lastReverserPosition;
                var now = BveHacker.Scenario?.TimeManager?.TimeMilliseconds ?? Environment.TickCount;
                if (now - lastReverserRejectLogMs >= 1000)
                {
                    lastReverserRejectLogMs = now;
                    Log("拒绝切换换向器：制动手柄不在指定位置 ("
                        + (string.IsNullOrWhiteSpace(config.ReverserBrake) ? config.OffBrake : config.ReverserBrake)
                        + ")");
                }
                return;
            }

            Log($"换向器切换: {lastReverserPosition} -> {current} (制动手柄={handles.BrakeNotch})");
            lastReverserPosition = current;
        }

        private bool IsKeySwitchHandlePositionAllowed()
        {
            var handles = BveHacker.Scenario?.Vehicle.Instruments.Cab?.Handles;
            if (handles == null) return false;
            var notchInfo = handles.NotchInfo;
            if (notchInfo == null) return false;
            var targetBrake = ResolveOffBrakeNotch(notchInfo);
            return handles.PowerNotch == 0
                   && handles.ReverserPosition == ReverserPosition.N
                   && handles.BrakeNotch == targetBrake;
        }

        private int ResolveOffBrakeNotch(NotchInfo notchInfo)
        {
            return ResolveBrakeNotch(notchInfo, config.OffBrake);
        }

        private int ResolveReverserBrakeNotch(NotchInfo notchInfo)
        {
            return ResolveBrakeNotch(notchInfo,
                string.IsNullOrWhiteSpace(config.ReverserBrake) ? config.OffBrake : config.ReverserBrake);
        }

        private static int ResolveBrakeNotch(NotchInfo notchInfo, string setting)
        {
            // 这里只解析车辆手动允许的 off_brake / reverser_brake 位置（N 或 EB）。
            // ATO 的扩展制动档位（> EmergencyBrakeNotch）不属于手动档位，不参与联锁判定。
            var text = (setting ?? string.Empty).Trim().ToLowerInvariant();
            if (text == "n" || text == "neutral" || text == "coast" || text == "release" || text == "0")
                return 0;
            if (text == "eb" || text == "emergency" || text == "emergencybrake")
                return notchInfo.EmergencyBrakeNotch;
            return notchInfo.EmergencyBrakeNotch;
        }

        private void HandleAutomaticDoors()
        {
            if (conductor == null) return;

            bool autoLeft = VehicleInterface.AutomaticDoorOpenLeft;
            bool autoRight = VehicleInterface.AutomaticDoorOpenRight;
            bool autoCloseLeft = VehicleInterface.AutomaticDoorCloseLeft;
            bool autoCloseRight = VehicleInterface.AutomaticDoorCloseRight;
            if (!keySwitchOn || bypassOn || VehicleInterface.DoorEnableBypass)
            {
                // 驾驶室未激活或门使能旁路打开时，不执行自动开关门；
                // 同时同步边沿状态，避免恢复瞬间误把旧的自动门请求当作新上升沿处理。
                if ((autoLeft && !previousAutoLeft) || (autoRight && !previousAutoRight)
                    || (autoCloseLeft && !previousAutoCloseLeft)
                    || (autoCloseRight && !previousAutoCloseRight))
                {
                    Log("忽略自动开关门: " + (!keySwitchOn ? "驾驶室未激活" : "门使能旁路已打开"));
                }
                previousAutoLeft = autoLeft;
                previousAutoRight = autoRight;
                previousAutoCloseLeft = autoCloseLeft;
                previousAutoCloseRight = autoCloseRight;
                return;
            }

            if (autoLeft && !previousAutoLeft) TryOpenDoor(DoorSide.Left, true);
            previousAutoLeft = autoLeft;

            if (autoRight && !previousAutoRight) TryOpenDoor(DoorSide.Right, true);
            previousAutoRight = autoRight;

            if (autoCloseLeft && !previousAutoCloseLeft) CloseDoor(DoorSide.Left);
            previousAutoCloseLeft = autoCloseLeft;

            if (autoCloseRight && !previousAutoCloseRight) CloseDoor(DoorSide.Right);
            previousAutoCloseRight = autoCloseRight;
        }

        private void TryOpenDoor(DoorSide side, bool automatic)
        {
            if (conductor == null || BveHacker.Scenario == null) return;
            if (!keySwitchOn)
            {
                Log($"拒绝开门: 驾驶室未激活, side={(int)side}, auto={automatic}");
                return;
            }
            if (automatic && (bypassOn || VehicleInterface.DoorEnableBypass))
            {
                Log($"忽略自动开门: 门使能旁路已打开, side={(int)side}");
                return;
            }

            double speedKmh = Math.Abs(BveHacker.Scenario.VehicleLocation.Speed) * 3.6;
            if (speedKmh > config.MaxDoorOpenSpeedKmh)
            {
                Log($"拒绝开门: 速度 {speedKmh:F1} km/h, side={(int)side}, auto={automatic}");
                return;
            }

            if (!automatic)
            {
                if (!keySwitchOn)
                {
                    Log($"拒绝开门: 驾驶室未激活, side={(int)side}");
                    return;
                }
                bool enable = side == DoorSide.Left
                    ? VehicleInterface.DoorEnableLeft
                    : VehicleInterface.DoorEnableRight;
                if (!enable && !VehicleInterface.DoorEnableBypass)
                {
                    Log($"拒绝开门: 门使能未开放, side={(int)side}");
                    return;
                }
            }

            conductor.OpenDoors(side);
            Log($"开门: side={(int)side}, auto={automatic}, enable={VehicleInterface.DoorEnableLeft}/{VehicleInterface.DoorEnableRight}, bypass={VehicleInterface.DoorEnableBypass}");
        }

        private void CloseDoor(DoorSide side)
        {
            if (conductor == null || BveHacker.Scenario == null) return;
            if (!keySwitchOn)
            {
                Log($"拒绝关门: 驾驶室未激活, side={(int)side}");
                return;
            }
            conductor.CloseDoors(side);
            Log($"关门: side={(int)side}");
        }

        private void UpdateAssistantText()
        {
            if (assistantText == null) return;
            var state = VehicleInterface.KeySwitchOn ? "开" : "关";
            var bypass = VehicleInterface.DoorEnableBypass ? "开" : "关";
            var enableLeft = VehicleInterface.DoorEnableLeft ? "1" : "0";
            var enableRight = VehicleInterface.DoorEnableRight ? "1" : "0";
            var ato = VehicleInterface.ATOValid ? "有效" : "无效";
            var power = VehicleInterface.ATOPowerNotch;
            var brake = VehicleInterface.ATOBrakeNotch;
            var powerLabel = IsExtendedAtoPowerNotch(power) ? $"P{power}(扩展)" : $"P{power}";
            var brakeLabel = IsExtendedAtoBrakeNotch(brake) ? $"B{brake}(扩展)" : $"B{brake}";
            assistantText.Text =
                $"钥匙:{state} 旁路:{bypass} 门:L{enableLeft} R{enableRight} ATO:{ato} {powerLabel} {brakeLabel}"
                + (brakeForceReduced ? " 制动力:减小" : "");
        }

        /// <summary>
        /// 判断 ATO 当前牵引档位是否为扩展档位（超过车辆手动 PowerNotchCount）。
        /// </summary>
        private bool IsExtendedAtoPowerNotch(int powerNotch)
        {
            var notchInfo = BveHacker.Scenario?.Vehicle?.Instruments?.Cab?.Handles?.NotchInfo;
            return notchInfo != null && powerNotch > notchInfo.PowerNotchCount;
        }

        /// <summary>
        /// 判断 ATO 当前制动档位是否为扩展档位。
        /// ATO 不使用非常制动档，因此大于 EmergencyBrakeNotch 的值就是扩展档位序号。
        /// </summary>
        private bool IsExtendedAtoBrakeNotch(int brakeNotch)
        {
            var notchInfo = BveHacker.Scenario?.Vehicle?.Instruments?.Cab?.Handles?.NotchInfo;
            return notchInfo != null && brakeNotch > notchInfo.EmergencyBrakeNotch;
        }

        /// <summary>
        /// 将 ATO 输出的牵引/制动档位变化写入示例日志，便于验证扩展制动档位是否实际生效。
        /// </summary>
        private void UpdateAtoObservation()
        {
            var valid = VehicleInterface.ATOValid;
            var power = VehicleInterface.ATOPowerNotch;
            var brake = VehicleInterface.ATOBrakeNotch;
            if (valid == lastAtoValid && power == lastAtoPowerNotch
                && brake == lastAtoBrakeNotch) return;

            var wasValid = lastAtoValid;
            lastAtoValid = valid;
            lastAtoPowerNotch = power;
            lastAtoBrakeNotch = brake;
            if (!valid && !wasValid) return;
            if (!valid)
            {
                Log("ATO 输出: 无效");
                return;
            }

            var powerExtended = IsExtendedAtoPowerNotch(power) ? "(扩展)" : string.Empty;
            var brakeExtended = IsExtendedAtoBrakeNotch(brake) ? "(扩展)" : string.Empty;
            Log($"ATO 输出: P{power}{powerExtended} B{brake}{brakeExtended}");
        }

        private void Log(string message)
        {
            if (!config.LogFile) return;
            try
            {
                var dir = Path.GetDirectoryName(typeof(PluginMain).Assembly.Location) ?? string.Empty;
                var path = Path.Combine(dir, "urbalis888-vehicle-example.log");
                File.AppendAllText(path,
                    DateTime.Now.ToString("HH:mm:ss.fff") + "  " + message + Environment.NewLine,
                    Encoding.UTF8);
            }
            catch
            {
                // 示例插件只记录日志，不因日志失败影响运行
            }
        }

        private void OnFirstChanceException(object sender, FirstChanceExceptionEventArgs e)
        {
            var exception = e.Exception;
            if (exception == null) return;
            if (!(exception is ArgumentOutOfRangeException)
                && !(exception is IndexOutOfRangeException)) return;
            if (firstChanceIndexExceptionCount++ >= 20) return;
            Log("FirstChance: " + exception
                + Environment.NewLine + "FirstChanceStack: "
                + new System.Diagnostics.StackTrace(1, true));
        }
    }
}
