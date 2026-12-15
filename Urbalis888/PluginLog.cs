using System;
using System.IO;
using System.Text;

namespace Urbalis888
{
    /// <summary>
        /// 插件诊断日志。排查问题时把 <c>UrbalisConfig.ini</c> 里的 <c>logfile</c> 设为 true，
    /// 日志会写到插件 DLL 同目录的 <c>urbalis888-plugin.log</c>。
    /// </summary>
    internal static class PluginLog
    {
        private static readonly object SyncRoot = new object();
        private static string path;

        public static bool Enabled { get; set; }

        public static string Path
        {
            get
            {
                if (path == null)
                {
                    path = System.IO.Path.Combine(Config.PluginDir, "urbalis888-plugin.log");
                }

                return path;
            }
        }

        public static void Reset()
        {
            if (!Enabled) return;
            try
            {
                File.WriteAllText(Path, "=== Urbalis 888 plugin log " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " ===" +
                                       Environment.NewLine, new UTF8Encoding(false));
            }
            catch
            {
                // 无法写日志时静默
            }
        }

        public static void Write(string message)
        {
            if (!Enabled) return;
            try
            {
                lock (SyncRoot)
                {
                    File.AppendAllText(Path, DateTime.Now.ToString("HH:mm:ss.fff") + "  " + message + Environment.NewLine,
                        new UTF8Encoding(false));
                }
            }
            catch
            {
                // 无法写日志时静默
            }
        }

        public static void Exception(string context, Exception ex)
        {
            if (!Enabled || ex == null) return;
            Write("[" + context + "] " + ex);
        }
    }
}
