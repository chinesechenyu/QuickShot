using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace OneClickShot
{
    public sealed class AppConfig
    {
        public int Version = 1;

        // Capture mode:
        // hdr_png | hdr_jxr | win_shift_s | win_alt_prtsc | win_prtsc | prtsc | gdi_single | gdi_all
        public string Mode = "hdr_png";
        public string SaveDir = "";            // Empty = system Pictures\Screenshots
        public bool CopyToClipboard = true;

        // OSD notification
        public bool OsdEnabled = true;
        public string MonitorTarget = "secondary_first"; // secondary_first | primary | cursor
        public string Position = "top_right";            // top_left | top_center | top_right | center | bottom_left | bottom_center | bottom_right | custom
        public double CustomXRatio = 0.82;               // 0.0 .. 1.0 relative to target monitor work area
        public double CustomYRatio = 0.08;               // 0.0 .. 1.0
        public int DurationMs = 1600;                    // 600 .. 4000
        public string Theme = "auto";                    // auto | dark | light
        public int UiZoomPercent = 115;                  // 100 | 115 | 130 (comfortable on 32" 4K!)

        // Sound
        public bool SoundEnabled = true;
        public string SoundPreset = "shutter";           // shutter | minimal_click | crisp_dual | custom
        public string CustomSoundPath = "";
        public int VolumePercent = 85;                   // 10 .. 100

        public static string GetConfigPath()
        {
            string dir = Path.GetDirectoryName(typeof(AppConfig).Assembly.Location);
            if (string.IsNullOrEmpty(dir)) dir = AppDomain.CurrentDomain.BaseDirectory;
            return Path.Combine(dir, "config.json");
        }

        public static string GetDefaultSaveDir()
        {
            string pic = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            if (string.IsNullOrEmpty(pic))
                pic = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Pictures");
            return Path.Combine(pic, "Screenshots");
        }

        public string GetEffectiveSaveDir()
        {
            string dir = string.IsNullOrWhiteSpace(SaveDir) ? GetDefaultSaveDir() : SaveDir.Trim();
            Directory.CreateDirectory(dir);
            return dir;
        }

        public static AppConfig Load()
        {
            var cfg = new AppConfig();
            try
            {
                string path = GetConfigPath();
                if (!File.Exists(path)) return cfg;
                string json = File.ReadAllText(path, Encoding.UTF8);

                cfg.Mode = ReadString(json, "mode", cfg.Mode);
                cfg.SaveDir = ReadString(json, "save_dir", cfg.SaveDir);
                cfg.CopyToClipboard = ReadBool(json, "copy_to_clipboard", cfg.CopyToClipboard);

                cfg.OsdEnabled = ReadBool(json, "osd_enabled", cfg.OsdEnabled);
                cfg.MonitorTarget = ReadString(json, "monitor_target", cfg.MonitorTarget);
                cfg.Position = ReadString(json, "position", cfg.Position);
                cfg.CustomXRatio = ClampD(ReadDouble(json, "custom_x_ratio", cfg.CustomXRatio), 0.0, 1.0);
                cfg.CustomYRatio = ClampD(ReadDouble(json, "custom_y_ratio", cfg.CustomYRatio), 0.0, 1.0);
                cfg.DurationMs = ClampI(ReadInt(json, "duration_ms", cfg.DurationMs), 500, 5000);
                cfg.Theme = ReadString(json, "theme", cfg.Theme);
                cfg.UiZoomPercent = ClampI(ReadInt(json, "ui_zoom_percent", cfg.UiZoomPercent), 100, 140);

                cfg.SoundEnabled = ReadBool(json, "sound_enabled", cfg.SoundEnabled);
                cfg.SoundPreset = ReadString(json, "sound_preset", cfg.SoundPreset);
                cfg.CustomSoundPath = ReadString(json, "custom_sound_path", cfg.CustomSoundPath);
                cfg.VolumePercent = ClampI(ReadInt(json, "volume_percent", cfg.VolumePercent), 10, 100);
            }
            catch { }
            return cfg;
        }

        public void Save()
        {
            string path = GetConfigPath();
            var sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine("  \"version\": 1,");
            sb.AppendLine("  \"mode\": \"" + Escape(Mode) + "\",");
            sb.AppendLine("  \"save_dir\": \"" + Escape(SaveDir) + "\",");
            sb.AppendLine("  \"copy_to_clipboard\": " + (CopyToClipboard ? "true" : "false") + ",");
            sb.AppendLine("  \"osd_enabled\": " + (OsdEnabled ? "true" : "false") + ",");
            sb.AppendLine("  \"monitor_target\": \"" + Escape(MonitorTarget) + "\",");
            sb.AppendLine("  \"position\": \"" + Escape(Position) + "\",");
            sb.AppendLine("  \"custom_x_ratio\": " + CustomXRatio.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + ",");
            sb.AppendLine("  \"custom_y_ratio\": " + CustomYRatio.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + ",");
            sb.AppendLine("  \"duration_ms\": " + ClampI(DurationMs, 500, 5000) + ",");
            sb.AppendLine("  \"theme\": \"" + Escape(Theme) + "\",");
            sb.AppendLine("  \"ui_zoom_percent\": " + ClampI(UiZoomPercent, 100, 140) + ",");
            sb.AppendLine("  \"sound_enabled\": " + (SoundEnabled ? "true" : "false") + ",");
            sb.AppendLine("  \"sound_preset\": \"" + Escape(SoundPreset) + "\",");
            sb.AppendLine("  \"custom_sound_path\": \"" + Escape(CustomSoundPath) + "\",");
            sb.AppendLine("  \"volume_percent\": " + ClampI(VolumePercent, 10, 100));
            sb.AppendLine("}");
            string tmp = path + ".tmp." + System.Diagnostics.Process.GetCurrentProcess().Id;
            File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
            try
            {
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
            }
            catch
            {
                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
        }

        private static string Escape(string s)
        {
            return (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        private static string Unescape(string s)
        {
            return (s ?? "").Replace("\\\"", "\"").Replace("\\\\", "\\");
        }

        private static bool ReadBool(string json, string key, bool def)
        {
            var m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*(true|false)", RegexOptions.IgnoreCase);
            return m.Success ? string.Equals(m.Groups[1].Value, "true", StringComparison.OrdinalIgnoreCase) : def;
        }

        private static int ReadInt(string json, string key, int def)
        {
            var m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*(-?\\d+)");
            int v;
            return (m.Success && int.TryParse(m.Groups[1].Value, out v)) ? v : def;
        }

        private static double ReadDouble(string json, string key, double def)
        {
            var m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*(-?\\d+(?:\\.\\d+)?)");
            double v;
            return (m.Success && double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v)) ? v : def;
        }

        private static string ReadString(string json, string key, string def)
        {
            var m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
            return m.Success ? Unescape(m.Groups[1].Value) : def;
        }

        private static int ClampI(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }
        private static double ClampD(double v, double lo, double hi) { return v < lo ? lo : (v > hi ? hi : v); }
    }
}
