using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Urbalis888.VehicleExample
{
    internal sealed class ExampleConfig
    {
        public bool ShowDebug = true;
        public bool LogFile = true;

        public Keys KeySwitch = Keys.K;
        public Keys DoorBypass = Keys.B;
        public Keys LeftOpen = Keys.E;
        public Keys LeftClose = Keys.R;
        public Keys RightOpen = Keys.O;
        public Keys RightClose = Keys.I;

        public bool InitialKeyOn = false;
        public bool InitialBypass = false;
        public string[] AllowedBrakeNotches = { "emergency", "coast" };
        public double MaxDoorOpenSpeedKmh = 0.5;

        public static ExampleConfig Load()
        {
            var config = new ExampleConfig();
            var path = Path.Combine(
                Path.GetDirectoryName(typeof(ExampleConfig).Assembly.Location) ?? string.Empty,
                "Urbalis888VehicleExample.ini");
            if (!File.Exists(path)) return config;

            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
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

                var separator = line.IndexOf('=');
                if (separator <= 0) continue;
                var key = line.Substring(0, separator).Trim();
                var value = line.Substring(separator + 1).Trim();
                values[section.Length == 0 ? key : section + "." + key] = value;
            }

            config.ShowDebug = GetBool(values, "general.showdebug", config.ShowDebug);
            config.LogFile = GetBool(values, "general.logfile", config.LogFile);
            config.KeySwitch = GetKey(values, "keys.key_switch", config.KeySwitch);
            config.DoorBypass = GetKey(values, "keys.door_bypass", config.DoorBypass);
            config.LeftOpen = GetKey(values, "keys.left_open", config.LeftOpen);
            config.LeftClose = GetKey(values, "keys.left_close", config.LeftClose);
            config.RightOpen = GetKey(values, "keys.right_open", config.RightOpen);
            config.RightClose = GetKey(values, "keys.right_close", config.RightClose);
            config.InitialKeyOn = GetBool(values, "key_switch.initial_on", config.InitialKeyOn);
            config.InitialBypass = GetBool(values, "doors.initial_bypass", config.InitialBypass);
            config.MaxDoorOpenSpeedKmh = GetDouble(values, "doors.max_open_speed_kmh", config.MaxDoorOpenSpeedKmh);
            if (values.TryGetValue("key_switch.allowed_brakes", out var brakeText))
            {
                var parts = brakeText.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
                var list = new List<string>();
                foreach (var part in parts)
                {
                    var token = part.Trim();
                    if (token.Length > 0) list.Add(token);
                }
                if (list.Count > 0) config.AllowedBrakeNotches = list.ToArray();
            }

            return config;
        }

        private static bool GetBool(Dictionary<string, string> values, string key, bool fallback)
        {
            if (!values.TryGetValue(key, out var raw)) return fallback;
            var text = raw.Trim().ToLowerInvariant();
            if (text == "true" || text == "1" || text == "on") return true;
            if (text == "false" || text == "0" || text == "off") return false;
            return fallback;
        }

        private static Keys GetKey(Dictionary<string, string> values, string key, Keys fallback)
        {
            if (!values.TryGetValue(key, out var raw)) return fallback;
            return Enum.TryParse(raw.Trim(), true, out Keys parsed) ? parsed : fallback;
        }

        private static double GetDouble(Dictionary<string, string> values, string key, double fallback)
        {
            if (!values.TryGetValue(key, out var raw)) return fallback;
            return double.TryParse(raw.Trim(), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : fallback;
        }
    }
}
