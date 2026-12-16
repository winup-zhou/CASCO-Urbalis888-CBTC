using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Urbalis888 {

    static class ATO {

        public static double lastRecSpeed, recAccel;

        public static int outputNotch, lastOutputTime;
        public static int lastRecTime;

        public static void ResetCache() {
            lastRecSpeed = recAccel = 0;
            lastRecTime = outputNotch = lastOutputTime = 0;
        }

        public static void UpdateAccel(double speed, double recSpeed) {
            var elapsedMs = TimeOfDay.ElapsedMs(lastRecTime, Urbalis888Ats.time);
            if (elapsedMs > 100) {
                recAccel = (recSpeed - lastRecSpeed) / (elapsedMs / 1000d);
                lastRecSpeed = recSpeed;
                lastRecTime = Urbalis888Ats.time;
            }
        }

        public static double GetCmdDecel(double speed, double recSpeed, double ebSpeed) {
            var recAcc = recAccel;
            if (recAcc > 0) recAcc = 0;

            // 从 bve-autopilot 借来的算法
            var staDist = StationManager.NextStation.StopPosition - Urbalis888Ats.location;
            var decelA = speed * speed / 2 / staDist;
            var decelB = -recAcc * (speed / recSpeed) - (recSpeed - speed) / 2;

            // 防止紧停, 尤其是大下坡上, 似乎难以完全避免
            if (speed > ebSpeed - 3) {
                decelA += 2;
                decelB += 2;
            }
            if (!StationManager.NextStation.Pass)
            {
                if (staDist < 0.9 && !StationManager.Arrived)
                {
                    return 2; // 这大概停得住吧?
                }
                else if (staDist < -0.3 && !StationManager.Arrived)
                {
                    return 5; // 好像要冲标了，赶紧停车
                }/* else if (staDist < 500 && !StationManager.Arrived) {
                return Math.Max(decelB,decelA);
            } */else if (staDist > 20 && recSpeed < 3)
                {
                    return 2; // 到移动授权终点了?
                }
                else
                {
                    return decelB;
                }
            }
            else
            {
                return decelB;
            }
        }

        public static int GetCmdNotch(double speed, double recSpeed, double ebSpeed) {
            var decel = GetCmdDecel(speed, recSpeed, ebSpeed);
            if (decel > 0) {
                // 限制更改制动指令的时间，以免过于频繁地反复横跳
                if (TimeOfDay.ElapsedMs(lastOutputTime, Urbalis888Ats.time) > 250) {
                    outputNotch = -(int)Math.Round(Math.Min(decel / -Config.MaxServiceDeceleration, 1)
                        * Urbalis888Ats.vehicleSpec.BrakeNotches);
                    if (outputNotch > 0) outputNotch = 0;
                    lastOutputTime = Urbalis888Ats.time;
                }
            } else {
                const double targetTime = 4;
                var targetAccel = (recSpeed - speed) / targetTime + recAccel;
                if (TimeOfDay.ElapsedMs(lastOutputTime, Urbalis888Ats.time) > 250) {
                    outputNotch = (int)Math.Round(Math.Max(0, Math.Min(1, targetAccel / GetMaxAccelAt(speed)))
                        * Urbalis888Ats.vehicleSpec.PowerNotches);
                    lastOutputTime = Urbalis888Ats.time;
                }
            }
            return outputNotch;
        }

        public static double GetMaxAccelAt(double speed) {
            int pointer = 0;
            while (pointer < Config.Acceleration.Count && Config.Acceleration[pointer].Key < speed) pointer++;
            if (pointer == 0) {
                return Config.Acceleration[0].Value;
            } if (pointer >= Config.Acceleration.Count) {
                return Config.Acceleration.Last().Value;
            } else {
                return Config.Acceleration[pointer].Value
                    - (Config.Acceleration[pointer - 1].Value - Config.Acceleration[pointer].Value)
                    * ((speed - Config.Acceleration[pointer - 1].Key)
                        / (Config.Acceleration[pointer].Key - Config.Acceleration[pointer - 1].Key));
            }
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
