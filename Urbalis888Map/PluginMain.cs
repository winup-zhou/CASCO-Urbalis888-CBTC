using System;
using System.Collections.Generic;
using System.IO;

using BveEx.Extensions.PreTrainPatch;
using BveEx.Extensions.SignalPatch;
using BveEx.PluginHost;
using BveEx.PluginHost.Plugins;
using BveTypes.ClassWrappers;

namespace Urbalis888.Map
{
    /// <summary>车载 ATC 上报给轨旁的运行状态；非 Normal 时轨旁按非 CBTC 车处理且不再识别本车。</summary>
    public enum ObcuAtsMode
    {
        Normal = 0,
        Restarting = 1,
        Bypass = 2,
    }

    /// <summary>
    /// Urbalis 888 轨旁 map 插件（WCU 对应物）。
    /// 负责：CBTC 移动授权计算（前车 + 防护点）、玩家列车识别识别与 CBTC 升级条件、
    /// 无线区域、CBTC 区域信号机点灯方案（信号机、主/填充应答器与闭塞一一对应）。
    /// </summary>
    [Plugin(PluginType.MapPlugin)]
    public sealed class UrbalisMapPlugin : AssemblyPluginBase
    {
        static UrbalisMapPlugin()
        {
            MapLog.Reset();
            MapConfig.Load(Path.Combine(MapConfig.PluginDir, "UrbalisMapConfig.ini"));
            WaysideSettings.Load(Path.Combine(MapConfig.PluginDir, MapConfig.WaysideFile));
        }

        // ── OBCU → WCU 输入（由车载插件每帧写入） ─────────────────────
        /// <summary>OBCU 控制级别：0 IXL / 1 BM / 2 CBTC。</summary>
        public int OBCULevel { get; set; } = 0;
        public double SelfTrainLocation { get; set; } = 0;
        public double SelfTrainSpeed { get; set; } = 0;
        /// <summary>玩家列车实际车长 [m]（由 OBCU 提供，用于区域占用与尾部位置计算）。</summary>
        public double SelfTrainLength { get; set; } = 0;
        public TimeSpan CurrentTime { get; set; } = TimeSpan.Zero;
        /// <summary>车载设备是否具备无线电能力（点式= false）。</summary>
        public bool RadioEquipped { get; set; } = false;
        /// <summary>列车是否已完成定位/初始化。</summary>
        public bool Localised { get; set; } = false;
        public bool AtStation { get; set; } = false;
        public bool StopAtPos { get; set; } = false;
        public bool DoorOpen { get; set; } = false;
        /// <summary>
        /// 车载 ATC 状态（ATC 重启/旁路）。非 Normal 时轨旁强制按非 CBTC 车处理：
        /// 不识别、不授予 CBTC 移动授权、不使用 CBTC 点灯方案、不跳站、TDT 按非 CBTC 触发。
        /// </summary>
        public ObcuAtsMode AtsMode { get; private set; } = ObcuAtsMode.Normal;
        public bool AtsInactive => AtsMode != ObcuAtsMode.Normal;

        /// <summary>由车载 ATC 设置重启/旁路状态；进入非 Normal 时立即重置识别与移动授权。</summary>
        public void SetAtsMode(ObcuAtsMode mode)
        {
            if (AtsMode == mode) return;
            AtsMode = mode;
            if (mode != ObcuAtsMode.Normal) ResetTransientState();
            MapLog.Write($"AtsMode: {mode}");
        }

        // ── WCU → OBCU 输出 ─────────────────────────────────────────────
        /// <summary>CBTC 移动授权终点（绝对距离程 [m]），已包含安全余量。</summary>
        public double MovementAuthority
        {
            get
            {
                var ma = movementAuthorityBase;
                if (atbMaRetracted)
                    ma = Math.Min(ma, atbSignalTargetLocation);
                return ma;
            }
            private set => movementAuthorityBase = value;
        }
        /// <summary>
        /// 非 CBTC 备用移动授权：在 CBTC 移动授权基础上再受固定闭塞信号机红灯限制。
        /// 仅用于通信 BM 缺少主应答器时的兜底，不用于 CBTC 列车控制。
        /// </summary>
        public double SignalLimitedMovementAuthority
        {
            get
            {
                var ma = signalLimitedAuthorityBase;
                if (atbMaRetracted)
                    ma = Math.Min(ma, atbSignalTargetLocation);
                return ma;
            }
            private set => signalLimitedAuthorityBase = value;
        }
        /// <summary>卫星识别/CBTC 升级位置阈值（类似 TGMT WCU 的 CanCTCUpgradeLocation）。</summary>
        public double CanUpgradeLocation { get; private set; } = -MapConfig.LessInf;
        /// <summary>轨旁是否已完成玩家列车识别识别。</summary>
        public bool TrainIdentified { get; private set; } = false;
        public bool HeadIdentified { get; private set; } = false;
        /// <summary>前方进路是否开放（最近一架有信号机的闭塞原始显示为开放）。</summary>
        public bool RouteOpen { get; private set; } = true;
        /// <summary>CBTC 移动授权恰好在近处信号机前时，暂不升级 BM/CBTC。</summary>
        public bool UpgradeBlockedBySignal { get; private set; } = false;
        /// <summary>通信 BM 使用的前方下个信号机主应答器数据。</summary>
        public bool HasBmMainAuthority { get; private set; }
        /// <summary>下个信号机实际显示禁止时，通信 BM 的停车/防护限值。</summary>
        public bool HasBmSignalStop { get; private set; }
        public double BmSignalStopPosition { get; private set; }
        public double BmSignalProtectionPosition { get; private set; }
        /// <summary>当前闭塞已被前车占用时，通信 BM 不得授予移动授权。</summary>
        public bool HasBmTrainBlockStop { get; private set; }
        public double BmTrainBlockStopPosition { get; private set; }
        public double BmMainStopPosition { get; private set; }
        public double BmMainProtectionPosition { get; private set; }
        /// <summary>WCU 判定 CBTC 可用（可用于非强制 BM 自动升级）。</summary>
        public bool CanUpgradeToCBTC =>
            !AtsInactive && TrainIdentified && RadioAvailable && IsInCBTCTerritory(SelfTrainLocation)
            && MovementAuthority > SelfTrainLocation + 0.01
            && !UpgradeBlockedBySignal;
        /// <summary>当前是否实际处于 CBTC 信号显示模式（未定位/未识别/无无线时仍按非 CBTC 点灯）。</summary>
        public bool CbtcSignalMode =>
            !AtsInactive && OBCULevel >= 2 && Localised && TrainIdentified && RadioAvailable;
        /// <summary>通信 BM 原地升级条件：已定位的车辆在 CBTC 区域内、无线可用且未被近处信号机阻挡。</summary>
        public bool CanUpgradeToBm =>
            !AtsInactive && RadioAvailable && IsInCBTCTerritory(SelfTrainLocation) && !UpgradeBlockedBySignal
            && (HasBmMainAuthority || HasBmSignalStop || TrainIdentified);
        /// <summary>当前列车前方下一架信号机位置；没有时返回 LessInf。</summary>
        public double NextSignalLocation
        {
            get
            {
                var signal = FindNextSignalSection();
                return signal != null ? signal.Location : MapConfig.LessInf;
            }
        }
        /// <summary>
        /// ATB 激活（换端）开始时记录目标信号机。初始化 EB 持续 2 秒，
        /// 之后信号机点亮并回撤移动授权约 2 秒；期间车载在换端。
        /// </summary>
        public void NotifyAtbActivated(int timeMs)
        {
            atbSignalStartTime = timeMs;
            atbSignalTargetLocation = FindAtbSignalTarget();
            atbSignalActive = false;
            atbMaRetracted = !double.IsNaN(atbSignalTargetLocation);
            if (!double.IsNaN(atbSignalTargetLocation))
            {
                MapLog.Write($"ATB signal: target={atbSignalTargetLocation:F1}, "
                             + $"delay={AtbSignalDelayMs}ms, light={AtbSignalLightMs}ms");
            }
        }
        /// <summary>当前是否处于 ATB 换端后的信号点亮/移动授权回撤窗口。</summary>
        public bool AtbSignalActive => atbSignalActive;
        /// <summary>ATB 换端初始化开始后移动授权是否已回撤到目标信号机。</summary>
        public bool AtbMaRetracted => atbMaRetracted;
        /// <summary>ATB 信号窗口剩余时间（毫秒），0 表示未处于点亮窗口。</summary>
        public double AtbSignalRemainingMs
        {
            get
            {
                if (!atbSignalActive) return 0;
                var elapsed = TimeOfDay.ElapsedMs((int)atbSignalStartTime,
                    (int)CurrentTime.TotalMilliseconds);
                return Math.Max(0, AtbSignalDelayMs + AtbSignalLightMs - elapsed);
            }
        }
        /// <summary>距离 ATB 信号窗口开始还有多少毫秒，0 表示已到或未启动。</summary>
        public double AtbSignalDelayRemainingMs
        {
            get
            {
                if (atbSignalStartTime < 0 || double.IsNaN(atbSignalTargetLocation)) return 0;
                var elapsed = TimeOfDay.ElapsedMs((int)atbSignalStartTime,
                    (int)CurrentTime.TotalMilliseconds);
                return Math.Max(0, AtbSignalDelayMs - elapsed);
            }
        }
        public double AtbSignalTargetLocation => atbSignalTargetLocation;
        private double FindAtbSignalTarget()
        {
            if (WaysideStationId > 0
                && WaysideStationDepartureSignalLocation > SelfTrainLocation + 0.01)
            {
                return WaysideStationDepartureSignalLocation;
            }
            var signal = FindNextSignalSection();
            return signal != null ? signal.Location : double.NaN;
        }
        /// <summary>跳站/重新初始化时清除上次激活瞬态和识别状态。</summary>
        public void ResetTransientState()
        {
            atbSignalStartTime = -1;
            atbSignalTargetLocation = double.NaN;
            atbSignalActive = false;
            atbMaRetracted = false;
            movementAuthorityBase = MapConfig.LessInf;
            signalLimitedAuthorityBase = MapConfig.LessInf;
            CanUpgradeLocation = -MapConfig.LessInf;
            HeadIdentified = false;
            TrainIdentified = false;
        }
        /// <summary>ATB 被提前退出时取消尚未结束的信号/移动授权回撤窗口。</summary>
        public void ClearAtbSignalTransient()
        {
            atbSignalStartTime = -1;
            atbSignalTargetLocation = double.NaN;
            atbSignalActive = false;
            atbMaRetracted = false;
        }
        private void UpdateAtbSignalTransient(int nowMs)
        {
            var active = false;
            var maRetracted = false;
            if (atbSignalStartTime >= 0 && !double.IsNaN(atbSignalTargetLocation))
            {
                var elapsed = TimeOfDay.ElapsedMs((int)atbSignalStartTime, nowMs);
                active = elapsed >= AtbSignalDelayMs
                         && elapsed < AtbSignalDelayMs + AtbSignalLightMs;
                maRetracted = elapsed < AtbSignalDelayMs + AtbSignalLightMs;
            }
            atbMaRetracted = maRetracted;
            if (active != atbSignalActive)
            {
                atbSignalActive = active;
                MapLog.Write(active
                    ? $"ATB signal: ON target={atbSignalTargetLocation:F1}"
                    : "ATB signal: OFF");
            }
        }
        /// <summary>
        /// 头部识别完成条件：已定位、无线可用，下一闭塞空闲，且车头距下一闭塞起始点
        /// 小于轨旁 JSON 配置的最小列车长度。不改变已保存的识别结果。
        /// </summary>
        public bool HeadIdentificationReady
        {
            get
            {
                if (AtsInactive || !Localised || !RadioAvailable) return false;
                var sections = sectionManager?.Sections;
                if (sections == null || sections.Count == 0) return true;
                var firstNextIndex = -1;
                var nextSectionIndex = -1;
                for (var i = 0; i < sections.Count; i++)
                {
                    if (sections[i].Location <= SelfTrainLocation) continue;
                    if (firstNextIndex < 0) firstNextIndex = i;
                    if (!IsIdentificationSectionEligible(i, sections))
                    {
                        // 小于最小车长且位于 CBTC 区域外的计轴区段不能用于列车识别。
                        continue;
                    }
                    nextSectionIndex = i;
                    break;
                }
                if (nextSectionIndex < 0) return true;
                for (var i = firstNextIndex; i <= nextSectionIndex; i++)
                {
                    if (!IsSectionFree(i, sections)) return false;
                }
                return sections[nextSectionIndex].Location - SelfTrainLocation
                       < WaysideSettings.MinTrainLength;
            }
        }
        /// <summary>有效无线可用（设备具备无线电且在无线覆盖区段内）。</summary>
        public bool RadioAvailable =>
            RadioEquipped && IsInRadioZone(SelfTrainLocation);

        // 车站 / 扣车（与 TGMT WCU 保持接口一致，供后续使用）
        public bool TrainHold { get; private set; } = false;
        public bool NextStaPass { get; private set; } = false;
        /// <summary>当前轨旁车站是否为记忆定位起始站（用于 ATC 重启/旁路恢复后决定是否重新开启记忆定位会话）。</summary>
        public bool WaysideStationMemoryLocalization =>
            currentWaysideStation != null && currentWaysideStation.MemoryLocalization;
        public double StationLocation { get; private set; } = 0;
        public TimeSpan DepTime { get; private set; } = TimeSpan.Zero;
        public int CurrentStaIndex { get; private set; } = 0;

        // ── 轨旁设定列表（JSON）下发到 OBCU 的车辆/车站数据 ─────────────
        public int WaysideDeviceCapability => WaysideSettings.Vehicle.DeviceCapability;
        /// <summary>CBTC 信号机灭灯/关闭使用的信号索引。</summary>
        public int SignalOffIndex => WaysideSettings.SignalCancelIndex;
        /// <summary>统一信号机表示下，1/2 为开放，0 或灭灯索引为关闭。</summary>
        public bool IsSignalOpen(int signalIndex) =>
            signalIndex > 0 && signalIndex != WaysideSettings.SignalCancelIndex;
        /// <summary>BM 应答器位置对应的信号机实际是否开放（含扣车强制红灯判断）。</summary>
        public bool IsSignalOpenForBm(int signalIndex, double signalLocation)
        {
            if (signalIndex <= 0 || signalIndex == WaysideSettings.SignalCancelIndex) return false;
            var sections = sectionManager?.Sections;
            if (sections == null) return true;
            for (var i = 0; i < sections.Count; i++)
            {
                if (!(sections[i] is Section section)) continue;
                if (Math.Abs(section.Location - signalLocation) > 1.0) continue;
                if (!SectionHasSignal(section)) return true;
                return IsSignalEffectivelyOpenForBm(section);
            }
            return true;
        }
        /// <summary>
        /// 检查从当前位置到目标信号机之间（不含目标信号机）的所有信号闭塞是否开放。
        /// 填充应答器可能布置在前前个信号机处，不能在中间闭塞未开放时让其越过中间信号机。
        /// </summary>
        public bool IsSignalPathOpenForBm(double fromLocation, double toSignalLocation)
        {
            var sections = sectionManager?.Sections;
            if (sections == null) return true;
            for (var i = 0; i < sections.Count; i++)
            {
                if (!(sections[i] is Section section)) continue;
                if (!SectionHasSignal(section)) continue;
                if (section.Location <= fromLocation + 1.0) continue;
                if (section.Location >= toSignalLocation - 1.0) continue;
                if (!IsSignalEffectivelyOpenForBm(section)) return false;
            }
            return true;
        }
        public double WaysideStationMotionEndpoint => WaysideSettings.StationMotionEndpoint;
        public int WaysideInitialLevel => WaysideSettings.Vehicle.InitialLevel;
        public int WaysideDestination => WaysideSettings.Vehicle.Destination;
        public int WaysideTrainNumber => WaysideSettings.Vehicle.TrainNumber;
        /// <summary>按车站编号从线路 JSON 车站列表读取站名。</summary>
        public string GetStationName(int stationId)
        {
            foreach (var station in WaysideSettings.Stations)
            {
                if (station.Id == stationId) return station.Name;
            }
            return string.Empty;
        }
        /// <summary>
        /// 从指定车站沿 nextStationId 查找下一停靠站；CBTC 下跳过有效跳停车站。
        /// includeCurrent 为 true 时，若当前站本身是停靠站则返回当前站，
        /// 否则返回当前站之后的下一停靠站。
        /// </summary>
        public int GetNextStopStationId(int stationId, bool includeCurrent)
        {
            var stations = WaysideSettings.Stations;
            if (stations.Count == 0 || stationId <= 0) return 0;

            WaysideStation current = null;
            foreach (var station in stations)
            {
                if (station.Id == stationId)
                {
                    current = station;
                    break;
                }
            }
            if (current == null) return 0;
            if (includeCurrent && !IsStationPass(current)) return current.Id;

            var nextId = current.NextStationId;
            for (var guard = 0; guard <= stations.Count && nextId > 0; guard++)
            {
                WaysideStation next = null;
                foreach (var station in stations)
                {
                    if (station.Id == nextId)
                    {
                        next = station;
                        break;
                    }
                }
                if (next == null) return 0;
                if (!IsStationPass(next)) return next.Id;
                nextId = next.NextStationId;
            }
            return 0;
        }
        public IReadOnlyList<WaysideSpeedLimit> WaysideSpeedLimits => WaysideSettings.SpeedLimits;
        /// <summary>JSON 中配置的场景日期；未配置时为 MinValue。</summary>
        public DateTime ScenarioDate => WaysideSettings.ScenarioDate;
        /// <summary>起始车站（按停车点排序后的第一站）是否启用记忆定位；静态轨旁配置。</summary>
        public bool StartMemoryLocalization => WaysideSettings.StartMemoryLocalization;
        /// <summary>是否配置了进路闭塞区域（仅计入校验通过的区间）。</summary>
        public bool HasRouteBlockZones => WaysideSettings.RouteBlockZones.Count > 0;
        /// <summary>当前车头是否位于某个进路闭塞区域的半开区间 [start, end) 内；每个 Tick 更新。</summary>
        public bool InRouteBlockZone { get; private set; }
        public bool HasWaysideStation { get; private set; }
        public int WaysideStationId { get; private set; }
        public int WaysideStationNextId { get; private set; }
        public double WaysideStationStopPosition { get; private set; } = MapConfig.LessInf;
        public int WaysideStationDoorSide { get; private set; }
        public int WaysideStationRouteOpenTime { get; private set; }
        public int WaysideStationDepartureTime { get; private set; }
        public int WaysideStationCloseRequestTime { get; private set; }
        public double WaysideStationPlatformLength { get; private set; }
        public bool WaysideStationAutoTurnback { get; private set; }
        public double WaysideStationAtbValidDistance { get; private set; }
        public double WaysideStationPassDisplayDistance { get; private set; }
        public bool WaysideStationHasPlatformDoors { get; private set; }
        public bool WaysideStationVirtual { get; private set; }
        public double WaysideStationDepartureSignalLocation { get; private set; }
        public bool PsdOpen { get; private set; }
        /// <summary>PSD 状态未知：仅在本车处于站台区域且被追踪前车尚未出清站台时显示。</summary>
        public bool PsdStatusUnknown { get; private set; }
        /// <summary>TDT（站台倒计时器）是否点亮。</summary>
        public bool TdtVisible { get; private set; }
        /// <summary>TDT 显示文本：倒计时秒数或扣车 H。</summary>
        public string TdtText { get; private set; } = "";

        private Scenario scenario;
        private SectionManager sectionManager;
        private Train preTrain;
        private PreTrainPatch preTrainPatch;
        private readonly List<SignalPatch> signalPatches = new List<SignalPatch>();
        private double lastCommunicationTime = -1;
        private double movementAuthorityBase = MapConfig.LessInf;
        private double signalLimitedAuthorityBase = MapConfig.LessInf;
        private const int AtbSignalDelayMs = 2000;
        private const int AtbSignalLightMs = 2000;
        private double atbSignalStartTime = -1;
        private double atbSignalTargetLocation = double.NaN;
        private bool atbSignalActive;
        private bool atbMaRetracted;
        private bool lastHeadIdentified;
        private bool lastTrainIdentified;
        private bool lastRouteOpen = true;
        private WaysideStation currentWaysideStation;
        private readonly Random psdRandom = new Random();
        private bool psdTargetOpen;
        private bool lastDoorOpen;
        private double psdActionTime = -1;
        private double psdActionDelay;
        private double psdActionDuration;
        private double psdStationStopPosition = MapConfig.LessInf;
        private bool psdStateKnown;
        private bool psdDoorClosingStarted;
        private bool psdMoving;
        private WaysideStation tdtStation;
        private double tdtDepartureSignalLocation;
        private TdtTextureSet tdtTextures;
        private int lastWaysideStationId = -1;
        private double lastBmMainBeacon = double.NaN;
        private string lastObcuLevel = "";
        private bool lastUpgradeBlocked;
        private double lastBmBlockedSignal = -1;
        private double lastBmOccupiedBlockSection = double.NaN;
        private double lastRouteBlockLimitSignal = double.NaN;

        public UrbalisMapPlugin(PluginBuilder builder) : base(builder)
        {
            BveHacker.ScenarioCreated += OnScenarioCreated;
            BveHacker.ScenarioClosed += OnScenarioClosed;
        }

        private void OnScenarioCreated(ScenarioCreatedEventArgs e)
        {
            try
            {
                DisposeScenarioObjects();

                scenario = e.Scenario;
                sectionManager = scenario?.SectionManager;
                MapLog.Write($"===== ScenarioCreated {DateTime.Now:yyyy-MM-dd HH:mm:ss} "
                             + $"sections={sectionManager?.Sections?.Count ?? 0}, "
                             + $"beacons={scenario?.Map?.Beacons?.Count ?? 0}, "
                             + $"trains={scenario?.Trains?.Count ?? 0} =====");

                // 前车（他列车）位置用于 BVE 先行列车补丁（可选）
                if (scenario?.Trains != null && !string.IsNullOrEmpty(MapConfig.PreTrainName)
                    && scenario.Trains.TryGetValue(MapConfig.PreTrainName, out var train))
                {
                    preTrain = train;
                }
                // 即使场景没有实际前车，也建立先行列车补丁，用于站台门打开时
                // 在出站信号机闭塞内模拟一辆占用列车，保持 BVE 的闭塞联动关系。
                if (sectionManager != null)
                {
                    preTrainPatch = Extensions.GetExtension<IPreTrainPatchFactory>().Patch(
                        nameof(UrbalisMapPlugin) + ".PreTrain",
                        sectionManager,
                        new PreTrainLocationConverter(this, preTrain, sectionManager));
                }

                // 信号机点灯/灭灯补丁：在 CBTC 区域内统一输出 0/1/2 或灭灯索引
                if (sectionManager?.Sections != null)
                {
                    var factory = Extensions.GetExtension<ISignalPatchFactory>();
                    for (var i = 0; i < sectionManager.Sections.Count; i++)
                    {
                        if (!(sectionManager.Sections[i] is Section section)) continue;
                        if (!SectionHasSignal(section)) continue;
                        var captured = section;
                        signalPatches.Add(factory.Patch(
                            nameof(UrbalisMapPlugin) + ".Signal." + i,
                            captured,
                            source => TransformSignal(captured, source)));
                    }
                }

                MovementAuthority = MapConfig.LessInf;
                SignalLimitedMovementAuthority = MapConfig.LessInf;
                atbSignalStartTime = -1;
                atbSignalTargetLocation = double.NaN;
                atbSignalActive = false;
                atbMaRetracted = false;
                CanUpgradeLocation = -MapConfig.LessInf;
                AtsMode = ObcuAtsMode.Normal;
                TrainIdentified = false;
                HeadIdentified = false;
                RouteOpen = true;
                UpgradeBlockedBySignal = false;
                InRouteBlockZone = false;
                HasBmMainAuthority = false;
                HasBmSignalStop = false;
                HasBmTrainBlockStop = false;
                BmSignalStopPosition = 0;
                BmSignalProtectionPosition = 0;
                BmTrainBlockStopPosition = 0;
                BmMainStopPosition = 0;
                BmMainProtectionPosition = 0;
                lastBmMainBeacon = double.NaN;
                lastBmBlockedSignal = -1;
                lastBmOccupiedBlockSection = double.NaN;
                lastRouteBlockLimitSignal = double.NaN;
                TrainHold = false;
                NextStaPass = false;
                StationLocation = 0;
                DepTime = TimeSpan.Zero;
                CurrentStaIndex = 0;
                currentWaysideStation = null;
                PsdOpen = false;
                PsdStatusUnknown = false;
                PsdInterface.Reset();
                TdtVisible = false;
                TdtText = "";
                tdtStation = null;
                tdtDepartureSignalLocation = 0;
                lastWaysideStationId = -1;
                lastObcuLevel = "";
                lastUpgradeBlocked = false;
                tdtTextures?.Dispose();
                tdtTextures = new TdtTextureSet(scenario);
                psdTargetOpen = false;
                lastDoorOpen = false;
                psdActionTime = -1;
                psdActionDuration = 0;
                psdMoving = false;
                psdStationStopPosition = MapConfig.LessInf;
                psdStateKnown = false;
                psdDoorClosingStarted = false;
                lastCommunicationTime = -1;
                lastHeadIdentified = false;
                lastTrainIdentified = false;
                lastRouteOpen = true;

                // 清空上一场景遗留的车载输入与站台输出，等待第一帧 OBCU 重新写入
                OBCULevel = 0;
                SelfTrainLocation = 0;
                SelfTrainSpeed = 0;
                SelfTrainLength = 0;
                CurrentTime = TimeSpan.Zero;
                RadioEquipped = false;
                Localised = false;
                AtStation = false;
                StopAtPos = false;
                DoorOpen = false;
                HasWaysideStation = false;
                WaysideStationId = 0;
                WaysideStationNextId = 0;
                WaysideStationStopPosition = MapConfig.LessInf;
                WaysideStationDoorSide = 0;
                WaysideStationRouteOpenTime = 0;
                WaysideStationDepartureTime = 0;
                WaysideStationCloseRequestTime = 0;
                WaysideStationPlatformLength = 0;
                WaysideStationAutoTurnback = false;
                WaysideStationAtbValidDistance = 0;
                WaysideStationPassDisplayDistance = 0;
                WaysideStationHasPlatformDoors = false;
                WaysideStationVirtual = false;
                WaysideStationDepartureSignalLocation = 0;
                MapLog.Write($"Signal patches: {signalPatches.Count}");
            }
            catch (Exception ex)
            {
                MapLog.Write("OnScenarioCreated exception: " + ex);
            }
        }

        private void OnScenarioClosed(EventArgs e)
        {
            DisposeScenarioObjects();
            InRouteBlockZone = false;
            tdtTextures?.Dispose();
            tdtTextures = null;
            TdtVisible = false;
            TdtText = "";
            tdtStation = null;
            PsdInterface.Reset();
            scenario = null;
            sectionManager = null;
        }

        private void DisposeScenarioObjects()
        {
            foreach (var patch in signalPatches) patch?.Dispose();
            signalPatches.Clear();
            preTrainPatch?.Dispose();
            preTrainPatch = null;
            preTrain = null;
        }

        public override void Dispose()
        {
            BveHacker.ScenarioCreated -= OnScenarioCreated;
            BveHacker.ScenarioClosed -= OnScenarioClosed;
            DisposeScenarioObjects();
            tdtTextures?.Dispose();
            tdtTextures = null;
            PsdInterface.Reset();
            scenario = null;
            sectionManager = null;
        }

        public override void Tick(TimeSpan elapsed)
        {
            if (scenario == null || sectionManager == null)
            {
                return;
            }

            try
            {
                UpdateRouteBlockState();
                UpdatePlatformDoorSimulation(CurrentTime.TotalMilliseconds);
                SyncPsdInterface();
                UpdateTdt();

                // CC 与 ZC 通信周期：ZC 侧输出（识别/移动授权/站台扣车）按通信周期刷新
            var now = CurrentTime.TotalMilliseconds;
            if (lastCommunicationTime >= 0
                && TimeOfDay.ElapsedMs((int)lastCommunicationTime, (int)now)
                    < MapConfig.CommunicationCycle)
            {
                return;
            }
                lastCommunicationTime = now;
                UpdateAtbSignalTransient((int)now);

                UpdateSectionsAndUpgrade();
                UpdateStationAndHold();
                SyncPsdInterface();
                UpdateMovementAuthority();
                var level = OBCULevel >= 2 ? "CBTC" : OBCULevel == 1 ? "BM" : "IXL";
                if (level != lastObcuLevel || UpgradeBlockedBySignal != lastUpgradeBlocked)
                {
                    MapLog.Write($"OBCU: level={level}, localised={Localised}, radio={RadioAvailable}, "
                                 + $"identified={TrainIdentified}, MA={MovementAuthority:F1}, "
                                 + $"blockedByNearSignal={UpgradeBlockedBySignal}, ats={AtsMode}");
                    lastObcuLevel = level;
                    lastUpgradeBlocked = UpgradeBlockedBySignal;
                }

                if (HeadIdentified != lastHeadIdentified
                    || TrainIdentified != lastTrainIdentified || RouteOpen != lastRouteOpen)
                {
                    MapLog.Write($"Identification: head={HeadIdentified}, "
                                 + $"done={TrainIdentified}, routeOpen={RouteOpen}, "
                                 + $"location={SelfTrainLocation:F1}, MA={MovementAuthority:F1}");
                    lastHeadIdentified = HeadIdentified;
                    lastTrainIdentified = TrainIdentified;
                    lastRouteOpen = RouteOpen;
                }
            }
            catch (Exception ex)
            {
                MapLog.Write("Tick exception: " + ex);
            }
        }

        // ───────────────────────────── 识别 / CBTC 升级 ─────────────────────────────

        private void UpdateSectionsAndUpgrade()
        {
            var sections = sectionManager?.Sections;

            var actualLocation = BveHacker.Scenario?.VehicleLocation?.Location ?? SelfTrainLocation;
            var actualSectionPointer = GetSectionPointer(actualLocation);
            var reportSectionPointer = GetSectionPointer(SelfTrainLocation);
            var positionValid = Localised
                                && Math.Abs(SelfTrainLocation - actualLocation) <= MapConfig.PositionTolerance
                                && actualSectionPointer == reportSectionPointer;
            var radioValid = RadioAvailable;
            var trainLengthForTerritory = SelfTrainLength > 0 ? SelfTrainLength : WaysideSettings.MinTrainLength;
            var territoryValid = IsTrainInCBTCTerritory(
                SelfTrainLocation, SelfTrainLocation - trainLengthForTerritory);

            if (AtsInactive || !positionValid || !radioValid || !territoryValid)
            {
                HeadIdentified = false;
                TrainIdentified = false;
            }
            else
            {
                if (sections == null || sections.Count == 0)
                {
                    // 没有 section.begin 的简化地图：定位/通信/位置报告一致即认为已识别
                    HeadIdentified = true;
                }
                else if (!HeadIdentified && HeadIdentificationReady)
                {
                    // 头部识别完成：车头距下一闭塞起始点小于 JSON 最小车长。
                    HeadIdentified = true;
                }

                TrainIdentified = HeadIdentified;
            }

            if (sections == null || sections.Count == 0)
            {
                CanUpgradeLocation = -MapConfig.LessInf;
            }
            else
            {
                var nextSectionLocation = MapConfig.LessInf;
                for (var i = 0; i < sections.Count; i++)
                {
                    if (sections[i].Location > SelfTrainLocation
                        && IsIdentificationSectionEligible(i, sections))
                    {
                        nextSectionLocation = sections[i].Location;
                        break;
                    }
                }
                CanUpgradeLocation = nextSectionLocation - WaysideSettings.MinTrainLength;
            }
        }

        private int GetSectionIndex(double location, MapFunctionList sections)
        {
            if (sections == null || sections.Count == 0) return -1;
            var index = -1;
            for (var i = 0; i < sections.Count; i++)
            {
                if (sections[i].Location <= location) index = i;
                else break;
            }
            return index;
        }

        private double SectionEnd(int sectionIndex, MapFunctionList sections)
        {
            if (sectionIndex + 1 < sections.Count) return sections[sectionIndex + 1].Location;
            return MapConfig.LessInf;
        }

        private bool IsSectionFree(int sectionIndex, MapFunctionList sections)
        {
            if (sections == null || sectionIndex < 0 || sectionIndex >= sections.Count) return true;
            var start = sections[sectionIndex].Location;
            var end = SectionEnd(sectionIndex, sections);
            if (scenario?.Trains != null)
            {
                foreach (var pair in scenario.Trains)
                {
                    var train = pair.Value;
                    if (train == null || !train.IsEnabled) continue;
                    if (!string.IsNullOrEmpty(MapConfig.PreTrainTrackKey)
                        && train.TrainInfo?.TrackKey != MapConfig.PreTrainTrackKey) continue;
                    var trainHead = train.Location;
                    var trainTail = trainHead - MapConfig.PreTrainLength;
                    if (trainTail < end && trainHead > start) return false;
                }
            }
            return true;
        }

        private bool SectionHasSignal(Section section)
        {
            if (section == null) return false;
            var indexes = section.SignalIndexes;
            if (indexes == null || indexes.Length == 0) return false;
            // 没有信号机的计轴区段不会配置红灯索引（通常全为 2）。
            // 信号机之间可能跨越多个计轴区段，信号机所在 Section.Begin 可有多个 0，
            // 以此作为是否有信号机的判断依据，不读取 Structure/Signal 模型。
            foreach (var index in indexes)
            {
                if (index == 0) return true;
            }
            return false;
        }

        private bool IsIdentificationSectionEligible(int sectionIndex, MapFunctionList sections)
        {
            if (sections == null || sectionIndex < 0 || sectionIndex >= sections.Count) return false;
            var start = sections[sectionIndex].Location;
            // 进路闭塞区域（半开区间 [start, end)）内的计轴区段不参与正常列车识别；
            // 位于区域末端 end 的区段仍可作为正常识别入口。
            if (TryGetRouteBlockZone(start, false, out _)) return false;
            if (IsInCBTCTerritory(start)) return true;
            var end = SectionEnd(sectionIndex, sections);
            return end - start >= WaysideSettings.MinTrainLength;
        }

        /// <summary>判断某个闭塞是否被前行列车的整个车长范围（车尾到车头）占用。</summary>
        private bool IsSectionOccupiedByPrecedingTrain(Section section)
        {
            if (section == null) return false;
            var sections = sectionManager?.Sections;
            if (sections == null) return false;
            var index = GetSectionIndex(section.Location, sections);
            if (index < 0) return false;
            var start = section.Location;
            var end = SectionEnd(index, sections);
            var trains = scenario?.Trains;
            if (trains == null) return false;
            foreach (var pair in trains)
            {
                var train = pair.Value;
                if (train == null || !train.IsEnabled) continue;
                if (!string.IsNullOrEmpty(MapConfig.PreTrainTrackKey)
                    && train.TrainInfo?.TrackKey != MapConfig.PreTrainTrackKey) continue;
                var trainHead = train.Location;
                var trainTail = trainHead - MapConfig.PreTrainLength;
                if (trainTail < end && trainHead > start) return true;
            }
            return false;
        }

        /// <summary>前方最近他列车的车尾位置；没有前方列车时返回 false。</summary>
        private bool TryGetPrecedingTrainTail(out double tail)
        {
            tail = MapConfig.LessInf;
            var trains = scenario?.Trains;
            if (trains == null) return false;
            var nearestHead = double.MaxValue;
            var found = false;
            foreach (var pair in trains)
            {
                var train = pair.Value;
                if (train == null || !train.IsEnabled) continue;
                if (!string.IsNullOrEmpty(MapConfig.PreTrainTrackKey)
                    && train.TrainInfo?.TrackKey != MapConfig.PreTrainTrackKey) continue;
                if (train.Location <= SelfTrainLocation) continue;
                if (train.Location >= nearestHead) continue;
                nearestHead = train.Location;
                tail = train.Location - MapConfig.PreTrainLength;
                found = true;
            }
            return found;
        }

        private int GetSectionPointer(double location)
        {
            var sections = sectionManager?.Sections;
            if (sections == null || sections.Count == 0) return 0;
            var pointer = 0;
            while (pointer < sections.Count && sections[pointer].Location <= location) pointer++;
            return pointer;
        }

        // ───────────────────────────── 无线区域 / 信号灭灯 ─────────────────────────────

        public bool IsInRadioZone(double location)
        {
            if (WaysideSettings.RadioZones.Count == 0) return true;
            foreach (var zone in WaysideSettings.RadioZones)
            {
                if (zone.Contains(location)) return true;
            }
            return false;
        }

        public bool IsInCBTCTerritory(double location)
        {
            foreach (var range in WaysideSettings.Territories)
            {
                if (range.Contains(location)) return true;
            }
            return false;
        }

        private bool IsTrainInCBTCTerritory(double head, double tail)
        {
            foreach (var range in WaysideSettings.Territories)
            {
                if (head > range.Start && tail < range.End) return true;
            }
            return false;
        }

        public double CbtcTerritoryStart => WaysideSettings.TerritoryStart;
        public double CbtcTerritoryEnd => WaysideSettings.TerritoryEnd;
        public IReadOnlyList<MapConfig.Range> CbtcTerritories => WaysideSettings.Territories;

        public bool IsInAlwaysLitZone(double location)
        {
            foreach (var zone in WaysideSettings.AlwaysLitZones)
            {
                if (zone.Contains(location)) return true;
            }
            return false;
        }

        // ───────────────────────────── 进路闭塞（固定闭塞） ─────────────────────────────

        /// <summary>
        /// 查找包含指定位置的进路闭塞区域。includeEnd=false 时使用半开区间 [start, end)，
        /// 用于车头位置与计轴区段起点；includeEnd=true 时包含末端 end，
        /// 用于位于区域末端的信号机（末端信号机属于进路闭塞，始终点亮）。
        /// </summary>
        private static bool TryGetRouteBlockZone(double location, bool includeEnd,
            out MapConfig.Range zone)
        {
            foreach (var range in WaysideSettings.RouteBlockZones)
            {
                if (location < range.Start) continue;
                if (includeEnd ? location <= range.End : location < range.End)
                {
                    zone = range;
                    return true;
                }
            }
            zone = default;
            return false;
        }

        private static bool IsRouteBlockSignalLocation(double location)
            => TryGetRouteBlockZone(location, true, out _);

        /// <summary>
        /// 更新“车头是否处于进路闭塞”状态并记录进入/离开日志（仅状态变化时输出一行）。
        /// </summary>
        private void UpdateRouteBlockState()
        {
            var inZone = TryGetRouteBlockZone(SelfTrainLocation, false, out var zone);
            if (inZone == InRouteBlockZone) return;
            InRouteBlockZone = inZone;
            MapLog.Write(inZone
                ? $"RouteBlock: 进入进路闭塞 [{zone.Start:F1}, {zone.End:F1})，位置={SelfTrainLocation:F1}m"
                : $"RouteBlock: 离开进路闭塞，位置={SelfTrainLocation:F1}m");
        }

        /// <summary>
        /// 信号机控制的固定闭塞：从信号机位置到下一个信号机位置；没有下一个信号机时
        /// 到所在进路闭塞区域末端（区域末端非法时退回 SectionEnd）。
        /// </summary>
        private bool TryGetRouteBlockFixedBlock(Section signalSection,
            out double blockStart, out double blockEnd)
        {
            blockStart = 0;
            blockEnd = 0;
            if (signalSection == null) return false;
            blockStart = signalSection.Location;
            var nextSignal = FindFirstSignalSectionAfter(blockStart);
            var nextSignalLocation = nextSignal != null ? nextSignal.Location : double.NaN;
            var zoneEnd = double.NaN;
            if (TryGetRouteBlockZone(blockStart, true, out var zone)) zoneEnd = zone.End;
            var sectionEnd = double.NaN;
            var sections = sectionManager?.Sections;
            if (nextSignal == null && sections != null)
            {
                var index = GetSectionIndex(blockStart, sections);
                if (index >= 0 && index < sections.Count)
                {
                    sectionEnd = SectionEnd(index, sections);
                }
            }
            blockEnd = ResolveRouteBlockEnd(blockStart, nextSignalLocation, zoneEnd, sectionEnd);
            return blockEnd > blockStart;
        }

        /// <summary>
        /// 进路闭塞固定闭塞终点：优先下一个信号机位置；没有下一个信号机时取所在
        /// 进路闭塞区域末端；区域末端不可用时退回 SectionEnd。
        /// </summary>
        private static double ResolveRouteBlockEnd(double blockStart, double nextSignalLocation,
            double zoneEnd, double sectionEnd)
        {
            if (!double.IsNaN(nextSignalLocation) && nextSignalLocation > blockStart)
            {
                return nextSignalLocation;
            }
            if (!double.IsNaN(zoneEnd) && zoneEnd > blockStart) return zoneEnd;
            if (!double.IsNaN(sectionEnd) && sectionEnd > blockStart) return sectionEnd;
            return blockStart;
        }

        /// <summary>固定闭塞 [blockStart, blockEnd) 与列车 [trainTail, trainHead] 是否重叠。</summary>
        private static bool IsBlockRangeOccupied(double blockStart, double blockEnd,
            double trainHead, double trainTail)
        {
            return blockEnd > blockStart && trainTail < blockEnd && trainHead > blockStart;
        }

        /// <summary>固定闭塞区间被他列车（车尾到车头）占用时返回 true。</summary>
        private bool IsFixedBlockOccupied(double blockStart, double blockEnd)
        {
            if (blockEnd <= blockStart) return false;
            var trains = scenario?.Trains;
            if (trains == null) return false;
            foreach (var pair in trains)
            {
                var train = pair.Value;
                if (train == null || !train.IsEnabled) continue;
                if (!string.IsNullOrEmpty(MapConfig.PreTrainTrackKey)
                    && train.TrainInfo?.TrackKey != MapConfig.PreTrainTrackKey) continue;
                var trainHead = train.Location;
                var trainTail = trainHead - MapConfig.PreTrainLength;
                if (IsBlockRangeOccupied(blockStart, blockEnd, trainHead, trainTail)) return true;
            }
            return false;
        }

        private static int DecideRouteBlockSignal(bool behindSelf, bool blockOccupied, int original)
        {
            if (behindSelf || blockOccupied) return 0;
            return original == 1 ? 1 : 2;
        }

        /// <summary>
        /// 进路闭塞内的信号机显示：始终点亮（绝不灭灯），按列车后方/闭塞占用显示红灯，
        /// 否则显示开放（侧股保留 1，其余 2），覆盖所有点灯方案及特殊灯位、常点灯区域。
        /// </summary>
        private int GetRouteBlockSignal(Section section, int original)
        {
            var behindSelf = section.Location < SelfTrainLocation;
            var blockOccupied = !behindSelf
                && TryGetRouteBlockFixedBlock(section, out var blockStart, out var blockEnd)
                && IsFixedBlockOccupied(blockStart, blockEnd);
            return DecideRouteBlockSignal(behindSelf, blockOccupied, original);
        }

        /// <summary>统一信号机表示：0 禁止越过 / 1 开放侧股 / 2 开放直股；灭灯使用配置索引。</summary>
        private int TransformSignal(Section section, int source)
        {
            if (section == null) return source;
            // ATB 换端初始化 EB 结束后的信号窗口：前方信号机点亮（禁止）。
            if (atbSignalActive
                && Math.Abs(section.Location - atbSignalTargetLocation) <= 0.01)
            {
                return 0;
            }
            // BVE 的先行列车补丁只给出一个车尾位置；信号机红灯范围要覆盖
            // 前行列车整个车长（车尾到车头）经过的所有闭塞。
            if (IsSectionOccupiedByPrecedingTrain(section)) source = 0;
            if (!IsInCBTCTerritory(section.Location)) return source;

            var original = NormalizeSignalAspect(source);
            var display = GetSchemeSignal(section, original);

            // 扣车站或站台门开启时，点亮状态下的出站信号机必须显示红灯；
            // 与 BM 模式下站台门占用的结果保持一致。
            if (display != WaysideSettings.SignalCancelIndex
                && (IsHoldStationSignal(section) || IsPlatformDoorOpenStationSignal(section)))
            {
                display = 0;
            }
            return display;
        }

        private static int NormalizeSignalAspect(int source)
        {
            if (source <= 0) return 0;
            if (source == 1) return 1; // 开放侧股
            if (source == 2) return 2; // 开放直股
            // 兼容旧地图中的其它开放索引；侧股与直股为平行关系，不按大小比较
            return 2;
        }

        private int GetSchemeSignal(Section section, int original)
        {
            // 进路闭塞内的信号机覆盖所有点灯方案（含 alwaysLitZones 与 LitSpecial）：
            // 始终点亮，列车后方或固定闭塞被占用时红灯，否则按占用开放。
            // IsHoldStationSignal / IsPlatformDoorOpenStationSignal 的强制红灯在调用方继续应用。
            if (IsRouteBlockSignalLocation(section.Location))
            {
                return GetRouteBlockSignal(section, original);
            }

            var alwaysLit = IsInAlwaysLitZone(section.Location);
            // 只有已定位、已识别且无线可用才进入 CBTC 点灯方案；
            // 未定位或未识别时即使车载等级显示 CBTC，信号机仍按非 CBTC 方式点灯。
            var selfCbtc = CbtcSignalMode;

            switch (WaysideSettings.SignalScheme)
            {
                // 3.1.1 常态灭灯，非 CBTC 车接近点灯
                case SignalLightingScheme.Dark:
                    if (alwaysLit) return original;
                    if (selfCbtc) return WaysideSettings.SignalCancelIndex;
                    if (section.Location > SelfTrainLocation
                        && section.Location <= SelfTrainLocation + WaysideSettings.SignalApproachDistance)
                    {
                        return original;
                    }
                    return WaysideSettings.SignalCancelIndex;

                // 3.1.2 常态点灯，CBTC 车接近灭灯（越过信号机后恢复红灯）
                case SignalLightingScheme.LitApproachDark:
                    if (!selfCbtc) return original;
                    if (alwaysLit) return original;
                    if (section.Location < SelfTrainLocation) return 0;
                    if (section.Location < MovementAuthority) return WaysideSettings.SignalCancelIndex;
                    return original;

                // 3.2.1 没有特殊灯位的点灯：显示与 CBTC 移动授权保持一致
                case SignalLightingScheme.Lit:
                    if (!selfCbtc) return original;
                    if (section.Location < SelfTrainLocation) return original;
                    if (MovementAuthority > section.Location)
                    {
                        // CBTC 授权已越过信号机时，即使下一闭塞有车占用导致原始信号为红灯，
                        // 也必须把轨旁显示升级为开放，避免与车载授权不一致。
                        // 侧股/直股直接取地图作者写入的信号值（1=侧股，2=直股）。
                        return original == 1 ? 1 : 2;
                    }
                    return 0;

                // 3.2.2 有特殊灯位的点灯：CBTC 列车运行时使用特殊灯位
                case SignalLightingScheme.LitSpecial:
                    if (selfCbtc)
                    {
                        if (IsSectionOccupiedByPrecedingTrain(section)) return 0;
                        // 特殊控制范围不得超过前方最近列车的车尾。
                        if (TryGetPrecedingTrainTail(out var precedingTail)
                            && section.Location > precedingTail) return original;
                        return WaysideSettings.SignalSpecialIndex;
                    }
                    return original;

                default:
                    return original;
            }
        }

        private bool IsHoldStationSignal(Section section)
        {
            if (section == null) return false;
            var current = CurrentTime.TotalMilliseconds;
            foreach (var station in WaysideSettings.Stations)
            {
                if (station.Pass) continue;
                if (station.RouteOpenTime <= 0) continue;
                if (TimeOfDay.RemainingMs((int)current, station.RouteOpenTime) <= 0) continue;
                var holdSignal = FindFirstSignalSectionAfter(station.StopPosition);
                if (holdSignal != null
                    && Math.Abs(holdSignal.Location - section.Location) < 0.01)
                {
                    return true;
                }
            }
            return false;
        }

        private bool IsPlatformDoorOpenStationSignal(Section section)
        {
            if (!PsdOpen || !CbtcSignalMode) return false;
            var station = currentWaysideStation;
            if (station == null || station.Virtual || station.Pass
                || !station.HasPlatformDoors)
            {
                return false;
            }
            var departureSignal = FindFirstSignalSectionAfter(station.StopPosition);
            return departureSignal != null
                   && Math.Abs(departureSignal.Location - section.Location) < 0.01;
        }

        private Section FindFirstSignalSectionAfter(double location)
        {
            var sections = sectionManager?.Sections;
            if (sections == null) return null;
            for (var i = 0; i < sections.Count; i++)
            {
                if (!(sections[i] is Section candidate)) continue;
                if (candidate.Location <= location + 0.001) continue;
                if (!SectionHasSignal(candidate)) continue;
                return candidate;
            }
            return null;
        }

        /// <summary>
        /// 非 CBTC 点灯状态下站台门打开时，返回位于出站信号机闭塞内的模拟先行列车位置，
        /// 让 BVE 按正常闭塞占用关系计算出站信号机及其后方信号机。
        /// </summary>
        private bool TryGetPlatformDoorPhantom(out PreTrainLocation location)
        {
            location = null;
            if (!PsdOpen || CbtcSignalMode) return false;
            if (currentWaysideStation == null
                || !currentWaysideStation.HasPlatformDoors
                || currentWaysideStation.Virtual)
            {
                return false;
            }
            var departureSignal = WaysideStationDepartureSignalLocation;
            if (departureSignal <= 0) return false;
            var sections = sectionManager?.Sections;
            if (sections == null) return false;

            var sectionIndex = -1;
            for (var i = 0; i < sections.Count; i++)
            {
                if (Math.Abs(sections[i].Location - departureSignal) <= 0.01)
                {
                    sectionIndex = i;
                    break;
                }
            }
            if (sectionIndex < 0) return false;

            // 模拟列车车头位于出站信号机后的闭塞内。
            location = new PreTrainLocation(departureSignal + 0.01, sectionIndex);
            return true;
        }

        // ───────────────────────────── 车站 / 扣车 ─────────────────────────────

        /// <summary>
        /// TDT（车站倒计时器）：车门打开后点亮，列车越过出站信号机后熄灭；
        /// 扣车期间显示 H，发车时刻前倒计时，过点后正计时。
        /// </summary>
        private void UpdateTdt()
        {
            bool overtime = false;
            var now = CurrentTime.TotalMilliseconds;
            if (tdtStation == null)
            {
                var station = FindTdtStation();
                if (station != null && !IsStationPass(station))
                {
                    // 非 CBTC 及虚拟站台：列车完整压入站台所在闭塞分区即点亮；
                    // CBTC 实体站台：等待车门打开后点亮。
                    var virtualOrNonCbtc = station.Virtual || OBCULevel < 2 || AtsInactive;
                    var tdtReady = virtualOrNonCbtc
                        ? IsTrainFullyInStationSection(station)
                        : DoorOpen;
                    if (tdtReady)
                    {
                        tdtStation = station;
                        var departureSignal = FindFirstSignalSectionAfter(station.StopPosition);
                        tdtDepartureSignalLocation = departureSignal != null
                            ? departureSignal.Location
                            : station.StopPosition + Math.Max(station.PlatformLength, MapConfig.StationEndDistance);
                        TdtVisible = true;
                        MapLog.Write($"TDT: 站台 {station.Id} 点亮，出站信号机 {tdtDepartureSignalLocation:F0}m, "
                                     + $"level={OBCULevel}, virtual={station.Virtual}, door={DoorOpen}, "
                                     + $"fullSection={IsTrainFullyInStationSection(station)}");
                    }
                }
            }

            if (TdtVisible && tdtStation != null)
            {
                var lowerBound = tdtStation.StopPosition
                                 - Math.Max(tdtStation.PlatformLength, MapConfig.StationEndDistance);
                if (SelfTrainLocation > tdtDepartureSignalLocation || SelfTrainLocation < lowerBound)
                {
                    TdtVisible = false;
                    tdtStation = null;
                    TdtText = "";
                    MapLog.Write("TDT: 列车离开当前车站范围/越过出站信号机，熄灭");
                }
            }

            if (!TdtVisible || tdtStation == null)
            {
                TdtText = "";
            }
            else if (IsStationHoldActive(tdtStation, now))
            {
                TdtText = "H";
            }
            else if (tdtStation.DepartureTime > 0)
            {
                var remain = TimeOfDay.RemainingMs((int)now, tdtStation.DepartureTime) / 1000.0;
                // 发车时间前倒计时；超过发车时间后改为正计时（与 DMI 不同）
                // 倒计时向上取整，避免归零前最后一秒和归零后的第一秒都显示 000。
                overtime = remain <= -1.0;
                TdtText = remain > 0
                    ? ((int)Math.Ceiling(Math.Min(999, remain))).ToString("D3")
                    : ((int)Math.Min(999, -remain)).ToString("D3");
            }
            else
            {
                TdtText = "";
            }

            tdtTextures?.Update(TdtVisible && tdtStation != null ? TdtText : "", overtime);
        }

        /// <summary>列车车头与车尾都位于站台停车点所在闭塞分区内。</summary>
        private bool IsTrainFullyInStationSection(WaysideStation station)
        {
            var sections = sectionManager?.Sections;
            if (sections == null || sections.Count == 0) return false;
            // 停车点恰好位于区段边界时（如虚拟终点站），站台在停车点后方，
            // 应取含站台的上一闭塞，而不是从停车点刚开始的下一闭塞。
            var index = GetSectionIndex(station.StopPosition - 0.01, sections);
            if (index < 0) index = GetSectionIndex(station.StopPosition, sections);
            if (index < 0) return false;
            var start = sections[index].Location;
            var end = SectionEnd(index, sections);
            var length = SelfTrainLength > 0 ? SelfTrainLength : WaysideSettings.MinTrainLength;
            var tail = SelfTrainLocation - length;
            return SelfTrainLocation <= end && tail >= start;
        }

        private WaysideStation FindTdtStation()
        {
            WaysideStation best = null;
            var bestDistance = double.MaxValue;
            foreach (var station in WaysideSettings.Stations)
            {
                var start = Math.Min(station.Location, station.StopPosition)
                            - Math.Max(station.PlatformLength, MapConfig.StationEndDistance);
                var end = Math.Max(station.Location, station.StopPosition)
                          + MapConfig.StationEndDistance;
                var distance = Math.Abs(station.StopPosition - SelfTrainLocation);
                if (SelfTrainLocation >= start && SelfTrainLocation <= end
                    && distance < bestDistance)
                {
                    best = station;
                    bestDistance = distance;
                }
            }
            if (best == null && HasWaysideStation && AtStation && currentWaysideStation != null)
            {
                best = currentWaysideStation;
            }
            return best;
        }

        /// <summary>按车辆当前位置选择对应车站：优先站台区域包含该位置的车站，其次前方最近的停车点。</summary>
        private int GetWaysideStationIndex(double location)
        {
            var stations = WaysideSettings.Stations;
            if (stations.Count == 0) return -1;

            var bestIndex = -1;
            var bestDistance = double.MaxValue;
            for (var i = 0; i < stations.Count; i++)
            {
                var station = stations[i];
                var start = Math.Min(station.Location, station.StopPosition)
                            - Math.Max(station.PlatformLength, MapConfig.StationEndDistance);
                var end = Math.Max(station.Location, station.StopPosition)
                          + MapConfig.StationEndDistance;
                if (location < start || location > end) continue;
                var distance = Math.Abs(station.StopPosition - location);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    bestIndex = i;
                }
            }
            if (bestIndex >= 0) return bestIndex;

            for (var i = 0; i < stations.Count; i++)
            {
                if (stations[i].StopPosition >= location - MapConfig.StationEndDistance)
                {
                    return i;
                }
            }
            return stations.Count - 1;
        }

        /// <summary>JSON 跳站标记或 BVE 车站列表中同一位置的 Pass 标记任一为真即按跳站处理。</summary>
        private bool IsStationPass(WaysideStation station)
        {
            // 跳停仅在 CBTC 等级、已定位且无线可用时生效；
            // BM（无论是否具备通信）和 IXL 都按正常停车站处理。
            return station != null && station.Pass
                   && !AtsInactive
                   && OBCULevel >= 2
                   && Localised
                   && RadioAvailable;
        }

        /// <summary>
        /// 站台门模拟：依照每站设置的开/关门延迟及随机波动，由轨旁统一反馈 PSD 状态。
        /// 关门从 BVE 车门开始关闭时起算延迟，不等待车门完全关闭。
        /// </summary>
        private void UpdatePlatformDoorSimulation(double now)
        {
            var station = currentWaysideStation;
            if (station == null || !station.HasPlatformDoors || station.Virtual)
            {
                PsdOpen = false;
                PsdStatusUnknown = false;
                psdTargetOpen = false;
                psdActionTime = -1;
                psdActionDuration = 0;
                psdMoving = false;
                psdStateKnown = false;
                psdDoorClosingStarted = false;
                lastDoorOpen = DoorOpen;
                return;
            }

            if (Math.Abs(station.StopPosition - psdStationStopPosition) > 1)
            {
                psdStationStopPosition = station.StopPosition;
                PsdOpen = false;
                PsdStatusUnknown = false;
                psdTargetOpen = false;
                psdActionTime = -1;
                psdActionDuration = 0;
                psdMoving = false;
                lastDoorOpen = false;
                psdStateKnown = false;
                psdDoorClosingStarted = false;
            }

            // 站台门联动只在车辆停准（停准标识 + 在站 + 速度约为 0）时由车门状态变化触发；
            // 未停准时同步车门状态并清除关门起始标记，避免恢复停准瞬间把旧状态当成边沿。
            var stoppedAtPlatform = StopAtPos && AtStation && Math.Abs(SelfTrainSpeed) <= 0.01;
            if (!stoppedAtPlatform)
            {
                lastDoorOpen = DoorOpen;
                psdDoorClosingStarted = false;
            }
            else
            {
                var doorClosing = IsAnyCarDoorClosing();
                if (doorClosing)
                {
                    if (!psdDoorClosingStarted && psdTargetOpen)
                    {
                        SchedulePsdAction(false, now, station);
                    }
                    psdDoorClosingStarted = true;
                }
                else if (DoorOpen && psdDoorClosingStarted && !psdTargetOpen)
                {
                    // 关门过程中车门重新打开：恢复站台门打开目标。
                    psdDoorClosingStarted = false;
                    SchedulePsdAction(true, now, station);
                }

                if (DoorOpen != lastDoorOpen)
                {
                    lastDoorOpen = DoorOpen;
                    if (DoorOpen)
                    {
                        psdDoorClosingStarted = false;
                        SchedulePsdAction(true, now, station);
                    }
                    else if (!psdDoorClosingStarted)
                    {
                        // BVE 车门状态不可用或已瞬时关闭时，保留原有 DoorOpen 反馈兜底。
                        SchedulePsdAction(false, now, station);
                    }
                }
            }

            // PSD 状态尚未取得本车反馈时：仅在前车尚未出清站台时显示未知/未锁闭状态
            if (!psdStateKnown)
            {
                // PSD 状态未知只用于提示图标，不参与 PSD 未锁闭 EB
                PsdStatusUnknown = !AtsInactive && OBCULevel >= 2 && Localised && TrainIdentified && RadioAvailable
                                   && IsSelfInPlatformArea(station) && IsPrecedingTrainOnPlatform(station);
                PsdOpen = false;
                psdMoving = false;
                return;
            }
            PsdStatusUnknown = false;

            if (psdActionTime >= 0
                && TimeOfDay.ElapsedMs((int)Math.Round(psdActionTime), (int)Math.Round(now))
                    >= psdActionDelay)
            {
                var elapsed = TimeOfDay.ElapsedMs((int)Math.Round(psdActionTime),
                    (int)Math.Round(now));
                if (elapsed >= psdActionDelay + psdActionDuration)
                {
                    PsdOpen = psdTargetOpen;
                    psdActionTime = -1;
                    psdMoving = false;
                    MapLog.Write($"PSD: 动作完成 {(PsdOpen ? "完全打开" : "完全关闭")}, station={station.Id}");
                }
                else
                {
                    // 已开始动作但尚未到位：站台门仍按“未完全关闭”处理。
                    if (!psdMoving)
                    {
                        MapLog.Write($"PSD: 动作中（未完全关闭）, target={(psdTargetOpen ? "打开" : "关闭")}, "
                                     + $"station={station.Id}");
                    }
                    PsdOpen = true;
                    psdMoving = true;
                }
            }
        }

        private void SchedulePsdAction(bool targetOpen, double now, WaysideStation station)
        {
            var baseDelay = targetOpen ? station.PsdOpenDelay : station.PsdCloseDelay;
            var range = Math.Max(0, station.PsdRandomRange);
            var jitter = range > 0 ? (psdRandom.NextDouble() * 2 - 1) * range : 0;
            var delay = Math.Max(0, baseDelay + jitter);
            var duration = Math.Max(0,
                targetOpen ? station.PsdOpenDuration : station.PsdCloseDuration);
            MapLog.Write($"PSD: 计划{(targetOpen ? "打开" : "关闭")} delay={delay:F0}ms, "
                         + $"duration={duration:F0}ms, station={station.Id}");
            psdTargetOpen = targetOpen;
            psdActionTime = now;
            psdActionDelay = delay;
            psdActionDuration = duration;
            psdStateKnown = true;
            psdMoving = false;
        }

        private bool IsAnyCarDoorClosing()
        {
            var doors = scenario?.Vehicle?.Doors;
            if (doors == null) return false;
            foreach (var side in new[] { DoorSide.Left, DoorSide.Right })
            {
                var sideDoors = doors.GetSide(side);
                if (sideDoors?.CarDoors == null) continue;
                foreach (var carDoor in sideDoors.CarDoors)
                {
                    if (carDoor != null && carDoor.TimeLeftToCompleteClosing > 0)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private void SyncPsdInterface()
        {
            PsdInterface.Update(WaysideStationId, WaysideStationHasPlatformDoors,
                PsdOpen, psdTargetOpen, PsdStatusUnknown, psdMoving);
        }

        private bool IsPrecedingTrainOnPlatform(WaysideStation station)
        {
            // 只有轨旁实际追踪的前车（pretrain.name/trackkey）才参与该判断
            var train = preTrain;
            if (train == null || !train.IsEnabled) return false;
            if (!string.IsNullOrEmpty(MapConfig.PreTrainTrackKey)
                && train.TrainInfo?.TrackKey != MapConfig.PreTrainTrackKey) return false;
            // 站台门状态未知的回退只在明确配置了站台长度时按站台区域判断；
            // 未配置时仅在停车点附近判断，避免在区间内误显示 PSD 状态未知。
            var platformLength = station.PlatformLength > 0 ? station.PlatformLength : 0;
            var platformStart = station.StopPosition - platformLength;
            var platformEnd = station.StopPosition;
            if (train.Location <= SelfTrainLocation) return false;
            var trainTail = train.Location - MapConfig.PreTrainLength;
            return trainTail < platformEnd && train.Location > platformStart;
        }

        private bool IsSelfInPlatformArea(WaysideStation station)
        {
            var platformLength = station.PlatformLength > 0 ? station.PlatformLength : 0;
            var platformStart = station.StopPosition - platformLength;
            var platformEnd = station.StopPosition + MapConfig.StationEndDistance;
            return SelfTrainLocation >= platformStart && SelfTrainLocation <= platformEnd;
        }

        private void UpdateStationAndHold()
        {
            HasWaysideStation = false;
            WaysideStationStopPosition = MapConfig.LessInf;

            // 轨旁设定列表（JSON）：每个车站一条，轨旁直接用停车点选站
            var waysideStations = WaysideSettings.Stations;
            if (waysideStations.Count > 0)
            {
                var waysidePointer = GetWaysideStationIndex(SelfTrainLocation);
                if (waysidePointer < 0) waysidePointer = 0;

                var station = waysideStations[waysidePointer];
                currentWaysideStation = station;
                HasWaysideStation = true;
                if (lastWaysideStationId != station.Id)
                {
                    lastWaysideStationId = station.Id;
                    MapLog.Write($"Station: 车辆位置 {SelfTrainLocation:F1}m -> 车站 {station.Id} "
                                 + $"({station.Name}, stop={station.StopPosition:F1}m)");
                }
                WaysideStationId = station.Id;
                WaysideStationNextId = station.NextStationId;
                WaysideStationStopPosition = station.StopPosition;
                WaysideStationDoorSide = station.DoorSide;
                WaysideStationRouteOpenTime = station.RouteOpenTime;
                WaysideStationDepartureTime = station.DepartureTime;
                WaysideStationCloseRequestTime = station.CloseRequestTime;
                WaysideStationPlatformLength = station.PlatformLength;
            WaysideStationAutoTurnback = station.AutoTurnback;
            WaysideStationAtbValidDistance = station.AtbValidDistance;
            WaysideStationPassDisplayDistance = station.PassDisplayDistance;
                WaysideStationHasPlatformDoors = station.HasPlatformDoors && !station.Virtual;
                WaysideStationVirtual = station.Virtual;
                var departureSignal = FindFirstSignalSectionAfter(station.StopPosition);
                WaysideStationDepartureSignalLocation = departureSignal != null
                    ? departureSignal.Location
                    : station.StopPosition + Math.Max(station.PlatformLength, MapConfig.StationEndDistance);

                NextStaPass = IsStationPass(station);
                StationLocation = station.StopPosition;
                CurrentStaIndex = waysidePointer;
                DepTime = station.DepartureTime > 0
                    ? TimeSpan.FromMilliseconds(station.DepartureTime)
                    : TimeSpan.Zero;

                // 通过站在 BM/IXL 下只是 ATO 不知道跳停而仍按停车站停车，
                // 不应因此被当作扣车车站。
                TrainHold = !station.Pass
                            && SelfTrainLocation <= station.StopPosition + MapConfig.StationEndDistance
                            && IsStationHoldActive(station, CurrentTime.TotalMilliseconds);
                return;
            }

            // 只使用 JSON 轨旁设定；没有车站数据时不做 BVE Stations.csv 兜底
            currentWaysideStation = null;
            NextStaPass = false;
            StationLocation = 0;
            CurrentStaIndex = 0;
            DepTime = TimeSpan.Zero;
            TrainHold = false;
        }

        // ───────────────────────────── CBTC 移动授权 ─────────────────────────────

        private static bool IsStationHoldActive(WaysideStation station, double currentMilliseconds)
        {
            // 有进路开放时间的车站即扣车站，扣车持续到进路开放时间
            if (station.RouteOpenTime <= 0) return false;
            return TimeOfDay.RemainingMs((int)currentMilliseconds, station.RouteOpenTime) > 0;
        }

        /// <summary>
        /// 开门/扣车时回撤后的 MA 终点：优先出站信号机前 SafetyDistance；若该位置落在停车点
        /// 或其后方（出站信号机距停车点不足 SafetyDistance），则至少放到停车点后
        /// stationMotionEndpoint（默认 5m），保证列车能正常停准而不是被 MA 卡在停车点前，
        /// 同时仍位于出站信号机之前。
        /// </summary>
        private static double ResolveStationHoldLimit(double departureSignalLocation, double stopPosition)
        {
            var departureLimit = departureSignalLocation - MapConfig.SafetyDistance;
            // 至少留出 1m 且默认取 stationMotionEndpoint（5m），并不得超过出站信号机。
            var stopLimit = stopPosition + Math.Max(1.0, WaysideSettings.StationMotionEndpoint);
            if (stopLimit > departureSignalLocation) stopLimit = departureSignalLocation;
            return departureLimit < stopLimit ? stopLimit : departureLimit;
        }

        private void UpdateMovementAuthority()
        {
            var ma = MapConfig.LessInf;
            RouteOpen = true;

            // 进路未开放/扣车：MA 终点在停车点后 stationMotionEndpoint 处
            if (TrainHold && !NextStaPass)
            {
                ma = Math.Min(ma, StationLocation + WaysideSettings.StationMotionEndpoint);
            }

            // 开门（含站台门）或扣车状态下，MA 回撤到当前站出站信号机前；
            // 与信号机点灯方案无关（Dark/LitApproachDark/Lit/LitSpecial 均适用）；
            // 初始未定位/未识别本身不触发该回撤。
            // 若出站信号机距停车点不足 SafetyDistance（如转换轨 975m/出站信号 1000m、
            // 各站 1500m/1525m），回撤终点不得落在停车点或其后方，否则列车按正常停车点
            // 进站就会越过 MA 触发 EB、无法停准（扣车 EB 干预速度也无法归零）。
            // 此时 MA 至少放到停车点后 stationMotionEndpoint（默认 5m），仍位于出站信号机前。
            if ((DoorOpen || PsdOpen || TrainHold)
                && currentWaysideStation != null
                && WaysideStationDepartureSignalLocation > SelfTrainLocation)
            {
                ma = Math.Min(ma, ResolveStationHoldLimit(
                    WaysideStationDepartureSignalLocation,
                    currentWaysideStation.StopPosition));
            }

            // 前车 AP 尾部防护（最近的前方他列车）
            var trains = scenario?.Trains;
            if (trains != null)
            {
                foreach (var pair in trains)
                {
                    var train = pair.Value;
                    if (train == null || !train.IsEnabled) continue;
                    if (!string.IsNullOrEmpty(MapConfig.PreTrainTrackKey)
                        && train.TrainInfo?.TrackKey != MapConfig.PreTrainTrackKey) continue;
                    if (train.Location <= SelfTrainLocation) continue;
                    var protectionPoint = train.Location - MapConfig.PreTrainLength - MapConfig.SafetyDistance;
                    ma = Math.Min(ma, protectionPoint);
                }
            }

            // 配置的固定防护点
            foreach (var point in MapConfig.ProtectionPoints)
            {
                if (point <= SelfTrainLocation) continue;
                ma = Math.Min(ma, point - MapConfig.SafetyDistance);
            }

            // 轨旁设定列表中的特殊防护点：到达开放时间后不再限制移动授权
            foreach (var point in WaysideSettings.ProtectionPoints)
            {
                if (point.Location <= SelfTrainLocation) continue;
                if (!point.IsActiveAt((int)CurrentTime.TotalMilliseconds)) continue;
                ma = Math.Min(ma, point.Location - MapConfig.SafetyDistance);
            }

            // 非 CBTC 备用授权仍按固定闭塞信号机红灯截断；CBTC 移动授权不使用固定闭塞红灯，
            // 前车防护只由车尾保护点、扣车/防护点和 CBTC 区域边界决定。
            var signalLimitedMa = ma;
            var sections = sectionManager?.Sections;
            if (sections != null)
            {
                // 进路开放判定：列车前方最近的有信号机的闭塞原始显示是否开放
                for (var i = 0; i < sections.Count; i++)
                {
                    if (!(sections[i] is Section signalSection)) continue;
                    if (signalSection.Location <= SelfTrainLocation) continue;
                    if (!SectionHasSignal(signalSection)) continue;
                    RouteOpen = GetOriginalSignalIndex(signalSection) != 0;
                    break;
                }

                for (var i = 0; i < sections.Count; i++)
                {
                    if (!(sections[i] is Section section)) continue;
                    if (section.Location <= SelfTrainLocation) continue;
                    if (!SectionHasSignal(section)) continue;
                    if (GetOriginalSignalIndex(section) == 0)
                    {
                        signalLimitedMa = Math.Min(signalLimitedMa,
                            section.Location - MapConfig.SafetyDistance);
                        break;
                    }
                }
            }

            // 进路闭塞（固定闭塞）限制：列车位于进路闭塞内时，扫描前方（当前区域内）信号机，
            // 检查其控制的固定闭塞是否被其它 enabled 列车占用；首个被占用闭塞将其信号机前
            // 安全距离作为 MA 上限。该限制对已识别 CBTC 与快速初始化 CBTC（未完成正常识别）均生效。
            var inRouteBlock = TryGetRouteBlockZone(SelfTrainLocation, false, out var routeBlockZone);
            if (inRouteBlock && sections != null)
            {
                Section routeBlockLimitSignal = null;
                var routeBlockLimitBlockStart = 0.0;
                var routeBlockLimitBlockEnd = 0.0;
                for (var i = 0; i < sections.Count; i++)
                {
                    if (!(sections[i] is Section signalSection)) continue;
                    if (signalSection.Location <= SelfTrainLocation) continue;
                    // 只检查当前进路闭塞区域内的信号机（末端信号机位于区域末端，参与固定闭塞保护）。
                    if (signalSection.Location < routeBlockZone.Start
                        || signalSection.Location > routeBlockZone.End) continue;
                    if (!SectionHasSignal(signalSection)) continue;
                    if (!TryGetRouteBlockFixedBlock(signalSection, out var blockStart, out var blockEnd))
                    {
                        continue;
                    }
                    if (!IsFixedBlockOccupied(blockStart, blockEnd)) continue;
                    routeBlockLimitSignal = signalSection;
                    routeBlockLimitBlockStart = blockStart;
                    routeBlockLimitBlockEnd = blockEnd;
                    break;
                }

                if (routeBlockLimitSignal != null)
                {
                    var routeBlockLimit = routeBlockLimitSignal.Location - MapConfig.SafetyDistance;
                    ma = Math.Min(ma, routeBlockLimit);
                    signalLimitedMa = Math.Min(signalLimitedMa, routeBlockLimit);
                    if (double.IsNaN(lastRouteBlockLimitSignal)
                        || Math.Abs(lastRouteBlockLimitSignal - routeBlockLimitSignal.Location) > 0.01)
                    {
                        MapLog.Write($"RouteBlock: MA 被占用闭塞限制，signal={routeBlockLimitSignal.Location:F1}, "
                                     + $"block={routeBlockLimitBlockStart:F1}-{routeBlockLimitBlockEnd:F1}, "
                                     + $"limit={routeBlockLimit:F1}, MA={ma:F1}");
                        lastRouteBlockLimitSignal = routeBlockLimitSignal.Location;
                    }
                }
                else if (!double.IsNaN(lastRouteBlockLimitSignal))
                {
                    lastRouteBlockLimitSignal = double.NaN;
                    MapLog.Write($"RouteBlock: 前方固定闭塞空闲，MA 限制解除，MA={ma:F1}");
                }
            }
            else if (!double.IsNaN(lastRouteBlockLimitSignal))
            {
                lastRouteBlockLimitSignal = double.NaN;
                MapLog.Write($"RouteBlock: 已离开进路闭塞，MA 限制解除，MA={ma:F1}");
            }

            // 识别未完成前不给予 CBTC 移动授权（“列车识别完成后授予 CBTC_MA”）
            var maTrainLength = Math.Max(SelfTrainLength, WaysideSettings.MinTrainLength);
            var trainInCbtcTerritory = IsTrainInCBTCTerritory(
                SelfTrainLocation, SelfTrainLocation - maTrainLength);
            if (AtsInactive || !TrainIdentified || !trainInCbtcTerritory)
            {
                // 进路闭塞内（快速初始化 CBTC）允许未完成正常识别的列车保留 CBTC 移动授权，
                // 但必须已定位且无线可用，且授权终点限制在当前进路闭塞区域的末端。
                if (!AtsInactive && !TrainIdentified && inRouteBlock && Localised && RadioAvailable)
                {
                    ma = Math.Min(ma, routeBlockZone.End);
                    signalLimitedMa = Math.Min(signalLimitedMa, routeBlockZone.End);
                }
                else
                {
                    // CBTC 移动授权的有效性前提：列车仍在 CBTC 区域内且已完成识别。
                    ma = Math.Min(ma, SelfTrainLocation);
                    signalLimitedMa = Math.Min(signalLimitedMa, SelfTrainLocation);
                }
            }

            // 授权终点限制在 CBTC 区域末端之后；额外留出一列车长度，
            // 允许列车尾部出清区域后再失去定位，而不是车头刚到边界就停车。
            var territoryEnd = WaysideSettings.TerritoryEnd;
            if (territoryEnd < MapConfig.LessInf - 1)
            {
                territoryEnd += Math.Max(SelfTrainLength, WaysideSettings.MinTrainLength);
            }
            if (ma >= MapConfig.LessInf - 1 || ma > territoryEnd)
            {
                ma = territoryEnd;
            }
            if (ma < WaysideSettings.TerritoryStart)
            {
                ma = WaysideSettings.TerritoryStart;
            }
            if (signalLimitedMa >= MapConfig.LessInf - 1 || signalLimitedMa > territoryEnd)
            {
                signalLimitedMa = territoryEnd;
            }
            if (signalLimitedMa < WaysideSettings.TerritoryStart)
            {
                signalLimitedMa = WaysideSettings.TerritoryStart;
            }

            MovementAuthority = ma;
            SignalLimitedMovementAuthority = signalLimitedMa;
            UpgradeBlockedBySignal = IsUpgradeBlockedBySignal(ma);
            UpdateBmMainAuthority();
        }

        private void UpdateBmMainAuthority()
        {
            HasBmMainAuthority = false;
            HasBmSignalStop = false;
            HasBmTrainBlockStop = false;
            BmTrainBlockStopPosition = 0;
            BmSignalStopPosition = 0;
            BmSignalProtectionPosition = 0;
            BmMainStopPosition = 0;
            BmMainProtectionPosition = 0;

            // CBTC 移动闭塞允许跟随前车进入同一闭塞；此时降级到通信 BM，
            // 当前固定闭塞仍被前车占用，必须禁止继续授予 BM 移动授权。
            if (TryGetOccupiedCurrentSection(out var currentSectionStart, out var currentSectionEnd))
            {
                HasBmTrainBlockStop = true;
                BmTrainBlockStopPosition = SelfTrainLocation;
                if (double.IsNaN(lastBmOccupiedBlockSection)
                    || Math.Abs(lastBmOccupiedBlockSection - currentSectionStart) > 0.01)
                {
                    lastBmOccupiedBlockSection = currentSectionStart;
                    MapLog.Write($"BmBlock: currentBlock={currentSectionStart:F1}-{currentSectionEnd:F1} "
                                 + $"occupied by preceding train, BM authority={SelfTrainLocation:F1}");
                }
                return;
            }
            lastBmOccupiedBlockSection = double.NaN;

            var signal = FindNextSignalSection();
            if (signal == null) return;
            if (!IsSignalEffectivelyOpenForBm(signal))
            {
                // 下个信号机实际禁止（含扣车强制红灯）时，通信 BM 不能越过它延伸
                HasBmSignalStop = true;
                BmSignalStopPosition = signal.Location - MapConfig.SafetyDistance;
                BmSignalProtectionPosition = signal.Location;
                if (Math.Abs(lastBmBlockedSignal - signal.Location) > 0.01)
                {
                    lastBmBlockedSignal = signal.Location;
                    MapLog.Write($"BmSignal: nextSignal={signal.Location:F1}, displayedStop=true, "
                                 + $"stop={BmSignalStopPosition:F1}, protect={BmSignalProtectionPosition:F1}");
                }
                return;
            }
            lastBmBlockedSignal = -1;

            var beacons = scenario?.Map?.Beacons;
            if (beacons == null) return;
            Beacon mainBeacon = null;
            var bestLocation = double.NegativeInfinity;
            for (var i = 0; i < beacons.Count; i++)
            {
                if (!(beacons[i] is Beacon beacon)) continue;
                if (beacon.Type != 96801) continue;
                if (beacon.Location > signal.Location + 0.01) continue;
                if (beacon.Location < bestLocation) continue;
                bestLocation = beacon.Location;
                mainBeacon = beacon;
            }
            if (mainBeacon == null) return;
            if (!TryDecodeBmMainPoints(mainBeacon, out var stop, out var protection)) return;

            BmMainStopPosition = stop;
            BmMainProtectionPosition = protection;
            HasBmMainAuthority = true;
            if (!lastBmMainBeacon.Equals(mainBeacon.Location))
            {
                lastBmMainBeacon = mainBeacon.Location;
                MapLog.Write($"BmMain: signal={signal.Location:F1}, beacon={mainBeacon.Location:F1}, "
                             + $"sendData={mainBeacon.SendData}, stop={stop:F1}, protect={protection:F1}");
            }
        }

        /// <summary>
        /// 判断玩家当前所在的固定闭塞内是否有前方他列车占用（以他列车车尾和车头与闭塞区间重叠为准）。
        /// </summary>
        private bool TryGetOccupiedCurrentSection(out double sectionStart, out double sectionEnd)
        {
            sectionStart = 0;
            sectionEnd = 0;
            var sections = sectionManager?.Sections;
            if (sections == null || sections.Count == 0) return false;
            var index = GetSectionIndex(SelfTrainLocation, sections);
            if (index < 0 || index >= sections.Count) return false;
            sectionStart = sections[index].Location;
            sectionEnd = SectionEnd(index, sections);
            if (sectionEnd <= sectionStart) sectionEnd = double.PositiveInfinity;

            var trains = scenario?.Trains;
            if (trains == null) return false;
            foreach (var pair in trains)
            {
                var train = pair.Value;
                if (train == null || !train.IsEnabled) continue;
                if (!string.IsNullOrEmpty(MapConfig.PreTrainTrackKey)
                    && train.TrainInfo?.TrackKey != MapConfig.PreTrainTrackKey) continue;
                if (train.Location <= SelfTrainLocation) continue;
                var trainTail = train.Location - MapConfig.PreTrainLength;
                if (trainTail < sectionEnd && train.Location > sectionStart) return true;
            }
            return false;
        }

        private static bool TryDecodeBmMainPoints(Beacon beacon, out double stop, out double protection)
        {
            stop = 0;
            protection = 0;
            var data = beacon.SendData;
            if (data <= 0) return false;
            if (data <= 0xFFFF)
            {
                protection = data;
                stop = protection - MapConfig.SafetyDistance;
                return true;
            }
            const int pointBase = 100000;
            var stopDistance = data / pointBase;
            var protectionDistance = data % pointBase;
            stop = beacon.Location + stopDistance;
            protection = beacon.Location + protectionDistance;
            return true;
        }

        private bool IsSignalEffectivelyOpenForBm(Section section)
        {
            if (section == null) return false;
            var original = GetOriginalSignalIndex(section);
            // 进路闭塞内信号机始终点亮，按固定闭塞占用显示；不能再用 BVE 原始红灯提前判关闭。
            if (IsRouteBlockSignalLocation(section.Location))
            {
                var routeBlockDisplay = GetRouteBlockSignal(section, original);
                if (routeBlockDisplay != WaysideSettings.SignalCancelIndex
                    && IsHoldStationSignal(section))
                {
                    routeBlockDisplay = 0;
                }
                return routeBlockDisplay != 0;
            }
            if (original == 0) return false;
            if (!IsInCBTCTerritory(section.Location)) return true;

            var display = GetSchemeSignal(section, original);
            if (display != WaysideSettings.SignalCancelIndex && IsHoldStationSignal(section))
            {
                display = 0;
            }
            return display != 0;
        }

        private Section FindNextSignalSection()
        {
            var sections = sectionManager?.Sections;
            if (sections == null) return null;
            for (var i = 0; i < sections.Count; i++)
            {
                if (!(sections[i] is Section section)) continue;
                if (section.Location <= SelfTrainLocation) continue;
                if (!SectionHasSignal(section)) continue;
                return section;
            }
            return null;
        }

        private bool IsUpgradeBlockedBySignal(double ma)
        {
            var sections = sectionManager?.Sections;
            if (sections == null) return false;
            for (var i = 0; i < sections.Count; i++)
            {
                if (!(sections[i] is Section section)) continue;
                if (section.Location <= SelfTrainLocation) continue;
                if (!SectionHasSignal(section)) continue;
                var beforeSignal = Math.Abs(ma - (section.Location - MapConfig.SafetyDistance)) <= 1.0
                                   || Math.Abs(ma - section.Location) <= 1.0;
                if (!beforeSignal) continue;
                // “不远”按信号接近区距离判断；远了就不阻止升级
                return section.Location - SelfTrainLocation <= WaysideSettings.SignalApproachDistance;
            }
            return false;
        }

        /// <summary>
        /// 读取 BVE 区间的原始信号显示（与 BveEx SignalPatch 相同的选择逻辑），
        /// 避免被本插件的灭灯补丁影响。
        /// </summary>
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

        private class PreTrainLocationConverter : IPreTrainLocationConverter
        {
            private readonly UrbalisMapPlugin Owner;
            private readonly Train SourceTrain;
            private readonly SectionManager SectionManager;

            public PreTrainLocationConverter(UrbalisMapPlugin owner, Train sourceTrain,
                SectionManager sectionManager)
            {
                Owner = owner;
                SourceTrain = sourceTrain;
                SectionManager = sectionManager;
            }

            public PreTrainLocation Convert(PreTrainLocation source)
            {
                if (Owner != null && Owner.TryGetPlatformDoorPhantom(out var phantom))
                {
                    return phantom;
                }
                if (SourceTrain == null) return source;
                if (!string.IsNullOrEmpty(MapConfig.PreTrainTrackKey)
                    && SourceTrain.TrainInfo?.TrackKey != MapConfig.PreTrainTrackKey) return source;
                // BVE 的前车占用闭塞按车尾位置判断，避免车头刚进入下一闭塞就提前占用。
                var tailLocation = SourceTrain.Location - MapConfig.PreTrainLength;
                return PreTrainLocation.FromLocation(tailLocation, SectionManager);
            }
        }
    }
}
