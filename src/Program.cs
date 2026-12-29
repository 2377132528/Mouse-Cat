using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CatCursor
{
    public sealed class CatCursorAppContext : ApplicationContext
    {
        private readonly AppSettings _settings;
        private readonly AudioEngine _audio;
        private readonly CompanionManager _companion;
        private readonly GlobalInputHook _hook;
        private readonly SystemCursorManager _cursorMgr;
        private readonly CatController _controller;
        private readonly OverlayForm _overlay;
        private readonly SettingsForm _settingsForm;
        private readonly NotifyIcon _trayIcon;
        private readonly ToolStripMenuItem _pauseMenuItem;
        private readonly ToolStripMenuItem _soundMenuItem;
        private Icon _currentTrayIconHandle;
        private bool _exiting;

        public CatCursorAppContext(bool startMinimized)
        {
            Win32Native.timeBeginPeriod(1);

            _settings = AppSettings.Load();
            _audio = new AudioEngine();
            _audio.Enabled = _settings.SoundEnabled;
            _audio.Volume = _settings.Volume / 100f;
            _audio.CoatPitchRate = _settings.CreateActiveCoat().PitchRate;

            _companion = new CompanionManager(_settings);
            _companion.SpeechTriggered += delegate(string txt, bool playMeow)
            {
                if (playMeow && !_settings.Paused)
                {
                    _audio.PlayEvent(CatSoundEvent.MeowSoft);
                }
            };

            _cursorMgr = new SystemCursorManager();
            _controller = new CatController();
            _controller.Scale = _settings.Scale;
            _controller.AutoLoadingBusy = _settings.AutoBusyLoading;
            _controller.EnableTypingDesk = _settings.EnableTypingDesk;
            _controller.SoundTriggered += OnCatSoundTriggered;
            _controller.LoopSoundChanged += OnCatLoopSoundChanged;

            Win32Native.POINT startPt;
            if (Win32Native.GetCursorPos(out startPt))
            {
                _controller.Initialize(startPt.X, startPt.Y);
            }

            _overlay = new OverlayForm(_controller, _settings, _companion);
            _overlay.HotkeyPauseTriggered += TogglePaused;
            _overlay.HotkeyMeowTriggered += TriggerQuickMeow;

            // Global mouse & keyboard hooks
            _hook = new GlobalInputHook();
            _hook.LeftDown += delegate(int x, int y)
            {
                _companion.NotifyUserActivity(true);
                if (!_settings.Paused && !_overlay.SuppressedByPlayground) _controller.OnLeftDown(x, y);
            };
            _hook.LeftUp += delegate(int x, int y) { if (!_settings.Paused && !_overlay.SuppressedByPlayground) _controller.OnLeftUp(x, y); };
            _hook.RightDown += delegate(int x, int y)
            {
                _companion.NotifyUserActivity(true);
                if (!_settings.Paused && !_overlay.SuppressedByPlayground) _controller.OnRightDown(x, y);
            };
            _hook.MiddleDown += delegate(int x, int y)
            {
                _companion.NotifyUserActivity(true);
                if (!_settings.Paused && !_overlay.SuppressedByPlayground) _controller.OnMiddleDown(x, y);
            };
            _hook.MouseWheel += delegate(int d)
            {
                _companion.NotifyUserActivity(false);
                if (!_settings.Paused && !_overlay.SuppressedByPlayground) _controller.OnScroll(d);
            };
            _hook.VolumeKeyPressed += OnVolumeKeyPressed;
            _hook.KeyDown += OnGlobalKeyDown;
            _hook.KeyUp += OnGlobalKeyUp;
            _hook.Install();

            // Settings, Cat Care/Shop, Playground & Sprite Sheet UI window
            _settingsForm = new SettingsForm(_settings, _audio, _companion);
            _settingsForm.SettingsChanged += OnSettingsChanged;
            _settingsForm.PauseToggled += TogglePaused;
            _settingsForm.QuitRequested += ExitApplication;

            // Real-time geometric Playground hit-test so overlay NEVER freezes or sticks!
            _overlay.IsInsidePlaygroundCheck = delegate(int sx, int sy)
            {
                return _settingsForm.IsScreenPointInActivePlayground(sx, sy);
            };
            _overlay.EffectiveSuppressionChanged += delegate(bool inside)
            {
                _cursorMgr.Apply(_settings.CursorMode, _settings.Paused || inside);
            };

            // System Tray
            ContextMenuStrip menu = new ContextMenuStrip();
            ToolStripMenuItem openItem = new ToolStripMenuItem("打开设置与游乐场 (Settings)");
            openItem.Font = new Font(openItem.Font, FontStyle.Bold);
            openItem.Click += delegate { ShowSettingsWindow(0); };
            menu.Items.Add(openItem);

            ToolStripMenuItem careItem = new ToolStripMenuItem("喂猫 / 铲屎 / 美容与商城 (Cat Care & Shop)");
            careItem.Click += delegate { ShowSettingsWindow(1); };
            menu.Items.Add(careItem);

            menu.Items.Add(new ToolStripSeparator());

            _pauseMenuItem = new ToolStripMenuItem("暂停猫咪光标 (Ctrl+Alt+P)");
            _pauseMenuItem.Click += delegate { TogglePaused(); };
            menu.Items.Add(_pauseMenuItem);

            ToolStripMenuItem meowItem = new ToolStripMenuItem("喵一声！(Ctrl+Alt+M)");
            meowItem.Click += delegate { TriggerQuickMeow(); };
            menu.Items.Add(meowItem);

            _soundMenuItem = new ToolStripMenuItem("开启声音 (Sound)");
            _soundMenuItem.CheckOnClick = false;
            _soundMenuItem.Click += delegate
            {
                _settings.SoundEnabled = !_settings.SoundEnabled;
                OnSettingsChanged();
            };
            menu.Items.Add(_soundMenuItem);

            ToolStripMenuItem coatMenu = new ToolStripMenuItem("切换毛色 (Coat)");
            AddCoatMenuItem(coatMenu, CoatId.Black, "小黑猫 (Black)");
            AddCoatMenuItem(coatMenu, CoatId.Orange, "橘纹猫 (Orange Striped)");
            AddCoatMenuItem(coatMenu, CoatId.Tuxedo, "奶牛猫 (Tuxedo)");
            AddCoatMenuItem(coatMenu, CoatId.White, "小白猫 (Snow White)");
            AddCoatMenuItem(coatMenu, CoatId.GreyTabby, "银渐层 (Silver Tabby)");
            AddCoatMenuItem(coatMenu, CoatId.Calico, "三花猫 (Calico)");
            menu.Items.Add(coatMenu);

            ToolStripMenuItem cursorMenu = new ToolStripMenuItem("指针模式 (Cursor Mode)");
            AddCursorModeItem(cursorMenu, CursorDisplayMode.SubtleDot, "微光圆点 (Subtle Dot)");
            AddCursorModeItem(cursorMenu, CursorDisplayMode.Hidden, "隐藏系统指针 (Hidden)");
            AddCursorModeItem(cursorMenu, CursorDisplayMode.KeepNative, "保留系统指针 (Keep Native)");
            menu.Items.Add(cursorMenu);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem quitItem = new ToolStripMenuItem("退出 Cat Cursor (恢复系统指针)");
            quitItem.Click += delegate { ExitApplication(); };
            menu.Items.Add(quitItem);

            _trayIcon = new NotifyIcon
            {
                Text = "Cat Cursor - Windows 本地版",
                ContextMenuStrip = menu,
                Visible = true
            };
            _trayIcon.MouseClick += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) ShowSettingsWindow();
            };

            // Safety hooks for session end / crash cursor restore
            SystemEvents.SessionEnding += OnSessionEnding;
            Application.ApplicationExit += OnAppExit;

            // Show overlay and apply initial settings
            _overlay.Show();
            OnSettingsChanged();

            if (!startMinimized)
            {
                ShowSettingsWindow();
            }
        }

        private void AddCoatMenuItem(ToolStripMenuItem parent, CoatId id, string label)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(label);
            item.Click += delegate
            {
                _settings.Coat = id;
                OnSettingsChanged();
            };
            parent.DropDownItems.Add(item);
        }

        private void AddCursorModeItem(ToolStripMenuItem parent, CursorDisplayMode mode, string label)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(label);
            item.Click += delegate
            {
                _settings.CursorMode = mode;
                OnSettingsChanged();
            };
            parent.DropDownItems.Add(item);
        }

        private void OnCatSoundTriggered(CatSoundEvent ev)
        {
            if (!_settings.Paused && !_overlay.SuppressedByPlayground)
            {
                _audio.PlayEvent(ev);
            }
        }

        private void OnCatLoopSoundChanged(string name, bool active)
        {
            if (_settings.Paused || _overlay.SuppressedByPlayground)
            {
                _audio.SetLoop(name, false);
            }
            else
            {
                _audio.SetLoop(name, active);
            }
        }

        private void OnVolumeKeyPressed(int dir)
        {
            if (_settings.Paused) return;
            if (_overlay.SuppressedByPlayground)
            {
                _settingsForm.NotifyVolumeKey(dir);
            }
            else
            {
                _controller.TriggerMeow(dir >= 0);
            }
        }

        private void OnGlobalKeyDown(uint vkCode)
        {
            _companion.NotifyUserActivity(false);
            if (_settings.Paused || !_settings.EnableTypingDesk) return;
            if (_overlay.SuppressedByPlayground)
            {
                _settingsForm.NotifyKeyDown(vkCode);
            }
            else
            {
                _controller.OnKeyDown(vkCode);
            }
        }

        private void OnGlobalKeyUp(uint vkCode)
        {
            if (_overlay.SuppressedByPlayground)
            {
                _settingsForm.NotifyKeyUp(vkCode);
            }
            _controller.OnKeyUp(vkCode);
        }

        public void TogglePaused()
        {
            _settings.Paused = !_settings.Paused;
            if (_settings.Paused)
            {
                _audio.StopAllLoops();
            }
            OnSettingsChanged();
        }

        public void TriggerQuickMeow()
        {
            if (_settings.Paused) return;
            _controller.TriggerMeow(true);
        }

        private void OnSettingsChanged()
        {
            CatCoat coat = _settings.CreateActiveCoat();
            _audio.Enabled = _settings.SoundEnabled;
            _audio.Volume = _settings.Volume / 100f;
            _audio.CoatPitchRate = coat.PitchRate;

            _overlay.ApplySettings(_settings);
            _cursorMgr.Apply(_settings.CursorMode, _settings.Paused || _overlay.SuppressedByPlayground);
            _settings.Save();

            // Update tray icon & menu state
            UpdateTrayIcon(coat);
            _pauseMenuItem.Text = _settings.Paused ? "恢复猫咪光标 (Ctrl+Alt+P)" : "暂停猫咪光标 (Ctrl+Alt+P)";
            _soundMenuItem.Checked = _settings.SoundEnabled;
            _trayIcon.Text = _settings.Paused
                ? "Cat Cursor (已暂停 · 点击打开)"
                : string.Format("Cat Cursor · 亲密度 {0:0}% · 喵币 {1}", _settings.Intimacy, _settings.Coins);

            _settingsForm.RefreshFromSettings();
        }

        private void UpdateTrayIcon(CatCoat coat)
        {
            using (Bitmap bmp = CatRenderer.RenderCatHeadBitmap(coat, 32, true))
            {
                IntPtr hIcon = bmp.GetHicon();
                Icon next = (Icon)Icon.FromHandle(hIcon).Clone();
                Win32Native.DestroyIcon(hIcon);

                _trayIcon.Icon = next;
                _settingsForm.SetWindowIcon(next);

                if (_currentTrayIconHandle != null)
                {
                    _currentTrayIconHandle.Dispose();
                }
                _currentTrayIconHandle = next;
            }
        }

        private void ShowSettingsWindow()
        {
            ShowSettingsWindow(-1);
        }

        private void ShowSettingsWindow(int tabIndex)
        {
            if (tabIndex >= 0) _settingsForm.OpenTab(tabIndex);
            if (!_settingsForm.Visible)
            {
                _settingsForm.Show();
            }
            if (_settingsForm.WindowState == FormWindowState.Minimized)
            {
                _settingsForm.WindowState = FormWindowState.Normal;
            }
            _settingsForm.Activate();
        }

        private void OnSessionEnding(object sender, SessionEndingEventArgs e)
        {
            _cursorMgr.Restore();
        }

        private void OnAppExit(object sender, EventArgs e)
        {
            _cursorMgr.Restore();
        }

        private void ExitApplication()
        {
            if (_exiting) return;
            _exiting = true;

            SystemEvents.SessionEnding -= OnSessionEnding;
            Application.ApplicationExit -= OnAppExit;

            _cursorMgr.Dispose();
            _hook.Dispose();
            _audio.Dispose();
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            if (_currentTrayIconHandle != null) _currentTrayIconHandle.Dispose();
            _overlay.Close();
            _overlay.Dispose();
            _settingsForm.ForceClose();
            Win32Native.timeEndPeriod(1);

            ExitThread();
        }
    }

    internal static class Program
    {
        private static Mutex _singleInstanceMutex;

        [STAThread]
        private static void Main(string[] args)
        {
            // Watchdog mode: silently wait for main process exit and restore OS cursors if killed abnormally
            if (args != null && args.Length >= 2 && args[0] == "--watchdog")
            {
                int pid;
                if (int.TryParse(args[1], out pid))
                {
                    SystemCursorManager.RunWatchdogLoop(pid);
                }
                return;
            }

            // Guarantee cursor restoration on any unhandled exception
            AppDomain.CurrentDomain.UnhandledException += delegate
            {
                Win32Native.SystemParametersInfo(Win32Native.SPI_SETCURSORS, 0, IntPtr.Zero, 0);
            };
            Application.ThreadException += delegate
            {
                Win32Native.SystemParametersInfo(Win32Native.SPI_SETCURSORS, 0, IntPtr.Zero, 0);
            };

            bool createdNew;
            _singleInstanceMutex = new Mutex(true, "Local\\CatCursorWindows_SingleInstance_v1", out createdNew);
            if (!createdNew)
            {
                MessageBox.Show(
                    "Cat Cursor 已经在运行中，请在右下角系统托盘中点击小猫图标打开设置。",
                    "Cat Cursor",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            Win32Native.EnablePerMonitorDpiAwareness();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool startMinimized = false;
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (args[i] == "--minimized") startMinimized = true;
                }
            }

            try
            {
                Application.Run(new CatCursorAppContext(startMinimized));
            }
            finally
            {
                Win32Native.SystemParametersInfo(Win32Native.SPI_SETCURSORS, 0, IntPtr.Zero, 0);
                if (_singleInstanceMutex != null)
                {
                    _singleInstanceMutex.ReleaseMutex();
                    _singleInstanceMutex.Dispose();
                }
            }
        }
    }
}
