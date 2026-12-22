using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using NativeNotch.Services;
using Application = System.Windows.Application;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using DataFormats = System.Windows.DataFormats;
using DragDropEffects = System.Windows.DragDropEffects;
using DragEventArgs = System.Windows.DragEventArgs;
using TextBox = System.Windows.Controls.TextBox;

namespace NativeNotch.UI
{
    public class NotchWindow : Window
    {
        private const double WINDOW_W = 740;
        private const double WINDOW_H = 460;

        private const int WM_HOTKEY = 0x0312;
        private const int WM_CLIPBOARDUPDATE = 0x031D;

        private const int HOTKEY_TOGGLE = 0x4E54;
        private const int HOTKEY_CLIPBOARD = 0x4E55;
        private const int HOTKEY_LAUNCHER = 0x4E56;

        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_SHIFT = 0x0004;
        private const uint VK_SPACE = 0x20;
        private const uint VK_N = 0x4E;
        private const uint VK_V = 0x56;
        private const uint VK_Q = 0x51;
        private const uint VK_L = 0x4C;
        private const int VK_CAPITAL = 0x14;
        private const int VK_NUMLOCK = 0x90;

        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;

        [StructLayout(LayoutKind.Sequential)]
        private struct WIN_POINT { public int X; public int Y; }

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out WIN_POINT lpPoint);
        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);
        [DllImport("user32.dll")]
        private static extern short GetKeyState(int nVirtKey);

        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private static readonly int[] CompactBarIdx = new int[] { 1, 5, 10, 15, 20 };

        // Core & v1.3 Services
        private readonly AppSettings _settings;
        private readonly MediaService _mediaSvc = new MediaService();
        private readonly AudioService _audioSvc = new AudioService();
        private readonly SpectrumService _spectrumSvc = new SpectrumService();
        private readonly SystemService _systemSvc = new SystemService();
        private readonly ProductivityService _prodSvc = new ProductivityService();
        private readonly FullscreenService _fullscreenSvc = new FullscreenService();
        private readonly FileDropService _fileDropSvc;
        private readonly ClipboardService _clipSvc;
        private readonly LauncherService _launcherSvc = new LauncherService();
        private readonly UpdateService _updateSvc = new UpdateService();
        private readonly NotificationService _notifSvc;

        // Runtime State
        private volatile bool _running = true;
        private readonly AutoResetEvent _pollWake = new AutoResetEvent(false);
        private double _dpiX = 1.0;
        private double _dpiY = 1.0;
        private Screen _currentScreen = Screen.PrimaryScreen;
        private bool _expanded = false;
        private bool _userHidden = false;
        private bool _fullscreenHidden = false;
        private string _activeTabId = "media";
        private bool _vizSettledSilent = false;
        private readonly double[] _specBuf = new double[SpectrumService.NUM_BARS];

        // Snapshots & Smart Notification change detection
        private MediaSnapshot _mediaSnap = null;
        private SystemSnapshot _sysSnap = null;
        private string _lastTrackKey = null;
        private BitmapImage _currentArt = null;

        private bool _audioInitialized = false;
        private int _lastMasterVol = -1;
        private bool _lastMasterMuted = false;
        private string _lastAudioDeviceId = "";
        private bool _powerInitialized = false;
        private bool _lastCharging = false;
        private bool _lastAcOnline = true;
        private bool _lowBatteryNotified = false;
        private bool _capsLockOn = false;
        private bool _numLockOn = false;
        private bool _lockKeysInitialized = false;

        // Smooth scroll-volume state (prevents jump & accidental expand)
        private readonly object _volScrollLock = new object();
        private int _pendingVolumeTarget = -1;
        private bool _volumeWriteQueued = false;
        private DateTime _ignoreVolumePollUntilUtc = DateTime.MinValue;
        private DateTime _suppressHoverUntilUtc = DateTime.MinValue;

        // Timers & Tray
        private DispatcherTimer _uiTickTimer;
        private DispatcherTimer _vizTimer;
        private DispatcherTimer _hoverExpandTimer;
        private DispatcherTimer _hoverCollapseTimer;
        private DispatcherTimer _dragAutoExpandTimer;
        private DispatcherTimer _cursorWatchTimer;
        private NotifyIcon _tray;

        // Visual Shell & Modular Views
        private Border _shell;
        private Border _bottomLaser;
        private Grid _shellInner;
        private CompactNotchView _compactView;
        private Grid _expandedView;
        private Border _topBarBorder;
        private StackPanel _tabsRow;
        private TextBlock _inlineToast;
        private NotchButton _pinBtn;
        private NotchButton _collapseBtn;
        private Grid _tabBodyHost;

        private MediaTabView _mediaView;
        private AudioTabView _audioView;
        private TimeTabView _timeView;
        private TasksTabView _tasksView;
        private ToolsTabView _toolsView;
        private SystemTabView _systemView;

        private readonly Dictionary<string, FrameworkElement> _tabViews = new Dictionary<string, FrameworkElement>();
        private readonly Dictionary<string, NotchButton> _tabButtons = new Dictionary<string, NotchButton>();
        private readonly Dictionary<string, TextBlock> _tabLabels = new Dictionary<string, TextBlock>();

        public NotchWindow(AppSettings settings)
        {
            _settings = settings;
            _settings.NormalizeTabs();

            _fileDropSvc = new FileDropService(_settings);
            _clipSvc = new ClipboardService(_settings);
            _notifSvc = new NotificationService(_settings, Dispatcher);
            _notifSvc.IsSuppressedCallback = delegate { return _expanded || _fullscreenHidden || _userHidden; };
            _notifSvc.NotificationShown += OnNotificationShown;
            _notifSvc.NotificationCleared += OnNotificationCleared;

            Title = "Notch";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            AllowDrop = true;
            Width = WINDOW_W;
            Height = WINDOW_H;
            FontFamily = Theme.UiFont;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);

            BuildVisualTree();
            ApplyAllSettings();
            SetupTray();

            if (_settings.Pinned)
            {
                _expanded = true;
                ApplyShellSizeImmediate();
                _compactView.Visibility = Visibility.Collapsed;
                _expandedView.Visibility = Visibility.Visible;
            }

            Theme.Changed += OnThemeChanged;
            _mediaSvc.MediaChanged += OnMediaServiceChanged;
            _fileDropSvc.Changed += OnFileDropChanged;

            PreviewKeyDown += OnWindowKeyDown;
            PreviewDragEnter += OnWindowDragEnter;
            PreviewDragOver += OnWindowDragOver;
            PreviewDragLeave += OnWindowDragLeave;
            PreviewDrop += OnWindowDrop;

            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            SystemEvents.PowerModeChanged += OnPowerModeChanged;

            SourceInitialized += OnSourceInitialized;
            Loaded += OnLoaded;
            Closing += OnClosing;
        }

        // =====================================================================
        // DIMENSIONS & MULTI-MONITOR POSITIONING
        // =====================================================================
        private double SizeScale()
        {
            if (_settings.SizePreset == "small") return 0.90;
            if (_settings.SizePreset == "large") return 1.12;
            return 1.0;
        }

        private double TargetCompactW()
        {
            double s = SizeScale();
            if (_compactView.IsDragHover) return Math.Round(236 * s);
            if (_compactView.HasActiveHud) return Math.Round(232 * s);
            if (_settings.Style == "peek") return Math.Round(92 * s);
            if (_compactView.IsExtraWideState) return Math.Round(256 * s);
            if (_compactView.IsWideState) return Math.Round(206 * s);
            return Math.Round(138 * s);
        }

        private double TargetCompactH()
        {
            double s = SizeScale();
            if (_compactView.IsDragHover) return Math.Round(30 * s);
            if (_compactView.HasActiveHud) return Math.Round(28 * s);
            if (_settings.Style == "peek") return 6;
            if (_compactView.IsWideState) return Math.Round(26 * s);
            return Math.Round(24 * s);
        }

        private double TargetExpandedW() { return Math.Round(618 * SizeScale()); }
        private double TargetExpandedH() { return Math.Round(354 * SizeScale()); }

        private CornerRadius TargetCornerRadius(bool expanded)
        {
            bool isPill = _settings.Style == "pill";
            if (expanded)
                return isPill ? new CornerRadius(26) : new CornerRadius(0, 0, 26, 26);
            if (_compactView.HasActiveHud || _compactView.IsDragHover)
                return isPill ? new CornerRadius(14) : new CornerRadius(0, 0, 14, 14);
            if (_settings.Style == "peek")
                return new CornerRadius(0, 0, 6, 6);
            return isPill ? new CornerRadius(13) : new CornerRadius(0, 0, 13, 13);
        }

        private Screen ResolveTargetScreen()
        {
            Screen[] all = Screen.AllScreens;
            if (all == null || all.Length == 0) return Screen.PrimaryScreen;

            if (_settings.MonitorMode == "active")
            {
                WIN_POINT pt;
                if (GetCursorPos(out pt))
                    return Screen.FromPoint(new System.Drawing.Point(pt.X, pt.Y));
            }
            else if (_settings.MonitorMode != "primary")
            {
                int idx;
                if (int.TryParse(_settings.MonitorMode, NumberStyles.Integer, CultureInfo.InvariantCulture, out idx))
                {
                    if (idx >= 0 && idx < all.Length) return all[idx];
                }
            }
            return Screen.PrimaryScreen;
        }

        private void UpdateCachedDpi()
        {
            try
            {
                PresentationSource src = PresentationSource.FromVisual(this);
                if (src != null && src.CompositionTarget != null)
                {
                    _dpiX = src.CompositionTarget.TransformToDevice.M11;
                    _dpiY = src.CompositionTarget.TransformToDevice.M22;
                }
            }
            catch (Exception ex) { AppLogger.Error("NotchWindow.Dpi", ex, 60); }
        }

        private void PositionOnTargetScreen()
        {
            UpdateCachedDpi();
            Screen scr = ResolveTargetScreen();
            if (scr == null) scr = Screen.PrimaryScreen;
            _currentScreen = scr;

            double dx = _dpiX > 0 ? _dpiX : 1.0;
            double dy = _dpiY > 0 ? _dpiY : 1.0;
            double scrLeftDip = scr.Bounds.Left / dx;
            double scrTopDip = scr.Bounds.Top / dy;
            double scrWidthDip = scr.Bounds.Width / dx;

            Left = Math.Round(scrLeftDip + (scrWidthDip - WINDOW_W) / 2.0);
            Top = Math.Round(scrTopDip);
        }

        // =====================================================================
        // WINDOW LIFECYCLE, WIN32 HOOKS & GLOBAL HOTKEYS
        // =====================================================================
        private void OnSourceInitialized(object sender, EventArgs e)
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
            SetWindowLong(hwnd, GWL_EXSTYLE, ex | WS_EX_TOOLWINDOW);

            HwndSource src = HwndSource.FromHwnd(hwnd);
            if (src != null) src.AddHook(WndProc);

            _clipSvc.AttachWindow(hwnd);
            RegisterAllHotkeys();
            PositionOnTargetScreen();
        }

        private void RegisterAllHotkeys()
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd == IntPtr.Zero) return;
                UnregisterAllHotkeys();

                if (!RegisterHotKey(hwnd, HOTKEY_TOGGLE, MOD_ALT, VK_SPACE))
                {
                    RegisterHotKey(hwnd, HOTKEY_TOGGLE, MOD_CONTROL | MOD_SHIFT, VK_N);
                }

                uint mod, vk;
                if (TryParseHotkey(_settings.HotkeyClipboard, out mod, out vk))
                {
                    RegisterHotKey(hwnd, HOTKEY_CLIPBOARD, mod, vk);
                }
                if (TryParseHotkey(_settings.HotkeyLauncher, out mod, out vk))
                {
                    RegisterHotKey(hwnd, HOTKEY_LAUNCHER, mod, vk);
                }
            }
            catch (Exception ex) { AppLogger.Error("NotchWindow.RegisterHotkeys", ex, 30); }
        }

        private void UnregisterAllHotkeys()
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd == IntPtr.Zero) return;
                UnregisterHotKey(hwnd, HOTKEY_TOGGLE);
                UnregisterHotKey(hwnd, HOTKEY_CLIPBOARD);
                UnregisterHotKey(hwnd, HOTKEY_LAUNCHER);
            }
            catch { }
        }

        private static bool TryParseHotkey(string spec, out uint mod, out uint vk)
        {
            mod = 0;
            vk = 0;
            if (string.IsNullOrEmpty(spec) || string.Equals(spec, "Off", StringComparison.OrdinalIgnoreCase))
                return false;

            if (string.Equals(spec, "Ctrl+Shift+V", StringComparison.OrdinalIgnoreCase))
            { mod = MOD_CONTROL | MOD_SHIFT; vk = VK_V; return true; }
            if (string.Equals(spec, "Alt+Shift+V", StringComparison.OrdinalIgnoreCase))
            { mod = MOD_ALT | MOD_SHIFT; vk = VK_V; return true; }
            if (string.Equals(spec, "Alt+Q", StringComparison.OrdinalIgnoreCase))
            { mod = MOD_ALT; vk = VK_Q; return true; }
            if (string.Equals(spec, "Ctrl+Shift+L", StringComparison.OrdinalIgnoreCase))
            { mod = MOD_CONTROL | MOD_SHIFT; vk = VK_L; return true; }
            return false;
        }

        private void OpenDirectToTool(int toolSubIndex)
        {
            _userHidden = false;
            _fullscreenHidden = false;
            PositionOnTargetScreen();
            if (!IsVisible) Show();
            Activate();
            SetExpanded(true);
            SwitchTab("tools");
            _toolsView.SwitchSub(toolSubIndex);
            Dispatcher.BeginInvoke(new Action(delegate {
                if (toolSubIndex == 1) _toolsView.Clipboard.FocusSearch();
                else if (toolSubIndex == 2) _toolsView.Launcher.FocusSearch();
            }), DispatcherPriority.Input);
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_CLIPBOARDUPDATE)
            {
                _clipSvc.OnClipboardUpdate();
                return IntPtr.Zero;
            }
            if (msg == WM_HOTKEY)
            {
                int id = wParam.ToInt32();
                if (id == HOTKEY_TOGGLE)
                {
                    _userHidden = false;
                    _fullscreenHidden = false;
                    PositionOnTargetScreen();
                    if (!IsVisible) Show();
                    SetExpanded(!_expanded);
                    handled = true;
                }
                else if (id == HOTKEY_CLIPBOARD)
                {
                    OpenDirectToTool(1);
                    handled = true;
                }
                else if (id == HOTKEY_LAUNCHER)
                {
                    OpenDirectToTool(2);
                    handled = true;
                }
            }
            else if (Program.WM_NOTCH_ACTIVATE != 0 && (uint)msg == Program.WM_NOTCH_ACTIVATE)
            {
                _userHidden = false;
                _fullscreenHidden = false;
                PositionOnTargetScreen();
                if (!IsVisible) Show();
                Activate();
                SetExpanded(true);
                handled = true;
            }
            return IntPtr.Zero;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            PositionOnTargetScreen();
            _spectrumSvc.Start(_settings.VisualizerPaused);
            _compactView.SetFileShelfCount(_fileDropSvc.Count);

            _capsLockOn = (GetKeyState(VK_CAPITAL) & 1) != 0;
            _numLockOn = (GetKeyState(VK_NUMLOCK) & 1) != 0;
            _lockKeysInitialized = true;

            Thread pollThread = new Thread(BackgroundPollLoop);
            pollThread.IsBackground = true;
            pollThread.Name = "NotchBackgroundPoller";
            pollThread.Start();

            _hoverExpandTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(145) };
            _hoverExpandTimer.Tick += delegate {
                _hoverExpandTimer.Stop();
                if (DateTime.UtcNow < _suppressHoverUntilUtc) return;
                if (_settings.HoverExpand && !_expanded && !_fullscreenHidden && IsCursorOverShell())
                    SetExpanded(true);
            };

            _hoverCollapseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(260) };
            _hoverCollapseTimer.Tick += delegate {
                _hoverCollapseTimer.Stop();
                if (!_settings.Pinned && _expanded && !IsCursorOverShell() && !(Keyboard.FocusedElement is TextBox))
                    SetExpanded(false);
            };

            _dragAutoExpandTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(380) };
            _dragAutoExpandTimer.Tick += delegate {
                _dragAutoExpandTimer.Stop();
                if (_compactView.IsDragHover && !_expanded)
                {
                    _compactView.SetDragHover(false);
                    _shell.BorderBrush = Theme.BorderHairline;
                    SetExpanded(true);
                    SwitchTab("tools");
                    _toolsView.SwitchSub(0);
                }
            };

            _cursorWatchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(160) };
            _cursorWatchTimer.Tick += OnCursorWatchTick;
            _cursorWatchTimer.Start();

            _uiTickTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            _uiTickTimer.Tick += OnUiTick;
            _uiTickTimer.Start();

            _vizTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            _vizTimer.Tick += OnVizTick;
            _vizTimer.Start();

            // Silent opt-in GitHub update check 4 seconds after startup
            if (_settings.AutoCheckUpdates)
            {
                DispatcherTimer updTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
                updTimer.Tick += delegate {
                    updTimer.Stop();
                    _systemView.TriggerSilentAutoUpdateCheck(delegate(UpdateCheckResult res) {
                        bool isFa = _settings.Lang == "fa";
                        _notifSvc.Post(new NotchNotification {
                            Category = NotificationCategory.Update,
                            Priority = NotificationPriority.Low,
                            Tone = NotificationTone.Success,
                            MergeKey = "update",
                            IconKey = Icons.Download,
                            IconStrokeOnly = true,
                            Title = isFa ? "نسخه جدید آماده است" : "Update available",
                            ValueText = "v" + res.LatestVersion,
                            DurationMs = 3500
                        });
                    });
                };
                updTimer.Start();
            }

            // Brief welcome reveal when not pinned
            if (!_settings.Pinned)
            {
                SetExpanded(true);
                DispatcherTimer introCollapse = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2000) };
                introCollapse.Tick += delegate {
                    introCollapse.Stop();
                    if (!_settings.Pinned && _expanded && !IsCursorOverShell())
                        SetExpanded(false);
                };
                introCollapse.Start();
            }
        }

        private void OnClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            _running = false;
            try { _pollWake.Set(); } catch { }
            _spectrumSvc.Stop();
            _clipSvc.DetachWindow();

            Theme.Changed -= OnThemeChanged;
            _mediaSvc.MediaChanged -= OnMediaServiceChanged;
            _fileDropSvc.Changed -= OnFileDropChanged;
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;

            if (_uiTickTimer != null) _uiTickTimer.Stop();
            if (_vizTimer != null) _vizTimer.Stop();
            if (_cursorWatchTimer != null) _cursorWatchTimer.Stop();
            if (_hoverExpandTimer != null) _hoverExpandTimer.Stop();
            if (_hoverCollapseTimer != null) _hoverCollapseTimer.Stop();
            if (_dragAutoExpandTimer != null) _dragAutoExpandTimer.Stop();

            UnregisterAllHotkeys();
            if (_tray != null)
            {
                _tray.Visible = false;
                _tray.Dispose();
            }
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(PositionOnTargetScreen));
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.StatusChange)
            {
                try { _pollWake.Set(); } catch { }
            }
        }

        private void OnMediaServiceChanged()
        {
            try { _pollWake.Set(); } catch { }
        }

        private void OnFileDropChanged()
        {
            Dispatcher.BeginInvoke(new Action(delegate {
                _compactView.SetFileShelfCount(_fileDropSvc.Count);
                if (!_expanded) AnimateCompactBounds();
            }));
        }

        // =====================================================================
        // KEYBOARD & DRAG-AND-DROP ON CLOSED / OPEN NOTCH
        // =====================================================================
        private void OnWindowKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == Key.Escape && _expanded)
            {
                if (Keyboard.FocusedElement is TextBox)
                {
                    Keyboard.ClearFocus();
                    e.Handled = true;
                    return;
                }
                if (_settings.Pinned)
                {
                    _settings.Pinned = false;
                    _settings.Save();
                    UpdatePinVisual();
                    RebuildTrayMenu();
                }
                SetExpanded(false);
                e.Handled = true;
            }
            else if (e.Key == Key.Tab && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control && _expanded)
            {
                CycleVisibleTab((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift ? -1 : 1);
                e.Handled = true;
            }
        }

        private void CycleVisibleTab(int dir)
        {
            List<string> visible = new List<string>();
            for (int i = 0; i < _settings.TabOrder.Count; i++)
            {
                string id = _settings.TabOrder[i];
                if (!_settings.HiddenTabs.Contains(id) && _tabViews.ContainsKey(id)) visible.Add(id);
            }
            if (visible.Count < 2) return;
            int idx = visible.IndexOf(_activeTabId);
            if (idx < 0) idx = 0;
            int next = (idx + dir + visible.Count) % visible.Count;
            SwitchTab(visible[next]);
        }

        private void OnWindowDragEnter(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            e.Effects = DragDropEffects.Copy;

            if (!_expanded)
            {
                _hoverExpandTimer.Stop();
                _compactView.SetDragHover(true);
                _compactView.Visibility = Visibility.Visible;
                _shell.BorderBrush = Theme.AccentBrush;
                AnimateCompactBounds();
                _dragAutoExpandTimer.Stop();
                _dragAutoExpandTimer.Start();
            }
            else if (_activeTabId != "tools")
            {
                SwitchTab("tools");
                _toolsView.SwitchSub(0);
            }
        }

        private void OnWindowDragOver(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            e.Effects = DragDropEffects.Copy;
        }

        private void OnWindowDragLeave(object sender, DragEventArgs e)
        {
            if (_dragAutoExpandTimer != null) _dragAutoExpandTimer.Stop();
            if (_compactView.IsDragHover)
            {
                _compactView.SetDragHover(false);
                _shell.BorderBrush = Theme.BorderHairline;
                if (!_expanded)
                {
                    if (_settings.Style == "peek" && !_compactView.HasActiveHud)
                        _compactView.Visibility = Visibility.Collapsed;
                    AnimateCompactBounds();
                }
            }
        }

        private void OnWindowDrop(object sender, DragEventArgs e)
        {
            if (_dragAutoExpandTimer != null) _dragAutoExpandTimer.Stop();
            if (_compactView.IsDragHover)
            {
                _compactView.SetDragHover(false);
                _shell.BorderBrush = Theme.BorderHairline;
            }

            if (!_expanded && e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files != null && files.Length > 0)
                {
                    int added = _fileDropSvc.AddPaths(files);
                    e.Handled = true;
                    if (added > 0) PostFileDropNotification(added);
                    else AnimateCompactBounds();
                }
            }
        }

        private void PostFileDropNotification(int addedCount)
        {
            bool isFa = _settings.Lang == "fa";
            string cnt = isFa ? JalaliHelper.ToFaDigits(addedCount.ToString()) : addedCount.ToString(CultureInfo.InvariantCulture);
            _notifSvc.Post(new NotchNotification {
                Category = NotificationCategory.FileDrop,
                Priority = NotificationPriority.Normal,
                Tone = NotificationTone.Accent,
                MergeKey = "filedrop",
                IconKey = Icons.Folder,
                IconStrokeOnly = true,
                Title = isFa ? "به قفسه فایل اضافه شد" : "Added to File Shelf",
                ValueText = "+" + cnt,
                DurationMs = _settings.NotificationDurationMs
            });
        }

        private void ShowInlineToast(string msg)
        {
            if (_inlineToast == null) return;
            _inlineToast.Text = msg;
            _inlineToast.Visibility = Visibility.Visible;
            DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1600) };
            t.Tick += delegate {
                t.Stop();
                if (_inlineToast.Text == msg) _inlineToast.Visibility = Visibility.Collapsed;
            };
            t.Start();
        }

        // =====================================================================
        // VISUAL TREE CONSTRUCTION
        // =====================================================================
        private void BuildVisualTree()
        {
            Grid stage = new Grid { Background = Brushes.Transparent, AllowDrop = true };

            _shell = new Border {
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Background = Theme.ShellBg,
                BorderBrush = Theme.BorderHairline,
                BorderThickness = new Thickness(1),
                ClipToBounds = true,
                AllowDrop = true,
                Effect = new DropShadowEffect {
                    Color = Colors.Black,
                    BlurRadius = 26,
                    ShadowDepth = 7,
                    Direction = 270,
                    Opacity = 0.58
                }
            };

            _shellInner = new Grid();

            _compactView = new CompactNotchView();
            _compactView.ExpandRequested += delegate { SetExpanded(true); };
            _compactView.VolumeScrolled += OnCompactVolumeScrolled;

            _expandedView = BuildExpandedView();
            _expandedView.Visibility = Visibility.Collapsed;

            _bottomLaser = new Border {
                Height = 1.8,
                VerticalAlignment = VerticalAlignment.Bottom,
                Background = Theme.LaserEdgeBrush,
                IsHitTestVisible = false
            };

            _shellInner.Children.Add(_compactView);
            _shellInner.Children.Add(_expandedView);
            _shellInner.Children.Add(_bottomLaser);
            _shell.Child = _shellInner;

            stage.Children.Add(_shell);
            Content = stage;
        }

        private Grid BuildExpandedView()
        {
            Grid root = new Grid { Margin = new Thickness(15, 11, 15, 13) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            _topBarBorder = new Border {
                BorderBrush = Theme.BorderHairline,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(0, 0, 0, 8)
            };
            Grid topBar = new Grid();
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _tabsRow = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
            Grid.SetColumn(_tabsRow, 0);
            topBar.Children.Add(_tabsRow);

            StackPanel actions = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            _inlineToast = new TextBlock {
                FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = Theme.SuccessText,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0),
                Visibility = Visibility.Collapsed
            };
            actions.Children.Add(_inlineToast);

            _pinBtn = new NotchButton(Icons.Make(Icons.Pin, 13, Theme.TextSecondary, true), 27, 27, 8, Theme.Surface, Theme.SurfaceHover, null);
            _pinBtn.Margin = new Thickness(0, 0, 5, 0);
            _pinBtn.Clicked += delegate {
                _settings.Pinned = !_settings.Pinned;
                _settings.Save();
                UpdatePinVisual();
                RebuildTrayMenu();
            };

            Border dash = new Border { Width = 11, Height = 2, CornerRadius = new CornerRadius(1), Background = Theme.TextSecondary };
            _collapseBtn = new NotchButton(dash, 27, 27, 8, Theme.Surface, Theme.SurfaceHover, null);
            _collapseBtn.Clicked += delegate {
                Keyboard.ClearFocus();
                if (_settings.Pinned) { _settings.Pinned = false; _settings.Save(); UpdatePinVisual(); RebuildTrayMenu(); }
                SetExpanded(false);
            };
            actions.Children.Add(_pinBtn);
            actions.Children.Add(_collapseBtn);
            Grid.SetColumn(actions, 1);
            topBar.Children.Add(actions);

            _topBarBorder.Child = topBar;
            Grid.SetRow(_topBarBorder, 0);
            root.Children.Add(_topBarBorder);

            // Modular Tab Views
            _mediaView = new MediaTabView(_mediaSvc, _audioSvc);
            _mediaView.WakePoll += delegate { try { _pollWake.Set(); } catch { } };
            _mediaView.ToggleVisualizerPaused += delegate {
                _settings.VisualizerPaused = !_settings.VisualizerPaused;
                _settings.Save();
                _spectrumSvc.SetPaused(_settings.VisualizerPaused);
            };

            _audioView = new AudioTabView(_audioSvc);
            _audioView.WakePoll += delegate { try { _pollWake.Set(); } catch { } };

            _timeView = new TimeTabView();
            _timeView.StateChanged += delegate {
                _tasksView.SetActiveTimeboxId(_timeView.ActiveTaskId);
                UpdateCompactPillState();
            };
            _timeView.TimerFinished += OnTimerFinished;

            _tasksView = new TasksTabView(_prodSvc, OnStartTaskTimebox, delegate { Activate(); });

            _toolsView = new ToolsTabView(_fileDropSvc, _clipSvc, _launcherSvc, _settings);
            _toolsView.FileDrop.FilesAdded += delegate(int cnt) {
                bool isFa = _settings.Lang == "fa";
                ShowInlineToast(isFa ? "+" + JalaliHelper.ToFaDigits(cnt.ToString()) + " فایل" : "+" + cnt + " added");
            };
            _toolsView.Clipboard.InputFocused += delegate { Activate(); };
            _toolsView.Clipboard.ItemCopied += delegate(string preview) {
                bool isFa = _settings.Lang == "fa";
                if (!_settings.Pinned)
                {
                    SetExpanded(false);
                    _notifSvc.Post(new NotchNotification {
                        Category = NotificationCategory.Clipboard,
                        Priority = NotificationPriority.Normal,
                        Tone = NotificationTone.Success,
                        MergeKey = "clipboard",
                        IconKey = Icons.Copy,
                        IconStrokeOnly = true,
                        Title = isFa ? "در کلیپ‌بورد کپی شد" : "Copied to clipboard",
                        ValueText = "✓",
                        DurationMs = Math.Min(_settings.NotificationDurationMs, 1700)
                    });
                }
                else
                {
                    ShowInlineToast(isFa ? "کپی شد" : "Copied");
                }
            };
            _toolsView.Launcher.InputFocused += delegate { Activate(); };
            _toolsView.Launcher.ItemLaunched += delegate {
                if (!_settings.Pinned) SetExpanded(false);
            };

            _systemView = new SystemTabView(_settings, _updateSvc);
            _systemView.SettingsChanged += ApplyAllSettings;
            _systemView.HotkeysChanged += RegisterAllHotkeys;
            _systemView.InputFocused += delegate { Activate(); };
            _systemView.QuitRequested += delegate { Close(); Application.Current.Shutdown(); };
            _systemView.ApplyUpdateRequested += delegate(string verifiedPath) {
                if (_updateSvc.ApplyVerifiedUpdateAndRestart(verifiedPath))
                {
                    Close();
                    Application.Current.Shutdown();
                }
            };

            _tabViews["media"] = _mediaView;
            _tabViews["audio"] = _audioView;
            _tabViews["time"] = _timeView;
            _tabViews["tasks"] = _tasksView;
            _tabViews["tools"] = _toolsView;
            _tabViews["system"] = _systemView;

            _tabBodyHost = new Grid { Margin = new Thickness(0, 10, 0, 0) };
            foreach (KeyValuePair<string, FrameworkElement> kv in _tabViews)
            {
                kv.Value.Visibility = Visibility.Collapsed;
                _tabBodyHost.Children.Add(kv.Value);
            }

            Grid.SetRow(_tabBodyHost, 1);
            root.Children.Add(_tabBodyHost);
            return root;
        }

        private void OnTimerFinished(bool wasTask)
        {
            _tasksView.SetActiveTimeboxId(null);
            UpdateCompactPillState();

            // Regression fix: NEVER pop over an active fullscreen game or movie!
            if (_fullscreenHidden && _settings.HideInFullscreen)
            {
                return;
            }

            bool isFa = _settings.Lang == "fa";
            if (!_expanded && !_userHidden)
            {
                _notifSvc.Post(new NotchNotification {
                    Category = NotificationCategory.Timer,
                    Priority = NotificationPriority.High,
                    Tone = NotificationTone.Success,
                    MergeKey = "timer",
                    IconKey = Icons.Clock,
                    IconStrokeOnly = true,
                    Title = wasTask
                        ? (isFa ? "تایم‌باکس به پایان رسید" : "Timebox complete")
                        : (isFa ? "زمان تمرکز به پایان رسید" : "Focus timer complete"),
                    ValueText = "00:00",
                    DurationMs = 3500
                });
            }
            else if (_expanded)
            {
                SwitchTab(wasTask ? "tasks" : "time");
                ShowInlineToast(isFa ? "زمان تمام شد" : "Time's up");
            }
        }

        private void RebuildTabNavigation()
        {
            _settings.NormalizeTabs();
            _tabsRow.Children.Clear();
            _tabButtons.Clear();
            _tabLabels.Clear();

            bool isFa = _settings.Lang == "fa";
            string firstVisible = "system";
            bool foundActive = false;

            for (int i = 0; i < _settings.TabOrder.Count; i++)
            {
                string id = _settings.TabOrder[i];
                if (_settings.HiddenTabs.Contains(id)) continue;
                if (firstVisible == "system" && id != "system") firstVisible = id;
                if (id == _activeTabId) foundActive = true;

                string iconData = Icons.Music;
                bool stroke = false;
                string title = "";
                if (id == "media") { iconData = Icons.Music; stroke = false; title = isFa ? "مدیا" : "Media"; }
                else if (id == "audio") { iconData = Icons.Sliders; stroke = true; title = isFa ? "صدا" : "Mixer"; }
                else if (id == "time") { iconData = Icons.Clock; stroke = true; title = isFa ? "زمان" : "Time"; }
                else if (id == "tasks") { iconData = Icons.CheckList; stroke = true; title = isFa ? "کارها" : "Tasks"; }
                else if (id == "tools") { iconData = Icons.Tools; stroke = true; title = isFa ? "ابزارها" : "Tools"; }
                else { iconData = Icons.Activity; stroke = true; title = isFa ? "سیستم" : "System"; }

                StackPanel sp = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(7, 0, 7, 0) };
                System.Windows.Shapes.Path ic = Icons.Make(iconData, 12.5, Theme.TextSecondary, stroke);
                ic.Margin = new Thickness(0, 0, 4, 0);
                TextBlock lbl = new TextBlock { Text = title, FontSize = 11, FontWeight = FontWeights.Medium, Foreground = Theme.TextSecondary, VerticalAlignment = VerticalAlignment.Center };
                sp.Children.Add(ic);
                sp.Children.Add(lbl);

                NotchButton btn = new NotchButton(sp, 0, 28, 9, Brushes.Transparent, Theme.Surface, null);
                btn.Margin = new Thickness(0, 0, 2, 0);
                btn.Tag = new KeyValuePair<System.Windows.Shapes.Path, bool>(ic, stroke);
                string tabId = id;
                btn.Clicked += delegate { SwitchTab(tabId); };

                _tabButtons[id] = btn;
                _tabLabels[id] = lbl;
                _tabsRow.Children.Add(btn);
            }

            if (!foundActive) _activeTabId = firstVisible;
            SwitchTab(_activeTabId);
        }

        private void SwitchTab(string tabId)
        {
            if (!_tabViews.ContainsKey(tabId)) return;
            bool changed = (_activeTabId != tabId);
            _activeTabId = tabId;

            foreach (KeyValuePair<string, FrameworkElement> kv in _tabViews)
            {
                bool active = (kv.Key == tabId);
                kv.Value.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
                if (active && changed && SystemParameters.ClientAreaAnimation)
                {
                    kv.Value.Opacity = 0;
                    kv.Value.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)) {
                        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                    });
                }
            }

            foreach (KeyValuePair<string, NotchButton> kv in _tabButtons)
            {
                bool active = (kv.Key == tabId);
                kv.Value.SetColors(
                    active ? Theme.SurfaceHover : Brushes.Transparent,
                    active ? Theme.SurfaceHover : Theme.Surface,
                    active ? Theme.BorderHairline : null
                );
                _tabLabels[kv.Key].Foreground = active ? Theme.TextPrimary : Theme.TextSecondary;
                _tabLabels[kv.Key].FontWeight = active ? FontWeights.SemiBold : FontWeights.Medium;
                if (kv.Value.Tag is KeyValuePair<System.Windows.Shapes.Path, bool>)
                {
                    KeyValuePair<System.Windows.Shapes.Path, bool> pair = (KeyValuePair<System.Windows.Shapes.Path, bool>)kv.Value.Tag;
                    if (pair.Value) pair.Key.Stroke = active ? Theme.TextPrimary : Theme.TextSecondary;
                    else pair.Key.Fill = active ? Theme.TextPrimary : Theme.TextSecondary;
                }
            }

            if (tabId == "audio" || tabId == "system" || tabId == "media")
            {
                try { _pollWake.Set(); } catch { }
            }
        }

        private void OnStartTaskTimebox(TodoItem item)
        {
            _timeView.StartOrResumeTaskTimebox(item);
            _tasksView.SetActiveTimeboxId(_timeView.ActiveTaskId);
            UpdateCompactPillState();
            if (_timeView.IsRunning && !_settings.HiddenTabs.Contains("time"))
            {
                SwitchTab("time");
            }
        }

        // =====================================================================
        // SMART NOTCH 2.0 NOTIFICATION BRIDGE & SMOOTH VOLUME SCROLL
        // =====================================================================
        private void OnNotificationShown(NotchNotification notif)
        {
            if (_expanded || _fullscreenHidden || _userHidden) return;
            _compactView.ShowNotification(notif);
            _compactView.Visibility = Visibility.Visible;
            AnimateCompactBounds();
        }

        private void OnNotificationCleared()
        {
            _compactView.ClearNotification();
            if (!_expanded)
            {
                if (_settings.Style == "peek" && !_compactView.IsDragHover)
                    _compactView.Visibility = Visibility.Collapsed;
                AnimateCompactBounds();
            }
        }

        private void OnCompactVolumeScrolled(int delta)
        {
            // Prevent accidental Notch expand while scrolling volume over the closed pill!
            if (_hoverExpandTimer != null) _hoverExpandTimer.Stop();
            _suppressHoverUntilUtc = DateTime.UtcNow.AddMilliseconds(950);
            _ignoreVolumePollUntilUtc = DateTime.UtcNow.AddMilliseconds(750);

            int nextVol;
            bool needQueue = false;
            lock (_volScrollLock)
            {
                int currentBase = _pendingVolumeTarget >= 0 ? _pendingVolumeTarget : (_lastMasterVol >= 0 ? _lastMasterVol : 50);
                nextVol = Math.Max(0, Math.Min(100, currentBase + delta));
                _pendingVolumeTarget = nextVol;
                if (!_volumeWriteQueued)
                {
                    _volumeWriteQueued = true;
                    needQueue = true;
                }
            }

            _lastMasterVol = nextVol;
            _lastMasterMuted = false;

            // Update HUD instantaneously with exact 0..100 value & reset timer via MergeKey="volume"
            PostVolumeNotification(nextVol, false);
            _mediaView.UpdateQuickVolume(nextVol, false);

            if (needQueue)
            {
                ThreadPool.QueueUserWorkItem(delegate { FlushPendingVolumeWrites(); });
            }
        }

        private void FlushPendingVolumeWrites()
        {
            while (true)
            {
                int target;
                lock (_volScrollLock)
                {
                    target = _pendingVolumeTarget;
                    _pendingVolumeTarget = -1;
                }
                if (target >= 0)
                {
                    try { _audioSvc.SetMasterVolume(target); }
                    catch (Exception ex) { AppLogger.Error("Audio.ScrollVolume", ex, 15); }
                }
                lock (_volScrollLock)
                {
                    if (_pendingVolumeTarget < 0)
                    {
                        _volumeWriteQueued = false;
                        break;
                    }
                }
            }
        }

        private void PostVolumeNotification(int percent, bool muted)
        {
            bool isFa = _settings.Lang == "fa";
            int v = Math.Max(0, Math.Min(100, percent));
            _notifSvc.Post(new NotchNotification {
                Category = NotificationCategory.Volume,
                Priority = NotificationPriority.High,
                Tone = muted ? NotificationTone.Danger : NotificationTone.Accent,
                MergeKey = "volume",
                IconKey = muted ? Icons.VolumeMuted : Icons.VolumeOn,
                IconStrokeOnly = true,
                ShowProgressBar = true,
                ProgressPercent = muted ? 0 : v,
                ValueText = muted ? (isFa ? "بی‌صدا" : "Muted") : (isFa ? JalaliHelper.ToFaDigits(v.ToString()) + "٪" : v + "%"),
                DurationMs = 1900
            });
        }

        // =====================================================================
        // ANIMATIONS, THEME & SETTINGS APPLICATION
        // =====================================================================
        private void SetExpanded(bool expand)
        {
            if (_expanded == expand) return;
            _expanded = expand;
            if (expand)
            {
                _notifSvc.DismissCurrent();
                _compactView.SetDragHover(false);
                _shell.BorderBrush = Theme.BorderHairline;
            }

            double targetW = expand ? TargetExpandedW() : TargetCompactW();
            double targetH = expand ? TargetExpandedH() : TargetCompactH();
            _shell.CornerRadius = TargetCornerRadius(expand);

            bool animate = SystemParameters.ClientAreaAnimation;

            if (expand)
            {
                _compactView.Visibility = Visibility.Collapsed;
                _expandedView.Visibility = Visibility.Visible;
                if (animate)
                {
                    _expandedView.Opacity = 0;
                    _expandedView.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(170)));
                }
                else
                {
                    _expandedView.Opacity = 1;
                }
                try { _pollWake.Set(); } catch { }
            }
            else
            {
                _expandedView.Visibility = Visibility.Collapsed;
                _compactView.Visibility = (_settings.Style == "peek" && !_compactView.HasActiveHud && !_compactView.IsDragHover)
                    ? Visibility.Collapsed
                    : Visibility.Visible;
            }

            if (animate)
            {
                IEasingFunction ease = expand
                    ? (IEasingFunction)new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.14 }
                    : (IEasingFunction)new CubicEase { EasingMode = EasingMode.EaseOut };

                _shell.BeginAnimation(WidthProperty, new DoubleAnimation(targetW, TimeSpan.FromMilliseconds(250)) { EasingFunction = ease });
                _shell.BeginAnimation(HeightProperty, new DoubleAnimation(targetH, TimeSpan.FromMilliseconds(250)) { EasingFunction = ease });
            }
            else
            {
                _shell.BeginAnimation(WidthProperty, null);
                _shell.BeginAnimation(HeightProperty, null);
                _shell.Width = targetW;
                _shell.Height = targetH;
            }
        }

        private void AnimateCompactBounds()
        {
            if (_expanded) return;
            double w = TargetCompactW();
            double h = TargetCompactH();
            _shell.CornerRadius = TargetCornerRadius(false);
            bool animate = SystemParameters.ClientAreaAnimation;
            if (animate)
            {
                if (Math.Abs(_shell.Width - w) > 1.0)
                    _shell.BeginAnimation(WidthProperty, new DoubleAnimation(w, TimeSpan.FromMilliseconds(210)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
                if (Math.Abs(_shell.Height - h) > 1.0)
                    _shell.BeginAnimation(HeightProperty, new DoubleAnimation(h, TimeSpan.FromMilliseconds(210)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            }
            else
            {
                _shell.BeginAnimation(WidthProperty, null);
                _shell.BeginAnimation(HeightProperty, null);
                _shell.Width = w;
                _shell.Height = h;
            }
        }

        private void ApplyShellSizeImmediate()
        {
            bool isPill = _settings.Style == "pill";
            _shell.Margin = new Thickness(0, isPill ? 3 : 0, 0, 0);
            _shell.BorderThickness = isPill ? new Thickness(1) : new Thickness(1, 0, 1, 1);
            double w = _expanded ? TargetExpandedW() : TargetCompactW();
            double h = _expanded ? TargetExpandedH() : TargetCompactH();
            _shell.BeginAnimation(WidthProperty, null);
            _shell.BeginAnimation(HeightProperty, null);
            _shell.Width = w;
            _shell.Height = h;
            _shell.CornerRadius = TargetCornerRadius(_expanded);
            if (!_expanded)
            {
                _compactView.Visibility = (_settings.Style == "peek" && !_compactView.HasActiveHud && !_compactView.IsDragHover)
                    ? Visibility.Collapsed
                    : Visibility.Visible;
            }
        }

        private void UpdatePinVisual()
        {
            System.Windows.Shapes.Path ic = _pinBtn.Child as System.Windows.Shapes.Path;
            if (ic != null)
            {
                ic.Stroke = _settings.Pinned ? Theme.AccentBrush : Theme.TextSecondary;
                ic.Fill = _settings.Pinned ? Theme.AccentBrush : Brushes.Transparent;
            }
            _pinBtn.SetColors(Theme.Surface, Theme.SurfaceHover, _settings.Pinned ? Theme.AccentBrush : null);
        }

        private void OnThemeChanged()
        {
            _shell.Background = Theme.ShellBg;
            _shell.BorderBrush = _compactView.IsDragHover ? Theme.AccentBrush : Theme.BorderHairline;
            _bottomLaser.Background = Theme.LaserEdgeBrush;
            _topBarBorder.BorderBrush = Theme.BorderHairline;
            _inlineToast.Foreground = Theme.SuccessText;
            _collapseBtn.SetColors(Theme.Surface, Theme.SurfaceHover, null);
            Border dash = _collapseBtn.Child as Border;
            if (dash != null) dash.Background = Theme.TextSecondary;

            _compactView.ApplyTheme();
            _mediaView.ApplyTheme();
            _audioView.ApplyTheme();
            _timeView.ApplyTheme();
            _tasksView.ApplyTheme();
            _toolsView.ApplyTheme();
            _systemView.ApplyTheme();

            UpdatePinVisual();
            RebuildTabNavigation();
            UpdateTrayIcon();
        }

        private void ApplyAllSettings()
        {
            bool isFa = _settings.Lang == "fa";
            _expandedView.FlowDirection = isFa ? System.Windows.FlowDirection.RightToLeft : System.Windows.FlowDirection.LeftToRight;

            _compactView.SetLanguage(isFa);
            _mediaView.SetLanguage(isFa);
            _audioView.SetLanguage(isFa);
            _timeView.SetLanguage(isFa);
            _tasksView.SetLanguage(isFa);
            _toolsView.SetLanguage(isFa);
            _systemView.SetLanguage(isFa);

            _spectrumSvc.SetPaused(_settings.VisualizerPaused);
            RebuildTabNavigation();
            UpdatePinVisual();
            PositionOnTargetScreen();
            ApplyShellSizeImmediate();
            UpdateCompactPillState();
            RebuildTrayMenu();
        }

        // =====================================================================
        // DEMAND-DRIVEN BACKGROUND POLLING & EVENT HANDLING
        // =====================================================================
        private void BackgroundPollLoop()
        {
            int tick = 0;
            while (_running)
            {
                try
                {
                    bool expanded = _expanded;
                    string tab = _activeTabId;
                    bool checkFullscreen = _settings.HideInFullscreen && !_userHidden;
                    bool isFs = checkFullscreen && _fullscreenSvc.IsFullscreenActiveOnScreen(_currentScreen);

                    MediaSnapshot ms = _mediaSvc.GetSnapshot();
                    bool needAppMixer = expanded && tab == "audio";
                    AudioSnapshot aus = _audioSvc.GetSnapshot(needAppMixer);

                    bool needFullSystem = (tick == 0) || (expanded && tab == "system") || (tick % 4 == 0);
                    SystemSnapshot sys = needFullSystem ? _systemSvc.GetSnapshot(expanded && tab == "system") : null;
                    PowerSnapshot pwr = sys != null
                        ? new PowerSnapshot { HasBattery = sys.HasBattery, BatteryPercent = sys.BatteryPercent, IsCharging = sys.IsCharging, AcOnline = sys.AcOnline }
                        : _systemSvc.GetPowerStatusOnly();

                    Dispatcher.BeginInvoke(new Action(delegate {
                        if (!_running) return;
                        HandleFullscreenState(isFs);
                        if (ms != null) HandleMediaUpdate(ms);
                        if (aus != null) HandleAudioUpdate(aus);
                        if (sys != null) HandleSystemUpdate(sys);
                        HandlePowerEvents(pwr);
                    }), DispatcherPriority.Background);
                }
                catch (Exception ex)
                {
                    AppLogger.Error("BackgroundPoll", ex, 60);
                }
                tick++;

                int waitMs = (_expanded && (_activeTabId == "media" || _activeTabId == "audio")) ? 450 : 1000;
                try { _pollWake.WaitOne(waitMs); }
                catch { break; }
            }
        }

        private void HandleFullscreenState(bool isFullscreen)
        {
            if (_userHidden) return;
            if (isFullscreen && !_fullscreenHidden)
            {
                _fullscreenHidden = true;
                _notifSvc.DismissCurrent();
                if (_expanded && !_settings.Pinned) SetExpanded(false);
                Hide();
            }
            else if (!isFullscreen && _fullscreenHidden)
            {
                _fullscreenHidden = false;
                PositionOnTargetScreen();
                Show();
            }
        }

        private void HandleMediaUpdate(MediaSnapshot snap)
        {
            _mediaSnap = snap;
            MediaSessionInfo active = snap.Active;
            if (active == null)
            {
                if (_lastTrackKey != null)
                {
                    _lastTrackKey = null;
                    _currentArt = null;
                    _compactView.SetArtwork(null);
                }
            }
            else if (active.TrackKey != _lastTrackKey)
            {
                _lastTrackKey = active.TrackKey;
                _currentArt = JalaliHelper.BytesToBitmapImage(active.ThumbnailBytes);
                _compactView.SetArtwork(_currentArt);
            }

            _mediaView.UpdateMedia(snap, _currentArt);
            UpdateCompactPillState();
            UpdateVisualizerTimerCadence();
        }

        private void HandleAudioUpdate(AudioSnapshot snap)
        {
            bool isFa = _settings.Lang == "fa";
            if (!_audioInitialized)
            {
                _audioInitialized = true;
                _lastMasterVol = snap.MasterVolume;
                _lastMasterMuted = snap.MasterMuted;
                _lastAudioDeviceId = snap.DeviceId ?? "";
            }
            else
            {
                if (!string.IsNullOrEmpty(snap.DeviceId) && snap.DeviceId != _lastAudioDeviceId)
                {
                    _lastAudioDeviceId = snap.DeviceId;
                    string devName = string.IsNullOrWhiteSpace(snap.DeviceName) ? (isFa ? "خروجی صدا" : "Audio Output") : snap.DeviceName;
                    _notifSvc.Post(new NotchNotification {
                        Category = NotificationCategory.AudioDevice,
                        Priority = NotificationPriority.High,
                        Tone = NotificationTone.Accent,
                        MergeKey = "audiodev",
                        IconKey = Icons.Headphones,
                        IconStrokeOnly = true,
                        Title = devName,
                        ValueText = isFa ? "متصل" : "Connected",
                        DurationMs = Math.Max(_settings.NotificationDurationMs, 2600)
                    });
                }
                else if (DateTime.UtcNow >= _ignoreVolumePollUntilUtc &&
                         (snap.MasterVolume != _lastMasterVol || snap.MasterMuted != _lastMasterMuted))
                {
                    PostVolumeNotification(snap.MasterVolume, snap.MasterMuted);
                }

                if (DateTime.UtcNow >= _ignoreVolumePollUntilUtc)
                {
                    _lastMasterVol = snap.MasterVolume;
                    _lastMasterMuted = snap.MasterMuted;
                }
            }

            if (DateTime.UtcNow >= _ignoreVolumePollUntilUtc)
            {
                _mediaView.UpdateQuickVolume(snap.MasterVolume, snap.MasterMuted);
            }
            _audioView.UpdateAudio(snap);
        }

        private void HandleSystemUpdate(SystemSnapshot snap)
        {
            _sysSnap = snap;
            _systemView.UpdateSystem(snap);
            UpdateCompactPillState();
        }

        private void HandlePowerEvents(PowerSnapshot pwr)
        {
            if (!pwr.HasBattery) return;
            if (!_powerInitialized)
            {
                _powerInitialized = true;
                _lastCharging = pwr.IsCharging;
                _lastAcOnline = pwr.AcOnline;
                return;
            }

            bool isFa = _settings.Lang == "fa";
            if (pwr.AcOnline != _lastAcOnline || pwr.IsCharging != _lastCharging)
            {
                _lastAcOnline = pwr.AcOnline;
                _lastCharging = pwr.IsCharging;
                if (pwr.AcOnline) _lowBatteryNotified = false;
                bool chg = pwr.IsCharging || pwr.AcOnline;
                string pctTxt = isFa ? JalaliHelper.ToFaDigits(pwr.BatteryPercent.ToString()) + "٪" : pwr.BatteryPercent + "%";
                _notifSvc.Post(new NotchNotification {
                    Category = NotificationCategory.Power,
                    Priority = NotificationPriority.High,
                    Tone = chg ? NotificationTone.Success : NotificationTone.Neutral,
                    MergeKey = "power",
                    IconKey = Icons.Battery,
                    IconStrokeOnly = true,
                    Title = chg ? (isFa ? "در حال شارژ" : "Charging") : (isFa ? "روی باتری" : "On Battery"),
                    ValueText = pctTxt,
                    DurationMs = Math.Max(_settings.NotificationDurationMs, 2600)
                });
            }
            else if (!pwr.AcOnline && pwr.BatteryPercent <= 20 && !_lowBatteryNotified)
            {
                _lowBatteryNotified = true;
                string pctTxt = isFa ? JalaliHelper.ToFaDigits(pwr.BatteryPercent.ToString()) + "٪" : pwr.BatteryPercent + "%";
                _notifSvc.Post(new NotchNotification {
                    Category = NotificationCategory.Power,
                    Priority = NotificationPriority.Urgent,
                    Tone = NotificationTone.Danger,
                    MergeKey = "power",
                    IconKey = Icons.Battery,
                    IconStrokeOnly = true,
                    Title = isFa ? "هشدار باتری ضعیف" : "Low Battery",
                    ValueText = pctTxt,
                    DurationMs = 3400
                });
            }
        }

        private void UpdateCompactPillState()
        {
            MediaSessionInfo active = _mediaSnap != null ? _mediaSnap.Active : null;
            _compactView.UpdateState(active, _timeView.IsRunning, _timeView.RemainingSec, _timeView.ActiveTaskTitle, _sysSnap);
            if (!_expanded) AnimateCompactBounds();
        }

        // =====================================================================
        // UI TICKS, IDLE-OPTIMIZED VISUALIZER & ADAPTIVE CURSOR WATCH
        // =====================================================================
        private int _lastSecond = -1;
        private void OnUiTick(object sender, EventArgs e)
        {
            if (_expanded && _activeTabId == "media")
            {
                _mediaView.UpdateTimeline();
            }

            // Optional Caps Lock / Num Lock HUD (zero hook overhead, only when user enables it)
            if (_settings.NotifLockKeys && _lockKeysInitialized)
            {
                bool caps = (GetKeyState(VK_CAPITAL) & 1) != 0;
                bool num = (GetKeyState(VK_NUMLOCK) & 1) != 0;
                bool isFa = _settings.Lang == "fa";
                if (caps != _capsLockOn)
                {
                    _capsLockOn = caps;
                    _notifSvc.Post(new NotchNotification {
                        Category = NotificationCategory.LockKey,
                        Priority = NotificationPriority.Low,
                        Tone = caps ? NotificationTone.Accent : NotificationTone.Neutral,
                        MergeKey = "lockkey",
                        IconKey = Icons.KeyCap,
                        IconStrokeOnly = true,
                        Title = "Caps Lock",
                        ValueText = caps ? (isFa ? "روشن" : "ON") : (isFa ? "خاموش" : "OFF"),
                        DurationMs = 1500
                    });
                }
                else if (num != _numLockOn)
                {
                    _numLockOn = num;
                    _notifSvc.Post(new NotchNotification {
                        Category = NotificationCategory.LockKey,
                        Priority = NotificationPriority.Low,
                        Tone = num ? NotificationTone.Accent : NotificationTone.Neutral,
                        MergeKey = "lockkey",
                        IconKey = Icons.KeyCap,
                        IconStrokeOnly = true,
                        Title = "Num Lock",
                        ValueText = num ? (isFa ? "روشن" : "ON") : (isFa ? "خاموش" : "OFF"),
                        DurationMs = 1500
                    });
                }
            }

            DateTime now = DateTime.Now;
            if (now.Second != _lastSecond)
            {
                _lastSecond = now.Second;
                _timeView.Tick();
                UpdateCompactPillState();
            }
        }

        private void UpdateVisualizerTimerCadence()
        {
            if (_vizTimer == null) return;
            bool activePlay = !_settings.VisualizerPaused && !_fullscreenHidden && !_userHidden &&
                              _mediaSnap != null && _mediaSnap.Active != null && _mediaSnap.Active.Status == "Playing" &&
                              (!_expanded || _activeTabId == "media");
            int desiredMs = activePlay ? 42 : 350;
            if ((int)_vizTimer.Interval.TotalMilliseconds != desiredMs)
            {
                _vizTimer.Interval = TimeSpan.FromMilliseconds(desiredMs);
            }
        }

        private void OnVizTick(object sender, EventArgs e)
        {
            if (_settings.VisualizerPaused || _fullscreenHidden || _userHidden)
            {
                if (_vizSettledSilent) return;
                _vizSettledSilent = true;
                _compactView.UpdateVisualizerBars(_specBuf, CompactBarIdx, false, true);
                _mediaView.UpdateVisualizerBars(_specBuf, false, true);
                UpdateVisualizerTimerCadence();
                return;
            }

            double peak;
            _spectrumSvc.CopyBars(_specBuf, out peak);
            bool playing = (_mediaSnap != null && _mediaSnap.Active != null && _mediaSnap.Active.Status == "Playing") || peak > 0.012;

            if (!playing)
            {
                if (_vizSettledSilent)
                {
                    UpdateVisualizerTimerCadence();
                    return;
                }
                _vizSettledSilent = true;
            }
            else
            {
                _vizSettledSilent = false;
                if ((int)_vizTimer.Interval.TotalMilliseconds != 42 && (!_expanded || _activeTabId == "media"))
                    _vizTimer.Interval = TimeSpan.FromMilliseconds(42);
            }

            if (!_expanded)
                _compactView.UpdateVisualizerBars(_specBuf, CompactBarIdx, playing, false);
            else if (_activeTabId == "media")
                _mediaView.UpdateVisualizerBars(_specBuf, playing, false);
        }

        private bool _wasInside = false;
        private int _topmostTicks = 0;

        private bool IsCursorOverShell()
        {
            if (!IsVisible || _shell == null) return false;
            WIN_POINT pt;
            if (!GetCursorPos(out pt)) return false;
            double dipX = pt.X / (_dpiX > 0 ? _dpiX : 1.0);
            double dipY = pt.Y / (_dpiY > 0 ? _dpiY : 1.0);

            double shellW = _shell.ActualWidth > 0 ? _shell.ActualWidth : _shell.Width;
            double shellH = _shell.ActualHeight > 0 ? _shell.ActualHeight : _shell.Height;
            double topMargin = (_settings.Style == "pill") ? 3 : 0;
            double xPad = _expanded ? 10 : 12;
            double yPad = (!_expanded && _settings.Style == "peek") ? 12 : 8;

            double x1 = Left + (WINDOW_W - shellW) / 2.0 - xPad;
            double y1 = Top + topMargin - 4;
            double x2 = x1 + shellW + xPad * 2;
            double y2 = Top + topMargin + shellH + yPad;
            return dipX >= x1 && dipX <= x2 && dipY >= y1 && dipY <= y2;
        }

        private void OnCursorWatchTick(object sender, EventArgs e)
        {
            if (_userHidden || _fullscreenHidden) return;

            WIN_POINT pt;
            bool gotPt = GetCursorPos(out pt);

            if (gotPt && !_expanded && _settings.MonitorMode == "active")
            {
                Screen curScr = Screen.FromPoint(new System.Drawing.Point(pt.X, pt.Y));
                if (curScr != null && (_currentScreen == null || curScr.DeviceName != _currentScreen.DeviceName))
                {
                    PositionOnTargetScreen();
                }
            }

            bool nearTop = false;
            if (gotPt)
            {
                double dipY = pt.Y / (_dpiY > 0 ? _dpiY : 1.0);
                nearTop = (dipY - Top) <= 72;
            }
            int desiredMs = (_expanded || nearTop) ? 50 : 180;
            if ((int)_cursorWatchTimer.Interval.TotalMilliseconds != desiredMs)
            {
                _cursorWatchTimer.Interval = TimeSpan.FromMilliseconds(desiredMs);
            }

            _topmostTicks++;
            if (_topmostTicks >= 45 && IsVisible)
            {
                _topmostTicks = 0;
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, 0x0013);
            }

            bool inside = IsCursorOverShell();
            if (inside && !_wasInside)
            {
                _hoverCollapseTimer.Stop();
                if (_settings.HoverExpand && !_expanded && DateTime.UtcNow >= _suppressHoverUntilUtc)
                    _hoverExpandTimer.Start();
            }
            else if (!inside && _wasInside)
            {
                _hoverExpandTimer.Stop();
                if (!_settings.Pinned && _expanded && !(Keyboard.FocusedElement is TextBox))
                    _hoverCollapseTimer.Start();
            }
            _wasInside = inside;
        }

        // =====================================================================
        // SYSTEM TRAY
        // =====================================================================
        private System.Drawing.Icon CreateTrayIcon()
        {
            using (Bitmap bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(System.Drawing.Color.Transparent);
                using (GraphicsPath path = new GraphicsPath())
                {
                    int x = 2, y = 8, w = 28, r = 16;
                    path.AddArc(x, y, r, r, 90, 180);
                    path.AddArc(x + w - r, y, r, r, 270, 180);
                    path.CloseFigure();
                    using (SolidBrush bg = new SolidBrush(System.Drawing.Color.FromArgb(255, 22, 31, 32)))
                        g.FillPath(bg, path);
                    using (System.Drawing.Pen pen = new System.Drawing.Pen(System.Drawing.Color.FromArgb(220, Theme.AccentColor.R, Theme.AccentColor.G, Theme.AccentColor.B), 1.5f))
                        g.DrawPath(pen, path);
                }
                using (SolidBrush dot = new SolidBrush(System.Drawing.Color.FromArgb(255, Theme.AccentColor.R, Theme.AccentColor.G, Theme.AccentColor.B)))
                    g.FillEllipse(dot, 20, 13, 6, 6);

                IntPtr hIcon = bmp.GetHicon();
                System.Drawing.Icon clone = (System.Drawing.Icon)System.Drawing.Icon.FromHandle(hIcon).Clone();
                DestroyIcon(hIcon);
                return clone;
            }
        }

        private void UpdateTrayIcon()
        {
            if (_tray == null) return;
            try
            {
                System.Drawing.Icon old = _tray.Icon;
                _tray.Icon = CreateTrayIcon();
                if (old != null) old.Dispose();
            }
            catch { }
        }

        private void SetupTray()
        {
            _tray = new NotifyIcon();
            _tray.Icon = CreateTrayIcon();
            _tray.Text = "Notch v" + AppVersion.Current + ": Windows Dynamic Island";
            _tray.Visible = true;
            _tray.MouseClick += delegate(object s, System.Windows.Forms.MouseEventArgs ev) {
                if (ev.Button == MouseButtons.Left)
                {
                    Dispatcher.BeginInvoke(new Action(delegate {
                        _userHidden = false;
                        _fullscreenHidden = false;
                        PositionOnTargetScreen();
                        if (!IsVisible) Show();
                        SetExpanded(!_expanded);
                    }));
                }
            };
            RebuildTrayMenu();
        }

        private void RebuildTrayMenu()
        {
            if (_tray == null) return;
            bool isFa = _settings.Lang == "fa";
            ContextMenuStrip menu = new ContextMenuStrip();

            menu.Items.Add(isFa ? "باز / بسته کردن ناتچ (Alt+Space)" : "Toggle Notch (Alt+Space)", null, delegate {
                Dispatcher.BeginInvoke(new Action(delegate {
                    _userHidden = false;
                    _fullscreenHidden = false;
                    PositionOnTargetScreen();
                    if (!IsVisible) Show();
                    SetExpanded(!_expanded);
                }));
            });

            menu.Items.Add(isFa ? "کلیپ‌بورد سریع (" + _settings.HotkeyClipboard + ")" : "Quick Clipboard (" + _settings.HotkeyClipboard + ")", null, delegate {
                Dispatcher.BeginInvoke(new Action(delegate { OpenDirectToTool(1); }));
            });

            menu.Items.Add(isFa ? "لانچر سریع (" + _settings.HotkeyLauncher + ")" : "Quick Launcher (" + _settings.HotkeyLauncher + ")", null, delegate {
                Dispatcher.BeginInvoke(new Action(delegate { OpenDirectToTool(2); }));
            });

            menu.Items.Add(isFa ? "نمایش / مخفی کردن" : "Show / Hide", null, delegate {
                Dispatcher.BeginInvoke(new Action(delegate {
                    if (IsVisible) { _userHidden = true; Hide(); }
                    else { _userHidden = false; _fullscreenHidden = false; PositionOnTargetScreen(); Show(); }
                }));
            });

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem pinItem = new ToolStripMenuItem(isFa ? "پین در حالت باز" : "Pin Expanded");
            pinItem.Checked = _settings.Pinned;
            pinItem.Click += delegate {
                Dispatcher.BeginInvoke(new Action(delegate {
                    _settings.Pinned = !_settings.Pinned; _settings.Save();
                    if (_settings.Pinned) SetExpanded(true);
                    UpdatePinVisual(); RebuildTrayMenu();
                }));
            };
            menu.Items.Add(pinItem);

            ToolStripMenuItem dndItem = new ToolStripMenuItem(isFa ? "حالت مزاحم نشوید (DND)" : "Do Not Disturb (DND)");
            dndItem.Checked = _settings.DoNotDisturb;
            dndItem.Click += delegate {
                Dispatcher.BeginInvoke(new Action(delegate {
                    _settings.DoNotDisturb = !_settings.DoNotDisturb; _settings.Save();
                    _systemView.RefreshSettingsLabels(); RebuildTrayMenu();
                }));
            };
            menu.Items.Add(dndItem);

            ToolStripMenuItem fsItem = new ToolStripMenuItem(isFa ? "مخفی‌شدن خودکار در تمام‌صفحه" : "Auto-Hide in Fullscreen");
            fsItem.Checked = _settings.HideInFullscreen;
            fsItem.Click += delegate {
                Dispatcher.BeginInvoke(new Action(delegate {
                    _settings.HideInFullscreen = !_settings.HideInFullscreen; _settings.Save();
                    if (!_settings.HideInFullscreen && _fullscreenHidden) { _fullscreenHidden = false; Show(); }
                    _systemView.RefreshSettingsLabels(); RebuildTrayMenu();
                }));
            };
            menu.Items.Add(fsItem);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem edgeItem = new ToolStripMenuItem(isFa ? "حالت ناتچ باریک بالا" : "Slim Top Notch");
            edgeItem.Checked = _settings.Style == "edge";
            edgeItem.Click += delegate { Dispatcher.BeginInvoke(new Action(delegate { _settings.Style = "edge"; _settings.Save(); ApplyAllSettings(); })); };
            menu.Items.Add(edgeItem);

            ToolStripMenuItem peekItem = new ToolStripMenuItem(isFa ? "حالت مخفی هوشمند (۶ پیکسل)" : "Auto-Hide Peek Lip (6px)");
            peekItem.Checked = _settings.Style == "peek";
            peekItem.Click += delegate { Dispatcher.BeginInvoke(new Action(delegate { _settings.Style = "peek"; _settings.Save(); ApplyAllSettings(); })); };
            menu.Items.Add(peekItem);

            ToolStripMenuItem pillItem = new ToolStripMenuItem(isFa ? "حالت قرص شناور کوچک" : "Slim Floating Pill");
            pillItem.Checked = _settings.Style == "pill";
            pillItem.Click += delegate { Dispatcher.BeginInvoke(new Action(delegate { _settings.Style = "pill"; _settings.Save(); ApplyAllSettings(); })); };
            menu.Items.Add(pillItem);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem autoItem = new ToolStripMenuItem(isFa ? "اجرای خودکار با ویندوز" : "Launch on Windows Startup");
            autoItem.Checked = _settings.AutoLaunch;
            autoItem.Click += delegate {
                Dispatcher.BeginInvoke(new Action(delegate {
                    _settings.AutoLaunch = !_settings.AutoLaunch; _settings.Save();
                    _systemView.RefreshSettingsLabels(); RebuildTrayMenu();
                }));
            };
            menu.Items.Add(autoItem);

            menu.Items.Add(isFa ? "زبان: فارسی / English" : "Language: فارسی / English", null, delegate {
                Dispatcher.BeginInvoke(new Action(delegate {
                    _settings.Lang = (_settings.Lang == "fa") ? "en" : "fa"; _settings.Save(); ApplyAllSettings();
                }));
            });

            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(isFa ? "خروج از ناتچ" : "Quit Notch", null, delegate {
                Dispatcher.BeginInvoke(new Action(delegate { Close(); Application.Current.Shutdown(); }));
            });

            _tray.ContextMenuStrip = menu;
        }
    }
}
