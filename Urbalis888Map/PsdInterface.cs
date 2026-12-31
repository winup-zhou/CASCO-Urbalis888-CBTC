namespace Urbalis888.Map
{
    /// <summary>
    /// 轨旁插件向其他插件提供的站台门（PSD）状态只读接口。
    /// 状态由当前玩家所在车站的轨旁模拟结果更新。
    /// </summary>
    public static class PsdInterface
    {
        /// <summary>当前车站是否配置了站台门；虚拟站台始终为 false。</summary>
        public static bool HasPlatformDoors { get; private set; }

        /// <summary>当前站台门是否处于打开状态。</summary>
        public static bool IsOpen { get; private set; }

        /// <summary>站台门是否正在执行打开或关闭动作（延迟等待期间为 false）。</summary>
        public static bool IsMoving { get; private set; }

        /// <summary>轨旁模拟的站台门目标状态。</summary>
        public static bool TargetOpen { get; private set; }

        /// <summary>当前站台门状态是否尚未取得反馈。</summary>
        public static bool StatusUnknown { get; private set; }

        /// <summary>当前车站是否配置了站台门且已确认完全关闭。</summary>
        public static bool IsClosed => HasPlatformDoors && !IsOpen && !StatusUnknown;

        /// <summary>当前状态对应的车站 ID；没有车站时为 0。</summary>
        public static int StationId { get; private set; }

        internal static void Update(int stationId, bool hasPlatformDoors, bool isOpen,
            bool targetOpen, bool statusUnknown, bool isMoving)
        {
            StationId = stationId;
            HasPlatformDoors = hasPlatformDoors;
            IsOpen = hasPlatformDoors && isOpen;
            TargetOpen = hasPlatformDoors && targetOpen;
            StatusUnknown = hasPlatformDoors && statusUnknown;
            IsMoving = hasPlatformDoors && isMoving;
        }

        internal static void Reset()
        {
            StationId = 0;
            HasPlatformDoors = false;
            IsOpen = false;
            TargetOpen = false;
            StatusUnknown = false;
            IsMoving = false;
        }
    }
}
