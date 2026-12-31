using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using ShotNotify;

namespace ShotConfigApp
{
    internal static class Program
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
            Application.Run(new ConfigForm());
        }
    }

    internal sealed class ConfigForm : Form
    {
        private readonly ShotConfig _cfg;
        private readonly CheckBox _chkOsd;
        private readonly CheckBox _chkSound;
        private readonly ComboBox _cmbMonitor;
        private readonly ComboBox _cmbPos;
        private readonly ComboBox _cmbTheme;
        private readonly TrackBar _trkDuration;
        private readonly Label _lblDurationVal;
        private readonly Label _lblStatus;
        private bool _loading = true;

        private static readonly string[] MonitorKeys = { "secondary_first", "primary", "cursor" };
        private static readonly string[] MonitorLabels = {
            "自动 · 副屏优先（推荐，游戏零干扰）",
            "主显示器",
            "鼠标指针所在屏幕"
        };

        private static readonly string[] PosKeys = {
            "top_left", "top_center", "top_right",
            "center",
            "bottom_left", "bottom_center", "bottom_right"
        };
        private static readonly string[] PosLabels = {
            "左上角", "顶部居中", "右上角（推荐）",
            "屏幕正中",
            "左下角", "底部居中", "右下角"
        };

        private static readonly string[] ThemeKeys = { "auto", "dark", "light" };
        private static readonly string[] ThemeLabels = { "跟随系统", "现代深色", "清爽浅色" };

        public ConfigForm()
        {
            _cfg = ShotConfig.Load();

            Text = "截屏提示设置（零后台 · 统一配置）";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(460, 410);
            Font = new Font("Microsoft YaHei UI", 9.5f);
            BackColor = Color.FromArgb(248, 250, 252);
            ForeColor = Color.FromArgb(15, 23, 42);

            int pad = 22;
            int y = 18;

            var lblHeader = new Label
            {
                Text = "截屏完成提示设置",
                Font = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(pad, y)
            };
            Controls.Add(lblHeader);
            y += 30;

            var lblSub = new Label
            {
                Text = "修改会自动保存，外层与「HDR无按键静默直截」子目录全部工具共用此设置。",
                ForeColor = Color.FromArgb(100, 116, 139),
                Font = new Font("Microsoft YaHei UI", 8.5f),
                AutoSize = false,
                Size = new Size(416, 22),
                Location = new Point(pad, y)
            };
            Controls.Add(lblSub);
            y += 32;

            // Toggles
            _chkOsd = new CheckBox
            {
                Text = "启用无焦点 OSD 浮窗提示（鼠标穿透、不抢游戏焦点）",
                Checked = _cfg.Enabled,
                AutoSize = true,
                Location = new Point(pad, y)
            };
            _chkOsd.CheckedChanged += OnChanged;
            Controls.Add(_chkOsd);
            y += 30;

            _chkSound = new CheckBox
            {
                Text = "截屏完成播放轻脆快门提示音",
                Checked = _cfg.SoundEnabled,
                AutoSize = true,
                Location = new Point(pad, y)
            };
            _chkSound.CheckedChanged += OnChanged;
            Controls.Add(_chkSound);
            y += 38;

            // Monitor target
            AddRowLabel("目标屏幕：", pad, y + 4);
            _cmbMonitor = CreateCombo(MonitorLabels, Array.IndexOf(MonitorKeys, _cfg.MonitorTarget), pad + 92, y, 324);
            _cmbMonitor.SelectedIndexChanged += OnChanged;
            Controls.Add(_cmbMonitor);
            y += 40;

            // Position
            AddRowLabel("弹出位置：", pad, y + 4);
            _cmbPos = CreateCombo(PosLabels, Array.IndexOf(PosKeys, _cfg.Position), pad + 92, y, 324);
            _cmbPos.SelectedIndexChanged += OnChanged;
            Controls.Add(_cmbPos);
            y += 40;

            // Theme
            AddRowLabel("浮窗主题：", pad, y + 4);
            _cmbTheme = CreateCombo(ThemeLabels, Array.IndexOf(ThemeKeys, _cfg.Theme), pad + 92, y, 324);
            _cmbTheme.SelectedIndexChanged += OnChanged;
            Controls.Add(_cmbTheme);
            y += 44;

            // Duration slider
            AddRowLabel("停留时长：", pad, y + 4);
            _trkDuration = new TrackBar
            {
                Minimum = 6,
                Maximum = 35,
                TickFrequency = 5,
                SmallChange = 1,
                LargeChange = 5,
                Value = Math.Max(6, Math.Min(35, _cfg.DurationMs / 100)),
                Location = new Point(pad + 88, y - 2),
                Size = new Size(256, 36)
            };
            _trkDuration.ValueChanged += OnChanged;
            Controls.Add(_trkDuration);

            _lblDurationVal = new Label
            {
                Text = (_trkDuration.Value * 100) + " ms",
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(37, 99, 235),
                Location = new Point(pad + 350, y + 4)
            };
            Controls.Add(_lblDurationVal);
            y += 48;

            // Status hint
            _lblStatus = new Label
            {
                Text = "配置文件：" + ShotConfig.ResolveConfigPath(true),
                ForeColor = Color.FromArgb(100, 116, 139),
                Font = new Font("Microsoft YaHei UI", 8f),
                AutoSize = false,
                Size = new Size(416, 20),
                Location = new Point(pad, y)
            };
            Controls.Add(_lblStatus);
            y += 28;

            // Action buttons
            var btnTest = new Button
            {
                Text = "测试浮窗效果",
                Size = new Size(140, 36),
                Location = new Point(pad, y),
                FlatStyle = FlatStyle.System
            };
            btnTest.Click += (s, e) =>
            {
                SaveCurrent();
                ShotConfig snap = ShotConfig.Load();
                if (!snap.Enabled && !snap.SoundEnabled)
                {
                    MessageBox.Show("你当前同时关闭了浮窗和提示音，先勾选至少一项即可预览。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                var t = new Thread(() => ShotOsd.ShowWithConfig(snap, "已截取屏幕（预览）", "已保存至 I:\\Pictures\\Screenshots 并复制", "HDR", true));
                t.IsBackground = true;
                t.Start();
            };
            Controls.Add(btnTest);

            var btnClose = new Button
            {
                Text = "保存并关闭",
                Size = new Size(126, 36),
                Location = new Point(460 - pad - 126, y),
                FlatStyle = FlatStyle.System
            };
            btnClose.Click += (s, e) => { SaveCurrent(); Close(); };
            Controls.Add(btnClose);

            _loading = false;
            UpdateEnableState();
            // Ensure shot_config.json exists on first launch
            SaveCurrent();
        }

        private void AddRowLabel(string text, int x, int y)
        {
            Controls.Add(new Label
            {
                Text = text,
                AutoSize = true,
                Location = new Point(x, y)
            });
        }

        private static ComboBox CreateCombo(string[] items, int selectedIdx, int x, int y, int width)
        {
            var cb = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(x, y),
                Size = new Size(width, 28)
            };
            cb.Items.AddRange(items);
            cb.SelectedIndex = (selectedIdx >= 0 && selectedIdx < items.Length) ? selectedIdx : 0;
            return cb;
        }

        private void UpdateEnableState()
        {
            bool on = _chkOsd.Checked;
            _cmbMonitor.Enabled = on;
            _cmbPos.Enabled = on;
            _cmbTheme.Enabled = on;
            _trkDuration.Enabled = on;
        }

        private void OnChanged(object sender, EventArgs e)
        {
            if (_loading) return;
            _lblDurationVal.Text = (_trkDuration.Value * 100) + " ms";
            UpdateEnableState();
            SaveCurrent();
        }

        private void SaveCurrent()
        {
            _cfg.Enabled = _chkOsd.Checked;
            _cfg.SoundEnabled = _chkSound.Checked;
            _cfg.MonitorTarget = MonitorKeys[Math.Max(0, _cmbMonitor.SelectedIndex)];
            _cfg.Position = PosKeys[Math.Max(0, _cmbPos.SelectedIndex)];
            _cfg.Theme = ThemeKeys[Math.Max(0, _cmbTheme.SelectedIndex)];
            _cfg.DurationMs = _trkDuration.Value * 100;
            _cfg.Save();
            _lblStatus.Text = "已自动保存：" + ShotConfig.ResolveConfigPath(true);
        }
    }
}
