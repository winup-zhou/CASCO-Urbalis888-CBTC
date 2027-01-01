using System;
using System.Collections.Generic;

using BveEx.Extensions.Native;
using BveEx.Extensions.Native.Input;
using BveEx.PluginHost.Input;

namespace Urbalis888
{
    public static partial class Urbalis888Ats
    {
        private static bool a1Down, b1Down, rmKeyDown, bmKeyDown, doorModeKeyDown, atbKeyDown;

        internal static void ClearAtsKeyLatches()
        {
            a1Down = b1Down = rmKeyDown = bmKeyDown = doorModeKeyDown = atbKeyDown = false;
        }

        public static int time;
        public static int doorOpenTime, doorCloseTime;

        // ───────────────────────────── 按键 ─────────────────────────────

        /// <summary>
        /// ATS 按键按下。原来由 BVE 直接调用导出的 KeyDown，现在由 BveEx 的
        /// <see cref="AtsKeySet.AnyKeyPressed"/> 事件转发，键名也换成 BveEx 的 <see cref="AtsKeyName"/>。
        /// </summary>
        internal static void KeyDown(AtsKeyName key)
        {
            // ATC 重启中/重启完成待重新激活：屏蔽全部 ATS 键。
            if (UrbalisState.AtcState == AtcOperatingState.Restarting
                || UrbalisState.AtcState == AtcOperatingState.RestartStandby)
            {
                ClearAtsKeyLatches();
                return;
            }
            // ATC 旁路（EUM）：ATC 不输出任何干预，只允许门模式开关操作（M7 正常显示），
            // ATO/RM/BM/ATB 等模式键全部忽略。旁路打开且正在等待重启（RestartPending）
            // 期间同样按旁路处理（重启等待阶段仍显示旁路页）。
            if (UrbalisState.AtcBypassed)
            {
                if (key == Config.DoorModeKey)
                {
                    if (!doorModeKeyDown)
                    {
                        doorModeKeyDown = true;
                        QueueAtsSound(Config.SoundDoorModeToggle);
                        doorMode = doorMode == DoorMode.MM
                            ? DoorMode.AM
                            : doorMode == DoorMode.AM ? DoorMode.AA : DoorMode.MM;
                        Log("车门模式切换(ATC旁路): " + doorMode);
                    }
                }
                a1Down = b1Down = rmKeyDown = bmKeyDown = atbKeyDown = false;
                return;
            }
            // ATB 按钮在驾驶室退激活（OFF）时仍可操作，用于无人折返。
            if (key == Config.AtbKey)
            {
                if (!atbKeyDown)
                {
                    atbKeyDown = true;
                    QueueAtsSound(Config.SoundButtonPress);
                    var atbLog = $"ATB按钮: 激活={UrbalisState.AtbActive} 有效={UrbalisState.AutoTurnbackAvailable} "
                        + $"驾驶室激活={UrbalisState.CabActive} 钥匙={VehicleInterface.KeySwitchOn} "
                        + $"级别={signalMode} 定位={localised} 站={mapPlugin?.WaysideStationId}";
                    Log(atbLog);
                    PluginLog.Write(atbLog);
                    if (!UrbalisState.AtbActive && UrbalisState.AutoTurnbackAvailable)
                    {
                        ActivateAtb();
                    }
                }
            }

            // OFF（方向手柄零位）时只屏蔽 ATS 物理按键；DMI 触摸屏按钮仍可用。
            if (UrbalisState.OffMode)
            {
                a1Down = false;
                b1Down = false;
                rmKeyDown = false;
                bmKeyDown = false;
                doorModeKeyDown = false;
                return;
            }
            if (key == Config.AtoKey1
                || (!Config.AtoSingleKey && key == Config.AtoKey2))
            {
                // 双按键模式：同时按下配置的 ATO 两个键；单按键模式：只按 ato1
                if (key == Config.AtoKey1)
                {
                    if (!a1Down) QueueAtsSound(Config.SoundButtonPress);
                    a1Down = true;
                }
                if (!Config.AtoSingleKey && key == Config.AtoKey2)
                {
                    if (!b1Down) QueueAtsSound(Config.SoundButtonPress);
                    b1Down = true;
                }
                var atoRequested = Config.AtoSingleKey ? a1Down : (a1Down && b1Down);
                if (atoRequested && ATO.IsAvailable())
                {
                    driveMode = DrivingMode.AM;
                    atoEngaged = true;
                }
                else if (atoRequested)
                {
                    Log("无法进入 AM: " + ATO.GetUnavailableReason());
                }
            }
            else if (key == Config.RmKey)
            {
                if (rmKeyDown) return;
                rmKeyDown = true;
                QueueAtsSound(Config.SoundButtonPress);
                // RM 模式按钮：RM 指示灯点亮（速度低于 RM 限速且接近移动授权终点）时才可进入 RM
                if (UrbalisState.RMButtonLit)
                {
                    var wasSignalOverrun = BMSignalOverrun;
                    ebState = EbState.None;
                    signalMode = OperationLevel.IXL;
                    driveMode = DrivingMode.RM;
                    RMstatus = true;
                    // 保留 BM 预选显示，但消除本次 BM 的自动升级触发；
                    // 需要司机在 RM 下重新选择 BM 后才会再次自动升级。
                    BMPreselectedInRm = false;
                    BMsel = false;
                    BMSignalOverrun = false;
                    if (wasSignalOverrun)
                    {
                        // 越过信号机后转 RM 只确认越界；仍须通过前方信号机并重新识别，
                        // 不能因为转 RM 就立即自动升级回 CBTC。
                        if (!bmHeadIdentificationPending)
                            ArmBmHeadIdentificationHold("BM 越过信号机");
                    }
                    UrbalisState.EbLevel = EbLevelState.None;
                    UrbalisState.RadioFailure = false;
                    FixIncompatibleModes();
                    Log("RM 按钮：降级到 IXL 并清除 BM 选择");
                    PluginLog.Write("RM 按钮：降级到 IXL 并清除 BM 选择");
                }
                else if (UrbalisState.Driving != DrivingMode.RM)
                {
                    Log("无法进入 RM: 需速度低于 RM 限速，且处于 IXL 或距移动授权终点小于 rmbuttondistance");
                }
            }
            else if (key == Config.BmKey)
            {
                if (bmKeyDown) return;
                bmKeyDown = true;
                QueueAtsSound(Config.SoundButtonPress);
                // Home：模式预选
                // 选择框显示期间不能再次按 BM 取消/重触发，必须完成强制/非强制选择
                if (BMsel) return;
                // 只要列车停稳即可按 BM，不受 RM 预选状态限制
                if (!(nowSpeed > 0))
                {
                    BMsel = true;
                    BMselStartTime = time;
                }
            }
            else if (key == Config.DoorModeKey)
            {
                if (doorModeKeyDown) return;
                doorModeKeyDown = true;
                QueueAtsSound(Config.SoundDoorModeToggle);
                doorMode = doorMode == DoorMode.MM
                    ? DoorMode.AM
                    : doorMode == DoorMode.AM ? DoorMode.AA : DoorMode.MM;
                Log("车门模式切换: " + doorMode);
            }
        }

        internal static void KeyUp(AtsKeyName key)
        {
            if (key == Config.AtoKey1 && a1Down)
            {
                a1Down = false;
                QueueAtsSound(Config.SoundButtonRelease);
            }
            if (key == Config.AtoKey2 && b1Down)
            {
                b1Down = false;
                QueueAtsSound(Config.SoundButtonRelease);
            }
            if (key == Config.RmKey && rmKeyDown)
            {
                rmKeyDown = false;
                QueueAtsSound(Config.SoundButtonRelease);
            }
            if (key == Config.BmKey && bmKeyDown)
            {
                bmKeyDown = false;
                QueueAtsSound(Config.SoundButtonRelease);
            }
            if (key == Config.DoorModeKey) doorModeKeyDown = false;
            if (key == Config.AtbKey && atbKeyDown)
            {
                atbKeyDown = false;
                QueueAtsSound(Config.SoundButtonRelease);
            }
        }

        // ───────────────────────────── 地上子 ─────────────────────────────

        private const int BmPointBase = 100000;

        /// <summary>
        /// BM 应答器 Optional 编码（十进制，便于地图文件书写）：
        /// Optional = 停车点相对应答器距离[m] * 100000 + 防护点相对应答器距离[m]。
        /// 地图侧可用 (停车点绝对位置 - distance) * 100000 + (防护点绝对位置 - distance)。
        /// </summary>
        private static bool TryDecodeBmPoints(int optional, out double stopPoint, out double protectionPoint)
        {
            if (optional <= 0)
            {
                stopPoint = double.NaN;
                protectionPoint = double.NaN;
                return false;
            }
            // 兼容未迁移的旧地图：Optional 直接是下一闭塞的绝对终点位置
            if (optional <= 0xFFFF)
            {
                protectionPoint = optional;
                stopPoint = protectionPoint - Config.BMSafetyDistance;
                return true;
            }
            var stopDistance = optional / BmPointBase;
            var protectionDistance = optional % BmPointBase;
            stopPoint = location + stopDistance;
            protectionPoint = location + protectionDistance;
            return true;
        }

        private static void ApplyBmPoints(double stopPoint, double protectionPoint, string source)
        {
            if (mapPlugin != null)
            {
                var start = mapPlugin.CbtcTerritoryStart;
                var end = mapPlugin.CbtcTerritoryEnd;
                if (stopPoint < start || stopPoint > end
                    || protectionPoint < start || protectionPoint > end)
                {
                    Log($"{source}: 授权终点不在 CBTC 区域 ({stopPoint:F1}/{protectionPoint:F1})，视为无效");
                    stopPoint = Math.Min(Math.Max(stopPoint, start), end);
                    protectionPoint = Math.Min(Math.Max(protectionPoint, start), end);
                }
            }
            if (protectionPoint < stopPoint) protectionPoint = stopPoint;
            BMStopPoint = stopPoint;
            BMProtectionPoint = protectionPoint;
            stoppingEndpoint = new SpeedLimit(0, stopPoint);
            movementEndpoint = new SpeedLimit(0, protectionPoint);
            Log($"{source}: 停车点={stopPoint:F1}, 防护点={protectionPoint:F1}");
        }

        internal static void SetBeaconData(BeaconPassedEventArgs data)
        {
            // ATC 重启/旁路期间忽略所有 968xx 应答器：不累计定位、不触发 96804/96805，
            // 确保恢复后必须重新完成定位初始化。
            if (UrbalisState.AtcOffline) return;
            switch (data.Type)
            {
                case 96801:
                case 96802:
                    // Urbalis 主 / Urbalis 填充
                    if (!localised) BaliseCount += 1;
                    if (signalMode < OperationLevel.BM)
                    {
                        var holdIxl = ShouldHoldIxlForMemoryLocalization();
                        if (!holdIxl && (mapPlugin == null || !mapPlugin.UpgradeBlockedBySignal))
                        {
                            signalMode = OperationLevel.BM;
                            RMstatus = false;
                        }
                        else if (holdIxl)
                        {
                            // 记忆定位会话未完成（确认前/确认失败/未快速初始化）期间，
                            // 库内 96801/96802 不按普通点式 BM 流程提前升级，保持 IXL。
                            if (!memoryLocalizationBmHoldLogged)
                            {
                                memoryLocalizationBmHoldLogged = true;
                                Log($"记忆定位: 会话未完成，保持 IXL 并忽略 {data.Type} 的 BM 升级 (状态={UrbalisState.MemoryLocalization})");
                                PluginLog.Write($"记忆定位: 保持 IXL，忽略 {data.Type} 触发的 BM 升级 "
                                    + $"(位置={location:F1}, 状态={UrbalisState.MemoryLocalization})");
                            }
                        }
                    }
                    if (!UrbalisState.RadioFailure) FixIncompatibleModes();
                    if (signalMode == OperationLevel.BM)
                    {
                        var signalLocation = location + data.Distance;
                        double stopPoint, protectionPoint;
                        var decoded = TryDecodeBmPoints(data.Optional, out stopPoint, out protectionPoint);
                        if (!decoded)
                        {
                            // 兼容未迁移旧地图：Optional 为下一闭塞终点
                            protectionPoint = data.Optional;
                            stopPoint = protectionPoint - Config.BMSafetyDistance;
                        }

                        // 填充应答器可能布置在前前个信号机：中间闭塞未开放时，
                        // 不能用本应答器更远的 MA 覆盖已有（更近的）MA。
                        if (mapPlugin != null
                            && !mapPlugin.IsSignalPathOpenForBm(location, signalLocation))
                        {
                            Log($"{data.Type}: 到目标信号机 {signalLocation:F1} 之间存在未开放闭塞，保留原移动授权");
                            break;
                        }

                        // 主/填充应答器与信号机、闭塞唯一对应：
                        // 同一信号机（闭塞起点）下的 96801/96802 共享一组数据；进入下一信号机时整组清除。
                        if (BMSignalLocation < 0 || Math.Abs(signalLocation - BMSignalLocation) > 1.0)
                        {
                            BMSignalLocation = signalLocation;
                            BMMainValid = false;
                            BMFillValid = false;
                            BMMainSignalLocation = signalLocation;
                            BMFillSignalLocation = signalLocation;
                        }
                        if (data.Type == 96801)
                        {
                            BMMainStopPoint = stopPoint;
                            BMMainProtectionPoint = protectionPoint;
                            BMMainSignalLocation = BMSignalLocation;
                            BMMainValid = true;
                        }
                        else
                        {
                            BMFillStopPoint = stopPoint;
                            BMFillProtectionPoint = protectionPoint;
                            BMFillSignalLocation = BMSignalLocation;
                            BMFillValid = true;
                        }

                        var signalOpen = mapPlugin?.IsSignalOpenForBm(data.SignalIndex, signalLocation)
                                         ?? data.SignalIndex > 0;
                        if (signalOpen)
                        {
                            ApplyBmPoints(stopPoint, protectionPoint,
                                data.Type == 96801 ? "BM主应答器(信号开放)" : "BM填充应答器(信号开放)");
                        }
                        else if (data.Type == 96801 && localised)
                        {
                            // 主应答器在信号关闭时被越过：立即视为越过信号机。
                            // 应答器里的防护点可能包含 Overlap，不能据此继续延伸授权。
                            BMSignalOverrun = true;
                            if (!bmHeadIdentificationPending)
                                ArmBmHeadIdentificationHold("BM 主应答器越过关闭信号机");
                            ApplyBmPoints(location, location, "BM主应答器(信号关闭，越过信号机)");
                            Log("越过关闭信号机的主应答器，触发紧急制动");
                        }
                        else
                        {
                            ApplyBmPoints(signalLocation - Config.BMSafetyDistance, signalLocation,
                                "BM应答器(信号关闭)");
                        }
                    }
                    break;
                case 96803:
                    // Urbalis 定位
                    if (memoryLocalizationActive
                        && UrbalisState.MemoryLocalization == MemoryLocalizationState.Pending)
                    {
                        // 记忆定位确认前，库内早期 FB 不参与定位，避免未确认就建立定位；
                        // 确认失败后（Failed）恢复计数，正常 96803 重新累计定位。
                        Log("记忆定位: 确认前忽略 96803 定位应答器（不累计定位）");
                        break;
                    }
                    if (!localised) BaliseCount += 1;
                    FixIncompatibleModes();
                    break;
                case 96804:
                    // 记忆定位确认信标：Optional=1 成功，0 或其它值失败
                    if (!memoryLocalizationActive)
                    {
                        Log($"记忆定位: 未处于记忆定位会话，忽略 96804 确认信标 (Optional={data.Optional})");
                        break;
                    }
                    if (data.Optional == 1)
                    {
                        // 确认成功即由记忆位置建立定位，但保持当前级别（IXL）等待 96805 快速初始化。
                        UrbalisState.MemoryLocalization = MemoryLocalizationState.Confirmed;
                        localised = true;
                        BaliseCount = 0;
                        FixIncompatibleModes();
                        Log($"记忆定位: 确认成功（Optional={data.Optional}），已由记忆位置建立定位");
                        PluginLog.Write($"记忆定位: 确认成功 (Optional={data.Optional}, 位置={location:F1}, "
                            + $"定位={localised}, 级别={signalMode})");
                    }
                    else
                    {
                        // 确认失败：清除定位并允许后续 96803 正常重新累计定位。
                        UrbalisState.MemoryLocalization = MemoryLocalizationState.Failed;
                        localised = false;
                        BaliseCount = 0;
                        FixIncompatibleModes();
                        Log($"记忆定位: 确认失败（Optional={data.Optional}），已清除定位，等待 96803 重新定位");
                        PluginLog.Write($"记忆定位: 确认失败（Optional={data.Optional}） 已清除定位，"
                            + $"等待正常 96803 重新定位 (位置={location:F1}, 级别={signalMode})");
                    }
                    // 无论成功/失败，L 图标保持显示（直到离开进路闭塞区或正常识别完成）。
                    break;
                case 96805:
                    // 快速初始化信标：仅记忆定位已确认、无线正常且设备能力完整时直接升级 CBTC
                    if (!memoryLocalizationActive)
                    {
                        Log($"记忆定位: 未处于记忆定位会话，忽略 96805 快速初始化信标 (Optional={data.Optional})");
                        break;
                    }
                    {
                        var blockReason = GetQuickInitializationBlockReason();
                        if (blockReason == null)
                        {
                            signalMode = OperationLevel.CBTC;
                            RMstatus = false;
                            BMPreselectedInRm = false;
                            FixIncompatibleModes();
                            memoryLocalizationQuickInitialized = true;
                            var radioInZone = mapPlugin?.IsInRadioZone(location) ?? false;
                            Log($"记忆定位: 快速初始化成功，升级CBTC (位置={location:F1}, 确认={UrbalisState.MemoryLocalization}, "
                                + $"定位={localised}, 无线电={radioInZone})");
                            PluginLog.Write($"记忆定位: 快速初始化成功，升级CBTC (Optional={data.Optional}, "
                                + $"位置={location:F1}, 确认={UrbalisState.MemoryLocalization}, 定位={localised}, "
                                + $"设备={deviceCapability}, 无线区内={radioInZone}, "
                                + $"RadioFailure={UrbalisState.RadioFailure}, 级别={signalMode})");
                        }
                        else
                        {
                            var radioInZone = mapPlugin?.IsInRadioZone(location);
                            Log($"记忆定位: 快速初始化未执行: {blockReason}");
                            PluginLog.Write($"记忆定位: 快速初始化未执行: {blockReason} (位置={location:F1}, "
                                + $"确认={UrbalisState.MemoryLocalization}, 定位={localised}, "
                                + $"设备={deviceCapability}, 无线区内={radioInZone}, "
                                + $"RadioFailure={UrbalisState.RadioFailure}, 级别={signalMode})");
                        }
                    }
                    break;
            }
        }

        /// <summary>
        /// 快速初始化信标（96805）升级 CBTC 前的条件检查。
        /// 返回 null 表示满足全部条件；否则返回具体未满足原因（用于日志）。
        /// 无线电判断直接使用当前位置 mapPlugin.IsInRadioZone(location)、
        /// 设备能力与 RadioFailure，不依赖可能滞后一帧的 mapPlugin.RadioAvailable。
        /// </summary>
        private static string GetQuickInitializationBlockReason()
        {
            var reasons = new List<string>();
            if (UrbalisState.MemoryLocalization != MemoryLocalizationState.Confirmed)
                reasons.Add($"记忆定位未确认(状态={UrbalisState.MemoryLocalization})");
            if (!localised) reasons.Add("未定位");
            if (deviceCapability != DeviceCapability.Full)
                reasons.Add($"设备能力不足({deviceCapability}，需要Full)");
            if (mapPlugin == null)
                reasons.Add("无MAP插件");
            else if (!mapPlugin.IsInRadioZone(location))
                reasons.Add($"当前位置不在无线覆盖区(location={location:F1})");
            if (UrbalisState.RadioFailure) reasons.Add("无线电故障(RadioFailure)");
            if (signalMode == OperationLevel.CBTC)
                reasons.Add("已处于CBTC");
            else if (signalMode > OperationLevel.CBTC)
                reasons.Add($"级别异常({signalMode})");
            return reasons.Count == 0 ? null : string.Join("; ", reasons);
        }

        /// <summary>
        /// 记忆定位会话未完成（确认前/确认失败/未完成快速初始化）期间是否应保持 IXL：
        /// 配置了进路闭塞区时，在库内进路闭塞区（InRouteBlockZone）内保持 IXL；
        /// 无进路闭塞区配置时，在 L 图标显示期间（正常识别完成前）保持 IXL。
        /// 离开进路闭塞区/正常识别完成/快速初始化成功后恢复正常 96801/96802 逻辑。
        /// </summary>
        private static bool ShouldHoldIxlForMemoryLocalization()
        {
            if (!memoryLocalizationActive || memoryLocalizationQuickInitialized) return false;
            if (UrbalisState.MemoryLocalization == MemoryLocalizationState.None) return false;
            if (mapPlugin != null && mapPlugin.HasRouteBlockZones)
                return mapPlugin.InRouteBlockZone;
            return UrbalisState.MemoryLocalizationVisible;
        }

        internal static void SetSignal(int signal)
        {
            if (UrbalisState.AtcOffline) return;
            var signalOpen = mapPlugin?.IsSignalOpen(signal) ?? signal > 0;
            UrbalisState.SignalOpen = signalOpen;

            // 通信 BM：有无线时列车可从 ZC 实时获得前方信号机状态，
            // 信号开放后直接延伸移动授权，无需切 RM 去刷应答器。
            // 非通信 BM（点式）：只能通过有源信标更新变量信息，
            // 信号开放后必须由司机转 RM 越过信号机、刷到有效应答器后再恢复 CM-BM / AM-BM。
            if (signalOpen && signalMode == OperationLevel.BM
                && deviceCapability == DeviceCapability.Full
                && !UrbalisState.RadioFailure)
            {
                // 通信 BM 已具备 ZC 移动授权时，Tick 会直接使用 CBTC MA；
                // 不再依赖该信号机主/填充应答器数据延伸。
                if (mapPlugin != null && mapPlugin.TrainIdentified) return;
                // 尚未完成头部识别时不使用通信 BM：按点式 BM 由主/填充应答器更新授权，
                // 不能在信号开放时仅凭 ZC 状态自行延伸。
                if (mapPlugin != null) return;
                if (mapPlugin != null
                    && !mapPlugin.IsSignalPathOpenForBm(location, BMSignalLocation))
                {
                    return;
                }

                // 通信 BM：信号开放时直接返回该信号机主应答器信息（存在时优先主应答器）
                if (BMSignalLocation >= location - 1 && BMMainValid)
                {
                    ApplyBmPoints(BMMainStopPoint, BMMainProtectionPoint, "ZC信号开放/主应答器");
                }
                else if (BMSignalLocation >= location - 1 && BMFillValid)
                {
                    ApplyBmPoints(BMFillStopPoint, BMFillProtectionPoint, "ZC信号开放/填充应答器");
                }
                else
                {
                    Log("ZC信号开放，但该信号机没有可用的主应答器信息");
                }
            }
        }

        internal static void HornBlow(int type)
        {
        }

        // ───────────────────────────── 兼容旧语义 ─────────────────────────────

        /// <summary>对应旧 ATS 插件的 Initialize(int initialHandlePosition)。</summary>
        internal static void Initialize(int initialHandlePosition)
        {
            ResetState();
        }

        public static void DoorOpen()
        {
            doorOpen = true;
            doorOpenTime = time;
        }

        public static void DoorClose()
        {
            doorOpen = false;
            doorCloseTime = time;
        }
    }
}
