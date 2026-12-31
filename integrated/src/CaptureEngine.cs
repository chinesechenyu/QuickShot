using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace OneClickShot
{
    public static class CaptureEngine
    {
        // =====================================================================
        // Win32 Keyboard / Monitor / DPI / GDI
        // =====================================================================
        private const ushort VK_LWIN = 0x5B;
        private const ushort VK_LSHIFT = 0xA0;
        private const ushort VK_LMENU = 0xA4;
        private const ushort VK_SNAPSHOT = 0x2C;
        private const ushort VK_S = 0x53;

        private const ushort SCAN_LWIN = 0x5B;
        private const ushort SCAN_LSHIFT = 0x2A;
        private const ushort SCAN_LMENU = 0x38;
        private const ushort SCAN_SNAPSHOT = 0x37;
        private const ushort SCAN_S = 0x1F;

        private const uint INPUT_KEYBOARD = 1;
        private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
        private const uint KEYEVENTF_KEYUP = 0x0002;
        private const uint MONITOR_DEFAULTTONEAREST = 2;
        private const int SRCCOPY = 0x00CC0020;
        private const int CAPTUREBLT = 0x40000000;
        private const int SM_XVIRTUALSCREEN = 76;
        private const int SM_YVIRTUALSCREEN = 77;
        private const int SM_CXVIRTUALSCREEN = 78;
        private const int SM_CYVIRTUALSCREEN = 79;

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT { public uint type; public InputUnion u; }

        [StructLayout(LayoutKind.Explicit)]
        private struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
            [FieldOffset(0)] public HARDWAREINPUT hi;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }

        [StructLayout(LayoutKind.Sequential)]
        private struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }

        [StructLayout(LayoutKind.Sequential)]
        private struct HARDWAREINPUT { public uint uMsg; public ushort wParamL, wParamH; }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct MONITORINFOEX
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string szDevice;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX lpmi);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern bool BitBlt(IntPtr hdcDest, int xD, int yD, int w, int h, IntPtr hdcSrc, int xS, int yS, int rop);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);

        // =====================================================================
        // DisplayConfig (SDR White Level)
        // =====================================================================
        private const uint QDC_ONLY_ACTIVE_PATHS = 2;
        private const int DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME = 1;
        private const int DISPLAYCONFIG_DEVICE_INFO_GET_SDR_WHITE_LEVEL = 11;

        [StructLayout(LayoutKind.Sequential)]
        private struct LUID { public uint LowPart; public int HighPart; }

        [StructLayout(LayoutKind.Sequential)]
        private struct DISPLAYCONFIG_RATIONAL { public uint Numerator, Denominator; }

        [StructLayout(LayoutKind.Sequential)]
        private struct DISPLAYCONFIG_PATH_SOURCE_INFO { public LUID adapterId; public uint id, modeInfoIdx, statusFlags; }

        [StructLayout(LayoutKind.Sequential)]
        private struct DISPLAYCONFIG_PATH_TARGET_INFO
        {
            public LUID adapterId;
            public uint id, modeInfoIdx, outputTechnology, rotation, scaling;
            public DISPLAYCONFIG_RATIONAL refreshRate;
            public uint scanLineOrdering;
            [MarshalAs(UnmanagedType.Bool)] public bool targetAvailable;
            public uint statusFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DISPLAYCONFIG_PATH_INFO { public DISPLAYCONFIG_PATH_SOURCE_INFO sourceInfo; public DISPLAYCONFIG_PATH_TARGET_INFO targetInfo; public uint flags; }

        [StructLayout(LayoutKind.Sequential)]
        private struct DISPLAYCONFIG_MODE_INFO
        {
            public uint infoType, id;
            public LUID adapterId;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 48)] public byte[] data;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DISPLAYCONFIG_DEVICE_INFO_HEADER { public int type; public uint size; public LUID adapterId; public uint id; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DISPLAYCONFIG_SOURCE_DEVICE_NAME
        {
            public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string viewGdiDeviceName;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DISPLAYCONFIG_SDR_WHITE_LEVEL { public DISPLAYCONFIG_DEVICE_INFO_HEADER header; public uint SDRWhiteLevel; }

        [DllImport("user32.dll")]
        private static extern int GetDisplayConfigBufferSizes(uint flags, out uint numPaths, out uint numModes);

        [DllImport("user32.dll")]
        private static extern int QueryDisplayConfig(uint flags, ref uint numPaths, [Out] DISPLAYCONFIG_PATH_INFO[] paths, ref uint numModes, [Out] DISPLAYCONFIG_MODE_INFO[] modes, IntPtr topo);

        [DllImport("user32.dll")]
        private static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_SOURCE_DEVICE_NAME req);

        [DllImport("user32.dll")]
        private static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_SDR_WHITE_LEVEL req);

        private static float GetMonitorSdrWhiteScale(string gdiName)
        {
            try
            {
                uint pc, mc;
                if (GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, out pc, out mc) != 0) return 1f;
                var paths = new DISPLAYCONFIG_PATH_INFO[pc];
                var modes = new DISPLAYCONFIG_MODE_INFO[mc];
                if (QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS, ref pc, paths, ref mc, modes, IntPtr.Zero) != 0) return 1f;
                for (int i = 0; i < pc; i++)
                {
                    var sn = new DISPLAYCONFIG_SOURCE_DEVICE_NAME();
                    sn.header.type = DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME;
                    sn.header.size = (uint)Marshal.SizeOf(typeof(DISPLAYCONFIG_SOURCE_DEVICE_NAME));
                    sn.header.adapterId = paths[i].sourceInfo.adapterId;
                    sn.header.id = paths[i].sourceInfo.id;
                    if (DisplayConfigGetDeviceInfo(ref sn) == 0 && string.Equals(sn.viewGdiDeviceName, gdiName, StringComparison.OrdinalIgnoreCase))
                    {
                        var wl = new DISPLAYCONFIG_SDR_WHITE_LEVEL();
                        wl.header.type = DISPLAYCONFIG_DEVICE_INFO_GET_SDR_WHITE_LEVEL;
                        wl.header.size = (uint)Marshal.SizeOf(typeof(DISPLAYCONFIG_SDR_WHITE_LEVEL));
                        wl.header.adapterId = paths[i].targetInfo.adapterId;
                        wl.header.id = paths[i].targetInfo.id;
                        if (DisplayConfigGetDeviceInfo(ref wl) == 0 && wl.SDRWhiteLevel >= 1000)
                            return wl.SDRWhiteLevel / 1000f;
                    }
                }
            }
            catch { }
            return 1f;
        }

        // =====================================================================
        // DXGI 1.5 / D3D11 / WIC COM Interop
        // =====================================================================
        private static readonly Guid IID_IDXGIFactory1 = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
        private static readonly Guid IID_IDXGIOutput1 = new Guid("00cddea8-939b-4b83-a340-a685226666cc");
        private static readonly Guid IID_IDXGIOutput5 = new Guid("80a07424-ab52-42eb-833c-0c42fd282d98");
        private static readonly Guid IID_ID3D11Texture2D = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
        private static readonly Guid CLSID_WICImagingFactory = new Guid("cacaf262-9370-4615-a13b-9f5539da4c0a");
        private static readonly Guid IID_IWICImagingFactory = new Guid("ec5ec8a9-c395-4314-9c77-54d7a935ff70");
        private static readonly Guid GUID_ContainerFormatWmp = new Guid("57a37caa-367a-4540-916b-f183c5093a4b");
        private static readonly Guid GUID_WICPixelFormat64bppRGBAHalf = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc93a");

        private const int DXGI_FORMAT_R16G16B16A16_FLOAT = 10;
        private const int DXGI_FORMAT_R10G10B10A2_UNORM = 24;
        private const int DXGI_FORMAT_B8G8R8A8_UNORM = 87;
        private const int DXGI_ERROR_NOT_FOUND = unchecked((int)0x887A0002);
        private const int DXGI_ERROR_WAIT_TIMEOUT = unchecked((int)0x887A0027);
        private const uint D3D11_SDK_VERSION = 7;
        private const uint D3D11_USAGE_STAGING = 3;
        private const uint D3D11_CPU_ACCESS_READ = 0x20000;
        private const uint D3D11_MAP_READ = 1;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DXGI_OUTPUT_DESC
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            public RECT DesktopCoordinates;
            public int AttachedToDesktop, Rotation;
            public IntPtr Monitor;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DXGI_OUTDUPL_POINTER_POSITION { public POINT Position; public int Visible; }

        [StructLayout(LayoutKind.Sequential)]
        private struct DXGI_OUTDUPL_FRAME_INFO
        {
            public long LastPresentTime, LastMouseUpdateTime;
            public uint AccumulatedFrames;
            public int RectsCoalesced, ProtectedContentMaskedOut;
            public DXGI_OUTDUPL_POINTER_POSITION PointerPosition;
            public uint TotalMetadataBufferSize, PointerShapeBufferSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DXGI_SAMPLE_DESC { public uint Count, Quality; }

        [StructLayout(LayoutKind.Sequential)]
        private struct D3D11_TEXTURE2D_DESC
        {
            public uint Width, Height, MipLevels, ArraySize, Format;
            public DXGI_SAMPLE_DESC SampleDesc;
            public uint Usage, BindFlags, CPUAccessFlags, MiscFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct D3D11_MAPPED_SUBRESOURCE { public IntPtr pData; public uint RowPitch, DepthPitch; }

        [DllImport("dxgi.dll")] private static extern int CreateDXGIFactory1(ref Guid riid, out IntPtr ppFactory);
        [DllImport("d3d11.dll")] private static extern int D3D11CreateDevice(IntPtr pAdapter, int driverType, IntPtr software, uint flags, IntPtr pFeatureLevels, uint featureLevels, uint sdkVersion, out IntPtr ppDevice, out uint pFeatureLevel, out IntPtr ppContext);
        [DllImport("ole32.dll")] private static extern int CoCreateInstance(ref Guid rclsid, IntPtr pUnkOuter, uint dwClsContext, ref Guid riid, out IntPtr ppv);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int EnumAdapters1Del(IntPtr p, uint i, out IntPtr a);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int EnumOutputsDel(IntPtr p, uint i, out IntPtr o);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int OutputGetDescDel(IntPtr p, out DXGI_OUTPUT_DESC d);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int DuplicateOutput1Del(IntPtr p, IntPtr dev, uint flags, uint cnt, [In] int[] fmts, out IntPtr dup);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int DuplicateOutputDel(IntPtr p, IntPtr dev, out IntPtr dup);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int AcquireNextFrameDel(IntPtr p, uint ms, out DXGI_OUTDUPL_FRAME_INFO info, out IntPtr res);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int ReleaseFrameDel(IntPtr p);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int CreateTexture2DDel(IntPtr p, ref D3D11_TEXTURE2D_DESC d, IntPtr init, out IntPtr tex);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void Tex2DGetDescDel(IntPtr p, out D3D11_TEXTURE2D_DESC d);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void CopyResourceDel(IntPtr p, IntPtr dst, IntPtr src);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int MapDel(IntPtr p, IntPtr res, uint sub, uint type, uint flags, out D3D11_MAPPED_SUBRESOURCE m);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void UnmapDel(IntPtr p, IntPtr res, uint sub);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int WicCreateEncoderDel(IntPtr p, ref Guid fmt, IntPtr v, out IntPtr enc);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int WicCreateStreamDel(IntPtr p, out IntPtr s);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int WicStreamInitDel(IntPtr p, [MarshalAs(UnmanagedType.LPWStr)] string fn, uint acc);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int WicEncInitDel(IntPtr p, IntPtr s, uint opt);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int WicEncNewFrameDel(IntPtr p, out IntPtr f, out IntPtr bag);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int WicEncCommitDel(IntPtr p);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int WicFrmInitDel(IntPtr p, IntPtr bag);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int WicFrmSetSizeDel(IntPtr p, uint w, uint h);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int WicFrmSetPixDel(IntPtr p, ref Guid fmt);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int WicFrmWriteDel(IntPtr p, uint lines, uint stride, uint total, IntPtr data);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int WicFrmCommitDel(IntPtr p);

        private static T VTable<T>(IntPtr ptr, int slot) where T : class
        {
            return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(ptr), slot * IntPtr.Size), typeof(T)) as T;
        }

        private static void SafeRelease(ref IntPtr ptr)
        {
            if (ptr != IntPtr.Zero) { Marshal.Release(ptr); ptr = IntPtr.Zero; }
        }

        private static bool SaveRgbaHalfAsJxr(string path, IntPtr pData, uint w, uint h, uint pitch)
        {
            IntPtr fac = IntPtr.Zero, stm = IntPtr.Zero, enc = IntPtr.Zero, frm = IntPtr.Zero, bag = IntPtr.Zero;
            try
            {
                Guid c = CLSID_WICImagingFactory, i = IID_IWICImagingFactory;
                if (CoCreateInstance(ref c, IntPtr.Zero, 1, ref i, out fac) < 0) return false;
                if (VTable<WicCreateStreamDel>(fac, 14)(fac, out stm) < 0) return false;
                if (VTable<WicStreamInitDel>(stm, 15)(stm, path, 0x40000000) < 0) return false;
                Guid wmp = GUID_ContainerFormatWmp;
                if (VTable<WicCreateEncoderDel>(fac, 8)(fac, ref wmp, IntPtr.Zero, out enc) < 0) return false;
                if (VTable<WicEncInitDel>(enc, 3)(enc, stm, 2) < 0) return false;
                if (VTable<WicEncNewFrameDel>(enc, 10)(enc, out frm, out bag) < 0) return false;
                if (VTable<WicFrmInitDel>(frm, 3)(frm, bag) < 0) return false;
                if (VTable<WicFrmSetSizeDel>(frm, 4)(frm, w, h) < 0) return false;
                Guid pf = GUID_WICPixelFormat64bppRGBAHalf;
                if (VTable<WicFrmSetPixDel>(frm, 6)(frm, ref pf) < 0) return false;
                if (VTable<WicFrmWriteDel>(frm, 10)(frm, h, pitch, pitch * h, pData) < 0) return false;
                if (VTable<WicFrmCommitDel>(frm, 12)(frm) < 0) return false;
                return VTable<WicEncCommitDel>(enc, 11)(enc) >= 0;
            }
            catch { return false; }
            finally
            {
                SafeRelease(ref bag); SafeRelease(ref frm); SafeRelease(ref enc); SafeRelease(ref stm); SafeRelease(ref fac);
            }
        }

        private static readonly float[] HalfTable = BuildHalfTable();
        private static float[] BuildHalfTable()
        {
            var t = new float[65536];
            for (int h = 0; h < 65536; h++)
            {
                int s = (h >> 15) & 1, e = (h >> 10) & 0x1F, m = h & 0x3FF;
                float v = (e == 0) ? (m == 0 ? 0f : (float)(m * Math.Pow(2, -24)))
                        : (e == 31 ? (m == 0 ? float.PositiveInfinity : float.NaN)
                        : (float)((1.0 + m / 1024.0) * Math.Pow(2, e - 15)));
                t[h] = s == 1 ? -v : v;
            }
            return t;
        }

        private static byte LinearToSrgb(float c)
        {
            if (float.IsNaN(c) || c <= 0f) return 0;
            if (c >= 1f) return 255;
            double s = (c <= 0.0031308f) ? (12.92 * c) : (1.055 * Math.Pow(c, 1.0 / 2.4) - 0.055);
            int v = (int)(s * 255.0 + 0.5);
            return (byte)(v < 0 ? 0 : (v > 255 ? 255 : v));
        }

        private static void ToneMap(float r, float g, float b, float invW, out byte r8, out byte g8, out byte b8)
        {
            r = Math.Max(0f, r * invW);
            g = Math.Max(0f, g * invW);
            b = Math.Max(0f, b * invW);
            float peak = Math.Max(r, Math.Max(g, b));
            const float knee = 0.85f;
            if (peak > knee)
            {
                float t = peak - knee;
                float sc = (knee + (1f - knee) * (t / (t + (1f - knee)))) / peak;
                r *= sc; g *= sc; b *= sc;
            }
            r8 = LinearToSrgb(r); g8 = LinearToSrgb(g); b8 = LinearToSrgb(b);
        }

        private static void SendKey(ushort vk, ushort scan, bool up, bool ext)
        {
            uint flags = (ext ? KEYEVENTF_EXTENDEDKEY : 0u) | (up ? KEYEVENTF_KEYUP : 0u);
            var inp = new INPUT[1];
            inp[0].type = INPUT_KEYBOARD;
            inp[0].u.ki = new KEYBDINPUT { wVk = vk, wScan = scan, dwFlags = flags };
            SendInput(1, inp, Marshal.SizeOf(typeof(INPUT)));
        }

        // =====================================================================
        // Public Entry Point
        // =====================================================================
        public static void Execute(AppConfig cfg)
        {
            // Dismiss any lingering OSD from a rapid previous capture before taking the new shot
            OsdManager.DismissExisting();

            string mode = (cfg.Mode ?? "hdr_png").Trim().ToLowerInvariant();
            switch (mode)
            {
                case "hdr_png":
                    RunDxgiDirect(cfg, saveJxr: false);
                    break;
                case "hdr_jxr":
                    RunDxgiDirect(cfg, saveJxr: true);
                    break;
                case "win_shift_s":
                    TriggerWinShiftS();
                    break;
                case "win_alt_prtsc":
                    SendKey(VK_LWIN, SCAN_LWIN, false, true);
                    SendKey(VK_LMENU, SCAN_LMENU, false, false);
                    Thread.Sleep(40);
                    SendKey(VK_SNAPSHOT, SCAN_SNAPSHOT, false, true);
                    Thread.Sleep(55);
                    SendKey(VK_SNAPSHOT, SCAN_SNAPSHOT, true, true);
                    Thread.Sleep(30);
                    SendKey(VK_LMENU, SCAN_LMENU, true, false);
                    SendKey(VK_LWIN, SCAN_LWIN, true, true);
                    Thread.Sleep(220);
                    OsdManager.Show(cfg, "已触发游戏 HDR 截屏", "Win + Alt + PrtSc（Xbox Game Bar）", "HDR", true);
                    break;
                case "win_prtsc":
                    SendKey(VK_LWIN, SCAN_LWIN, false, true);
                    Thread.Sleep(35);
                    SendKey(VK_SNAPSHOT, SCAN_SNAPSHOT, false, true);
                    Thread.Sleep(55);
                    SendKey(VK_SNAPSHOT, SCAN_SNAPSHOT, true, true);
                    Thread.Sleep(25);
                    SendKey(VK_LWIN, SCAN_LWIN, true, true);
                    Thread.Sleep(220);
                    OsdManager.Show(cfg, "已触发全屏保存截屏", "Win + PrtSc → 图片\\屏幕截图", "全屏", false);
                    break;
                case "prtsc":
                    SendKey(VK_SNAPSHOT, SCAN_SNAPSHOT, false, true);
                    Thread.Sleep(50);
                    SendKey(VK_SNAPSHOT, SCAN_SNAPSHOT, true, true);
                    Thread.Sleep(220);
                    OsdManager.Show(cfg, "已触发剪贴板截屏", "PrtSc → 已复制到剪贴板", "剪贴板", false);
                    break;
                case "gdi_single":
                    RunGdiDirect(cfg, allMonitors: false);
                    break;
                case "gdi_all":
                    RunGdiDirect(cfg, allMonitors: true);
                    break;
                default:
                    RunDxgiDirect(cfg, saveJxr: false);
                    break;
            }
        }

        private static void TriggerWinShiftS()
        {
            try
            {
                Process.Start(new ProcessStartInfo("ms-screenclip:") { UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden });
            }
            catch
            {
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

        private static void RunDxgiDirect(AppConfig cfg, bool saveJxr)
        {
            POINT cur;
            GetCursorPos(out cur);
            IntPtr hMon = MonitorFromPoint(cur, MONITOR_DEFAULTTONEAREST);
            var mi = new MONITORINFOEX { cbSize = Marshal.SizeOf(typeof(MONITORINFOEX)) };
            GetMonitorInfo(hMon, ref mi);

            string dir = cfg.GetEffectiveSaveDir();
            string stamp = "HDRShot_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            string pngPath = Path.Combine(dir, stamp + ".png");
            string jxrPath = Path.Combine(dir, stamp + ".jxr");

            int w, h;
            bool isHdr, jxrOk;
            if (!TryDxgiCapture(hMon, mi.szDevice, pngPath, jxrPath, saveJxr, cfg.CopyToClipboard, out w, out h, out isHdr, out jxrOk))
            {
                CaptureGdiRect(mi.rcMonitor.Left, mi.rcMonitor.Top, mi.rcMonitor.Right - mi.rcMonitor.Left, mi.rcMonitor.Bottom - mi.rcMonitor.Top, pngPath, cfg.CopyToClipboard, out w, out h);
                isHdr = false;
                jxrOk = false;
            }

            if (w > 0 && h > 0)
            {
                string tag = isHdr ? (jxrOk ? "HDR+JXR" : "HDR") : "SDR";
                string fmt = jxrOk ? "已保存 PNG+JXR" : "已保存 PNG";
                string clip = cfg.CopyToClipboard ? "并复制" : "";
                OsdManager.Show(cfg, "已截取屏幕", string.Format("{0}×{1} · {2}{3}", w, h, fmt, clip), tag, isHdr);
            }
        }

        private static void RunGdiDirect(AppConfig cfg, bool allMonitors)
        {
            int left, top, w, h;
            if (allMonitors)
            {
                left = GetSystemMetrics(SM_XVIRTUALSCREEN);
                top = GetSystemMetrics(SM_YVIRTUALSCREEN);
                w = GetSystemMetrics(SM_CXVIRTUALSCREEN);
                h = GetSystemMetrics(SM_CYVIRTUALSCREEN);
            }
            else
            {
                POINT cur; GetCursorPos(out cur);
                IntPtr hMon = MonitorFromPoint(cur, MONITOR_DEFAULTTONEAREST);
                var mi = new MONITORINFOEX { cbSize = Marshal.SizeOf(typeof(MONITORINFOEX)) };
                GetMonitorInfo(hMon, ref mi);
                left = mi.rcMonitor.Left; top = mi.rcMonitor.Top;
                w = mi.rcMonitor.Right - mi.rcMonitor.Left; h = mi.rcMonitor.Bottom - mi.rcMonitor.Top;
            }

            string dir = cfg.GetEffectiveSaveDir();
            string pngPath = Path.Combine(dir, "QuickShot_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".png");
            int capW, capH;
            CaptureGdiRect(left, top, w, h, pngPath, cfg.CopyToClipboard, out capW, out capH);

            if (capW > 0 && capH > 0)
            {
                string clip = cfg.CopyToClipboard ? "并复制" : "";
                OsdManager.Show(cfg, "已截取屏幕", string.Format("{0}×{1} · 已保存 PNG{2}", capW, capH, clip), allMonitors ? "双屏" : "SDR", false);
            }
        }

        private static void CaptureGdiRect(int left, int top, int w, int h, string pngPath, bool copyClip, out int outW, out int outH)
        {
            outW = w; outH = h;
            if (w <= 0 || h <= 0) return;
            using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    IntPtr dst = g.GetHdc(), src = GetDC(IntPtr.Zero);
                    try { BitBlt(dst, 0, 0, w, h, src, left, top, SRCCOPY | CAPTUREBLT); }
                    finally { ReleaseDC(IntPtr.Zero, src); g.ReleaseHdc(dst); }
                }
                bmp.Save(pngPath, ImageFormat.Png);
                if (copyClip) { try { Clipboard.SetDataObject(bmp, true, 5, 30); } catch { } }
            }
        }

        private static bool TryDxgiCapture(IntPtr targetMon, string gdiDev, string pngPath, string jxrPath, bool saveJxr, bool copyClip, out int outW, out int outH, out bool outIsHdr, out bool outJxrOk)
        {
            outW = 0; outH = 0; outIsHdr = false; outJxrOk = false;
            IntPtr fac = IntPtr.Zero, adp = IntPtr.Zero, outp = IntPtr.Zero, dev = IntPtr.Zero, ctx = IntPtr.Zero;
            IntPtr out5 = IntPtr.Zero, out1 = IntPtr.Zero, dupl = IntPtr.Zero, res = IntPtr.Zero, tex = IntPtr.Zero, stg = IntPtr.Zero;
            bool acq = false, mapped = false;
            try
            {
                Guid iidF = IID_IDXGIFactory1;
                if (CreateDXGIFactory1(ref iidF, out fac) < 0 || fac == IntPtr.Zero) return false;

                var enumA = VTable<EnumAdapters1Del>(fac, 12);
                for (uint ai = 0; ; ai++)
                {
                    IntPtr a; if (enumA(fac, ai, out a) < 0) break;
                    var enumO = VTable<EnumOutputsDel>(a, 7);
                    for (uint oi = 0; ; oi++)
                    {
                        IntPtr o; if (enumO(a, oi, out o) < 0) break;
                        DXGI_OUTPUT_DESC od;
                        if (VTable<OutputGetDescDel>(o, 7)(o, out od) >= 0 && od.Monitor == targetMon) { adp = a; outp = o; break; }
                        SafeRelease(ref o);
                    }
                    if (outp != IntPtr.Zero) break;
                    SafeRelease(ref a);
                }
                if (adp == IntPtr.Zero || outp == IntPtr.Zero) return false;

                uint fl;
                if (D3D11CreateDevice(adp, 0, IntPtr.Zero, 0, IntPtr.Zero, 0, D3D11_SDK_VERSION, out dev, out fl, out ctx) < 0) return false;

                Guid iid5 = IID_IDXGIOutput5;
                if (Marshal.QueryInterface(outp, ref iid5, out out5) >= 0 && out5 != IntPtr.Zero)
                {
                    int[] fmts = { DXGI_FORMAT_R16G16B16A16_FLOAT, DXGI_FORMAT_B8G8R8A8_UNORM, DXGI_FORMAT_R10G10B10A2_UNORM };
                    VTable<DuplicateOutput1Del>(out5, 26)(out5, dev, 0, (uint)fmts.Length, fmts, out dupl);
                }
                if (dupl == IntPtr.Zero)
                {
                    Guid iid1 = IID_IDXGIOutput1;
                    if (Marshal.QueryInterface(outp, ref iid1, out out1) >= 0 && out1 != IntPtr.Zero)
                        VTable<DuplicateOutputDel>(out1, 22)(out1, dev, out dupl);
                }
                if (dupl == IntPtr.Zero) return false;

                var acquire = VTable<AcquireNextFrameDel>(dupl, 8);
                var release = VTable<ReleaseFrameDel>(dupl, 14);
                for (int k = 0; k < 15; k++)
                {
                    DXGI_OUTDUPL_FRAME_INFO fi;
                    int hr = acquire(dupl, 150, out fi, out res);
                    if (hr >= 0 && res != IntPtr.Zero)
                    {
                        acq = true;
                        if (fi.LastPresentTime != 0 || fi.AccumulatedFrames > 0) break;
                        SafeRelease(ref res); release(dupl); acq = false;
                        Thread.Sleep(20); continue;
                    }
                    if (hr != DXGI_ERROR_WAIT_TIMEOUT) return false;
                    Thread.Sleep(20);
                }
                if (!acq) return false;

                Guid iidT = IID_ID3D11Texture2D;
                if (Marshal.QueryInterface(res, ref iidT, out tex) < 0 || tex == IntPtr.Zero) return false;
                D3D11_TEXTURE2D_DESC d;
                VTable<Tex2DGetDescDel>(tex, 10)(tex, out d);

                var sd = d;
                sd.Usage = D3D11_USAGE_STAGING; sd.BindFlags = 0; sd.CPUAccessFlags = D3D11_CPU_ACCESS_READ; sd.MiscFlags = 0; sd.MipLevels = 1; sd.ArraySize = 1;
                if (VTable<CreateTexture2DDel>(dev, 5)(dev, ref sd, IntPtr.Zero, out stg) < 0 || stg == IntPtr.Zero) return false;

                VTable<CopyResourceDel>(ctx, 47)(ctx, stg, tex);
                release(dupl); acq = false;

                D3D11_MAPPED_SUBRESOURCE map;
                if (VTable<MapDel>(ctx, 14)(ctx, stg, 0, D3D11_MAP_READ, 0, out map) < 0) return false;
                mapped = true;

                int w = (int)d.Width, h = (int)d.Height, pitch = (int)map.RowPitch;
                outW = w; outH = h;

                using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
                {
                    var bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                    try
                    {
                        if (d.Format == DXGI_FORMAT_R16G16B16A16_FLOAT)
                        {
                            outIsHdr = true;
                            if (saveJxr) outJxrOk = SaveRgbaHalfAsJxr(jxrPath, map.pData, d.Width, d.Height, map.RowPitch);
                            float sw = GetMonitorSdrWhiteScale(gdiDev);
                            float invW = 1f / (sw > 0.1f ? sw : 1f);
                            byte[] sr = new byte[w * 8], dr = new byte[w * 4];
                            float[] ht = HalfTable;
                            for (int y = 0; y < h; y++)
                            {
                                Marshal.Copy(IntPtr.Add(map.pData, y * pitch), sr, 0, sr.Length);
                                for (int x = 0; x < w; x++)
                                {
                                    int si = x * 8, di = x * 4;
                                    byte r8, g8, b8;
                                    ToneMap(ht[sr[si] | (sr[si + 1] << 8)], ht[sr[si + 2] | (sr[si + 3] << 8)], ht[sr[si + 4] | (sr[si + 5] << 8)], invW, out r8, out g8, out b8);
                                    dr[di] = b8; dr[di + 1] = g8; dr[di + 2] = r8; dr[di + 3] = 255;
                                }
                                Marshal.Copy(dr, 0, IntPtr.Add(bd.Scan0, y * bd.Stride), dr.Length);
                            }
                        }
                        else if (d.Format == DXGI_FORMAT_R10G10B10A2_UNORM)
                        {
                            byte[] sr = new byte[w * 4], dr = new byte[w * 4];
                            for (int y = 0; y < h; y++)
                            {
                                Marshal.Copy(IntPtr.Add(map.pData, y * pitch), sr, 0, sr.Length);
                                for (int x = 0; x < w; x++)
                                {
                                    int si = x * 4;
                                    uint pk = (uint)(sr[si] | (sr[si + 1] << 8) | (sr[si + 2] << 16) | (sr[si + 3] << 24));
                                    dr[si] = (byte)((((pk >> 20) & 0x3FF) * 255 + 511) / 1023);
                                    dr[si + 1] = (byte)((((pk >> 10) & 0x3FF) * 255 + 511) / 1023);
                                    dr[si + 2] = (byte)(((pk & 0x3FF) * 255 + 511) / 1023);
                                    dr[si + 3] = 255;
                                }
                                Marshal.Copy(dr, 0, IntPtr.Add(bd.Scan0, y * bd.Stride), dr.Length);
                            }
                        }
                        else
                        {
                            byte[] row = new byte[w * 4];
                            for (int y = 0; y < h; y++)
                            {
                                Marshal.Copy(IntPtr.Add(map.pData, y * pitch), row, 0, row.Length);
                                for (int x = 3; x < row.Length; x += 4) row[x] = 255;
                                Marshal.Copy(row, 0, IntPtr.Add(bd.Scan0, y * bd.Stride), row.Length);
                            }
                        }
                    }
                    finally { bmp.UnlockBits(bd); }

                    bmp.Save(pngPath, ImageFormat.Png);
                    if (copyClip) { try { Clipboard.SetDataObject(bmp, true, 5, 30); } catch { } }
                }
                return true;
            }
            catch { return false; }
            finally
            {
                if (mapped && ctx != IntPtr.Zero && stg != IntPtr.Zero) try { VTable<UnmapDel>(ctx, 15)(ctx, stg, 0); } catch { }
                if (acq && dupl != IntPtr.Zero) try { VTable<ReleaseFrameDel>(dupl, 14)(dupl); } catch { }
                SafeRelease(ref stg); SafeRelease(ref tex); SafeRelease(ref res); SafeRelease(ref dupl);
                SafeRelease(ref out1); SafeRelease(ref out5); SafeRelease(ref ctx); SafeRelease(ref dev);
                SafeRelease(ref outp); SafeRelease(ref adp); SafeRelease(ref fac);
            }
        }

        public static int RunSelfTest()
        {
            if (Marshal.SizeOf(typeof(INPUT)) != (IntPtr.Size == 8 ? 40 : 28)) return 2;
            Guid iid = IID_IDXGIFactory1; IntPtr fac;
            if (CreateDXGIFactory1(ref iid, out fac) < 0 || fac == IntPtr.Zero) return 3;
            SafeRelease(ref fac);
            return 0;
        }
    }
}
