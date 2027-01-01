namespace Urbalis888
{
    /// <summary>
    /// Urbalis 车辆插件与车辆侧插件之间的进程内接口。
    /// 车辆侧插件引用同一个 CASCO_Urbalis888_Ats.dll 并读写此静态类；
    /// 未加载车辆侧插件时，输入默认保持安全值（钥匙打开、无门使能旁路）。
    /// </summary>
    public static class VehicleInterface
    {
        // ───────────────────────── 车辆侧插件 → Urbalis ─────────────────────────

        /// <summary>车辆钥匙开关是否打开。默认 true（未安装车辆侧插件时保持原行为）。</summary>
        public static bool KeySwitchOn { get; set; } = true;

        /// <summary>门使能旁路开关是否激活。激活时车辆侧可无视 Urbalis 门使能直接开门。</summary>
        public static bool DoorEnableBypass { get; set; }

        /// <summary>车辆侧紧急制动请求。Urbalis 仅据此显示 EB 图标并播放原有 EB 提示音；实际制动由车辆侧插件输出。</summary>
        public static bool EmergencyBrakeRequest { get; set; }

        /// <summary>
        /// 车辆制动力减小反馈（车辆侧 → Urbalis）。true 时 DMI C4 区显示“制动力减小”图标；
        /// false 或没有车辆侧插件反馈时不显示（按制动力正常处理）。
        /// </summary>
        public static bool BrakeForceReduced { get; set; }

        /// <summary>
        /// 是否屏蔽 Urbalis 对 BVE <c>AtsHandles</c> 的写入，用于新旧信号系统转换时让出最终手柄输出权。
        /// 置 true 后 Urbalis 仍继续计算内部状态，DMI、面板输出和本接口的输出也照常更新，
        /// 但不会写 <c>AtsHandles</c>（牵引、制动、换向、定速）；不会重置面板或内部状态。
        /// 置回 false 后下一次 Tick 恢复写入。本属性由取得/交还输出权的系统选择逻辑负责切换。
        /// </summary>
        public static bool AtsOutputSuppressed { get; set; }

        // ───────────────────────── Urbalis → 车辆侧插件 ─────────────────────────

        /// <summary>左侧车门使能。</summary>
        public static bool DoorEnableLeft { get; internal set; }

        /// <summary>右侧车门使能。</summary>
        public static bool DoorEnableRight { get; internal set; }

        /// <summary>
        /// 自动开门模式下的左侧开门触发（电平信号）。
        /// 车辆侧应在 false→true 上升沿执行一次开门。
        /// </summary>
        public static bool AutomaticDoorOpenLeft { get; internal set; }

        /// <summary>
        /// 自动开门模式下的右侧开门触发（电平信号）。
        /// 车辆侧应在 false→true 上升沿执行一次开门。
        /// </summary>
        public static bool AutomaticDoorOpenRight { get; internal set; }

        /// <summary>
        /// AA 自动开关门模式下，到达请求关门时间后的左侧关门触发（电平信号）。
        /// 车辆侧应在 false→true 上升沿执行一次关门。
        /// </summary>
        public static bool AutomaticDoorCloseLeft { get; internal set; }

        /// <summary>
        /// AA 自动开关门模式下，到达请求关门时间后的右侧关门触发（电平信号）。
        /// 车辆侧应在 false→true 上升沿执行一次关门。
        /// </summary>
        public static bool AutomaticDoorCloseRight { get; internal set; }

        /// <summary>
        /// ATO 是否有效：驾驶模式为 AM 且无 ATP 紧急制动/ATB 到达 EB 干预。
        /// ATO 停稳后控制脱开、等待下一次 ATO 启动或司机接管期间仍为有效；RM/CM 时为无效。
        /// </summary>
        public static bool ATOValid { get; internal set; }

        /// <summary>
        /// ATO 当前输出牵引级位（0 表示无牵引），直接对应 BVE 牵引档位序号。
        /// 启用扩展牵引档位时可能大于车辆手动 PowerNotchCount；车辆侧插件应直接透传/显示该值，
        /// 不要截断到 PowerNotchCount。
        /// </summary>
        public static int ATOPowerNotch { get; internal set; }

        /// <summary>
        /// ATO 当前输出制动级位（0 表示无制动），直接对应 BVE 制动档位序号：
        /// 1..BrakeNotchCount 为常规常用制动，BrakeNotchCount + 1 为非常制动（ATO 不会输出）；
        /// 启用扩展制动档位时，BrakeNotchCount + 2 起为车辆 PressureRates 中定义的扩展档位，
        /// 可能大于车辆手动制动档位数。车辆侧插件应直接透传/显示该值，
        /// 不要截断到 EmergencyBrakeNotch 或 BrakeNotchCount。
        /// 开门施加制动 / ATO 停稳保持制动期间输出保持制动档位（默认 B4），RM/CM 不输出。
        /// </summary>
        public static int ATOBrakeNotch { get; internal set; }

        /// <summary>ATB 当前已激活；车辆侧在此期间不应再用钥匙退激活联锁覆盖 ATB 的手柄输出。</summary>
        public static bool AtbActive { get; internal set; }

        /// <summary>当前车门模式是否执行自动开门（AM/AA，且当前 CBTC 门控有效）。</summary>
        public static bool AutomaticDoorOpenMode { get; internal set; }

        /// <summary>当前车门模式是否执行自动关门（AA，且当前 CBTC 门控有效）。</summary>
        public static bool AutomaticDoorCloseMode { get; internal set; }

        internal static void ResetOutputs()
        {
            DoorEnableLeft = false;
            DoorEnableRight = false;
            AutomaticDoorOpenLeft = false;
            AutomaticDoorOpenRight = false;
            AutomaticDoorCloseLeft = false;
            AutomaticDoorCloseRight = false;
            ATOValid = false;
            ATOPowerNotch = 0;
            ATOBrakeNotch = 0;
            AtbActive = false;
            AutomaticDoorOpenMode = false;
            AutomaticDoorCloseMode = false;
        }
    }
}
