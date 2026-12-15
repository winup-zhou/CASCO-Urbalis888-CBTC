using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Urbalis888
{
    /// <summary>
    /// 简单的 UTF-8 INI 读取器。语法与 MetroAts 的 INI 配置一致：
    /// <c>[section]</c> + <c>key = value</c>，支持 <c>;</c>/<c>#</c> 注释。
    /// 读取后按 <c>section.key</c> 展平，便于沿用旧配置代码的键查找方式。
    /// </summary>
    internal sealed class IniConfig
    {
        private readonly Dictionary<string, string> values =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static IniConfig Load(string path)
        {
            var ini = new IniConfig();
            if (!File.Exists(path)) return ini;

            var section = string.Empty;
            foreach (var rawLine in File.ReadLines(path, Encoding.UTF8))
            {
                var line = rawLine.Trim();
                if (line.Length == 0 || line[0] == ';' || line[0] == '#') continue;

                if (line[0] == '[')
                {
                    var end = line.IndexOf(']');
                    if (end <= 1) continue;
                    section = line.Substring(1, end - 1).Trim();
                    continue;
                }

                // 去掉行尾注释；四边形等值中的分号没有前置空格，不会被误删
                var commentIndex = FindInlineComment(line);
                if (commentIndex >= 0) line = line.Substring(0, commentIndex).TrimEnd();
                if (line.Length == 0) continue;

                var separatorIndex = line.IndexOf('=');
                if (separatorIndex <= 0) continue;

                var key = line.Substring(0, separatorIndex).Trim();
                if (key.Length == 0) continue;
                var value = line.Substring(separatorIndex + 1).Trim();
                var fullKey = section.Length == 0
                    ? key.ToLowerInvariant()
                    : (section + "." + key).ToLowerInvariant();
                ini.values[fullKey] = value;
            }

            return ini;
        }

        private static int FindInlineComment(string line)
        {
            for (var i = 1; i < line.Length; i++)
            {
                if ((line[i] != ';' && line[i] != '#') || !char.IsWhiteSpace(line[i - 1])) continue;
                return i;
            }
            return -1;
        }

        public void Flatten(Dictionary<string, string> target)
        {
            foreach (var pair in values)
            {
                target[pair.Key] = pair.Value;
            }
        }
    }
}
