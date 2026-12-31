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

        // 控制器时间常数和档位变化限制。
        private const double TargetAccelFilterSeconds = 0.35;
        private const double SpeedResponseSeconds = 1.6;
        private const double NotchUpdateIntervalMs = 120;
        private const double AccelerationDeadband = 0.08;
        private const double StopLookaheadSeconds = 0.10;
        private const double StopMarginMeters = 0.05;

        public static void ResetCache() {
            lastRecSpeed = recAccel = 0;
            lastRecTime = outputNotch = lastOutputTime = 0;
        }

        /// <summary>
        /// 估计推荐速度曲线的变化率，作为速度控制器的前馈项。
        /// </summary>
        public static void UpdateAccel(double speed, double recSpeed) {
            var now = Urbalis888Ats.time;
            if (now <= 0)
            {
                lastRecSpeed = recSpeed;
                return;
            }

            if (lastRecTime <= 0)
            {
                lastRecSpeed = recSpeed;
                lastRecTime = now;
                return;
            }

            var elapsedMs = TimeOfDay.ElapsedMs(lastRecTime, now);
            if (elapsedMs <= 0)
            {
                lastRecSpeed = recSpeed;
                return;
            }

            if (elapsedMs > 1000)
            {
                recAccel = 0;
                lastRecSpeed = recSpeed;
                lastRecTime = now;
                return;
            }

            var rawAccel = (recSpeed - lastRecSpeed) * 1000.0 / elapsedMs;
            rawAccel = Math.Max(-20, Math.Min(20, rawAccel));
            var alpha = 1.0 - Math.Exp(-elapsedMs / (TargetAccelFilterSeconds * 1000.0));
            recAccel += (rawAccel - recAccel) * alpha;
            lastRecSpeed = recSpeed;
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
            var targetSpeed = Math.Max(0, recSpeed);
            if (ebSpeed >= 0)
            {
                // 留出少量 ATP 干预余量，避免控制器把速度推到 EB 限速附近。
                targetSpeed = Math.Min(targetSpeed, Math.Max(0, ebSpeed - 1.0));
            }

            var maxTraction = Math.Max(0.05, GetMaxAccelAt(Math.Abs(speed)));
            var maxBrake = Math.Max(0.1, -Config.MaxServiceDeceleration);

            // 推荐速度变化率前馈 + 速度误差反馈。
            var acceleration = recAccel + (targetSpeed - speed) / SpeedResponseSeconds;

            // 车站停车距离保护：
            // 使用剩余距离和少量响应提前量计算所需的平均制动减速度，
            // 只在推荐速度曲线未及时给出足够制动时施加额外制动。
            var station = StationManager.NextStation;
            if (station != null && !station.Pass && !StationManager.Arrived
                && !StationManager.Departed
                && station.StopPosition > -Config.LessInf + 1
                && station.StopPosition < Config.LessInf - 1)
            {
                var remaining = station.StopPosition - Urbalis888Ats.location;
                if (remaining > 0)
                {
                    var reactionDistance = Math.Max(0, speed / 3.6 * StopLookaheadSeconds);
                    var usableDistance = remaining - reactionDistance - StopMarginMeters;
                    if (usableDistance > 0.05)
                    {
                        var requiredBrake = speed * speed / (2 * usableDistance * 3.6);
                        if (requiredBrake > 0)
                        {
                            acceleration = Math.Min(acceleration, -Math.Min(maxBrake, requiredBrake));
                        }
                    }
                    else if (speed > 0.05)
                    {
                        acceleration = Math.Min(acceleration, -maxBrake);
                    }
                }
                else if (speed > 0.05)
                {
                    acceleration = Math.Min(acceleration, -maxBrake);
                }
            }

            return Math.Max(-maxBrake, Math.Min(maxTraction, acceleration));
        }

        public static int GetCmdNotch(double speed, double recSpeed, double ebSpeed) {
            var acceleration = ComputeTargetAcceleration(speed, recSpeed, ebSpeed);
            var now = Urbalis888Ats.time;
            if (lastOutputTime != 0
                && TimeOfDay.ElapsedMs(lastOutputTime, now) < NotchUpdateIntervalMs)
            {
                return outputNotch;
            }
            lastOutputTime = now;

            var maxBrake = Math.Max(0.1, -Config.MaxServiceDeceleration);
            var maxTraction = Math.Max(0.05, GetMaxAccelAt(Math.Abs(speed)));
            var brakeNotches = Math.Max(1, Urbalis888Ats.vehicleSpec.BrakeNotches);
            var powerNotches = Math.Max(1, Urbalis888Ats.vehicleSpec.PowerNotches);

            var desiredNotch = 0;
            if (acceleration < -AccelerationDeadband)
            {
                var brakeFraction = Math.Min(1.0, -acceleration / maxBrake);
                desiredNotch = -(int)Math.Round(brakeFraction * brakeNotches);
                desiredNotch = Math.Max(-brakeNotches, desiredNotch);
            }
            else if (acceleration > AccelerationDeadband)
            {
                var powerFraction = Math.Min(1.0, acceleration / maxTraction);
                desiredNotch = (int)Math.Round(powerFraction * powerNotches);
                desiredNotch = Math.Min(powerNotches, Math.Max(0, desiredNotch));
            }

            // 每次只移动一个档位，避免在推荐速度附近反复横跳。
            if (desiredNotch < outputNotch) desiredNotch = Math.Max(desiredNotch, outputNotch - 1);
            else if (desiredNotch > outputNotch) desiredNotch = Math.Min(desiredNotch, outputNotch + 1);

            outputNotch = desiredNotch;
            return outputNotch;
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
