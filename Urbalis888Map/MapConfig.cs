using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;

namespace Urbalis888.Map
{
    /// <summary>
    /// Urbalis 888 轨旁 map 插件配置（UrbalisMapConfig.ini）。
    /// </summary>
    public static class MapConfig
    {
        public const double LessInf = 100000000;
        public static string PluginDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        /// <summary>轨旁设定列表（JSON）文件名，位于 map 插件目录。</summary>
        public static string WaysideFile = "UrbalisWayside.json";

        /// <summary>前车（其他列车）名与轨道键；找不到 pretrainname 时会退化为追踪前方所有他列车。</summary>
        public static string PreTrainName = "ptrain";
        public static string PreTrainTrackKey = "";

        /// <summary>列车头尾筛选/防前车保护使用的最小列车长度 [m]。</summary>
        public static double MinTrainLength = 160;

        /// <summary>前车保护长度 [m]（前车车头到车尾）。</summary>
        public static double PreTrainLength = 160;

        /// <summary>防护点与列车之间的安全余量 [m]。</summary>
        public static double SafetyDistance = 30;

        /// <summary>轨旁识别到的列车位置与车载上报位置允许的偏差 [m]。</summary>
        public static double PositionTolerance = 5;

        /// <summary>车头越过停车点多少米后，轨旁选定下一站。</summary>
        public static double StationEndDistance = 5;

        /// <summary>各站出站信号机统一取 TDT（停车点）后 25m。</summary>
        public const double DepartureSignalOffset = 25;

        /// <summary>CC 与 ZC 的通信周期 [ms]（移动授权/列车筛选等 ZC 输出按此周期刷新）。</summary>
        public static double CommunicationCycle = 600;

        /// <summary>附加固定防护点（绝对距离程）。</summary>
        public static readonly List<double> ProtectionPoints = new List<double>();

        public struct Range
        {
            public double Start;
            public double End;

            public Range(double start, double end)
            {
                Start = Math.Min(start, end);
                End = Math.Max(start, end);
            }

            public bool Contains(double value) => Start <= value && value <= End;
        }

        private static void Cfg(this Dictionary<string, string> dict, string key, ref double param)
        {
            if (!dict.TryGetValue(key, out var raw)) return;
            raw = raw.Trim().ToLowerInvariant();
            if (raw == "inf") param = LessInf;
            else if (raw == "-inf") param = -LessInf;
            else if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)) param = value;
        }

        private static void Cfg(this Dictionary<string, string> dict, string key, ref int param)
        {
            if (!dict.TryGetValue(key, out var raw)) return;
            if (int.TryParse(raw.Trim(), out var value)) param = value;
        }

        private static void Cfg(this Dictionary<string, string> dict, string key, ref string param)
        {
            if (dict.TryGetValue(key, out var raw)) param = raw.Trim();
        }

        private static bool TryParseRange(string raw, out Range range)
        {
            range = default;
            var parts = raw.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2) return false;
            if (!double.TryParse(parts[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var a)) return false;
            if (!double.TryParse(parts[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var b)) return false;
            range = new Range(a, b);
            return true;
        }

        private static void LoadRanges(Dictionary<string, string> dict, string prefix, List<Range> output)
        {
            output.Clear();
            foreach (var pair in dict)
            {
                if (!pair.Key.StartsWith(prefix, StringComparison.Ordinal)) continue;
                foreach (var token in pair.Value.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (TryParseRange(token, out var range)) output.Add(range);
                }
            }
            output.Sort((a, b) => a.Start.CompareTo(b.Start));
        }

        private static void LoadPoints(Dictionary<string, string> dict, string prefix, List<double> output)
        {
            output.Clear();
            foreach (var pair in dict)
            {
                if (!pair.Key.StartsWith(prefix, StringComparison.Ordinal)) continue;
                foreach (var token in pair.Value.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (double.TryParse(token.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
                    {
                        output.Add(value);
                    }
                }
            }
            output.Sort();
        }

        public static void Load(string path)
        {
            if (!File.Exists(path)) return;

            var dict = new Dictionary<string, string>();
            IniConfig.Load(path).Flatten(dict);

            dict.Cfg("pretrain.name", ref PreTrainName);
            dict.Cfg("pretrain.trackkey", ref PreTrainTrackKey);
            dict.Cfg("pretrain.minlength", ref MinTrainLength);
            dict.Cfg("pretrain.length", ref PreTrainLength);
            dict.Cfg("safety.distance", ref SafetyDistance);
            dict.Cfg("safety.positiontolerance", ref PositionTolerance);
            dict.Cfg("safety.stationenddistance", ref StationEndDistance);
            dict.Cfg("communication.cycle", ref CommunicationCycle);
            dict.Cfg("wayside.file", ref WaysideFile);
            if (CommunicationCycle < 16) CommunicationCycle = 16;

            LoadPoints(dict, "protectionpoint", ProtectionPoints);
        }
    }
}
