using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Web.Script.Serialization;

namespace Urbalis888.Map
{
    /// <summary>轨旁设定列表中的车站条目。</summary>
    public sealed class WaysideStation
    {
        public int Id;
        public string Name = "";
        public double Location;
        public double StopPosition;
        public bool Pass;
        /// <summary>下一站 ID（DMI“下一站”使用；不是站名）。</summary>
        public int NextStationId;
        public int DoorSide;
        public int RouteOpenTime;
        public int DepartureTime;
        /// <summary>请求关门时间 [ms]（绝对时间；0 表示未配置，退回车辆侧逻辑）。</summary>
        public int CloseRequestTime;
        public int StationType;
        public double PlatformLength;
        public bool AutoTurnback;
        public bool HasPlatformDoors;
        /// <summary>车门打开后，延迟多少秒打开站台门。</summary>
        public double PsdOpenDelay;
        /// <summary>车门关闭后，延迟多少秒关闭站台门。</summary>
        public double PsdCloseDelay;
        /// <summary>PSD 动作延迟的随机波动范围（±秒）。</summary>
        public double PsdRandomRange;
    }

    /// <summary>轨旁设定列表中的限速点；永久限速始终有效，临时限速按时间窗生效。</summary>
    public sealed class WaysideSpeedLimit
    {
        public double Location;
        public double Limit;
        public bool IsTemporary;
        public int StartTime;
        public int EndTime;

        public bool IsActiveAt(int timeMilliseconds)
        {
            if (!IsTemporary) return true;
            if (StartTime <= 0 && EndTime <= 0) return true;
            if (StartTime > 0 && EndTime > 0 && EndTime < StartTime)
            {
                // 跨零点的时间窗
                return timeMilliseconds >= StartTime || timeMilliseconds < EndTime;
            }
            return (StartTime <= 0 || timeMilliseconds >= StartTime)
                   && (EndTime <= 0 || timeMilliseconds < EndTime);
        }
    }

    /// <summary>特殊防护点；OpenTime 为该防护点的开放时间，到达开放时间后不再限制移动授权。</summary>
    public sealed class WaysideProtectionPoint
    {
        public double Location;
        public int OpenTime;

        public bool IsActiveAt(int timeMilliseconds)
        {
            return OpenTime <= 0 || timeMilliseconds < OpenTime;
        }
    }

    /// <summary>车辆/线路级轨旁设置（对应原 96811/96812/96813/96825/96826）。</summary>
    public sealed class WaysideVehicleSettings
    {
        public int DeviceCapability = -1;
        public int DoorMode = -1;
        /// <summary>场景开始时默认进入 CM-CBTC；显式设置为 0/1 才以 IXL/BM 开始。</summary>
        public int InitialLevel = 2;
        public int Destination = -1;
        public int TrainNumber = -1;
    }

    /// <summary>CBTC 区域正线信号机点灯方案（对应《CBTC系统中正线信号机点灯方案的研究》四种方案）。</summary>
    public enum SignalLightingScheme
    {
        /// <summary>3.1.1 常态灭灯，非 CBTC 车接近点灯。</summary>
        Dark = 0,
        /// <summary>3.1.2 常态点灯，CBTC 车接近灭灯。</summary>
        LitApproachDark = 1,
        /// <summary>3.2.1 没有特殊灯位的点灯方式。</summary>
        Lit = 2,
        /// <summary>3.2.2 有特殊灯位的点灯方式。</summary>
        LitSpecial = 3,
    }

    /// <summary>
    /// 轨旁设定列表（JSON）：
    /// 车站每个一条，另含永久/临时限速、特殊防护点和车辆级初值。
    /// </summary>
    public static class WaysideSettings
    {
        public static readonly List<WaysideStation> Stations = new List<WaysideStation>();
        public static readonly List<WaysideSpeedLimit> SpeedLimits = new List<WaysideSpeedLimit>();
        public static readonly List<WaysideProtectionPoint> ProtectionPoints = new List<WaysideProtectionPoint>();
        public static WaysideVehicleSettings Vehicle = new WaysideVehicleSettings();
        /// <summary>CBTC 灭灯信号索引（原 INI 的 [signal] cancelindex）。</summary>
        public static int SignalCancelIndex = 255;
        /// <summary>CBTC 区域信号机点灯方案。</summary>
        public static SignalLightingScheme SignalScheme = SignalLightingScheme.Dark;
        /// <summary>有特殊灯位方案中 CBTC 模式使用的特殊灯位索引。</summary>
        public static int SignalSpecialIndex = 3;
        /// <summary>常态灭灯方案中非 CBTC 车接近时的点灯距离 [m]。</summary>
        public static double SignalApproachDistance = 1000;
        /// <summary>扣车/进路未开放时，移动授权终点在停车点后的附加距离 [m]。</summary>
        public static double StationMotionEndpoint = 5;
        /// <summary>CBTC 区域范围（原 INI [territory]）。</summary>
        public static double TerritoryStart = -MapConfig.LessInf;
        public static double TerritoryEnd = MapConfig.LessInf;
        /// <summary>CBTC 区域列表；支持不连续区段。</summary>
        public static readonly List<MapConfig.Range> Territories = new List<MapConfig.Range>();
        /// <summary>无线覆盖区段，空表示全线覆盖（原 INI [radiozone]）。</summary>
        public static readonly List<MapConfig.Range> RadioZones = new List<MapConfig.Range>();
        /// <summary>常点灯区段（原 INI [alwayslit]）。</summary>
        public static readonly List<MapConfig.Range> AlwaysLitZones = new List<MapConfig.Range>();

        public static void Load(string path)
        {
            Stations.Clear();
            SpeedLimits.Clear();
            ProtectionPoints.Clear();
            RadioZones.Clear();
            AlwaysLitZones.Clear();
            SignalCancelIndex = 255;
            SignalScheme = SignalLightingScheme.Dark;
            SignalSpecialIndex = 3;
            SignalApproachDistance = 1000;
            StationMotionEndpoint = 5;
            TerritoryStart = -MapConfig.LessInf;
            TerritoryEnd = MapConfig.LessInf;
            Territories.Clear();
            Vehicle = new WaysideVehicleSettings();

            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                Territories.Add(new MapConfig.Range(-MapConfig.LessInf, MapConfig.LessInf));
                TerritoryStart = Territories[0].Start;
                TerritoryEnd = Territories[0].End;
                MapLog.Write("Wayside: 未找到设定文件 " + path);
                return;
            }

            try
            {
                var json = File.ReadAllText(path);
                var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                var document = serializer.Deserialize<WaysideDocument>(json) ?? new WaysideDocument();

                if (document.Vehicle != null)
                {
                    Vehicle.DeviceCapability = document.Vehicle.DeviceCapability ?? -1;
                    Vehicle.DoorMode = document.Vehicle.DoorMode ?? -1;
                    Vehicle.InitialLevel = document.Vehicle.InitialLevel ?? 2;
                    Vehicle.Destination = document.Vehicle.Destination ?? -1;
                    Vehicle.TrainNumber = document.Vehicle.TrainNumber ?? -1;
                }

                if (document.SignalCancelIndex.HasValue)
                    SignalCancelIndex = document.SignalCancelIndex.Value;
                if (!string.IsNullOrWhiteSpace(document.SignalLightingScheme))
                    SignalScheme = ParseSignalScheme(document.SignalLightingScheme);
                if (document.SignalSpecialIndex.HasValue)
                    SignalSpecialIndex = document.SignalSpecialIndex.Value;
                if (document.SignalApproachDistance.HasValue && document.SignalApproachDistance.Value > 0)
                    SignalApproachDistance = document.SignalApproachDistance.Value;
                if (document.StationMotionEndpoint.HasValue)
                {
                    var endpoint = document.StationMotionEndpoint.Value;
                    if (double.IsNaN(endpoint) || double.IsInfinity(endpoint) || endpoint < 0)
                    {
                        MapLog.Write($"Wayside: stationMotionEndpoint 非法（{endpoint}），兜底为 5m");
                    }
                    else
                    {
                        StationMotionEndpoint = endpoint;
                    }
                }
                if (document.Territories != null && document.Territories.Count > 0)
                {
                    AddRanges(document.Territories, Territories);
                }
                else if (document.Territory != null)
                {
                    var start = document.Territory.Start ?? -MapConfig.LessInf;
                    var end = document.Territory.End ?? MapConfig.LessInf;
                    Territories.Add(new MapConfig.Range(start, end));
                }
                else
                {
                    Territories.Add(new MapConfig.Range(-MapConfig.LessInf, MapConfig.LessInf));
                }
                MergeRanges(Territories);
                TerritoryStart = Territories[0].Start;
                TerritoryEnd = Territories[Territories.Count - 1].End;
                AddRanges(document.RadioZones, RadioZones);
                AddRanges(document.AlwaysLitZones, AlwaysLitZones);
                // 保留区间之间的空隙；连续/重叠区间合并，支持不连续无线覆盖区。
                MergeRanges(RadioZones);
                MergeRanges(AlwaysLitZones);

                AddSpeedLimits(document.PermanentSpeedLimits, false);
                AddSpeedLimits(document.TemporarySpeedLimits, true);

                if (document.ProtectionPoints != null)
                {
                    foreach (var item in document.ProtectionPoints)
                    {
                        if (item == null) continue;
                        ProtectionPoints.Add(new WaysideProtectionPoint
                        {
                            Location = item.Location ?? 0,
                            OpenTime = ParseTime(item.OpenTime),
                        });
                    }
                    ProtectionPoints.Sort((a, b) => a.Location.CompareTo(b.Location));
                }

                if (document.Stations != null)
                {
                    var index = 0;
                    foreach (var item in document.Stations)
                    {
                        index++;
                        if (item == null) continue;
                        var stationId = item.Id ?? index;
                        var routeProvided = !string.IsNullOrWhiteSpace(item.RouteOpenTime);
                        var departureProvided = !string.IsNullOrWhiteSpace(item.DepartureTime);
                        var closeProvided = !string.IsNullOrWhiteSpace(item.CloseRequestTime)
                                            || item.CloseRequestBeforeDeparture.HasValue;
                        var routeOpen = ParseStationTime(item.RouteOpenTime, "routeOpenTime", stationId, out var routeValid);
                        var departure = ParseStationTime(item.DepartureTime, "departureTime", stationId, out var departureValid);
                        var closeRequest = ParseStationTime(item.CloseRequestTime, "closeRequestTime", stationId, out var closeValid);

                        if (!routeValid)
                        {
                            routeOpen = departureValid && departure > 0 ? departure : 0;
                            MapLog.Write($"Wayside: 车站 {stationId} routeOpenTime 非法，兜底为 {routeOpen}ms");
                        }
                        if (!departureValid)
                        {
                            departure = routeValid && routeOpen > 0 ? routeOpen : 0;
                            MapLog.Write($"Wayside: 车站 {stationId} departureTime 非法，兜底为 {departure}ms");
                        }

                        var station = new WaysideStation
                        {
                            Id = stationId,
                            Name = item.Name ?? "",
                            Location = item.Location ?? 0,
                            StopPosition = item.StopPosition ?? item.Location ?? 0,
                            Pass = item.Pass ?? false,
                            NextStationId = item.NextStationId ?? -1,
                            DoorSide = item.DoorSide ?? 0,
                            RouteOpenTime = routeOpen,
                            DepartureTime = departure,
                            CloseRequestTime = closeRequest,
                            StationType = item.StationType ?? 0,
                            PlatformLength = item.PlatformLength ?? 0,
                            AutoTurnback = item.AutoTurnback ?? false,
                            HasPlatformDoors = item.HasPlatformDoors ?? false,
                            PsdOpenDelay = item.PsdOpenDelay ?? 0,
                            PsdCloseDelay = item.PsdCloseDelay ?? 0,
                            PsdRandomRange = item.PsdRandomRange ?? 0,
                        };
                        if ((!closeValid || station.CloseRequestTime <= 0)
                            && item.CloseRequestBeforeDeparture.HasValue
                            && station.DepartureTime > 0)
                        {
                            var seconds = item.CloseRequestBeforeDeparture.Value;
                            if (!double.IsNaN(seconds) && !double.IsInfinity(seconds) && seconds > 0)
                            {
                                station.CloseRequestTime = station.DepartureTime
                                    - (int)Math.Round(seconds * 1000);
                            }
                            else
                            {
                                MapLog.Write($"Wayside: 车站 {station.Id} closeRequestBeforeDeparture 非法（{seconds}），将使用兜底");
                            }
                        }

                        // 进路开放时间不得晚于发车时间
                        if (station.RouteOpenTime > 0 && station.DepartureTime > 0
                            && station.RouteOpenTime > station.DepartureTime)
                        {
                            MapLog.Write($"Wayside: 车站 {station.Id} routeOpenTime 晚于 departureTime，兜底为 departureTime");
                            station.RouteOpenTime = station.DepartureTime;
                        }

                        // 请求关门时间必须位于进路开放之后、发车之前；非法时按发车前 10 秒兜底
                        if (station.CloseRequestTime > 0)
                        {
                            var invalid = (station.DepartureTime > 0 && station.CloseRequestTime > station.DepartureTime)
                                          || (station.RouteOpenTime > 0 && station.CloseRequestTime < station.RouteOpenTime)
                                          || (station.DepartureTime <= 0 && station.RouteOpenTime <= 0);
                            if (invalid)
                            {
                                var fallback = DefaultCloseRequestTime(station.RouteOpenTime, station.DepartureTime);
                                MapLog.Write($"Wayside: 车站 {station.Id} closeRequestTime 越界/非法，兜底为 {fallback}ms");
                                station.CloseRequestTime = fallback;
                            }
                        }
                        else if (closeProvided && (routeProvided || departureProvided))
                        {
                            var fallback = DefaultCloseRequestTime(station.RouteOpenTime, station.DepartureTime);
                            if (fallback > 0)
                            {
                                MapLog.Write($"Wayside: 车站 {station.Id} closeRequestTime 缺失/非法，兜底为 {fallback}ms");
                                station.CloseRequestTime = fallback;
                            }
                        }
                        Stations.Add(station);
                    }
                    Stations.Sort((a, b) => a.StopPosition.CompareTo(b.StopPosition));
                    for (var i = 0; i < Stations.Count; i++)
                    {
                        if (Stations[i].NextStationId >= 0) continue;
                        Stations[i].NextStationId = i + 1 < Stations.Count ? Stations[i + 1].Id : 0;
                    }
                }

                MapLog.Write($"Wayside: stations={Stations.Count}, speedLimits={SpeedLimits.Count}, "
                             + $"protectionPoints={ProtectionPoints.Count}, "
                             + $"radioZones={RadioZones.Count}, alwaysLitZones={AlwaysLitZones.Count}");
            }
            catch (Exception ex)
            {
                MapLog.Write("Wayside: 读取设定失败: " + ex.Message);
            }
        }

        private static void AddSpeedLimits(List<SpeedLimitJson> source, bool temporary)
        {
            if (source == null) return;
            foreach (var item in source)
            {
                if (item == null) continue;
                SpeedLimits.Add(new WaysideSpeedLimit
                {
                    Location = item.Location ?? 0,
                    Limit = item.Limit ?? 0,
                    IsTemporary = temporary,
                    StartTime = ParseTime(item.StartTime),
                    EndTime = ParseTime(item.EndTime),
                });
            }
        }

        private static void AddRanges(List<RangeJson> source, List<MapConfig.Range> output)
        {
            if (source == null) return;
            foreach (var item in source)
            {
                if (item == null) continue;
                var start = item.Start ?? 0;
                var end = item.End ?? 0;
                output.Add(new MapConfig.Range(start, end));
            }
            output.Sort((a, b) => a.Start.CompareTo(b.Start));
        }

        private static void MergeRanges(List<MapConfig.Range> ranges)
        {
            if (ranges == null || ranges.Count <= 1) return;
            ranges.Sort((a, b) => a.Start.CompareTo(b.Start));
            var write = 0;
            for (var i = 1; i < ranges.Count; i++)
            {
                var current = ranges[write];
                var next = ranges[i];
                if (next.Start <= current.End)
                {
                    ranges[write] = new MapConfig.Range(current.Start, Math.Max(current.End, next.End));
                }
                else
                {
                    ranges[++write] = next;
                }
            }
            if (write + 1 < ranges.Count) ranges.RemoveRange(write + 1, ranges.Count - write - 1);
        }

        private static int ParseTime(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return 0;
            if (TimeSpan.TryParse(text.Trim(), CultureInfo.InvariantCulture, out var time))
            {
                return (int)Math.Max(0, Math.Min(int.MaxValue, time.TotalMilliseconds));
            }
            return 0;
        }

        private const int DefaultCloseRequestLeadMs = 10000;

        private static bool TryParseStationTime(string text, out int value)
        {
            value = 0;
            if (string.IsNullOrWhiteSpace(text)) return true;
            if (!TimeSpan.TryParse(text.Trim(), CultureInfo.InvariantCulture, out var time)) return false;
            if (time < TimeSpan.Zero || time >= TimeSpan.FromDays(1)) return false;
            value = (int)time.TotalMilliseconds;
            return true;
        }

        private static int ParseStationTime(string text, string fieldName, int stationId, out bool valid)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                valid = true;
                return 0;
            }
            if (TryParseStationTime(text, out var value))
            {
                valid = true;
                return value;
            }
            valid = false;
            MapLog.Write($"Wayside: 车站 {stationId} {fieldName} 格式非法: '{text}'");
            return 0;
        }

        private static int DefaultCloseRequestTime(int routeOpenTime, int departureTime)
        {
            if (departureTime > 0)
            {
                var fallback = departureTime - DefaultCloseRequestLeadMs;
                if (routeOpenTime > 0 && fallback < routeOpenTime) fallback = routeOpenTime;
                if (fallback > departureTime) fallback = departureTime;
                return Math.Max(0, fallback);
            }
            return routeOpenTime > 0 ? routeOpenTime : 0;
        }

        private static SignalLightingScheme ParseSignalScheme(string text)
        {
            switch ((text ?? "").Trim().ToLowerInvariant())
            {
                case "3.1.1":
                case "dark":
                    return SignalLightingScheme.Dark;
                case "1":
                case "3.1.2":
                case "litapproachdark":
                case "approachdark":
                case "cbtdark":
                    return SignalLightingScheme.LitApproachDark;
                case "2":
                case "3.2.1":
                case "lit":
                case "nospecial":
                    return SignalLightingScheme.Lit;
                case "3":
                case "3.2.2":
                case "litspecial":
                case "special":
                    return SignalLightingScheme.LitSpecial;
                default:
                    MapLog.Write($"Wayside: signalLightingScheme 非法 '{text}'，兜底为 Dark");
                    return SignalLightingScheme.Dark;
            }
        }

        private sealed class WaysideDocument
        {
            public VehicleJson Vehicle { get; set; }
            public List<SpeedLimitJson> PermanentSpeedLimits { get; set; }
            public List<SpeedLimitJson> TemporarySpeedLimits { get; set; }
            public List<ProtectionPointJson> ProtectionPoints { get; set; }
            public List<StationJson> Stations { get; set; }
            public int? SignalCancelIndex { get; set; }
            public string SignalLightingScheme { get; set; }
            public int? SignalSpecialIndex { get; set; }
            public double? SignalApproachDistance { get; set; }
            public double? StationMotionEndpoint { get; set; }
            public TerritoryJson Territory { get; set; }
            public List<RangeJson> Territories { get; set; }
            public List<RangeJson> RadioZones { get; set; }
            public List<RangeJson> AlwaysLitZones { get; set; }
        }

        private sealed class RangeJson
        {
            public double? Start { get; set; }
            public double? End { get; set; }
        }

        private sealed class TerritoryJson
        {
            public double? Start { get; set; }
            public double? End { get; set; }
        }

        private sealed class VehicleJson
        {
            public int? DeviceCapability { get; set; }
            public int? DoorMode { get; set; }
            public int? InitialLevel { get; set; }
            public int? Destination { get; set; }
            public int? TrainNumber { get; set; }
        }

        private sealed class SpeedLimitJson
        {
            public double? Location { get; set; }
            public double? Limit { get; set; }
            public string StartTime { get; set; }
            public string EndTime { get; set; }
        }

        private sealed class ProtectionPointJson
        {
            public double? Location { get; set; }
            public string OpenTime { get; set; }
        }

        private sealed class StationJson
        {
            public int? Id { get; set; }
            public string Name { get; set; }
            public double? Location { get; set; }
            public double? StopPosition { get; set; }
            public bool? Pass { get; set; }
            public int? NextStationId { get; set; }
            public int? DoorSide { get; set; }
            public string RouteOpenTime { get; set; }
            public string DepartureTime { get; set; }
            public string CloseRequestTime { get; set; }
            public double? CloseRequestBeforeDeparture { get; set; }
            public int? StationType { get; set; }
            public double? PlatformLength { get; set; }
            public bool? AutoTurnback { get; set; }
            public bool? HasPlatformDoors { get; set; }
            public double? PsdOpenDelay { get; set; }
            public double? PsdCloseDelay { get; set; }
            public double? PsdRandomRange { get; set; }
        }
    }
}
