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
            public int Stationtype = 0;//下一站类别 0:正线车站 1:进库转换轨 2:出库转换轨 3:折返线/存车线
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
            public bool OpenLeftDoors { get { return DoorOpenType == 1 || DoorOpenType == 3; } }
            public bool OpenRightDoors { get { return DoorOpenType == 2 || DoorOpenType == 3; } }
        }

        public static Station NextStation = new Station();

        public static bool Stopped;

        public static bool Arrived;

        /// <summary>停站完成、车门关闭后车辆已开始移动；直到更换车站或再次开门。</summary>
        public static bool Departed;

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
            Departed = false;
            LastStopPosition = Config.LessInf;
            LastStopPlatformLength = 0;
            LastPassStopPosition = Config.LessInf;
            LastPassPlatformLength = 0;
        }

        /// <summary>从轨旁设定列表同步下一站数据。</summary>
        public static void SetWaysideStation(int stopPosition, bool pass, int doorSide,
            int routeOpenTime, int departureTime, int closeRequestTime, int nextStationId, int stationType,
            double platformLength, bool autoTurnback, bool hasPlatformDoors, bool virtualStation = false)
        {
            if (NextStation.StopPosition > -Config.LessInf && NextStation.StopPosition < Config.LessInf
                && Math.Abs(NextStation.StopPosition - stopPosition) > 1)
            {
                RememberCurrentStation();
                NextStation = new Station();
                Stopped = false;
                Arrived = false;
                Departed = false;
            }

            NextStation.StopPosition = stopPosition;
            NextStation.Pass = pass;
            NextStation.DoorOpenType = doorSide;
            NextStation.RouteOpenTime = routeOpenTime;
            NextStation.DepartureTime = departureTime;
            NextStation.CloseRequestTime = closeRequestTime;
            NextStation.NextstationNumber = nextStationId;
            NextStation.Stationtype = stationType;
            NextStation.PlatformLength = platformLength;
            NextStation.AutoTurnback = autoTurnback;
            NextStation.HasPlatformDoors = hasPlatformDoors;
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
                && Math.Abs(NextStation.StopPosition - head) < Config.PassDisplayDistance)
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
                   || NextStation.ATBtype > 0
                   || NextStation.Stationtype == 3);
        }

        public static void Update(VehicleState state, bool doorState) {
            if(NextStation.Stationtype == 0)
            {
                if (!NextStation.Pass)
                {
                    if (state.Speed == 0 && state.Location > NextStation.StopPosition - Config.StationStartDistance)
                    {
                        if (!Stopped) Urbalis888Ats.Log("已在站内停稳");
                        Stopped = true;
                    }
                    if (doorState)
                    {
                        if (!Arrived) Urbalis888Ats.Log("已开门");
                        Arrived = true;
                        Departed = false;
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
                        Departed = false;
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
                    Departed = false;
                        Urbalis888Ats.Log("已出站");
                    }
                }
            }
            else if(NextStation.Stationtype == 1)
            {
                //进库转换轨
                if (state.Location > NextStation.StopPosition + Config.StationEndDistance)
                {
                    Urbalis888Ats.localised = false;
                }
            }
            else if (NextStation.Stationtype == 2)
            {
                //出库转换轨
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
                else if (Stopped)
                {
                    return SpeedLimit.inf;
                }
                else
                {
                    return new SpeedLimit(0, NextStation.StopPosition);
                }
            }
        }

        public static SpeedLimit CBTCEndpoint() {
            if (NextStation.Stationtype == 0)
            {
                if (TimeOfDay.IsAtOrAfter(Urbalis888Ats.time, NextStation.RouteOpenTime))
                {
                    return SpeedLimit.inf;
                }
                else
                {
                    return new SpeedLimit(0, NextStation.StopPosition + GetStationMotionEndpoint());
                }
            }
            else
            {
                if (NextStation.Stationtype == 2) return new SpeedLimit(0, NextStation.StopPosition + GetStationMotionEndpoint());
                else return SpeedLimit.inf;
            }
        }

        private static double GetStationMotionEndpoint()
        {
            return Urbalis888Ats.mapPlugin?.WaysideStationMotionEndpoint ?? 5;
        }
    }
}
