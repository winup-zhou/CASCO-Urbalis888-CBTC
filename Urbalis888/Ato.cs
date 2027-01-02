using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Urbalis888 {

    /// <summary>
    /// 本项目的 ATO 速度控制器（独立实现）。
    /// 设计目标：跟踪推荐速度曲线、平滑转换牵引/制动档位，并在车站前按
    /// 距离约束收敛到停车点。不依赖外部自动运行库。
    /// </summary>
    static class ATO {

        public static double lastRecSpeed, recAccel;

        public static int outputNotch, lastOutputTime;
        public static int lastRecTime;
        private static bool brakeNotchConfigLogged;
        private static bool powerNotchConfigLogged;
        private static bool powerFallbackLogged;

        // 时间常数与调参统一在 [ato] 段（Config.cs），这里只保留与停车保护有关的常量。
        // 距离停车点 2m 内不再计入反应距离，避免数值上剩余距离很小时把名义停车曲线
        // 误判成“需要满制动”，从而在最后几厘米产生制动冲动。
        private const double StopGuardReactionMinDistance = 2.0;
        private const double CoastTargetSettledBand = 0.05;
        private static int lastDriveDirection;
        private static double controlTargetSpeed;
        private static double lastRawRecSpeed;
        private static bool coastingActive;
        private static bool lastCoastState;
        private static bool hasSmoothedAccel;
        private static double smoothedAccel;
        private static int lastBrakeNotchChangeTime;
        private static bool configLogged;
        private static bool stopGuardActive;

        public static void ResetCache() {
            lastRecSpeed = recAccel = 0;
            lastRecTime = outputNotch = lastOutputTime = 0;
            controlTargetSpeed = 0;
            brakeNotchConfigLogged = false;
            powerNotchConfigLogged = false;
            powerFallbackLogged = false;
            configLogged = false;
            lastDriveDirection = 0;
            lastRawRecSpeed = 0;
            coastingActive = false;
            lastCoastState = false;
            hasSmoothedAccel = false;
            smoothedAccel = 0;
            lastBrakeNotchChangeTime = 0;
            stopGuardActive = false;
        }

        /// <summary>
        /// 估计推荐速度曲线的变化率，作为速度控制器的前馈项。
        /// </summary>
        public static void UpdateAccel(double speed, double recSpeed) {
            var now = Urbalis888Ats.time;
            if (now <= 0)
            {
                return;
            }

            var rawTarget = Math.Max(0, recSpeed);
            if (lastRecTime <= 0)
            {
                controlTargetSpeed = rawTarget;
                lastRecSpeed = controlTargetSpeed;
                lastRawRecSpeed = rawTarget;
                lastRecTime = now;
                return;
            }

            var elapsedMs = TimeOfDay.ElapsedMs(lastRecTime, now);
            if (elapsedMs <= 0)
            {
                return;
            }

            if (elapsedMs > 1000)
            {
                recAccel = 0;
                controlTargetSpeed = rawTarget;
                lastRecSpeed = controlTargetSpeed;
                lastRawRecSpeed = rawTarget;
                lastRecTime = now;
                return;
            }

            // 推荐速度受 600ms 地图通信/MA 刷新影响会出现约 1km/h 的锯齿。
            // 直接作为 ATO 目标会让比例项逐帧在牵引/制动之间来回切换。
            // 上升/下降都用一阶低通；下降不再“保持后突跳”，而是连续平滑跟随，
            // 只有单次下降超过 controltargetdropband（默认 2km/h，进站/限速突降）
            // 才立即跟随，避免大幅突降时滞后。
            if (rawTarget < controlTargetSpeed)
            {
                var drop = controlTargetSpeed - rawTarget;
                if (drop > Config.AtoControlTargetDropBand)
                {
                    controlTargetSpeed = rawTarget;
                }
                else
                {
                    var targetAlpha = 1.0 - Math.Exp(-elapsedMs
                        / (Config.AtoControlTargetFallSeconds * 1000.0));
                    controlTargetSpeed += (rawTarget - controlTargetSpeed) * targetAlpha;
                }
            }
            else if (rawTarget > controlTargetSpeed)
            {
                var targetAlpha = 1.0 - Math.Exp(-elapsedMs
                    / (Config.AtoControlTargetRiseSeconds * 1000.0));
                controlTargetSpeed += (rawTarget - controlTargetSpeed) * targetAlpha;
            }

            var rawAccel = (controlTargetSpeed - lastRecSpeed) * 1000.0 / elapsedMs;
            rawAccel = Math.Max(-20, Math.Min(20, rawAccel));
            var alpha = 1.0 - Math.Exp(-elapsedMs / (Config.AtoFeedforwardSeconds * 1000.0));
            recAccel += (rawAccel - recAccel) * alpha;
            lastRecSpeed = controlTargetSpeed;
            lastRawRecSpeed = rawTarget;
            lastRecTime = now;
        }

        /// <summary>
        /// 返回带符号的目标减速度：正数表示需要制动，负数表示需要加速/牵引。
        /// 保留此方法供调用方诊断和兼容使用。
        /// </summary>
        public static double GetCmdDecel(double speed, double recSpeed, double ebSpeed) {
            return -ComputeTargetAcceleration(speed, recSpeed, ebSpeed);
        }

        private static double ComputeTargetAcceleration(double speed, double recSpeed, double ebSpeed) {
            stopGuardActive = false;
            // 使用平滑后的控制目标，避免推荐速度锯齿直接进入比例项；
            // 若尚未经过 UpdateAccel，则退回原始推荐速度。
            var targetSpeed = lastRecTime > 0 ? controlTargetSpeed : Math.Max(0, recSpeed);
            if (ebSpeed >= 0)
            {
                // 留出少量 ATP 干预余量，避免控制器把速度推到 EB 限速附近。
                targetSpeed = Math.Min(targetSpeed, Math.Max(0, ebSpeed - 1.0));
            }

            var maxTraction = Math.Max(0.05, GetMaxAccelAt(Math.Abs(speed)));
            var maxBrake = Math.Max(0.1, -Config.MaxServiceDeceleration);

            // 推荐速度变化率前馈 + 速度误差反馈。前馈限幅到车辆加减速能力，
            // 避免推荐速度台阶跳变时产生远超车辆能力的瞬时指令。
            var feedforward = Math.Max(-maxBrake, Math.Min(maxTraction, recAccel));
            var acceleration = feedforward + (targetSpeed - speed) / Config.AtoSpeedResponseSeconds;

            // 车站停车距离保护（仅作为安全兜底）：
            // 正常停车由推荐速度曲线负责。这里只在列车逼近“最大常用制动也停不住”
            // 的包络时才补加制动；不能用 requiredBrake 无条件压制牵引，否则列车
            // 远低于推荐速度时也会被要求制动，出现制动后不再牵引、停站后无法起步。
            var station = StationManager.NextStation;
            if (station != null && !station.Pass && !StationManager.Arrived
                && !StationManager.Departed
                && station.StopPosition > -Config.LessInf + 1
                && station.StopPosition < Config.LessInf - 1)
            {
                var remaining = station.StopPosition - Urbalis888Ats.location;
                var stopTolerance = Math.Max(1.0, Config.DoorEnableWindow);
                // 要求开门的车站在停准后若尚未开门，ATO 保持制动，不允许直接起步；
                // 开门后 Arrived=true，会跳过本段，关门后可正常发车。
                if (StationManager.Stopped && !StationManager.Arrived
                    && station.RequiresDoorOpen
                    && Math.Abs(remaining) <= stopTolerance)
                {
                    stopGuardActive = true;
                    return -maxBrake;
                }
                // 已在本站停准或停稳后重新起步时，停车保护必须让位给发车；
                // 否则 stop 点附近的 requiredBrake 会把起步牵引压成 0。
                var atStationStop = StationManager.Stopped
                    && remaining <= stopTolerance;
                if (!atStationStop)
                {
                    // 停车保护只作为“已超出最大常用制动包络”时的兜底，不参与名义停车曲线。
                    // 旧逻辑在距停车点 0.1s 反应距离 + 5cm 余量后再判断 0.9×最大常用制动，
                    // 即使严格跟随 2km/h/s 推荐曲线，最后十几厘米也会被判成需要满制动，
                    // 造成停车前突然加档和冲动。这里：
                    //  1) 只在距停车点 2m 以外计入反应距离，低速末段不再叠加；
                    //  2) 可用距离只保留 stopmarginmeters（默认 2cm）的物理余量；
                    //  3) 使用连续的一阶平滑加速度限幅（accelslewrate）吸收兜底修正。
                    var reactionDistance = remaining > StopGuardReactionMinDistance
                        ? Math.Max(0, speed / 3.6 * Config.AtoStopLookaheadSeconds)
                        : 0;
                    var usableDistance = remaining - reactionDistance - Config.AtoStopMarginMeters;
                    var requiredBrake = usableDistance > 1e-4
                        ? speed * speed / (2 * usableDistance * 3.6)
                        : double.PositiveInfinity;
                    if (requiredBrake > Config.AtoStopGuardRatio * maxBrake)
                    {
                        // 安全兜底优先于舒适性：标记后 GetCmdNotch 会绕过惰行、加速度限斜率、
                        // 扩展制动逐级加档和档位最短保持，立即输出最大常用制动档。
                        stopGuardActive = true;
                        acceleration = -maxBrake;
                    }
                }
            }

            return Math.Max(-maxBrake, Math.Min(maxTraction, acceleration));
        }

        public static int GetCmdNotch(double speed, double recSpeed, double ebSpeed) {
            var rawAcceleration = ComputeTargetAcceleration(speed, recSpeed, ebSpeed);
            var guardActive = stopGuardActive;
            var now = Urbalis888Ats.time;
            var elapsedMs = lastOutputTime != 0
                ? TimeOfDay.ElapsedMs(lastOutputTime, now) : Config.AtoNotchUpdateIntervalMs;
            if (lastOutputTime != 0 && elapsedMs < Config.AtoNotchUpdateIntervalMs)
            {
                return outputNotch;
            }
            if (elapsedMs <= 0) elapsedMs = Config.AtoNotchUpdateIntervalMs;
            // 允许 notchupdateintervalms 配到 1000ms 甚至更高；只有明显超过一个重算周期
            // 的掉帧/脱开才视为重新接通并重置控制器状态。
            var resetGapMs = Math.Max(1000, Config.AtoNotchUpdateIntervalMs * 2);
            var firstAfterReset = lastOutputTime == 0 || elapsedMs > resetGapMs;
            if (firstAfterReset)
            {
                coastingActive = false;
                hasSmoothedAccel = true;
                smoothedAccel = rawAcceleration;
                lastBrakeNotchChangeTime = 0;
            }
            lastOutputTime = now;
            if (!configLogged)
            {
                configLogged = true;
                PluginLog.Write($"ATO调参: feedforward={Config.AtoFeedforwardSeconds:F2}s, "
                    + $"speedResponse={Config.AtoSpeedResponseSeconds:F2}s, "
                    + $"notchInterval={Config.AtoNotchUpdateIntervalMs}ms, "
                    + $"accelDeadband={Config.AtoAccelerationDeadband:F2}, "
                    + $"dirSwitch={Config.AtoDirectionSwitchThreshold:F2}, "
                    + $"targetRise={Config.AtoControlTargetRiseSeconds:F2}s, "
                    + $"targetFall={Config.AtoControlTargetFallSeconds:F2}s, "
                    + $"targetDropBand={Config.AtoControlTargetDropBand:F2}, "
                    + $"coast={Config.AtoCoasting} "
                    + $"(enter={Config.AtoCoastEnterBand:F2}, band={Config.AtoCoastBand:F2}, "
                    + $"maxRefRate={Config.AtoCoastMaxReferenceRate:F2}), "
                    + $"stopLookahead={Config.AtoStopLookaheadSeconds:F2}s, "
                    + $"stopMargin={Config.AtoStopMarginMeters:F2}m, "
                    + $"stopGuardRatio={Config.AtoStopGuardRatio:F2}, "
                    + $"accelSlew={Config.AtoAccelerationSlewRate:F2}, "
                    + $"brakeHyst={Config.AtoBrakeNotchHysteresis:F2}, "
                    + $"brakeHold={Config.AtoBrakeNotchMinHoldMs}ms, "
                    + $"brakeStep={Config.AtoBrakeNotchStepUp}/{Config.AtoBrakeNotchStepDown}");
            }

            // 加速度限斜率：制动/牵引指令按 accelslewrate [km/h/s²] 平滑爬升或回落，
            // 避免安全兜底或目标突降直接造成满制动和制动冲动。
            var acceleration = rawAcceleration;
            if (!guardActive && Config.AtoAccelerationSlewRate > 0 && hasSmoothedAccel)
            {
                var maxDelta = Config.AtoAccelerationSlewRate * elapsedMs / 1000.0;
                if (acceleration < smoothedAccel)
                    acceleration = Math.Max(acceleration, smoothedAccel - maxDelta);
                else if (acceleration > smoothedAccel)
                    acceleration = Math.Min(acceleration, smoothedAccel + maxDelta);
            }
            smoothedAccel = acceleration;
            hasSmoothedAccel = true;
            var previousOutputNotch = outputNotch;

            var maxBrake = Math.Max(0.1, -Config.MaxServiceDeceleration);
            var maxTraction = Math.Max(0.05, GetMaxAccelAt(Math.Abs(speed)));
            var brakeNotches = Math.Max(1, Urbalis888Ats.vehicleSpec.BrakeNotches);
            var manualPowerNotches = Math.Max(1, Urbalis888Ats.vehicleSpec.PowerNotches);
            var vehiclePowerSteps = Config.ExtendedPowerNotches > 0
                ? GetVehiclePowerStepCount() : 0;
            var tractionNotches = ResolveEffectiveTractionNotches(manualPowerNotches,
                Config.ExtendedPowerNotches, vehiclePowerSteps, out var extendedTractionActive);
            // 兼容/隔离布局（未配置手动档位映射）：手动曲线为 1..M，ATO 只使用 M+1..N 的独立曲线；
            // 重排布局（配置了 powernotchtranslation）：ATO 使用全部 1..N 曲线。
            var firstAtoPowerNotch = extendedTractionActive
                && (Config.PowerNotchTranslation == null || Config.PowerNotchTranslation.Length == 0)
                ? Math.Min(manualPowerNotches + 1, tractionNotches)
                : 1;
            if (Config.ExtendedPowerNotches > 0)
            {
                if (!powerNotchConfigLogged)
                {
                    powerNotchConfigLogged = true;
                    PluginLog.Write($"ATO牵引档位: 手动={manualPowerNotches}, "
                        + $"车辆牵引曲线={vehiclePowerSteps}, 配置扩展={Config.ExtendedPowerNotches}, "
                        + $"实际使用={tractionNotches}, 模式={(extendedTractionActive ? "扩展" : "常规")}, "
                        + $"ATO牵引档位范围={(extendedTractionActive ? firstAtoPowerNotch : 1)}..{tractionNotches}, "
                        + $"手动映射=[{string.Join(",", Config.PowerNotchTranslation)}]");
                }
            }

            // 节能惰行：到达目标速度附近后回 0 档，让列车靠自然阻力慢慢掉速；
            // 掉到目标速度以下 coastband 后才重新牵引，形成“牵引—惰行”循环，
            // 而不是持续给牵引维持目标速度。以下情况立即退出惰行：
            //  - 控制器需要制动（速度超过目标或前方需要减速）；
            //  - 推荐速度正在下降/进站停车曲线（下降速率超过 coastmaxreferencerate）；
            //    注意只限制下降：推荐速度上升或平稳时，只要速度已在目标附近就允许惰行，
            //    避免加速到目标后的正前馈把 ATO 继续维持在牵引档；
            //  - 速度低于目标超过 coastband。
            var targetForAto = lastRecTime > 0 ? controlTargetSpeed : Math.Max(0, recSpeed);
            if (ebSpeed >= 0)
            {
                targetForAto = Math.Min(targetForAto, Math.Max(0, ebSpeed - 1.0));
            }
            if (guardActive)
            {
                coastingActive = false;
            }
            else if (Config.AtoCoasting)
            {
                var brakingNeeded = acceleration < -Config.AtoAccelerationDeadband;
                var referenceNotFalling = recAccel >= -Config.AtoCoastMaxReferenceRate;
                // 推荐速度仍在上升、控制目标尚未追上原始目标时，不把正在加速的过程切回惰行；
                // 到速/目标稳定后即使 recAccel 仍为小幅正值，也允许及时回 0 档滑行。
                var targetSettled = lastRawRecSpeed - controlTargetSpeed <= CoastTargetSettledBand;
                if (coastingActive)
                {
                    if (brakingNeeded || !referenceNotFalling || targetForAto <= 1.0
                        || (targetForAto - speed) > Config.AtoCoastBand)
                    {
                        coastingActive = false;
                    }
                }
                else if (!brakingNeeded && referenceNotFalling && targetSettled
                    && targetForAto > 1.0
                    && speed >= targetForAto - Config.AtoCoastEnterBand
                    && speed <= targetForAto + Config.AtoAccelerationDeadband)
                {
                    coastingActive = true;
                }
            }
            else
            {
                coastingActive = false;
            }
            if (coastingActive != lastCoastState)
            {
                lastCoastState = coastingActive;
                PluginLog.Write($"ATO惰行: active={coastingActive}, speed={speed:F1}, "
                    + $"rec={recSpeed:F1}, target={targetForAto:F1}, "
                    + $"coastEnter={Config.AtoCoastEnterBand:F2}, coastBand={Config.AtoCoastBand:F2}");
            }

            // 牵引/制动方向切换滞回：从牵引切到制动需要更强的负加速度需求，
            // 从制动切回牵引也需要更强的正加速度需求，避免在目标附近 120ms 级来回切换。
            var brakeThreshold = -Config.AtoAccelerationDeadband;
            var tractionThreshold = Config.AtoAccelerationDeadband;
            if (lastDriveDirection > 0) brakeThreshold = -Config.AtoDirectionSwitchThreshold;
            else if (lastDriveDirection < 0) tractionThreshold = Config.AtoDirectionSwitchThreshold;

            var desiredNotch = 0;
            if (!coastingActive && acceleration < brakeThreshold)
            {
                var brakeFraction = Math.Min(1.0, -acceleration / maxBrake);
                var currentBrakeNotch = outputNotch < 0 ? -outputNotch : 0;
                if (!TryResolveBrakeNotch(brakeFraction, brakeNotches, currentBrakeNotch,
                    out var brakeNotch))
                {
                    brakeNotch = Math.Max(1,
                        (int)Math.Round(brakeFraction * brakeNotches));
                    brakeNotch = Math.Min(brakeNotches, brakeNotch);
                }
                desiredNotch = -brakeNotch;
                lastDriveDirection = -1;
            }
            else if (!coastingActive && acceleration > tractionThreshold)
            {
                var powerFraction = Math.Min(1.0, acceleration / maxTraction);
                if (!extendedTractionActive
                    || !TryResolveTractionNotch(powerFraction, Math.Abs(speed),
                        firstAtoPowerNotch, tractionNotches,
                        outputNotch > 0 ? outputNotch : 0,
                        out var powerNotch))
                {
                    if (extendedTractionActive && !powerFallbackLogged)
                    {
                        powerFallbackLogged = true;
                        PluginLog.Write("ATO牵引档位: 车辆牵引特性曲线取力失败，回退手动档位线性映射");
                    }
                    // 兼容布局的扩展曲线序号并不按牵引力单调，不能直接按扩展总数线性取整；
                    // 取力失败时退回原手动档位映射，避免输出错误的扩展档位。
                    powerNotch = (int)Math.Round(powerFraction * manualPowerNotches);
                    powerNotch = Math.Min(manualPowerNotches, Math.Max(0, powerNotch));
                }
                desiredNotch = powerNotch;
                lastDriveDirection = 1;
            }
            var requestedNotch = desiredNotch;

            // 档位变化限制：
            //  - 常规制动档位仍每次最多移动 1 档；
            //  - 扩展制动档位是位于非常制动之后的细压力档位，进入时先落到最轻的扩展档，
            //    再按 brakenotchstepup / brakenotchstepdown 逐级增减，避免一次跳到很高
            //    的制动档和制动冲动；
            //  - 扩展牵引档位数量远多于手动档位，仍直接采用按牵引曲线选出的目标档位。
            var firstExtendedBrake = brakeNotches + 2;
            var currentBrake = outputNotch < 0 ? -outputNotch : 0;
            var desiredBrake = desiredNotch < 0 ? -desiredNotch : 0;
            var currentExtendedBrake = currentBrake >= firstExtendedBrake;
            var desiredExtendedBrake = desiredBrake >= firstExtendedBrake;
            if (guardActive)
            {
                // 停车保护兜底：安全优先，直接采用最大常用制动/保持制动目标档，
                // 不经过惰行、限斜率、扩展档位逐级加档或最短保持。
                outputNotch = desiredNotch;
            }
            else if (currentBrake > 0 || desiredBrake > 0)
            {
                if (currentExtendedBrake || desiredExtendedBrake)
                {
                    if (currentBrake < firstExtendedBrake)
                    {
                        // 从惰行/牵引进入扩展制动：先给最轻扩展档。
                        outputNotch = -firstExtendedBrake;
                    }
                    else if (desiredExtendedBrake)
                    {
                        if (desiredBrake > currentBrake)
                        {
                            outputNotch = -Math.Min(desiredBrake,
                                currentBrake + Config.AtoBrakeNotchStepUp);
                        }
                        else if (desiredBrake < currentBrake)
                        {
                            outputNotch = -Math.Max(firstExtendedBrake,
                                currentBrake - Config.AtoBrakeNotchStepDown);
                        }
                        else
                        {
                            outputNotch = -currentBrake;
                        }
                    }
                    else
                    {
                        // 目标回到惰行/牵引或普通档位：先逐级减到最轻扩展档，再退回 0。
                        var next = currentBrake - Config.AtoBrakeNotchStepDown;
                        outputNotch = next >= firstExtendedBrake ? -next : 0;
                    }
                }
                else
                {
                    // 常规制动：每次最多移动 1 档。
                    if (desiredNotch < outputNotch)
                        desiredNotch = Math.Max(desiredNotch, outputNotch - 1);
                    else if (desiredNotch > outputNotch)
                        desiredNotch = Math.Min(desiredNotch, outputNotch + 1);
                    outputNotch = desiredNotch;
                }
            }
            else
            {
                // 牵引/惰行：扩展牵引档位直接跟随，常规牵引每次移动 1 档。
                var currentNeedsDirect = outputNotch > manualPowerNotches;
                var desiredNeedsDirect = desiredNotch > manualPowerNotches;
                if (currentNeedsDirect || desiredNeedsDirect)
                {
                    outputNotch = desiredNotch;
                }
                else
                {
                    if (desiredNotch < outputNotch)
                        desiredNotch = Math.Max(desiredNotch, outputNotch - 1);
                    else if (desiredNotch > outputNotch)
                        desiredNotch = Math.Min(desiredNotch, outputNotch + 1);
                    outputNotch = desiredNotch;
                }
            }

            // 制动档位最短保持：只抑制“减制动”方向，增制动随时允许，避免停车保护被延迟。
            if (!guardActive
                && outputNotch < 0 && previousOutputNotch < 0 && outputNotch != previousOutputNotch
                && -outputNotch < -previousOutputNotch
                && Config.AtoBrakeNotchMinHoldMs > 0
                && lastBrakeNotchChangeTime != 0
                && TimeOfDay.ElapsedMs(lastBrakeNotchChangeTime, now)
                    < Config.AtoBrakeNotchMinHoldMs)
            {
                outputNotch = previousOutputNotch;
            }

            if (outputNotch != previousOutputNotch)
            {
                if (outputNotch < 0 || previousOutputNotch < 0)
                    lastBrakeNotchChangeTime = now;
                PluginLog.Write($"ATO档位变化: speed={speed:F1}, rec={recSpeed:F1}, "
                    + $"target={controlTargetSpeed:F1}, "
                    + $"accel={acceleration:F2}, rawAccel={rawAcceleration:F2}, "
                    + $"desired={requestedNotch}, output={outputNotch}, "
                    + $"coast={coastingActive}");
            }
            return outputNotch;
        }

        /// <summary>
        /// 根据 BVE 车辆的 PressureRates（各制动档位的压力比例）选择实际制动档位。
        /// 常规档位为 1..BrakeNotches；配置了扩展档位数量时，只使用非常制动档
        /// （BrakeNotches + 1）之后紧邻的前 ExtendedBrakeNotches 个条目。
        /// 未配置或车辆未提供有效扩展档位时只使用常规档位。
        /// currentBrakeNotch 为当前输出的制动档位序号；若其压力率与目标压力率之差
        /// 不超过 brakenotchhysteresis（占最大常用制动压力），优先保持当前档位，避免边界抖动。
        /// </summary>
        private static bool TryResolveBrakeNotch(double brakeFraction, int brakeNotches,
            int currentBrakeNotch, out int brakeNotch)
        {
            brakeNotch = 0;
            brakeFraction = Math.Max(0, Math.Min(1, brakeFraction));
            if (brakeFraction <= 0 || brakeNotches < 1) return false;

            // 优先使用 BVE 车辆实际生效的 PressureRates，保证档位压力比例与车辆一致；
            // 仅在车辆参数不可读时，才使用配置中的 brakepressurerates 覆盖值。
            double[] rates = null;
            var ratesFromConfig = false;
            try
            {
                rates = Urbalis888Ats.Scenario?.Vehicle?.Instruments?
                    .BrakeSystem?.BrakeController?.PressureRates;
            }
            catch
            {
                // 非 EC/SMEE 制动方式或场景切换期间无法读取时尝试配置值。
            }
            if (rates == null || rates.Length <= brakeNotches + 1)
            {
                rates = Config.BrakePressureRates;
                ratesFromConfig = rates != null;
            }

            if (rates == null || rates.Length <= brakeNotches + 1)
            {
                if (!brakeNotchConfigLogged)
                {
                    brakeNotchConfigLogged = true;
                    PluginLog.Write($"ATO制动档位: 常规={brakeNotches}, "
                        + $"压力率不可用, 配置扩展={Config.ExtendedBrakeNotches}, 回退线性档位映射");
                }
                return false;
            }
            var serviceMaximum = rates[brakeNotches];
            if (double.IsNaN(serviceMaximum) || double.IsInfinity(serviceMaximum)
                || serviceMaximum <= 0) return false;

            var extendedCount = Math.Min(Config.ExtendedBrakeNotches,
                Math.Max(0, rates.Length - (brakeNotches + 2)));
            if (!brakeNotchConfigLogged)
            {
                brakeNotchConfigLogged = true;
                PluginLog.Write($"ATO制动档位: 常规={brakeNotches}, "
                    + $"压力率={rates.Length}项({(ratesFromConfig ? "配置回退" : "BVE车辆")}), "
                    + $"配置扩展={Config.ExtendedBrakeNotches}, 实际扩展={extendedCount}");
            }
            int firstIndex, lastIndex;
            if (extendedCount > 0)
            {
                // 扩展制动档位位于非常制动档之后；只取配置数量对应的一段。
                firstIndex = brakeNotches + 2;
                lastIndex = firstIndex + extendedCount - 1;
            }
            else
            {
                // 未启用扩展档位时只使用常规常用制动档位，
                // 忽略非常制动档以及之后可能存在的额外条目。
                firstIndex = 1;
                lastIndex = brakeNotches;
            }

            var targetPressure = brakeFraction * serviceMaximum;
            var bestIndex = -1;
            var bestDifference = double.MaxValue;
            for (var i = firstIndex; i <= lastIndex && i < rates.Length; i++)
            {
                var rate = rates[i];
                if (double.IsNaN(rate) || double.IsInfinity(rate)) continue;
                var difference = Math.Abs(rate - targetPressure);
                if (difference + 1e-9 < bestDifference)
                {
                    bestDifference = difference;
                    bestIndex = i;
                }
            }

            if (bestIndex < 0) return false;
            if (Config.AtoBrakeNotchHysteresis > 0
                && currentBrakeNotch >= firstIndex && currentBrakeNotch <= lastIndex
                && currentBrakeNotch < rates.Length)
            {
                var currentRate = rates[currentBrakeNotch];
                if (!double.IsNaN(currentRate) && !double.IsInfinity(currentRate)
                    && Math.Abs(currentRate - targetPressure)
                        <= Config.AtoBrakeNotchHysteresis * serviceMaximum)
                {
                    brakeNotch = currentBrakeNotch;
                    return true;
                }
            }
            brakeNotch = bestIndex;
            return true;
        }

        /// <summary>
        /// 把手动牵引档位映射为 ATS 输出档位，用于扩展牵引时保持原手动档位的牵引力。
        /// 仅在启用扩展牵引且配置了映射时生效；未覆盖的档位保持在最后一个映射值。
        /// </summary>
        public static int TranslateManualPowerNotch(int manualNotch)
        {
            // 负档位可能是抑速/保持速度档，必须原样透传，不能当成 0 吞掉。
            if (manualNotch <= 0 || Config.ExtendedPowerNotches <= 0) return manualNotch;
            var manualPowerNotches = 1;
            try
            {
                manualPowerNotches = Math.Max(1, Urbalis888Ats.vehicleSpec.PowerNotches);
            }
            catch
            {
                return manualNotch;
            }
            return TranslateManualPowerNotch(manualNotch, manualPowerNotches,
                GetVehiclePowerStepCount());
        }

        /// <summary>
        /// 在已知手动档位数与车辆功率曲线数时执行手动→扩展档位映射。
        /// 只有扩展已配置且车辆确实提供多余功率曲线时才映射，避免在未扩展车辆上输出越界档位。
        /// </summary>
        internal static int TranslateManualPowerNotch(int manualNotch, int manualPowerNotches,
            int vehiclePowerSteps)
        {
            if (manualNotch <= 0 || Config.ExtendedPowerNotches <= manualPowerNotches
                || vehiclePowerSteps <= manualPowerNotches)
                return manualNotch;
            var map = Config.PowerNotchTranslation;
            if (map == null || map.Length == 0) return manualNotch;
            var effectiveMax = Math.Max(manualPowerNotches,
                Math.Min(Config.ExtendedPowerNotches, vehiclePowerSteps));
            var index = Math.Min(manualNotch - 1, map.Length - 1);
            return Math.Max(1, Math.Min(map[index], effectiveMax));
        }

        /// <summary>
        /// 依据手动档位数、插件配置和车辆实际功率曲线数计算 ATO 可用牵引档位数。
        /// 只有车辆功率曲线数大于手动档位数且配置启用扩展时才返回扩展后的档位数；
        /// 否则返回手动档位数，保持原逻辑，避免向未扩展车辆输出不存在的档位。
        /// </summary>
        internal static int ResolveEffectiveTractionNotches(int manualPowerNotches,
            int configuredExtendedPowerNotches, int vehiclePowerSteps,
            out bool extendedTractionActive)
        {
            manualPowerNotches = Math.Max(1, manualPowerNotches);
            extendedTractionActive = false;
            if (configuredExtendedPowerNotches <= manualPowerNotches
                || vehiclePowerSteps <= manualPowerNotches)
                return manualPowerNotches;
            var effective = Math.Max(manualPowerNotches,
                Math.Min(configuredExtendedPowerNotches, vehiclePowerSteps));
            extendedTractionActive = effective > manualPowerNotches;
            return effective;
        }

        /// <summary>
        /// 读取车辆当前功率性能表的档位曲线数量；无法读取时返回 0。
        /// </summary>
        private static int GetVehiclePowerStepCount()
        {
            try
            {
                var power = Urbalis888Ats.Scenario?.Vehicle?.Instruments?.Electricity?
                    .Performance?.Power;
                return power?.StepCount ?? 0;
            }
            catch
            {
                return 0;
            }
        }

        /// <summary>
        /// 根据车辆功率性能表各档牵引力曲线，选择与目标牵引比例最接近的扩展档位。
        /// 仅评估 firstPowerNotch..tractionNotches 范围内的曲线，可用于把 ATO 曲线与手动曲线完全隔离。
        /// 返回的手柄序号从 1 开始，对应 BVE 的第 1..tractionNotches 条牵引曲线。
        /// 车辆性能表不可用或曲线异常时返回 false，由调用方回退到线性档位映射。
        /// </summary>
        private static bool TryResolveTractionNotch(double powerFraction, double speed,
            int firstPowerNotch, int tractionNotches, int currentPowerNotch,
            out int powerNotch)
        {
            powerNotch = 0;
            powerFraction = Math.Max(0, Math.Min(1, powerFraction));
            if (powerFraction <= 0 || tractionNotches < 1) return false;
            firstPowerNotch = Math.Max(1, firstPowerNotch);
            if (firstPowerNotch > tractionNotches) return false;

            try
            {
                var power = Urbalis888Ats.Scenario?.Vehicle?.Instruments?.Electricity?
                    .Performance?.Power;
                if (power == null || power.StepCount < tractionNotches) return false;

                var candidateCount = tractionNotches - firstPowerNotch + 1;
                var forces = new double[candidateCount];
                var maxForce = 0.0;
                for (var i = 0; i < candidateCount; i++)
                {
                    var stepIndex = firstPowerNotch - 1 + i;
                    var force = power.GetStep(stepIndex)?.Force?.GetY(speed) ?? 0;
                    if (double.IsNaN(force) || double.IsInfinity(force) || force < 0) force = 0;
                    forces[i] = force;
                    if (force > maxForce) maxForce = force;
                }
                if (maxForce <= 0) return false;

                var targetForce = powerFraction * maxForce;
                var bestIndex = -1;
                var bestDifference = double.MaxValue;
                for (var i = 0; i < candidateCount; i++)
                {
                    if (forces[i] <= 0) continue;
                    var difference = Math.Abs(forces[i] - targetForce);
                    if (difference + 1e-9 < bestDifference)
                    {
                        bestDifference = difference;
                        bestIndex = i;
                    }
                }
                if (bestIndex < 0) return false;

                // 非单调曲线布局下，目标力附近可能有多个近似档位；若当前档位的
                // 牵引力与目标相差不超过约 2% 最大牵引力，保持当前档位以减少抖动。
                if (currentPowerNotch >= firstPowerNotch && currentPowerNotch <= tractionNotches)
                {
                    var currentForce = forces[currentPowerNotch - firstPowerNotch];
                    if (currentForce > 0)
                    {
                        var currentDifference = Math.Abs(currentForce - targetForce);
                        if (currentDifference <= bestDifference + 0.02 * maxForce)
                        {
                            bestIndex = currentPowerNotch - firstPowerNotch;
                        }
                    }
                }
                powerNotch = firstPowerNotch + bestIndex;
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static double GetMaxAccelAt(double speed) {
            if (Config.Acceleration == null || Config.Acceleration.Count == 0) return 1.0;
            var pointer = 0;
            while (pointer < Config.Acceleration.Count && Config.Acceleration[pointer].Key < speed) pointer++;
            if (pointer == 0)
            {
                return Math.Max(0.05, Config.Acceleration[0].Value);
            }
            if (pointer >= Config.Acceleration.Count)
            {
                return Math.Max(0.05, Config.Acceleration.Last().Value);
            }
            var lower = Config.Acceleration[pointer - 1];
            var upper = Config.Acceleration[pointer];
            var span = upper.Key - lower.Key;
            if (span <= 0) return Math.Max(0.05, upper.Value);
            var interpolated = lower.Value + (upper.Value - lower.Value)
                * ((speed - lower.Key) / span);
            return Math.Max(0.05, interpolated);
        }

        public static bool IsAvailable() {
            return string.IsNullOrEmpty(GetUnavailableReason());
        }

        /// <summary>返回无法接通 AM 的具体原因，便于日志排查。</summary>
        public static string GetUnavailableReason() {
            if (UrbalisState.AtcState != AtcOperatingState.Normal)
                return "ATC 重启/旁路中";
            // 库内进路闭塞区默认不启用 ATO（人工 CM 驾驶）：车头位于该区域时按钮熄灭、
            // 无法接通；已接通时在 Tick 中自动退出 AM 转 CM，离开区域后恢复可用。
            if (Urbalis888Ats.mapPlugin != null && Urbalis888Ats.mapPlugin.InRouteBlockZone)
                return "进路闭塞区域内不可启用 ATO";
            var handles = Urbalis888Ats.AtsPlugin?.Handles;
            if (!UrbalisState.AtbActive)
            {
                if (!VehicleInterface.KeySwitchOn) return "钥匙开关未打开";
                if (handles == null) return "无车辆手柄";
                if (handles.PowerNotch != 0) return "牵引手柄未回零";
                if (handles.BrakeNotch != 0) return "制动手柄未回零";
                if ((int)handles.ReverserPosition != 1) return "方向手柄不在前进位";
            }
            else if (handles == null)
            {
                return "无车辆手柄";
            }
            if (Urbalis888Ats.doorOpen) return "车门未关闭";
            if (StationManager.NextStation.RequiresDoorOpen
                && StationManager.Stopped
                && !StationManager.DoorOpenedAtStation
                && Math.Abs(StationManager.NextStation.StopPosition - Urbalis888Ats.location)
                    <= Math.Max(1.0, Config.DoorEnableWindow))
                return "要求开门站尚未开门";
            if (UrbalisState.AtbActive && Urbalis888Ats.atbCompletedStandby)
                return "ATB 已到达虚拟站台";
            if (Urbalis888Ats.driveMode != DrivingMode.CM && Urbalis888Ats.driveMode != DrivingMode.AM)
                return "当前驾驶模式为 " + Urbalis888Ats.driveMode + "，不是 CM/AM";
            if (StationManager.NextStation.NextstationNumber <= 0)
                return "没有下一站";
            if (Urbalis888Ats.signalMode <= OperationLevel.IXL)
                return "当前控制级别为 " + Urbalis888Ats.signalMode + "，没有移动授权";
            if (Urbalis888Ats.ebState != EbState.None) return "紧急制动未缓解";
            // 车站范围内不能接通 ATO；停准或开门后允许
            if (!(StationManager.NextStation.StopPosition - Urbalis888Ats.location > Config.StationStartDistance
                  || StationManager.Arrived || StationManager.Stopped))
                return "站内停车条件未满足（需要停准/发车）";
            if (Urbalis888Ats.movementEndpoint.Location - Urbalis888Ats.location <= 50)
                return "距移动授权终点不足 50m";
            if (!Urbalis888Ats.localised) return "尚未定位";
            return "";
        }
    }
}
