using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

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
        /// <summary>RM / RMR 警告限值相对 EB 干预限值的下调量（km/h）。</summary>
        public static double CsmWarningOffset = 2.5;
        /// <summary>openETCS / ETCS 固定速度裕量参数：警告与紧急制动干预。</summary>
        public static double VWarningMin = 110;
        public static double VWarningMax = 210;
        public static double DvWarningMin = 4;
        public static double DvWarningMax = 5;
        public static double VEbiMin = 110;
        public static double VEbiMax = 210;
        public static double DvEbiMin = 7.5;
        public static double DvEbiMax = 15;
        public static double MaxServiceDeceleration = -4;
        /// <summary>
        /// ATO 使用的扩展制动档位数。对应车辆 PressureRates 中非常制动档之后追加的档位数量；
        /// 0 表示只使用常规常用制动档位。
        /// </summary>
        public static int ExtendedBrakeNotches = 0;
        /// <summary>
        /// 可选的制动压力比例回退值。仅在无法从 BVE 车辆读取 PressureRates 时使用；
        /// 填写时必须与车辆 Parameters.txt 的 PressureRates 完全一致（包含非常制动档和扩展档位）。
        /// </summary>
        public static double[] BrakePressureRates = null;
        /// <summary>
        /// ATO 使用的扩展牵引档位数（车辆功率性能表的档位总数）。
        /// 0 表示只使用手动 PowerNotchCount；大于手动档位数且车辆提供更多功率曲线时启用扩展牵引。
        /// </summary>
        public static int ExtendedPowerNotches = 0;
        /// <summary>
        /// 手动牵引档位到 ATS 输出档位的映射（按手动 P1..PN 顺序排列）。
        /// 扩展牵引启用时用于把手动档位映射到扩展功率曲线，保持手动驾驶牵引力。
        /// </summary>
        public static int[] PowerNotchTranslation = new int[0];
        public static List<KeyValuePair<int, double>> Acceleration = new List<KeyValuePair<int, double>>();

        // ───────────────────────────── ATO 控制调参（[ato]） ─────────────────────────────
        /// <summary>推荐速度变化率前馈的一阶低通时间常数 [s]。</summary>
        public static double AtoFeedforwardSeconds = 2.0;
        /// <summary>速度误差反馈时间常数 [s]；越小跟随越紧，过大/过小都可能引起振荡。</summary>
        public static double AtoSpeedResponseSeconds = 1.6;
        /// <summary>ATO 档位重算最小间隔 [ms]。</summary>
        public static int AtoNotchUpdateIntervalMs = 120;
        /// <summary>牵引/制动方向判定死区 [km/h/s]。</summary>
        public static double AtoAccelerationDeadband = 0.12;
        /// <summary>从牵引转制动、从制动转牵引时的反向阈值 [km/h/s]。</summary>
        public static double AtoDirectionSwitchThreshold = 0.40;
        /// <summary>控制目标上升时的一阶低通时间常数 [s]。</summary>
        public static double AtoControlTargetRiseSeconds = 1.2;
        /// <summary>控制目标下降时的一阶低通时间常数 [s]；用于消除约 0.6s 刷新造成的台阶锯齿。</summary>
        public static double AtoControlTargetFallSeconds = 0.2;
        /// <summary>推荐目标在单次更新中下降超过该值 [km/h] 时立即跟随，避免进站/限速突降滞后。</summary>
        public static double AtoControlTargetDropBand = 2.0;
        /// <summary>是否启用节能惰行：到速/目标稳定后尽量回 0 档，速度低于目标一定带宽后再牵引。</summary>
        public static bool AtoCoasting = true;
        /// <summary>进入惰行时允许低于目标速度的带宽 [km/h]。</summary>
        public static double AtoCoastEnterBand = 0.5;
        /// <summary>惰行中速度低于目标超过该带宽 [km/h] 时重新牵引。</summary>
        public static double AtoCoastBand = 2.0;
        /// <summary>推荐速度下降速率超过该值 [km/h/s] 时禁止进入/立即退出惰行（进站/限速曲线中保持正常跟踪）；上升或平稳不限制；0 表示仅在不下降时允许。</summary>
        public static double AtoCoastMaxReferenceRate = 0.2;
        /// <summary>车站停车保护的前视反应时间 [s]；仅在距停车点大于 2m 时计入。</summary>
        public static double AtoStopLookaheadSeconds = 0.10;
        /// <summary>车站停车保护保留的停车余量 [m]；默认 0，名义曲线不会触发；增大后保护更早介入。</summary>
        public static double AtoStopMarginMeters = 0.0;
        /// <summary>需要施加停车保护时，所需减速度超过最大常用制动该比例 [0..1] 才介入；介入时绕过舒适性滤波器直接输出最大常用制动。</summary>
        public static double AtoStopGuardRatio = 0.90;
        /// <summary>ATO 目标加速度变化率限制 [km/h/s²]；0 表示关闭，建议 1~3。</summary>
        public static double AtoAccelerationSlewRate = 2.0;
        /// <summary>制动档位滞回：当前档位压力率与目标压力率之差不超过该比例（占最大常用制动压力）时保持当前档位。</summary>
        public static double AtoBrakeNotchHysteresis = 0.05;
        /// <summary>制动档位最短保持时间 [ms]；仅抑制制动档位向更轻制动档的减档（降到 0 档不限制），增档不受限制。</summary>
        public static int AtoBrakeNotchMinHoldMs = 250;
        /// <summary>扩展制动档位每次最多增档数（配合扩展制动细档逐级施加）。</summary>
        public static int AtoBrakeNotchStepUp = 3;
        /// <summary>扩展制动档位每次最多减档数。</summary>
        public static int AtoBrakeNotchStepDown = 2;

        public static double ReverseStepDistance = 5;

        /// <summary>RMR 模式速度限制（km/h）。</summary>
        public static double RMRSpeed = 5;
        /// <summary>BM 选择框自动关闭的超时时间（秒，0 表示不超时）。</summary>
        public static double BMSelectTimeout = 10;
        /// <summary>ATC 初始化测试从“进行中”到“成功”的最短等待秒数。</summary>
        public static double AtcInitSeconds = 5;
        /// <summary>按下 ATC 重启系统键后等待多少秒开始重启（默认 5 秒）。</summary>
        public static double AtcRestartDelaySeconds = 5;
        /// <summary>ATC 重启离线持续时间（秒，默认 40 秒）；结束后 DMI 自动回屏保。</summary>
        public static double AtcRestartDurationSeconds = 40;
        public static double DoorEnableWindow = 1;
        /// <summary>车门打开后至少等待该秒数，才允许请求关门或显示关门请求图标（最小 5 秒）。</summary>
        public static double DoorCloseRequestDelaySeconds = 5;
        /// <summary>自动开门在列车停稳后等待的毫秒数。</summary>
        public static double AutoDoorOpenDelayMs = 1000;
        /// <summary>
        /// 发车倒计时剩余不超过该秒数时即显示“允许发车”并播放发车音；
        /// 0 表示仅在计划发车时刻到达后显示。范围 0..300。
        /// </summary>
        public static double DepartureAllowLeadSeconds = 5;

        public static double RMSpeed = 25;


        public static double BMSafetyDistance = 20;
        public static double StationStartDistance = 100;
        public static double StationEndDistance = 5;
        /// <summary>ATB 有效图标/按钮/激活允许的最大速度 [km/h]。</summary>
        public static double AtbValidSpeed = 25;
        /// <summary>目标速度/距离条按距离显示的最大距离 [m]。</summary>
        public static double TargetSpeedShowDistance = 1000;
        /// <summary>玩家列车长度 [m]；不使用 BVE 车辆长度，0 时按 160m 兜底。</summary>
        public static double TrainLength = 160;



        // ───────────────────────────── 屏幕渲染 ─────────────────────────────

        /// <summary>DMI 逻辑分辨率固定为 1024×768（4:3）。</summary>
        public const int HmiWidth = 1024;
        public const int HmiHeight = 768;

        /// <summary>DMI 汉字字体（默认黑体 SimHei）。</summary>
        public static string DmiFont = "SimHei";

        /// <summary>DMI 数字/ASCII 字体（默认 Arial）。</summary>
        public static string DmiNumberFont = "Arial";

        /// <summary>DMI 在驾驶台面板上的四边形，未配置时不显示。</summary>
        public static Quad? HmiQuad = null;
        /// <summary>是否启用独立外置 DMI 窗口（鼠标点击同样可操作 DMI）。</summary>
        public static bool ExternalWindow = false;
        /// <summary>外置 DMI 窗口是否置顶。</summary>
        public static bool ExternalWindowTopMost = false;

        /// <summary>RM 按钮点亮：距移动授权终点小于该值（米）。</summary>
        public static double RMButtonDistance = 200;

        /// <summary>车辆面板指示灯索引：RM 按钮灯 / ATO 启动灯 / CBTC 指示灯 / ATB 按钮灯；-1 表示不输出。</summary>
        public static int PanelRM = 29;
        public static int PanelATO = 40;
        public static int PanelCBTC = 28;
        public static int PanelATB = 30;
        /// <summary>门模式开关原版面板输出；-1 表示不输出。</summary>
        public static int PanelDoorMode = -1;
        /// <summary>ATC 重启按钮/状态指示灯面板输出索引；-1 不输出。</summary>
        public static int PanelAtcRestart = -1;
        /// <summary>ATC 旁路按钮/状态指示灯面板输出索引；-1 不输出。</summary>
        public static int PanelAtcBypass = -1;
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
        /// <summary>ATO 单按键触发（true 时只使用 AtoKey1，不要求同时按 AtoKey2）。</summary>
        public static bool AtoSingleKey = false;
        /// <summary>ATS 按键绑定：RM 按钮。</summary>
        public static AtsKeyName RmKey = AtsKeyName.A2;
        /// <summary>ATS 按键绑定：BM 选择按钮。</summary>
        public static AtsKeyName BmKey = AtsKeyName.B2;
        /// <summary>ATS 按键绑定：车门模式循环切换。</summary>
        public static AtsKeyName DoorModeKey = AtsKeyName.C1;
        /// <summary>ATS 按键绑定：ATB 按钮。</summary>
        public static AtsKeyName AtbKey = AtsKeyName.C2;
        /// <summary>系统键盘按键（Windows Forms Keys，不占用 BVE ATS 键）：ATC 重启。</summary>
        public static Keys AtcRestartKey = Keys.F9;
        /// <summary>系统键盘按键（Windows Forms Keys，不占用 BVE ATS 键）：ATC 旁路切换。</summary>
        public static Keys AtcBypassKey = Keys.F10;

        /// <summary>BVE ATS 原版声音数组索引：按钮按下 / 抬起共用；-1 表示不输出。</summary>
        public static int SoundButtonPress = 16;
        public static int SoundButtonRelease = 17;
        /// <summary>车门模式切换开关音效索引；-1 表示不输出。</summary>
        public static int SoundDoorModeToggle = 20;

        /// <summary>是否启用游戏内画面点击（触控）。</summary>
        public static bool TouchEnabled = true;

        /// <summary>是否显示触控测试的鼠标准星/焦点标记（不影响点击本身）。</summary>
        public static bool ShowTouchCursor = false;

        /// <summary>DMI 刷新的最小间隔（毫秒）。</summary>
        public static int RenderInterval = 200;

        /// <summary>驾驶室未激活时，点按 DMI 后显示正常 OFF 页面的秒数。</summary>
        public static int CabOffWakeSeconds = 10;

        /// <summary>驾驶室未激活待机画面显示的三位软件版本号。</summary>
        public static string SoftwareVersion = "716";

        /// <summary>待机画面软件版本文字的随机移动间隔（秒，0 表示不移动）。</summary>
        public static double SoftwareVersionMoveSeconds = 5;

        /// <summary>进入场景时的默认亮度/音量百分比（10~100）。</summary>
        public static int DefaultBrightness = 40;
        public static int DefaultVolume = 40;

        /// <summary>自动亮度夜晚/白天映射到的最低、最高亮度百分比（10~100）。</summary>
        public static int AutoBrightnessMin = 10;
        public static int AutoBrightnessMax = 100;

        /// <summary>是否把诊断日志写到插件目录下的 urbalis888-plugin.log。</summary>
        public static bool LogFile = false;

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
            dict.Cfg("operation.extendedbrakenotches", ref ExtendedBrakeNotches);
            if (ExtendedBrakeNotches < 0) ExtendedBrakeNotches = 0;
            var pressureRatesText = "";
            dict.Cfg("operation.brakepressurerates", ref pressureRatesText);
            BrakePressureRates = ParsePressureRates(pressureRatesText);
            dict.Cfg("operation.extendedpowernotches", ref ExtendedPowerNotches);
            if (ExtendedPowerNotches < 0) ExtendedPowerNotches = 0;
            var powerTranslationText = "";
            dict.Cfg("operation.powernotchtranslation", ref powerTranslationText);
            PowerNotchTranslation = ParsePowerNotchTranslation(powerTranslationText);
            dict.Cfg("operation.ebpatterndeceleration", ref EbPatternDeceleration);
            dict.Cfg("operation.tractioncutofftime", ref TractionCutoffTime);
            dict.Cfg("operation.reactiontime", ref ReactionTime);
            dict.Cfg("operation.csmwarningoffset", ref CsmWarningOffset);
            dict.Cfg("operation.vwarningmin", ref VWarningMin);
            dict.Cfg("operation.vwarningmax", ref VWarningMax);
            dict.Cfg("operation.dvwarningmin", ref DvWarningMin);
            dict.Cfg("operation.dvwarningmax", ref DvWarningMax);
            dict.Cfg("operation.vebimin", ref VEbiMin);
            dict.Cfg("operation.vebimax", ref VEbiMax);
            dict.Cfg("operation.dvebimin", ref DvEbiMin);
            dict.Cfg("operation.dvebimax", ref DvEbiMax);

            dict.Cfg("operation.reversestepdistance", ref ReverseStepDistance);
            dict.Cfg("operation.rmrspeed", ref RMRSpeed);
            dict.Cfg("operation.bmselecttimeout", ref BMSelectTimeout);
            dict.Cfg("operation.atcinitseconds", ref AtcInitSeconds);
            if (AtcInitSeconds < 0) AtcInitSeconds = 0;
            dict.Cfg("operation.atcrestartdelay", ref AtcRestartDelaySeconds);
            if (AtcRestartDelaySeconds < 0) AtcRestartDelaySeconds = 0;
            if (AtcRestartDelaySeconds > 3600) AtcRestartDelaySeconds = 3600;
            dict.Cfg("operation.atcrestartduration", ref AtcRestartDurationSeconds);
            if (AtcRestartDurationSeconds < 0) AtcRestartDurationSeconds = 0;
            if (AtcRestartDurationSeconds > 3600) AtcRestartDurationSeconds = 3600;
            dict.Cfg("operation.doorcloserequestdelay", ref DoorCloseRequestDelaySeconds);
            if (DoorCloseRequestDelaySeconds < 5) DoorCloseRequestDelaySeconds = 5;
            dict.Cfg("operation.autodooropendelay", ref AutoDoorOpenDelayMs);
            if (AutoDoorOpenDelayMs < 0) AutoDoorOpenDelayMs = 0;
            dict.Cfg("operation.departureallowleadseconds", ref DepartureAllowLeadSeconds);
            if (DepartureAllowLeadSeconds < 0) DepartureAllowLeadSeconds = 0;
            if (DepartureAllowLeadSeconds > 300) DepartureAllowLeadSeconds = 300;
            dict.Cfg("safety.doorenablewindow", ref DoorEnableWindow);

            dict.Cfg("operation.rmspeed", ref RMSpeed);

            dict.Cfg("safety.stationstartdistance", ref StationStartDistance);
            dict.Cfg("safety.stationenddistance", ref StationEndDistance);
            dict.Cfg("safety.atbvalidspeed", ref AtbValidSpeed);
            if (AtbValidSpeed < 0) AtbValidSpeed = 0;
            dict.Cfg("safety.targetspeedshowdistance", ref TargetSpeedShowDistance);

            dict.Cfg("safety.trainlength", ref TrainLength);

            dict.Cfg("safety.bmsafetydistance", ref BMSafetyDistance);

            dict.Cfg("display.dmifont", ref DmiFont);
            dict.Cfg("display.dminumericfont", ref DmiNumberFont);
            dict.Cfg("display.dialspeedmax", ref DialSpeedMax);
            if (!IsValidDialSpeedMax(DialSpeedMax))
            {
                DialSpeedMax = NormalizeDialSpeedMax(DialSpeedMax);
            }
            dict.Cfg("display.showkmh", ref ShowKmh);
            dict.Cfg("safety.rmbuttondistance", ref RMButtonDistance);
            dict.Cfg("display.touch", ref TouchEnabled);
            dict.Cfg("display.touchcursor", ref ShowTouchCursor);
            dict.Cfg("display.renderinterval", ref RenderInterval);
            dict.Cfg("display.caboffwakeseconds", ref CabOffWakeSeconds);
            if (CabOffWakeSeconds < 0) CabOffWakeSeconds = 0;
            if (CabOffWakeSeconds > 3600) CabOffWakeSeconds = 3600;
            dict.Cfg("display.softwareversion", ref SoftwareVersion);
            dict.Cfg("display.softwareversionmoveinterval", ref SoftwareVersionMoveSeconds);
            if (SoftwareVersionMoveSeconds < 0) SoftwareVersionMoveSeconds = 0;
            dict.Cfg("display.defaultbrightness", ref DefaultBrightness);
            dict.Cfg("display.defaultvolume", ref DefaultVolume);
            dict.Cfg("display.autobrightnessmin", ref AutoBrightnessMin);
            dict.Cfg("display.autobrightnessmax", ref AutoBrightnessMax);
            dict.Cfg("general.logfile", ref LogFile);
            dict.Cfg("panel.rm", ref PanelRM);
            dict.Cfg("panel.ato", ref PanelATO);
            dict.Cfg("panel.cbtc", ref PanelCBTC);
        dict.Cfg("panel.atb", ref PanelATB);
        dict.Cfg("panel.doormode", ref PanelDoorMode);
        dict.Cfg("panel.atcrestart", ref PanelAtcRestart);
        dict.Cfg("panel.atcbypass", ref PanelAtcBypass);
            AtoKey1 = dict.CfgAtsKey("keys.ato1", AtsKeyName.A1);
            AtoKey2 = dict.CfgAtsKey("keys.ato2", AtsKeyName.B1);
            var atoMode = "dual";
            dict.Cfg("keys.ato_mode", ref atoMode);
            atoMode = atoMode.Trim().ToLowerInvariant();
            AtoSingleKey = atoMode == "single" || atoMode == "singlekey"
                           || atoMode == "1" || atoMode == "true";
            RmKey = dict.CfgAtsKey("keys.rm", AtsKeyName.A2);
            BmKey = dict.CfgAtsKey("keys.bm", AtsKeyName.B2);
            DoorModeKey = dict.CfgAtsKey("keys.doormode", AtsKeyName.C1);
            AtbKey = dict.CfgAtsKey("keys.atb", AtsKeyName.C2);
            AtcRestartKey = dict.CfgSystemKey("keys.atcrestart", Keys.F9);
            AtcBypassKey = dict.CfgSystemKey("keys.atcbypass", Keys.F10);
            dict.Cfg("sounds.buttonpress", ref SoundButtonPress);
            dict.Cfg("sounds.buttonrelease", ref SoundButtonRelease);
            dict.Cfg("sounds.doormodetoggle", ref SoundDoorModeToggle);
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
            dict.Cfg("display.externalwindow", ref ExternalWindow);
            dict.Cfg("display.externalwindowtopmost", ref ExternalWindowTopMost);

            var accelText = "0:3.3";
            dict.Cfg("operation.acceleration", ref accelText);
            Acceleration.Clear();
            foreach (var tokens in accelText.Split(',').Select(t => t.Split(':'))) {
                var speed = int.Parse(tokens[0].Trim());
                var accel = double.Parse(tokens[1].Trim());
                Acceleration.Add(new KeyValuePair<int, double>(speed, accel));
            }
            Acceleration.Sort((a, b) => a.Key.CompareTo(b.Key));

            // ───────────── ATO 控制调参（[ato] 段；默认值针对节能惰行与停车平滑，可按需调整） ─────────────
            dict.Cfg("ato.feedforwardseconds", ref AtoFeedforwardSeconds);
            AtoFeedforwardSeconds = Clamp(AtoFeedforwardSeconds, 0.05, 10.0);
            dict.Cfg("ato.speedresponseseconds", ref AtoSpeedResponseSeconds);
            AtoSpeedResponseSeconds = Clamp(AtoSpeedResponseSeconds, 0.2, 10.0);
            dict.Cfg("ato.notchupdateintervalms", ref AtoNotchUpdateIntervalMs);
            if (AtoNotchUpdateIntervalMs < 16) AtoNotchUpdateIntervalMs = 16;
            if (AtoNotchUpdateIntervalMs > 1000) AtoNotchUpdateIntervalMs = 1000;
            dict.Cfg("ato.accelerationdeadband", ref AtoAccelerationDeadband);
            AtoAccelerationDeadband = Clamp(AtoAccelerationDeadband, 0.0, 2.0);
            dict.Cfg("ato.directionswitchthreshold", ref AtoDirectionSwitchThreshold);
            AtoDirectionSwitchThreshold = Clamp(AtoDirectionSwitchThreshold, 0.0, 2.0);
            if (AtoDirectionSwitchThreshold < AtoAccelerationDeadband)
                AtoDirectionSwitchThreshold = AtoAccelerationDeadband;
            dict.Cfg("ato.controltargetriseseconds", ref AtoControlTargetRiseSeconds);
            AtoControlTargetRiseSeconds = Clamp(AtoControlTargetRiseSeconds, 0.05, 10.0);
            dict.Cfg("ato.controltargetfallseconds", ref AtoControlTargetFallSeconds);
            AtoControlTargetFallSeconds = Clamp(AtoControlTargetFallSeconds, 0.05, 10.0);
            dict.Cfg("ato.controltargetdropband", ref AtoControlTargetDropBand);
            AtoControlTargetDropBand = Clamp(AtoControlTargetDropBand, 0.1, 20.0);
            dict.Cfg("ato.coasting", ref AtoCoasting);
            dict.Cfg("ato.coastenterband", ref AtoCoastEnterBand);
            AtoCoastEnterBand = Clamp(AtoCoastEnterBand, 0.0, 5.0);
            dict.Cfg("ato.coastband", ref AtoCoastBand);
            AtoCoastBand = Clamp(AtoCoastBand, 0.1, 20.0);
            if (AtoCoastBand <= AtoCoastEnterBand) AtoCoastBand = AtoCoastEnterBand + 0.1;
            dict.Cfg("ato.coastmaxreferencerate", ref AtoCoastMaxReferenceRate);
            AtoCoastMaxReferenceRate = Clamp(AtoCoastMaxReferenceRate, 0.0, 5.0);
            dict.Cfg("ato.stoplookaheadseconds", ref AtoStopLookaheadSeconds);
            AtoStopLookaheadSeconds = Clamp(AtoStopLookaheadSeconds, 0.0, 1.0);
            dict.Cfg("ato.stopmarginmeters", ref AtoStopMarginMeters);
            AtoStopMarginMeters = Clamp(AtoStopMarginMeters, 0.0, 1.0);
            dict.Cfg("ato.stopguardratio", ref AtoStopGuardRatio);
            AtoStopGuardRatio = Clamp(AtoStopGuardRatio, 0.3, 1.0);
            dict.Cfg("ato.accelslewrate", ref AtoAccelerationSlewRate);
            AtoAccelerationSlewRate = Clamp(AtoAccelerationSlewRate, 0.0, 50.0);
            dict.Cfg("ato.brakenotchhysteresis", ref AtoBrakeNotchHysteresis);
            AtoBrakeNotchHysteresis = Clamp(AtoBrakeNotchHysteresis, 0.0, 0.5);
            dict.Cfg("ato.brakenotchminholdms", ref AtoBrakeNotchMinHoldMs);
            if (AtoBrakeNotchMinHoldMs < 0) AtoBrakeNotchMinHoldMs = 0;
            if (AtoBrakeNotchMinHoldMs > 2000) AtoBrakeNotchMinHoldMs = 2000;
            dict.Cfg("ato.brakenotchstepup", ref AtoBrakeNotchStepUp);
            if (AtoBrakeNotchStepUp < 1) AtoBrakeNotchStepUp = 1;
            if (AtoBrakeNotchStepUp > 62) AtoBrakeNotchStepUp = 62;
            dict.Cfg("ato.brakenotchstepdown", ref AtoBrakeNotchStepDown);
            if (AtoBrakeNotchStepDown < 1) AtoBrakeNotchStepDown = 1;
            if (AtoBrakeNotchStepDown > 62) AtoBrakeNotchStepDown = 62;
        }

        private static double Clamp(double value, double min, double max) {
            if (double.IsNaN(value)) return min;
            if (value < min) return min;
            if (value > max) return max;
            return value;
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

        /// <summary>
        /// 解析逗号分隔的 PressureRates 回退值。留空、格式错误、首项不是 0 或包含负数/非有限值时
        /// 返回 <see langword="null"/>，此时 ATO 仅使用 BVE 车辆读取的 PressureRates。
        /// </summary>
        private static double[] ParsePressureRates(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            var values = new List<double>();
            foreach (var token in text.Split(new[] { ',', ';', ' ', '\t' },
                         StringSplitOptions.RemoveEmptyEntries))
            {
                if (!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture,
                        out var value)
                    || double.IsNaN(value) || double.IsInfinity(value) || value < 0)
                {
                    return null;
                }
                values.Add(value);
            }
            if (values.Count < 2 || Math.Abs(values[0]) > 1e-9) return null;
            return values.ToArray();
        }

        /// <summary>
        /// 解析手动牵引档位到扩展档位的映射。空字符串或格式错误/非严格递增时返回空数组，
        /// 此时手动牵引档位不做转换。
        /// </summary>
        private static int[] ParsePowerNotchTranslation(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return new int[0];
            var values = new List<int>();
            foreach (var token in text.Split(new[] { ',', ';', ' ', '\t' },
                         StringSplitOptions.RemoveEmptyEntries))
            {
                if (!int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture,
                        out var value)
                    || value <= 0)
                {
                    return new int[0];
                }
                if (values.Count > 0 && value <= values[values.Count - 1]) return new int[0];
                values.Add(value);
            }
            return values.ToArray();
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

        /// <summary>
        /// 解析系统键盘按键（Windows Forms Keys 名称，如 F9、F10、D1、Oem...）。
        /// 与 BVE ATS 键（A1/B1/C1 等）无关，不占用 ATS 键位。
        /// </summary>
        private static Keys CfgSystemKey(this Dictionary<string, string> configDict,
            string key, Keys fallback)
        {
            if (!configDict.TryGetValue(key, out var raw) || string.IsNullOrWhiteSpace(raw))
                return fallback;
            if (Enum.TryParse(raw.Trim(), true, out Keys result))
                return result;
            return fallback;
        }
    }
}
