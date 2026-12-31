using System;
using System.Runtime.InteropServices;

namespace OneClickShot
{
    internal static class RunnerProgram
    {
        private static readonly IntPtr DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = new IntPtr(-4);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr value);

        [STAThread]
        private static int Main(string[] args)
        {
            try { SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2); } catch { }

            if (args != null && args.Length > 0 && string.Equals(args[0], "--selftest", StringComparison.OrdinalIgnoreCase))
                return CaptureEngine.RunSelfTest();
            if (args != null && args.Length > 0 && string.Equals(args[0], "--hotkey-daemon", StringComparison.OrdinalIgnoreCase))
                return HotkeyService.RunDaemon();
            if (args != null && args.Length > 0 && string.Equals(args[0], "--hotkey-stop", StringComparison.OrdinalIgnoreCase))
            {
                HotkeyService.StopDaemon();
                HotkeyService.SetAutoStart(false);
                return 0;
            }

            try
            {
                AppConfig cfg = AppConfig.Load();
                if (args != null && args.Length > 0 && !args[0].StartsWith("-"))
                {
                    cfg.Mode = args[0].Trim();
                }
                CaptureEngine.Execute(cfg);
                return 0;
            }
            catch
            {
                return 1;
            }
        }
    }
}
