using System;

using BveTypes.ClassWrappers;

using BveEx.Extensions;
using BveEx.Extensions.ConductorPatch;

#pragma warning disable CS0067 // 示例插件不触发这些 ConductorBase 通知
namespace Urbalis888.VehicleExample
{
    /// <summary>
    /// 接管车门操作的最小车掌实现，参照 CityOneman：
    /// 以门开关状态为边沿，只在最近车站的门侧匹配时更新车站索引；
    /// 关门后 BVE 车掌会推进车站索引，重开门时若仍在原站则把索引退回，避免重复跳站。
    /// </summary>
    internal sealed class ExampleConductor : ConductorBase
    {
        private sealed class DoorSwitchState
        {
            public bool IsSwitchOn;
            public bool IsOpened;
        }

        private static readonly DoorSide[] DoorSides = (DoorSide[])Enum.GetValues(typeof(DoorSide));
        private readonly DoorSwitchState[] doorSwitches =
        {
            new DoorSwitchState(),
            new DoorSwitchState(),
        };

        private bool hasStopPositionChecked;
        private bool IsMoving => 5 / 3.6 <= Math.Abs(Original.Location.Speed);

        protected override event EventHandler FixStopPositionRequested;
        protected override event EventHandler StopPositionChecked;
        protected override event EventHandler DoorOpening;
        protected override event EventHandler DepartureSoundPlaying;
        protected override event EventHandler DoorClosing;
        protected override event EventHandler DoorClosed;

        public ExampleConductor(Conductor original) : base(original)
        {
        }

        protected override MethodOverrideMode OnJumped(int stationIndex, bool isDoorClosed)
        {
            hasStopPositionChecked = false;
            foreach (var doorSwitch in doorSwitches)
            {
                doorSwitch.IsSwitchOn = false;
                doorSwitch.IsOpened = false;
            }

            Original.Stations.GoToByIndex(stationIndex - 1);
            Original.Doors.SetState(DoorState.Close, DoorState.Close);

            Station currentStation = Original.Stations.Count <= stationIndex
                ? null
                : Original.Stations[stationIndex] as Station;
            int doorSide = currentStation is null || currentStation.Pass || isDoorClosed
                ? 0
                : currentStation.DoorSideNumber;
            if (doorSide == 0) Original.Stations.GoToByIndex(stationIndex);

            return MethodOverrideMode.SkipOriginal;
        }

        protected override MethodOverrideMode OnDoorStateChanged()
        {
            if (Original.Doors.AreAllClosed && hasStopPositionChecked)
            {
                hasStopPositionChecked = false;
                Original.Stations.GoToByIndex(Original.Stations.CurrentIndex + 1);
                DoorClosed?.Invoke(this, EventArgs.Empty);
            }

            return MethodOverrideMode.SkipOriginal;
        }

        protected override MethodOverrideMode OnTick()
        {
            var (nextStationIndex, nextStation) = GetStation(1);
            if (nextStation != null && (nextStation.Pass || nextStation.DoorSideNumber == 0))
            {
                var location = Original.Location.Location;
                if ((Math.Abs(Original.Location.Speed) < 0.01f && location >= nextStation.MinStopPosition)
                    || location >= nextStation.MaxStopPosition)
                {
                    Original.Stations.GoToByIndex(Original.Stations.CurrentIndex + 1);
                }
            }

            // 仅在最近车站匹配门侧时操作 BVE 车站索引，避免把下一站当成当前站开门。
            (nextStationIndex, nextStation) = GetStation(1);
            foreach (DoorSide side in DoorSides)
            {
                DoorSwitchState doorSwitch = doorSwitches[(int)side];
                var sideDoors = Original.Doors.GetSide(side);
                int sideNumber = ToDoorSideNumber(side);

                if (doorSwitch.IsSwitchOn && !IsMoving)
                {
                    if (!doorSwitch.IsOpened)
                    {
                        if (nextStation != null
                            && IsNearestStation(nextStationIndex)
                            && nextStation.DoorSideNumber == sideNumber)
                        {
                            OpenAt(nextStation, side, !hasStopPositionChecked);
                        }
                        else
                        {
                            var (currentIndex, currentStation) = GetStation(0);
                            if (currentStation != null
                                && IsNearestStation(currentIndex)
                                && currentStation.DoorSideNumber == sideNumber)
                            {
                                Original.Stations.GoToByIndex(currentIndex - 1);
                                OpenAt(currentStation, side, false);
                            }
                            else
                            {
                                sideDoors.OpenDoors();
                                DoorOpening?.Invoke(this, EventArgs.Empty);
                            }
                        }

                        doorSwitch.IsOpened = true;
                    }
                }
                else
                {
                    if (doorSwitch.IsOpened)
                    {
                        if (nextStation != null
                            && IsNearestStation(nextStationIndex)
                            && nextStation.DoorSideNumber == sideNumber)
                        {
                            sideDoors.CloseDoors(nextStation.StuckInDoorMilliseconds);
                            DoorClosing?.Invoke(this, EventArgs.Empty);
                        }
                        else
                        {
                            sideDoors.CloseDoors(nextStation?.StuckInDoorMilliseconds ?? 0);
                        }

                        doorSwitch.IsOpened = false;
                    }
                }
            }

            return MethodOverrideMode.SkipOriginal;
        }

        public void OpenDoors(DoorSide side)
        {
            doorSwitches[(int)side].IsSwitchOn = true;
        }

        public void CloseDoors(DoorSide side)
        {
            doorSwitches[(int)side].IsSwitchOn = false;
        }

        private void OpenAt(Station station, DoorSide side, bool isFirstTime)
        {
            hasStopPositionChecked = true;
            if (isFirstTime)
            {
                StopPositionChecked?.Invoke(this, EventArgs.Empty);
            }

            Original.Doors.GetSide(side).OpenDoors();
            DoorOpening?.Invoke(this, EventArgs.Empty);
        }

        private (int Index, Station Station) GetStation(int indexDelta)
        {
            int index = Original.Stations.CurrentIndex + indexDelta;
            if (index < 0 || Original.Stations.Count <= index) return (-1, null);
            return (index, Original.Stations[index] as Station);
        }

        private bool IsNearestStation(int index)
        {
            if (index < 0 || Original.Stations.Count <= index) return false;
            var station = Original.Stations[index] as Station;
            if (station == null) return false;

            var previousStation = index == 0 ? null : Original.Stations[index - 1] as Station;
            var nextStation = Original.Stations.Count <= index + 1
                ? null
                : Original.Stations[index + 1] as Station;

            double min = previousStation == null
                ? double.MinValue
                : station.MinStopPosition - (station.MinStopPosition - previousStation.MaxStopPosition) / 2;
            double max = nextStation == null
                ? double.MaxValue
                : station.MaxStopPosition + (nextStation.MinStopPosition - station.MaxStopPosition) / 2;
            double location = Original.Location.Location;
            return min <= location && location <= max;
        }

        private static int ToDoorSideNumber(DoorSide side) => (int)side * 2 - 1;
    }
}
#pragma warning restore CS0067
