using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace OneClickShot
{
    internal static class ConfigProgram
    {
        private static readonly IntPtr DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = new IntPtr(-4);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr value);

        [STAThread]
        private static void Main()
        {
            try { SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new FluentConfigForm());
        }
    }

    internal sealed class UiPalette
    {
        public bool Dark;
        public Color Canvas, Sidebar, Card, CardBorder, Divider;
        public Color TextPrimary, TextSecondary, TextMuted;
        public Color Accent, AccentHover, AccentSoft;
        public Color BtnBg, BtnHover, BtnBorder;
        public Color RowHover, RowSelected;
        public Color OkBg, OkFg, HdrBg, HdrFg, TagBg, TagFg;
        public Color TrackBg;

        public static UiPalette Create(bool dark)
        {
            if (!dark)
            {
                return new UiPalette
                {
                    Dark = false,
                    Canvas        = Color.FromArgb(246, 250, 254),
                    Sidebar       = Color.FromArgb(236, 244, 252),
                    Card          = Color.FromArgb(255, 255, 255),
                    CardBorder    = Color.FromArgb(218, 232, 246),
                    Divider       = Color.FromArgb(224, 236, 248),
                    TextPrimary   = Color.FromArgb(15, 23, 42),
                    TextSecondary = Color.FromArgb(71, 85, 105),
                    TextMuted     = Color.FromArgb(148, 163, 184),
                    Accent        = Color.FromArgb(14, 165, 233),
                    AccentHover   = Color.FromArgb(2, 132, 199),
                    AccentSoft    = Color.FromArgb(224, 242, 254),
                    BtnBg         = Color.FromArgb(248, 250, 252),
                    BtnHover      = Color.FromArgb(238, 244, 251),
                    BtnBorder     = Color.FromArgb(203, 213, 225),
                    RowHover      = Color.FromArgb(244, 248, 253),
                    RowSelected   = Color.FromArgb(228, 242, 254),
                    OkBg          = Color.FromArgb(220, 252, 231),
                    OkFg          = Color.FromArgb(21, 128, 61),
                    HdrBg         = Color.FromArgb(254, 243, 199),
                    HdrFg         = Color.FromArgb(180, 83, 9),
                    TagBg         = Color.FromArgb(241, 245, 249),
                    TagFg         = Color.FromArgb(71, 85, 105),
                    TrackBg       = Color.FromArgb(220, 227, 236)
                };
            }
            return new UiPalette
            {
                Dark = true,
                Canvas        = Color.FromArgb(17, 22, 34),
                Sidebar       = Color.FromArgb(13, 17, 26),
                Card          = Color.FromArgb(26, 33, 48),
                CardBorder    = Color.FromArgb(42, 52, 72),
                Divider       = Color.FromArgb(38, 48, 66),
                TextPrimary   = Color.FromArgb(248, 250, 252),
                TextSecondary = Color.FromArgb(148, 163, 184),
                TextMuted     = Color.FromArgb(100, 116, 139),
                Accent        = Color.FromArgb(14, 165, 233),
                AccentHover   = Color.FromArgb(56, 189, 248),
                AccentSoft    = Color.FromArgb(23, 42, 66),
                BtnBg         = Color.FromArgb(34, 43, 62),
                BtnHover      = Color.FromArgb(46, 58, 82),
                BtnBorder     = Color.FromArgb(56, 68, 92),
                RowHover      = Color.FromArgb(32, 40, 58),
                RowSelected   = Color.FromArgb(24, 52, 84),
                OkBg          = Color.FromArgb(18, 53, 36),
                OkFg          = Color.FromArgb(74, 222, 128),
                HdrBg         = Color.FromArgb(58, 44, 16),
                HdrFg         = Color.FromArgb(253, 224, 71),
                TagBg         = Color.FromArgb(37, 46, 63),
                TagFg         = Color.FromArgb(148, 163, 184),
                TrackBg       = Color.FromArgb(42, 52, 72)
            };
        }
    }

    internal sealed class DragPositionForm : Form
    {
        private readonly OsdManager.RECT _work;
        private readonly Bitmap _card;
        private Point _dragStartMouse;
        private Point _dragStartLoc;
        private bool _dragging;
        public double ResultXRatio { get; private set; }
        public double ResultYRatio { get; private set; }

        public DragPositionForm(AppConfig cfg)
        {
            float scale;
            OsdManager.PickTargetMonitor(cfg.MonitorTarget, out _work, out scale);
            bool dark = OsdManager.IsDarkTheme(cfg);
            _card = OsdManager.RenderOsdCard(scale, dark, "拖动此浮窗到理想位置", "双击或按 Enter 保存 · 按 Esc 取消", "预览", true);

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            BackColor = Color.Magenta;
            TransparencyKey = Color.Magenta;
            ClientSize = new Size(_card.Width, _card.Height);
            Cursor = Cursors.SizeAll;

            int x, y;
            OsdManager.ComputePosition(cfg, _work, _card.Width, _card.Height, scale, out x, out y);
            Location = new Point(x, y);

            KeyPreview = true;
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) CommitAndClose();
                else if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
            };
            DoubleClick += (s, e) => CommitAndClose();
            MouseDown += (s, e) => { if (e.Button == MouseButtons.Left) { _dragging = true; _dragStartMouse = Cursor.Position; _dragStartLoc = Location; } };
            MouseMove += (s, e) =>
            {
                if (!_dragging) return;
                Point cur = Cursor.Position;
                int nx = Math.Max(_work.Left, Math.Min(_work.Right - Width, _dragStartLoc.X + (cur.X - _dragStartMouse.X)));
                int ny = Math.Max(_work.Top, Math.Min(_work.Bottom - Height, _dragStartLoc.Y + (cur.Y - _dragStartMouse.Y)));
                int cx = _work.Left + (_work.Right - _work.Left - Width) / 2;
                int cy = _work.Top + (_work.Bottom - _work.Top - Height) / 2;
                if (Math.Abs(nx - cx) <= 18) nx = cx;
                if (Math.Abs(ny - cy) <= 18) ny = cy;
                Location = new Point(nx, ny);
            };
            MouseUp += (s, e) => { _dragging = false; };
        }

        private void CommitAndClose()
        {
            int mw = Math.Max(1, (_work.Right - _work.Left) - Width);
            int mh = Math.Max(1, (_work.Bottom - _work.Top) - Height);
            ResultXRatio = Math.Max(0.0, Math.Min(1.0, (Location.X - _work.Left) / (double)mw));
            ResultYRatio = Math.Max(0.0, Math.Min(1.0, (Location.Y - _work.Top) / (double)mh));
            DialogResult = DialogResult.OK;
            Close();
        }

        protected override void OnPaint(PaintEventArgs e) { e.Graphics.DrawImageUnscaled(_card, 0, 0); }
        protected override void Dispose(bool d) { if (d && _card != null) _card.Dispose(); base.Dispose(d); }
    }

    public sealed class FluentConfigForm : Form
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr hIcon);

        private const int WM_DPICHANGED = 0x02E0;

        private enum HitKind
        {
            None, Tab, ModeRow, BrowseDir, ResetDir, OpenDir, ToggleClip, CopyExe,
            ToggleOsd, MonitorBtn, PosBtn, DragPos, ThemeBtn, ZoomBtn, SliderDuration,
            ToggleSound, PresetBtn, BrowseSound, ClearSound, SliderVolume, TestSound,
            TestAll, RunNow, CloseBtn, HotkeyBtn
        }

        private struct HitBox
        {
            public HitKind Kind;
            public int Param;
            public RectangleF Rect;
            public bool Enabled;
        }

        private sealed class ModeInfo
        {
            public string Key, Title, Desc, Badge1, Badge2;
            public bool IsHdr, IsZeroKey;
            public ModeInfo(string k, string t, string d, string b1, string b2, bool hdr, bool zk)
            { Key = k; Title = t; Desc = d; Badge1 = b1; Badge2 = b2; IsHdr = hdr; IsZeroKey = zk; }
        }

        private static readonly ModeInfo[] Modes = {
            new ModeInfo("hdr_png",       "HDR 无按键静默直截 · 仅存 PNG",       "DXGI 1.5 直抓鼠标所在屏；开 HDR 自动色调映射不过曝，未开 HDR 无损直出 SDR", "0按键", "HDR推荐", true, true),
            new ModeInfo("hdr_jxr",       "HDR 无按键静默直截 · PNG + 真 HDR",    "同上，开启 HDR 时用原生 WIC 额外保存 16-bit 真 HDR 原图 .jxr（同 Game Bar）", "0按键", "PNG+JXR", true, true),
            new ModeInfo("win_shift_s",   "自由区域截图（Win + Shift + S）",      "直调系统 ms-screenclip: 协议拉起截图蒙层，无视权限隔离与游戏禁用 Win 键", "0按键", "自由框选", false, true),
            new ModeInfo("win_alt_prtsc", "Xbox Game Bar 游戏 HDR 截屏",          "硬件扫描码触发 Win+Alt+PrtSc，保存至 Videos\\Captures（高权限游戏需提权）", "系统键", "原生HDR", true, false),
            new ModeInfo("win_prtsc",     "系统原生全屏保存（Win + PrtSc）",      "硬件扫描码触发 Win+PrtSc，全屏保存至系统默认截图目录（双屏拼接）", "系统键", "全屏", false, false),
            new ModeInfo("prtsc",         "普通全屏剪贴板（PrtSc）",              "硬件扫描码触发 PrtSc，全屏直接复制到系统剪贴板", "系统键", "剪贴板", false, false),
            new ModeInfo("gdi_single",    "GDI 极速防拦截直截 · 当前单屏",        "纯 GDI 极速抓取鼠标所在单屏并保存 PNG（SDR 极稳，开 HDR 请用前两项）", "0按键", "SDR单屏", false, true),
            new ModeInfo("gdi_all",       "GDI 极速防拦截直截 · 双屏全景",        "纯 GDI 一次抓取全部显示器拼接全景并保存 PNG + 复制到剪贴板", "0按键", "双屏全景", false, true)
        };

        private static readonly string[] MonitorKeys = { "secondary_first", "primary", "cursor" };
        private static readonly string[] MonitorLabels = { "自动 · 副屏优先（推荐）", "主显示器", "鼠标所在屏幕" };

        private static readonly string[] PosKeys = { "top_left", "top_center", "top_right", "center", "bottom_left", "bottom_center", "bottom_right" };
        private static readonly string[] PosLabels = { "左上", "顶中", "右上", "正中", "左下", "底中", "右下" };

        private static readonly string[] ThemeKeys = { "auto", "dark", "light" };
        private static readonly string[] ThemeLabels = { "跟随系统", "现代深色", "清爽浅色" };

        private static readonly int[] ZoomValues = { 100, 115, 130 };
        private static readonly string[] ZoomLabels = { "标准 100%", "大屏 115%", "超大 130%" };

        private static readonly string[] PresetKeys = { "shutter", "minimal_click", "crisp_dual", "custom" };
        private static readonly string[] PresetLabels = { "相机快门声（默认）", "极简短促滴答", "清脆双音", "自定义音频文件" };

        private readonly AppConfig _cfg;
        private int _tab = 0;
        private float _dpiScale = 1.0f;
        private float _effScale = 1.15f; // dpiScale * (UiZoomPercent / 100f)
        private int _modeScrollY = 0;
        private int _modeMaxScroll = 0;
        private RectangleF _modeListRect;

        private readonly List<HitBox> _hits = new List<HitBox>();
        private HitBox _hoverHit;
        private HitKind _draggingSlider = HitKind.None;
        private RectangleF _dragSliderRect;
        private string _toastHint = "";
        private int _toastTick = 0;

        public FluentConfigForm()
        {
            _cfg = AppConfig.Load();
            Text = "一键截屏配置 · 零后台集成版";
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);

            Icon = BuildAppIcon();
            _dpiScale = DetectDpiScale();
            UpdateScaleAndMinSize(resizeWindow: true);
            ApplyTitleBar();
            _cfg.Save();
        }

        private static Icon BuildAppIcon()
        {
            using (var bmp = new Bitmap(64, 64))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                var r = new RectangleF(4, 4, 56, 56);
                using (var br = new LinearGradientBrush(r, Color.FromArgb(14, 165, 233), Color.FromArgb(37, 99, 235), 45f))
                using (var p = RoundRect(r, 14))
                    g.FillPath(br, p);
                using (var pen = new Pen(Color.White, 4.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawLines(pen, new[] { new PointF(17, 27), new PointF(17, 17), new PointF(27, 17) });
                    g.DrawLines(pen, new[] { new PointF(37, 17), new PointF(47, 17), new PointF(47, 27) });
                    g.DrawLines(pen, new[] { new PointF(17, 37), new PointF(17, 47), new PointF(27, 47) });
                    g.DrawLines(pen, new[] { new PointF(37, 47), new PointF(47, 47), new PointF(47, 37) });
                }
                using (var b = new SolidBrush(Color.FromArgb(255, 210, 64)))
                    g.FillEllipse(b, 26, 26, 12, 12);
                IntPtr hIcon = bmp.GetHicon();
                Icon clone = (Icon)Icon.FromHandle(hIcon).Clone();
                DestroyIcon(hIcon);
                return clone;
            }
        }

        private float DetectDpiScale()
        {
            try
            {
                if (IsHandleCreated)
                {
                    uint d = GetDpiForWindow(Handle);
                    if (d >= 96) return d / 96f;
                }
            }
            catch { }
            using (var g = CreateGraphics()) return Math.Max(1f, g.DpiX / 96f);
        }

        private void UpdateScaleAndMinSize(bool resizeWindow)
        {
            _effScale = _dpiScale * (_cfg.UiZoomPercent / 100.0f);
            MinimumSize = new Size(
                (int)Math.Round(840 * _effScale),
                (int)Math.Round(600 * _effScale));
            if (resizeWindow)
            {
                Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
                int targetW = Math.Min((int)(wa.Width * 0.90), (int)Math.Round(980 * _effScale));
                int targetH = Math.Min((int)(wa.Height * 0.90), (int)Math.Round(710 * _effScale));
                ClientSize = new Size(Math.Max(MinimumSize.Width - 16, targetW), Math.Max(MinimumSize.Height - 38, targetH));
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            _dpiScale = DetectDpiScale();
            UpdateScaleAndMinSize(resizeWindow: true);
            ApplyTitleBar();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_DPICHANGED)
            {
                int newDpi = (int)(m.WParam.ToInt64() & 0xFFFF);
                if (newDpi >= 96)
                {
                    _dpiScale = newDpi / 96f;
                    UpdateScaleAndMinSize(resizeWindow: false);
                    Invalidate();
                }
            }
            base.WndProc(ref m);
        }

        private void ApplyTitleBar()
        {
            if (!IsHandleCreated) return;
            int val = OsdManager.IsDarkTheme(_cfg) ? 1 : 0;
            if (DwmSetWindowAttribute(Handle, 20, ref val, sizeof(int)) != 0)
                DwmSetWindowAttribute(Handle, 19, ref val, sizeof(int));
        }

        private float S(float dip) { return dip * _effScale; }

        private static GraphicsPath RoundRect(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = Math.Min(rad * 2f, Math.Min(r.Width, r.Height));
            if (d < 1f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        private static void FillRound(Graphics g, RectangleF r, float rad, Color c)
        {
            using (var p = RoundRect(r, rad))
            using (var b = new SolidBrush(c))
                g.FillPath(b, p);
        }

        private static void StrokeRound(Graphics g, RectangleF r, float rad, Color c, float w = 1f)
        {
            using (var p = RoundRect(r, rad))
            using (var pen = new Pen(c, w))
                g.DrawPath(pen, p);
        }

        private void AddHit(HitKind kind, RectangleF r, int param = 0, bool enabled = true)
        {
            _hits.Add(new HitBox { Kind = kind, Param = param, Rect = r, Enabled = enabled });
        }

        private bool IsHover(HitKind kind, int param = 0)
        {
            return _hoverHit.Kind == kind && _hoverHit.Param == param && _hoverHit.Enabled;
        }

        private void DrawButton(Graphics g, UiPalette pal, RectangleF r, string text, HitKind kind, int param = 0, bool primary = false, bool active = false, bool enabled = true)
        {
            AddHit(kind, r, param, enabled);
            bool hov = IsHover(kind, param);
            Color bg, fg, bd;
            if (!enabled) { bg = pal.TagBg; fg = pal.TextMuted; bd = pal.Divider; }
            else if (primary) { bg = hov ? pal.AccentHover : pal.Accent; fg = Color.White; bd = bg; }
            else if (active) { bg = pal.AccentSoft; fg = pal.Accent; bd = pal.Accent; }
            else { bg = hov ? pal.BtnHover : pal.BtnBg; fg = pal.TextPrimary; bd = pal.BtnBorder; }

            FillRound(g, r, S(8), bg);
            if (!primary) StrokeRound(g, r, S(8), bd, Math.Max(1f, S(1.1f)));

            using (var f = new Font("Microsoft YaHei UI", S(13.5f), (primary || active) ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
            using (var br = new SolidBrush(fg))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                g.DrawString(text, f, br, r, sf);
        }

        private void DrawToggle(Graphics g, UiPalette pal, RectangleF r, bool on, HitKind kind, bool enabled = true)
        {
            AddHit(kind, r, 0, enabled);
            FillRound(g, r, r.Height * 0.5f, on ? pal.Accent : pal.TrackBg);
            float pad = S(3);
            float d = r.Height - pad * 2f;
            float kx = on ? (r.Right - pad - d) : (r.X + pad);
            using (var b = new SolidBrush(Color.White))
                g.FillEllipse(b, kx, r.Y + pad, d, d);
        }

        private void DrawSlider(Graphics g, UiPalette pal, RectangleF r, double ratio, HitKind kind, bool enabled)
        {
            AddHit(kind, r, 0, enabled);
            float barH = S(6);
            float barY = r.Y + (r.Height - barH) * 0.5f;
            FillRound(g, new RectangleF(r.X, barY, r.Width, barH), barH * 0.5f, pal.TrackBg);

            double cl = Math.Max(0.0, Math.Min(1.0, ratio));
            float fillW = Math.Max(barH, (float)(r.Width * cl));
            FillRound(g, new RectangleF(r.X, barY, fillW, barH), barH * 0.5f, enabled ? pal.Accent : pal.TextMuted);

            float thumbD = S(17);
            float tx = r.X + (float)(r.Width * cl) - thumbD * 0.5f;
            float ty = r.Y + (r.Height - thumbD) * 0.5f;
            using (var b = new SolidBrush(Color.White))
            using (var p = new Pen(enabled ? pal.Accent : pal.TextMuted, S(2.4f)))
            {
                g.FillEllipse(b, tx, ty, thumbD, thumbD);
                g.DrawEllipse(p, tx, ty, thumbD, thumbD);
            }
        }

        private void DrawPill(Graphics g, float rightX, float y, string text, Color bg, Color fg, out float usedW)
        {
            using (var f = new Font("Microsoft YaHei UI", S(11.5f), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
            {
                SizeF sz = g.MeasureString(text, f, 240, sf);
                float pw = sz.Width + S(16);
                float ph = S(22);
                var r = new RectangleF(rightX - pw, y, pw, ph);
                FillRound(g, r, ph * 0.5f, bg);
                using (var b = new SolidBrush(fg)) g.DrawString(text, f, b, r, sf);
                usedW = pw;
            }
        }

        public void RenderToGraphics(Graphics g, int width, int height, float effScale, int activeTab)
        {
            _effScale = effScale;
            _tab = activeTab;
            _hits.Clear();

            var pal = UiPalette.Create(OsdManager.IsDarkTheme(_cfg));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(pal.Canvas);

            float sideW = S(214);
            float footH = S(64);
            float contentX = sideW + S(24);
            float contentW = Math.Max(S(400), width - sideW - S(48));
            float contentH = Math.Max(S(300), height - footH - S(24));

            // 1. Sidebar
            using (var sb = new SolidBrush(pal.Sidebar)) g.FillRectangle(sb, 0, 0, sideW, height);
            using (var dp = new Pen(pal.Divider, Math.Max(1f, S(1)))) g.DrawLine(dp, sideW, 0, sideW, height);

            var logoRect = new RectangleF(S(18), S(20), S(40), S(40));
            using (var lg = new LinearGradientBrush(logoRect, pal.Accent, Color.FromArgb(37, 99, 235), 45f))
            using (var lp = RoundRect(logoRect, S(10)))
                g.FillPath(lg, lp);
            using (var pen = new Pen(Color.White, S(2.4f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                float lx = logoRect.X + S(10), ly = logoRect.Y + S(10), lw = S(20), a = S(6f);
                g.DrawLines(pen, new[] { new PointF(lx, ly + a), new PointF(lx, ly), new PointF(lx + a, ly) });
                g.DrawLines(pen, new[] { new PointF(lx + lw - a, ly), new PointF(lx + lw, ly), new PointF(lx + lw, ly + a) });
                g.DrawLines(pen, new[] { new PointF(lx, ly + lw - a), new PointF(lx, ly + lw), new PointF(lx + a, ly + lw) });
                g.DrawLines(pen, new[] { new PointF(lx + lw - a, ly + lw), new PointF(lx + lw, ly + lw), new PointF(lx + lw, ly + lw - a) });
            }

            using (var fTitle = new Font("Microsoft YaHei UI", S(16), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var fSub = new Font("Microsoft YaHei UI", S(11.5f), FontStyle.Regular, GraphicsUnit.Pixel))
            using (var b1 = new SolidBrush(pal.TextPrimary))
            using (var b2 = new SolidBrush(pal.TextSecondary))
            {
                g.DrawString("一键截屏", fTitle, b1, S(68), S(20));
                g.DrawString("零后台 · 集成版", fSub, b2, S(68), S(43));
            }

            string[] navTitles = { "截屏模式与保存", "OSD 浮窗与外观", "提示音设置" };
            string[] navSubs   = { "8 种模式一键切换", "副屏优先 · 自由拖拽", "内置音效 · 自定义音频" };
            for (int i = 0; i < 3; i++)
            {
                var nr = new RectangleF(S(14), S(84 + i * 62), sideW - S(28), S(54));
                AddHit(HitKind.Tab, nr, i);
                bool sel = (_tab == i);
                bool hov = IsHover(HitKind.Tab, i);
                if (sel)
                {
                    FillRound(g, nr, S(10), pal.AccentSoft);
                    FillRound(g, new RectangleF(nr.X, nr.Y + S(12), S(4), nr.Height - S(24)), S(2), pal.Accent);
                }
                else if (hov) FillRound(g, nr, S(10), pal.RowHover);

                using (var f1 = new Font("Microsoft YaHei UI", S(14), sel ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
                using (var f2 = new Font("Microsoft YaHei UI", S(11.5f), FontStyle.Regular, GraphicsUnit.Pixel))
                using (var b1 = new SolidBrush(sel ? pal.Accent : pal.TextPrimary))
                using (var b2 = new SolidBrush(pal.TextMuted))
                {
                    g.DrawString(navTitles[i], f1, b1, nr.X + S(14), nr.Y + S(8));
                    g.DrawString(navSubs[i], f2, b2, nr.X + S(14), nr.Y + S(30));
                }
            }

            var hkBtnRect = new RectangleF(S(14), S(84 + 3 * 62), sideW - S(28), S(54));
            AddHit(HitKind.HotkeyBtn, hkBtnRect, 0);
            bool hkRunning = HotkeyService.IsDaemonRunning();
            bool hkHov = IsHover(HitKind.HotkeyBtn, 0);
            if (hkHov) FillRound(g, hkBtnRect, S(10), pal.RowHover);
            StrokeRound(g, hkBtnRect, S(10), hkRunning ? pal.OkFg : pal.Divider, Math.Max(1f, S(1)));
            using (var f1 = new Font("Microsoft YaHei UI", S(14), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var f2 = new Font("Microsoft YaHei UI", S(11.5f), FontStyle.Regular, GraphicsUnit.Pixel))
            using (var b1 = new SolidBrush(hkRunning ? pal.OkFg : pal.TextPrimary))
            using (var b2 = new SolidBrush(pal.TextMuted))
            {
                g.DrawString("全局快捷键", f1, b1, hkBtnRect.X + S(14), hkBtnRect.Y + S(8));
                var hkCfg = HotkeyConfig.Load();
                string hkSub = hkRunning ? ("已启用 · " + HotkeyService.FormatHotkey(hkCfg.VkCode, hkCfg.Modifiers)) : "默认关闭 · 点击绑定";
                g.DrawString(hkSub, f2, b2, hkBtnRect.X + S(14), hkBtnRect.Y + S(30));
            }

            var infoBox = new RectangleF(S(14), height - S(100), sideW - S(28), S(82));
            FillRound(g, infoBox, S(10), pal.Card);
            StrokeRound(g, infoBox, S(10), pal.CardBorder, Math.Max(1f, S(1)));
            using (var f1 = new Font("Microsoft YaHei UI", S(12.5f), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var f2 = new Font("Microsoft YaHei UI", S(11.5f), FontStyle.Regular, GraphicsUnit.Pixel))
            using (var b1 = new SolidBrush(pal.OkFg))
            using (var b2 = new SolidBrush(pal.TextSecondary))
            {
                g.DrawString(hkRunning ? "● 热键监听运行中" : "● 零后台常驻", f1, b1, infoBox.X + S(12), infoBox.Y + S(12));
                g.DrawString(hkRunning ? "可随时关闭恢复零驻留\n仍支持控制台宏绑定" : "窗口支持自由缩放\n控制台仅绑 1 个 exe", f2, b2, infoBox.X + S(12), infoBox.Y + S(35));
            }

            // 2. Main Content
            if (_tab == 0) DrawTabMode(g, pal, contentX, S(18), contentW, contentH);
            else if (_tab == 1) DrawTabOsd(g, pal, contentX, S(18), contentW, contentH);
            else DrawTabSound(g, pal, contentX, S(18), contentW, contentH);

            // 3. Footer Bar
            float fy = height - footH;
            using (var fb = new SolidBrush(pal.Card)) g.FillRectangle(fb, sideW + 1, fy, width - sideW, footH);
            using (var dp = new Pen(pal.Divider, Math.Max(1f, S(1)))) g.DrawLine(dp, sideW, fy, width, fy);

            string statusTxt = (!string.IsNullOrEmpty(_toastHint) && Environment.TickCount - _toastTick < 4000)
                ? _toastHint
                : "窗口边缘可自由拖拽放大 · 设置实时自动保存";
            float btnsTotalW = S(122 + 10 + 132 + 10 + 144);
            float statusW = Math.Max(S(120), width - contentX - btnsTotalW - S(36));
            using (var fs = new Font("Microsoft YaHei UI", S(12.5f), FontStyle.Regular, GraphicsUnit.Pixel))
            using (var bs = new SolidBrush((!string.IsNullOrEmpty(_toastHint) && Environment.TickCount - _toastTick < 4000) ? pal.Accent : pal.TextMuted))
            using (var sf = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                g.DrawString(statusTxt, fs, bs, new RectangleF(contentX, fy, statusW, footH), sf);

            float by = fy + S(13);
            float bh = S(38);
            DrawButton(g, pal, new RectangleF(width - S(24 + 122), by, S(122), bh), "保存并关闭", HitKind.CloseBtn, 0, primary: true);
            DrawButton(g, pal, new RectangleF(width - S(24 + 122 + 10 + 132), by, S(132), bh), "立即截屏一次", HitKind.RunNow);
            DrawButton(g, pal, new RectangleF(width - S(24 + 122 + 10 + 132 + 10 + 144), by, S(144), bh), "测试浮窗与音效", HitKind.TestAll);
        }

        private void DrawTabMode(Graphics g, UiPalette pal, float x, float y, float w, float availH)
        {
            using (var fH = new Font("Microsoft YaHei UI", S(19), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var bH = new SolidBrush(pal.TextPrimary))
                g.DrawString("截屏模式与保存设置", fH, bH, x, y);

            // Responsive heights: Card 2 fixed at bottom of content area, Card 1 expands flexibly!
            float c2H = S(118);
            float c1Y = y + S(36);
            float c1H = Math.Max(S(210), availH - S(36) - c2H - S(16));

            var c1 = new RectangleF(x, c1Y, w, c1H);
            _modeListRect = c1;
            FillRound(g, c1, S(12), pal.Card);
            StrokeRound(g, c1, S(12), pal.CardBorder, Math.Max(1f, S(1)));

            float rowH = S(54);
            float totalRowsH = Modes.Length * rowH + S(16);
            _modeMaxScroll = Math.Max(0, (int)Math.Ceiling(totalRowsH - c1H));
            _modeScrollY = Math.Max(0, Math.Min(_modeMaxScroll, _modeScrollY));

            GraphicsState st = g.Save();
            g.SetClip(new RectangleF(c1.X + 1, c1.Y + S(6), c1.Width - 2, c1.Height - S(12)));

            float ry = c1.Y + S(10) - _modeScrollY;
            float scrollReserve = _modeMaxScroll > 0 ? S(14) : 0f;
            for (int i = 0; i < Modes.Length; i++)
            {
                var m = Modes[i];
                var rr = new RectangleF(c1.X + S(10), ry, c1.Width - S(20) - scrollReserve, rowH - S(4));
                if (rr.Bottom >= c1.Y && rr.Top <= c1.Bottom)
                {
                    AddHit(HitKind.ModeRow, rr, i);
                    bool sel = string.Equals(_cfg.Mode, m.Key, StringComparison.OrdinalIgnoreCase);
                    bool hov = IsHover(HitKind.ModeRow, i);

                    if (sel)
                    {
                        FillRound(g, rr, S(9), pal.RowSelected);
                        StrokeRound(g, rr, S(9), pal.Accent, Math.Max(1f, S(1.3f)));
                    }
                    else if (hov) FillRound(g, rr, S(9), pal.RowHover);

                    float rcx = rr.X + S(14), rcy = rr.Y + (rr.Height - S(18)) * 0.5f;
                    using (var pen = new Pen(sel ? pal.Accent : pal.BtnBorder, S(2f)))
                        g.DrawEllipse(pen, rcx, rcy, S(18), S(18));
                    if (sel)
                    {
                        using (var b = new SolidBrush(pal.Accent))
                            g.FillEllipse(b, rcx + S(4.5f), rcy + S(4.5f), S(9), S(9));
                    }

                    float rightEdge = rr.Right - S(10);
                    float w2; DrawPill(g, rightEdge, rr.Y + S(13), m.Badge2, m.IsHdr ? pal.HdrBg : pal.TagBg, m.IsHdr ? pal.HdrFg : pal.TagFg, out w2);
                    rightEdge -= (w2 + S(6));
                    float w1; DrawPill(g, rightEdge, rr.Y + S(13), m.Badge1, m.IsZeroKey ? pal.OkBg : pal.TagBg, m.IsZeroKey ? pal.OkFg : pal.TagFg, out w1);
                    rightEdge -= (w1 + S(12));

                    float textX = rcx + S(28);
                    float textW = Math.Max(S(120), rightEdge - textX);
                    using (var ft = new Font("Microsoft YaHei UI", S(14), sel ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
                    using (var fd = new Font("Microsoft YaHei UI", S(12), FontStyle.Regular, GraphicsUnit.Pixel))
                    using (var bt = new SolidBrush(pal.TextPrimary))
                    using (var bd = new SolidBrush(pal.TextSecondary))
                    using (var sf = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                    {
                        g.DrawString(m.Title, ft, bt, new RectangleF(textX, rr.Y + S(5), textW, S(22)), sf);
                        g.DrawString(m.Desc, fd, bd, new RectangleF(textX, rr.Y + S(27), textW, S(19)), sf);
                    }
                }
                ry += rowH;
            }
            g.Restore(st);

            // Draw subtle scrollbar if list overflows
            if (_modeMaxScroll > 0)
            {
                float trackH = c1.Height - S(20);
                float thumbH = Math.Max(S(32), trackH * (c1H / totalRowsH));
                float thumbY = c1.Y + S(10) + (trackH - thumbH) * (_modeScrollY / (float)_modeMaxScroll);
                FillRound(g, new RectangleF(c1.Right - S(10), thumbY, S(5), thumbH), S(2.5f), pal.BtnBorder);
            }

            // Card 2: Save Dir & Clipboard
            var c2 = new RectangleF(x, c1.Bottom + S(14), w, c2H);
            FillRound(g, c2, S(12), pal.Card);
            StrokeRound(g, c2, S(12), pal.CardBorder, Math.Max(1f, S(1)));

            float cy1 = c2.Y + S(15);
            using (var fl = new Font("Microsoft YaHei UI", S(13.5f), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var bl = new SolidBrush(pal.TextPrimary))
                g.DrawString("直截保存目录", fl, bl, c2.X + S(18), cy1 + S(6));

            var pathBox = new RectangleF(c2.X + S(124), cy1, Math.Max(S(140), c2.Width - S(356)), S(34));
            FillRound(g, pathBox, S(8), pal.Canvas);
            StrokeRound(g, pathBox, S(8), pal.CardBorder, Math.Max(1f, S(1)));
            string shownDir = string.IsNullOrWhiteSpace(_cfg.SaveDir) ? AppConfig.GetDefaultSaveDir() : _cfg.SaveDir;
            using (var fp = new Font("Segoe UI", S(13), FontStyle.Regular, GraphicsUnit.Pixel))
            using (var bp = new SolidBrush(pal.TextSecondary))
            using (var sf = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisPath, FormatFlags = StringFormatFlags.NoWrap })
                g.DrawString(shownDir, fp, bp, new RectangleF(pathBox.X + S(10), pathBox.Y, pathBox.Width - S(16), pathBox.Height), sf);

            DrawButton(g, pal, new RectangleF(pathBox.Right + S(8), cy1, S(68), S(34)), "浏览…", HitKind.BrowseDir);
            DrawButton(g, pal, new RectangleF(pathBox.Right + S(82), cy1, S(64), S(34)), "默认", HitKind.ResetDir);
            DrawButton(g, pal, new RectangleF(pathBox.Right + S(152), cy1, S(64), S(34)), "打开", HitKind.OpenDir);

            float cy2 = cy1 + S(48);
            DrawToggle(g, pal, new RectangleF(c2.X + S(18), cy2 + S(5), S(46), S(24)), _cfg.CopyToClipboard, HitKind.ToggleClip);
            using (var fc = new Font("Microsoft YaHei UI", S(13.5f), FontStyle.Regular, GraphicsUnit.Pixel))
            using (var bc = new SolidBrush(pal.TextPrimary))
                g.DrawString("直截完成后同时写入剪贴板（直接 Ctrl+V）", fc, bc, c2.X + S(74), cy2 + S(7));

            DrawButton(g, pal, new RectangleF(c2.Right - S(214), cy2, S(196), S(34)), "复制「一键截屏.exe」路径", HitKind.CopyExe);
        }

        private void DrawTabOsd(Graphics g, UiPalette pal, float x, float y, float w, float availH)
        {
            using (var fH = new Font("Microsoft YaHei UI", S(19), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var bH = new SolidBrush(pal.TextPrimary))
                g.DrawString("OSD 浮窗与外观设置", fH, bH, x, y);

            // Card 1: Master toggle + Monitor target
            var c1 = new RectangleF(x, y + S(36), w, S(136));
            FillRound(g, c1, S(12), pal.Card);
            StrokeRound(g, c1, S(12), pal.CardBorder, Math.Max(1f, S(1)));

            DrawToggle(g, pal, new RectangleF(c1.X + S(18), c1.Y + S(18), S(46), S(25)), _cfg.OsdEnabled, HitKind.ToggleOsd);
            using (var f1 = new Font("Microsoft YaHei UI", S(14.5f), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var f2 = new Font("Microsoft YaHei UI", S(12), FontStyle.Regular, GraphicsUnit.Pixel))
            using (var b1 = new SolidBrush(pal.TextPrimary))
            using (var b2 = new SolidBrush(pal.TextSecondary))
            {
                g.DrawString("启用无焦点 OSD 浮窗提示", f1, b1, c1.X + S(76), c1.Y + S(14));
                g.DrawString("纯 CPU 分层渲染，零 GPU 开销，鼠标完全穿透，游戏内绝不抢焦点", f2, b2, c1.X + S(76), c1.Y + S(38));
            }
            using (var dp = new Pen(pal.Divider, Math.Max(1f, S(1))))
                g.DrawLine(dp, c1.X + S(18), c1.Y + S(66), c1.Right - S(18), c1.Y + S(66));

            using (var fl = new Font("Microsoft YaHei UI", S(13.5f), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var bl = new SolidBrush(pal.TextPrimary))
                g.DrawString("目标屏幕", fl, bl, c1.X + S(18), c1.Y + S(88));

            float mx = c1.X + S(112);
            float mw = (c1.Right - S(18) - mx - S(16)) / 3f;
            for (int i = 0; i < 3; i++)
                DrawButton(g, pal, new RectangleF(mx + i * (mw + S(8)), c1.Y + S(79), mw, S(36)), MonitorLabels[i], HitKind.MonitorBtn, i, active: string.Equals(_cfg.MonitorTarget, MonitorKeys[i], StringComparison.OrdinalIgnoreCase), enabled: _cfg.OsdEnabled);

            // Card 2: Visual 3-row 7-position monitor diagram + Duration + Drag button
            var c2 = new RectangleF(x, c1.Bottom + S(14), w, S(196));
            FillRound(g, c2, S(12), pal.Card);
            StrokeRound(g, c2, S(12), pal.CardBorder, Math.Max(1f, S(1)));

            using (var fl = new Font("Microsoft YaHei UI", S(14), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var bl = new SolidBrush(pal.TextPrimary))
                g.DrawString("弹出位置与停留时长", fl, bl, c2.X + S(18), c2.Y + S(14));

            // Left: visual 3-row screen box
            var screenBox = new RectangleF(c2.X + S(18), c2.Y + S(46), S(268), S(130));
            FillRound(g, screenBox, S(10), pal.Canvas);
            StrokeRound(g, screenBox, S(10), pal.CardBorder, Math.Max(1f, S(1.2f)));

            float bw = (screenBox.Width - S(32)) / 3f;
            float bh = S(32);
            // Row 0: top_left, top_center, top_right (0,1,2)
            for (int col = 0; col < 3; col++)
                DrawButton(g, pal, new RectangleF(screenBox.X + S(10) + col * (bw + S(6)), screenBox.Y + S(10), bw, bh), PosLabels[col], HitKind.PosBtn, col, active: _cfg.Position == PosKeys[col], enabled: _cfg.OsdEnabled);
            // Row 1: center (3)
            DrawButton(g, pal, new RectangleF(screenBox.X + S(10) + (bw + S(6)), screenBox.Y + S(49), bw, bh), PosLabels[3], HitKind.PosBtn, 3, active: _cfg.Position == PosKeys[3], enabled: _cfg.OsdEnabled);
            // Row 2: bottom_left, bottom_center, bottom_right (4,5,6)
            for (int col = 0; col < 3; col++)
                DrawButton(g, pal, new RectangleF(screenBox.X + S(10) + col * (bw + S(6)), screenBox.Y + S(88), bw, bh), PosLabels[4 + col], HitKind.PosBtn, 4 + col, active: _cfg.Position == PosKeys[4 + col], enabled: _cfg.OsdEnabled);

            // Right side of Card 2: Duration slider + Drag custom button
            float rx = screenBox.Right + S(24);
            float rw = c2.Right - S(18) - rx;
            using (var fl = new Font("Microsoft YaHei UI", S(13), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var fv = new Font("Segoe UI", S(14), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var bl = new SolidBrush(pal.TextPrimary))
            using (var bv = new SolidBrush(pal.Accent))
            using (var sf = new StringFormat { Alignment = StringAlignment.Far })
            {
                g.DrawString("停留时长", fl, bl, rx, c2.Y + S(48));
                g.DrawString(_cfg.DurationMs + " ms", fv, bv, new RectangleF(rx, c2.Y + S(46), rw, S(24)), sf);
            }
            var durSlider = new RectangleF(rx, c2.Y + S(76), rw, S(26));
            DrawSlider(g, pal, durSlider, (_cfg.DurationMs - 600) / 3400.0, HitKind.SliderDuration, _cfg.OsdEnabled);

            bool isCustom = string.Equals(_cfg.Position, "custom", StringComparison.OrdinalIgnoreCase);
            DrawButton(g, pal, new RectangleF(rx, c2.Y + S(112), rw, S(38)), "自由拖拽自定义位置…", HitKind.DragPos, 0, active: isCustom, enabled: _cfg.OsdEnabled);

            string posDesc = isCustom
                ? string.Format("当前自定义比例：水平 {0:P0} · 垂直 {1:P0}", _cfg.CustomXRatio, _cfg.CustomYRatio)
                : "拖拽预览窗到任意位置，双击或按 Enter 按比例保存";
            using (var fd = new Font("Microsoft YaHei UI", S(11.5f), FontStyle.Regular, GraphicsUnit.Pixel))
            using (var bd = new SolidBrush(isCustom ? pal.Accent : pal.TextSecondary))
                g.DrawString(posDesc, fd, bd, new RectangleF(rx, c2.Y + S(156), rw, S(22)));

            // Card 3: Theme + UI Font Zoom (for 32" monitors!)
            var c3 = new RectangleF(x, c2.Bottom + S(14), w, S(132));
            FillRound(g, c3, S(12), pal.Card);
            StrokeRound(g, c3, S(12), pal.CardBorder, Math.Max(1f, S(1)));

            using (var fl = new Font("Microsoft YaHei UI", S(13.5f), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var bl = new SolidBrush(pal.TextPrimary))
            {
                g.DrawString("界面与浮窗主题", fl, bl, c3.X + S(18), c3.Y + S(24));
                g.DrawString("界面字号缩放", fl, bl, c3.X + S(18), c3.Y + S(82));
            }

            float tx = c3.X + S(156);
            float tw = (c3.Right - S(18) - tx - S(16)) / 3f;
            for (int i = 0; i < 3; i++)
                DrawButton(g, pal, new RectangleF(tx + i * (tw + S(8)), c3.Y + S(16), tw, S(36)), ThemeLabels[i], HitKind.ThemeBtn, i, active: string.Equals(_cfg.Theme, ThemeKeys[i], StringComparison.OrdinalIgnoreCase));

            using (var dp = new Pen(pal.Divider, Math.Max(1f, S(1))))
                g.DrawLine(dp, c3.X + S(18), c3.Y + S(64), c3.Right - S(18), c3.Y + S(64));

            for (int i = 0; i < 3; i++)
                DrawButton(g, pal, new RectangleF(tx + i * (tw + S(8)), c3.Y + S(74), tw, S(36)), ZoomLabels[i], HitKind.ZoomBtn, i, active: _cfg.UiZoomPercent == ZoomValues[i]);
        }

        private void DrawTabSound(Graphics g, UiPalette pal, float x, float y, float w, float availH)
        {
            using (var fH = new Font("Microsoft YaHei UI", S(19), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var bH = new SolidBrush(pal.TextPrimary))
                g.DrawString("截屏提示音设置", fH, bH, x, y);

            var c1 = new RectangleF(x, y + S(36), w, S(214));
            FillRound(g, c1, S(12), pal.Card);
            StrokeRound(g, c1, S(12), pal.CardBorder, Math.Max(1f, S(1)));

            DrawToggle(g, pal, new RectangleF(c1.X + S(18), c1.Y + S(18), S(46), S(25)), _cfg.SoundEnabled, HitKind.ToggleSound);
            using (var f1 = new Font("Microsoft YaHei UI", S(14.5f), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var f2 = new Font("Microsoft YaHei UI", S(12), FontStyle.Regular, GraphicsUnit.Pixel))
            using (var b1 = new SolidBrush(pal.TextPrimary))
            using (var b2 = new SolidBrush(pal.TextSecondary))
            {
                g.DrawString("截屏完成播放提示音", f1, b1, c1.X + S(76), c1.Y + S(14));
                g.DrawString("内置音效纯内存即时合成，无外部文件依赖；也支持导入本地音频", f2, b2, c1.X + S(76), c1.Y + S(38));
            }
            using (var dp = new Pen(pal.Divider, Math.Max(1f, S(1))))
                g.DrawLine(dp, c1.X + S(18), c1.Y + S(66), c1.Right - S(18), c1.Y + S(66));

            using (var fl = new Font("Microsoft YaHei UI", S(13.5f), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var bl = new SolidBrush(pal.TextPrimary))
                g.DrawString("选择音效预设", fl, bl, c1.X + S(18), c1.Y + S(80));

            float bw = (c1.Width - S(36) - S(12)) / 2f;
            for (int i = 0; i < 4; i++)
            {
                int col = i % 2, row = i / 2;
                var br = new RectangleF(c1.X + S(18) + col * (bw + S(12)), c1.Y + S(110) + row * S(46), bw, S(38));
                DrawButton(g, pal, br, PresetLabels[i], HitKind.PresetBtn, i, active: string.Equals(_cfg.SoundPreset, PresetKeys[i], StringComparison.OrdinalIgnoreCase), enabled: _cfg.SoundEnabled);
            }

            var c2 = new RectangleF(x, c1.Bottom + S(16), w, S(188));
            FillRound(g, c2, S(12), pal.Card);
            StrokeRound(g, c2, S(12), pal.CardBorder, Math.Max(1f, S(1)));

            float cy = c2.Y + S(20);
            using (var fl = new Font("Microsoft YaHei UI", S(13.5f), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var bl = new SolidBrush(pal.TextPrimary))
                g.DrawString("自定义音频", fl, bl, c2.X + S(18), cy + S(6));

            var sndBox = new RectangleF(c2.X + S(124), cy, Math.Max(S(140), c2.Width - S(316)), S(34));
            FillRound(g, sndBox, S(8), pal.Canvas);
            StrokeRound(g, sndBox, S(8), pal.CardBorder, Math.Max(1f, S(1)));
            string shownSnd = string.IsNullOrWhiteSpace(_cfg.CustomSoundPath) ? "未选择（支持 WAV / MP3 / M4A）" : _cfg.CustomSoundPath;
            using (var fp = new Font("Microsoft YaHei UI", S(12), FontStyle.Regular, GraphicsUnit.Pixel))
            using (var bp = new SolidBrush(pal.TextSecondary))
            using (var sf = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisPath, FormatFlags = StringFormatFlags.NoWrap })
                g.DrawString(shownSnd, fp, bp, new RectangleF(sndBox.X + S(10), sndBox.Y, sndBox.Width - S(16), sndBox.Height), sf);

            DrawButton(g, pal, new RectangleF(sndBox.Right + S(8), cy, S(96), S(34)), "选择音频…", HitKind.BrowseSound, 0, enabled: _cfg.SoundEnabled);
            DrawButton(g, pal, new RectangleF(sndBox.Right + S(110), cy, S(64), S(34)), "清除", HitKind.ClearSound, 0, enabled: _cfg.SoundEnabled);

            float vy = cy + S(58);
            using (var fl = new Font("Microsoft YaHei UI", S(13.5f), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var bl = new SolidBrush(pal.TextPrimary))
                g.DrawString("提示音音量", fl, bl, c2.X + S(18), vy + S(4));

            var volSlider = new RectangleF(c2.X + S(124), vy, Math.Max(S(160), c2.Width - S(234)), S(26));
            DrawSlider(g, pal, volSlider, (_cfg.VolumePercent - 10) / 90.0, HitKind.SliderVolume, _cfg.SoundEnabled);

            using (var fv = new Font("Segoe UI", S(14), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var bv = new SolidBrush(pal.Accent))
            using (var sf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
                g.DrawString(_cfg.VolumePercent + "%", fv, bv, new RectangleF(volSlider.Right + S(8), volSlider.Y, S(78), volSlider.Height), sf);

            DrawButton(g, pal, new RectangleF(c2.X + S(124), vy + S(46), S(164), S(38)), "试听当前提示音", HitKind.TestSound, 0, enabled: _cfg.SoundEnabled);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            RenderToGraphics(e.Graphics, ClientSize.Width, ClientSize.Height, _effScale, _tab);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (_tab == 0 && _modeMaxScroll > 0 && _modeListRect.Contains(e.Location))
            {
                _modeScrollY = Math.Max(0, Math.Min(_modeMaxScroll, _modeScrollY - (int)(e.Delta * 0.45f)));
                Invalidate();
            }
        }

        private HitBox FindHit(Point pt)
        {
            for (int i = _hits.Count - 1; i >= 0; i--)
                if (_hits[i].Rect.Contains(pt)) return _hits[i];
            return default(HitBox);
        }

        private void UpdateSliderFromX(int mouseX)
        {
            if (_dragSliderRect.Width <= 1f) return;
            double ratio = Math.Max(0.0, Math.Min(1.0, (mouseX - _dragSliderRect.X) / _dragSliderRect.Width));
            if (_draggingSlider == HitKind.SliderDuration)
                _cfg.DurationMs = Math.Max(600, Math.Min(4000, (int)Math.Round((600 + ratio * 3400) / 100.0) * 100));
            else if (_draggingSlider == HitKind.SliderVolume)
                _cfg.VolumePercent = Math.Max(10, Math.Min(100, (int)Math.Round(10 + ratio * 90)));
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_draggingSlider != HitKind.None) { UpdateSliderFromX(e.X); return; }
            var h = FindHit(e.Location);
            if (h.Kind != _hoverHit.Kind || h.Param != _hoverHit.Param)
            {
                _hoverHit = h;
                Cursor = (h.Kind != HitKind.None && h.Enabled) ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            var h = FindHit(e.Location);
            if (h.Kind == HitKind.None || !h.Enabled) return;

            if (h.Kind == HitKind.SliderDuration || h.Kind == HitKind.SliderVolume)
            {
                _draggingSlider = h.Kind;
                _dragSliderRect = h.Rect;
                Capture = true;
                UpdateSliderFromX(e.X);
                return;
            }
            HandleClick(h);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_draggingSlider != HitKind.None)
            {
                _draggingSlider = HitKind.None;
                Capture = false;
                SaveAndNotify("已自动保存配置");
            }
        }

        private void SaveAndNotify(string msg)
        {
            _cfg.Save();
            _toastHint = msg;
            _toastTick = Environment.TickCount;
            Invalidate();
        }

        private void HandleClick(HitBox h)
        {
            switch (h.Kind)
            {
                case HitKind.Tab: _tab = h.Param; Invalidate(); break;
                case HitKind.ModeRow:
                    _cfg.Mode = Modes[h.Param].Key;
                    SaveAndNotify("已切换模式：" + Modes[h.Param].Title);
                    break;
                case HitKind.BrowseDir:
                    using (var dlg = new FolderBrowserDialog { Description = "选择截屏保存目录", SelectedPath = _cfg.GetEffectiveSaveDir() })
                        if (dlg.ShowDialog(this) == DialogResult.OK) { _cfg.SaveDir = dlg.SelectedPath; SaveAndNotify("已更新保存目录"); }
                    break;
                case HitKind.ResetDir: _cfg.SaveDir = ""; SaveAndNotify("已恢复系统默认截图目录"); break;
                case HitKind.OpenDir: try { Process.Start("explorer.exe", _cfg.GetEffectiveSaveDir()); } catch { } break;
                case HitKind.ToggleClip:
                    _cfg.CopyToClipboard = !_cfg.CopyToClipboard;
                    SaveAndNotify(_cfg.CopyToClipboard ? "已开启自动写入剪贴板" : "已关闭自动写入剪贴板");
                    break;
                case HitKind.CopyExe:
                    string exe = Path.Combine(Path.GetDirectoryName(typeof(AppConfig).Assembly.Location), "一键截屏.exe");
                    try { Clipboard.SetText(exe); SaveAndNotify("已复制「一键截屏.exe」完整路径"); } catch { }
                    break;
                case HitKind.ToggleOsd:
                    _cfg.OsdEnabled = !_cfg.OsdEnabled;
                    SaveAndNotify(_cfg.OsdEnabled ? "已开启 OSD 浮窗提示" : "已关闭 OSD 浮窗提示");
                    break;
                case HitKind.MonitorBtn: _cfg.MonitorTarget = MonitorKeys[h.Param]; SaveAndNotify("目标屏幕：" + MonitorLabels[h.Param]); break;
                case HitKind.PosBtn: _cfg.Position = PosKeys[h.Param]; SaveAndNotify("弹出位置：" + PosLabels[h.Param]); break;
                case HitKind.DragPos:
                    _cfg.Save();
                    using (var drag = new DragPositionForm(_cfg))
                    {
                        if (drag.ShowDialog(this) == DialogResult.OK)
                        {
                            _cfg.Position = "custom";
                            _cfg.CustomXRatio = drag.ResultXRatio;
                            _cfg.CustomYRatio = drag.ResultYRatio;
                            SaveAndNotify("已保存自定义浮窗位置");
                        }
                    }
                    break;
                case HitKind.ThemeBtn:
                    _cfg.Theme = ThemeKeys[h.Param];
                    ApplyTitleBar();
                    SaveAndNotify("界面主题：" + ThemeLabels[h.Param]);
                    break;
                case HitKind.ZoomBtn:
                    _cfg.UiZoomPercent = ZoomValues[h.Param];
                    UpdateScaleAndMinSize(resizeWindow: WindowState == FormWindowState.Normal);
                    SaveAndNotify("界面字号缩放：" + ZoomLabels[h.Param]);
                    break;
                case HitKind.ToggleSound:
                    _cfg.SoundEnabled = !_cfg.SoundEnabled;
                    SaveAndNotify(_cfg.SoundEnabled ? "已开启提示音" : "已关闭提示音");
                    break;
                case HitKind.PresetBtn: _cfg.SoundPreset = PresetKeys[h.Param]; SaveAndNotify("音效预设：" + PresetLabels[h.Param]); break;
                case HitKind.BrowseSound:
                    using (var dlg = new OpenFileDialog { Filter = "音频文件 (*.wav;*.mp3;*.m4a)|*.wav;*.mp3;*.m4a|所有文件 (*.*)|*.*" })
                    {
                        if (dlg.ShowDialog(this) == DialogResult.OK)
                        {
                            _cfg.CustomSoundPath = dlg.FileName;
                            _cfg.SoundPreset = "custom";
                            SaveAndNotify("已导入自定义音频");
                        }
                    }
                    break;
                case HitKind.ClearSound:
                    _cfg.CustomSoundPath = "";
                    if (_cfg.SoundPreset == "custom") _cfg.SoundPreset = "shutter";
                    SaveAndNotify("已清除自定义音频");
                    break;
                case HitKind.TestSound:
                    _cfg.Save();
                    var sCfg = AppConfig.Load(); sCfg.SoundEnabled = true;
                    new Thread(() => SoundPlayerEx.Play(sCfg, true)) { IsBackground = true }.Start();
                    break;
                case HitKind.TestAll:
                    _cfg.Save();
                    var snap = AppConfig.Load();
                    if (!snap.OsdEnabled && !snap.SoundEnabled) { SaveAndNotify("浮窗与提示音均已关闭，请至少开启一项"); return; }
                    bool hdr = snap.Mode.StartsWith("hdr") || snap.Mode == "win_alt_prtsc";
                    string tag = snap.Mode == "hdr_jxr" ? "HDR+JXR" : (hdr ? "HDR" : "SDR");
                    new Thread(() => OsdManager.Show(snap, "已截取屏幕（预览）", "3840×2160 · 已保存并复制", tag, hdr)) { IsBackground = true }.Start();
                    break;
                case HitKind.RunNow:
                    _cfg.Save();
                    string runner = Path.Combine(Path.GetDirectoryName(typeof(AppConfig).Assembly.Location), "一键截屏.exe");
                    if (File.Exists(runner)) Process.Start(runner);
                    break;
                case HitKind.CloseBtn: _cfg.Save(); Close(); break;
                case HitKind.HotkeyBtn:
                    using (var hkDlg = new HotkeySettingsForm())
                        hkDlg.ShowDialog(this);
                    Invalidate();
                    break;
            }
        }
    }
}
