using System;
using System.IO;
using System.Text;
using System.Windows.Forms;

using BveTypes.ClassWrappers;

using BveEx.PluginHost;
using BveEx.PluginHost.Plugins;
using BveEx.Extensions.ConductorPatch;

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
        private readonly AssistantText assistantText;

        private ExampleConductor conductor;
        private ConductorPatch conductorPatch;

        private bool keySwitchOn;
        private bool bypassOn;
        private bool previousAutoLeft;
        private bool previousAutoRight;
        private bool previousAutoCloseLeft;
        private bool previousAutoCloseRight;

        private bool keySwitchKeyHeld;
        private bool bypassKeyHeld;
        private bool leftOpenKeyHeld;
        private bool leftCloseKeyHeld;
        private bool rightOpenKeyHeld;
        private bool rightCloseKeyHeld;

        public PluginMain(PluginBuilder builder) : base(builder)
        {
            config = ExampleConfig.Load();
            conductorPatchFactory = Extensions.GetExtension<IConductorPatchFactory>();

            BveHacker.ScenarioCreated += OnScenarioCreated;
            BveHacker.ScenarioClosed += OnScenarioClosed;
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
            if (BveHacker.MainFormSource != null)
            {
                BveHacker.MainFormSource.KeyDown -= OnKeyDown;
                BveHacker.MainFormSource.KeyUp -= OnKeyUp;
            }

            UnpatchConductor();
            if (assistantText != null) BveHacker.Assistants.Items.Remove(assistantText);

            VehicleInterface.KeySwitchOn = true;
            VehicleInterface.DoorEnableBypass = false;
        }

        private void OnScenarioCreated(ScenarioCreatedEventArgs e)
        {
            UnpatchConductor();

            keySwitchOn = config.InitialKeyOn;
            bypassOn = config.InitialBypass;
            previousAutoLeft = false;
            previousAutoRight = false;
            previousAutoCloseLeft = false;
            previousAutoCloseRight = false;
            SyncInterfaceInputs();

            conductor = new ExampleConductor(e.Scenario.Vehicle.Conductor);
            conductorPatch = conductorPatchFactory.Patch(conductor, DeclarationPriority.Sequentially);
            Log($"场景创建: key={keySwitchOn}, bypass={bypassOn}");
        }

        private void OnScenarioClosed(EventArgs e)
        {
            UnpatchConductor();
            conductor = null;
            previousAutoLeft = false;
            previousAutoRight = false;
            previousAutoCloseLeft = false;
            previousAutoCloseRight = false;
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
                keySwitchOn = !keySwitchOn;
                SyncInterfaceInputs();
                Log("钥匙开关: " + (keySwitchOn ? "ON" : "OFF"));
            }
            else if (e.KeyCode == config.DoorBypass)
            {
                if (bypassKeyHeld) return;
                bypassKeyHeld = true;
                bypassOn = !bypassOn;
                SyncInterfaceInputs();
                Log("门使能旁路: " + (bypassOn ? "ON" : "OFF"));
            }
            else if (e.KeyCode == config.LeftOpen)
            {
                if (leftOpenKeyHeld) return;
                leftOpenKeyHeld = true;
                TryOpenDoor(DoorSide.Left, false);
            }
            else if (e.KeyCode == config.LeftClose)
            {
                if (leftCloseKeyHeld) return;
                leftCloseKeyHeld = true;
                CloseDoor(DoorSide.Left);
            }
            else if (e.KeyCode == config.RightOpen)
            {
                if (rightOpenKeyHeld) return;
                rightOpenKeyHeld = true;
                TryOpenDoor(DoorSide.Right, false);
            }
            else if (e.KeyCode == config.RightClose)
            {
                if (rightCloseKeyHeld) return;
                rightCloseKeyHeld = true;
                CloseDoor(DoorSide.Right);
            }
        }

        private void OnKeyUp(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == config.KeySwitch) keySwitchKeyHeld = false;
            if (e.KeyCode == config.DoorBypass) bypassKeyHeld = false;
            if (e.KeyCode == config.LeftOpen) leftOpenKeyHeld = false;
            if (e.KeyCode == config.LeftClose) leftCloseKeyHeld = false;
            if (e.KeyCode == config.RightOpen) rightOpenKeyHeld = false;
            if (e.KeyCode == config.RightClose) rightCloseKeyHeld = false;
        }

        private void SyncInterfaceInputs()
        {
            VehicleInterface.KeySwitchOn = keySwitchOn;
            VehicleInterface.DoorEnableBypass = bypassOn;
        }

        public override void Tick(TimeSpan elapsed)
        {
            if (BveHacker.Scenario == null) return;

            ApplyKeyInterlock();
            HandleAutomaticDoors();
            UpdateAssistantText();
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

        private int ResolveOffBrakeNotch(NotchInfo notchInfo)
        {
            var text = (config.OffBrake ?? string.Empty).Trim().ToLowerInvariant();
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
            if (autoLeft && !previousAutoLeft) TryOpenDoor(DoorSide.Left, true);
            previousAutoLeft = autoLeft;

            bool autoRight = VehicleInterface.AutomaticDoorOpenRight;
            if (autoRight && !previousAutoRight) TryOpenDoor(DoorSide.Right, true);
            previousAutoRight = autoRight;

            bool autoCloseLeft = VehicleInterface.AutomaticDoorCloseLeft;
            if (autoCloseLeft && !previousAutoCloseLeft) CloseDoor(DoorSide.Left);
            previousAutoCloseLeft = autoCloseLeft;

            bool autoCloseRight = VehicleInterface.AutomaticDoorCloseRight;
            if (autoCloseRight && !previousAutoCloseRight) CloseDoor(DoorSide.Right);
            previousAutoCloseRight = autoCloseRight;
        }

        private void TryOpenDoor(DoorSide side, bool automatic)
        {
            if (conductor == null || BveHacker.Scenario == null) return;

            double speedKmh = Math.Abs(BveHacker.Scenario.VehicleLocation.Speed) * 3.6;
            if (speedKmh > config.MaxDoorOpenSpeedKmh)
            {
                Log($"拒绝开门: 速度 {speedKmh:F1} km/h, side={(int)side}, auto={automatic}");
                return;
            }

            if (!automatic)
            {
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
            assistantText.Text =
                $"钥匙:{state} 旁路:{bypass} 门:L{enableLeft} R{enableRight} ATO:{ato} P{VehicleInterface.ATOPowerNotch} B{VehicleInterface.ATOBrakeNotch}";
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
    }
}
