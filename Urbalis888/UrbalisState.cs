using System;
using Vortice.Mathematics;

namespace Urbalis888
{
    /// <summary>
    /// Urbalis 888 的运行状态模型。
    /// </summary>
    /// <remarks>
    /// 本文件用于替换从 TGMT 继承来的那套散装字段（selectedMode / driveMode / signalMode /
    /// selectingMode / ModesAvailable / RMsel / RMstatus / BMstatus / BMsel ...）。
    /// 迁移方式：新代码只读写这里的属性；旧字段在 Tick/Load 中逐段摘除，摘完即删。
    /// </remarks>
    public enum OperationLevel
    {
        /// <summary>IXL：联锁级，无列车自动防护。</summary>
        IXL = 0,

        /// <summary>BM：点式后备模式（应答器更新移动授权）。</summary>
        BM = 1,

        /// <summary>CBTC：连续式移动闭塞。</summary>
        CBTC = 2,
    }

    /// <summary>驾驶模式。</summary>
    public enum DrivingMode
    {
        /// <summary>AM：自动驾驶（ATO 接通）。</summary>
        AM = 0,

        /// <summary>CM：受控人工驾驶。</summary>
        CM = 1,

        /// <summary>RM：限制人工驾驶。</summary>
        RM = 2,

        /// <summary>EUM：非限制人工驾驶。</summary>
        EUM = 3,
    }

    /// <summary>强制 BM 显示状态（AM-BM / AM-CBTC），对应 DMI 的模式显示。</summary>
    public enum EnforceBMMode
    {
        None = 0,
        AM_BM = 1,
        AM_CBTC = 2,
    }

    /// <summary>车门控制模式。</summary>
    public enum DoorMode
    {
        /// <summary>MM：手动开门。</summary>
        MM = 1,

        /// <summary>AM：自动开门。</summary>
        AM = 2,

        /// <summary>AA：自动开/关门。</summary>
        AA = 3,
    }

    /// <summary>有无线通信时的 BM 行为。</summary>
    public enum BMSource
    {
        /// <summary>无通信：必须降级 RM 初始化，移动授权只能靠应答器刷新。</summary>
        NoRadio = 0,

        /// <summary>有通信：可提前获知信号开放，无需降级 RM，也无需刷应答器。</summary>
        Radio = 1,
    }


    /// <summary>Urbalis 车载设备能力（应答器 96811 的 Optional）。</summary>
    public enum DeviceCapability
    {
        /// <summary>没有 Urbalis 设备。</summary>
        None = 0,

        /// <summary>只有点式（无无线电）。</summary>
        BaliseOnly = 1,

        /// <summary>连续式（CBTC / 无线电）可用。</summary>
        Full = 2,
    }

    /// <summary>紧急制动状态。</summary>
    public enum EbState
    {
        /// <summary>未施加紧急制动。</summary>
        None = 0,

        /// <summary>已触发（手动 EB / 条件触发）。</summary>
        Triggered = 1,

        /// <summary>自动紧急制动（超速 / 冲出移动授权等）。</summary>
        Automatic = 2,
    }

    /// <summary>记忆定位确认状态（库内虚拟站台列位，由 96804 确认信标推进）。</summary>
    public enum MemoryLocalizationState
    {
        /// <summary>未启用记忆定位。</summary>
        None = 0,

        /// <summary>已进入记忆定位会话，等待 96804 确认信标。</summary>
        Pending = 1,

        /// <summary>96804 确认成功，已由记忆位置建立定位。</summary>
        Confirmed = 2,

        /// <summary>96804 确认失败，已清除定位并等待正常应答器重新定位。</summary>
        Failed = 3,
    }

    /// <summary>超速 / 干预等级（A1 色块）。</summary>
    public enum EbLevelState
    {
        None = 0,
        Warning = 1,
        Intervention = 2,
    }

    /// <summary>ATC 生命周期状态：正常、重启等待（按下后的延时）、重启中、旁路、重启完成待重新激活。</summary>
    public enum AtcOperatingState
    {
        Normal = 0,
        RestartPending = 1,
        Restarting = 2,
        Bypassed = 3,
        RestartStandby = 4,
    }

    /// <summary>ATO 控制状态（C1 图标帧）。</summary>
    public enum ATOControlState
    {
        Power = 0,
        Brake = 1,
        Coast = 2,
        /// <summary>未接通。</summary>
        NotActive = 4,
    }

    /// <summary>车门释放 / 状态（M5 图标帧）。</summary>
    public enum DoorReleaseState
    {
        /// <summary>左侧开门。</summary>
        Left = 0,
        /// <summary>右侧开门。</summary>
        Right = 1,
        /// <summary>两侧开门。</summary>
        Both = 2,
        /// <summary>关闭。</summary>
        Closed = 3,
        /// <summary>无 ATC 授权开门（含 IXL 释放和门使能旁路开门）。</summary>
        Released = 4,
    }

    /// <summary>停车窗（M4 图标帧）。</summary>
    public enum StopWindowState
    {
        None = 0,
        Stop = 1,
        Pass = 2,
    }

    /// <summary>发车指示（M6 图标帧）。</summary>
    public enum DepartureIndicationState
    {
        CloseRequest = 0,
        Allowed = 1,
        Waiting = 2,
        None = 3,
    }

    /// <summary>特殊信息（M10 图标帧）。</summary>
    public enum SpecialStateKind
    {
        /// <summary>选择了 RM 模式且 ATC 未定位。</summary>
        RmUnlocalised = 0,
        /// <summary>选择了 RM 模式且 ATC 已定位。</summary>
        RmLocalised = 1,
        PassStation = 2,
        Normal = 3,
    }

    /// <summary>右下角亮度/音量弹出面板。</summary>
    public enum ScreenOverlay
    {
        None = 0,
        Brightness = 1,
        Volume = 2,
    }
    /// <summary>
    /// 插件运行状态（单例）。所有新逻辑统一走这里，逐步替换旧字段。
    /// </summary>
    public static class UrbalisState
    {
        // ── 模式 ────────────────────────────────────────────────────────
        public static OperationLevel Level { get; set; } = OperationLevel.CBTC;
        public static DrivingMode Driving { get; set; } = DrivingMode.CM;
        public static EnforceBMMode EnforceBM { get; set; } = EnforceBMMode.AM_CBTC;
        public static EnforceBMMode EnforceBMRequested { get; set; } = EnforceBMMode.None;
        public static DoorMode Door { get; set; } = DoorMode.MM;

        // ── 设备能力 ────────────────────────────────────────────────────
        /// <summary>0：无 Urbalis 设备；1：仅点式；2：连续式可用。</summary>
        public static DeviceCapability DeviceCapability { get; set; } = DeviceCapability.Full;

        /// <summary>是否已建立定位（收到 Urbalis 定位 / 主应答器）。</summary>
        public static bool Localised { get; set; }

        /// <summary>无线通信是否可用。</summary>
        public static bool RadioAvailable { get; set; }

        /// <summary>轨旁是否已完成头部识别（CBTC 升级前置条件）。</summary>
        public static bool TrainIdentified { get; set; }
        /// <summary>记忆定位确认状态。</summary>
        public static MemoryLocalizationState MemoryLocalization { get; set; } = MemoryLocalizationState.None;
        /// <summary>DMI 是否显示记忆定位 L 图标（离开进路闭塞区或正常识别完成后隐藏）。</summary>
        public static bool MemoryLocalizationVisible { get; set; }
        /// <summary>列车已完成识别（定位、头部识别、无线通信均有效）。</summary>
        public static bool IdentityAvailable { get; set; }
        /// <summary>当前 CM/AM 可用（已定位、有有效移动授权）。</summary>
        public static bool CmAmAvailable { get; set; }
        /// <summary>已定位且存在有效移动授权；不受 OFF/初始化提示门控，用于 OFF 模式状态信息显示。</summary>
        public static bool LocalisedMovementAuthorityValid { get; set; }
        /// <summary>当前为通信 BM（BM 且具备完整无线通信）。</summary>
        public static bool CommunicationBm { get; set; }

        // ── BM 请求 ─────────────────────────────────────────────────────
        /// <summary>司机按下了 BM 按钮，正在等待「强制 / 非强制」选择。</summary>
        public static bool BMRequestPending { get; set; }

        /// <summary>已选择强制 BM。</summary>
        public static bool BMForced { get; set; }

        /// <summary>BM 已生效（等待升级条件）。</summary>
        public static bool BMActive { get; set; }

        // ── 运动量（每帧刷新） ───────────────────────────────────────────
        public static double Location { get; set; }
        public static double SpeedKmh { get; set; }
        public static double MovementAuthorityEnd { get; set; } = Config.LessInf;
        public static double DistanceToAuthorityEnd => MovementAuthorityEnd - Location;

        // ── DMI 显示数据（不再走 panel 数组） ───────────────────────────
        /// <summary>预选/目标列车模式（0 无 / 1 AM-BM / 2 AM-CBTC）。</summary>
        public static EnforceBMMode EnforceBMDisplay { get; set; }
        /// <summary>预选是否以红色显示（强制 BM）。</summary>
        public static bool EnforceBMRed { get; set; }
        /// <summary>是否显示目标速度与目标距离条。</summary>
        public static bool ShowTargetInfo { get; set; }
        public static int TargetSpeedKmh { get; set; }
        public static double TargetDistanceM { get; set; }
        /// <summary>目标距离条高度（像素）。</summary>
        public static int TargetDistanceBar { get; set; }
        /// <summary>DMI 底图页号（0：非 RM 页；1：RM 页）。</summary>
        public static int HmiPage { get; set; }
        /// <summary>超速/干预等级：0 正常、1 告警、2 干预。</summary>
        public static EbLevelState EbLevel { get; set; }
        /// <summary>ATO 是否已接通。</summary>
        public static bool ATOActive { get; set; }
        /// <summary>ATO 当前控制状态：0 牵引 / 1 制动 / 2 惰行 / 4 未接通。</summary>
        public static ATOControlState ATOState { get; set; }
        /// <summary>心跳（0~5 循环）。</summary>
        public static int Heartbeat { get; set; }
        /// <summary>车门释放方向：0 左 / 1 右 / 2 两侧 / 3 关闭 / 4 无 ATC 授权开门。</summary>
        public static DoorReleaseState DoorRelease { get; set; }
        /// <summary>停车窗：0 无 / 1 停车 / 2 通过。</summary>
        public static StopWindowState StopWindow { get; set; }
        /// <summary>发车指示：0 禁止 / 1 允许 / 2 等待 / 3 关闭。</summary>
        public static DepartureIndicationState DepartureIndication { get; set; }
        public static double RecommendSpeedKmh { get; set; }
        public static double EbPatternSpeedKmh { get; set; }
        public static int EbState { get; set; }
        public static SpecialStateKind SpecialState { get; set; }
        public static bool AckBlink { get; set; }
        public static int MessageIndex0 { get; set; }
        public static int MessageIndex1 { get; set; }
        public static int MessageIndex2 { get; set; }
        public static int NewMessageFlag { get; set; }
        /// <summary>当前位于可自动折返车站的 ATB 有效范围，DMI M3 绿色闪烁、ATB 按钮点亮。</summary>
        public static bool AutoTurnbackAvailable { get; set; }
        /// <summary>ATB 已激活；DMI M3 黄色常亮，ATB 按钮保持点亮。</summary>
        public static bool AtbActive { get; set; }
        /// <summary>ATB 激活后的换端初始化阶段（2 秒 EB 显示）。</summary>
        public static bool AtbEndChange { get; set; }
        /// <summary>站台门当前处于打开/未锁闭状态（含开/关门延迟过程）。</summary>
        public static bool PlatformDoorOpen { get; set; }
        public static Color4 TargetDistanceColor { get; set; } = new Color4(0f, 234f / 255f, 0f, 1f);
        public static bool CabActive { get; set; }
        public static bool RadioFailure { get; set; }
        /// <summary>是否处于 RMR（限制人工后退）模式。</summary>
        public static bool RMRMode { get; set; }
        /// <summary>ATC 重启/旁路状态；非 Normal 时 ATC 不输出干预并按特殊页面显示。</summary>
        public static AtcOperatingState AtcState { get; set; } = AtcOperatingState.Normal;
        /// <summary>
        /// ATC 旁路显示态：纯旁路，或旁路仍打开时的重启等待（RestartPending，此时仍显示旁路页）。
        /// Restarting 阶段由重启专用页接管，故此处为 false；输出是否按手动旁路透传由
        /// <see cref="Urbalis888Ats.AtcBypassActive"/> 决定。
        /// </summary>
        public static bool AtcBypassed => AtcState == AtcOperatingState.Bypassed
            || (AtcState == AtcOperatingState.RestartPending && Urbalis888Ats.AtcBypassActive);
        public static bool AtcRestarting => AtcState == AtcOperatingState.Restarting;
        public static bool AtcRestartStandby => AtcState == AtcOperatingState.RestartStandby;
        public static bool AtcOffline => AtcState == AtcOperatingState.Restarting
            || AtcState == AtcOperatingState.Bypassed
            || AtcState == AtcOperatingState.RestartStandby
            || Urbalis888Ats.AtcBypassActive;
        /// <summary>方向手柄在零位时为 OFF 模式，只保留完整速度表，不显示控车信息。</summary>
        public static bool OffMode { get; set; }
        public static ScreenOverlay Overlay { get; set; } = ScreenOverlay.None;
        /// <summary>DMI 亮度百分比（10~100%，条有 10 格，直接对应 BVE 亮度）。</summary>
        public static int Brightness { get; set; } = 40;
        /// <summary>DMI 音量百分比（0~100%，条有 10 格，直接对应 BVE 音量）。</summary>
        public static int Volume { get; set; } = 40;
        /// <summary>BVE 当前区间信号是否已开放（信号索引 &gt; 0）。</summary>
        public static bool SignalOpen { get; set; }
        /// <summary>距离条颜色。</summary>
        public static readonly Color4 DistanceRed = new Color4(191f / 255f, 0f, 2f / 255f, 1f);
        public static readonly Color4 DistanceOrange = new Color4(234f / 255f, 145f / 255f, 0f, 1f);
        public static readonly Color4 DistanceGreen = new Color4(0f, 234f / 255f, 0f, 1f);
        // ── 派生判断 ────────────────────────────────────────────────────
        /// <summary>
        /// RM 按钮点亮条件：速度低于 RM 限速，且当前处于 IXL（无 CBTC/BM 授权终点），
        /// 或剩余移动授权距离小于可配置的 <see cref="Config.RMButtonDistance"/>。
        /// BM/CBTC 下只要授权剩余距离大于该值就不能降级 RM；IXL 下可直接按 RM 进入限制人工驾驶。
        /// </summary>
        public static bool RMButtonLit =>
            Driving != DrivingMode.RM
            && !OffMode
            && AtcState == AtcOperatingState.Normal
            && SpeedKmh < Config.RMSpeed
            && (Level == OperationLevel.IXL || DistanceToAuthorityEnd < Config.RMButtonDistance);

        /// <summary>与 ZC/WCU 的通信正常（设备具备无线能力、无线可用且无通信故障）。</summary>
        public static bool CommunicationHealthy =>
            DeviceCapability == DeviceCapability.Full && RadioAvailable && !RadioFailure;

        /// <summary>是否显示 DEP 倒计时：停准、通信正常、下一站有发车时间且未被扣车。</summary>
        public static bool ShowDepartureCountdown
        {
            get
            {
                var station = StationManager.NextStation;
        return CommunicationHealthy
               && Level > OperationLevel.IXL
               && !CommunicationBm
               && !OffMode && !RMRMode
               && Localised
                       && TrainIdentified
                       && !station.Pass
                       && station.DepartureTime > 0
                       && Math.Abs(station.StopPosition - Location) < Config.DoorEnableWindow
                       && Math.Abs(SpeedKmh) < 0.5
                       && !StationManager.Departed
                       && (Urbalis888Ats.doorOpen || StationManager.Arrived
                           || (station.Virtual && StationManager.VirtualStoppedAtStation))
                       && Urbalis888Ats.mapPlugin?.TrainHold != true
                       && !AtbEndChange;
            }
        }

        /// <summary>是否满足升级到 CBTC 的条件。</summary>
        public static bool CanUpgradeToCBTC =>
            BMActive && RadioAvailable && TrainIdentified && Localised;

        /// <summary>
        /// 目标速度/距离条是否应显示：仅 CM，目标在配置的距离内，
        /// 且当前速度不低于目标速度。
        /// </summary>
        public static bool ShouldShowTargetInfo(double targetDistance, double targetSpeedKmh, double speedKmh)
        {
            if (Driving != DrivingMode.CM || OffMode || RMRMode || targetDistance <= 0) return false;
            if (targetDistance > Config.TargetSpeedShowDistance) return false;
            return speedKmh >= targetSpeedKmh;
        }

        /// <summary>把本帧的枚举状态同步到显示模型。</summary>
        public static void Sync(OperationLevel level, DrivingMode driving, DoorMode door, bool localised)
        {
            Level = level;
            Driving = driving;
            Door = door;
            Localised = localised;
        }

        /// <summary>
        /// 计算 M10 定位图标帧：
        /// - 未定位：打叉 L；
        /// - RM/IXL（含 RMR）：已定位显示 L（不受 MA/识别影响）；
        /// - BM：已定位后不再显示定位图标，不要求完成 CBTC 头部识别；
        /// - CBTC：已定位但尚未完成头部识别时显示 L；识别完成后即使 MA 暂时失效也隐藏；
        ///   跳站显示按 PassStation 帧。
        /// </summary>
        internal static SpecialStateKind ResolveSpecialState(bool localised, bool offMode,
            DeviceCapability deviceCapability, bool cmAmBaseAvailable,
            OperationLevel signalMode, bool rmrMode, bool trainIdentified, bool passIndicator)
        {
            if (!localised) return SpecialStateKind.RmUnlocalised;
            if (offMode) return SpecialStateKind.Normal;
            if (deviceCapability == DeviceCapability.None) return SpecialStateKind.RmUnlocalised;
            if (!cmAmBaseAvailable
                && (signalMode == OperationLevel.IXL || rmrMode
                    || (signalMode == OperationLevel.CBTC && !trainIdentified)))
            {
                return SpecialStateKind.RmLocalised;
            }
            if (signalMode == OperationLevel.CBTC && passIndicator)
                return SpecialStateKind.PassStation;
            return SpecialStateKind.Normal;
        }

        public static void Reset()
        {
            Level = OperationLevel.CBTC;
            Driving = DrivingMode.CM;
            EnforceBM = EnforceBMMode.AM_CBTC;
            EnforceBMRequested = EnforceBMMode.None;
            Door = DoorMode.MM;
            DeviceCapability = DeviceCapability.Full;
            Localised = false;
            RadioAvailable = false;
            TrainIdentified = false;
            MemoryLocalization = MemoryLocalizationState.None;
            MemoryLocalizationVisible = false;
            IdentityAvailable = false;
            CmAmAvailable = false;
            LocalisedMovementAuthorityValid = false;
            CommunicationBm = false;
            BMRequestPending = false;
            BMForced = false;
            BMActive = false;
            RadioFailure = false;
            RMRMode = false;
            AtcState = AtcOperatingState.Normal;
            OffMode = false;
            Overlay = ScreenOverlay.None;
            Brightness = Math.Max(10, Math.Min(100, Config.DefaultBrightness));
            Volume = Math.Max(0, Math.Min(100, Config.DefaultVolume));
            SignalOpen = false;
            AutoTurnbackAvailable = false;
            AtbActive = false;
            AtbEndChange = false;
            PlatformDoorOpen = false;
            Location = 0;
            SpeedKmh = 0;
            TargetDistanceBar = 0;
            TargetDistanceColor = DistanceGreen;
            HmiPage = 0;
            MovementAuthorityEnd = Config.LessInf;
            EnforceBMDisplay = EnforceBMMode.None;
            EnforceBMRed = false;
            ShowTargetInfo = false;
            TargetSpeedKmh = 0;
            TargetDistanceM = 0;
            EbLevel = EbLevelState.None;
            ATOActive = false;
            ATOState = ATOControlState.NotActive;
            Heartbeat = 0;
            DoorRelease = DoorReleaseState.Closed;
            StopWindow = StopWindowState.None;
            DepartureIndication = DepartureIndicationState.None;
            VehicleInterface.ResetOutputs();
            RecommendSpeedKmh = 0;
            EbPatternSpeedKmh = 0;
            EbState = 4;
            SpecialState = SpecialStateKind.Normal;
            AckBlink = false;
            MessageIndex0 = 0;
            MessageIndex1 = 0;
            MessageIndex2 = 0;
            NewMessageFlag = 0;
            CabActive = false;
        }
    }
}
