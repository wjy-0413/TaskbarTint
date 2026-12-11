using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace TaskbarTint
{
    /// <summary>托盘常驻 + 状态机（按显示器动态切换外观）。</summary>
    internal sealed class TaskbarTintContext : ApplicationContext
    {
        private readonly AppConfig _config;
        private readonly bool _background;
        private readonly NotifyIcon _tray;
        private readonly Control _marshal;
        private readonly System.Windows.Forms.Timer _stateTimer;
        private readonly System.Windows.Forms.Timer _watchTimer;

        private readonly Dictionary<IntPtr, long> _applied = new Dictionary<IntPtr, long>();
        private IntPtr[] _lastBars = new IntPtr[0];

        private SettingsForm _settings;
        private ToolStripMenuItem[] _modeItems;
        private ToolStripMenuItem _maxToggle;
        private ToolStripMenuItem _startToggle;
        private ToolStripMenuItem _autoStartItem;

        private bool _startOpen;
        private bool _maximized;
        private IntPtr _maximizedMonitor = IntPtr.Zero;
        private int _tick;
        private bool _quitting;

        public TaskbarTintContext(CommandLine options)
        {
            _config = AppConfig.Load();
            _background = options.Background;

            if (!System.IO.File.Exists(AppConfig.ConfigPath))
            {
                try { _config.Save(); } catch (Exception) { }
            }

            _marshal = new Control();
            _marshal.CreateControl();

            _tray = new NotifyIcon
            {
                Icon = IconFactory.AppIcon,
                Text = "TaskbarTint",
                Visible = true,
                ContextMenuStrip = BuildMenu()
            };
            _tray.MouseClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Left) ShowSettings();
            };

            _stateTimer = new System.Windows.Forms.Timer { Interval = 250 };
            _stateTimer.Tick += (s, e) => UpdateDynamicState();

            _watchTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            _watchTimer.Tick += (s, e) => WatchTaskbars();

            SingleInstance.Listen(OnSignal);

            UpdateTrayText();
            Apply(true);

            _stateTimer.Start();
            _watchTimer.Start();

            if (options.Set.HasValue)
            {
                SetBase(options.Set.Value, true);
            }

            if (!_background) ShowSettings();

            Log.Info("TaskbarTint 已启动，基础外观 = " + AppearanceInfo.Name(_config.Base));
            WarnAboutConflicts();
        }

        public AppConfig Config
        {
            get { return _config; }
        }

        public bool IsAutoHide
        {
            get { return Native.IsTaskbarAutoHide(); }
        }

        public string StatusText
        {
            get
            {
                Appearance a = _config.Base;
                if (AppearanceInfo.UsesTransparency(a))
                {
                    return "当前 " + AppearanceInfo.Name(a) + " · " + _config.EffectiveOpacity + "%";
                }
                return "当前 " + AppearanceInfo.Name(a);
            }
        }

        // ---------- 对外操作 ----------

        public void SetBase(Appearance appearance, bool save)
        {
            _config.Base = appearance;
            if (save) _config.Save();
            Apply(true);
            UpdateTrayText();
            RefreshSettings();
        }

        public void SetTint(Color color, bool save)
        {
            _config.TintColor = color;
            if (save) _config.Save();
            Apply(true);
            RefreshSettings();
        }

        public void SetOpacity(int value, bool save)
        {
            value = Math.Max(0, Math.Min(100, value));

            bool changed = value != _config.Opacity;
            if (!changed && !save) return;

            if (changed) _config.Opacity = value;
            if (save) _config.Save();

            if (!changed) return;

            Apply(true);
            UpdateTrayText();
            RefreshSettings();
        }

        public void SetMaximizedEnabled(bool enabled)
        {
            _config.MaximizedEnabled = enabled;
            _config.Save();
            Apply(true);
            SyncMenu();
            RefreshSettings();
        }

        public void SetMaximizedMode(Appearance appearance)
        {
            _config.Maximized = appearance;
            _config.MaximizedEnabled = true;
            _config.Save();
            Apply(true);
            SyncMenu();
            RefreshSettings();
        }

        public void SetStartEnabled(bool enabled)
        {
            _config.StartEnabled = enabled;
            _config.Save();
            Apply(true);
            SyncMenu();
            RefreshSettings();
        }

        public void SetStartMode(Appearance appearance)
        {
            _config.Start = appearance;
            _config.StartEnabled = true;
            _config.Save();
            Apply(true);
            SyncMenu();
            RefreshSettings();
        }

        public void ToggleAutoStart()
        {
            try
            {
                bool enabled = !AutoStartManager.IsEnabled();
                AutoStartManager.Set(enabled);
                _config.AutoStart = enabled;
                _config.Save();
                Log.Info("开机自启 -> " + enabled);
            }
            catch (Exception ex)
            {
                Log.Error("设置开机自启失败", ex);
            }

            SyncMenu();
            RefreshSettings();
        }

        public void ResetDefaults()
        {
            var fresh = new AppConfig();
            fresh.AutoStart = AutoStartManager.IsEnabled();
            _config.Base = fresh.Base;
            _config.Opacity = fresh.Opacity;
            _config.Tint = fresh.Tint;
            _config.MaximizedEnabled = fresh.MaximizedEnabled;
            _config.Maximized = fresh.Maximized;
            _config.StartEnabled = fresh.StartEnabled;
            _config.Start = fresh.Start;
            _config.AutoStart = fresh.AutoStart;
            _config.Save();

            Apply(true);
            UpdateTrayText();
            SyncMenu();
            RefreshSettings();
            Log.Info("已恢复默认设置");
        }

        /// <summary>所有任务栏回到系统原生外观（不退出）。</summary>
        public void RestoreSystem()
        {
            foreach (IntPtr bar in Native.GetTaskbars()) Native.ResetTaskbar(bar);
            _applied.Clear();
            Log.Info("任务栏已恢复系统默认");
        }

        public void ShowSettings()
        {
            try
            {
                if (_quitting) return;

                if (_marshal.InvokeRequired)
                {
                    try { _marshal.BeginInvoke(new Action(ShowSettings)); }
                    catch (Exception ex) { Log.Error("投递到界面线程失败", ex); }
                    return;
                }

                if (_settings == null || _settings.IsDisposed)
                {
                    _settings = new SettingsForm(this);
                }

                if (!_settings.Visible) _settings.Show();
                _settings.Activate();
                Native.BringToFront(_settings.Handle);
                _settings.RefreshUi();
            }
            catch (Exception ex)
            {
                Log.Error("打开设置窗失败", ex);
            }
        }

        public void HideSettings()
        {
            if (_settings != null && _settings.Visible) _settings.Hide();
        }

        public void Quit()
        {
            if (_quitting) return;
            _quitting = true;

            try { _stateTimer.Stop(); _stateTimer.Dispose(); } catch (Exception) { }
            try { _watchTimer.Stop(); _watchTimer.Dispose(); } catch (Exception) { }
            try { SingleInstance.Stop(); } catch (Exception) { }

            try { RestoreSystem(); } catch (Exception) { }

            try
            {
                if (_settings != null)
                {
                    _settings.AllowClose();
                    _settings.Close();
                    _settings.Dispose();
                    _settings = null;
                }
            }
            catch (Exception) { }

            try
            {
                _tray.Visible = false;
                _tray.Dispose();
            }
            catch (Exception) { }

            try { IconFactory.Dispose(); } catch (Exception) { }
            try { _marshal.Dispose(); } catch (Exception) { }

            Log.Info("TaskbarTint 已退出");
            ExitThread();
        }

        // ---------- 内部 ----------

        private void OnSignal()
        {
            if (_marshal.IsDisposed) return;
            try
            {
                _marshal.BeginInvoke(new Action(() =>
                {
                    string command = Ipc.ReadAndClear();
                    if (!string.IsNullOrEmpty(command))
                    {
                        if (command.StartsWith("set ", StringComparison.OrdinalIgnoreCase))
                        {
                            Appearance appearance;
                            if (AppearanceInfo.TryParse(command.Substring(4).Trim(), out appearance))
                            {
                                SetBase(appearance, true);
                                return;
                            }
                        }
                        else if (string.Equals(command, "reset", StringComparison.OrdinalIgnoreCase))
                        {
                            RestoreSystem();
                            return;
                        }
                    }

                    ShowSettings();
                }));
            }
            catch (Exception ex)
            {
                Log.Error("处理外部命令失败", ex);
            }
        }

        private void UpdateDynamicState()
        {
            if (_quitting) return;

            bool startOpen = _config.StartEnabled && Native.IsShellFlyoutOpen();

            IntPtr foreground = Native.ForegroundWindow();
            bool maximized = false;
            IntPtr monitor = IntPtr.Zero;

            if (_config.MaximizedEnabled && foreground != IntPtr.Zero && !IsIgnoredWindow(foreground))
            {
                if (Native.IsMaximized(foreground))
                {
                    maximized = true;
                    monitor = Native.MonitorOf(foreground);
                }
            }

            if (startOpen == _startOpen && maximized == _maximized && monitor == _maximizedMonitor) return;

            _startOpen = startOpen;
            _maximized = maximized;
            _maximizedMonitor = monitor;
            Log.Info("动态外观切换：开始菜单=" + startOpen + " 最大化窗口=" + maximized);
            Apply(false);
        }

        private bool IsIgnoredWindow(IntPtr hwnd)
        {
            string cls = Native.ClassNameOf(hwnd);
            if (cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd") return true;
            if (cls == "Progman" || cls == "WorkerW") return true;

            uint pid;
            Native.GetWindowThreadProcessId(hwnd, out pid);
            return pid == (uint)Process.GetCurrentProcess().Id;
        }

        private void WatchTaskbars()
        {
            if (_quitting) return;
            _tick++;

            IntPtr[] bars = Native.GetTaskbars();
            bool changed = bars.Length != _lastBars.Length;
            if (!changed)
            {
                for (int i = 0; i < bars.Length; i++)
                {
                    if (bars[i] != _lastBars[i]) { changed = true; break; }
                }
            }

            if (changed)
            {
                _lastBars = bars;
                _applied.Clear();
                Log.Info("任务栏窗口发生变化，重新应用");
                Apply(true);
                return;
            }

            // 每 10 秒自愈一次：Explorer 偶尔会把 accent 属性重置掉。
            if (_tick % 10 == 0) Apply(true);
        }

        private void Apply(bool force)
        {
            if (_quitting) return;

            try
            {
                IntPtr[] bars = Native.GetTaskbars();
                _lastBars = bars;

                bool startOpen = _config.StartEnabled && Native.IsShellFlyoutOpen();
                IntPtr foreground = Native.ForegroundWindow();
                bool maximized = _config.MaximizedEnabled
                                 && foreground != IntPtr.Zero
                                 && !IsIgnoredWindow(foreground)
                                 && Native.IsMaximized(foreground);
                IntPtr foregroundMonitor = maximized ? Native.MonitorOf(foreground) : IntPtr.Zero;

                var alive = new HashSet<IntPtr>(bars);
                var stale = new List<IntPtr>();
                foreach (IntPtr key in _applied.Keys)
                {
                    if (!alive.Contains(key)) stale.Add(key);
                }
                foreach (IntPtr key in stale) _applied.Remove(key);

                foreach (IntPtr bar in bars)
                {
                    Appearance target = _config.Base;
                    if (startOpen)
                    {
                        target = _config.Start;
                    }
                    else if (maximized && Native.MonitorOf(bar) == foregroundMonitor)
                    {
                        target = _config.Maximized;
                    }

                    long key = ((long)(int)target << 32) | (uint)_config.Argb(target);
                    long previous;
                    if (!force && _applied.TryGetValue(bar, out previous) && previous == key) continue;

                    ApplyTo(bar, target);
                    _applied[bar] = key;
                }
            }
            catch (Exception ex)
            {
                Log.Error("应用外观失败", ex);
            }
        }

        private void ApplyTo(IntPtr bar, Appearance appearance)
        {
            if (appearance == Appearance.Normal)
            {
                Native.ResetTaskbar(bar);
                return;
            }

            Native.SetAccent(bar, AppearanceInfo.AccentState(appearance), _config.Argb(appearance));
        }

        private void UpdateTrayText()
        {
            string text = "TaskbarTint · " + AppearanceInfo.Name(_config.Base);
            if (AppearanceInfo.UsesTransparency(_config.Base)) text += " " + _config.EffectiveOpacity + "%";
            if (text.Length > 62) text = text.Substring(0, 62);
            _tray.Text = text;
        }

        private void RefreshSettings()
        {
            if (_settings != null && _settings.Visible) _settings.RefreshUi();
        }

        // ---------- 托盘菜单 ----------

        private ContextMenuStrip BuildMenu()
        {
            var menu = new ContextMenuStrip
            {
                Renderer = new DarkMenuRenderer(),
                Font = new Font("Microsoft YaHei UI", 9f),
                ShowImageMargin = true,
                Padding = new Padding(0, 5, 0, 5)
            };
            menu.Opening += (s, e) => SyncMenu();

            var open = new ToolStripMenuItem("打开设置…") { Font = new Font(menu.Font, FontStyle.Bold) };
            open.Click += (s, e) => ShowSettings();
            menu.Items.Add(open);
            menu.Items.Add(new ToolStripSeparator());

            _modeItems = new ToolStripMenuItem[AppearanceInfo.All.Length];
            for (int i = 0; i < AppearanceInfo.All.Length; i++)
            {
                Appearance appearance = AppearanceInfo.All[i];
                var item = new ToolStripMenuItem(AppearanceInfo.Name(appearance));
                item.Click += (s, e) => SetBase((Appearance)((ToolStripItem)s).Tag, true);
                item.Tag = appearance;
                _modeItems[i] = item;
                menu.Items.Add(item);
            }

            menu.Items.Add(new ToolStripSeparator());

            _maxToggle = new ToolStripMenuItem("窗口最大化时切换");
            _maxToggle.Click += (s, e) => SetMaximizedEnabled(!_config.MaximizedEnabled);
            menu.Items.Add(_maxToggle);

            _startToggle = new ToolStripMenuItem("开始菜单打开时切换");
            _startToggle.Click += (s, e) => SetStartEnabled(!_config.StartEnabled);
            menu.Items.Add(_startToggle);

            menu.Items.Add(new ToolStripSeparator());

            _autoStartItem = new ToolStripMenuItem("开机自启动");
            _autoStartItem.Click += (s, e) => ToggleAutoStart();
            menu.Items.Add(_autoStartItem);

            var restore = new ToolStripMenuItem("恢复系统默认外观");
            restore.Click += (s, e) => RestoreSystem();
            menu.Items.Add(restore);

            menu.Items.Add(new ToolStripSeparator());

            var exit = new ToolStripMenuItem("退出");
            exit.Click += (s, e) => Quit();
            menu.Items.Add(exit);

            SyncMenu();
            return menu;
        }

        private void SyncMenu()
        {
            if (_modeItems == null) return;

            for (int i = 0; i < _modeItems.Length; i++)
            {
                _modeItems[i].Checked = AppearanceInfo.All[i] == _config.Base;
            }

            if (_maxToggle != null) _maxToggle.Checked = _config.MaximizedEnabled;
            if (_startToggle != null) _startToggle.Checked = _config.StartEnabled;
            if (_autoStartItem != null) _autoStartItem.Checked = AutoStartManager.IsEnabled();
        }

        private void WarnAboutConflicts()
        {
            try
            {
                if (Process.GetProcessesByName("TranslucentTB").Length == 0) return;

                Log.Warn("检测到 TranslucentTB 正在运行，两者会互相覆盖任务栏外观");
                _tray.BalloonTipTitle = "TaskbarTint";
                _tray.BalloonTipText = "检测到 TranslucentTB 正在运行。两个程序会互相覆盖任务栏外观，建议只保留一个。";
                _tray.BalloonTipIcon = ToolTipIcon.Warning;
                _tray.ShowBalloonTip(5000);
            }
            catch (Exception) { }
        }
    }
}
