using System;

namespace Urbalis888
{
    /// <summary>
    /// BVE 的时间是当天的时刻（跨 0 点会回绕）。这里统一处理时刻归一化、
    /// 跨 0 点的时长/剩余时间以及周期性时间窗比较。
    /// </summary>
    internal static class TimeOfDay
    {
        public const int DayMs = 24 * 60 * 60 * 1000;
        public const int HalfDayMs = DayMs / 2;

        public static int Normalize(int milliseconds)
        {
            int value = milliseconds % DayMs;
            return value < 0 ? value + DayMs : value;
        }

        public static int ForwardDelta(int fromMs, int toMs)
        {
            int delta = Normalize(toMs) - Normalize(fromMs);
            return delta < 0 ? delta + DayMs : delta;
        }

        public static int ElapsedMs(int fromMs, int toMs) => ForwardDelta(fromMs, toMs);

        /// <summary>距下一次计划时刻的毫秒数；已过计划时刻时为负数。</summary>
        public static int RemainingMs(int nowMs, int scheduledMs)
        {
            int delta = Normalize(scheduledMs) - Normalize(nowMs);
            if (delta <= -HalfDayMs) delta += DayMs;
            else if (delta > HalfDayMs) delta -= DayMs;
            return delta;
        }

        public static bool IsAtOrAfter(int nowMs, int scheduledMs)
            => RemainingMs(nowMs, scheduledMs) <= 0;

        public static bool IsWithinCyclicWindow(int startMs, int timeMs, int endMs)
        {
            int window = ForwardDelta(startMs, endMs);
            if (window == 0) return Normalize(timeMs) == Normalize(startMs);
            return ForwardDelta(startMs, timeMs) <= window;
        }
    }
}
