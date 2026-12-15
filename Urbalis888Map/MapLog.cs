using System;
using System.IO;

namespace Urbalis888.Map
{
    internal static class MapLog
    {
        private static readonly object SyncRoot = new object();

        public static void Reset()
        {
            try
            {
                lock (SyncRoot)
                {
                    File.WriteAllText(
                        Path.Combine(MapConfig.PluginDir, "urbalis888-map.log"),
                        "=== Urbalis 888 map log " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " ==="
                        + Environment.NewLine);
                }
            }
            catch
            {
                // 日志失败不影响运行
            }
        }

        public static void Write(string message)
        {
            try
            {
                lock (SyncRoot)
                {
                    File.AppendAllText(
                        Path.Combine(MapConfig.PluginDir, "urbalis888-map.log"),
                        DateTime.Now.ToString("HH:mm:ss.fff ") + message + Environment.NewLine);
                }
            }
            catch
            {
                // 日志失败不影响运行
            }
        }
    }
}
