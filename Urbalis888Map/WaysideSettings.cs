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
        /// <summary>
        /// JSON 中是否显式指定了 nextStationId；用于区分“省略”（自动指向排序后的下一站）
        /// 与显式 -1（没有下一站信息，保留 -1 不自动补齐）。
        /// </summary>
        public bool NextStationIdSpecified;
        public int DoorSide;
        public int RouteOpenTime;
        public int DepartureTime;
        /// <summary>请求关门时间 [ms]（绝对时间；0 表示未配置，退回车辆侧逻辑）。</summary>
        public int CloseRequestTime;
        public double PlatformLength;
        public bool AutoTurnback;
        /// <summary>ATB 有效显示范围：出站信号机前多少米开始显示；0 表示沿用平台占用范围。</summary>
        public double AtbValidDistance;
        /// <summary>跳停图标显示范围：距停车点多少米内显示；0 表示使用默认值。</summary>
        public double PassDisplayDistance;
        public bool HasPlatformDoors;
        /// <summary>虚拟车站：仅作为 ATB 停车点，不提供车门使能和 PSD 状态。</summary>
        public bool Virtual;
        /// <summary>虚拟车站是否启用记忆定位；仅 virtual=true 的车站允许启用。</summary>
        public bool MemoryLocalization;
        /// <summary>检测到车门打开后，延迟多少毫秒开始打开站台门。</summary>
        public double PsdOpenDelay;
        /// <summary>检测到车门开始关闭后，延迟多少毫秒开始关闭站台门。</summary>
        public double PsdCloseDelay;
        /// <summary>站台门从开始打开到完全打开所需时间 [ms]。</summary>
        public double PsdOpenDuration;
        /// <summary>站台门从开始关闭到完全关闭所需时间 [ms]。</summary>
        public double PsdCloseDuration;
        /// <summary>PSD 开始动作延迟的随机波动范围（±毫秒）。</summary>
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
            return OpenTime <= 0 || TimeOfDay.RemainingMs(timeMilliseconds, OpenTime) > 0;
        }
    }

    /// <summary>车辆/线路级轨旁设置（对应原 96811/96813/96825/96826）。</summary>
    public sealed class WaysideVehicleSettings
    {
        public int DeviceCapability = -1;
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
        /// <summary>ATB 有效显示范围默认值：出站信号机前多少米；0 表示沿用平台占用范围。</summary>
        public static double AtbValidDistance = 40;
        /// <summary>跳停图标显示范围默认值：距停车点多少米；默认 300m。</summary>
        public static double PassDisplayDistance = 300;
        /// <summary>扣车/进路未开放时，移动授权终点在停车点后的附加距离 [m]。</summary>
        public static double StationMotionEndpoint = 5;
        /// <summary>轨旁设定的最小列车长度 [m]；用于头部识别完成位置与 CBTC 升级点。</summary>
        public static double MinTrainLength = 160;
        /// <summary>CBTC 区域范围（原 INI [territory]）。</summary>
        public static double TerritoryStart = -MapConfig.LessInf;
        public static double TerritoryEnd = MapConfig.LessInf;
        /// <summary>CBTC 区域列表；支持不连续区段。</summary>
        public static readonly List<MapConfig.Range> Territories = new List<MapConfig.Range>();
        /// <summary>
        /// 进路闭塞区域（固定闭塞）：区域内信号机始终点亮，且两个信号机之间只允许一辆车运行。
        /// 每个区间必须完整落在某一个 CBTC 区域（Territories 已合并）内。
        /// </summary>
        public static readonly List<MapConfig.Range> RouteBlockZones = new List<MapConfig.Range>();
        /// <summary>起始车站（按停车点排序后的第一站）是否启用记忆定位。</summary>
        public static bool StartMemoryLocalization;
        /// <summary>无线覆盖区段，空表示全线覆盖（原 INI [radiozone]）。</summary>
        public static readonly List<MapConfig.Range> RadioZones = new List<MapConfig.Range>();
        /// <summary>常点灯区段（原 INI [alwayslit]）。</summary>
        public static readonly List<MapConfig.Range> AlwaysLitZones = new List<MapConfig.Range>();
        /// <summary>场景日期（仅日期）；未在 JSON 配置时为 MinValue。</summary>
        public static DateTime ScenarioDate = DateTime.MinValue;

        public static void Load(string path)
        {
            Stations.Clear();
            SpeedLimits.Clear();
            ProtectionPoints.Clear();
            RadioZones.Clear();
            AlwaysLitZones.Clear();
            ScenarioDate = DateTime.MinValue;
            SignalCancelIndex = 255;
            SignalScheme = SignalLightingScheme.Dark;
            SignalSpecialIndex = 3;
            SignalApproachDistance = 1000;
            AtbValidDistance = 40;
            PassDisplayDistance = 300;
            StationMotionEndpoint = 5;
            MinTrainLength = 160;
            TerritoryStart = -MapConfig.LessInf;
            TerritoryEnd = MapConfig.LessInf;
            Territories.Clear();
            RouteBlockZones.Clear();
            StartMemoryLocalization = false;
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

                if (!string.IsNullOrWhiteSpace(document.Date))
                {
                    if (DateTime.TryParseExact(document.Date.Trim(),
                            new[] { "yyyy-MM-dd", "yyyy/MM/dd", "yyyyMMdd" },
                            CultureInfo.InvariantCulture,
                            DateTimeStyles.None,
                            out var scenarioDate))
                    {
                        ScenarioDate = scenarioDate.Date;
                    }
                    else
                    {
                        MapLog.Write($"Wayside: date 格式非法 '{document.Date}'，应为 yyyy-MM-dd；DMI 日期不显示");
                    }
                }

                if (document.Vehicle != null)
                {
                    Vehicle.DeviceCapability = document.Vehicle.DeviceCapability ?? -1;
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
                if (document.AtbValidDistance.HasValue)
                {
                    var distance = document.AtbValidDistance.Value;
                    if (double.IsNaN(distance) || double.IsInfinity(distance) || distance < 0)
                    {
                        MapLog.Write($"Wayside: atbValidDistance 非法（{distance}），兜底为 40m");
                    }
                    else
                    {
                        AtbValidDistance = distance;
                    }
                }
                if (document.PassDisplayDistance.HasValue)
                {
                    var distance = document.PassDisplayDistance.Value;
                    if (double.IsNaN(distance) || double.IsInfinity(distance) || distance <= 0)
                    {
                        MapLog.Write($"Wayside: passDisplayDistance 非法（{distance}），兜底为 300m");
                    }
                    else
                    {
                        PassDisplayDistance = distance;
                    }
                }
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
                if (document.MinTrainLength.HasValue)
                {
                    var minimum = document.MinTrainLength.Value;
                    if (double.IsNaN(minimum) || double.IsInfinity(minimum) || minimum <= 0)
                    {
                        MapLog.Write($"Wayside: minTrainLength 非法（{minimum}），兜底为 160m");
                    }
                    else
                    {
                        MinTrainLength = minimum;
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

                // 进路闭塞区域：start<end，且每个区间必须完整位于某一个合并后的 CBTC 区域内；
                // 非法配置记录日志后忽略（不裁剪）。
                if (document.RouteBlockZones != null)
                {
                    foreach (var item in document.RouteBlockZones)
                    {
                        if (item == null) continue;
                        if (!item.Start.HasValue || !item.End.HasValue)
                        {
                            MapLog.Write($"Wayside: routeBlockZones 区间非法（start={item.Start?.ToString() ?? "null"}, "
                                         + $"end={item.End?.ToString() ?? "null"}），已忽略");
                            continue;
                        }
                        var start = item.Start.Value;
                        var end = item.End.Value;
                        if (double.IsNaN(start) || double.IsInfinity(start)
                            || double.IsNaN(end) || double.IsInfinity(end)
                            || start >= end)
                        {
                            MapLog.Write($"Wayside: routeBlockZones 区间非法（start={start}, end={end}），已忽略");
                            continue;
                        }
                        var contained = false;
                        foreach (var territory in Territories)
                        {
                            if (start >= territory.Start && end <= territory.End)
                            {
                                contained = true;
                                break;
                            }
                        }
                        if (!contained)
                        {
                            MapLog.Write($"Wayside: routeBlockZones 区间 [{start}, {end}) 未完整位于任一 CBTC 区域内，已忽略");
                            continue;
                        }
                        RouteBlockZones.Add(new MapConfig.Range(start, end));
                    }
                    RouteBlockZones.Sort((a, b) => a.Start.CompareTo(b.Start));
                }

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

                        var stationAtbValidDistance = AtbValidDistance;
                        if (item.AtbValidDistance.HasValue)
                        {
                            var distance = item.AtbValidDistance.Value;
                            if (double.IsNaN(distance) || double.IsInfinity(distance) || distance < 0)
                            {
                                MapLog.Write($"Wayside: 车站 {stationId} atbValidDistance 非法（{distance}），"
                                    + $"沿用全局值 {AtbValidDistance}m");
                            }
                            else
                            {
                                stationAtbValidDistance = distance;
                            }
                        }
                        var stationPassDisplayDistance = PassDisplayDistance;
                        if (item.PassDisplayDistance.HasValue)
                        {
                            var distance = item.PassDisplayDistance.Value;
                            if (double.IsNaN(distance) || double.IsInfinity(distance) || distance <= 0)
                            {
                                MapLog.Write($"Wayside: 车站 {stationId} passDisplayDistance 非法（{distance}），"
                                    + $"沿用全局值 {PassDisplayDistance}m");
                            }
                            else
                            {
                                stationPassDisplayDistance = distance;
                            }
                        }

                        var station = new WaysideStation
                        {
                            Id = stationId,
                            Name = item.Name ?? "",
                            Location = item.Location ?? 0,
                            StopPosition = item.StopPosition ?? item.Location ?? 0,
                            Pass = item.Pass ?? false,
                            NextStationId = item.NextStationId ?? -1,
                            NextStationIdSpecified = item.NextStationId.HasValue,
                            DoorSide = item.DoorSide ?? 0,
                            RouteOpenTime = routeOpen,
                            DepartureTime = departure,
                            CloseRequestTime = closeRequest,
                            PlatformLength = item.PlatformLength ?? 0,
                            AutoTurnback = item.AutoTurnback ?? false,
                            AtbValidDistance = stationAtbValidDistance,
                            PassDisplayDistance = stationPassDisplayDistance,
                            HasPlatformDoors = item.HasPlatformDoors ?? false,
                            Virtual = item.Virtual ?? false,
                            MemoryLocalization = item.MemoryLocalization ?? false,
                            PsdOpenDelay = item.PsdOpenDelay ?? 0,
                            PsdCloseDelay = item.PsdCloseDelay ?? 0,
                            PsdOpenDuration = item.PsdOpenDuration ?? 0,
                            PsdCloseDuration = item.PsdCloseDuration ?? 0,
                            PsdRandomRange = item.PsdRandomRange ?? 0,
                        };
                        // 记忆定位仅虚拟车站允许启用。
                        if (station.MemoryLocalization && !station.Virtual)
                        {
                            MapLog.Write($"Wayside: 车站 {station.Id} memoryLocalization 仅在 virtual=true 时允许，已置为 false");
                            station.MemoryLocalization = false;
                        }
                        // 进路开放时间不得晚于发车时间；允许 time-of-day 跨 0 点的顺序。
                        if (station.RouteOpenTime > 0 && station.DepartureTime > 0
                            && TimeOfDay.ForwardDelta(station.RouteOpenTime, station.DepartureTime)
                                > TimeOfDay.HalfDayMs)
                        {
                            MapLog.Write($"Wayside: 车站 {station.Id} routeOpenTime 晚于 departureTime，兜底为 departureTime");
                            station.RouteOpenTime = station.DepartureTime;
                        }

                        // 请求关门时间未配置时按发车时间兜底。
                        if ((!closeValid || station.CloseRequestTime <= 0)
                            && station.DepartureTime > 0)
                        {
                            station.CloseRequestTime = station.DepartureTime;
                            MapLog.Write($"Wayside: 车站 {station.Id} closeRequestTime 未配置，按 departureTime 兜底为 {station.CloseRequestTime}ms");
                        }

                        // 请求关门时间必须位于进路开放之后、发车之前；非法时按发车时间兜底。
                        if (station.CloseRequestTime > 0)
                        {
                            bool invalid;
                            if (station.RouteOpenTime > 0 && station.DepartureTime > 0)
                            {
                                int window = TimeOfDay.ForwardDelta(
                                    station.RouteOpenTime, station.DepartureTime);
                                int offset = TimeOfDay.ForwardDelta(
                                    station.RouteOpenTime, station.CloseRequestTime);
                                invalid = offset > window;
                            }
                            else if (station.DepartureTime > 0)
                            {
                                invalid = TimeOfDay.ForwardDelta(
                                    station.CloseRequestTime, station.DepartureTime) > TimeOfDay.HalfDayMs;
                            }
                            else if (station.RouteOpenTime > 0)
                            {
                                invalid = TimeOfDay.ForwardDelta(
                                    station.RouteOpenTime, station.CloseRequestTime) > TimeOfDay.HalfDayMs;
                            }
                            else
                            {
                                invalid = true;
                            }
                            if (invalid)
                            {
                                station.CloseRequestTime = station.DepartureTime > 0
                                    ? station.DepartureTime : 0;
                                MapLog.Write($"Wayside: 车站 {station.Id} closeRequestTime 越界/非法，兜底为 {station.CloseRequestTime}ms");
                            }
                        }
                        Stations.Add(station);
                    }
                    Stations.Sort((a, b) => a.StopPosition.CompareTo(b.StopPosition));
                    for (var i = 0; i < Stations.Count; i++)
                    {
                        // 仅“省略 nextStationId”的车站自动指向排序后的下一站；
                        // 显式 -1 保留为 -1（没有下一站信息），显式 0/其它值原样保留。
                        if (Stations[i].NextStationIdSpecified) continue;
                        Stations[i].NextStationId = i + 1 < Stations.Count ? Stations[i + 1].Id : 0;
                        Stations[i].NextStationIdSpecified = true;
                    }
                }
                StartMemoryLocalization = Stations.Count > 0 && Stations[0].MemoryLocalization;

                MapLog.Write($"Wayside: stations={Stations.Count}, speedLimits={SpeedLimits.Count}, "
                             + $"protectionPoints={ProtectionPoints.Count}, "
                             + $"radioZones={RadioZones.Count}, alwaysLitZones={AlwaysLitZones.Count}, "
                             + $"routeBlockZones={RouteBlockZones.Count}, "
                             + $"startMemoryLocalization={StartMemoryLocalization}");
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
            public string Date { get; set; }
            public VehicleJson Vehicle { get; set; }
            public List<SpeedLimitJson> PermanentSpeedLimits { get; set; }
            public List<SpeedLimitJson> TemporarySpeedLimits { get; set; }
            public List<ProtectionPointJson> ProtectionPoints { get; set; }
            public List<StationJson> Stations { get; set; }
            public int? SignalCancelIndex { get; set; }
            public string SignalLightingScheme { get; set; }
            public int? SignalSpecialIndex { get; set; }
            public double? SignalApproachDistance { get; set; }
            public double? AtbValidDistance { get; set; }
            public double? PassDisplayDistance { get; set; }
            public double? StationMotionEndpoint { get; set; }
            public double? MinTrainLength { get; set; }
            public TerritoryJson Territory { get; set; }
            public List<RangeJson> Territories { get; set; }
            public List<RangeJson> RadioZones { get; set; }
            public List<RangeJson> AlwaysLitZones { get; set; }
            public List<RangeJson> RouteBlockZones { get; set; }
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
            public double? PlatformLength { get; set; }
            public double? AtbValidDistance { get; set; }
            public double? PassDisplayDistance { get; set; }
            public bool? AutoTurnback { get; set; }
            public bool? HasPlatformDoors { get; set; }
            public bool? Virtual { get; set; }
            public bool? MemoryLocalization { get; set; }
            public double? PsdOpenDelay { get; set; }
            public double? PsdCloseDelay { get; set; }
            public double? PsdOpenDuration { get; set; }
            public double? PsdCloseDuration { get; set; }
            public double? PsdRandomRange { get; set; }
        }
    }
}
