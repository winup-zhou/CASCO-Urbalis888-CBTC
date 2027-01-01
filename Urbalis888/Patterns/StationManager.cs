using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

using BveEx.Extensions.Native;

namespace Urbalis888 {
    public static class StationManager {

        public class Station {
            public int StopPosition = (int)Config.LessInf;
            public int RouteOpenTime = 0;
            public int DepartureTime = 0;
            public int CloseRequestTime = 0;
            public int DoorOpenType = 0;
            public bool Pass = false;
            public int NextstationNumber = 0;
            public int ATBtype = 0;//下一站ATB类别 0:不可用 1:不可按压但可用 2:可按压且可用
            /// <summary>站台区域长度 [m]；由轨旁设定列表下发，0 时按列车长度兜底。</summary>
            public double PlatformLength = 0;
            /// <summary>该站是否支持自动折返（ATB）；由轨旁设定列表下发。</summary>
            public bool AutoTurnback = false;
            /// <summary>该站是否设置站台门；由轨旁设定列表下发。</summary>
            public bool HasPlatformDoors = false;
            /// <summary>虚拟车站：仅 ATB 停车点，无车门使能、无 PSD 状态。</summary>
            public bool Virtual = false;
            /// <summary>跳停图标显示范围 [m]；0 时使用 300m 兜底。</summary>
            public double PassDisplayDistance = 0;
            public bool OpenLeftDoors { get { return DoorOpenType == 1 || DoorOpenType == 3; } }
            public bool OpenRightDoors { get { return DoorOpenType == 2 || DoorOpenType == 3; } }
            /// <summary>该站是否要求列车开门（非跳停、非虚拟站，且配置了开门方向）。</summary>
            public bool RequiresDoorOpen { get { return !Pass && !Virtual && (OpenLeftDoors || OpenRightDoors); } }
        }

        public static Station NextStation = new Station();

        public static bool Stopped;

        public static bool Arrived;

        /// <summary>虚拟站台已在停车点停稳（虚拟站没有车门/Arrived，用作到站等效，供 DMI 更新下一站/发车时间与 DEP 显示）。</summary>
        public static bool VirtualStoppedAtStation;

        /// <summary>停站完成、车门关闭后车辆已开始移动；直到更换车站或再次开门。</summary>
        public static bool Departed;

        /// <summary>
        /// 本次停站是否已在要求开门的车站开过至少一次门（须停准在车门允许范围内）。
        /// M6“允许发车”只在此标记为 true 后显示；跳停站、虚拟站、无开门方向的车站不会置位。
        /// </summary>
        public static bool DoorOpenedAtStation;

        private const double DepartureMoveThreshold = 0.01;

        /// <summary>上一站停车点，用于出站后列车尾部尚未离开站台时继续显示停车图标。</summary>
        public static double LastStopPosition = Config.LessInf;
        public static double LastStopPlatformLength = 0;
        /// <summary>最近一次已通过的跳停车站停车点，用于车尾未出清站台前继续显示跳停图标。</summary>
        public static double LastPassStopPosition = Config.LessInf;
        public static double LastPassPlatformLength = 0;

        public static void ResetScenarioState()
        {
            NextStation = new Station();
            Stopped = false;
            Arrived = false;
            VirtualStoppedAtStation = false;
            Departed = false;
            DoorOpenedAtStation = false;
            LastStopPosition = Config.LessInf;
            LastStopPlatformLength = 0;
            LastPassStopPosition = Config.LessInf;
            LastPassPlatformLength = 0;
        }

        /// <summary>从轨旁设定列表同步下一站数据。</summary>
        public static void SetWaysideStation(int stopPosition, bool pass, int doorSide,
            int routeOpenTime, int departureTime, int closeRequestTime, int nextStationId,
            double platformLength, bool autoTurnback, bool hasPlatformDoors,
            double passDisplayDistance, bool virtualStation = false)
        {
            if (NextStation.StopPosition > -Config.LessInf && NextStation.StopPosition < Config.LessInf
                && Math.Abs(NextStation.StopPosition - stopPosition) > 1)
            {
                RememberCurrentStation();
                NextStation = new Station();
                Stopped = false;
                Arrived = false;
                VirtualStoppedAtStation = false;
                Departed = false;
                DoorOpenedAtStation = false;
            }

            NextStation.StopPosition = stopPosition;
            NextStation.Pass = pass;
            NextStation.DoorOpenType = doorSide;
            NextStation.RouteOpenTime = routeOpenTime;
            NextStation.DepartureTime = departureTime;
            NextStation.CloseRequestTime = closeRequestTime;
            NextStation.NextstationNumber = nextStationId;
            NextStation.PlatformLength = platformLength;
            NextStation.AutoTurnback = autoTurnback;
            NextStation.HasPlatformDoors = hasPlatformDoors;
            NextStation.PassDisplayDistance = passDisplayDistance;
            NextStation.Virtual = virtualStation;
        }

        private static void RememberCurrentStation()
        {
            if (NextStation.StopPosition > -Config.LessInf && NextStation.StopPosition < Config.LessInf)
            {
                if (NextStation.Pass)
                {
                    LastPassStopPosition = NextStation.StopPosition;
                    LastPassPlatformLength = NextStation.PlatformLength;
                }
                else
                {
                    LastStopPosition = NextStation.StopPosition;
                    LastStopPlatformLength = NextStation.PlatformLength;
                }
            }
        }

        /// <summary>跳停图标在车尾出清跳停车站站台前保持显示。</summary>
        public static bool ShouldShowPassIndicator(double head, double trainLength)
        {
            if (NextStation.Pass
                && Math.Abs(NextStation.StopPosition - head)
                    < (NextStation.PassDisplayDistance > 0 ? NextStation.PassDisplayDistance : 300))
            {
                return true;
            }
            if (LastPassStopPosition <= -Config.LessInf || LastPassStopPosition >= Config.LessInf)
            {
                return false;
            }
            var length = LastPassPlatformLength > 0 ? LastPassPlatformLength : trainLength;
            if (length <= 0) length = 160;
            var tail = head - trainLength;
            return head >= LastPassStopPosition - length && tail <= LastPassStopPosition;
        }

        /// <summary>下一站是否具备自动折返条件（轨旁设定列表或既有 ATB/站型信息）。</summary>
        public static bool NextStationSupportsAutoTurnback()
        {
            return !NextStation.Virtual
                   && (NextStation.AutoTurnback
                   || NextStation.ATBtype > 0);
        }

        public static void Update(VehicleState state, bool doorState) {
            if (!NextStation.Pass)
            {
                if (Math.Abs(state.Speed) <= 0.1 && state.Location > NextStation.StopPosition - Config.StationStartDistance)
                {
                    if (!Stopped) Urbalis888Ats.Log("已在站内停稳");
                    Stopped = true;
                }
                if (NextStation.Virtual && Stopped
                    && Math.Abs(state.Speed) <= 0.1
                    && Math.Abs(NextStation.StopPosition - state.Location) < Config.DoorEnableWindow)
                {
                    // 虚拟站没有开门/Arrived 事件：在停车点真正停稳后才视为“到站”，
                    // 供 DMI 在停稳时更新下一站/发车时间并显示 DEP 倒计时（起步前不会提前显示）。
                    if (!VirtualStoppedAtStation) Urbalis888Ats.Log("虚拟站台已停稳");
                    VirtualStoppedAtStation = true;
                }
                if (doorState)
                {
                    if (!Arrived) Urbalis888Ats.Log("已开门");
                    Arrived = true;
                    Departed = false;
                    if (NextStation.RequiresDoorOpen
                        && Math.Abs(state.Location - NextStation.StopPosition)
                            <= Math.Max(1.0, Config.DoorEnableWindow))
                    {
                        DoorOpenedAtStation = true;
                    }
                }
                if (Arrived && !doorState && !Departed
                    && Math.Abs(state.Speed) > DepartureMoveThreshold)
                {
                    Departed = true;
                    Urbalis888Ats.Log("已开始发车");
                }
                if (state.Location > NextStation.StopPosition + Config.StationEndDistance)
                {
                    RememberCurrentStation();
                    NextStation = new Station();
                    Stopped = false;
                    Arrived = false;
                    VirtualStoppedAtStation = false;
                    Departed = false;
                    DoorOpenedAtStation = false;
                    Urbalis888Ats.Log("已出站");
                }
            }
            else
            {
                if (state.Location > NextStation.StopPosition + Config.StationEndDistance)
                {
                    RememberCurrentStation();
                    NextStation = new Station();
                    Stopped = false;
                    Arrived = false;
                    VirtualStoppedAtStation = false;
                    Departed = false;
                    DoorOpenedAtStation = false;
                    Urbalis888Ats.Log("已出站");
                }
            }
        }

        public static SpeedLimit RecommendCurve()
        {
            if (NextStation.Pass) {
                return SpeedLimit.inf;
            }
            else
            {
                if (NextStation.StopPosition >= (int)Config.LessInf)
                {
                    return SpeedLimit.inf;
                }
                else if (Arrived)
                {
                    return SpeedLimit.inf;
                }
                else if (Stopped
                         && NextStation.StopPosition - Urbalis888Ats.location
                            <= Math.Max(1.0, Config.DoorEnableWindow))
                {
                    // 已在停车点停准或停过站：不再给出停车曲线，允许发车。
                    // 若只是停在停车点前（Stopped 的窗口为站内 100m），仍保留停车曲线，
                    // 避免 ATO 把前方站台当成普通区间直接冲过。
                    return SpeedLimit.inf;
                }
                else
                {
                    return new SpeedLimit(0, NextStation.StopPosition);
                }
            }
        }

        public static SpeedLimit CBTCEndpoint() {
            if (TimeOfDay.IsAtOrAfter(Urbalis888Ats.time, NextStation.RouteOpenTime))
            {
                return SpeedLimit.inf;
            }
            else
            {
                return new SpeedLimit(0, NextStation.StopPosition + GetStationMotionEndpoint());
            }
        }

        private static double GetStationMotionEndpoint()
        {
            return Urbalis888Ats.mapPlugin?.WaysideStationMotionEndpoint ?? 5;
        }
    }
}
