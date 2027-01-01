using System;
using System.Collections.Generic;
using System.Windows.Forms;

using BveEx.Extensions.Native;
using BveTypes.ClassWrappers;

using MapAtsMode = Urbalis888.Map.ObcuAtsMode;

namespace Urbalis888 {

    public static partial class Urbalis888Ats {

        internal static SpeedLimit nextLimit;

public static SpeedLimit movementEndpoint = SpeedLimit.inf;
public static bool driverEbRequested;
/// <summary>手动手柄（BveEX Handles，仅手动输入）是否在紧急制动位。</summary>
public static bool manualEbRequested;
/// <summary>最终 AtsHandles 中存在、但不是 ATC 自身施加的紧急制动。</summary>
public static bool otherPluginEbRequested;
static bool manualEbLatched;

        public static string AutoDoorOpenDebugText()
        {
            if (autoDoorOpenHandled) return "本停站已处理";
            if (autoDoorOpenZeroSpeedSince < 0) return "未等待";
            var elapsed = TimeOfDay.ElapsedMs(autoDoorOpenZeroSpeedSince, time);
            var remaining = Math.Max(0, Config.AutoDoorOpenDelayMs - elapsed);
            return $"等待 {remaining:F0}ms";
        }

        private const int speedMultiplier = 1;

        static int lastDrawTime = 0;
        static int MsglastShowTime = 0;

        static double lastAcc, lastSpeed, lastlocation=0, lastJudgeTime = 0;
        static bool tractionInterlock;
        static bool waysideInitialLevelApplied;
        static bool atoEngaged;
        static bool atoWasMoving;
        /// <summary>ATO 已停稳并脱开控制，等待下一次 ATO 启动或司机接管；期间在 AM 下保持制动。</summary>
        static bool atoStopHold;
        static bool lastAtoControllingLogged;
        static bool lastAtoHoldBrakeLogged;
        static DepartureIndicationState lastDepartureIndicationLogged;
        static bool tractionCutoff;
        static bool reverseOverrunLatched;
        static double ebAccelLastSpeed;
        static int ebAccelLastTime;
        static double ebMeasuredAccel;
        static bool wheelSlipModerate;
        static bool atoInitTestTriggered;
        static bool atoInitSuccessShown;
        static int atoInitTestStartTime;
        static double autoDoorOpenStopPosition = double.NaN;
        static bool autoDoorOpenHandled;
        static int autoDoorOpenZeroSpeedSince = -1;
        static bool lastAutoTurnbackAvailable;
        /// <summary>通信 BM 丢失无线后，保留既有 BM 授权并转入点式 BM 的降级标志。</summary>
        static bool communicationBmLossFallback;
/// <summary>BM 越过关闭信号机后，等待通过前方信号机并完成下一次头部识别。</summary>
        static bool bmHeadIdentificationPending;
        static double bmHeadIdentificationSignalLocation = double.NaN;
        static bool atoInitSuccessJustShown;
        static double lastCbtcTickLocation = double.NaN;
        static readonly HashSet<int> cbtcTouchedTerritories = new HashSet<int>();

        /// <summary>
        /// 每帧驱动。原来由 BVE 直接调用导出的 Elapse，现在由 BveEX 的
        /// <see cref="BveEx.PluginHost.Plugins.PluginBase.Tick"/> 调用，
        /// 面板/声音数组、车辆状态与手柄位置都改从 <see cref="INative"/> 读取。
        /// </summary>
        internal static void OnTick(TimeSpan elapsed) {
            if (Native == null || !Native.IsAvailable) return;

            var nativeState = Native.VehicleState;
            if (nativeState == null) return;

            var atsPlugin = AtsPlugin;
            var state = nativeState;
            var stateTime = TimeOfDay.Normalize((int)state.Time.TotalMilliseconds);
            location = state.Location;
            time = stateTime;
            nowSpeed = state.Speed;

            var panelArray = Native.AtsPanelArray;
            if (panelArray == null) return;
            var panel = panelArray;
            VehicleInterface.ResetOutputs();
            FlushAtsSounds();

            // 屏幕点按是在 BVE 消息循环里识别出来的，统一放到帧首处理
            DrainScreenClick();

            // ATC 重启/旁路状态机：处理系统键请求、5 秒延时、重启时长、旁路离线分支。
            // 返回 true 表示本帧已由离线分支处理完毕（ATC 不施加任何干预）。
            if (HandleAtcSpecialTick(state, stateTime, panel, atsPlugin)) return;

            var previousSignalMode = UrbalisState.Level;
            var wasAtbActive = UrbalisState.AtbActive;
            atoInitSuccessJustShown = false;
            if (!scenarioDateInitialized && mapPlugin != null)
            {
                scenarioDate = mapPlugin.ScenarioDate;
                scenarioDateInitialized = true;
            }
            // BVE 的时刻跨 0 点会回绕；记录已过天数用于 DMI 日期显示。
            if (scenarioDate != DateTime.MinValue
                && scenarioDate < DateTime.MaxValue.Date
                && lastTimeOfDayForDate >= 0
                && TimeOfDay.Normalize(lastTimeOfDayForDate) - stateTime > TimeOfDay.HalfDayMs)
            {
                scenarioDate = scenarioDate.AddDays(1);
            }
            lastTimeOfDayForDate = stateTime;
            UpdateCbtcLocalization(state.Location, GetTrainLength());

            // 实时估算列车纵向加速度（km/h/s），用于牵引工况下的 EB 曲线小幅度下浮
            {
                var accelDt = TimeOfDay.ElapsedMs(ebAccelLastTime, stateTime);
                if (ebAccelLastTime > 0 && accelDt > 0 && accelDt < 1000)
                {
                    var instantAccel = (state.Speed - ebAccelLastSpeed) * 1000.0 / accelDt;
                    var alpha = 1 - Math.Exp(-accelDt / 250.0);
                    ebMeasuredAccel += (instantAccel - ebMeasuredAccel) * alpha;
                }
                else if (ebAccelLastTime == 0 || accelDt >= 1000)
                {
                    ebMeasuredAccel = 0;
                }
                ebAccelLastSpeed = state.Speed;
                ebAccelLastTime = stateTime;
            }

            // BM 选择框超时自动关闭，不改变预选状态
            if (BMsel && Config.BMSelectTimeout > 0
                && TimeOfDay.ElapsedMs(BMselStartTime, time) >= Config.BMSelectTimeout * 1000)
            {
                BMsel = false;
            }

            // 驾驶室未激活或 ATB 运行时，屏蔽司机的换向/牵引/制动手柄输入。
            bool maskManualHandles = !VehicleInterface.KeySwitchOn || UrbalisState.AtbActive;
            var inputHandles = maskManualHandles ? null : atsPlugin?.Handles;
            var driverInTraction = (inputHandles?.PowerNotch ?? 0) > 0;
            var notchInfo = new NotchInfo
            {
                PowerNotchCount = vehicleSpec.PowerNotches,
                BrakeNotchCount = vehicleSpec.BrakeNotches,
                AtsCancelNotch = vehicleSpec.AtsNotch,
                B67Notch = vehicleSpec.B67Notch,
            };
            var handles = new HandleSet(notchInfo)
            {
                PowerNotch = ATO.TranslateManualPowerNotch(inputHandles?.PowerNotch ?? 0),
                BrakeNotch = inputHandles?.BrakeNotch ?? 0,
                ReverserPosition = inputHandles?.ReverserPosition ?? ReverserPosition.N,
                ConstantSpeedMode = ConstantSpeedMode.Continue,
            };
            var driverEmergencyBrake = handles.BrakeNotch == vehicleSpec.BrakeNotches + 1;
            // 车辆侧请求只复用原有 EB 图标和提示音；不修改 Urbalis 的制动 HandleSet。
            var vehicleEmergencyBrakeRequest = VehicleInterface.EmergencyBrakeRequest;
            // BveEX 的 Handles 只包含手动输入；AtsHandles 才是包含其他插件影响的最终状态。
            // 只有不由手动、车辆侧请求或 ATC 自身状态解释的 AtsHandles EB 才归为其他插件 EB。
            var combinedEmergencyBrake = atsPlugin?.AtsHandles?.BrakeNotch
                                         == vehicleSpec.BrakeNotches + 1;
            var otherPluginEmergencyBrake = combinedEmergencyBrake
                && !driverEmergencyBrake
                && !vehicleEmergencyBrakeRequest
                && !UrbalisState.AtbActive
                && ebState == EbState.None;
            manualEbRequested = driverEmergencyBrake;
            otherPluginEbRequested = otherPluginEmergencyBrake;
            driverEbRequested = driverEmergencyBrake || vehicleEmergencyBrakeRequest
                                 || otherPluginEmergencyBrake;
            var ebCauseActive = false;

            // 掰到后退位即进入 RMR（限制人工后退）模式
            var rmrNow = (int)handles.ReverserPosition == -1;
            if (!VehicleInterface.KeySwitchOn)
            {
                reverseOverrunLatched = false;
            }
            else if (UrbalisState.RMRMode
                     && reverseStartLocation < Config.LessInf
                     && location < reverseStartLocation - Config.ReverseStepDistance)
            {
                // 超过后退监督距离后锁存，手柄离开后退位也不能清除该紧急制动。
                reverseOverrunLatched = true;
            }
            if (rmrNow && !UrbalisState.RMRMode) reverseStartLocation = location;
            else if (!rmrNow) reverseStartLocation = Config.LessInf;
            UrbalisState.RMRMode = rmrNow;
            if (UrbalisState.AtbActive && VehicleInterface.KeySwitchOn)
            {
                // 激活车辆即退出 ATB。
                DeactivateAtb();
            }
            if (UrbalisState.AtbActive
                && (signalMode != OperationLevel.CBTC || !localised
                    || deviceCapability == DeviceCapability.None))
            {
                DeactivateAtb();
            }
            if (UrbalisState.AtbActive)
            {
                driveMode = DrivingMode.AM;
            }
            UrbalisState.OffMode = (int)handles.ReverserPosition == 0 && !UrbalisState.AtbActive;
            UrbalisState.CabActive = VehicleInterface.KeySwitchOn;
            if (!UrbalisState.CabActive && CREWIDsel)
            {
                // 只有驾驶室激活时才允许显示和输入司机号；退激活时关闭输入框，
                // 未确认的输入恢复到打开前的已保存值。
                CREWIDsel = false;
                CrewID = new List<int>(lastCrewID);
            }
            if (UrbalisState.AtbActive && !atbActivationInitStarted
                && atbActivationRequestTime >= 0
                && TimeOfDay.ElapsedMs(atbActivationRequestTime, stateTime)
                >= atbActivationInitDelayMs)
            {
                atbActivationInitStarted = true;
                atbActivationEbFlashStartTime = stateTime;
                mapPlugin?.NotifyAtbActivated(stateTime);
                Log("ATB 换端初始化开始");
                PluginLog.Write("ATB 换端初始化开始");
            }
            var atbActivationEbFlash = UrbalisState.AtbActive
                && atbActivationEbFlashStartTime >= 0
                && TimeOfDay.ElapsedMs(atbActivationEbFlashStartTime, stateTime)
                < atbActivationEbFlashMs;
            UrbalisState.AtbEndChange = atbActivationEbFlash;
            bool directJumpInitCompleted = jumpInitDirectCompleted;
            bool directJumpInitActive = directJumpInitCompleted || jumpInitDirectSuccessPending;
            if (directJumpInitCompleted)
            {
                jumpInitDirectCompleted = false;
                Messages.Clear();
                AddInfoMessage(stateTime, 12);
                Log("ATC 初始化测试进行中（跳站初始手柄不在换向 N + 紧急制动位）");
                PluginLog.Write("ATC 初始化测试进行中（跳站初始手柄不在换向 N + 紧急制动位）");
                atoInitTestStartTime = stateTime;
                atoInitSuccessShown = false;
                atoInitTestTriggered = true;
                jumpInitDirectSuccessPending = true;
                modeAvailableMessageShown = false;
            }
            else if (jumpInitDirectSuccessPending)
            {
                jumpInitDirectSuccessPending = false;
                AddInfoMessage(stateTime, 13);
                Log("ATC 初始化测试成功（跳站直接完成）");
                PluginLog.Write("ATC 初始化测试成功（跳站直接完成）");
                atoInitSuccessShown = true;
                atoInitSuccessJustShown = true;
                atoInitTestCompleted = true;
            }
            if (atoInitDirectStartPending)
            {
                atoInitDirectStartPending = false;
                AddInfoMessage(stateTime, 12);
                Log("ATC 初始化测试进行中");
                PluginLog.Write("ATC 初始化测试进行中");
                atoInitTestTriggered = true;
                atoInitSuccessShown = false;
                atoInitSuccessJustShown = false;
                atoInitDirectSuccessPending = true;
            }
            else if (atoInitDirectSuccessPending)
            {
                atoInitDirectSuccessPending = false;
                AddInfoMessage(stateTime, 13);
                Log("ATC 初始化测试成功");
                PluginLog.Write("ATC 初始化测试成功");
                atoInitSuccessShown = true;
                atoInitSuccessJustShown = true;
                atoInitTestCompleted = true;
                if (!UrbalisState.AtbActive) modeAvailableMessageShown = false;
            }
            if (UrbalisState.CabActive)
            {
                if (!UrbalisState.OffMode) cabOffScreenWakeStart = -1;
            }
            else if (!directJumpInitActive && !UrbalisState.AtbActive)
            {
                if (atoInitScenarioIsJump)
                {
                    if (!(atoInitSuccessShown || atoInitTestCompleted))
                    {
                        // 尚未完成初始化时，跳站流程保持原有行为：重新允许初始化测试。
                        atoInitTestTriggered = false;
                        atoInitSuccessShown = false;
                        atoInitTestStartTime = 0;
                    }
                    else
                    {
                        modeAvailableMessageShown = false;
                        cmAmPromptAfterOffPending = true;
                        cmAmPromptAfterOffSeenOff = false;
                    }
                }
                else
                {
                    // 未跳站时首次激活才执行完整初始化测试；退激活后重新激活
                    // 仅允许提示一次 CM/AM 模式可用，不再重新触发初始化测试。
                    modeAvailableMessageShown = false;
                    if (atoInitTestTriggered && !atoInitSuccessShown && !atoInitBlockedByAtb)
                    {
                        // 首次测试被退激活打断时不再重新开始。
                        atoInitSuccessShown = true;
                    }
                    if (atoInitSuccessShown)
                    {
                        // 已完成初始化的车站再次激活后，CM/AM 提示需等待离开 OFF 模式。
                        cmAmPromptAfterOffPending = true;
                        cmAmPromptAfterOffSeenOff = false;
                    }
                }
            }
            if (UrbalisState.CabActive && !atoInitTestTriggered && !atoInitBlockedByAtb)
            {
                var runFullInitTest = !atoInitTestCompleted
                                      && !atoInitFirstActivationHandled
                                      && atoInitInitialHandlesNeb;
                if (!atoInitScenarioIsJump && !atoInitFirstActivationHandled)
                {
                    atoInitFirstActivationHandled = true;
                    modeAvailableMessageShown = false;
                }
                if (runFullInitTest)
                {
                    AddInfoMessage(stateTime, 12);
                    Log("ATC 初始化测试进行中");
                    PluginLog.Write("ATC 初始化测试进行中");
                    atoInitTestStartTime = stateTime;
                    atoInitSuccessShown = false;
                    atoInitTestTriggered = true;
                }
                else if (!atoInitScenarioIsJump)
                {
                    // 首次激活时初始手柄不是 N + EB：不等待完整测试时长，但仍依次给出
                    // “进行中”和“成功”信息，随后才可用 CM/AM。
                    atoInitTestTriggered = true;
                    atoInitSuccessShown = false;
                    atoInitTestCompleted = false;
                    atoInitDirectStartPending = true;
                }
            }
            if (atoInitTestTriggered && !atoInitSuccessShown
                && !jumpInitDirectSuccessPending
                && !atoInitDirectStartPending && !atoInitDirectSuccessPending
                && !atoInitBlockedByAtb)
            {
                int delayMs = (int)Math.Round(Config.AtcInitSeconds * 1000);
                if (delayMs < 0) delayMs = 0;
                if (TimeOfDay.ElapsedMs(atoInitTestStartTime, time) >= delayMs)
                {
                    AddInfoMessage(stateTime, 13);
                    Log("ATC 初始化测试成功");
                    PluginLog.Write("ATC 初始化测试成功");
                    atoInitSuccessShown = true;
                    atoInitSuccessJustShown = true;
                    atoInitTestCompleted = true;
                }
            }

            double ebSpeed = 0, recommendSpeed = 0, targetSpeed = 0, targetDistance = 0;
            bool forceHideTargetInfo = false;
            double warningSpeed = -1;
            // openETCS A_est1：按当前实测加速度（只取正加速度）计算 T_traction 内的
            // 速度增量 V_delta1。该速度增量作用于 EBI 曲线，而不只限于当前有牵引输出时。
            var tractionEbOffset = 0.0;
            if (Config.TractionCutoffTime > 0 && Config.Acceleration.Count > 0)
            {
                var characteristicAccel = Math.Max(0, ATO.GetMaxAccelAt(Math.Abs(state.Speed)));
                var measuredAccel = Math.Min(Math.Max(0, ebMeasuredAccel), characteristicAccel);
                tractionEbOffset = measuredAccel * (Config.TractionCutoffTime / 1000.0);
            }
            double recommendSpeed_on_dmi = 0;
            if (mapPlugin != null)
            {
                // 轨旁 MAP 可用后首次读取记忆定位站标志，启动会话（保持上电默认级别，仅置 Pending 并清除定位/显示 L）。
                UpdateMemoryLocalizationSession();
                if (mapPlugin.WaysideSpeedLimits != null)
                    trackLimit.SyncWayside(mapPlugin.WaysideSpeedLimits, stateTime);

                if (mapPlugin.WaysideDeviceCapability >= 0)
                {
                    var newCapability = (DeviceCapability)mapPlugin.WaysideDeviceCapability;
                    if (newCapability != deviceCapability)
                    {
                        var oldCapability = deviceCapability;
                        deviceCapability = newCapability;
                        if (oldCapability == DeviceCapability.Full && newCapability != DeviceCapability.Full
                            && signalMode == OperationLevel.CBTC)
                        {
                            UrbalisState.RadioFailure = true;
                            Log("轨旁设定：丢失无线通信能力");
                        }
                        else if (newCapability == DeviceCapability.Full)
                        {
                            UrbalisState.RadioFailure = false;
                        }
                    }
                }
                if (mapPlugin.WaysideDestination >= 0)
                    destination = mapPlugin.WaysideDestination;
                if (mapPlugin.WaysideTrainNumber >= 0)
                    trainNumber = mapPlugin.WaysideTrainNumber;
                if (!waysideInitialLevelApplied && mapPlugin.WaysideInitialLevel >= 0)
                {
                    var initialLevel = (OperationLevel)mapPlugin.WaysideInitialLevel;
                    if (memoryLocalizationActive && memoryLocalizationQuickInitialized)
                    {
                        // 快速初始化已建立 CBTC，延迟到达的轨旁初始级别不得覆盖。
                        Log($"记忆定位: 快速初始化已完成，忽略轨旁初始级别 {initialLevel}");
                        PluginLog.Write($"记忆定位: 快速初始化已完成，忽略轨旁初始级别={initialLevel}（保持 {signalMode}）");
                    }
                    else
                    {
                        signalMode = initialLevel;
                        driveMode = DrivingMode.CM;
                        FixIncompatibleModes();
                    }
                    waysideInitialLevelApplied = true;
                }

                // 列车已驶过停车点后，地图在切到下一站前可能仍短暂报告旧车站；
                // 此时不要重新写回 StationManager，否则会在每个通信周期重复记录“已出站”。
                var waysideStopPassed = mapPlugin.WaysideStationStopPosition > -Config.LessInf
                                        && mapPlugin.WaysideStationStopPosition < Config.LessInf
                                        && location > mapPlugin.WaysideStationStopPosition
                                            + Config.StationEndDistance;
                if (mapPlugin.HasWaysideStation && !waysideStopPassed)
                {
                    var effectivePass = mapPlugin.NextStaPass
                                        && signalMode == OperationLevel.CBTC
                                        && localised
                                        && deviceCapability == DeviceCapability.Full;
                    StationManager.SetWaysideStation(
                (int)Math.Round(mapPlugin.WaysideStationStopPosition),
                effectivePass,
                mapPlugin.WaysideStationDoorSide,
                mapPlugin.WaysideStationRouteOpenTime,
                mapPlugin.WaysideStationDepartureTime,
                mapPlugin.WaysideStationCloseRequestTime,
                mapPlugin.WaysideStationNextId,
                        mapPlugin.WaysideStationPlatformLength,
                        mapPlugin.WaysideStationAutoTurnback,
                        mapPlugin.WaysideStationHasPlatformDoors,
                        mapPlugin.WaysideStationPassDisplayDistance,
                        mapPlugin.WaysideStationVirtual);
                }
            }
            trackLimit.Update(location);
            StationManager.Update(state, doorOpen);

            // ── 与轨旁 map 插件（WCU）通信 ──
            var radioNow = deviceCapability == DeviceCapability.Full;
            if (mapPlugin != null)
            {
                mapPlugin.OBCULevel = (int)signalMode;
                mapPlugin.SelfTrainLocation = state.Location;
                mapPlugin.SelfTrainSpeed = state.Speed;
                mapPlugin.SelfTrainLength = GetTrainLength();
                mapPlugin.CurrentTime = TimeSpan.FromMilliseconds(stateTime);
                mapPlugin.RadioEquipped = deviceCapability == DeviceCapability.Full;
                mapPlugin.Localised = localised;
            mapPlugin.AtStation = Math.Abs(StationManager.NextStation.StopPosition - location) < Config.StationStartDistance;
            mapPlugin.StopAtPos = Math.Abs(StationManager.NextStation.StopPosition - location) < Config.DoorEnableWindow;
                mapPlugin.DoorOpen = doorOpen;
                radioNow = mapPlugin.RadioAvailable;

                if (bmHeadIdentificationPending
                    && location > bmHeadIdentificationSignalLocation + 0.01)
                {
                    if (mapPlugin.HeadIdentificationReady)
                    {
                        bmHeadIdentificationPending = false;
                        Log("通过信号机后完成下一次头部识别，可重新升级 CBTC");
                        PluginLog.Write("通过信号机后完成下一次头部识别，可重新升级 CBTC");
                    }
                }
                UrbalisState.TrainIdentified = mapPlugin.TrainIdentified;
                if (mapPlugin.CanUpgradeToCBTC && signalMode < OperationLevel.CBTC && localised
                    && !bmHeadIdentificationPending && !BMSignalOverrun
                    && !(BMstatus && BMforced))
                {
                    signalMode = OperationLevel.CBTC;
                    RMstatus = false;
                    BMPreselectedInRm = false;
                    FixIncompatibleModes();
                    Log("轨旁列车识别完成，升级到 CBTC");
                }
                else if (signalMode == OperationLevel.IXL && localised
                         && (!RMstatus || BMPreselectedInRm)
                         && UrbalisState.TrainIdentified
                         && deviceCapability == DeviceCapability.Full
                         && radioNow && !UrbalisState.RadioFailure
                         && mapPlugin.CanUpgradeToBm)
                {
                    // 通信 BM：定位后可从 ZC 获得信息，原地升级 BM，无需等待下一主/填充应答器
                    signalMode = OperationLevel.BM;
                    RMstatus = false;
                    BMPreselectedInRm = false;
                    FixIncompatibleModes();
                    Log("通信 BM：已定位，原地升级到 BM");
                }
            }

            // 记忆定位 L 图标显示/隐藏：离开进路闭塞区，或无进路闭塞区配置时正常识别完成。
            UpdateMemoryLocalizationVisibility();

            if (UrbalisState.RadioAvailable && !radioNow
                && signalMode == OperationLevel.CBTC && !UrbalisState.RadioFailure)
            {
                // 进入无无线覆盖区段：丢失 CBTC 移动授权
                UrbalisState.RadioFailure = true;
                Log("无线通信中断，丢失 CBTC 移动授权");
            }
            else if (radioNow)
            {
                UrbalisState.RadioFailure = false;
            }

            CalculatedLimit maximumCurve = null, targetCurve = null, recommendCurve = null;
            SpeedLimit dmiRecommendEndpoint = null;
            bool bmInitialNoAuthority = false;
            var communicationBmAuthority = false;
            if (signalMode != OperationLevel.BM) communicationBmLossFallback = false;

            switch (signalMode) {
                case OperationLevel.IXL:
                    // RM 仅监控最大速度；EB 干预限值直接使用给定 RM 速度
                    // IXL 没有 CBTC/BM 移动授权终点，清除上一模式遗留的终点，
                    // 否则 RM 超速 EB 停车后会被“已越过旧移动授权终点”再次锁存。
                    movementEndpoint = SpeedLimit.inf;
                    stoppingEndpoint = SpeedLimit.inf;
                    ebSpeed = Config.RMSpeed;
                    recommendSpeed = -10;
                    targetDistance = -10;
                    targetSpeed = -10;
                    // IXL 只能与 RM 组合（不存在 CM IXL）：级别一旦落入 IXL，驾驶模式归一到 RM。
                    driveMode = DrivingMode.RM;
                    break;
                case OperationLevel.BM:
                    // BM（点式）
                    if (driveMode == DrivingMode.RM) driveMode = DrivingMode.CM;
                    if (BMSignalOverrun)
                    {
                        // 越过关闭信号机后，无论应答器里的防护点在哪里都立即失去移动授权。
                        communicationBmLossFallback = false;
                        movementEndpoint = new SpeedLimit(0, location);
                        stoppingEndpoint = new SpeedLimit(movementEndpoint.Limit, movementEndpoint.Location);
                    }
                    else if (mapPlugin != null
                        && deviceCapability == DeviceCapability.Full
                        && radioNow
                        && !UrbalisState.RadioFailure
                        && localised)
                    {
                        // 通信 BM：有无线时直接使用 Map 插件从前方下个信号机主应答器
                        // 的 SendData 解码出的停车点/防护点，不需要再刷应答器。
                        if (mapPlugin.HasBmTrainBlockStop)
                        {
                            // 当前闭塞被前车占用时通信 BM 不授予向前的移动授权；
                            // 与 BM 初始无有效授权相同，按无授权显示处理，不按超速/越过信号机。
                            var stop = Math.Min(location, mapPlugin.BmTrainBlockStopPosition);
                            movementEndpoint = new SpeedLimit(0, stop);
                            stoppingEndpoint = new SpeedLimit(0, stop);
                            bmInitialNoAuthority = true;
                        }
                        else if (mapPlugin.HasBmMainAuthority)
                        {
                            stoppingEndpoint = new SpeedLimit(0, mapPlugin.BmMainStopPosition);
                            movementEndpoint = new SpeedLimit(0, mapPlugin.BmMainProtectionPosition);
                        }
                        else if (mapPlugin.HasBmSignalStop)
                        {
                            stoppingEndpoint = new SpeedLimit(0, mapPlugin.BmSignalStopPosition);
                            movementEndpoint = new SpeedLimit(0, mapPlugin.BmSignalProtectionPosition);
                        }
                        else
                        {
                            // 主应答器不可用时仍使用受信号机限制的兜底授权
                            movementEndpoint = mapPlugin.SignalLimitedMovementAuthority >= Config.LessInf - 1
                                ? SpeedLimit.inf
                                : new SpeedLimit(0, mapPlugin.SignalLimitedMovementAuthority);
                            stoppingEndpoint = new SpeedLimit(movementEndpoint.Limit, movementEndpoint.Location);
                        }
                        communicationBmAuthority = true;
                        communicationBmLossFallback = false;
                    }
                    else if (UrbalisState.CommunicationBm)
                    {
                        // 通信 BM 失去无线（或通信能力）时转入点式 BM：
                        // 保留上一周期的 BM 授权边界，不用“未识别”把授权立即清零造成 EB。
                        if (!communicationBmLossFallback)
                        {
                            Log("通信 BM 丢失无线，保持既有 BM 授权并转入点式 BM");
                            PluginLog.Write("通信 BM 丢失无线，保持既有 BM 授权并转入点式 BM");
                        }
                        communicationBmLossFallback = true;
                    }
                    // 点式 BM 在已定位并收到主/填充应答器时即可使用其授权；
                    // 头部识别只约束 CBTC 升级，不应清掉已经由应答器建立的 BM 授权。
                    var hasBmBeaconAuthority = BMMainValid || BMFillValid;
                    if (!communicationBmAuthority
                        && (!localised
                            || (mapPlugin != null && !mapPlugin.TrainIdentified
                                && !hasBmBeaconAuthority
                                && !communicationBmLossFallback)))
                    {
                        // 未定位，或未识别且没有有效 BM 应答器授权时，没有移动授权。
                        movementEndpoint = new SpeedLimit(0, location);
                        stoppingEndpoint = new SpeedLimit(movementEndpoint.Limit, movementEndpoint.Location);
                        bmInitialNoAuthority = true;
                    }
                    var bmStopLimit = stoppingEndpoint.Location > -Config.LessInf
                                      && stoppingEndpoint.Location < Config.LessInf
                        ? stoppingEndpoint
                        : movementEndpoint;
                    // 推荐速度按停车点计算；目标速度和紧急制动干预速度按防护点计算。
                    dmiRecommendEndpoint = bmStopLimit;
                    maximumCurve = CalculatedLimit.Calculate(location,
                        Config.EbPatternDeceleration, Config.RecommendSpeedOffset, movementEndpoint, trackLimit);
                    // BM 的目标速度始终按防护点计算，停车点只用于其他停车控制。
                    targetCurve = CalculatedLimit.Calculate(location,
                        Config.EbPatternDeceleration, 0, movementEndpoint, trackLimit);
                    recommendCurve = CalculatedLimit.Calculate(location,
                        Config.RecommendDeceleration, 0, StationManager.RecommendCurve(),
                        bmStopLimit, trackLimit);
                    break;
                case OperationLevel.CBTC:
                    // CBTC（连续式）

                    if (BMSignalOverrun)
                    {
                        movementEndpoint = new SpeedLimit(0, location);
                        stoppingEndpoint = new SpeedLimit(movementEndpoint.Limit, movementEndpoint.Location);
                    }
                    else if (UrbalisState.RadioFailure)
                    {
                        // 无线故障：CBTC 中丢失无线即丢失移动授权
                        movementEndpoint = new SpeedLimit(0, location);
                    }
                    else if (mapPlugin != null)
                    {
                        movementEndpoint = mapPlugin.MovementAuthority >= Config.LessInf - 1
                            ? SpeedLimit.inf
                            : new SpeedLimit(0, mapPlugin.MovementAuthority);
                    }
                    else
                    {
                        movementEndpoint = StationManager.CBTCEndpoint();
                    }
                    if (driveMode == DrivingMode.RM) driveMode = DrivingMode.CM;
                    if (mapPlugin != null)
                    {
                        // CBTC 移动授权由轨旁 map 插件计算（含前车 AP 尾部与防护点）
                        maximumCurve = CalculatedLimit.Calculate(location,
                            Config.EbPatternDeceleration, Config.RecommendSpeedOffset, movementEndpoint, trackLimit);
                        targetCurve = CalculatedLimit.Calculate(location,
                            Config.EbPatternDeceleration, 0, movementEndpoint, trackLimit);
                        recommendCurve = CalculatedLimit.Calculate(location,
                            Config.RecommendDeceleration, 0, StationManager.RecommendCurve(), movementEndpoint, trackLimit);
                    }
                    else
                    {
                        // 没有 map 插件时的旧车载计算（兼容）
                        maximumCurve = CalculatedLimit.Calculate(location,
                            Config.EbPatternDeceleration, Config.RecommendSpeedOffset, movementEndpoint,
                            trackLimit);
                        targetCurve = CalculatedLimit.Calculate(location,
                            Config.EbPatternDeceleration, 0, movementEndpoint,
                            trackLimit);
                        recommendCurve = CalculatedLimit.Calculate(location,
                            Config.RecommendDeceleration, 0, StationManager.RecommendCurve(),
                            movementEndpoint, trackLimit);
                    }
                    break;
                default:
                    // fallback
                    ebSpeed = Config.MaxSpeed;
                    recommendSpeed = -10;
                    targetSpeed = 0;
                    targetDistance = -10;
                    break;
            }
            // 黄色指针使用推荐速度曲线；它不使用司机最大常用制动曲线。
                var dmiRecommendCurve = maximumCurve == null
                    ? null
                    : CalculatedLimit.Calculate(location, Config.RecommendDeceleration, 0,
                        dmiRecommendEndpoint ?? movementEndpoint, trackLimit);
            if (maximumCurve != null) {
                // BM / CBTC 有速度曲线
                var ebBaseSpeed = Math.Min(Config.MaxSpeed, Math.Max(0, maximumCurve.CurrentTarget));
                ebSpeed = ebBaseSpeed;
                if (tractionEbOffset > 0)
                {
                    ebSpeed = Math.Max(0, ebSpeed - tractionEbOffset);
                }
                // ATO 控制目标不使用牵引切除提前量：实测加速度→tractionEbOffset→推荐速度
                // 的反馈会形成牵引/制动闭环振荡；EB 触发与指针（ebSpeed）仍保留提前量，
                // ATO 目标仍至少比 EBI 低 RecommendSpeedOffset（默认 5km/h）。
                recommendSpeed = Math.Min(ebBaseSpeed + Config.RecommendSpeedOffset,
                    Math.Max(0, recommendCurve.CurrentTarget));
                recommendSpeed_on_dmi = Math.Min(ebSpeed + Config.RecommendSpeedOffset,
                    Math.Max(0, dmiRecommendCurve.CurrentTarget));
                // openETCS 风格：当前顶棚限速由 CSM 处理，目标制动曲线只使用当前位置之后的限速点。
                var targetTrackLimit = trackLimit.FutureOnly(location);
                var targetOnlyCurve = CalculatedLimit.Calculate(location,
                    Config.EbPatternDeceleration, Config.RecommendSpeedOffset,
                    movementEndpoint, targetTrackLimit);
                var targetOnlySpeed = Math.Max(0, targetOnlyCurve.CurrentTarget - tractionEbOffset);
                // TSM 警告曲线：由 EB 触发曲线和司机反应距离推导，用于指针变黄/告警
                var tsmWarningSpeed = Math.Min(ebSpeed, targetOnlySpeed);
                if (Config.ReactionTime > 0)
                {
                    for (var i = 0; i < 3; i++)
                    {
                        var reactionDistance = Math.Max(0, tsmWarningSpeed) / 3.6
                            * (Config.ReactionTime / 1000.0);
                        var shiftedCurve = CalculatedLimit.Calculate(location + reactionDistance,
                            Config.EbPatternDeceleration, Config.RecommendSpeedOffset,
                            movementEndpoint, trackLimit.FutureOnly(location + reactionDistance));
                        var shiftedEb = Math.Max(0,
                            Math.Min(Config.MaxSpeed, shiftedCurve.CurrentTarget) - tractionEbOffset);
                        tsmWarningSpeed = Math.Min(tsmWarningSpeed, shiftedEb);
                    }
                }
                // CSM 警告曲线：使用 openETCS 的 dV_ebi / dV_warning 速度相关裕量。
                var warningMargin = Math.Max(0, DvEbiForV(ebSpeed) - DvWarningForV(ebSpeed));
                var csmWarningSpeed = Math.Max(0, ebSpeed - warningMargin);
                var activeLimit = trackLimit.GetActiveLimit(location);
                var ceilingSpeed = Math.Min(Config.MaxSpeed,
                    activeLimit >= Config.LessInf ? Config.MaxSpeed : activeLimit);
                var inTsm = targetOnlySpeed < ceilingSpeed - 1e-6;
                warningSpeed = inTsm ? tsmWarningSpeed : csmWarningSpeed;
                nextLimit = targetCurve.NextLimit;
                targetDistance = targetCurve.NextLimit.Location - location;
                targetSpeed = targetCurve.NextLimit.Limit;
                if (location > movementEndpoint.Location) {
                    // 如果已冲出移动授权终点，立即停车

                    recommendSpeed = 0;
                    ebSpeed = 0;

                }
            }
            if (signalMode == OperationLevel.IXL)
            {
                // RM 仅监控最大速度（CSM）：警告限值从 EB 干预限值向下取警告裕量。
                warningSpeed = Math.Max(0, Config.RMSpeed - Config.CsmWarningOffset);
            }

            nowSpeed = state.Speed;
            UrbalisState.Location = state.Location;
            UrbalisState.SpeedKmh = state.Speed;
            UrbalisState.MovementAuthorityEnd = movementEndpoint.Location;
            UrbalisState.Sync(signalMode, driveMode, doorMode, localised);
            UrbalisState.DeviceCapability = deviceCapability;
            UrbalisState.RadioAvailable = radioNow;
            // 快速初始化 CBTC 在进路闭塞区内尚未完成正常头部识别时，轨旁仍按固定闭塞
            // 授予受限 CBTC MA（已定位、无线电正常、授权终点在车前）；该状态按有效 CBTC
            // 授权运行，不套用“未识别 = EB 3km/h / 隐藏站名”的普通未识别逻辑。
            // 离开进路闭塞区、失去无线或授权终点不在车前时本判定立即失效。
            var quickInitRouteBlockAuthority = HasQuickInitializationRouteBlockAuthority();
            if (quickInitRouteBlockAuthority) UrbalisState.TrainIdentified = true;
            UrbalisState.IdentityAvailable = localised && UrbalisState.TrainIdentified
                                             && UrbalisState.CommunicationHealthy;
            UrbalisState.CommunicationBm = signalMode == OperationLevel.BM
                                           && deviceCapability == DeviceCapability.Full
                                           && radioNow && !UrbalisState.RadioFailure;
            UrbalisState.BMActive = BMstatus;
            UrbalisState.BMForced = BMforced;
            // 定位且具备有效移动授权后才提示 CM/AM 可用
            var movementAuthorityValid = signalMode > OperationLevel.IXL
                && movementEndpoint != null
                && movementEndpoint.Location > location + 0.01
                && (signalMode == OperationLevel.CBTC
                    ? (mapPlugin == null || mapPlugin.TrainIdentified || quickInitRouteBlockAuthority)
                    : (signalMode == OperationLevel.BM
                        && (communicationBmAuthority
                            || (stoppingEndpoint != null
                                && stoppingEndpoint.Location > location + 0.01
                                && stoppingEndpoint.Location < Config.LessInf - 1))));
            UrbalisState.LocalisedMovementAuthorityValid = localised
                && deviceCapability != DeviceCapability.None
                && movementAuthorityValid;
            var hasValidMovementAuthority = !UrbalisState.OffMode && !UrbalisState.RMRMode
                                            && movementAuthorityValid;
            var cmAmBaseAvailable = !UrbalisState.OffMode && !UrbalisState.RMRMode
                                    && localised && deviceCapability != DeviceCapability.None
                                    && hasValidMovementAuthority;
            UrbalisState.CmAmAvailable = cmAmBaseAvailable
                                         && atoInitSuccessShown;
            if (cmAmPromptAfterOffPending && UrbalisState.CabActive)
            {
                cmAmPromptAfterOffSeenOff = true;
            }
            var allowCmAmPrompt = !cmAmPromptAfterOffPending
                || (cmAmPromptAfterOffSeenOff && !UrbalisState.OffMode);
            // 提示必须发生在 CM/AM 确实可用的时刻：驾驶室激活、未处于 OFF/RMR、
            // 已定位、具备有效移动授权且初始化已成功。
            var cmAmPromptAvailable = UrbalisState.CabActive
                && UrbalisState.CmAmAvailable
                && localised
                && deviceCapability != DeviceCapability.None
                && hasValidMovementAuthority
                && !UrbalisState.OffMode
                && !UrbalisState.RMRMode;
            if (cmAmPromptAvailable
                && !atoInitSuccessJustShown
                && !modeAvailableMessageShown
                && allowCmAmPrompt)
            {
                if (Messages.Count > 0 && Messages[Messages.Count - 1].Item3 > 0)
                {
                    Messages.Add(new Tuple<int, int, int>(
                        Messages[Messages.Count - 1].Item1, Messages[Messages.Count - 1].Item2, 0));
                    Messages.RemoveAt(Messages.Count - 2);
                }
                Messages.Add(new Tuple<int, int, int>(stateTime, 1, 2));
                MsglastShowTime = stateTime;
                modeAvailableMessageShown = true;
                if (cmAmPromptAfterOffPending)
                {
                    cmAmPromptAfterOffPending = false;
                    cmAmPromptAfterOffSeenOff = false;
                }
            }
            if (UrbalisState.RadioFailure && signalMode != OperationLevel.CBTC)
            {
                // 离开 CBTC（按 RM 转入 RM 模式等）后无线故障降级流程结束
                UrbalisState.RadioFailure = false;
            }

            // 显示速度、预选模式、驾驶模式、控制级别、车门模式
            UrbalisState.SpecialState = SpecialStateKind.Normal;

            // Urbalis 模式/预选显示：
            //   BM 选择框显示期间保持之前的显示不变；
            //   预选显示只跟随司机选择结果，不因信号级别在未选择 BM 时自动变成 AM-BM。
            //   强制 BM 稳态显示 AM-BM；非强制 BM 在升级 CBTC 前闪烁 AM-BM，升级后显示 AM-CBTC。
            var bmBlink = time % 1000 < 500;
            if (!BMsel)
            {
                if (BMstatus && BMforced)
                {
                    UrbalisState.EnforceBMDisplay = EnforceBMMode.AM_BM;
                }
                else if (BMstatus && !BMforced)
                {
                    UrbalisState.EnforceBMDisplay = signalMode != OperationLevel.CBTC
                        ? (bmBlink ? EnforceBMMode.AM_BM : EnforceBMMode.None)
                        : EnforceBMMode.AM_CBTC;
                }
                else
                {
                    UrbalisState.EnforceBMDisplay = EnforceBMMode.AM_CBTC;
                }
            }
            UrbalisState.EnforceBMRed = BMforced;

            // 显示目标速度、建议速度、干预速度
            if (doorOpen) {
                targetDistance = 0;
                targetSpeed = -10;
            }
            UrbalisState.TargetDistanceBar = distanceToPixel(targetDistance);
            // 目标速度/距离条按距离显示：目标在配置距离内，且当前速度不低于目标速度。
            if (UrbalisState.ShouldShowTargetInfo(targetDistance, targetSpeed, state.Speed))
            {
                UrbalisState.ShowTargetInfo = true;
            }
            else
            {
                UrbalisState.ShowTargetInfo = false;
            }
            UrbalisState.TargetDistanceM = targetDistance;

            distanceToColor(targetSpeed, targetDistance);
            targetSpeed = Math.Min(targetSpeed, Config.MaxSpeed);
            UrbalisState.TargetSpeedKmh = (int)targetSpeed;
            UrbalisState.EbState = 4;

            // 显示出发与屏蔽门信息
            var commHealthy = radioNow && !UrbalisState.RadioFailure;
            // PSD 状态只有在通信有效、已定位且已完成识别时才对车载有效。
            UrbalisState.PlatformDoorOpen = mapPlugin != null && mapPlugin.PsdOpen
                                            && UrbalisState.IdentityAvailable;
            var atStopPosition = Math.Abs(StationManager.NextStation.StopPosition - location) < Config.DoorEnableWindow
                                 && !StationManager.NextStation.Pass;
            // 停稳判定使用小阈值，避免 BVE 在停车点速度微小抖动导致发车指示/M6 在 Waiting 与 None 间闪烁。
            var stoppedForDisplay = Math.Abs(state.Speed) <= 0.1;
            // 开门后至少等待配置时长（默认且最小 5 秒），才允许发出关门请求/显示请求关门图标。
            var closeRequestActive = doorOpen
                && StationManager.NextStation.CloseRequestTime > 0
                && TimeOfDay.IsAtOrAfter(time, StationManager.NextStation.CloseRequestTime)
                && TimeOfDay.ElapsedMs(doorOpenTime, time)
                    >= Config.DoorCloseRequestDelaySeconds * 1000;
            // 当前站进路未开放即 TrainHold；扣车图标只在车辆已停稳且位于站内时显示。
            // BM 模式下没有扣车概念。
            var holdIndication = signalMode == OperationLevel.CBTC && mapPlugin?.TrainHold == true;
            // 自动开门/关门只在当前真实处于 CBTC 时执行；OFF、RMR 不执行。
            var cbtcDoorControl = !UrbalisState.OffMode && !UrbalisState.RMRMode
                                  && signalMode == OperationLevel.CBTC;
            // 门使能旁路打开时自动门控不执行：不输出自动模式标志，也不发送自动开关门请求，
            // 由司机在车辆侧手动操作（门模式选择本身保持不变）。
            var automaticDoorOpenMode = cbtcDoorControl
                && !VehicleInterface.DoorEnableBypass
                && (doorMode == DoorMode.AM || doorMode == DoorMode.AA);
            var automaticDoorCloseMode = cbtcDoorControl
                && !VehicleInterface.DoorEnableBypass
                && doorMode == DoorMode.AA;
            VehicleInterface.AutomaticDoorOpenMode = automaticDoorOpenMode;
            VehicleInterface.AutomaticDoorCloseMode = automaticDoorCloseMode;
            var atbTransientPending = UrbalisState.AtbActive
                && (!atbActivationInitStarted
                    || (mapPlugin != null && mapPlugin.AtbMaRetracted));
            // 发车倒计时剩余不超过 departureallowleadseconds 秒时即视为允许发车，
            // 不必等到倒计时归零；到达计划发车时刻后仍保持允许。
            var departureTime = StationManager.NextStation.DepartureTime;
            var departureLeadMs = Math.Max(0, Config.DepartureAllowLeadSeconds * 1000);
            var departureAllowedByTime = departureTime > 0
                && TimeOfDay.RemainingMs(time, departureTime) <= departureLeadMs;
            if (!cbtcDoorControl)
            {
                // OFF/RMR/BM/IXL 下不保留自动门输出，避免切换模式时残留触发。
                VehicleInterface.AutomaticDoorOpenLeft = false;
                VehicleInterface.AutomaticDoorOpenRight = false;
                VehicleInterface.AutomaticDoorCloseLeft = false;
                VehicleInterface.AutomaticDoorCloseRight = false;
            }
            if (!StationManager.Departed && signalMode > OperationLevel.IXL && commHealthy
                && !UrbalisState.CommunicationBm
                && !UrbalisState.OffMode && !UrbalisState.RMRMode) {
                if (stoppedForDisplay && atStopPosition) {
                    // M6 优先级（从上到下）：请求关门 > 允许发车 > 扣车/等待 > 其它
                    if (doorOpen && closeRequestActive && StationManager.Arrived) {
                        // CBTC 的 AA 模式不显示请求关门图标，直接向车辆侧请求关门。
                        UrbalisState.DepartureIndication = automaticDoorCloseMode
                            ? DepartureIndicationState.None
                            : DepartureIndicationState.CloseRequest;
                    } else if (CanShowDepartureAllowed(
                                   StationManager.NextStation.Virtual,
                                   StationManager.VirtualStoppedAtStation,
                                   StationManager.Arrived,
                                   StationManager.DoorOpenedAtStation,
                                   StationManager.NextStation.RequiresDoorOpen,
                                   doorOpen, UrbalisState.PlatformDoorOpen,
                                   holdIndication, atbTransientPending,
                                   departureAllowedByTime)) {
                        UrbalisState.DepartureIndication = DepartureIndicationState.Allowed;
                    } else if (holdIndication) {
                        UrbalisState.DepartureIndication = DepartureIndicationState.Waiting;
                    } else {
                        UrbalisState.DepartureIndication = DepartureIndicationState.None;
                    }
                } else if (stoppedForDisplay && holdIndication
                           && Math.Abs(StationManager.NextStation.StopPosition - location)
                              < Config.StationStartDistance) {
                    UrbalisState.DepartureIndication = DepartureIndicationState.Waiting;
                } else {
                    UrbalisState.DepartureIndication = DepartureIndicationState.None;
                }
            } else {
                UrbalisState.DepartureIndication = DepartureIndicationState.None;
            }
            if (UrbalisState.DepartureIndication != lastDepartureIndicationLogged)
            {
                lastDepartureIndicationLogged = UrbalisState.DepartureIndication;
                var departureRemainingSeconds = departureTime > 0
                    ? TimeOfDay.RemainingMs(time, departureTime) / 1000.0 : 0;
                PluginLog.Write($"发车指示: state={UrbalisState.DepartureIndication}, "
                    + $"remaining={departureRemainingSeconds:F1}s, "
                    + $"doorOpenedAtStation={StationManager.DoorOpenedAtStation}, "
                    + $"arrived={StationManager.Arrived}, "
                    + $"virtualStopped={StationManager.VirtualStoppedAtStation}, "
                    + $"requiresDoorOpen={StationManager.NextStation.RequiresDoorOpen}, "
                    + $"hold={holdIndication}, atbTransient={atbTransientPending}");
            }
            // ATO
            ATO.UpdateAccel(state.Speed, recommendSpeed);
            if (!VehicleInterface.KeySwitchOn && !UrbalisState.AtbActive)
            {
                atoEngaged = false;
                atoWasMoving = false;
                atoStopHold = false;
                if (driveMode == DrivingMode.AM) driveMode = DrivingMode.CM;
            }
            if (signalMode > OperationLevel.IXL) {
                if (!UrbalisState.AtbActive
                    && (handles.PowerNotch != 0 || handles.BrakeNotch != 0
                        || (int)handles.ReverserPosition != 1)) {
                    driveMode = DrivingMode.CM;
                    atoEngaged = false;
                    atoWasMoving = false;
                    atoStopHold = false;
                }
                if (driveMode == DrivingMode.AM) {
                    // 进路闭塞区域内默认不启用 ATO：进入该区域时自动退出 AM 转人工 CM；
                    // 离开区域后满足条件时再按 ATO 启动按钮接通。ATB 不受此限制。
                    if (!UrbalisState.AtbActive
                        && mapPlugin != null && mapPlugin.InRouteBlockZone)
                    {
                        atoEngaged = false;
                        atoWasMoving = false;
                        atoStopHold = false;
                        driveMode = DrivingMode.CM;
                        Log("记忆定位/进路闭塞: 进入进路闭塞区，ATO 自动退出并转为 CM");
                        PluginLog.Write("ATO: 进入进路闭塞区，自动退出 AM → CM");
                    }
                    // AM 在停稳或开门后不自动退出模式，但 ATO 控制脱开，需要再次按压 ATO 启动
                    if (atoEngaged && doorOpen)
                    {
                        atoEngaged = false;
                        atoWasMoving = false;
                        atoStopHold = true;
                    }
                    if (atoEngaged && state.Speed > 0.5)
                        atoWasMoving = true;
                    else if (atoEngaged && atoWasMoving && state.Speed < 0.1)
                    {
                        atoEngaged = false;
                        atoWasMoving = false;
                        atoStopHold = true;
                    }
                    if (atoEngaged) atoStopHold = false;
                }
                else
                {
                    atoEngaged = false;
                    atoWasMoving = false;
                    atoStopHold = false;
                }
                if (driveMode == DrivingMode.AM && atoEngaged) {
                    var notch = ATO.GetCmdNotch(state.Speed, recommendSpeed, ebSpeed);
                    if (notch < 0) {
                        handles.PowerNotch = 0;
                        handles.BrakeNotch = -notch;
                        UrbalisState.ATOState = ATOControlState.Brake;
                    } else if (notch > 0) {
                        handles.PowerNotch = notch;
                        handles.BrakeNotch = 0;
                        UrbalisState.ATOState = ATOControlState.Power;
                    } else {
                        handles.PowerNotch = 0;
                        handles.BrakeNotch = 0;
                        UrbalisState.ATOState = ATOControlState.Coast;
                    }
                } else {
                    if (ATO.IsAvailable()) {
                        // ATO 启动按钮灯在 ATO.IsAvailable() 时由真实面板输出驱动
                    }
                }
            } else {
                atoEngaged = false;
                atoWasMoving = false;
                atoStopHold = false;
            }
            if (UrbalisState.AtbActive && StationManager.NextStation.Virtual
                && (StationManager.Stopped || StationManager.Arrived))
            {
                CompleteAtbArrival();
            }
            UrbalisState.ATOActive = driveMode == DrivingMode.AM && atoEngaged;
            bool atoControlling = UrbalisState.ATOActive && ebState == EbState.None;
            if (atoControlling != lastAtoControllingLogged)
            {
                lastAtoControllingLogged = atoControlling;
                PluginLog.Write($"ATO控制状态: controlling={atoControlling}, driveMode={driveMode}, "
                    + $"atoEngaged={atoEngaged}, ebState={ebState}, speed={state.Speed:F1}");
            }
            VehicleInterface.AtbActive = UrbalisState.AtbActive;
            // ATO 有效：AM 模式且无 ATP 紧急制动/ATB 到达 EB 干预。
            // ATO 停稳后控制脱开、等待下一次 ATO 启动或司机接管期间仍保持有效（不因脱开而无效）。
            var atoValid = driveMode == DrivingMode.AM
                && ebState == EbState.None
                && !atbArrivalEmergencyBrake && !atbActivationEbFlash;
            VehicleInterface.ATOValid = atoValid;
            // 开门施加制动 / ATO 停稳保持制动：
            // - 仅 ATO 有效（AM 模式）时输出；RM/CM 不输出，避免覆盖司机手动制动手柄；
            // - ATO 停稳后 ATO 控制脱开、等待下次 ATO 启动或司机接管期间持续输出该制动；
            // - 再次接通 ATO（下一次触发控制）或司机接管（转 CM/RM）后不再保持；
            // - ATP 紧急制动/ATB 到达 EB 干预时不以 ATO 保持制动输出（EB 优先）。
            var atoHoldBrakeNotch = GetAtoHoldBrakeNotch(vehicleSpec.BrakeNotches);
            var atoHoldBrake = ShouldApplyAtoHoldBrake(driveMode, doorOpen, atoStopHold,
                ebState != EbState.None, atbArrivalEmergencyBrake, atbActivationEbFlash);
            if (atoHoldBrake != lastAtoHoldBrakeLogged)
            {
                lastAtoHoldBrakeLogged = atoHoldBrake;
                PluginLog.Write($"ATO保持制动: active={atoHoldBrake}, doorOpen={doorOpen}, "
                    + $"stoppedWaiting={atoStopHold}, driveMode={driveMode}, notch={atoHoldBrakeNotch}");
            }
            if (atoControlling)
            {
                var atoNotch = ATO.outputNotch;
                VehicleInterface.ATOPowerNotch = Math.Max(0, atoNotch);
                VehicleInterface.ATOBrakeNotch = Math.Max(0, -atoNotch);
            }
            else if (atoHoldBrake)
            {
                VehicleInterface.ATOPowerNotch = 0;
                VehicleInterface.ATOBrakeNotch = atoHoldBrakeNotch;
            }
            else
            {
                VehicleInterface.ATOPowerNotch = 0;
                VehicleInterface.ATOBrakeNotch = 0;
            }

            // ATP 制动干预部分
            if (atbArrivalEmergencyBrake
                && VehicleInterface.KeySwitchOn
                && !wasAtbActive && !UrbalisState.AtbActive
                && !driverEmergencyBrake)
            {
                // 驾驶员接管并离开紧急制动位后，才解除 ATB 到达后的紧急制动原因。
                atbArrivalEmergencyBrake = false;
            }
            if (atbArrivalEmergencyBrake || atbActivationEbFlash)
            {
                // ATB 到达虚拟站台后保持紧急制动直到驾驶员接管；ATB 刚激活换端时的
                // 2 秒内短暂显示红框/红针/红手并将 EB 干预速度设为 0。
                ebState = EbState.Automatic;
                ebCauseActive = true;
                ebSpeed = 0;
                forceHideTargetInfo = true;
                // ATB 到达后的 EB 不显示红针/红方块；只有激活瞬态才显示。
                UrbalisState.EbLevel = atbActivationEbFlash
                    ? EbLevelState.Intervention : EbLevelState.None;
                UrbalisState.EbState = 0;
                recommendSpeed_on_dmi = 0;
                recommendSpeed = -10;
                handles.BrakeNotch = vehicleSpec.BrakeNotches + 1;
            }
            if (reverseOverrunLatched)
            {
                ebState = EbState.Automatic;
                ebCauseActive = true;
                UrbalisState.EbLevel = EbLevelState.Intervention;
                UrbalisState.EbState = 0;
                handles.BrakeNotch = vehicleSpec.BrakeNotches + 1;
            }
            if (UrbalisState.RMRMode) {
                // RMR：限速 5 km/h，后退距离超过 5 m 施加紧急制动
                var rmrMax = Math.Max(1, Config.RMRSpeed);
                var rmrSpeed = Math.Abs(state.Speed);
                ebSpeed = rmrMax;
                if (rmrSpeed > rmrMax + 0.01)
                {
                    // RMR 限速 5 km/h：超过限速立即触发紧急制动
                    if (ebState == EbState.None) AddEbMessage(5);
                    ebState = EbState.Automatic;
                    ebCauseActive = true;
                    UrbalisState.EbLevel = EbLevelState.Intervention;
                    UrbalisState.EbState = 0;
                    handles.BrakeNotch = vehicleSpec.BrakeNotches + 1;
                }
                else if (ebState == EbState.Automatic)
                {
                    // 已触发 EB 时继续制动，直到原因消失并停稳
                    UrbalisState.EbLevel = EbLevelState.Intervention;
                    UrbalisState.EbState = 0;
                    handles.BrakeNotch = vehicleSpec.BrakeNotches + 1;
                }
        else if (ebState == EbState.Triggered)
        {
            if (manualEbLatched && !driverEmergencyBrake && !ebCauseActive)
            {
                // 手动紧急制动允许中途缓解：司机离开 EB 位后立即解除，
                // 不要求列车先停稳。
                manualEbLatched = false;
                ebState = EbState.None;
                UrbalisState.EbLevel = EbLevelState.None;
                UrbalisState.EbState = 0;
            }
            else
            {
                // 手动 EB 仍保持时只保持制动，不显示 ATC 干预的红针/红色块
                UrbalisState.EbLevel = EbLevelState.None;
                UrbalisState.EbState = 0;
                handles.BrakeNotch = vehicleSpec.BrakeNotches + 1;
            }
                }
                else if (rmrSpeed > Math.Max(0, rmrMax - Config.CsmWarningOffset))
                {
                    UpdateWarningLevel(true, stateTime, driveMode);
                }
                else
                {
                    UpdateWarningLevel(false, stateTime, driveMode);
                }

                if (location < reverseStartLocation - Config.ReverseStepDistance)
                {
                    // 后退超过 5 m，触发并保持紧急制动
                    ebState = EbState.Automatic;
                    ebCauseActive = true;
                    UrbalisState.EbLevel = EbLevelState.Intervention;
                    UrbalisState.EbState = 0;
                    handles.BrakeNotch = vehicleSpec.BrakeNotches + 1;
                }
            } else if (reverseOverrunLatched) {
                // 后退超距紧急制动处于锁存状态，等待驾驶室退激活才允许复位。
            } else if (ebSpeed > 0) {
                // 有移动授权
                if (state.Speed == 0) {
                    // 停车后不要求司机将制动手柄回到紧急制动位：
                    // 由下方统一判断“EB 原因消失且列车停下”时解除。
                    if (ebState > EbState.None && location > movementEndpoint.Location) {
                        // 冲出移动授权终点，原因仍在，要求 RM
                        ebCauseActive = true;
                        handles.BrakeNotch = vehicleSpec.BrakeNotches + 1;
                        recommendSpeed_on_dmi = 0;
                    recommendSpeed = -10;
                    ebSpeed = 0;
                    targetSpeed = 0;
                    targetDistance = -10;
                    forceHideTargetInfo = true;
                    }
                    if (ebState == EbState.None)
                    {
                        // 警示回落到警告曲线以下立即退出
                        UpdateWarningLevel(false, stateTime, driveMode);
                    }
                } else if (state.Speed > (driveMode == DrivingMode.RM ? ebSpeed : Math.Floor(ebSpeed))) {
                    // 超出制动干预速度
                    if (ebState == EbState.None)
                    {
                        AddEbMessage(5);
                        PluginLog.Write($"超速紧急制动: speed={state.Speed:F2}, ebSpeed={ebSpeed:F2}, "
                            + $"level={signalMode}, driveMode={driveMode}, "
                            + $"location={location:F2}, MA={movementEndpoint.Location:F2}");
                    }
                    ebState = EbState.Automatic;
                    ebCauseActive = true;
                    if (driveMode < DrivingMode.CM) driveMode = DrivingMode.CM;
                    UrbalisState.EbLevel = EbLevelState.Intervention;
                    UrbalisState.EbState = 0;
                    handles.BrakeNotch = vehicleSpec.BrakeNotches + 1;
                } else {
                    if (ebState > EbState.None)
                    {
                        // 刚刚触发紧急制动，继续制动
                        if (ebState == EbState.Automatic) UrbalisState.EbLevel = EbLevelState.Intervention;
                        UrbalisState.EbState = 0;
                        handles.BrakeNotch = vehicleSpec.BrakeNotches + 1;
                    }
                    else if (state.Speed > Math.Max(0,
                                 warningSpeed >= 0 ? warningSpeed : ebSpeed))
                    {
                        // CSM/TSM 警告曲线；触发后指针变黄并告警，不显示独立指针。
                        UpdateWarningLevel(true, stateTime, driveMode);
                    }
                    else
                    {
                        UpdateWarningLevel(false, stateTime, driveMode);
                    }
                }
            } else if (BMSignalOverrun) {
                // 只有读到关闭信号机主应答器触发的紧急制动才按“越过信号机”处理。
                if (state.Speed == 0) {
                    // 停稳后降级到RM模式。等待确认。
                    handles.BrakeNotch = vehicleSpec.BrakeNotches + 1;
                    recommendSpeed_on_dmi = 0;
                    recommendSpeed = -10;
                    targetSpeed = 0;
                    targetDistance = -10;
                }
                // 越过信号机后紧急制动干预速度必须归零，不能使用应答器里的防护点继续授权。
                ebSpeed = 0;
                recommendSpeed_on_dmi = 0;
                recommendSpeed = -10;
                targetSpeed = 0;
                targetDistance = -10;
                forceHideTargetInfo = true;
                if (ebState == EbState.None)
                {
                    AddEbMessage(9);
                }
                ebState = EbState.Automatic;
                ebCauseActive = true;
                // 显示紧急制动、目标距离0、速度0
                UrbalisState.EbLevel = EbLevelState.Intervention;
                UrbalisState.EbState = 0;
                UrbalisState.TargetDistanceBar = 0;
                UrbalisState.TargetDistanceM = 0;
                UrbalisState.TargetSpeedKmh = 0;
                handles.BrakeNotch = vehicleSpec.BrakeNotches + 1;
            } else if (signalMode == OperationLevel.BM) {
                if (bmInitialNoAuthority)
                {
                    // 改变模式进入 BM 后尚未取得有效授权：不是超速或越过信号机，
                    // 显示无授权；若车辆仍有速度则施加 EB 保护，但不生成超速/越界信息。
                    if (state.Speed != 0)
                    {
                        ebState = EbState.Automatic;
                        ebCauseActive = true;
                        UrbalisState.EbLevel = EbLevelState.Intervention;
                        UrbalisState.EbState = 0;
                        handles.BrakeNotch = vehicleSpec.BrakeNotches + 1;
                    }
                    ebSpeed = 3;
                    recommendSpeed_on_dmi = 0;
                    recommendSpeed = -10;
                    targetSpeed = 0;
                    targetDistance = -10;
                    forceHideTargetInfo = true;
                }
                else
                {
                    // BM 其他失去移动授权或冲出停车点情况按正常超速处理。
                    if (ebState == EbState.None) AddEbMessage(5);
                    ebState = EbState.Automatic;
                    ebCauseActive = true;
                    UrbalisState.EbLevel = EbLevelState.Intervention;
                    UrbalisState.EbState = 0;
                    ebSpeed = 0;
                    recommendSpeed_on_dmi = 0;
                    recommendSpeed = -10;
                    targetSpeed = 0;
                    targetDistance = -10;
                    forceHideTargetInfo = true;
                    UrbalisState.TargetDistanceBar = 0;
                    UrbalisState.TargetDistanceM = 0;
                    UrbalisState.TargetSpeedKmh = 0;
                    handles.BrakeNotch = vehicleSpec.BrakeNotches + 1;
                }
            } else if (UrbalisState.RadioFailure) {
                // CBTC 中丢失无线 → 丢失 CBTC 移动授权 → 施加紧急制动到停车
                ebState = EbState.Automatic;
                ebCauseActive = true;
                UrbalisState.EbLevel = EbLevelState.Intervention;
                UrbalisState.EbState = 0;
                recommendSpeed_on_dmi = 0;
                recommendSpeed = 0;
                targetSpeed = 0;
                targetDistance = -10;
                forceHideTargetInfo = true;
                handles.BrakeNotch = vehicleSpec.BrakeNotches + 1;
            }

            if (doorOpen) {
                UrbalisState.RecommendSpeedKmh = -10 * speedMultiplier;
                UrbalisState.EbPatternSpeedKmh = driveMode == DrivingMode.RM ? -10 : 0;
            }

            // 开门施加制动 / ATO 停稳保持制动：仅 ATO 有效（AM）时输出，
            // 且 ATO 停稳等待期间同样持续；RM/CM 不输出该制动。
            if (atoHoldBrake && handles.BrakeNotch < atoHoldBrakeNotch)
            {
                handles.BrakeNotch = atoHoldBrakeNotch;
            }

            if (state.Speed > 0 && state.Location < StationManager.NextStation.StopPosition + Config.StationEndDistance)
            {
                if (doorOpen)
                {
                if (ebState == EbState.None)
                {
                    AddEbMessage(2);
                    PluginLog.Write($"车门未锁闭紧急制动: speed={state.Speed:F2}, "
                        + $"location={location:F2}, stop={StationManager.NextStation.StopPosition:F2}, "
                        + $"level={signalMode}, driveMode={driveMode}");
                }
                    ebState = EbState.Automatic;
                    ebCauseActive = true;
                }
                else if (StationManager.NextStation.HasPlatformDoors && UrbalisState.PlatformDoorOpen
                         && localised && deviceCapability != DeviceCapability.None
                         && location >= StationManager.NextStation.StopPosition
                             - (StationManager.NextStation.PlatformLength > 0
                                 ? StationManager.NextStation.PlatformLength
                                 : 0))
                {
                if (ebState == EbState.None)
                {
                    AddEbMessage(3);
                    PluginLog.Write($"站台门未关闭紧急制动: speed={state.Speed:F2}, "
                        + $"location={location:F2}, stop={StationManager.NextStation.StopPosition:F2}, "
                        + $"level={signalMode}, driveMode={driveMode}");
                }
                    ebState = EbState.Automatic;
                    ebCauseActive = true;
                }
            }

            // 停车窗、停车图标、自动折返与车门使能
            UrbalisState.AutoTurnbackAvailable = false;
            if (StationManager.NextStation != null) {
                var nextStation = StationManager.NextStation;
                var stopPosition = nextStation.StopPosition;
                var hasStop = stopPosition > -Config.LessInf && stopPosition < Config.LessInf;
                var trainLength = GetTrainLength();
                if (trainLength <= 0) trainLength = 160;
                var tail = location - trainLength;

                var platformOccupied = false;
                var currentPlatformOccupied = false;
                if (hasStop
                    && IsTrainOnPlatform(location, tail, trainLength, stopPosition, nextStation.PlatformLength))
                {
                    platformOccupied = true;
                    currentPlatformOccupied = true;
                }
                if (StationManager.LastStopPosition > -Config.LessInf
                    && StationManager.LastStopPosition < Config.LessInf
                    && IsTrainOnPlatform(location, tail, trainLength,
                        StationManager.LastStopPosition, StationManager.LastStopPlatformLength))
                {
                    platformOccupied = true;
                }

                // 停车窗、车门使能和自动开门必须等车辆严格零速，避免车辆仍有微小速度时
                // 开门触发“车门未锁闭”紧急制动。
                var accurateStop = hasStop && !nextStation.Pass
                                   && Math.Abs(stopPosition - location) < Config.DoorEnableWindow
                                   && state.Speed == 0;
                if (!accurateStop) autoDoorOpenZeroSpeedSince = -1;
                if (accurateStop)
                {
                    platformOccupied = true;
                    currentPlatformOccupied = true;
                }

                var doorControlAvailable = localised && deviceCapability != DeviceCapability.None;
                if (!doorControlAvailable) {
                    // 未定位 / 无设备：没有车门使能和停车窗口指示
                    UrbalisState.StopWindow = StopWindowState.None;
                    UrbalisState.DoorRelease = doorOpen ? DoorReleaseState.Released : DoorReleaseState.Closed;
                } else {
                    // 已定位（包括降至 RM 后）保留正常门控：车头-车尾占用站台显示红车，停准显示绿车
                    if (nextStation.Pass)
                    {
                        // 跳停车站不显示停车窗，也不提供门使能
                        UrbalisState.StopWindow = StopWindowState.None;
                        UrbalisState.DoorRelease = doorOpen ? DoorReleaseState.Released : DoorReleaseState.Closed;
                    }
                    else if (StationManager.Departed)
                    {
                        // 已关门起步：无论是否仍在停车窗内，停车窗都显示红车，门使能立即消失
                        UrbalisState.StopWindow = StopWindowState.Pass;
                        UrbalisState.DoorRelease = DoorReleaseState.Closed;
                    }
                    else
                    {
                        UrbalisState.StopWindow = accurateStop
                            ? StopWindowState.Stop
                            : platformOccupied ? StopWindowState.Pass : StopWindowState.None;
                    }

                    // 停准后才给出车门使能；开门前对应方向闪烁，开门后定显。
                    // 虚拟车站只用于 ATB 停车点，不提供任何车门使能/自动开关门。
                    if (nextStation.Virtual)
                    {
                        UrbalisState.DoorRelease = doorOpen
                            ? DoorReleaseState.Released : DoorReleaseState.Closed;
                        VehicleInterface.DoorEnableLeft = false;
                        VehicleInterface.DoorEnableRight = false;
                        VehicleInterface.AutomaticDoorOpenLeft = false;
                        VehicleInterface.AutomaticDoorOpenRight = false;
                        VehicleInterface.AutomaticDoorCloseLeft = false;
                        VehicleInterface.AutomaticDoorCloseRight = false;
                    }
                    else if (!StationManager.Departed && accurateStop) {
                        var side = DoorReleaseState.Closed;
                        if (nextStation.OpenLeftDoors && nextStation.OpenRightDoors)
                            side = DoorReleaseState.Both;
                        else if (nextStation.OpenLeftDoors)
                            side = DoorReleaseState.Left;
                        else if (nextStation.OpenRightDoors)
                            side = DoorReleaseState.Right;

                        if (doorOpen)
                            UrbalisState.DoorRelease = side == DoorReleaseState.Closed
                                ? DoorReleaseState.Released : side;
                        else
                            UrbalisState.DoorRelease = side != DoorReleaseState.Closed && time % 1000 < 500
                                ? side : DoorReleaseState.Closed;

                        // 车辆侧插件接口：左右门使能；自动开门模式下给出开门触发。
                        var keyOn = VehicleInterface.KeySwitchOn;
                        VehicleInterface.DoorEnableLeft = keyOn && nextStation.OpenLeftDoors;
                        VehicleInterface.DoorEnableRight = keyOn && nextStation.OpenRightDoors;
                        // AM/AA 自动门控仅在 CBTC 等级执行；BM 下仍显示门模式但不自动开关门。
                        // 每个停站只自动开门一次，切换 BM/CBTC 或门模式不得再次触发开门。
                        if (double.IsNaN(autoDoorOpenStopPosition)
                            || Math.Abs(autoDoorOpenStopPosition - stopPosition) > 0.01)
                        {
                            autoDoorOpenStopPosition = stopPosition;
                            autoDoorOpenHandled = false;
                            autoDoorOpenZeroSpeedSince = -1;
                        }
                        if (!autoDoorOpenHandled)
                        {
                            var autoDoorOpenEligible = keyOn && automaticDoorOpenMode;
                            if (!autoDoorOpenEligible)
                            {
                                // 保持原有语义：本次停站不能自动开门时直接记为已处理。
                                autoDoorOpenHandled = true;
                                autoDoorOpenZeroSpeedSince = -1;
                            }
                            else
                            {
                                if (autoDoorOpenZeroSpeedSince < 0)
                                    autoDoorOpenZeroSpeedSince = stateTime;
                                if (TimeOfDay.ElapsedMs(autoDoorOpenZeroSpeedSince, stateTime)
                                    >= Config.AutoDoorOpenDelayMs)
                                {
                                    autoDoorOpenHandled = true;
                                    autoDoorOpenZeroSpeedSince = -1;
                                    VehicleInterface.AutomaticDoorOpenLeft = VehicleInterface.DoorEnableLeft;
                                    VehicleInterface.AutomaticDoorOpenRight = VehicleInterface.DoorEnableRight;
                                }
                            }
                        }
                        if (keyOn && automaticDoorCloseMode && doorOpen
                            && closeRequestActive && StationManager.Arrived)
                        {
                            VehicleInterface.AutomaticDoorCloseLeft = nextStation.OpenLeftDoors;
                            VehicleInterface.AutomaticDoorCloseRight = nextStation.OpenRightDoors;
                        }
                    } else {
                        UrbalisState.DoorRelease = doorOpen
                            ? DoorReleaseState.Released : DoorReleaseState.Closed;
                    }

                    UrbalisState.AutoTurnbackAvailable = localised
                        && signalMode == OperationLevel.CBTC
                        && UrbalisState.IdentityAvailable
                        && Math.Abs(state.Speed) <= Config.AtbValidSpeed
                        && !StationManager.Departed
                        && hasStop && !nextStation.Pass && !nextStation.Virtual
                        && mapPlugin != null
                        && mapPlugin.RouteOpen
                        && !mapPlugin.TrainHold
                        && (mapPlugin.WaysideStationAtbValidDistance > 0
                            ? location >= mapPlugin.WaysideStationDepartureSignalLocation
                                - mapPlugin.WaysideStationAtbValidDistance
                            : currentPlatformOccupied)
                        && location < mapPlugin.WaysideStationDepartureSignalLocation
                        && StationManager.NextStationSupportsAutoTurnback();
                    if (UrbalisState.AutoTurnbackAvailable != lastAutoTurnbackAvailable)
                    {
                        lastAutoTurnbackAvailable = UrbalisState.AutoTurnbackAvailable;
                        var atbMessage = $"ATB 有效={UrbalisState.AutoTurnbackAvailable}: 站={mapPlugin?.WaysideStationId} "
                                         + $"站支持={nextStation.AutoTurnback} 级别={signalMode} "
                                         + $"识别={UrbalisState.IdentityAvailable} 站台={currentPlatformOccupied} "
                                         + $"速度={Math.Abs(state.Speed):F1} 允许速度={Config.AtbValidSpeed:F1} "
                                         + $"进路开放={mapPlugin?.RouteOpen} 扣车={mapPlugin?.TrainHold} "
                                         + $"车门={doorOpen} 站台门={UrbalisState.PlatformDoorOpen} "
                                         + $"位置={location:F1} 出站信号={mapPlugin?.WaysideStationDepartureSignalLocation:F1} "
                                         + $"ATB范围={mapPlugin?.WaysideStationAtbValidDistance:F1} "
                            + $"驾驶={UrbalisState.Driving} 驾驶室激活={UrbalisState.CabActive} OFF={UrbalisState.OffMode}";
                        Log(atbMessage);
                        PluginLog.Write(atbMessage);
                    }

                }
            }

            if (localised == false || deviceCapability == DeviceCapability.None)
            {
                if (driveMode < DrivingMode.RM)
                {
                    UrbalisState.StopWindow = StopWindowState.None;
                    UrbalisState.DepartureIndication = DepartureIndicationState.None;
                    UrbalisState.DoorRelease = doorOpen ? DoorReleaseState.Released : DoorReleaseState.Closed;
                    handles.BrakeNotch = vehicleSpec.BrakeNotches + 1;
                    recommendSpeed_on_dmi = 0;
                    recommendSpeed = -10;
                    ebSpeed = 3;
                    targetSpeed = 0;
                    targetDistance = -10;
                    forceHideTargetInfo = true;
                }
            }

            // 门使能旁路开门时，Urbalis 不掌握 ATC 开门授权，M5 显示未授权开门。
            if (doorOpen && VehicleInterface.DoorEnableBypass)
                UrbalisState.DoorRelease = DoorReleaseState.Released;

            // ATB 换端初始化期间：隐藏停车窗、发车指示和发车倒计时，短暂显示未授权开门。
            if (UrbalisState.AtbEndChange)
            {
                UrbalisState.StopWindow = StopWindowState.None;
                UrbalisState.DepartureIndication = DepartureIndicationState.None;
                UrbalisState.DoorRelease = DoorReleaseState.Released;
            }

            // 未完成识别（未定位、未识别或通信无效）时，即使处于 CM-CBTC，
            // 也按 EB 干预速度 3 km/h、推荐速度 0 显示限速。
            // 例外：已定位的 BM 仍可使用点式主/填充应答器授权，不能因尚未完成
            // CBTC 头部识别而把 EB 干预速度压到 3 km/h。
            var hasLocalisedBmBeaconAuthority = signalMode == OperationLevel.BM
                && localised
                && (BMMainValid || BMFillValid)
                && movementEndpoint != null
                && movementEndpoint.Location > location + 0.01;
            if (!UrbalisState.IdentityAvailable && driveMode < DrivingMode.RM
                && !hasLocalisedBmBeaconAuthority)
            {
                recommendSpeed_on_dmi = 0;
                recommendSpeed = -10;
                ebSpeed = 3;
                targetSpeed = 0;
                targetDistance = -10;
                forceHideTargetInfo = true;
            }

            if (doorOpen)
            {
                recommendSpeed_on_dmi = 0;
                recommendSpeed = -10;
                ebSpeed = 0;
                targetSpeed = 0;
                targetDistance = -10;
                forceHideTargetInfo = true;
            }

            // 站内停准：未扣车时 EB 干预速度约 3km/h；扣车时等车辆停稳（≤0.1km/h）后才归零。
            var holdStopped = Math.Abs(state.Speed) <= 0.1;
            var stationStopDisplay = localised && signalMode > OperationLevel.IXL
                && StationManager.NextStation != null
                && !StationManager.NextStation.Pass
                && StationManager.NextStation.StopPosition > -Config.LessInf
                && StationManager.NextStation.StopPosition < Config.LessInf
                && Math.Abs(StationManager.NextStation.StopPosition - location) < Config.DoorEnableWindow
                && Math.Abs(state.Speed) < 0.5;
            if (stationStopDisplay && (doorOpen || UrbalisState.PlatformDoorOpen))
            {
                recommendSpeed_on_dmi = 0;
                ebSpeed = holdIndication
                    ? (holdStopped ? 0 : 3)
                    : 3;
                forceHideTargetInfo = true;
            }
            else if (stationStopDisplay && holdIndication)
            {
                // 扣车时无论车门是否关闭，EB 干预速度都保留到车辆严格零速后才归零。
                ebSpeed = holdStopped ? 0 : 3;
                forceHideTargetInfo = true;
            }
            // 扣车停稳显示时 EB 干预速度归零只用于显示/防护限速：
            // 车门关闭时不得反过来作为“最终干预速度为 0”的自动 EB 触发源，
            // 否则 BVE 速度在 0~0.1km/h 抖动就会在快停车前/停稳时异常触发 EB。
            var holdDisplayZero = stationStopDisplay && holdIndication && holdStopped
                                  && !doorOpen && !UrbalisState.PlatformDoorOpen;
            // 未定位或未识别时不具备 CBTC/BM 初始移动授权，扣车/车门状态不能把
            // 该初始无授权显示压成 0；与 CBTC/BM 初始无授权形态保持一致。
            if (signalMode > OperationLevel.IXL
                && (!localised || !UrbalisState.TrainIdentified)
                && !BMSignalOverrun)
            {
                recommendSpeed_on_dmi = 0;
                ebSpeed = 3;
                forceHideTargetInfo = true;
            }
            if (bmInitialNoAuthority && !BMSignalOverrun && !doorOpen)
            {
                // 初始无有效授权显示 EB 干预速度 3 km/h、推荐速度 0；
                // 开门状态保持原有开门显示逻辑不变。
                recommendSpeed_on_dmi = 0;
                ebSpeed = 3;
                forceHideTargetInfo = true;
            }

            // ATB 激活瞬态 / ATB 到达后的 EB 速度必须保持 0，不能被开门/停站扣车分支覆盖。
            if (atbArrivalEmergencyBrake || atbActivationEbFlash)
            {
                recommendSpeed_on_dmi = 0;
                recommendSpeed = -10;
                ebSpeed = 0;
                targetSpeed = 0;
                targetDistance = -10;
                forceHideTargetInfo = true;
            }

            // 最终 ATP 干预速度为 0，或扣车站内列车开始移动时，由 ATC 自己施加并保持 EB。
            // 司机、车辆侧或其他插件已经施加的 EB 单独识别，不冒充 ATC 自动 EB。
            var externalEmergencyBrake = driverEmergencyBrake
                || vehicleEmergencyBrakeRequest || otherPluginEmergencyBrake;
            var holdAtStopMoving = holdIndication && StationManager.NextStation != null
                && state.Speed > 0.5
                // 只有已经在本站停稳/到达后重新起步时才由扣车触发 EB；
                // 正常进站接近停车点（尚未停稳）不能因扣车提前施加 EB。
                && (StationManager.Stopped || StationManager.Arrived)
                && Math.Abs(StationManager.NextStation.StopPosition - location)
                   < Config.DoorEnableWindow;
            var movementAuthorityOverrun = movementEndpoint.Location > -Config.LessInf + 1
                && movementEndpoint.Location < Config.LessInf - 1
                && location > movementEndpoint.Location + 0.01
                && signalMode > OperationLevel.IXL
                && driveMode < DrivingMode.RM
                && !UrbalisState.OffMode;
            if (ShouldTriggerAutomaticEb(externalEmergencyBrake,
                    UrbalisState.OffMode, UrbalisState.RMRMode,
                    driveMode, signalMode, state.Speed, ebSpeed,
                    holdDisplayZero, holdAtStopMoving, movementAuthorityOverrun, ebState))
            {
                AddEbMessage(5);
                PluginLog.Write($"自动紧急制动: speed={state.Speed:F2}, ebSpeed={ebSpeed:F2}, "
                    + $"ebZeroTrigger={ebSpeed <= 0 && !holdDisplayZero}, "
                    + $"holdDisplayZero={holdDisplayZero}, holdAtStopMoving={holdAtStopMoving}, "
                    + $"overrun={movementAuthorityOverrun}, hold={holdIndication}, "
                    + $"stopped={StationManager.Stopped}, arrived={StationManager.Arrived}, "
                    + $"location={location:F2}, stop={StationManager.NextStation.StopPosition:F2}, "
                    + $"MA={movementEndpoint.Location:F2}, level={signalMode}, driveMode={driveMode}");
                ebState = EbState.Automatic;
                ebCauseActive = true;
                UrbalisState.EbLevel = EbLevelState.Intervention;
                UrbalisState.EbState = 0;
                recommendSpeed_on_dmi = 0;
                recommendSpeed = -10;
                targetSpeed = 0;
                targetDistance = -10;
                forceHideTargetInfo = true;
                handles.BrakeNotch = vehicleSpec.BrakeNotches + 1;
            }
            // 已越过移动授权终点时，EB 原因仍在；即使列车已经停稳，
            // 也不能因为当前干预速度变成 0 就自动解除。
            if (movementAuthorityOverrun && ebState == EbState.Automatic)
            {
                ebCauseActive = true;
            }

            if (forceHideTargetInfo)
            {
                // 开门、停站/扣车、未识别、未定位、无线丢失等强制 EB 干预速度场景，
                // 不显示目标速度与目标距离。
                UrbalisState.ShowTargetInfo = false;
                UrbalisState.TargetDistanceBar = 0;
                UrbalisState.TargetDistanceM = 0;
                UrbalisState.TargetSpeedKmh = 0;
            }

            if (!UrbalisState.RMRMode && driveMode < DrivingMode.RM)
            {
                UrbalisState.EbPatternSpeedKmh = (int)(ebSpeed * speedMultiplier);
            }
            else
            {
                UrbalisState.EbPatternSpeedKmh = -1;
            }
            // 推荐速度只在 CM 且 ATP/ATO 正常（已定位、BM/CBTC 级别）时提供
            if (!UrbalisState.RMRMode && driveMode == DrivingMode.CM
                && signalMode > OperationLevel.IXL && localised)
            {
                UrbalisState.RecommendSpeedKmh = (int)(recommendSpeed_on_dmi * speedMultiplier);
            }
            else
            {
                UrbalisState.RecommendSpeedKmh = -1;
            }
            if (!UrbalisState.RMRMode && driveMode < DrivingMode.RM
                && !UrbalisState.IdentityAvailable
                && !hasLocalisedBmBeaconAuthority)
            {
                UrbalisState.RecommendSpeedKmh = 0;
            }
            // 推荐速度指针不得超过紧急制动干预速度指针。
            if (!UrbalisState.OffMode
                && UrbalisState.EbPatternSpeedKmh >= 0
                && UrbalisState.RecommendSpeedKmh > UrbalisState.EbPatternSpeedKmh)
            {
                UrbalisState.RecommendSpeedKmh = UrbalisState.EbPatternSpeedKmh;
            }
            if (UrbalisState.OffMode)
            {
                // OFF 模式不显示推荐速度与紧急制动干预速度指针。
                UrbalisState.RecommendSpeedKmh = -1;
                UrbalisState.EbPatternSpeedKmh = -1;
            }

            // M10：定位图标只在尚未形成 CM/AM 基础条件时显示；
            // 已定位且已经识别、下发移动授权后，不因初始化测试/成功提示而重新显示。
            if (!localised)
            {
                UrbalisState.SpecialState = SpecialStateKind.RmUnlocalised;
            }
            else if (UrbalisState.OffMode)
            {
                // OFF 下已定位后不再显示定位信息；未定位时仍保留未定位提示。
                UrbalisState.SpecialState = SpecialStateKind.Normal;
            }
            else if (deviceCapability == DeviceCapability.None)
            {
                UrbalisState.SpecialState = SpecialStateKind.RmUnlocalised;
            }
            else if (!cmAmBaseAvailable
                     && (signalMode == OperationLevel.IXL || UrbalisState.RMRMode
                         || !UrbalisState.TrainIdentified))
            {
                // RM-IXL 不受该规则限制；BM/CBTC 已完成识别后，即使移动授权暂时失效
                // 也不再把正常定位状态显示成未就绪定位图标（例如 BM 主应答器后的授权边界）。
                UrbalisState.SpecialState = SpecialStateKind.RmLocalised;
            }
            else if (signalMode == OperationLevel.CBTC
                     && StationManager.ShouldShowPassIndicator(location, GetTrainLength()))
            {
                UrbalisState.SpecialState = SpecialStateKind.PassStation;
            }
            else
            {
                UrbalisState.SpecialState = SpecialStateKind.Normal;
            }

            // 手动 EB 允许中途缓解；离开 EB 位后不再维持手动 EB 原因。
            if (driverEmergencyBrake)
            {
                manualEbLatched = true;
                ebCauseActive = true;
            }
            else if (manualEbLatched)
            {
                manualEbLatched = false;
            }
            // 只把手动输入识别为司机 EB；不能用已经叠加 ATC 输出的 handles，
            // 否则 ATC 自己施加的 EB 会被误判成手动 EB。
            if (driverEmergencyBrake && state.Speed != 0) ebState = EbState.Triggered;
            else if (driverEmergencyBrake && state.Speed == 0) { UrbalisState.EbState = 0; }

            UrbalisState.HmiPage = UrbalisState.OffMode ? 0
                : UrbalisState.RMRMode ? 2 : driveMode == DrivingMode.RM ? 1 : 0;

            if ((BMsel || RMsel) && state.Speed > 0 && ebState == EbState.None)
            {
                AddEbMessage(11);
                ebState = EbState.Triggered;
                ebCauseActive = true;
                // 选择框只在停车时允许；运行中触发后关闭，避免反复触发同一紧急制动信息
                BMsel = false;
                RMsel = false;

            }

            if (state.Speed < 0 && (int)handles.ReverserPosition == 1 && ebState == EbState.None)
            {
                AddEbMessage(10);
                ebState = EbState.Triggered;
                ebCauseActive = true;
            }

            if (mapPlugin != null && mapPlugin.HasWaysideStation && mapPlugin.WaysideStationId > 0)
            {
                // “下一站”显示下一停靠站：车站更新时跳过有效跳停车站，避免显示已通过或跳停站。
                // 已驶过当前站停车点+stationEndDistance 后，即使旧车站 ID 尚未切换或 Stopped 已被
                // 出站复位，也不要把旧站重新包含进来（否则出站瞬间“下一站”会短暂回撤到上一站）。
                bool includeCurrent = ShouldIncludeCurrentStation(
                    StationManager.Stopped || StationManager.Arrived,
                    mapPlugin.WaysideStationStopPosition, location);
                nowNextStationNumber = mapPlugin.GetNextStopStationId(
                    mapPlugin.WaysideStationId, includeCurrent);
            }
            else if ((StationManager.Arrived&&doorOpen) || state.Location > StationManager.NextStation.StopPosition + Config.StationEndDistance)
            {
                nowNextStationNumber = StationManager.NextStation.NextstationNumber;
            }

            UpdateMessageDisplay(stateTime);
            // 只有当前最新消息仍为高优先级时才闪烁；消息被低优先级替换或已超时后必须熄灭。
            UrbalisState.AckBlink = Messages.Count > 0 && Messages[Messages.Count - 1].Item3 == 2;
            // 显示高/低优先级最新消息提示图标时，禁止上下翻页。
            if (UrbalisState.NewMessageFlag == 1 || UrbalisState.AckBlink)
            {
                upbuttonClickable = false;
                downbuttonClickable = false;
            }

            var judgeElapsedMs = TimeOfDay.ElapsedMs((int)lastJudgeTime, stateTime);
            if (judgeElapsedMs > 100)
            {
                var nowAcc = (state.Speed * state.Speed - lastSpeed * lastSpeed) / state.Location - lastlocation / 2;
                var wheelSpeed = (state.Speed + lastSpeed) / 2;
                var normalSpeed = ((state.Location - lastlocation) / (judgeElapsedMs / 1000.0)) * 3.6;
                if (ebState == EbState.None && lastAcc != 0 && lastlocation != 0 && lastJudgeTime != 0)
                {
                    if (Math.Abs(wheelSpeed - normalSpeed) > 3 && Math.Abs(wheelSpeed - normalSpeed) <= 6)
                    {
                        wheelSlipModerate = true;
                        wheelslip = false;
                    }
                    else if (Math.Abs(wheelSpeed - normalSpeed) > 6)
                    {
                        wheelSlipModerate = false;
                        wheelslip = true;
                    }
                    else
                    {
                        wheelSlipModerate = false;
                        wheelslip = false;
                    }
                }
                lastAcc = nowAcc;
                lastlocation = state.Location;
                lastJudgeTime = stateTime;
                lastSpeed = state.Speed;
            }



            // 紧急制动解除：不要求司机将制动手柄回到紧急制动位；
            // 原因消失且列车停稳后，解除 ATC 紧急制动并恢复显示。
            // 车门/PSD 未关闭且车辆仍在移动时原因持续存在；车辆严格零速后
            // 解除车门的紧急制动干预显示，再次移动会重新触发。
            if (localised && deviceCapability != DeviceCapability.None
                && state.Speed != 0
                && (doorOpen || (StationManager.NextStation.HasPlatformDoors && UrbalisState.PlatformDoorOpen)))
            {
                ebCauseActive = true;
            }
            if (ebState != EbState.None) tractionCutoff = true;
            if ((inputHandles?.PowerNotch ?? 0) == 0) tractionCutoff = false;
            if (ebState != EbState.None && state.Speed == 0 && !ebCauseActive)
            {
                PluginLog.Write($"紧急制动缓解: speed={state.Speed:F2}, level={signalMode}, "
                    + $"driveMode={driveMode}, location={location:F2}");
                ebState = EbState.None;
                if (!atoHoldBrake) handles.BrakeNotch = 0;
                UrbalisState.EbLevel = EbLevelState.None;
            }
            // EB 解除后，牵引手柄未回零前封锁牵引输出，回零后恢复
            if (tractionCutoff && (inputHandles?.PowerNotch ?? 0) > 0)
            {
                handles.PowerNotch = 0;
                if (state.Speed < 0.5 && handles.BrakeNotch < 1) handles.BrakeNotch = 1;
            }

            // M8 紧急信息图标优先级（从上到下）：EB > 打滑 > PSD 未关闭 > PSD 状态未知 > 其它。
            // PSD 未关闭（帧 2）严格由 PlatformDoorOpen（轨旁 PsdOpen，保持到 PSD 完全关闭）
            // 决定，不使用车门状态或关门后固定延时，确保 PSD 完全关好前图标不会消失。
            UrbalisState.EbState = ResolveEbState(
                stateTime,
                ebState != EbState.None || driverEmergencyBrake || vehicleEmergencyBrakeRequest
                    || otherPluginEmergencyBrake,
                wheelslip, wheelSlipModerate, localised, deviceCapability != DeviceCapability.None,
                UrbalisState.PlatformDoorOpen, UrbalisState.IdentityAvailable, signalMode,
                mapPlugin?.PsdStatusUnknown == true);

            // DMI 提示音（EB / 警告 / BM 提示 / 目标 / 消息 / 发车）
            SoundManager.Update(driverEmergencyBrake || vehicleEmergencyBrakeRequest,
                atbArrivalEmergencyBrake || atbActivationEbFlash);

            // 刷新 DMI / TDT，刷新间隔由 renderinterval 配置（默认 200ms）
            if (lastDrawTime == 0
                || TimeOfDay.ElapsedMs(lastDrawTime, stateTime) >= Config.RenderInterval) {
                lastDrawTime = stateTime;
                UrbalisState.Heartbeat += 1;
                UrbalisState.Heartbeat %= 6;
                ScreenHost?.DrawContent(state);
                var speedSample = Math.Abs(state.Speed);
                if (debugSpeedHistory.Count == 0
                    || Math.Abs(location - debugSpeedHistory[debugSpeedHistory.Count - 1].Key) > 500
                    || stateTime - lastDrawTime > 450
                    || Math.Abs(location - debugSpeedHistory[debugSpeedHistory.Count - 1].Key) > 0.2)
                {
                    if (debugSpeedHistory.Count > 0
                        && Math.Abs(location - debugSpeedHistory[debugSpeedHistory.Count - 1].Key) > 500)
                    {
                        debugSpeedHistory.Clear();
                    }
                    debugSpeedHistory.Add(new KeyValuePair<double, double>(location, speedSample));
                    if (debugSpeedHistory.Count > 1500) debugSpeedHistory.RemoveAt(0);
                }
            }
            // Urbalis 按钮灯（RM / BM / ATB / ATO启动）
            // 只保留真实面板灯输出（写到 BVE 面板数组 panel[]，HMI 不再走面板索引）
            // ATO 启动按钮：已接通常亮；AM 未退出但尚未接通时保持常亮，
            // 重新具备接通条件后闪烁；其他模式下按原有“可用闪烁、不可用熄灭”处理。
            var atoEligibleContext = !UrbalisState.OffMode
                && (UrbalisState.CabActive || UrbalisState.AtbActive);
            var atoAvailable = atoEligibleContext && ATO.IsAvailable();
            var atoNotEngagedInAm = atoEligibleContext
                && driveMode == DrivingMode.AM && !UrbalisState.ATOActive;
            var atoSteady = UrbalisState.ATOActive
                || (atoNotEngagedInAm && !atoAvailable);
            var atoBlinking = atoAvailable && !UrbalisState.ATOActive && time % 1000 < 500;
            PanelRMOutput = UrbalisState.RMButtonLit ? 1 : 0;
            PanelATOOutput = !UrbalisState.OffMode
                && (atoSteady || atoBlinking) ? 1 : 0;
            PanelCBTCOutput = UrbalisState.Level == OperationLevel.CBTC ? 1 : 0;
            // ATB 按钮：车辆激活时熄灭；退激活后在 ATB 有效范围内点亮，进入 ATB 后保持点亮。
            PanelATBOutput = !UrbalisState.CabActive
                && (UrbalisState.AtbActive
                    || (UrbalisState.AutoTurnbackAvailable
                        && !doorOpen && !UrbalisState.PlatformDoorOpen)) ? 1 : 0;
            PanelAtcRestartOutput = UrbalisState.AtcState == AtcOperatingState.RestartPending
                && time % 1000 < 500 ? 1 : 0;
            PanelAtcBypassOutput = 0;
            WritePanel(panel, Config.PanelRM, PanelRMOutput);
            WritePanel(panel, Config.PanelATO, PanelATOOutput);
            WritePanel(panel, Config.PanelCBTC, PanelCBTCOutput);
            WritePanel(panel, Config.PanelATB, PanelATBOutput);
            WritePanel(panel, Config.PanelAtcRestart, PanelAtcRestartOutput);
            WritePanel(panel, Config.PanelAtcBypass, PanelAtcBypassOutput);
            // 门模式开关属于 ATC 车载输出；钥匙/门使能旁路由车辆侧插件输出。
            WritePanel(panel, Config.PanelDoorMode, doorMode == DoorMode.MM ? 0 : 1);
            SetEnabled(ButtonIds.Up, upbuttonClickable);
            SetEnabled(ButtonIds.Down, downbuttonClickable);
            SetEnabled(ButtonIds.Menu, true);
            SetEnabled(ButtonIds.Crew, true);

            Touch = false;

            // 参照 MetroAts：EB 触发后牵引联锁保持，直到司机的实际手柄回到 0 位；
            // 期间输出牵引为 0、换向器为中立。开门时换向器也保持中立。
            if (ebState != EbState.None || driverEmergencyBrake) tractionInterlock = true;
            if (!driverInTraction) tractionInterlock = false;
            if (tractionInterlock)
            {
                handles.PowerNotch = 0;
                handles.ReverserPosition = ReverserPosition.N;
            }
            if (doorOpen)
            {
                handles.ReverserPosition = ReverserPosition.N;
            }
            if (UrbalisState.AtbActive && !doorOpen)
            {
                handles.ReverserPosition = ReverserPosition.F;
            }
            if (!VehicleInterface.KeySwitchOn && !UrbalisState.AtbActive)
            {
                // 驾驶室未激活且不在 ATB 时，忽略司机输入并保持 N + 紧急制动，
                // 防止未激活状态下手柄输入或 AtsHandles 回流造成移动。
                handles.PowerNotch = 0;
                handles.ReverserPosition = ReverserPosition.N;
                handles.BrakeNotch = vehicleSpec.BrakeNotches + 1;
            }

            // C1 优先级（从上到下）：牵引 > 制动 > 惰行 > 无信息；换向器中立时牵引无效
            if (handles.PowerNotch > 0 && (int)handles.ReverserPosition != 0)
            {
                UrbalisState.ATOState = ATOControlState.Power;
            }
            else if (handles.BrakeNotch > 0)
            {
                UrbalisState.ATOState = ATOControlState.Brake;
            }
            else
            {
                UrbalisState.ATOState = ATOControlState.Coast;
            }

            ApplyHandles(atsPlugin, handles);
        }

        /// <summary>
        /// 把计算出的手柄指令写回 BVE。原来靠 Elapse 的返回值，现在直接写
        /// <c>Scenario.Vehicle.Instruments.AtsPlugin.AtsHandles</c>。
        /// </summary>
        /// <summary>
        /// 刷新信息提示栏的显示索引、翻页按钮和新消息/确认状态；正常与 ATC 旁路页面共用。
        /// </summary>
        private static void UpdateMessageDisplay(int stateTime)
        {
            if (Messages.Count == 0)
            {
                UrbalisState.MessageIndex0 = 0;
                UrbalisState.MessageIndex1 = 0;
                UrbalisState.MessageIndex2 = 0;
                UrbalisState.AckBlink = false;
                UrbalisState.NewMessageFlag = 0;
            }
            else
            {
            if (msgpos > Messages.Count - 1) msgpos = Messages.Count - 1;
            if (msgpos < 2) msgpos = 2;

            //信息提示栏
            if(Messages[Messages.Count - 1].Item3 > 0)
            {
                if (Messages[Messages.Count - 1].Item3 == 1)
                {
                    upbuttonClickable = false;
                    downbuttonClickable = false;
                    if (Messages.Count == 1)
                    {
                        UrbalisState.MessageIndex2 = 0;
                        UrbalisState.MessageIndex1 = 0;
                        UrbalisState.MessageIndex0 = Messages[0].Item2;
                    }
                    else if (Messages.Count == 2)
                    {
                        UrbalisState.MessageIndex2 = 0;
                        UrbalisState.MessageIndex1 = Messages[0].Item2;
                        UrbalisState.MessageIndex0 = Messages[1].Item2;
                    }
                    else if (Messages.Count == 3)
                    {
                        UrbalisState.MessageIndex2 = Messages[0].Item2;
                        UrbalisState.MessageIndex1 = Messages[1].Item2;
                        UrbalisState.MessageIndex0 = Messages[2].Item2;
                    }

                    else
                    {
                        msgpos = Messages.Count - 1;
                        UrbalisState.MessageIndex2 = Messages[msgpos - 2].Item2;
                        UrbalisState.MessageIndex1 = Messages[msgpos - 1].Item2;
                        UrbalisState.MessageIndex0 = Messages[msgpos].Item2;
                    }
                    UrbalisState.NewMessageFlag = 1;
                if (TimeOfDay.ElapsedMs(MsglastShowTime, stateTime) > 5000)
                    {
                        Messages.Add(new Tuple<int, int, int>(Messages[Messages.Count - 1].Item1, Messages[Messages.Count - 1].Item2, 0));
                        Messages.RemoveAt(Messages.Count - 2);

                        UrbalisState.NewMessageFlag = 0;
                    }

                }
                else if (Messages[Messages.Count - 1].Item3 == 2)
                {
                    UrbalisState.NewMessageFlag = 0;
                    upbuttonClickable = false;
                    downbuttonClickable = false;
                    UrbalisState.AckBlink = true;
                    UrbalisState.MessageIndex2 = 0;
                    UrbalisState.MessageIndex1 = Messages[Messages.Count - 1].Item2;
                    UrbalisState.MessageIndex0 = 0;
                if (TimeOfDay.ElapsedMs(MsglastShowTime, stateTime) > 5000)
                    {
                        Messages.Add(new Tuple<int, int, int>(Messages[Messages.Count - 1].Item1, Messages[Messages.Count - 1].Item2, 0));
                        Messages.RemoveAt(Messages.Count - 2);
                        UrbalisState.AckBlink = false;
                        if (Messages.Count > 3) msgpos = Messages.Count - 1;

                    }
                }
            }
            else
            {
                if (Messages.Count < 3)
                {
                    upbuttonClickable = false;
                    downbuttonClickable = false;
                }
                else
                {
                    if (msgpos >= Messages.Count - 1) upbuttonClickable = false;
                    else upbuttonClickable = true;
                    if (msgpos <= 2) downbuttonClickable = false;
                    else downbuttonClickable = true;
                }
                if (Messages.Count == 1)
                {
                    UrbalisState.MessageIndex2 = 0;
                    UrbalisState.MessageIndex1 = 0;
                    UrbalisState.MessageIndex0 = Messages[0].Item2;
                }
                else if (Messages.Count == 2)
                {
                    UrbalisState.MessageIndex2 = 0;
                    UrbalisState.MessageIndex1 = Messages[0].Item2;
                    UrbalisState.MessageIndex0 = Messages[1].Item2;
                }
                else if (Messages.Count == 3)
                {
                    UrbalisState.MessageIndex2 = Messages[0].Item2;
                    UrbalisState.MessageIndex1 = Messages[1].Item2;
                    UrbalisState.MessageIndex0 = Messages[2].Item2;
                }

                else
                {
                    UrbalisState.AckBlink = false;
                    UrbalisState.NewMessageFlag = 0;
                    UrbalisState.MessageIndex2 = Messages[msgpos - 2].Item2;
                    UrbalisState.MessageIndex1 = Messages[msgpos - 1].Item2;
                    UrbalisState.MessageIndex0 = Messages[msgpos].Item2;
                }
            }
            }
        }

        // ───────────────────────────── ATC 重启 / 旁路（系统键） ─────────────────────────────

        /// <summary>
        /// 每帧开头处理 ATC 重启/旁路请求与计时；返回 true 表示本帧由离线分支处理（ATC 不输出干预）。
        /// 时序：长按重启系统键（或 DMI 菜单确认）→ RestartPending 延时（默认 5s，松手取消）
        /// → Restarting（配置时长，施加紧急制动）→ 完成后直接回 Normal：
        /// 驾驶室仍激活则立即重新执行正常初始化/定位；钥匙关闭时由正常未激活屏保接管。
        /// </summary>
        private static bool HandleAtcSpecialTick(VehicleState state, int stateTime,
            IList<int> panel, AtsPlugin atsPlugin)
        {
            if (atcBypassToggleRequested)
            {
                atcBypassToggleRequested = false;
                HandleAtcBypassToggle(stateTime);
            }
            if (atcRestartRequested)
            {
                atcRestartRequested = false;
                HandleAtcRestartRequest(stateTime);
            }

            if (UrbalisState.AtcState == AtcOperatingState.RestartPending)
            {
                if (atcRestartFromHold && !atcRestartKeyHeld)
                {
                    // 系统键长按未满 5 秒即松开：取消重启。
                    CancelAtcRestartPending("按下未满设定时间");
                }
                else
                {
                    if (atcRestartRequestTime >= 0
                        && TimeOfDay.ElapsedMs(atcRestartRequestTime, stateTime)
                           >= (int)Math.Round(Config.AtcRestartDelaySeconds * 1000))
                    {
                        BeginAtcRestart(stateTime);
                    }
                }
            }
            else if (UrbalisState.AtcState == AtcOperatingState.Restarting)
            {
                if (atcRestartStartTime >= 0
                    && TimeOfDay.ElapsedMs(atcRestartStartTime, stateTime)
                       >= (int)Math.Round(Config.AtcRestartDurationSeconds * 1000))
                {
                    CompleteAtcRestart(stateTime);
                }
            }
            else if (UrbalisState.AtcState == AtcOperatingState.RestartStandby)
            {
                if (!VehicleInterface.KeySwitchOn)
                {
                    // 兜底待激活分支：正常流程重启完成时已直接回 Normal（驾驶室激活立即初始化，
                    // 钥匙关闭由普通未激活屏保接管）；此处仅兼容历史状态。
                    UrbalisState.AtcState = AtcOperatingState.Normal;
                    atcRestartStartTime = -1;
                    atcRestartFromHold = false;
                    mapPlugin?.SetAtsMode(MapAtsMode.Normal);
                    Log("ATC重启: 检测到钥匙关闭，退出屏保待激活状态，等待重新激活与定位初始化");
                    PluginLog.Write("ATC重启: 检测到钥匙关闭，转为正常待激活");
                    return false;
                }
            }

            var atcState = UrbalisState.AtcState;
            if (atcState == AtcOperatingState.Restarting
                || atcState == AtcOperatingState.Bypassed
                || atcState == AtcOperatingState.RestartStandby
                || (atcState == AtcOperatingState.RestartPending && AtcBypassActive))
            {
                RunAtcOfflineTick(state, stateTime, panel, atsPlugin);
                return true;
            }
            return false;
        }

        private static void HandleAtcRestartRequest(int stateTime)
        {
            if (UrbalisState.AtbActive || atbCompletedStandby)
            {
                Log("ATC重启: ATB 状态中忽略请求");
                PluginLog.Write("ATC重启: ATB 状态中忽略请求");
                return;
            }
            if (UrbalisState.AtcState == AtcOperatingState.Normal
                || UrbalisState.AtcState == AtcOperatingState.Bypassed)
            {
                // ATC 旁路打开时仍可执行 ATC 重启：旁路状态单独保留（重启期间手动手柄透传、
                // 不施加紧急制动；重启完成后仍回到 ATC 旁路）。普通状态显式清除旁路标志。
                if (UrbalisState.AtcState == AtcOperatingState.Bypassed) AtcBypassActive = true;
                else AtcBypassActive = false;
                UrbalisState.AtcState = AtcOperatingState.RestartPending;
                atcRestartRequestTime = stateTime;
                atcRestartFromHold = atcRestartKeyHeld;
                var source = atcRestartFromHold ? "系统键（按下保持）" : "DMI 菜单确认";
                var bypassNote = AtcBypassActive ? "，ATC旁路保持打开" : "";
                Log($"ATC重启: 请求{bypassNote}（{source}），{Config.AtcRestartDelaySeconds:F1}s 后开始重启");
                PluginLog.Write($"ATC重启: 请求 source={source}{bypassNote}, "
                    + $"delay={Config.AtcRestartDelaySeconds:F1}s, "
                    + $"duration={Config.AtcRestartDurationSeconds:F1}s, bypass={AtcBypassActive}");
            }
            else if (UrbalisState.AtcState == AtcOperatingState.RestartPending)
            {
                CancelAtcRestartPending("再次触发重启请求");
            }
            else
            {
                Log("ATC重启: 当前状态忽略请求 " + UrbalisState.AtcState);
                PluginLog.Write("ATC重启: 当前状态忽略请求 " + UrbalisState.AtcState);
            }
        }

        private static void CancelAtcRestartPending(string reason)
        {
            // 旁路打开时取消重启需回到 ATC 旁路，不能误回到 Normal。
            var bypassStillOpen = AtcBypassActive;
            UrbalisState.AtcState = bypassStillOpen
                ? AtcOperatingState.Bypassed : AtcOperatingState.Normal;
            atcRestartRequestTime = -1;
            atcRestartFromHold = false;
            // 只撤下本次高优先级闪烁消息，保留信息栏中的其它历史消息。
            Messages.RemoveAll(m => m != null && m.Item2 == 15 && m.Item3 == 2);
            Log("ATC重启: 已取消（" + reason + (bypassStillOpen ? "，保持ATC旁路" : "") + "）");
            PluginLog.Write("ATC重启: 已取消（" + reason + (bypassStillOpen ? "，保持ATC旁路" : "") + "）");
        }

        private static void HandleAtcBypassToggle(int stateTime)
        {
            if (UrbalisState.AtbActive || atbCompletedStandby)
            {
                Log("ATC旁路: ATB 状态中忽略请求");
                PluginLog.Write("ATC旁路: ATB 状态中忽略请求");
                return;
            }
            if (UrbalisState.AtcState == AtcOperatingState.Normal)
            {
                AtcBypassActive = true;
                UrbalisState.AtcState = AtcOperatingState.Bypassed;
                atcRestartRequestTime = -1;
                atcRestartStartTime = -1;
                atcRestartFromHold = false;
                ResetAtcForReinitialization(false);
                SoundManager.SilenceForOffline();
                ClearAtsKeyLatches();
                mapPlugin?.SetAtsMode(MapAtsMode.Bypass);
                Log("ATC旁路: 进入，显示 EUM；ATC 不输出任何干预；轨旁识别重置并按非CBTC车处理；需重新做定位初始化");
                PluginLog.Write("ATC旁路: ON driveMode=EUM, ATC输出已停止, 轨旁识别重置为Non-CBTC");
            }
            else if (UrbalisState.AtcState == AtcOperatingState.Bypassed)
            {
                AtcBypassActive = false;
                UrbalisState.AtcState = AtcOperatingState.Normal;
                ResetAtcForReinitialization(false);
                ClearAtsKeyLatches();
                mapPlugin?.SetAtsMode(MapAtsMode.Normal);
                Log("ATC旁路: 恢复，定位/轨旁识别/ATC 初始化已重置，需重新做定位初始化");
                PluginLog.Write("ATC旁路: OFF，定位/识别/ATC初始化已重置");
            }
            else
            {
                Log("ATC旁路: 当前状态忽略请求 " + UrbalisState.AtcState);
                PluginLog.Write("ATC旁路: 当前状态忽略请求 " + UrbalisState.AtcState);
            }
        }

        private static void BeginAtcRestart(int stateTime)
        {
            UrbalisState.AtcState = AtcOperatingState.Restarting;
            atcRestartStartTime = stateTime;
            atcRestartRequestTime = -1;
            atcRestartFromHold = false;
            ResetAtcForReinitialization(false);
            EnsureAtcRestartHighPriorityMessage(stateTime);
            SoundManager.SilenceForOffline();
            ClearAtsKeyLatches();
            mapPlugin?.SetAtsMode(MapAtsMode.Restarting);
            var brakeNote = AtcBypassActive
                ? "ATC旁路保持打开（手动手柄透传，不施加ATC制动）"
                : $"施加紧急制动(输出屏蔽={VehicleInterface.AtsOutputSuppressed})";
            Log($"ATC重启: 开始重启，轨旁识别重置为非CBTC车，{brakeNote}，DMI 特殊显示，持续 {Config.AtcRestartDurationSeconds:F1}s");
            PluginLog.Write($"ATC重启: 开始 duration={Config.AtcRestartDurationSeconds:F1}s, "
                + $"轨旁识别重置为Non-CBTC, bypass={AtcBypassActive}, {brakeNote}");
        }

        private static void CompleteAtcRestart(int stateTime)
        {
            atcRestartStartTime = -1;
            atcRestartFromHold = false;
            // 重启完成：高优先级闪烁结束，消息转为普通日志保留（信息栏不清空）。
            FinishAtcRestartMessage(stateTime);
            UrbalisState.MessageIndex0 = 0;
            UrbalisState.MessageIndex1 = 0;
            UrbalisState.MessageIndex2 = 0;
            UrbalisState.AckBlink = false;
            UrbalisState.NewMessageFlag = 0;
            cabOffScreenWakeStart = -1;

            if (AtcBypassActive)
            {
                // ATC 旁路仍打开：重启完成回到 ATC 旁路（EUM），继续不干预/手动手柄透传；
                // 旁路关闭时按既有旁路恢复流程重置并重新定位/ATC 初始化。
                UrbalisState.AtcState = AtcOperatingState.Bypassed;
                UrbalisState.Level = OperationLevel.IXL;
                UrbalisState.Driving = DrivingMode.EUM;
                mapPlugin?.SetAtsMode(MapAtsMode.Bypass);
                Log("ATC重启: 完成，ATC旁路仍打开，保持 EUM 旁路；关闭旁路后重新做定位/ATC 初始化");
                PluginLog.Write("ATC重启: 完成（ATC旁路仍打开，保持旁路EUM，关闭旁路后重新初始化）");
                return;
            }

            // 非旁路：直接回到正常流程（默认 CM-CBTC、未定位），不再强制停留在待激活屏保等钥匙循环：
            // - 驾驶室仍激活（钥匙仍开）：本帧起正常逻辑继续执行 ATC 初始化测试与定位初始化；
            // - 驾驶室未激活（钥匙已关）：正常未激活屏保，重新激活后同样直接进入初始化。
            UrbalisState.AtcState = AtcOperatingState.Normal;
            UrbalisState.Level = OperationLevel.CBTC;
            UrbalisState.Driving = DrivingMode.CM;
            // 轨旁恢复普通模式，后续正常帧重新识别/定位。
            mapPlugin?.SetAtsMode(MapAtsMode.Normal);
            var cabActive = VehicleInterface.KeySwitchOn;
            var summary = cabActive
                ? "驾驶室仍激活，直接进入正常流程并重新做 ATC 初始化/定位初始化"
                : "驾驶室未激活，DMI 屏保；重新激活后直接进入正常流程并重新做 ATC 初始化/定位初始化";
            Log("ATC重启: 完成，" + summary);
            PluginLog.Write("ATC重启: 完成（" + summary + "）");
        }

        /// <summary>
        /// 重启期间保持“ATC重启，进行维护”为唯一排在末尾的高优先级消息（闪烁），
        /// 其它信息保留在列表中；时间戳沿用本次重启首次加入的时间。
        /// </summary>
        private static void EnsureAtcRestartHighPriorityMessage(int stateTime)
        {
            var timestamp = stateTime;
            for (var i = 0; i < Messages.Count; i++)
            {
                if (Messages[i].Item2 == 15 && Messages[i].Item3 == 2)
                {
                    timestamp = Messages[i].Item1;
                    break;
                }
            }
            Messages.RemoveAll(m => m != null && m.Item2 == 15 && m.Item3 == 2);
            Messages.Add(new Tuple<int, int, int>(timestamp, 15, 2));
            msgpos = Messages.Count - 1;
            MsglastShowTime = stateTime;
            UrbalisState.MessageIndex0 = 0;
            UrbalisState.MessageIndex1 = 0;
            UrbalisState.MessageIndex2 = 0;
            UrbalisState.AckBlink = true;
            UrbalisState.NewMessageFlag = 0;
        }

        /// <summary>重启完成：把高优先级闪烁的“ATC重启，进行维护”降为普通日志，保留信息栏其它消息。</summary>
        private static void FinishAtcRestartMessage(int stateTime)
        {
            for (var i = 0; i < Messages.Count; i++)
            {
                var m = Messages[i];
                if (m.Item2 == 15 && m.Item3 == 2)
                    Messages[i] = new Tuple<int, int, int>(m.Item1, 15, 0);
            }
            if (Messages.Count > 0) msgpos = Messages.Count - 1;
            MsglastShowTime = stateTime;
            UrbalisState.AckBlink = false;
            UrbalisState.NewMessageFlag = 0;
        }

        /// <summary>
        /// ATC 重启/旁路离线分支：
        /// - 旁路：ATC 完全不输出干预，手动手柄原样透传（不经过 ATO/ATP/联锁/钥匙强制），
        ///   EUM 显示、EB 干预速度固定 0、移动时仅显示红针/红方块（静默）、M8 红手不显示。
        /// - 重启中：未旁路时施加紧急制动（牵引 0、换向 N、制动最大档；AtsOutputSuppressed 时
        ///   ApplyHandles 跳过写入），DMI 重启专用页；若 ATC 旁路开关仍打开，则输出仍按手动
        ///   旁路透传、不施加 ATC 制动，DMI 仍显示重启专用页，完成后回到旁路页。
        /// - 重启等待（RestartPending）且 ATC 旁路打开：保持旁路页与手动手柄透传，不施加制动。
        /// - 重启完成：直接回 Normal（默认 CM-CBTC 未定位）；驾驶室仍激活则由正常逻辑立即初始化/定位，
        ///   钥匙关闭时由正常未激活屏保接管；旁路打开时回到 Bypassed（EUM）。RestartStandby 仅作历史兜底。
        /// - 两种状态均把轨旁 AtsMode 置为非正常（非 CBTC 车），忽略 968xx 与信号授权。
        /// </summary>
        private static void RunAtcOfflineTick(VehicleState state, int stateTime,
            IList<int> panel, AtsPlugin atsPlugin)
        {
            var atcState = UrbalisState.AtcState;
            var restarting = atcState == AtcOperatingState.Restarting;
            var standby = atcState == AtcOperatingState.RestartStandby;
            // ATC 旁路开关可能在重启期间保持打开：此时输出仍按手动旁路透传、不施加 ATC 制动，
            // 但 Restarting 阶段由重启专用页显示（bypassDisplay=false），完成后再回到旁路页。
            var bypassActive = (AtcBypassActive || atcState == AtcOperatingState.Bypassed) && !standby;
            var bypassDisplay = bypassActive && !restarting;

            location = state.Location;
            time = stateTime;
            nowSpeed = state.Speed;

            if (mapPlugin != null && mapPlugin.WaysideDeviceCapability >= 0)
                deviceCapability = (DeviceCapability)mapPlugin.WaysideDeviceCapability;

            // 轨旁输入强制按非 CBTC 车上报，并保持 Map 侧 AtsMode（重启中/旁路）。
            var radioNow = deviceCapability == DeviceCapability.Full;
            if (mapPlugin != null)
            {
                mapPlugin.OBCULevel = 0;
                mapPlugin.SelfTrainLocation = state.Location;
                mapPlugin.SelfTrainSpeed = state.Speed;
                mapPlugin.SelfTrainLength = GetTrainLength();
                mapPlugin.CurrentTime = TimeSpan.FromMilliseconds(stateTime);
                mapPlugin.RadioEquipped = deviceCapability == DeviceCapability.Full;
                mapPlugin.Localised = false;
                var waysideStop = mapPlugin.WaysideStationStopPosition;
                mapPlugin.AtStation = Math.Abs(waysideStop - state.Location) < Config.StationStartDistance;
                mapPlugin.StopAtPos = Math.Abs(waysideStop - state.Location) < Config.DoorEnableWindow;
                mapPlugin.DoorOpen = doorOpen;
                radioNow = mapPlugin.RadioAvailable;
                mapPlugin.SetAtsMode(restarting || standby
                    ? MapAtsMode.Restarting : MapAtsMode.Bypass);
            }

            // 公共显示模型：定位/识别/站台计划全部清空（占位符 ---/--），轨旁/无线电保持真实状态。
            UrbalisState.Location = state.Location;
            UrbalisState.SpeedKmh = state.Speed;
            UrbalisState.Door = doorMode;
            UrbalisState.DeviceCapability = deviceCapability;
            UrbalisState.RadioAvailable = radioNow;
            UrbalisState.RadioFailure = bypassDisplay && !radioNow;
            // 重启完成待激活默认回到 CM-CBTC（不存在 CM IXL）；重启中/旁路按离线显示，
            // 级别图标分别由 DMI 重启页/旁路页隐藏。
            UrbalisState.Level = standby ? OperationLevel.CBTC : OperationLevel.IXL;
            UrbalisState.Driving = bypassDisplay ? DrivingMode.EUM : DrivingMode.CM;
            UrbalisState.Localised = false;
            UrbalisState.TrainIdentified = false;
            UrbalisState.IdentityAvailable = false;
            UrbalisState.CmAmAvailable = false;
            UrbalisState.LocalisedMovementAuthorityValid = false;
            UrbalisState.CommunicationBm = false;
            UrbalisState.MemoryLocalization = MemoryLocalizationState.None;
            UrbalisState.MemoryLocalizationVisible = false;
            UrbalisState.AutoTurnbackAvailable = false;
            UrbalisState.AtbActive = false;
            UrbalisState.AtbEndChange = false;
            UrbalisState.RMRMode = false;
            UrbalisState.OffMode = false;
            UrbalisState.PlatformDoorOpen = false;
            UrbalisState.StopWindow = StopWindowState.None;
            UrbalisState.DepartureIndication = DepartureIndicationState.None;
            UrbalisState.SpecialState = SpecialStateKind.Normal;
            UrbalisState.ShowTargetInfo = false;
            UrbalisState.TargetDistanceBar = 0;
            UrbalisState.TargetDistanceM = 0;
            UrbalisState.TargetSpeedKmh = 0;
            UrbalisState.TargetDistanceColor = UrbalisState.DistanceGreen;
            UrbalisState.HmiPage = 0;
            UrbalisState.EbState = 4;
            UrbalisState.CabActive = bypassDisplay && VehicleInterface.KeySwitchOn;
            UrbalisState.ATOActive = false;
            VehicleInterface.ATOValid = false;

            HandleSet handles = null;
            if (atsPlugin != null)
            {
                var notchInfo = new NotchInfo
                {
                    PowerNotchCount = vehicleSpec.PowerNotches,
                    BrakeNotchCount = vehicleSpec.BrakeNotches,
                    AtsCancelNotch = vehicleSpec.AtsNotch,
                    B67Notch = vehicleSpec.B67Notch,
                };
                if (bypassActive)
                {
                    // ATC 旁路（含旁路打开下的重启过程）：不经过 ATO/ATP/EB/牵引联锁/钥匙强制，
                    // 原样透传司机手动输入；旁路打开时重启过程不施加紧急制动。
                    var manual = atsPlugin.Handles;
                    handles = new HandleSet(notchInfo)
                    {
                        PowerNotch = manual?.PowerNotch ?? 0,
                        BrakeNotch = manual?.BrakeNotch ?? 0,
                        ReverserPosition = manual?.ReverserPosition ?? ReverserPosition.N,
                        ConstantSpeedMode = ConstantSpeedMode.Continue,
                    };
                }
                else
                {
                    handles = new HandleSet(notchInfo)
                    {
                        PowerNotch = 0,
                        // 重启过程中施加紧急制动（非旁路；AtsOutputSuppressed 时 ApplyHandles 不写
                        // AtsHandles）；保留待激活兜底分支的 N+EB 安全保持。
                        BrakeNotch = (standby || restarting) ? vehicleSpec.BrakeNotches + 1 : 0,
                        ReverserPosition = ReverserPosition.N,
                        ConstantSpeedMode = ConstantSpeedMode.Continue,
                    };
                }
            }

            if (bypassDisplay)
            {
                UrbalisState.ATOState = ATOControlState.Coast;
                if (handles != null)
                {
                    // C1 正常显示手动牵引/制动/惰行（换向 N 时牵引无效）
                    if (handles.PowerNotch > 0 && (int)handles.ReverserPosition != 0)
                        UrbalisState.ATOState = ATOControlState.Power;
                    else if (handles.BrakeNotch > 0)
                        UrbalisState.ATOState = ATOControlState.Brake;
                }

                UrbalisState.DoorRelease = doorOpen
                    ? DoorReleaseState.Released : DoorReleaseState.Closed;
                UrbalisState.EnforceBMDisplay = EnforceBMMode.AM_CBTC;
                UrbalisState.EnforceBMRed = false;
                UrbalisState.EbPatternSpeedKmh = 0;       // 紧急制动干预速度固定 0
                UrbalisState.RecommendSpeedKmh = -1;      // 不显示推荐速度
                UrbalisState.EbLevel = Math.Abs(state.Speed) > 0.1
                    ? EbLevelState.Intervention : EbLevelState.None;
                UpdateMessageDisplay(stateTime);          // 信息提示栏正常
            }
            else
            {
                UrbalisState.ATOState = ATOControlState.Coast;
                UrbalisState.DoorRelease = doorOpen
                    ? DoorReleaseState.Released : DoorReleaseState.Closed;
                // 待激活默认 CM-CBTC，预选图标与上电默认页面一致（AM-CBTC）；重启中 DMI 强制隐藏。
                UrbalisState.EnforceBMDisplay = standby
                    ? EnforceBMMode.AM_CBTC : EnforceBMMode.None;
                UrbalisState.EnforceBMRed = false;
                UrbalisState.EbPatternSpeedKmh = -1;
                UrbalisState.RecommendSpeedKmh = -1;
                UrbalisState.EbLevel = EbLevelState.None;
                if (restarting)
                {
                    // 重启期间信息栏保持高优先级闪烁“ATC重启，进行维护”，其它消息保留不清空。
                    EnsureAtcRestartHighPriorityMessage(stateTime);
                }
                else
                {
                    // 重启完成待激活：高优先级闪烁已结束，“ATC重启，进行维护”降为普通历史日志。
                    // 点屏唤醒页面时信息栏仍应显示保留的历史消息（其它消息也在），因此按普通日志刷新索引。
                    UpdateMessageDisplay(stateTime);
                    UrbalisState.AckBlink = false;
                    UrbalisState.NewMessageFlag = 0;
                }
                upbuttonClickable = false;
                downbuttonClickable = false;
            }

            // 刷新 DMI（重启中离开屏保显示特殊页；重启完成由正常流程或未激活屏保接管）
            if (lastDrawTime == 0
                || TimeOfDay.ElapsedMs(lastDrawTime, stateTime) >= Config.RenderInterval)
            {
                lastDrawTime = stateTime;
                UrbalisState.Heartbeat += 1;
                UrbalisState.Heartbeat %= 6;
                ScreenHost?.DrawContent(state);
            }

            // 面板输出：RM/ATO/CBTC/ATB 全部熄灭；门模式开关保持正常显示
            PanelRMOutput = 0;
            PanelATOOutput = 0;
            PanelCBTCOutput = 0;
            PanelATBOutput = 0;
            PanelAtcRestartOutput = restarting
                || (atcState == AtcOperatingState.RestartPending && time % 1000 < 500) ? 1 : 0;
            PanelAtcBypassOutput = bypassActive ? 1 : 0;
            WritePanel(panel, Config.PanelRM, 0);
            WritePanel(panel, Config.PanelATO, 0);
            WritePanel(panel, Config.PanelCBTC, 0);
            WritePanel(panel, Config.PanelATB, 0);
            WritePanel(panel, Config.PanelDoorMode, doorMode == DoorMode.MM ? 0 : 1);
            WritePanel(panel, Config.PanelAtcRestart, PanelAtcRestartOutput);
            WritePanel(panel, Config.PanelAtcBypass, PanelAtcBypassOutput);
            SetEnabled(ButtonIds.Up, upbuttonClickable);
            SetEnabled(ButtonIds.Down, downbuttonClickable);
            SetEnabled(ButtonIds.Menu, true);
            SetEnabled(ButtonIds.Crew, true);
            Touch = false;

            // 主动覆盖旧 AtsHandles：旁路透传手动输入，重启中施加紧急制动（待激活兜底为 N+EB）。
            // ApplyHandles 仍尊重 VehicleInterface.AtsOutputSuppressed。
            if (handles != null) ApplyHandles(atsPlugin, handles);
        }

        /// <summary>
        /// 添加上一次紧急制动原因消息。若同一条消息仍在显示，则不重复添加，
        /// 避免 EB 反复释放/触发时信息框循环刷新。
        /// </summary>
        private static void AddEbMessage(int id)
        {
            for (var i = 0; i < Messages.Count; i++)
            {
                if (Messages[i].Item3 > 0 && Messages[i].Item2 == id) return;
            }
            if (Messages.Count > 0 && Messages[Messages.Count - 1].Item3 > 0)
            {
                Messages.Add(new Tuple<int, int, int>(
                    Messages[Messages.Count - 1].Item1, Messages[Messages.Count - 1].Item2, 0));
                Messages.RemoveAt(Messages.Count - 2);
            }
            Messages.Add(new Tuple<int, int, int>(time, id, 1));
            MsglastShowTime = time;
        }

        /// <summary>
        /// 追加低优先级信息（显示 5 秒并触发新消息提示和提示音，随后转为普通日志）。
        /// 若当前末尾有高/低优先级提示，先结束该提示，避免排在其后无法按时消失。
        /// </summary>
        private static void AddInfoMessage(int timestamp, int id)
        {
            if (Messages.Count > 0 && Messages[Messages.Count - 1].Item3 > 0)
            {
                Messages.Add(new Tuple<int, int, int>(
                    Messages[Messages.Count - 1].Item1, Messages[Messages.Count - 1].Item2, 0));
                Messages.RemoveAt(Messages.Count - 2);
            }
            Messages.Add(new Tuple<int, int, int>(timestamp, id, 1));
            MsglastShowTime = timestamp;
        }

        /// <summary>ETCS 警示状态：速度高于警告曲线进入，回落到曲线以下立即退出。</summary>
        /// <summary>
        /// openETCS / ETCS 固定速度裕量函数：
        /// 低速度使用最小值，高速度线性增长到最大值。
        /// </summary>
        private static double EtcsSpeedMargin(double speed,
            double vMin, double vMax, double dvMin, double dvMax)
        {
            if (speed <= vMin || vMax <= vMin) return dvMin;
            if (speed >= vMax) return dvMax;
            return dvMin + (dvMax - dvMin) * (speed - vMin) / (vMax - vMin);
        }

        private static double DvWarningForV(double speed)
        {
            return EtcsSpeedMargin(speed,
                Config.VWarningMin, Config.VWarningMax,
                Config.DvWarningMin, Config.DvWarningMax);
        }

        private static double DvEbiForV(double speed)
        {
            return EtcsSpeedMargin(speed,
                Config.VEbiMin, Config.VEbiMax,
                Config.DvEbiMin, Config.DvEbiMax);
        }

        private static void UpdateWarningLevel(bool aboveWarning, int stateTime, DrivingMode driveMode)
        {
            // AM 由 ATO 控制，不再向司机触发警告曲线/黄色指针/警告音
            if (aboveWarning && driveMode == DrivingMode.AM)
            {
                aboveWarning = false;
            }
            if (aboveWarning)
            {
                UrbalisState.EbLevel = EbLevelState.Warning;
            }
            else if (UrbalisState.EbLevel == EbLevelState.Warning)
            {
                UrbalisState.EbLevel = EbLevelState.None;
            }
        }

        /// <summary>
        /// M8 紧急信息图标优先级（从上到下）：EB > 打滑 > PSD 未关闭 > PSD 状态未知 > 其它。
        /// 帧 2（PSD 未关闭/未锁闭）只由 <paramref name="platformDoorOpen"/> 决定，
        /// 该值来自轨旁 PsdOpen 且在站台门完全关闭前一直为真；不使用车门状态或固定延时。
        /// </summary>
        internal static int ResolveEbState(int stateTime, bool ebActive, bool wheelslip,
            bool wheelSlipModerate, bool localised, bool deviceCapabilityAvailable,
            bool platformDoorOpen, bool identityAvailable, OperationLevel signalMode,
            bool psdStatusUnknown)
        {
            if (ebActive) return 0;
            if (wheelslip) return 1;
            if (wheelSlipModerate) return stateTime % 1000 < 500 ? 1 : 4;
            if (localised && deviceCapabilityAvailable && platformDoorOpen) return 2;
            if (identityAvailable && signalMode == OperationLevel.CBTC && psdStatusUnknown) return 3;
            return 4;
        }

        /// <summary>
        /// CBTC 区域不连续时的定位管理：
        /// 车尾完全出清一个已进入的 CBTC 区域后失去定位并清零应答器计数；
        /// 下一次进入 CBTC 区域需要重新计数两个应答器。
        /// </summary>
        private static void UpdateCbtcLocalization(double head, double trainLength)
        {
            var ranges = mapPlugin?.CbtcTerritories;
            if (ranges == null || ranges.Count == 0) return;

            if (!localised && !double.IsNaN(lastCbtcTickLocation)
                && Math.Abs(head - lastCbtcTickLocation) > 100)
            {
                // 跳站/快进导致位置突变时，不能沿用上一个位置的应答器计数
                BaliseCount = 0;
            }
            lastCbtcTickLocation = head;

            var tail = head - trainLength;
            var overlapsAny = false;
            for (var i = 0; i < ranges.Count; i++)
            {
                var range = ranges[i];
                var overlaps = head > range.Start && tail < range.End;
                if (overlaps)
                {
                    overlapsAny = true;
                    cbtcTouchedTerritories.Add(i);
                }
                else if (cbtcTouchedTerritories.Remove(i))
                {
                    // 之前进入过该区域，现在车尾已完全出清
                    Log("已离开 CBTC 区域，失去定位");
                    localised = false;
                    BaliseCount = 0;
                    FixIncompatibleModes();
                }
            }

            if (!overlapsAny && cbtcTouchedTerritories.Count == 0 && localised)
            {
                Log("已处于 CBTC 区域外，失去定位");
                localised = false;
                BaliseCount = 0;
                FixIncompatibleModes();
            }
        }

        /// <summary>
        /// 计算“下一站”是否应包含轨旁当前车站：未停稳/未到站且尚未驶过 stationEndDistance 时为 true；
        /// 停稳/到站或已越过当前站停车点+stationEndDistance 时为 false（取下一停靠站）。
        /// 出站瞬间轨旁车站 ID 可能仍为旧站，使用该判断可避免“下一站”回撤到刚驶出的车站。
        /// </summary>
        private static bool ShouldIncludeCurrentStation(bool stoppedOrArrived, double waysideStopPosition, double location)
        {
            if (stoppedOrArrived) return false;
            if (waysideStopPosition > -Config.LessInf && waysideStopPosition < Config.LessInf
                && location > waysideStopPosition + Config.StationEndDistance)
                return false;
            return true;
        }

        /// <summary>
        /// M6“允许发车”显示条件（调用方已确认当前处于 CBTC 且列车停在停车点）：
        /// - 普通/实体车站：到站且在本站实际开过至少一次门、车门/站台门关闭、本站要求开门；
        /// - 虚拟车站：无车门/PSD，在停车点停稳（VirtualStoppedAtStation）即可；
        /// - 两者均要求已到计划发车时间（含 departureallowleadseconds 提前量）、未扣车、
        ///   非 ATB 换端瞬态。
        /// </summary>
        private static bool CanShowDepartureAllowed(
            bool virtualStation, bool virtualStopped, bool arrived, bool doorOpenedAtStation,
            bool requiresDoorOpen, bool doorOpen, bool platformDoorOpen,
            bool holdIndication, bool atbTransientPending, bool departureAllowedByTime)
        {
            if (!departureAllowedByTime || doorOpen || platformDoorOpen
                || holdIndication || atbTransientPending)
                return false;
            if (virtualStation) return virtualStopped;
            return arrived && doorOpenedAtStation && requiresDoorOpen;
        }

        /// <summary>
        /// 开门施加制动 / ATO 停稳保持制动：仅在 ATO 有效（AM 模式）且无 EB/ATB 干预时输出。
        /// ATO 停稳后 ATO 控制脱开、等待下一次 ATO 启动或司机接管期间（atoStoppedWaiting）同样输出；
        /// RM/CM 不输出，避免覆盖司机手动制动手柄。
        /// </summary>
        internal static bool ShouldApplyAtoHoldBrake(DrivingMode mode, bool doorOpen,
            bool atoStoppedWaiting, bool ebActive, bool atbArrivalEb, bool atbActivationFlash)
        {
            return mode == DrivingMode.AM && !ebActive && !atbArrivalEb
                && !atbActivationFlash && (doorOpen || atoStoppedWaiting);
        }

        /// <summary>ATO 保持制动档位：沿用原开门施加的 B4，车辆制动档位不足时退到最大常用档。</summary>
        internal static int GetAtoHoldBrakeNotch(int brakeNotches)
        {
            return Math.Min(4, Math.Max(1, brakeNotches));
        }

        /// <summary>
        /// 是否由 ATC 触发自动 EB：外部 EB、OFF/RMR、RM 及以上、IXL 及以下不触发；
        /// 扣车停稳显示的“EB 干预速度归零”（holdDisplayZero）本身不是触发源，
        /// 只有真正的 EB 干预速度为 0、扣车站内移动（&gt;0.5km/h）或越过移动授权终点才触发。
        /// </summary>
        internal static bool ShouldTriggerAutomaticEb(
            bool externalEmergencyBrake, bool offMode, bool rmrMode,
            DrivingMode mode, OperationLevel level, double speed, double ebSpeed,
            bool holdDisplayZero, bool holdAtStopMoving, bool movementAuthorityOverrun,
            EbState ebState)
        {
            return !externalEmergencyBrake
                && !offMode && !rmrMode
                && mode < DrivingMode.RM
                && level > OperationLevel.IXL
                && speed > 0
                && (((ebSpeed <= 0) && !holdDisplayZero)
                    || holdAtStopMoving || movementAuthorityOverrun)
                && ebState == EbState.None;
        }

        /// <summary>
        /// 记忆定位快速初始化后，在进路闭塞区内尚未完成正常头部识别，但轨旁已按进路闭塞
        /// 固定闭塞授予受限 CBTC 移动授权（已定位、无线电正常、授权终点在车前）。
        /// 该状态下车辆应按 CBTC 曲线人工驾驶（进路闭塞区内不启用 ATO），不能套用普通
        /// “未识别/无授权”的 EB 3km/h 逻辑。离开进路闭塞区、失去无线、未定位或授权无效时返回 false。
        /// </summary>
        private static bool HasQuickInitializationRouteBlockAuthority()
        {
            return memoryLocalizationActive
                && memoryLocalizationQuickInitialized
                && signalMode == OperationLevel.CBTC
                && localised
                && mapPlugin != null
                && mapPlugin.InRouteBlockZone
                && UrbalisState.RadioAvailable
                && !UrbalisState.RadioFailure
                && movementEndpoint != null
                && movementEndpoint.Location > location + 0.01;
        }

        /// <summary>
        /// 轨旁 MAP 可用后首次读取 <c>StartMemoryLocalization</c>，启动记忆定位会话：
        /// 置 Pending、清除定位并显示 L 图标；上电默认级别保持不变（默认 CM CBTC，不强制降为 IXL）。
        /// 会话启动判定每个场景只执行一次（mapPlugin 首次非空时）。
        /// </summary>
        private static void UpdateMemoryLocalizationSession()
        {
            if (mapPlugin == null || memoryLocalizationInitialized) return;
            if (!mapPlugin.StartMemoryLocalization)
            {
                memoryLocalizationInitialized = true;
                memoryLocalizationJumpPending = false;
                return;
            }
            if (memoryLocalizationJumpPending)
            {
                // BVE 跳站：StartMemoryLocalization 是场景级标志（第一站），不能跳站到正线后
                // 又无端重现 L 图标。等 MAP 消费跳站后的位置再判定：
                // 只有跳入库内进路闭塞区才重新开始会话，跳到正线/无区段配置时不再重放。
                if (Math.Abs(mapPlugin.SelfTrainLocation - location) > 1.0)
                {
                    // 本 Tick 尚未把跳站后的位置写给 MAP，下一 Tick 再判断（避免沿用旧 InRouteBlockZone）
                    return;
                }
                if (!mapPlugin.HasRouteBlockZones || !mapPlugin.InRouteBlockZone)
                {
                    memoryLocalizationInitialized = true;
                    memoryLocalizationJumpPending = false;
                    Log($"记忆定位: BVE 跳站不在记忆定位区，不启动会话 (位置={location:F1})");
                    PluginLog.Write($"记忆定位: BVE 跳站未进入进路闭塞区，不启动记忆定位会话 (位置={location:F1})");
                    return;
                }
                memoryLocalizationJumpPending = false;
            }

            memoryLocalizationInitialized = true;

            memoryLocalizationActive = true;
            memoryLocalizationQuickInitialized = false;
            memoryLocalizationEnteredRouteBlockZone = false;
            memoryLocalizationHiddenLogged = false;
            UrbalisState.MemoryLocalization = MemoryLocalizationState.Pending;
            UrbalisState.MemoryLocalizationVisible = true;
            localised = false;
            BaliseCount = 0;

            Log("记忆定位: 已进入记忆定位状态，等待确认信标");
            PluginLog.Write($"记忆定位: 进入(等待确认) 已进入记忆定位状态，等待确认信标 "
                + $"(位置={location:F1}, 当前级别={signalMode})");
        }

        /// <summary>
        /// 记忆定位 L 图标的退场条件：
        /// 配置了进路闭塞区时，曾进入后离开即隐藏；无进路闭塞区配置时，以正常识别完成并进入 CBTC 兜底，
        /// 避免图标永久停留。状态枚举保留供日志/调试查看。
        /// </summary>
        private static void UpdateMemoryLocalizationVisibility()
        {
            if (!memoryLocalizationActive || mapPlugin == null) return;
            if (!UrbalisState.MemoryLocalizationVisible) return;

            if (mapPlugin.HasRouteBlockZones)
            {
                if (mapPlugin.InRouteBlockZone)
                {
                    memoryLocalizationEnteredRouteBlockZone = true;
                    return;
                }
                if (memoryLocalizationEnteredRouteBlockZone)
                {
                    HideMemoryLocalizationIcon("已离开进路闭塞区");
                    return;
                }
            }
            if (signalMode == OperationLevel.CBTC && mapPlugin.TrainIdentified)
            {
                HideMemoryLocalizationIcon("正常识别完成");
            }
        }

        private static void HideMemoryLocalizationIcon(string reason)
        {
            if (!UrbalisState.MemoryLocalizationVisible) return;
            UrbalisState.MemoryLocalizationVisible = false;
            if (memoryLocalizationHiddenLogged) return;
            memoryLocalizationHiddenLogged = true;
            Log($"记忆定位: 隐藏L图标（{reason}）");
            PluginLog.Write($"记忆定位: 隐藏L图标（{reason}） 状态={UrbalisState.MemoryLocalization} "
                + $"位置={location:F1} 级别={signalMode} 已识别={mapPlugin?.TrainIdentified}");
        }

        private static void ApplyHandles(AtsPlugin atsPlugin, HandleSet handles) {
            if (atsPlugin == null) return;
            // 新旧信号系统转换预留：屏蔽期间只跳过最终 AtsHandles 写入，
            // 不重置面板、DMI 或内部状态；面板和车辆接口输出仍照常更新。
            if (VehicleInterface.AtsOutputSuppressed) return;
            var set = atsPlugin.AtsHandles;
            set.PowerNotch = handles.PowerNotch;
            set.BrakeNotch = handles.BrakeNotch;
            set.ReverserPosition = handles.ReverserPosition;
            set.ConstantSpeedMode = handles.ConstantSpeedMode;
        }

        private static void WritePanel(IList<int> panel, int index, int value) {
            if (panel == null || index < 0 || index >= panel.Count) return;
            panel[index] = value;
        }

        /// <summary>按一下 Auto：根据当前 BVE 原始车辆面板亮度一次性映射 DMI 亮度。</summary>
        private static void ApplyAutoBrightnessChoice()
        {
            var illuminance = ReadPanelIlluminance(location);
            var min = Math.Max(10, Math.Min(100, Config.AutoBrightnessMin));
            var max = Math.Max(min, Math.Min(100, Config.AutoBrightnessMax));
            var target = (int)Math.Round(min + (max - min) * illuminance,
                MidpointRounding.AwayFromZero);
            target = Math.Max(min, Math.Min(max, target));
            UrbalisState.Brightness = target;
            Log("自动亮度: 面板亮度 " + illuminance.ToString("F2") + " -> " + target + "%");
        }

        private static double ReadPanelIlluminance(double trainLocation)
        {
            try
            {
                var objects = Scenario?.Map?.CabIlluminanceObjects;
                if (objects != null && objects.Count > 0)
                {
                    var value = objects.GetValueAt(trainLocation);
                    if (!double.IsNaN(value) && !double.IsInfinity(value))
                        return Math.Max(0, Math.Min(1, value));
                }
            }
            catch
            {
                // 线路没有 CabIlluminance 或场景切换中时按白天处理
            }
            return 1.0;
        }



        // 把目标距离折算成距离条上的像素数量。
        private static int distanceToPixel(double targetdistance) {
            int tgpixel = -10;
                if (targetdistance < 1)
                {
                    tgpixel = 0;
                }
                else if (targetdistance < 2)
                {
                    tgpixel = Convert.ToInt32(0 + (targetdistance - 1) / 1 * 20);
                }
                else if (targetdistance < 5)
                {
                    tgpixel = Convert.ToInt32(20 + (targetdistance - 2) / 3 * 25);
                }
                else if (targetdistance < 10)
                {
                    tgpixel = Convert.ToInt32(50 + (targetdistance - 5) / 5 * 20);
                }
                else if (targetdistance < 20)
                {
                    tgpixel = Convert.ToInt32(70 + (targetdistance - 10) / 10 * 20);
                }
                else if (targetdistance < 50)
                {
                    tgpixel = Convert.ToInt32(90 + (targetdistance - 20) / 30 * 25);
                }
                else if (targetdistance < 100)
                {
                    tgpixel = Convert.ToInt32(118 + (targetdistance - 50) / 50 * 20);
                }
                else if (targetdistance < 200)
                {
                    tgpixel = Convert.ToInt32(138 + (targetdistance - 100) / 100 * 20);
                }
                else if (targetdistance < 500)
                {
                    tgpixel = Convert.ToInt32(158 + (targetdistance - 200) / 300 * 25);
                }
                else if (targetdistance < 1000)
                {
                    tgpixel = Convert.ToInt32(185 + (targetdistance - 500) / 500 * 15);
                }
                else
                {
                    tgpixel = 200;
                }
            return tgpixel;
        }

        // 根据把目标距离设定距离条的颜色。
        private static void distanceToColor(double targetspeed, double targetdistance) {
            if (targetspeed < 0) {
                UrbalisState.TargetDistanceColor = UrbalisState.DistanceGreen;
            } else if (targetspeed == 0) {
                if (targetdistance < 150) {
                    UrbalisState.TargetDistanceColor = UrbalisState.DistanceRed;
                } else if (targetdistance < 300) {
                    UrbalisState.TargetDistanceColor = UrbalisState.DistanceOrange;
                } else {
                    UrbalisState.TargetDistanceColor = UrbalisState.DistanceGreen;
                }
            } else if (targetspeed <= 25) {
                if (targetdistance < 300) {
                    UrbalisState.TargetDistanceColor = UrbalisState.DistanceOrange;
                } else {
                    UrbalisState.TargetDistanceColor = UrbalisState.DistanceGreen;
                }
            } else if (targetspeed <= 60) {
                if (targetdistance < 150) {
                    UrbalisState.TargetDistanceColor = UrbalisState.DistanceOrange;
                } else {
                    UrbalisState.TargetDistanceColor = UrbalisState.DistanceGreen;
                }
            } else {
                UrbalisState.TargetDistanceColor = UrbalisState.DistanceGreen;
            }
        }

        private static int[] pow10 = new int[] { 1, 10, 100, 1000 };

        private static int D(int src, int digit)
        {
            if (pow10[digit] > src)
            {
                return 10;
            }
            else if (digit == 0 && src == 0)
            {
                return 0;
            }
            else
            {
                return src / pow10[digit] % 10;
            }
        }
    }
}
