using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;

using BveEx.PluginHost.Input;
using Urbalis888.Display;

namespace Urbalis888 {

    public static class Config {

        public const double LessInf = 100000000;
        public static string PluginDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);

        public static bool Debug = false;

        public static double MaxSpeed = 80;
        public static double RecommendSpeedOffset = -5;
        public static double RecommendDeceleration = -2;
        public static double EbPatternDeceleration = -3;
        /// <summary>列车切除牵引并施加紧急制动所需时间（毫秒）。</summary>
        public static double TractionCutoffTime = 1200;
        /// <summary>PM 模式下司机反应时间（毫秒），用于从 EB 触发曲线推导警告曲线。</summary>
        public static double ReactionTime = 2000;
        /// <summary>CSM 警告限值相对 EB 干预限值的下调量（km/h）。</summary>
        public static double CsmWarningOffset = 2.5;
        public static double MaxServiceDeceleration = -4;
        public static List<KeyValuePair<int, double>> Acceleration = new List<KeyValuePair<int, double>>();

        public static double ReverseStepDistance = 5;

        /// <summary>RMR 模式速度限制（km/h）。</summary>
        public static double RMRSpeed = 5;
        /// <summary>BM 选择框自动关闭的超时时间（秒，0 表示不超时）。</summary>
        public static double BMSelectTimeout = 10;
        public static double DoorEnableWindow = 1;

        public static double RMSpeed = 25;


        public static double BMSafetyDistance = 20;
        public static double StationStartDistance = 100;
        public static double StationEndDistance = 5;
        /// <summary>跳停（PassStation）图标在距停车点多远内显示 [m]。</summary>
        public static double PassDisplayDistance = 300;
        public static double CBTCSafetyDistance = 30;
        /// <summary>目标速度/距离条按距离显示的最大距离 [m]。</summary>
        public static double TargetSpeedShowDistance = 1000;
        /// <summary>玩家列车长度 [m]；不使用 BVE 车辆长度，0 时按 160m 兜底。</summary>
        public static double TrainLength = 160;

        public static double DepartRequestTime = 10;


        // ───────────────────────────── 屏幕渲染 ─────────────────────────────

        /// <summary>DMI 画面的逻辑分辨率。</summary>
        public static int HmiWidth = 1024;
        public static int HmiHeight = 768;

        /// <summary>DMI 汉字字体（默认黑体 SimHei）。</summary>
        public static string DmiFont = "SimHei";

        /// <summary>DMI 数字/ASCII 字体（默认 Arial）。</summary>
        public static string DmiNumberFont = "Arial";

        /// <summary>DMI 在驾驶台面板上的四边形，未配置时不显示。</summary>
        public static Quad? HmiQuad = null;

        /// <summary>RM 按钮点亮：距移动授权终点小于该值（米）。</summary>
        public static double RMButtonDistance = 200;

        /// <summary>已停用：旧的目标信息按时间预览参数，保留读取兼容。</summary>
        public static double TargetPreviewSeconds = 10;

        /// <summary>车辆面板指示灯索引：RM 按钮灯 / ATO 启动灯 / CBTC 指示灯；-1 表示不输出。</summary>
        public static int PanelRM = 29;
        public static int PanelATO = 40;
        public static int PanelCBTC = 28;

        /// <summary>速度表量程（km/h）可选值。</summary>
        public static readonly int[] DialSpeedMaxOptions = { 100, 120, 140, 160, 180 };
        /// <summary>速度表量程（km/h），仅支持 100/120/140/160/180。</summary>
        public static int DialSpeedMax = 100;

        /// <summary>速度表是否显示 km/h（默认不显示，可按需打开）。</summary>
        public static bool ShowKmh = false;

        /// <summary>ATS 按键绑定：ATO 组合键中的第一个键。</summary>
        public static AtsKeyName AtoKey1 = AtsKeyName.A1;
        /// <summary>ATS 按键绑定：ATO 组合键中的第二个键。</summary>
        public static AtsKeyName AtoKey2 = AtsKeyName.B1;
        /// <summary>ATS 按键绑定：RM 按钮。</summary>
        public static AtsKeyName RmKey = AtsKeyName.A2;
        /// <summary>ATS 按键绑定：BM 选择按钮。</summary>
        public static AtsKeyName BmKey = AtsKeyName.B2;

        /// <summary>是否启用游戏内画面点击（触控）。</summary>
        public static bool TouchEnabled = true;

        /// <summary>是否显示触控测试的鼠标准星/焦点标记（不影响点击本身）。</summary>
        public static bool ShowTouchCursor = false;

        /// <summary>DMI 刷新的最小间隔（毫秒）。</summary>
        public static int RenderInterval = 200;

        /// <summary>进入场景时的默认亮度/音量百分比（10~100）。</summary>
        public static int DefaultBrightness = 40;
        public static int DefaultVolume = 40;

        /// <summary>自动亮度夜晚/白天映射到的最低、最高亮度百分比（10~100）。</summary>
        public static int AutoBrightnessMin = 10;
        public static int AutoBrightnessMax = 100;

        /// <summary>是否把诊断日志写到插件目录下的 urbalis888-plugin.log。</summary>
        public static bool LogFile = false;

        /// <summary>站名索引 → 显示文本（替代原来的 stanames.png 精灵表）。</summary>
        public static Dictionary<int, string> StationNames = new Dictionary<int, string>();

        /// <summary>信息提示编号 → 显示文本（替代原来的 message.png 精灵表）。</summary>
        public static Dictionary<int, string> MessageTexts = new Dictionary<int, string>();

        private static void Cfg(this Dictionary<string, string> configDict, string key, ref double param) {

            if (configDict.ContainsKey(key)) {
                var value = configDict[key].ToLowerInvariant();
                if (value == "inf") {
                    param = LessInf;
                } else if (value == "-inf") {
                    param = -LessInf;
                } else {
                    double result;
                    if (!double.TryParse(configDict[key], out result)) return;
                    param = result;
                }
            }
        }

        private static void Cfg(this Dictionary<string, string> configDict, string key, ref bool param) {
            if (configDict.ContainsKey(key)) {
                var str = configDict[key].ToLowerInvariant();
                param = (str == "true" || str == "1");
            }
        }

        private static void Cfg(this Dictionary<string, string> configDict, string key, ref string param) {
            if (configDict.ContainsKey(key)) {
                param = configDict[key];
            }
        }

        private static void Cfg(this Dictionary<string, string> configDict, string key, ref int[] param) {
            if (configDict.ContainsKey(key)) {
                var outputList = new List<int>();
                foreach (var value in configDict[key].Split(',')) {
                    int result;
                    if (!int.TryParse(value.Trim(), out result)) return;
                    outputList.Add(result);
                }
                param = outputList.ToArray();
            }
        }

        public static void Load(string path) {
            if (!File.Exists(path)) return;

            var dict = new Dictionary<string, string>();
            IniConfig.Load(path).Flatten(dict);

            dict.Cfg("general.debug", ref Debug);

            dict.Cfg("operation.maxspeed", ref MaxSpeed);
            dict.Cfg("operation.recommendspeedoffset", ref RecommendSpeedOffset);
            dict.Cfg("operation.recommenddeceleration", ref RecommendDeceleration);
            dict.Cfg("operation.maxservicedeceleration", ref MaxServiceDeceleration);
            dict.Cfg("operation.ebpatterndeceleration", ref EbPatternDeceleration);
            dict.Cfg("operation.tractioncutofftime", ref TractionCutoffTime);
            dict.Cfg("operation.reactiontime", ref ReactionTime);
            dict.Cfg("operation.csmwarningoffset", ref CsmWarningOffset);

            dict.Cfg("safety.cbtcsafetydistance", ref CBTCSafetyDistance);
            dict.Cfg("safety.ctcsafetydistance", ref CBTCSafetyDistance); // 旧名兼容
            dict.Cfg("operation.reversestepdistance", ref ReverseStepDistance);
            dict.Cfg("operation.rmrspeed", ref RMRSpeed);
            dict.Cfg("operation.bmselecttimeout", ref BMSelectTimeout);
            dict.Cfg("safety.doorenablewindow", ref DoorEnableWindow);

            dict.Cfg("operation.rmspeed", ref RMSpeed);

            dict.Cfg("safety.stationstartdistance", ref StationStartDistance);
            dict.Cfg("safety.stationenddistance", ref StationEndDistance);
            dict.Cfg("safety.passdisplaydistance", ref PassDisplayDistance);
            dict.Cfg("safety.departrequesttime", ref DepartRequestTime);
            dict.Cfg("safety.targetspeedshowdistance", ref TargetSpeedShowDistance);

            dict.Cfg("safety.trainlength", ref TrainLength);

            dict.Cfg("safety.bmsafetydistance", ref BMSafetyDistance);
            dict.Cfg("safety.itcsafetydistance", ref BMSafetyDistance); // 旧名兼容

            dict.Cfg("display.hmiwidth", ref HmiWidth);
            dict.Cfg("display.hmiheight", ref HmiHeight);
            dict.Cfg("display.dmifont", ref DmiFont);
            dict.Cfg("display.dminumericfont", ref DmiNumberFont);
            // DMI 固定为 4:3：高度由宽度推算（hmiheight 仅为旧配置兼容保留）
            if (HmiWidth < 16) HmiWidth = 1024;
            HmiHeight = Math.Max(1, (int)Math.Round(HmiWidth * 3.0 / 4.0));
            dict.Cfg("display.dialspeedmax", ref DialSpeedMax);
            if (!IsValidDialSpeedMax(DialSpeedMax))
            {
                DialSpeedMax = NormalizeDialSpeedMax(DialSpeedMax);
            }
            dict.Cfg("display.showkmh", ref ShowKmh);
            dict.Cfg("safety.rmbuttondistance", ref RMButtonDistance);
            dict.Cfg("safety.targetpreviewseconds", ref TargetPreviewSeconds);
            dict.Cfg("display.touch", ref TouchEnabled);
            dict.Cfg("display.touchcursor", ref ShowTouchCursor);
            dict.Cfg("display.renderinterval", ref RenderInterval);
            dict.Cfg("display.defaultbrightness", ref DefaultBrightness);
            dict.Cfg("display.defaultvolume", ref DefaultVolume);
            dict.Cfg("display.autobrightnessmin", ref AutoBrightnessMin);
            dict.Cfg("display.autobrightnessmax", ref AutoBrightnessMax);
            dict.Cfg("general.logfile", ref LogFile);
            dict.Cfg("panel.rm", ref PanelRM);
            dict.Cfg("panel.ato", ref PanelATO);
            dict.Cfg("panel.cbtc", ref PanelCBTC);
            AtoKey1 = dict.CfgAtsKey("keys.ato1", AtsKeyName.A1);
            AtoKey2 = dict.CfgAtsKey("keys.ato2", AtsKeyName.B1);
            RmKey = dict.CfgAtsKey("keys.rm", AtsKeyName.A2);
            BmKey = dict.CfgAtsKey("keys.bm", AtsKeyName.B2);
            if (RenderInterval < 16) RenderInterval = 16;
            if (DefaultBrightness < 10) DefaultBrightness = 10;
            if (DefaultBrightness > 100) DefaultBrightness = 100;
            if (DefaultVolume < 0) DefaultVolume = 0;
            if (DefaultVolume > 100) DefaultVolume = 100;
            if (AutoBrightnessMin < 10) AutoBrightnessMin = 10;
            if (AutoBrightnessMax < 10) AutoBrightnessMax = 10;
            if (AutoBrightnessMin > 100) AutoBrightnessMin = 100;
            if (AutoBrightnessMax > 100) AutoBrightnessMax = 100;
            if (AutoBrightnessMax < AutoBrightnessMin) AutoBrightnessMax = AutoBrightnessMin;

            HmiQuad = dict.CfgQuad("display.hmiquad");

            // stationname.<索引>=站名 / messagetext.<编号>=提示文本
            StationNames.Clear();
            MessageTexts.Clear();
            foreach (var pair in dict) {
                if (pair.Key.StartsWith("stationname.", StringComparison.Ordinal)) {
                    if (int.TryParse(pair.Key.Substring("stationname.".Length), out var index)) {
                        StationNames[index] = pair.Value;
                    }
                } else if (pair.Key.StartsWith("messagetext.", StringComparison.Ordinal)) {
                    if (int.TryParse(pair.Key.Substring("messagetext.".Length), out var id)) {
                        MessageTexts[id] = pair.Value;
                    }
                }
            }

            var accelText = "0:3.3";
            dict.Cfg("operation.acceleration", ref accelText);
            Acceleration.Clear();
            foreach (var tokens in accelText.Split(',').Select(t => t.Split(':'))) {
                var speed = int.Parse(tokens[0].Trim());
                var accel = double.Parse(tokens[1].Trim());
                Acceleration.Add(new KeyValuePair<int, double>(speed, accel));
            }
            Acceleration.Sort((a, b) => a.Key.CompareTo(b.Key));
        }

        /// <summary>
        /// 解析 <c>x,y;x,y;x,y;x,y</c> 形式的四边形（左上、右上、右下、左下，面板坐标）。
        /// 解析失败或点数不足时返回 <see langword="null"/>，此时该屏幕不显示。
        /// </summary>
        private static Quad? CfgQuad(this Dictionary<string, string> configDict, string key) {
            if (!configDict.TryGetValue(key, out var raw)) return null;
            if (string.IsNullOrWhiteSpace(raw)) return null;

            var points = new List<System.Numerics.Vector2>();
            foreach (var pair in raw.Split(';')) {
                var xy = pair.Split(',');
                if (xy.Length != 2) return null;
                if (!float.TryParse(xy[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var x)) return null;
                if (!float.TryParse(xy[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var y)) return null;
                points.Add(new System.Numerics.Vector2(x, y));
            }

            if (points.Count != 4) return null;

            var quad = new Quad(points[0], points[1], points[2], points[3]);
            if (!quad.IsConvex() || quad.Width < 1 || quad.Height < 1) return null;
            return quad;
        }

        private static void Cfg(this Dictionary<string, string> configDict, string key, ref int param) {
            if (configDict.ContainsKey(key) && int.TryParse(configDict[key], out var value)) {
                param = value;
            }
        }

        public static bool IsValidDialSpeedMax(int value)
        {
            return Array.IndexOf(DialSpeedMaxOptions, value) >= 0;
        }

        private static int NormalizeDialSpeedMax(int value)
        {
            var best = DialSpeedMaxOptions[0];
            var bestDiff = Math.Abs(value - best);
            for (var i = 1; i < DialSpeedMaxOptions.Length; i++)
            {
                var diff = Math.Abs(value - DialSpeedMaxOptions[i]);
                if (diff >= bestDiff) continue;
                best = DialSpeedMaxOptions[i];
                bestDiff = diff;
            }
            return best;
        }

        private static AtsKeyName CfgAtsKey(this Dictionary<string, string> configDict,
            string key, AtsKeyName fallback)
        {
            if (!configDict.TryGetValue(key, out var raw) || string.IsNullOrWhiteSpace(raw))
                return fallback;
            if (Enum.TryParse(raw.Trim(), true, out AtsKeyName result)
                && Enum.IsDefined(typeof(AtsKeyName), result))
            {
                return result;
            }
            return fallback;
        }
    }
}
