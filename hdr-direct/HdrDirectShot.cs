using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using ShotNotify;

namespace HdrDirectShot
{
    internal static class Program
    {
        // =====================================================================
        // Win32 / DPI / Monitor P/Invoke
        // =====================================================================
        private const uint MONITOR_DEFAULTTONEAREST = 2;
        private static readonly IntPtr DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = new IntPtr(-4);

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }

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

        [DllImport("user32.dll")]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr value);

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
        private static extern bool BitBlt(
            IntPtr hdcDest, int nXDest, int nYDest, int nWidth, int nHeight,
            IntPtr hdcSrc, int nXSrc, int nYSrc, int dwRop);

        private const int SRCCOPY = 0x00CC0020;
        private const int CAPTUREBLT = 0x40000000;

        // =====================================================================
        // DisplayConfig API (read real Windows SDR White Level for HDR monitor)
        // =====================================================================
        private const uint QDC_ONLY_ACTIVE_PATHS = 0x00000002;
        private const int DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME = 1;
        private const int DISPLAYCONFIG_DEVICE_INFO_GET_SDR_WHITE_LEVEL = 11;

        [StructLayout(LayoutKind.Sequential)]
        private struct LUID { public uint LowPart; public int HighPart; }

        [StructLayout(LayoutKind.Sequential)]
        private struct DISPLAYCONFIG_RATIONAL { public uint Numerator; public uint Denominator; }

        [StructLayout(LayoutKind.Sequential)]
        private struct DISPLAYCONFIG_PATH_SOURCE_INFO
        {
            public LUID adapterId;
            public uint id;
            public uint modeInfoIdx;
            public uint statusFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DISPLAYCONFIG_PATH_TARGET_INFO
        {
            public LUID adapterId;
            public uint id;
            public uint modeInfoIdx;
            public uint outputTechnology;
            public uint rotation;
            public uint scaling;
            public DISPLAYCONFIG_RATIONAL refreshRate;
            public uint scanLineOrdering;
            [MarshalAs(UnmanagedType.Bool)]
            public bool targetAvailable;
            public uint statusFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DISPLAYCONFIG_PATH_INFO
        {
            public DISPLAYCONFIG_PATH_SOURCE_INFO sourceInfo;
            public DISPLAYCONFIG_PATH_TARGET_INFO targetInfo;
            public uint flags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DISPLAYCONFIG_MODE_INFO
        {
            public uint infoType;
            public uint id;
            public LUID adapterId;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 48)]
            public byte[] data;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DISPLAYCONFIG_DEVICE_INFO_HEADER
        {
            public int type;
            public uint size;
            public LUID adapterId;
            public uint id;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DISPLAYCONFIG_SOURCE_DEVICE_NAME
        {
            public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string viewGdiDeviceName;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DISPLAYCONFIG_SDR_WHITE_LEVEL
        {
            public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
            public uint SDRWhiteLevel; // in 1/1000 of 80 nits (e.g. 3000 = 240 nits)
        }

        [DllImport("user32.dll")]
        private static extern int GetDisplayConfigBufferSizes(uint flags, out uint numPathArrayElements, out uint numModeInfoArrayElements);

        [DllImport("user32.dll")]
        private static extern int QueryDisplayConfig(
            uint flags,
            ref uint numPathArrayElements,
            [Out] DISPLAYCONFIG_PATH_INFO[] pathArray,
            ref uint numModeInfoArrayElements,
            [Out] DISPLAYCONFIG_MODE_INFO[] modeInfoArray,
            IntPtr currentTopologyId);

        [DllImport("user32.dll")]
        private static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_SOURCE_DEVICE_NAME requestPacket);

        [DllImport("user32.dll")]
        private static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_SDR_WHITE_LEVEL requestPacket);

        private static float GetMonitorSdrWhiteScale(string gdiDeviceName)
        {
            try
            {
                uint pathCount, modeCount;
                if (GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, out pathCount, out modeCount) != 0)
                    return 1.0f;

                var paths = new DISPLAYCONFIG_PATH_INFO[pathCount];
                var modes = new DISPLAYCONFIG_MODE_INFO[modeCount];
                if (QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero) != 0)
                    return 1.0f;

                for (int i = 0; i < pathCount; i++)
                {
                    var srcName = new DISPLAYCONFIG_SOURCE_DEVICE_NAME();
                    srcName.header.type = DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME;
                    srcName.header.size = (uint)Marshal.SizeOf(typeof(DISPLAYCONFIG_SOURCE_DEVICE_NAME));
                    srcName.header.adapterId = paths[i].sourceInfo.adapterId;
                    srcName.header.id = paths[i].sourceInfo.id;

                    if (DisplayConfigGetDeviceInfo(ref srcName) == 0 &&
                        string.Equals(srcName.viewGdiDeviceName, gdiDeviceName, StringComparison.OrdinalIgnoreCase))
                    {
                        var white = new DISPLAYCONFIG_SDR_WHITE_LEVEL();
                        white.header.type = DISPLAYCONFIG_DEVICE_INFO_GET_SDR_WHITE_LEVEL;
                        white.header.size = (uint)Marshal.SizeOf(typeof(DISPLAYCONFIG_SDR_WHITE_LEVEL));
                        white.header.adapterId = paths[i].targetInfo.adapterId;
                        white.header.id = paths[i].targetInfo.id;

                        if (DisplayConfigGetDeviceInfo(ref white) == 0 && white.SDRWhiteLevel >= 1000)
                        {
                            return white.SDRWhiteLevel / 1000.0f;
                        }
                    }
                }
            }
            catch { }
            return 1.0f;
        }

        // =====================================================================
        // DXGI 1.5 + D3D11 Raw COM Interop (zero external NuGet dependencies!)
        // =====================================================================
        private static readonly Guid IID_IDXGIFactory1 = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
        private static readonly Guid IID_IDXGIOutput1 = new Guid("00cddea8-939b-4b83-a340-a685226666cc");
        private static readonly Guid IID_IDXGIOutput5 = new Guid("80a07424-ab52-42eb-833c-0c42fd282d98");
        private static readonly Guid IID_ID3D11Texture2D = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");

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
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string DeviceName;
            public RECT DesktopCoordinates;
            public int AttachedToDesktop;
            public int Rotation;
            public IntPtr Monitor;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DXGI_OUTDUPL_POINTER_POSITION
        {
            public POINT Position;
            public int Visible;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DXGI_OUTDUPL_FRAME_INFO
        {
            public long LastPresentTime;
            public long LastMouseUpdateTime;
            public uint AccumulatedFrames;
            public int RectsCoalesced;
            public int ProtectedContentMaskedOut;
            public DXGI_OUTDUPL_POINTER_POSITION PointerPosition;
            public uint TotalMetadataBufferSize;
            public uint PointerShapeBufferSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DXGI_SAMPLE_DESC
        {
            public uint Count;
            public uint Quality;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct D3D11_TEXTURE2D_DESC
        {
            public uint Width;
            public uint Height;
            public uint MipLevels;
            public uint ArraySize;
            public uint Format;
            public DXGI_SAMPLE_DESC SampleDesc;
            public uint Usage;
            public uint BindFlags;
            public uint CPUAccessFlags;
            public uint MiscFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct D3D11_MAPPED_SUBRESOURCE
        {
            public IntPtr pData;
            public uint RowPitch;
            public uint DepthPitch;
        }

        [DllImport("dxgi.dll")]
        private static extern int CreateDXGIFactory1(ref Guid riid, out IntPtr ppFactory);

        [DllImport("d3d11.dll")]
        private static extern int D3D11CreateDevice(
            IntPtr pAdapter,
            int driverType,
            IntPtr software,
            uint flags,
            IntPtr pFeatureLevels,
            uint featureLevels,
            uint sdkVersion,
            out IntPtr ppDevice,
            out uint pFeatureLevel,
            out IntPtr ppImmediateContext);

        // COM vtable delegates
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int EnumAdapters1Del(IntPtr thisPtr, uint adapter, out IntPtr ppAdapter);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int EnumOutputsDel(IntPtr thisPtr, uint output, out IntPtr ppOutput);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int OutputGetDescDel(IntPtr thisPtr, out DXGI_OUTPUT_DESC pDesc);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int DuplicateOutput1Del(IntPtr thisPtr, IntPtr pDevice, uint flags, uint supportedFormatsCount, [In] int[] pSupportedFormats, out IntPtr ppOutputDuplication);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int DuplicateOutputDel(IntPtr thisPtr, IntPtr pDevice, out IntPtr ppOutputDuplication);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int AcquireNextFrameDel(IntPtr thisPtr, uint timeoutInMilliseconds, out DXGI_OUTDUPL_FRAME_INFO pFrameInfo, out IntPtr ppDesktopResource);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int ReleaseFrameDel(IntPtr thisPtr);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int CreateTexture2DDel(IntPtr thisPtr, ref D3D11_TEXTURE2D_DESC pDesc, IntPtr pInitialData, out IntPtr ppTexture2D);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate void Tex2DGetDescDel(IntPtr thisPtr, out D3D11_TEXTURE2D_DESC pDesc);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate void CopyResourceDel(IntPtr thisPtr, IntPtr pDstResource, IntPtr pSrcResource);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int MapDel(IntPtr thisPtr, IntPtr pResource, uint subresource, uint mapType, uint mapFlags, out D3D11_MAPPED_SUBRESOURCE pMappedResource);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate void UnmapDel(IntPtr thisPtr, IntPtr pResource, uint subresource);

        private static T GetVTableDelegate<T>(IntPtr comPtr, int slot) where T : class
        {
            IntPtr vtable = Marshal.ReadIntPtr(comPtr);
            IntPtr fnPtr = Marshal.ReadIntPtr(vtable, slot * IntPtr.Size);
            return Marshal.GetDelegateForFunctionPointer(fnPtr, typeof(T)) as T;
        }

        private static void SafeRelease(ref IntPtr ptr)
        {
            if (ptr != IntPtr.Zero)
            {
                Marshal.Release(ptr);
                ptr = IntPtr.Zero;
            }
        }

        // =====================================================================
        // WIC (Windows Imaging Component) COM Interop for true HDR .jxr saving
        // =====================================================================
        private static readonly Guid CLSID_WICImagingFactory = new Guid("cacaf262-9370-4615-a13b-9f5539da4c0a");
        private static readonly Guid IID_IWICImagingFactory = new Guid("ec5ec8a9-c395-4314-9c77-54d7a935ff70");
        private static readonly Guid GUID_ContainerFormatWmp = new Guid("57a37caa-367a-4540-916b-f183c5093a4b");
        private static readonly Guid GUID_WICPixelFormat64bppRGBAHalf = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc93a");

        private const uint CLSCTX_INPROC_SERVER = 1;
        private const uint GENERIC_WRITE = 0x40000000;
        private const uint WICBitmapEncoderNoCache = 0x00000002;

        [DllImport("ole32.dll")]
        private static extern int CoCreateInstance(
            ref Guid rclsid, IntPtr pUnkOuter, uint dwClsContext, ref Guid riid, out IntPtr ppv);

        // IWICImagingFactory vtable: CreateEncoder=8, CreateStream=14
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int WicCreateEncoderDel(IntPtr thisPtr, ref Guid guidContainerFormat, IntPtr pguidVendor, out IntPtr ppIEncoder);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int WicCreateStreamDel(IntPtr thisPtr, out IntPtr ppIWICStream);

        // IWICStream vtable: InitializeFromFilename=15
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int WicStreamInitFromFilenameDel(IntPtr thisPtr, [MarshalAs(UnmanagedType.LPWStr)] string wzFileName, uint dwDesiredAccess);

        // IWICBitmapEncoder vtable: Initialize=3, CreateNewFrame=10, Commit=11
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int WicEncoderInitializeDel(IntPtr thisPtr, IntPtr pIStream, uint cacheOption);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int WicEncoderCreateNewFrameDel(IntPtr thisPtr, out IntPtr ppIFrameEncode, out IntPtr ppIEncoderOptions);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int WicEncoderCommitDel(IntPtr thisPtr);

        // IWICBitmapFrameEncode vtable: Initialize=3, SetSize=4, SetPixelFormat=6, WritePixels=10, Commit=12
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int WicFrameInitializeDel(IntPtr thisPtr, IntPtr pIEncoderOptions);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int WicFrameSetSizeDel(IntPtr thisPtr, uint uiWidth, uint uiHeight);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int WicFrameSetPixelFormatDel(IntPtr thisPtr, ref Guid pPixelFormat);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int WicFrameWritePixelsDel(IntPtr thisPtr, uint lineCount, uint cbStride, uint cbBufferSize, IntPtr pbPixels);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int WicFrameCommitDel(IntPtr thisPtr);

        private static bool SaveRgbaHalfAsJxr(string path, IntPtr pData, uint width, uint height, uint rowPitch)
        {
            IntPtr factory = IntPtr.Zero;
            IntPtr stream = IntPtr.Zero;
            IntPtr encoder = IntPtr.Zero;
            IntPtr frame = IntPtr.Zero;
            IntPtr propBag = IntPtr.Zero;

            try
            {
                Guid clsid = CLSID_WICImagingFactory;
                Guid iid = IID_IWICImagingFactory;
                if (CoCreateInstance(ref clsid, IntPtr.Zero, CLSCTX_INPROC_SERVER, ref iid, out factory) < 0)
                    return false;

                var createStream = GetVTableDelegate<WicCreateStreamDel>(factory, 14);
                if (createStream(factory, out stream) < 0) return false;

                var initFile = GetVTableDelegate<WicStreamInitFromFilenameDel>(stream, 15);
                if (initFile(stream, path, GENERIC_WRITE) < 0) return false;

                Guid fmtWmp = GUID_ContainerFormatWmp;
                var createEnc = GetVTableDelegate<WicCreateEncoderDel>(factory, 8);
                if (createEnc(factory, ref fmtWmp, IntPtr.Zero, out encoder) < 0) return false;

                var encInit = GetVTableDelegate<WicEncoderInitializeDel>(encoder, 3);
                if (encInit(encoder, stream, WICBitmapEncoderNoCache) < 0) return false;

                var createFrame = GetVTableDelegate<WicEncoderCreateNewFrameDel>(encoder, 10);
                if (createFrame(encoder, out frame, out propBag) < 0) return false;

                var frameInit = GetVTableDelegate<WicFrameInitializeDel>(frame, 3);
                if (frameInit(frame, propBag) < 0) return false;

                var setSize = GetVTableDelegate<WicFrameSetSizeDel>(frame, 4);
                if (setSize(frame, width, height) < 0) return false;

                Guid pixFmt = GUID_WICPixelFormat64bppRGBAHalf;
                var setPixFmt = GetVTableDelegate<WicFrameSetPixelFormatDel>(frame, 6);
                if (setPixFmt(frame, ref pixFmt) < 0) return false;

                // Ensure tightly packed or exact rowPitch buffer for WritePixels
                uint totalBytes = rowPitch * height;
                var writePixels = GetVTableDelegate<WicFrameWritePixelsDel>(frame, 10);
                if (writePixels(frame, height, rowPitch, totalBytes, pData) < 0) return false;

                var frameCommit = GetVTableDelegate<WicFrameCommitDel>(frame, 12);
                if (frameCommit(frame) < 0) return false;

                var encCommit = GetVTableDelegate<WicEncoderCommitDel>(encoder, 11);
                return encCommit(encoder) >= 0;
            }
            catch
            {
                return false;
            }
            finally
            {
                SafeRelease(ref propBag);
                SafeRelease(ref frame);
                SafeRelease(ref encoder);
                SafeRelease(ref stream);
                SafeRelease(ref factory);
            }
        }

        // =====================================================================
        // IEEE-754 Half-Float (FP16) & HDR scRGB -> sRGB Tone Mapping
        // =====================================================================
        private static readonly float[] HalfToFloatTable = BuildHalfToFloatTable();

        private static float[] BuildHalfToFloatTable()
        {
            var table = new float[65536];
            for (int h = 0; h < 65536; h++)
            {
                int sign = (h >> 15) & 1;
                int exp = (h >> 10) & 0x1F;
                int mant = h & 0x3FF;
                float val;
                if (exp == 0)
                {
                    val = (mant == 0) ? 0.0f : (float)(mant * Math.Pow(2, -24));
                }
                else if (exp == 31)
                {
                    val = (mant == 0) ? float.PositiveInfinity : float.NaN;
                }
                else
                {
                    val = (float)((1.0 + mant / 1024.0) * Math.Pow(2, exp - 15));
                }
                table[h] = sign == 1 ? -val : val;
            }
            return table;
        }

        private static byte LinearToSrgbByte(float c)
        {
            if (float.IsNaN(c) || c <= 0.0f) return 0;
            if (c >= 1.0f) return 255;
            double s = (c <= 0.0031308f)
                ? (12.92 * c)
                : (1.055 * Math.Pow(c, 1.0 / 2.4) - 0.055);
            int v = (int)(s * 255.0 + 0.5);
            if (v < 0) return 0;
            if (v > 255) return 255;
            return (byte)v;
        }

        // C1-continuous highlight shoulder: preserves SDR [0..0.85] 1:1 while smoothly compressing HDR highlights > 0.85
        private static void ToneMapPixel(float r, float g, float b, float invSdrWhite, out byte outR, out byte outG, out byte outB)
        {
            r *= invSdrWhite;
            g *= invSdrWhite;
            b *= invSdrWhite;

            if (r < 0f) r = 0f;
            if (g < 0f) g = 0f;
            if (b < 0f) b = 0f;

            float peak = r > g ? (r > b ? r : b) : (g > b ? g : b);
            const float knee = 0.85f;
            if (peak > knee)
            {
                float t = peak - knee;
                float newPeak = knee + (1.0f - knee) * (t / (t + (1.0f - knee)));
                float scale = newPeak / peak;
                r *= scale;
                g *= scale;
                b *= scale;
            }

            outR = LinearToSrgbByte(r);
            outG = LinearToSrgbByte(g);
            outB = LinearToSrgbByte(b);
        }

        // =====================================================================
        // Core Capture Flow
        // =====================================================================
        private static bool GetDefaultSaveJxr()
        {
#if DEFAULT_SAVE_JXR
            return true;
#else
            return false;
#endif
        }

        [STAThread]
        private static int Main(string[] args)
        {
            try
            {
                SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
            }
            catch { }

            bool saveJxr = GetDefaultSaveJxr();
            bool copyClip = true;
            bool allowOsd = true;
            string customOutDir = null;
            string diagFile = null;

            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    string a = (args[i] ?? "").Trim().ToLowerInvariant();
                    if (a == "png" || a == "--png") saveJxr = false;
                    else if (a == "jxr" || a == "both" || a == "--jxr") saveJxr = true;
                    else if (a == "--noclip") copyClip = false;
                    else if (a == "--noosd" || a == "--silent") allowOsd = false;
                    else if (a == "--selftest") return RunSelfTest();
                    else if (a == "--outdir" && i + 1 < args.Length) customOutDir = args[++i];
                    else if (a == "--diagfile" && i + 1 < args.Length) diagFile = args[++i];
                }
            }

            try
            {
                CaptureMonitorAtCursor(saveJxr, copyClip, allowOsd, customOutDir, diagFile);
                return 0;
            }
            catch
            {
                return 1;
            }
        }

        private static int RunSelfTest()
        {
            // 1. Verify DXGI Factory
            Guid iid = IID_IDXGIFactory1;
            IntPtr factory;
            int hr = CreateDXGIFactory1(ref iid, out factory);
            if (hr < 0 || factory == IntPtr.Zero) return 2;
            SafeRelease(ref factory);

            // 2. Verify D3D11 CreateTexture2D / GetDesc / CopyResource / Map / Unmap vtable slots
            IntPtr dev = IntPtr.Zero, ctx = IntPtr.Zero, texA = IntPtr.Zero, texB = IntPtr.Zero;
            try
            {
                uint fl;
                if (D3D11CreateDevice(IntPtr.Zero, 1 /* D3D_DRIVER_TYPE_HARDWARE */, IntPtr.Zero, 0, IntPtr.Zero, 0, D3D11_SDK_VERSION, out dev, out fl, out ctx) < 0)
                    return 3;

                var desc = new D3D11_TEXTURE2D_DESC
                {
                    Width = 16, Height = 16, MipLevels = 1, ArraySize = 1,
                    Format = (uint)DXGI_FORMAT_R16G16B16A16_FLOAT,
                    SampleDesc = new DXGI_SAMPLE_DESC { Count = 1, Quality = 0 },
                    Usage = D3D11_USAGE_STAGING, BindFlags = 0, CPUAccessFlags = D3D11_CPU_ACCESS_READ, MiscFlags = 0
                };
                var createTex = GetVTableDelegate<CreateTexture2DDel>(dev, 5);
                if (createTex(dev, ref desc, IntPtr.Zero, out texA) < 0) return 4;
                if (createTex(dev, ref desc, IntPtr.Zero, out texB) < 0) return 5;

                D3D11_TEXTURE2D_DESC outDesc;
                GetVTableDelegate<Tex2DGetDescDel>(texA, 10)(texA, out outDesc);
                if (outDesc.Width != 16 || outDesc.Height != 16) return 6;

                GetVTableDelegate<CopyResourceDel>(ctx, 47)(ctx, texB, texA);

                D3D11_MAPPED_SUBRESOURCE mapped;
                if (GetVTableDelegate<MapDel>(ctx, 14)(ctx, texB, 0, D3D11_MAP_READ, 0, out mapped) < 0) return 7;
                GetVTableDelegate<UnmapDel>(ctx, 15)(ctx, texB, 0);
            }
            finally
            {
                SafeRelease(ref texB);
                SafeRelease(ref texA);
                SafeRelease(ref ctx);
                SafeRelease(ref dev);
            }

            // 3. Verify WIC 64bppRGBAHalf -> .jxr encoder vtable slots with synthetic 16x16 FP16 buffer
            string tmpJxr = Path.Combine(Path.GetTempPath(), "hdrshot_selftest_" + Guid.NewGuid().ToString("N") + ".jxr");
            IntPtr buf = Marshal.AllocHGlobal(16 * 16 * 8);
            try
            {
                // Fill with 1.0f in FP16 (0x3C00)
                byte[] row = new byte[16 * 8];
                for (int i = 0; i < row.Length; i += 2) { row[i] = 0x00; row[i + 1] = 0x3C; }
                for (int y = 0; y < 16; y++) Marshal.Copy(row, 0, IntPtr.Add(buf, y * 16 * 8), row.Length);

                if (!SaveRgbaHalfAsJxr(tmpJxr, buf, 16, 16, 16 * 8)) return 8;
                if (!File.Exists(tmpJxr) || new FileInfo(tmpJxr).Length < 100) return 9;
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
                try { if (File.Exists(tmpJxr)) File.Delete(tmpJxr); } catch { }
            }

            // 4. Verify ToneMap math
            byte r8, g8, b8;
            ToneMapPixel(1.0f, 0.5f, 3.0f, 1.0f, out r8, out g8, out b8);
            if (b8 < r8 || r8 < g8 || b8 < 200) return 10;

            return 0;
        }

        private static string GetOutputDirectory(string customOutDir)
        {
            if (!string.IsNullOrWhiteSpace(customOutDir))
            {
                Directory.CreateDirectory(customOutDir);
                return customOutDir;
            }
            string picturesDir = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            if (string.IsNullOrEmpty(picturesDir))
            {
                picturesDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    "Pictures");
            }
            string saveDir = Path.Combine(picturesDir, "Screenshots");
            Directory.CreateDirectory(saveDir);
            return saveDir;
        }

        private static void CaptureMonitorAtCursor(bool saveJxr, bool copyClip, bool allowOsd, string customOutDir, string diagFile)
        {
            POINT cursor;
            GetCursorPos(out cursor);
            IntPtr targetMonitor = MonitorFromPoint(cursor, MONITOR_DEFAULTTONEAREST);

            var mi = new MONITORINFOEX { cbSize = Marshal.SizeOf(typeof(MONITORINFOEX)) };
            GetMonitorInfo(targetMonitor, ref mi);

            string saveDir = GetOutputDirectory(customOutDir);
            string baseName = "HDRShot_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            string pngPath = Path.Combine(saveDir, baseName + ".png");
            string jxrPath = Path.Combine(saveDir, baseName + ".jxr");

            int capW = 0, capH = 0;
            bool isHdr = false;
            bool jxrSaved = false;

            if (!TryCaptureDxgi(targetMonitor, mi.szDevice, pngPath, jxrPath, saveJxr, copyClip, diagFile, out capW, out capH, out isHdr, out jxrSaved))
            {
                if (!string.IsNullOrEmpty(diagFile))
                    File.AppendAllText(diagFile, "Fallback=GDI\r\n");
                // Graceful GDI fallback if DXGI duplication is temporarily unavailable
                CaptureGdiFallback(mi.rcMonitor, pngPath, copyClip, out capW, out capH);
            }

            if (allowOsd && capW > 0 && capH > 0)
            {
                string tag = isHdr ? (jxrSaved ? "HDR+JXR" : "HDR") : "SDR";
                string fmtText = jxrSaved ? "已保存 PNG+JXR" : "已保存 PNG";
                string clipText = copyClip ? "并复制" : "";
                string subtitle = string.Format("{0}×{1} · {2}{3}", capW, capH, fmtText, clipText);
                ShotOsd.ShowIfEnabled("已截取屏幕", subtitle, tag, isHdr);
            }
        }

        private static bool TryCaptureDxgi(IntPtr targetMonitor, string gdiDeviceName, string pngPath, string jxrPath, bool saveJxr, bool copyClip, string diagFile, out int outW, out int outH, out bool outIsHdr, out bool outJxrSaved)
        {
            outW = 0; outH = 0; outIsHdr = false; outJxrSaved = false;
            IntPtr factory = IntPtr.Zero;
            IntPtr chosenAdapter = IntPtr.Zero;
            IntPtr chosenOutput = IntPtr.Zero;
            IntPtr device = IntPtr.Zero;
            IntPtr context = IntPtr.Zero;
            IntPtr output5 = IntPtr.Zero;
            IntPtr output1 = IntPtr.Zero;
            IntPtr dupl = IntPtr.Zero;
            IntPtr desktopRes = IntPtr.Zero;
            IntPtr srcTex = IntPtr.Zero;
            IntPtr stagingTex = IntPtr.Zero;
            bool frameAcquired = false;
            bool mapped = false;

            try
            {
                Action<string> log = msg => { if (!string.IsNullOrEmpty(diagFile)) File.AppendAllText(diagFile, msg + "\r\n"); };
                Guid iidFactory = IID_IDXGIFactory1;
                int hrFact = CreateDXGIFactory1(ref iidFactory, out factory);
                if (hrFact < 0 || factory == IntPtr.Zero) { log("Fail:Factory hr=0x" + hrFact.ToString("X8")); return false; }

                var enumAdapters = GetVTableDelegate<EnumAdapters1Del>(factory, 12);
                for (uint aIdx = 0; ; aIdx++)
                {
                    IntPtr adapter;
                    int hrA = enumAdapters(factory, aIdx, out adapter);
                    if (hrA == DXGI_ERROR_NOT_FOUND || hrA < 0) break;

                    var enumOutputs = GetVTableDelegate<EnumOutputsDel>(adapter, 7);
                    for (uint oIdx = 0; ; oIdx++)
                    {
                        IntPtr output;
                        int hrO = enumOutputs(adapter, oIdx, out output);
                        if (hrO == DXGI_ERROR_NOT_FOUND || hrO < 0) break;

                        var getDesc = GetVTableDelegate<OutputGetDescDel>(output, 7);
                        DXGI_OUTPUT_DESC oDesc;
                        if (getDesc(output, out oDesc) >= 0 && oDesc.Monitor == targetMonitor)
                        {
                            chosenAdapter = adapter;
                            chosenOutput = output;
                            break;
                        }
                        SafeRelease(ref output);
                    }

                    if (chosenOutput != IntPtr.Zero) break;
                    SafeRelease(ref adapter);
                }

                if (chosenAdapter == IntPtr.Zero || chosenOutput == IntPtr.Zero) { log("Fail:NoMatchingOutput"); return false; }

                uint featureLevel;
                int hrDev = D3D11CreateDevice(chosenAdapter, 0, IntPtr.Zero, 0, IntPtr.Zero, 0, D3D11_SDK_VERSION, out device, out featureLevel, out context);
                if (hrDev < 0) { log("Fail:D3D11CreateDevice hr=0x" + hrDev.ToString("X8")); return false; }

                // Prefer IDXGIOutput5::DuplicateOutput1 (supports 16-bit float HDR!)
                Guid iidOut5 = IID_IDXGIOutput5;
                int hrQ5 = Marshal.QueryInterface(chosenOutput, ref iidOut5, out output5);
                if (hrQ5 >= 0 && output5 != IntPtr.Zero)
                {
                    int[] formats = new[] {
                        DXGI_FORMAT_R16G16B16A16_FLOAT,
                        DXGI_FORMAT_B8G8R8A8_UNORM,
                        DXGI_FORMAT_R10G10B10A2_UNORM
                    };
                    var dup1 = GetVTableDelegate<DuplicateOutput1Del>(output5, 26);
                    int hrDup1 = dup1(output5, device, 0, (uint)formats.Length, formats, out dupl);
                    log("Dup1 hr=0x" + hrDup1.ToString("X8"));
                }

                // Fallback to IDXGIOutput1::DuplicateOutput if needed
                if (dupl == IntPtr.Zero)
                {
                    Guid iidOut1 = IID_IDXGIOutput1;
                    if (Marshal.QueryInterface(chosenOutput, ref iidOut1, out output1) >= 0 && output1 != IntPtr.Zero)
                    {
                        var dup = GetVTableDelegate<DuplicateOutputDel>(output1, 22);
                        int hrDup = dup(output1, device, out dupl);
                        log("Dup0 hr=0x" + hrDup.ToString("X8"));
                    }
                }

                if (dupl == IntPtr.Zero) { log("Fail:NoDupl"); return false; }

                var acquire = GetVTableDelegate<AcquireNextFrameDel>(dupl, 8);
                var releaseFrame = GetVTableDelegate<ReleaseFrameDel>(dupl, 14);

                // Acquire desktop frame: skip pointer-only / empty frames (LastPresentTime == 0)
                for (int attempt = 0; attempt < 15; attempt++)
                {
                    DXGI_OUTDUPL_FRAME_INFO frameInfo;
                    int hr = acquire(dupl, 150, out frameInfo, out desktopRes);
                    if (hr >= 0 && desktopRes != IntPtr.Zero)
                    {
                        frameAcquired = true;
                        if (frameInfo.LastPresentTime != 0 || frameInfo.AccumulatedFrames > 0)
                        {
                            if (!string.IsNullOrEmpty(diagFile))
                                File.AppendAllText(diagFile, string.Format("Attempt={0} LastPresentTime={1} AccFrames={2}\r\n", attempt, frameInfo.LastPresentTime, frameInfo.AccumulatedFrames));
                            break;
                        }
                        // First frame often only carries cursor metadata (LastPresentTime == 0); release and wait for actual image frame
                        SafeRelease(ref desktopRes);
                        releaseFrame(dupl);
                        frameAcquired = false;
                        Thread.Sleep(20);
                        continue;
                    }
                    if (hr != DXGI_ERROR_WAIT_TIMEOUT) return false;
                    Thread.Sleep(20);
                }

                if (!frameAcquired) { log("Fail:NoFrameAcquired"); return false; }

                Guid iidTex = IID_ID3D11Texture2D;
                if (Marshal.QueryInterface(desktopRes, ref iidTex, out srcTex) < 0 || srcTex == IntPtr.Zero)
                    return false;

                var getTexDesc = GetVTableDelegate<Tex2DGetDescDel>(srcTex, 10);
                D3D11_TEXTURE2D_DESC desc;
                getTexDesc(srcTex, out desc);

                if (!string.IsNullOrEmpty(diagFile))
                    File.AppendAllText(diagFile, string.Format("Format={0} Size={1}x{2} Device={3}\r\n", desc.Format, desc.Width, desc.Height, gdiDeviceName));

                var stagingDesc = desc;
                stagingDesc.Usage = D3D11_USAGE_STAGING;
                stagingDesc.BindFlags = 0;
                stagingDesc.CPUAccessFlags = D3D11_CPU_ACCESS_READ;
                stagingDesc.MiscFlags = 0;
                stagingDesc.MipLevels = 1;
                stagingDesc.ArraySize = 1;

                var createTex = GetVTableDelegate<CreateTexture2DDel>(device, 5);
                if (createTex(device, ref stagingDesc, IntPtr.Zero, out stagingTex) < 0 || stagingTex == IntPtr.Zero)
                    return false;

                var copyRes = GetVTableDelegate<CopyResourceDel>(context, 47);
                copyRes(context, stagingTex, srcTex);

                // Release DXGI frame promptly after GPU copy
                releaseFrame(dupl);
                frameAcquired = false;

                var mapFn = GetVTableDelegate<MapDel>(context, 14);
                D3D11_MAPPED_SUBRESOURCE mappedRes;
                if (mapFn(context, stagingTex, 0, D3D11_MAP_READ, 0, out mappedRes) < 0)
                    return false;
                mapped = true;

                int w = (int)desc.Width;
                int h = (int)desc.Height;
                int pitch = (int)mappedRes.RowPitch;
                outW = w;
                outH = h;

                using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
                {
                    var bmpData = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                    try
                    {
                        if (desc.Format == DXGI_FORMAT_R16G16B16A16_FLOAT)
                        {
                            outIsHdr = true;
                            // Optional: save native 16-bit HDR .jxr via WIC
                            if (saveJxr)
                            {
                                bool jxrOk = SaveRgbaHalfAsJxr(jxrPath, mappedRes.pData, desc.Width, desc.Height, mappedRes.RowPitch);
                                outJxrSaved = jxrOk;
                                if (!string.IsNullOrEmpty(diagFile))
                                    File.AppendAllText(diagFile, "SaveJxr=" + jxrOk + "\r\n");
                            }

                            // Tone-map FP16 scRGB -> sRGB 8-bit PNG
                            float sdrWhiteScale = GetMonitorSdrWhiteScale(gdiDeviceName);
                            if (!string.IsNullOrEmpty(diagFile))
                                File.AppendAllText(diagFile, "SdrWhiteScale=" + sdrWhiteScale + "\r\n");
                            float invWhite = 1.0f / (sdrWhiteScale > 0.1f ? sdrWhiteScale : 1.0f);

                            byte[] srcRow = new byte[w * 8];
                            byte[] dstRow = new byte[w * 4];
                            float[] h2f = HalfToFloatTable;

                            for (int y = 0; y < h; y++)
                            {
                                Marshal.Copy(IntPtr.Add(mappedRes.pData, y * pitch), srcRow, 0, srcRow.Length);
                                for (int x = 0; x < w; x++)
                                {
                                    int si = x * 8;
                                    ushort hrVal = (ushort)(srcRow[si] | (srcRow[si + 1] << 8));
                                    ushort hgVal = (ushort)(srcRow[si + 2] | (srcRow[si + 3] << 8));
                                    ushort hbVal = (ushort)(srcRow[si + 4] | (srcRow[si + 5] << 8));

                                    byte r8, g8, b8;
                                    ToneMapPixel(h2f[hrVal], h2f[hgVal], h2f[hbVal], invWhite, out r8, out g8, out b8);

                                    int di = x * 4;
                                    dstRow[di] = b8;
                                    dstRow[di + 1] = g8;
                                    dstRow[di + 2] = r8;
                                    dstRow[di + 3] = 255;
                                }
                                Marshal.Copy(dstRow, 0, IntPtr.Add(bmpData.Scan0, y * bmpData.Stride), dstRow.Length);
                            }
                        }
                        else if (desc.Format == DXGI_FORMAT_R10G10B10A2_UNORM)
                        {
                            byte[] srcRow = new byte[w * 4];
                            byte[] dstRow = new byte[w * 4];
                            for (int y = 0; y < h; y++)
                            {
                                Marshal.Copy(IntPtr.Add(mappedRes.pData, y * pitch), srcRow, 0, srcRow.Length);
                                for (int x = 0; x < w; x++)
                                {
                                    int si = x * 4;
                                    uint packed = (uint)(srcRow[si] | (srcRow[si + 1] << 8) | (srcRow[si + 2] << 16) | (srcRow[si + 3] << 24));
                                    byte r8 = (byte)(((packed & 0x3FF) * 255 + 511) / 1023);
                                    byte g8 = (byte)((((packed >> 10) & 0x3FF) * 255 + 511) / 1023);
                                    byte b8 = (byte)((((packed >> 20) & 0x3FF) * 255 + 511) / 1023);
                                    dstRow[si] = b8;
                                    dstRow[si + 1] = g8;
                                    dstRow[si + 2] = r8;
                                    dstRow[si + 3] = 255;
                                }
                                Marshal.Copy(dstRow, 0, IntPtr.Add(bmpData.Scan0, y * bmpData.Stride), dstRow.Length);
                            }
                        }
                        else
                        {
                            // Standard BGRA8 SDR
                            byte[] row = new byte[w * 4];
                            for (int y = 0; y < h; y++)
                            {
                                Marshal.Copy(IntPtr.Add(mappedRes.pData, y * pitch), row, 0, row.Length);
                                // Ensure alpha = 255
                                for (int x = 3; x < row.Length; x += 4) row[x] = 255;
                                Marshal.Copy(row, 0, IntPtr.Add(bmpData.Scan0, y * bmpData.Stride), row.Length);
                            }
                        }
                    }
                    finally
                    {
                        bmp.UnlockBits(bmpData);
                    }

                    bmp.Save(pngPath, ImageFormat.Png);

                    if (copyClip)
                    {
                        try
                        {
                            Clipboard.SetDataObject(bmp, true, 5, 30);
                        }
                        catch { }
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                if (!string.IsNullOrEmpty(diagFile))
                    File.AppendAllText(diagFile, "Exception=" + ex.ToString() + "\r\n");
                return false;
            }
            finally
            {
                if (mapped && context != IntPtr.Zero && stagingTex != IntPtr.Zero)
                {
                    try
                    {
                        var unmapFn = GetVTableDelegate<UnmapDel>(context, 15);
                        unmapFn(context, stagingTex, 0);
                    }
                    catch { }
                }
                if (frameAcquired && dupl != IntPtr.Zero)
                {
                    try
                    {
                        var releaseFrame = GetVTableDelegate<ReleaseFrameDel>(dupl, 14);
                        releaseFrame(dupl);
                    }
                    catch { }
                }
                SafeRelease(ref stagingTex);
                SafeRelease(ref srcTex);
                SafeRelease(ref desktopRes);
                SafeRelease(ref dupl);
                SafeRelease(ref output1);
                SafeRelease(ref output5);
                SafeRelease(ref context);
                SafeRelease(ref device);
                SafeRelease(ref chosenOutput);
                SafeRelease(ref chosenAdapter);
                SafeRelease(ref factory);
            }
        }

        private static void CaptureGdiFallback(RECT rc, string pngPath, bool copyClip, out int outW, out int outH)
        {
            int w = rc.Right - rc.Left;
            int h = rc.Bottom - rc.Top;
            outW = w;
            outH = h;
            if (w <= 0 || h <= 0) return;

            using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    IntPtr hdcDest = g.GetHdc();
                    IntPtr hdcSrc = GetDC(IntPtr.Zero);
                    try
                    {
                        BitBlt(hdcDest, 0, 0, w, h, hdcSrc, rc.Left, rc.Top, SRCCOPY | CAPTUREBLT);
                    }
                    finally
                    {
                        ReleaseDC(IntPtr.Zero, hdcSrc);
                        g.ReleaseHdc(hdcDest);
                    }
                }
                bmp.Save(pngPath, ImageFormat.Png);
                if (copyClip)
                {
                    try { Clipboard.SetDataObject(bmp, true, 5, 30); } catch { }
                }
            }
        }
    }
}
