using System.Drawing;

namespace Urbalis888.Display
{
    /// <summary>
    /// DMI 对话框（工号 / 菜单）的共用版面，渲染与命中判定共用同一套坐标。
    /// </summary>
    public static class DmiLayout
    {
        // 右侧区域（表盘右侧 x=440..800）：中间列/右列按参考图定位
        public const float RightColumn1Center = 500f;
        public const float RightColumn2Center = 584f;
        public const float RightColumn3Center = 718f;
        public const float TopDestinationCenter = 615f;

        // 工号对话框面板：内容（显示框/CLEAR/键盘）以 x=626.5 为中心
        public static RectangleF CrewDialogRect => new RectangleF(453, 1, 347, 599);

        // 菜单面板：不覆盖日志区（日志框右边界 450），与工号面板同一区域
        public static RectangleF MenuDialogRect => new RectangleF(453, 1, 347, 599);

        // 主界面按钮区域
        public static RectangleF LogFrameRect => new RectangleF(75, 475, 375, 87);
        public static RectangleF CrewButtonRect => new RectangleF(679, 3, 104, 54);
        public static RectangleF UpButtonRect => new RectangleF(459.5f, 469, 62, 62);
        public static RectangleF DownButtonRect => new RectangleF(459.5f, 536, 62, 62);
        public static RectangleF MenuButtonRectMain => new RectangleF(528, 536, 197, 62);
        public static RectangleF SpeakerButtonRect => new RectangleF(731.5f, 468, 62, 62);
        public static RectangleF BrightnessButtonRect => new RectangleF(731.5f, 536, 62, 62);

        // 亮度 / 音量弹出面板（覆盖右下角按钮区）
        public static RectangleF OverlayPanelRect => new RectangleF(454, 466, 340, 132);
        public static RectangleF OverlayCloseRect => new RectangleF(734, 474, 52, 52);
        public static RectangleF OverlayAutoRect => new RectangleF(673, 474, 52, 52);
        public static RectangleF OverlayMinusRect => new RectangleF(462, 536, 52, 52);
        public static RectangleF OverlayPlusRect => new RectangleF(734, 536, 52, 52);
        public static RectangleF OverlayBarRect => new RectangleF(522, 536, 204, 52);

        public static RectangleF CrewDisplayRect => new RectangleF(519.5f, 70, 214, 62);

        // BM 选择确认框（F.png 布局）
        public static RectangleF BMSelectionRect => new RectangleF(454, 468, 336, 130);
        public static RectangleF BMForceRect => new RectangleF(499, 512, 113, 67);
        public static RectangleF BMNormalRect => new RectangleF(637, 512, 113, 67);

        // CLEAR 与一行三个输入按钮同宽同高
        public static RectangleF CrewClearRect => new RectangleF(519.5f, 146, 214, 62);

        /// <summary>工号键盘按钮（3×4）：7 8 9 / 4 5 6 / 1 2 3 / 取消 0 确认。</summary>
        public static RectangleF CrewKeyRect(int index)
        {
            var row = index / 3;
            var col = index % 3;
            // 与亮度按钮一致的 62×62 方形按钮，间隔 14
            return new RectangleF(519.5f + col * 76, 222 + row * 76, 62, 62);
        }

        public static readonly string[] CrewKeyLabels =
        {
            "7", "8", "9",
            "4", "5", "6",
            "1", "2", "3",
            "X", "0", "OK",
        };

        public static readonly int[] CrewKeyDigits =
        {
            7, 8, 9,
            4, 5, 6,
            1, 2, 3,
            -1, 0, -2,
        };

        public static RectangleF MenuButtonRect(int index, int count)
        {
            // 宽度对齐“下翻+菜单+亮度”三个按钮的总宽，CLOSE 与其同高并处于同一行；
            // 面板中心 626.5，按钮左右各留 6.5
            const float x = 459.5f, width = 334, height = 62;
            if (index == count - 1) return new RectangleF(x, 526, width, height);
            return new RectangleF(x, 90 + index * 72, width, height);
        }

        public static string[] MenuEntries(int page)
        {
            switch (page)
            {
                case 1:
                    return new[] { "英语", "中文", "关闭" };
                case 2:
                    return new[]
                    {
                        "屏幕", "触摸屏测试", "声音测试", "状态",
                        "配置", "网络", "关闭",
                    };
                case 3:
                    return new[] { "校准", "清洁", "关闭" };
                case 4:
                    return new[] { "确认重启", "关闭" };
                case 5:
                    return new[] { "关闭" };
                default:
                    return new[] { "语言", "测试", "状态", "设置", "重启", "关闭" };
            }
        }

        public static string MenuTitle(int page)
        {
            switch (page)
            {
                case 1: return "语言";
                case 2: return "测试";
                case 3: return "设置";
                case 4: return "重启";
                case 5: return "状态";
                default: return "菜单";
            }
        }
    }
}
