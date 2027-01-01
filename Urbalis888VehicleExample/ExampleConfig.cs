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
        /// <summary>系统键盘按键：切换“制动力减小”模拟反馈。</summary>
        public Keys BrakeForceReduce = Keys.G;

        public bool InitialKeyOn = false;
        public bool InitialBypass = false;
        public bool InitialBrakeForceReduced = false;
        public string OffBrake = "emergency";
        /// <summary>换向器切换时制动手柄必须所在的位置；留空沿用 OffBrake。</summary>
        public string ReverserBrake = "";
        public double MaxDoorOpenSpeedKmh = 0.5;
        public int DoorOpenCompleteMs = 3000;

        public int PanelDoorOpenAllowed = 0;
        public int PanelDoorOpen = 1;
        public int PanelDoorClose = 2;
        public int PanelKeySwitch = -1;
        public int PanelDoorBypass = -1;
        public int PanelBrakeForceReduced = -1;

        public int SoundButtonPress = 16;
        public int SoundButtonRelease = 17;
        public int SoundKeyOn = 18;
        public int SoundKeyOff = 19;
        public int SoundBypassToggle = 20;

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
            config.BrakeForceReduce = GetKey(values, "keys.brake_force_reduced", config.BrakeForceReduce);
            config.InitialKeyOn = GetBool(values, "key_switch.initial_on", config.InitialKeyOn);
            config.InitialBypass = GetBool(values, "doors.initial_bypass", config.InitialBypass);
            config.InitialBrakeForceReduced = GetBool(values, "brakes.initial_reduced", config.InitialBrakeForceReduced);
            config.MaxDoorOpenSpeedKmh = GetDouble(values, "doors.max_open_speed_kmh", config.MaxDoorOpenSpeedKmh);
            config.DoorOpenCompleteMs = GetInt(values, "doors.door_open_complete_ms", config.DoorOpenCompleteMs);
            if (config.DoorOpenCompleteMs < 0) config.DoorOpenCompleteMs = 0;
            config.PanelDoorOpenAllowed = GetInt(values, "panel.door_open_allowed", config.PanelDoorOpenAllowed);
            config.PanelDoorOpen = GetInt(values, "panel.door_open", config.PanelDoorOpen);
            config.PanelDoorClose = GetInt(values, "panel.door_close", config.PanelDoorClose);
            config.PanelKeySwitch = GetInt(values, "panel.key", config.PanelKeySwitch);
            config.PanelDoorBypass = GetInt(values, "panel.bypass", config.PanelDoorBypass);
            config.PanelBrakeForceReduced = GetInt(values, "panel.brake_force_reduced", config.PanelBrakeForceReduced);
            config.SoundButtonPress = GetInt(values, "sounds.button_press", config.SoundButtonPress);
            config.SoundButtonRelease = GetInt(values, "sounds.button_release", config.SoundButtonRelease);
            config.SoundKeyOn = GetInt(values, "sounds.key_on", config.SoundKeyOn);
            config.SoundKeyOff = GetInt(values, "sounds.key_off", config.SoundKeyOff);
            config.SoundBypassToggle = GetInt(values, "sounds.bypass_toggle", config.SoundBypassToggle);
            if (values.TryGetValue("key_switch.off_brake", out var offBrake))
            {
                config.OffBrake = offBrake.Trim();
            }
            if (values.TryGetValue("key_switch.reverser_brake", out var reverserBrake))
            {
                config.ReverserBrake = reverserBrake.Trim();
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

        private static int GetInt(Dictionary<string, string> values, string key, int fallback)
        {
            if (!values.TryGetValue(key, out var raw)) return fallback;
            return int.TryParse(raw.Trim(), out var parsed) ? parsed : fallback;
        }
    }
}
