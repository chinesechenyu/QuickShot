using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace ShotNotify
{
    public sealed class ShotConfig
    {
        public bool Enabled = true;
        public string MonitorTarget = "secondary_first"; // secondary_first | primary | cursor
        public string Position = "top_right";            // top_left | top_center | top_right | center | bottom_left | bottom_center | bottom_right
        public int DurationMs = 1600;                    // 600 .. 4000
        public string Theme = "auto";                    // auto | dark | light
        public bool SoundEnabled = true;

        public static string ResolveConfigPath(bool forWrite)
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string localPath = Path.Combine(baseDir, "shot_config.json");
            if (forWrite || File.Exists(localPath)) return localPath;

            try
            {
                DirectoryInfo parent = Directory.GetParent(baseDir.TrimEnd('\\', '/'));
                if (parent != null)
                {
                    string parentPath = Path.Combine(parent.FullName, "shot_config.json");
                    if (File.Exists(parentPath)) return parentPath;
                }
            }
            catch { }

            return localPath;
        }

        public static ShotConfig Load()
        {
            var cfg = new ShotConfig();
            try
            {
                string path = ResolveConfigPath(forWrite: false);
                if (!File.Exists(path)) return cfg;
                string json = File.ReadAllText(path, Encoding.UTF8);

                cfg.Enabled = ReadBool(json, "enabled", cfg.Enabled);
                cfg.MonitorTarget = ReadString(json, "monitor_target", cfg.MonitorTarget);
                cfg.Position = ReadString(json, "position", cfg.Position);
                cfg.DurationMs = Clamp(ReadInt(json, "duration_ms", cfg.DurationMs), 500, 5000);
                cfg.Theme = ReadString(json, "theme", cfg.Theme);
                cfg.SoundEnabled = ReadBool(json, "sound_enabled", cfg.SoundEnabled);
            }
            catch { }
            return cfg;
        }

        public void Save(string explicitPath = null)
        {
            string path = string.IsNullOrEmpty(explicitPath) ? ResolveConfigPath(forWrite: true) : explicitPath;
            string json = string.Format(
                "{{\r\n" +
                "  \"enabled\": {0},\r\n" +
                "  \"monitor_target\": \"{1}\",\r\n" +
                "  \"position\": \"{2}\",\r\n" +
                "  \"duration_ms\": {3},\r\n" +
                "  \"theme\": \"{4}\",\r\n" +
                "  \"sound_enabled\": {5}\r\n" +
                "}}\r\n",
                Enabled ? "true" : "false",
                EscapeJson(MonitorTarget),
                EscapeJson(Position),
                Clamp(DurationMs, 500, 5000),
                EscapeJson(Theme),
                SoundEnabled ? "true" : "false");
            File.WriteAllText(path, json, new UTF8Encoding(false));
        }

        private static string EscapeJson(string s)
        {
            return (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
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

        private static string ReadString(string json, string key, string def)
        {
            var m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"([^\"]*)\"");
            return m.Success ? m.Groups[1].Value : def;
        }

        private static int Clamp(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }
    }

    public static class ShotOsd
    {
        // =====================================================================
        // Win32 Layered Non-Activating Click-Through Window & Sound P/Invoke
        // =====================================================================
        private const int WS_POPUP = unchecked((int)0x80000000);
        private const int WS_EX_LAYERED = 0x00080000;
        private const int WS_EX_TOPMOST = 0x00000008;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int WS_EX_TRANSPARENT = 0x00000020;

        private const int SW_SHOWNOACTIVATE = 4;
        private const int ULW_ALPHA = 2;
        private const byte AC_SRC_OVER = 0;
        private const byte AC_SRC_ALPHA = 1;
        private const uint MONITOR_DEFAULTTONEAREST = 2;
        private const uint MONITORINFOF_PRIMARY = 1;
        private const uint SND_MEMORY = 0x0004;
        private const uint SND_ASYNC = 0x0001;
        private const uint SND_NODEFAULT = 0x0002;

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct SIZE { public int cx, cy; }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct BLENDFUNCTION
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WNDCLASSEX
        {
            public uint cbSize;
            public uint style;
            public WndProcDel lpfnWndProc;
            public int cbClsExtra;
            public int cbWndExtra;
            public IntPtr hInstance;
            public IntPtr hIcon;
            public IntPtr hCursor;
            public IntPtr hbrBackground;
            public string lpszMenuName;
            public string lpszClassName;
            public IntPtr hIconSm;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public IntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public POINT pt;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        private delegate IntPtr WndProcDel(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern ushort RegisterClassEx(ref WNDCLASSEX lpwcx);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateWindowEx(
            int dwExStyle, string lpClassName, string lpWindowName, int dwStyle,
            int x, int y, int nWidth, int nHeight,
            IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

        [DllImport("user32.dll")]
        private static extern bool DestroyWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern IntPtr DefWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool PeekMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax, uint wRemoveMsg);

        [DllImport("user32.dll")]
        private static extern bool TranslateMessage(ref MSG lpMsg);

        [DllImport("user32.dll")]
        private static extern IntPtr DispatchMessage(ref MSG lpMsg);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UpdateLayeredWindow(
            IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize,
            IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObj);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObj);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

        [DllImport("user32.dll")]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [DllImport("user32.dll")]
        private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

        [DllImport("winmm.dll", SetLastError = true)]
        private static extern bool PlaySound(byte[] pszSound, IntPtr hmod, uint fdwSound);

        private static readonly WndProcDel KeepAliveWndProc = OsdWndProc;
        private static bool _classRegistered;
        private const string OsdClassName = "QuickShot.OsdCard.v1";

        private static IntPtr OsdWndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            return DefWindowProc(hWnd, msg, wParam, lParam);
        }

        // Cross-process cancellation so rapid consecutive captures replace previous OSD cleanly
        private const string CancelEventName = "Local\\QuickShot_Osd_Cancel_v1";

        public static void ShowIfEnabled(string title, string subtitle, string badgeTag, bool isHdrAccent)
        {
            ShotConfig cfg = ShotConfig.Load();
            if (!cfg.Enabled && !cfg.SoundEnabled) return;
            ShowWithConfig(cfg, title, subtitle, badgeTag, isHdrAccent);
        }

        public static void ShowWithConfig(ShotConfig cfg, string title, string subtitle, string badgeTag, bool isHdrAccent)
        {
            if (cfg == null) return;

            if (cfg.SoundEnabled)
            {
                PlayShutterClick();
            }

            if (!cfg.Enabled)
            {
                // Give async PlaySound a brief moment so audio finishes cleanly before process exits
                if (cfg.SoundEnabled) Thread.Sleep(160);
                return;
            }

            // Signal any existing OSD instance to close immediately
            try
            {
                using (var cancelPrev = new EventWaitHandle(false, EventResetMode.ManualReset, CancelEventName))
                {
                    cancelPrev.Set();
                    Thread.Sleep(25);
                    cancelPrev.Reset();
                }
            }
            catch { }

            try
            {
                RunOsdLoop(cfg, title, subtitle, badgeTag, isHdrAccent);
            }
            catch { }
        }

        private static bool IsSystemDarkTheme()
        {
            try
            {
                object val = Registry.GetValue(
                    @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    "AppsUseLightTheme", 0);
                if (val is int) return ((int)val) == 0;
            }
            catch { }
            return true;
        }

        private static void PickTargetMonitor(string targetMode, out RECT workArea, out float dpiScale)
        {
            var monitors = new List<KeyValuePair<IntPtr, MONITORINFO>>();
            MonitorEnumProc cb = (IntPtr hMon, IntPtr hdc, ref RECT r, IntPtr data) =>
            {
                var mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
                if (GetMonitorInfo(hMon, ref mi))
                    monitors.Add(new KeyValuePair<IntPtr, MONITORINFO>(hMon, mi));
                return true;
            };
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, cb, IntPtr.Zero);

            IntPtr chosenMon = IntPtr.Zero;
            MONITORINFO chosenInfo = default(MONITORINFO);

            if (string.Equals(targetMode, "cursor", StringComparison.OrdinalIgnoreCase))
            {
                POINT pt;
                GetCursorPos(out pt);
                chosenMon = MonitorFromPoint(pt, MONITOR_DEFAULTTONEAREST);
                chosenInfo.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
                GetMonitorInfo(chosenMon, ref chosenInfo);
            }
            else if (string.Equals(targetMode, "primary", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var kv in monitors)
                {
                    if ((kv.Value.dwFlags & MONITORINFOF_PRIMARY) != 0)
                    {
                        chosenMon = kv.Key;
                        chosenInfo = kv.Value;
                        break;
                    }
                }
            }
            else
            {
                // Default: secondary_first (avoid disturbing primary gaming monitor!)
                foreach (var kv in monitors)
                {
                    if ((kv.Value.dwFlags & MONITORINFOF_PRIMARY) == 0)
                    {
                        chosenMon = kv.Key;
                        chosenInfo = kv.Value;
                        break;
                    }
                }
                if (chosenMon == IntPtr.Zero && monitors.Count > 0)
                {
                    chosenMon = monitors[0].Key;
                    chosenInfo = monitors[0].Value;
                }
            }

            if (chosenMon == IntPtr.Zero)
            {
                workArea = new RECT { Left = 0, Top = 0, Right = 1920, Bottom = 1080 };
                dpiScale = 1.0f;
                return;
            }

            workArea = chosenInfo.rcWork;
            dpiScale = 1.0f;
            try
            {
                uint dx, dy;
                if (GetDpiForMonitor(chosenMon, 0, out dx, out dy) == 0 && dx >= 96)
                    dpiScale = dx / 96.0f;
            }
            catch { }
        }

        private static GraphicsPath CreateRoundedRect(float x, float y, float w, float h, float r)
        {
            var path = new GraphicsPath();
            float d = Math.Min(r * 2f, Math.Min(w, h));
            if (d < 1f) d = 1f;
            path.AddArc(x, y, d, d, 180f, 90f);
            path.AddArc(x + w - d, y, d, d, 270f, 90f);
            path.AddArc(x + w - d, y + h - d, d, d, 0f, 90f);
            path.AddArc(x, y + h - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        private static void DrawCameraGlyph(Graphics g, float cx, float cy, float size)
        {
            float s = size / 24f;
            using (var pen = new Pen(Color.White, Math.Max(1.6f, 2.2f * s)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;

                // Clean minimalist 4-corner viewfinder
                float half = 8.5f * s;
                float arm = 4.2f * s;
                // TL
                g.DrawLines(pen, new[] { new PointF(cx - half, cy - half + arm), new PointF(cx - half, cy - half), new PointF(cx - half + arm, cy - half) });
                // TR
                g.DrawLines(pen, new[] { new PointF(cx + half - arm, cy - half), new PointF(cx + half, cy - half), new PointF(cx + half, cy - half + arm) });
                // BL
                g.DrawLines(pen, new[] { new PointF(cx - half, cy + half - arm), new PointF(cx - half, cy + half), new PointF(cx - half + arm, cy + half) });
                // BR
                g.DrawLines(pen, new[] { new PointF(cx + half - arm, cy + half), new PointF(cx + half, cy + half), new PointF(cx + half, cy + half - arm) });
            }
            using (var b = new SolidBrush(Color.White))
            {
                float dot = 5.4f * s;
                g.FillEllipse(b, cx - dot * 0.5f, cy - dot * 0.5f, dot, dot);
            }
        }

        public static Bitmap RenderOsdCard(float scale, bool dark, string title, string subtitle, string badgeTag, bool isHdrAccent)
        {
            int shadowPad = (int)Math.Round(14f * scale);
            int padX = (int)Math.Round(16f * scale);
            int iconSize = (int)Math.Round(40f * scale);
            int gap = (int)Math.Round(14f * scale);
            int minCardW = (int)Math.Round(276f * scale);
            int maxCardW = (int)Math.Round(440f * scale);
            int cardH = (int)Math.Round(72f * scale);

            using (var titleFont = new Font("Microsoft YaHei UI", 11f * scale, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var bodyFont = new Font("Microsoft YaHei UI", 14.5f * scale, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var tagFont = new Font("Segoe UI", 10.5f * scale, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                int textW;
                using (var tmpBmp = new Bitmap(1, 1))
                using (var mg = Graphics.FromImage(tmpBmp))
                using (var sf = new StringFormat(StringFormatFlags.NoWrap))
                {
                    mg.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    SizeF sTitle = mg.MeasureString(title ?? "", titleFont, 2000, sf);
                    SizeF sBody = mg.MeasureString(subtitle ?? "", bodyFont, 2000, sf);
                    float tagW = 0f;
                    if (!string.IsNullOrEmpty(badgeTag))
                    {
                        SizeF sTag = mg.MeasureString(badgeTag, tagFont, 500, sf);
                        tagW = sTag.Width + 24f * scale;
                    }
                    textW = (int)Math.Ceiling(Math.Max(sTitle.Width + tagW, sBody.Width) + 12f * scale);
                }

                int cardW = Math.Max(minCardW, Math.Min(maxCardW, padX * 2 + iconSize + gap + textW));
                int totalW = cardW + shadowPad * 2;
                int totalH = cardH + shadowPad * 2;

                var bmp = new Bitmap(totalW, totalH, PixelFormat.Format32bppPArgb);
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.Clear(Color.Transparent);

                    float cx = shadowPad;
                    float cy = shadowPad;
                    float cw = cardW;
                    float ch = cardH;
                    float radius = 14f * scale;

                    // Soft layered drop shadow (CPU-only, zero GPU overhead)
                    for (int i = 4; i >= 1; i--)
                    {
                        float spread = i * 2.2f * scale;
                        float dy = i * 1.1f * scale;
                        int a = dark ? (14 - i * 2) : (16 - i * 3);
                        using (var sp = CreateRoundedRect(cx - spread * 0.45f, cy + dy, cw + spread * 0.9f, ch + spread * 0.45f, radius + spread * 0.35f))
                        using (var sb = new SolidBrush(Color.FromArgb(a, 0, 0, 0)))
                            g.FillPath(sb, sp);
                    }

                    Color bgTop = dark ? Color.FromArgb(242, 26, 32, 44) : Color.FromArgb(246, 252, 253, 255);
                    Color bgBot = dark ? Color.FromArgb(242, 18, 22, 32) : Color.FromArgb(246, 241, 246, 253);
                    Color borderCol = dark ? Color.FromArgb(52, 255, 255, 255) : Color.FromArgb(36, 15, 23, 42);
                    Color titleCol = dark ? Color.FromArgb(255, 148, 163, 184) : Color.FromArgb(255, 100, 116, 139);
                    Color bodyCol = dark ? Color.FromArgb(255, 248, 250, 252) : Color.FromArgb(255, 15, 23, 42);
                    Color pillBg = isHdrAccent
                        ? (dark ? Color.FromArgb(56, 251, 191, 36) : Color.FromArgb(38, 217, 119, 6))
                        : (dark ? Color.FromArgb(44, 56, 189, 248) : Color.FromArgb(28, 37, 99, 235));
                    Color pillFg = isHdrAccent
                        ? (dark ? Color.FromArgb(255, 253, 224, 71) : Color.FromArgb(255, 180, 83, 9))
                        : (dark ? Color.FromArgb(255, 125, 211, 252) : Color.FromArgb(255, 29, 78, 216));
                    Color ac1 = isHdrAccent ? Color.FromArgb(255, 245, 158, 11) : Color.FromArgb(255, 14, 165, 233);
                    Color ac2 = isHdrAccent ? Color.FromArgb(255, 217, 119, 6) : Color.FromArgb(255, 37, 99, 235);

                    using (var cardPath = CreateRoundedRect(cx, cy, cw, ch, radius))
                    using (var bgBrush = new LinearGradientBrush(new RectangleF(cx, cy, cw, ch), bgTop, bgBot, 90f))
                    using (var borderPen = new Pen(borderCol, Math.Max(1f, 1.2f * scale)))
                    {
                        g.FillPath(bgBrush, cardPath);
                        g.DrawPath(borderPen, cardPath);
                    }

                    // Left icon squircle
                    float ix = cx + padX;
                    float iy = cy + (ch - iconSize) * 0.5f;
                    using (var iconPath = CreateRoundedRect(ix, iy, iconSize, iconSize, 11f * scale))
                    using (var iconBrush = new LinearGradientBrush(new RectangleF(ix, iy, iconSize, iconSize), ac1, ac2, 45f))
                    {
                        g.FillPath(iconBrush, iconPath);
                    }
                    DrawCameraGlyph(g, ix + iconSize * 0.5f, iy + iconSize * 0.5f, iconSize * 0.62f);

                    // Text + right pill badge
                    float tx = ix + iconSize + gap;
                    float availW = cw - (tx - cx) - padX;
                    float tagReserve = 0f;

                    using (var sf = new StringFormat(StringFormatFlags.NoWrap))
                    {
                        sf.Trimming = StringTrimming.EllipsisCharacter;

                        if (!string.IsNullOrEmpty(badgeTag))
                        {
                            SizeF rTag = g.MeasureString(badgeTag, tagFont, 300, sf);
                            float pillW = rTag.Width + 14f * scale;
                            float pillH = 19f * scale;
                            float px = cx + cw - padX - pillW;
                            float py = cy + 12f * scale;
                            using (var pill = CreateRoundedRect(px, py, pillW, pillH, pillH * 0.5f))
                            using (var pb = new SolidBrush(pillBg))
                            using (var ptb = new SolidBrush(pillFg))
                            using (var csf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                            {
                                g.FillPath(pb, pill);
                                g.DrawString(badgeTag, tagFont, ptb, new RectangleF(px, py, pillW, pillH), csf);
                            }
                            tagReserve = pillW + 8f * scale;
                        }

                        using (var tb = new SolidBrush(titleCol))
                        using (var bb = new SolidBrush(bodyCol))
                        {
                            g.DrawString(title ?? "", titleFont, tb, new RectangleF(tx, cy + 13f * scale, Math.Max(20f, availW - tagReserve), 18f * scale), sf);
                            g.DrawString(subtitle ?? "", bodyFont, bb, new RectangleF(tx, cy + 34f * scale, Math.Max(20f, availW), 24f * scale), sf);
                        }
                    }
                }
                return bmp;
            }
        }

        private static void ComputePosition(RECT work, int w, int h, string pos, float scale, out int x, out int y)
        {
            int margin = (int)Math.Round(24f * scale);
            int ww = work.Right - work.Left;
            int wh = work.Bottom - work.Top;

            switch ((pos ?? "top_right").ToLowerInvariant())
            {
                case "top_left":
                    x = work.Left + margin; y = work.Top + margin; break;
                case "top_center":
                    x = work.Left + (ww - w) / 2; y = work.Top + margin; break;
                case "center":
                    x = work.Left + (ww - w) / 2; y = work.Top + (wh - h) / 2; break;
                case "bottom_left":
                    x = work.Left + margin; y = work.Bottom - h - margin; break;
                case "bottom_center":
                    x = work.Left + (ww - w) / 2; y = work.Bottom - h - margin; break;
                case "bottom_right":
                    x = work.Right - w - margin; y = work.Bottom - h - margin; break;
                default: // top_right
                    x = work.Right - w - margin; y = work.Top + margin; break;
            }
        }

        private static void RunOsdLoop(ShotConfig cfg, string title, string subtitle, string badgeTag, bool isHdrAccent)
        {
            IntPtr hInst = GetModuleHandle(null);
            if (!_classRegistered)
            {
                var wc = new WNDCLASSEX
                {
                    cbSize = (uint)Marshal.SizeOf(typeof(WNDCLASSEX)),
                    lpfnWndProc = KeepAliveWndProc,
                    hInstance = hInst,
                    lpszClassName = OsdClassName
                };
                RegisterClassEx(ref wc);
                _classRegistered = true;
            }

            RECT work;
            float scale;
            PickTargetMonitor(cfg.MonitorTarget, out work, out scale);

            bool dark = string.Equals(cfg.Theme, "dark", StringComparison.OrdinalIgnoreCase)
                || (string.Equals(cfg.Theme, "auto", StringComparison.OrdinalIgnoreCase) && IsSystemDarkTheme());

            using (Bitmap card = RenderOsdCard(scale, dark, title, subtitle, badgeTag, isHdrAccent))
            {
                int x, y;
                ComputePosition(work, card.Width, card.Height, cfg.Position, scale, out x, out y);

                int exStyle = WS_EX_LAYERED | WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TRANSPARENT;
                IntPtr hwnd = CreateWindowEx(exStyle, OsdClassName, "", WS_POPUP, x, y, card.Width, card.Height, IntPtr.Zero, IntPtr.Zero, hInst, IntPtr.Zero);
                if (hwnd == IntPtr.Zero) return;

                IntPtr screenDc = GetDC(IntPtr.Zero);
                IntPtr memDc = CreateCompatibleDC(screenDc);
                IntPtr hBmp = card.GetHbitmap(Color.FromArgb(0));
                IntPtr oldBmp = SelectObject(memDc, hBmp);

                try
                {
                    ShowWindow(hwnd, SW_SHOWNOACTIVATE);

                    int fadeInMs = 130;
                    int holdMs = Math.Max(300, cfg.DurationMs - 310);
                    int fadeOutMs = 180;
                    int totalMs = fadeInMs + holdMs + fadeOutMs;

                    using (var cancelEvt = new EventWaitHandle(false, EventResetMode.ManualReset, CancelEventName))
                    {
                        var sw = System.Diagnostics.Stopwatch.StartNew();
                        int slidePx = (int)Math.Round(10f * scale);

                        while (true)
                        {
                            MSG m;
                            while (PeekMessage(out m, hwnd, 0, 0, 1))
                            {
                                TranslateMessage(ref m);
                                DispatchMessage(ref m);
                            }

                            if (cancelEvt.WaitOne(0)) break;

                            int elapsed = (int)sw.ElapsedMilliseconds;
                            if (elapsed >= totalMs) break;

                            byte alpha = 255;
                            int curY = y;
                            if (elapsed < fadeInMs)
                            {
                                double t = elapsed / (double)fadeInMs;
                                double ease = 1.0 - Math.Pow(1.0 - t, 3.0);
                                alpha = (byte)Math.Max(1, Math.Min(255, (int)(ease * 255.0)));
                                curY = y + (int)Math.Round((1.0 - ease) * slidePx);
                            }
                            else if (elapsed > fadeInMs + holdMs)
                            {
                                double t = (elapsed - fadeInMs - holdMs) / (double)fadeOutMs;
                                double ease = Math.Max(0.0, 1.0 - t);
                                alpha = (byte)Math.Max(0, Math.Min(255, (int)(ease * 255.0)));
                            }

                            var ptDst = new POINT { X = x, Y = curY };
                            var sz = new SIZE { cx = card.Width, cy = card.Height };
                            var ptSrc = new POINT { X = 0, Y = 0 };
                            var bf = new BLENDFUNCTION
                            {
                                BlendOp = AC_SRC_OVER,
                                BlendFlags = 0,
                                SourceConstantAlpha = alpha,
                                AlphaFormat = AC_SRC_ALPHA
                            };
                            UpdateLayeredWindow(hwnd, screenDc, ref ptDst, ref sz, memDc, ref ptSrc, 0, ref bf, ULW_ALPHA);

                            // During steady hold phase, sleep slightly longer to use ~0% CPU
                            if (elapsed >= fadeInMs && elapsed < fadeInMs + holdMs - 30)
                                Thread.Sleep(25);
                            else
                                Thread.Sleep(12);
                        }
                    }
                }
                finally
                {
                    SelectObject(memDc, oldBmp);
                    DeleteObject(hBmp);
                    DeleteDC(memDc);
                    ReleaseDC(IntPtr.Zero, screenDc);
                    DestroyWindow(hwnd);
                }
            }
        }

        // Synthesize a crisp, minimal camera-shutter / click sound in memory (zero external WAV files!)
        private static void PlayShutterClick()
        {
            try
            {
                const int sampleRate = 44100;
                const int durationMs = 95;
                int numSamples = (sampleRate * durationMs) / 1000;
                int dataBytes = numSamples * 2;
                byte[] wav = new byte[44 + dataBytes];

                // RIFF WAV header
                Encoding.ASCII.GetBytes("RIFF").CopyTo(wav, 0);
                BitConverter.GetBytes(36 + dataBytes).CopyTo(wav, 4);
                Encoding.ASCII.GetBytes("WAVEfmt ").CopyTo(wav, 8);
                BitConverter.GetBytes(16).CopyTo(wav, 16);
                BitConverter.GetBytes((short)1).CopyTo(wav, 20); // PCM
                BitConverter.GetBytes((short)1).CopyTo(wav, 22); // Mono
                BitConverter.GetBytes(sampleRate).CopyTo(wav, 24);
                BitConverter.GetBytes(sampleRate * 2).CopyTo(wav, 28);
                BitConverter.GetBytes((short)2).CopyTo(wav, 32);
                BitConverter.GetBytes((short)16).CopyTo(wav, 34);
                Encoding.ASCII.GetBytes("data").CopyTo(wav, 36);
                BitConverter.GetBytes(dataBytes).CopyTo(wav, 40);

                var rng = new Random(1337);
                for (int i = 0; i < numSamples; i++)
                {
                    double t = i / (double)sampleRate;
                    // Short crisp mechanical click + soft high harmonic chime
                    double env1 = Math.Exp(-t * 95.0);
                    double click = (rng.NextDouble() * 2.0 - 1.0) * 0.25 * Math.Exp(-t * 220.0);
                    double tone1 = Math.Sin(2.0 * Math.PI * 1320.0 * t) * 0.35 * env1;
                    double tone2 = (t > 0.022) ? Math.Sin(2.0 * Math.PI * 1760.0 * (t - 0.022)) * 0.25 * Math.Exp(-(t - 0.022) * 55.0) : 0.0;
                    double sample = (click + tone1 + tone2) * 0.65;
                    if (sample > 1.0) sample = 1.0;
                    if (sample < -1.0) sample = -1.0;
                    short s16 = (short)(sample * 32767.0);
                    wav[44 + i * 2] = (byte)(s16 & 0xFF);
                    wav[44 + i * 2 + 1] = (byte)((s16 >> 8) & 0xFF);
                }

                PlaySound(wav, IntPtr.Zero, SND_MEMORY | SND_ASYNC | SND_NODEFAULT);
            }
            catch { }
        }
    }
}
