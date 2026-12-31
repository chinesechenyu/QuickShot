using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using ShotNotify;

namespace QuickShot
{
    internal static class Program
    {
        // Virtual key codes
        private const ushort VK_LWIN = 0x5B;
        private const ushort VK_LSHIFT = 0xA0;
        private const ushort VK_LMENU = 0xA4;     // Left Alt
        private const ushort VK_SNAPSHOT = 0x2C;  // Print Screen
        private const ushort VK_S = 0x53;

        // Hardware AT Set 1 scan codes
        private const ushort SCAN_LWIN = 0x5B;
        private const ushort SCAN_LSHIFT = 0x2A;
        private const ushort SCAN_LMENU = 0x38;
        private const ushort SCAN_SNAPSHOT = 0x37; // E0 37 = Print Screen
        private const ushort SCAN_S = 0x1F;

        // SendInput constants
        private const uint INPUT_KEYBOARD = 1;
        private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
        private const uint KEYEVENTF_KEYUP = 0x0002;

        // Monitor / DPI / GDI constants
        private const uint MONITOR_DEFAULTTONEAREST = 2;
        private static readonly IntPtr DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = new IntPtr(-4);
        private const int SRCCOPY = 0x00CC0020;
        private const int CAPTUREBLT = 0x40000000;

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT
        {
            public uint type;
            public InputUnion u;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
            [FieldOffset(0)] public HARDWAREINPUT hi;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct HARDWAREINPUT
        {
            public uint uMsg;
            public ushort wParamL;
            public ushort wParamH;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr value);

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern bool BitBlt(
            IntPtr hdcDest, int nXDest, int nYDest, int nWidth, int nHeight,
            IntPtr hdcSrc, int nXSrc, int nYSrc, int dwRop);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);

        private const int SM_XVIRTUALSCREEN = 76;
        private const int SM_YVIRTUALSCREEN = 77;
        private const int SM_CXVIRTUALSCREEN = 78;
        private const int SM_CYVIRTUALSCREEN = 79;

        private static string GetDefaultMode()
        {
#if DEFAULT_MODE_SNIP
            return "snip";
#elif DEFAULT_MODE_HDR
            return "hdr";
#elif DEFAULT_MODE_WINPRTSC
            return "winprtsc";
#elif DEFAULT_MODE_PRTSC
            return "prtsc";
#elif DEFAULT_MODE_DIRECT
            return "direct";
#else
            return "snip";
#endif
        }

        [STAThread]
        private static int Main(string[] args)
        {
            string mode = (args != null && args.Length > 0 && !string.IsNullOrWhiteSpace(args[0]))
                ? args[0].Trim().TrimStart('-', '/').ToLowerInvariant()
                : GetDefaultMode();

            try
            {
                switch (mode)
                {
                    case "snip":
                    case "winshifts":
                        TriggerSnipOverlay();
                        return 0;

                    case "hdr":
                    case "gamebar":
                    case "winaltprtsc":
                        TriggerWinAltPrtSc();
                        ShotOsd.ShowIfEnabled("已触发游戏 HDR 截屏", "Win + Alt + PrtSc（Xbox Game Bar）", "HDR", true);
                        return 0;

                    case "winprtsc":
                    case "fullsave":
                        TriggerWinPrtSc();
                        ShotOsd.ShowIfEnabled("已触发全屏保存截屏", "Win + PrtSc → 图片\\屏幕截图", "全屏", false);
                        return 0;

                    case "prtsc":
                    case "printscreen":
                        TriggerPrtSc();
                        ShotOsd.ShowIfEnabled("已触发剪贴板截屏", "PrtSc → 已复制到剪贴板", "剪贴板", false);
                        return 0;

                    case "direct":
                    case "silent":
                        CaptureDirect(allMonitors: false);
                        return 0;

                    case "direct-all":
                    case "silent-all":
                        CaptureDirect(allMonitors: true);
                        return 0;

                    case "selftest":
                        return Marshal.SizeOf(typeof(INPUT)) == (IntPtr.Size == 8 ? 40 : 28) ? 0 : 2;

                    default:
                        return 1;
                }
            }
            catch
            {
                return 1;
            }
        }

        private static void SendKey(ushort vk, ushort scan, bool keyUp, bool extended)
        {
            uint flags = 0;
            if (extended) flags |= KEYEVENTF_EXTENDEDKEY;
            if (keyUp) flags |= KEYEVENTF_KEYUP;

            INPUT[] inputs = new INPUT[1];
            inputs[0].type = INPUT_KEYBOARD;
            inputs[0].u.ki = new KEYBDINPUT
            {
                wVk = vk,
                wScan = scan,
                dwFlags = flags,
                time = 0,
                dwExtraInfo = IntPtr.Zero
            };
            SendInput(1, inputs, Marshal.SizeOf(typeof(INPUT)));
        }

        // Mode 1: Win+Shift+S via ms-screenclip: protocol (zero keystroke injection!)
        private static void TriggerSnipOverlay()
        {
            try
            {
                var psi = new ProcessStartInfo("ms-screenclip:")
                {
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                Process.Start(psi);
            }
            catch
            {
                // Fallback to hardware-scancode Win+Shift+S if protocol activation ever fails
                SendKey(VK_LWIN, SCAN_LWIN, false, true);
                SendKey(VK_LSHIFT, SCAN_LSHIFT, false, false);
                Thread.Sleep(35);
                SendKey(VK_S, SCAN_S, false, false);
                Thread.Sleep(50);
                SendKey(VK_S, SCAN_S, true, false);
                Thread.Sleep(25);
                SendKey(VK_LSHIFT, SCAN_LSHIFT, true, false);
                SendKey(VK_LWIN, SCAN_LWIN, true, true);
            }
        }

        // Mode 2: Win+Alt+PrtSc (Xbox Game Bar native HDR .jxr + SDR .png screenshot)
        private static void TriggerWinAltPrtSc()
        {
            SendKey(VK_LWIN, SCAN_LWIN, false, true);
            SendKey(VK_LMENU, SCAN_LMENU, false, false);
            Thread.Sleep(40);
            SendKey(VK_SNAPSHOT, SCAN_SNAPSHOT, false, true);
            Thread.Sleep(55);
            SendKey(VK_SNAPSHOT, SCAN_SNAPSHOT, true, true);
            Thread.Sleep(30);
            SendKey(VK_LMENU, SCAN_LMENU, true, false);
            SendKey(VK_LWIN, SCAN_LWIN, true, true);
        }

        // Mode 3: Win+PrtSc (Windows native full-screen PNG save to Pictures\Screenshots)
        private static void TriggerWinPrtSc()
        {
            SendKey(VK_LWIN, SCAN_LWIN, false, true);
            Thread.Sleep(35);
            SendKey(VK_SNAPSHOT, SCAN_SNAPSHOT, false, true);
            Thread.Sleep(55);
            SendKey(VK_SNAPSHOT, SCAN_SNAPSHOT, true, true);
            Thread.Sleep(25);
            SendKey(VK_LWIN, SCAN_LWIN, true, true);
        }

        // Mode 4: PrtSc (Standard PrintScreen to clipboard)
        private static void TriggerPrtSc()
        {
            SendKey(VK_SNAPSHOT, SCAN_SNAPSHOT, false, true);
            Thread.Sleep(50);
            SendKey(VK_SNAPSHOT, SCAN_SNAPSHOT, true, true);
        }

        // Mode 5: Zero-keystroke silent direct capture (copies to clipboard + saves PNG)
        private static void CaptureDirect(bool allMonitors)
        {
            try
            {
                SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
            }
            catch
            {
                // Ignore on older OS
            }

            int left, top, width, height;
            if (allMonitors)
            {
                left = GetSystemMetrics(SM_XVIRTUALSCREEN);
                top = GetSystemMetrics(SM_YVIRTUALSCREEN);
                width = GetSystemMetrics(SM_CXVIRTUALSCREEN);
                height = GetSystemMetrics(SM_CYVIRTUALSCREEN);
            }
            else
            {
                POINT pt;
                GetCursorPos(out pt);
                IntPtr hMon = MonitorFromPoint(pt, MONITOR_DEFAULTTONEAREST);
                MONITORINFO mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
                if (GetMonitorInfo(hMon, ref mi))
                {
                    left = mi.rcMonitor.Left;
                    top = mi.rcMonitor.Top;
                    width = mi.rcMonitor.Right - mi.rcMonitor.Left;
                    height = mi.rcMonitor.Bottom - mi.rcMonitor.Top;
                }
                else
                {
                    Rectangle b = Screen.PrimaryScreen.Bounds;
                    left = b.Left;
                    top = b.Top;
                    width = b.Width;
                    height = b.Height;
                }
            }

            if (width <= 0 || height <= 0) return;

            using (var bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    IntPtr hdcDest = g.GetHdc();
                    IntPtr hdcSrc = GetDC(IntPtr.Zero);
                    try
                    {
                        BitBlt(hdcDest, 0, 0, width, height, hdcSrc, left, top, SRCCOPY | CAPTUREBLT);
                    }
                    finally
                    {
                        ReleaseDC(IntPtr.Zero, hdcSrc);
                        g.ReleaseHdc(hdcDest);
                    }
                }

                // Save PNG into system Pictures\Screenshots (respects redirected My Pictures e.g. I:\Pictures)
                string picturesDir = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
                if (string.IsNullOrEmpty(picturesDir))
                {
                    picturesDir = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                        "Pictures");
                }
                string saveDir = Path.Combine(picturesDir, "Screenshots");
                Directory.CreateDirectory(saveDir);

                string fileName = "QuickShot_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".png";
                string savePath = Path.Combine(saveDir, fileName);
                bmp.Save(savePath, ImageFormat.Png);

                // Copy to clipboard with retry (copy=true keeps data after process exits)
                try
                {
                    Clipboard.SetDataObject(bmp, true, 5, 30);
                }
                catch
                {
                    // Even if clipboard is locked by another app, the PNG file is already saved
                }
            }

            string tag = allMonitors ? "双屏" : "SDR";
            string sub = string.Format("{0}×{1} · 已保存 PNG 并复制", width, height);
            ShotOsd.ShowIfEnabled("已截取屏幕", sub, tag, false);
        }
    }
}
