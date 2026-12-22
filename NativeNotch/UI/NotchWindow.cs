using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using NativeNotch.Services;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;
using Rectangle = System.Windows.Shapes.Rectangle;

namespace NativeNotch.UI
{
    public class NotchWindow : Window
    {
        private const double WINDOW_W = 640;
        private const double WINDOW_H = 400;
        private const double COMPACT_W = 136;
        private const double COMPACT_WIDE_W = 198;
        private const double COMPACT_H = 24;
        private const double COMPACT_WIDE_H = 26;
        private const double PEEK_W = 92;
        private const double PEEK_H = 6;
        private const double EXPANDED_W = 600;
        private const double EXPANDED_H = 338;

        private const int WM_HOTKEY = 0x0312;
        private const int HOTKEY_ID = 0x4E54;
        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_SHIFT = 0x0004;
        private const uint VK_SPACE = 0x20;
        private const uint VK_N = 0x4E;
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;

        [StructLayout(LayoutKind.Sequential)]
        struct WIN_POINT { public int X; public int Y; }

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

        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

        // Services
        private readonly AppSettings _settings;
        private readonly MediaService _mediaSvc = new MediaService();
        private readonly AudioService _audioSvc = new AudioService();
        private readonly SpectrumService _spectrumSvc = new SpectrumService();
        private readonly SystemService _systemSvc = new SystemService();
        private readonly ProductivityService _prodSvc = new ProductivityService();

        // State
        private volatile bool _running = true;
        private readonly AutoResetEvent _pollWake = new AutoResetEvent(false);
        private double _dpiX = 1.0;
        private double _dpiY = 1.0;
        private bool _vizSettledSilent = false;
        private bool _expanded = false;
        private int _activeTab = 0; // 0=Media, 1=Audio, 2=Time, 3=System
        private Color _accentColor = Theme.DefaultAccentColor;
        private SolidColorBrush _accentBrush = Theme.Freeze(Theme.DefaultAccentColor);

        private MediaSnapshot _mediaSnap = null;
        private AudioSnapshot _audioSnap = null;
        private SystemSnapshot _sysSnap = null;
        private string _lastTrackKey = null;
        private bool? _lastIsPlaying = null;
        private bool? _lastMasterMuted = null;
        private BitmapImage _currentArt = null;

        private readonly List<double> _cpuHistory = new List<double>();
        private readonly List<double> _ramHistory = new List<double>();
        private readonly List<double> _netHistory = new List<double>();
        private const int MAX_HIST = 42;

        // Pomodoro & Timebox state
        private int _pomoMode = 0; // 0=focus, 1=short, 2=long, 3=custom
        private int _customMins = 10;
        private int _pomoTotalSec = 25 * 60;
        private int _pomoRemainSec = 25 * 60;
        private bool _pomoRunning = false;
        private int _pomoDoneCount = 0;
        private string _activeTimeboxId = null;
        private string _activeTimeboxTitle = null;

        // Calendar view month
        private int _calYear;
        private int _calMonth;

        // Timers & Tray
        private DispatcherTimer _uiTickTimer;
        private DispatcherTimer _vizTimer;
        private DispatcherTimer _hoverExpandTimer;
        private DispatcherTimer _hoverCollapseTimer;
        private DispatcherTimer _cursorWatchTimer;
        private System.Windows.Forms.NotifyIcon _tray;

        // Root visual shell
        private Border _shell;
        private Grid _shellInner;
        private Grid _compactView;
        private Grid _expandedView;

        // Compact Pill elements
        private Border _compactArtBox;
        private TextBlock _compactClockLeft;
        private TextBlock _compactTitleText;
        private Border _compactIdleDash;
        private StackPanel _compactTimerChip;
        private Ellipse _compactTimerDot;
        private TextBlock _compactTimerText;
        private StackPanel _compactVizPanel;
        private readonly Border[] _compactVizBars = new Border[5];
        private TextBlock _compactRightStat;

        // Expanded Topbar
        private readonly NotchButton[] _tabButtons = new NotchButton[5];
        private readonly TextBlock[] _tabLabels = new TextBlock[5];
        private NotchButton _pinBtn;
        private readonly Grid[] _tabPanels = new Grid[5];
        private TasksTabView _tasksTabView;

        // Media Tab elements
        private StackPanel _mediaEmptyBox;
        private TextBlock _mediaEmptyTitle;
        private TextBlock _mediaEmptyDesc;
        private Grid _mediaActiveGrid;
        private StackPanel _sessionChipsPanel;
        private Border _artFrame;
        private TextBlock _mediaAppLabel;
        private TextBlock _mediaTitleText;
        private TextBlock _mediaArtistText;
        private StackPanel _fullVizPanel;
        private readonly Border[] _fullVizBars = new Border[24];
        private TextBlock _seekPosText;
        private TextBlock _seekDurText;
        private NotchSlider _seekSlider;
        private NotchButton _prevBtn;
        private NotchButton _playPauseBtn;
        private NotchButton _nextBtn;
        private NotchButton _quickMuteBtn;
        private NotchSlider _quickVolSlider;
        private TextBlock _quickVolPct;
        private string _lastSessionIdsKey = "";

        // Audio Tab elements
        private TextBlock _audioDeviceLabel;
        private TextBlock _audioMasterPct;
        private NotchButton _audioMasterMuteBtn;
        private NotchSlider _audioMasterSlider;
        private TextBlock _audioAppsHeaderLabel;
        private TextBlock _audioAppsCountLabel;
        private StackPanel _audioAppsPanel;
        private TextBlock _audioEmptyText;
        private readonly Dictionary<int, AppMixerRow> _appRows = new Dictionary<int, AppMixerRow>();
        private string _lastAudioPidsKey = "";

        // Time Tab elements
        private TextBlock _clockBigText;
        private TextBlock _jalaliFullText;
        private TextBlock _gregFullText;
        private TextBlock _calMonthTitle;
        private NotchButton _calTodayBtn;
        private Grid _calDaysGrid;
        private readonly NotchButton[] _pomoModeBtns = new NotchButton[4];
        private readonly TextBlock[] _pomoModeLabels = new TextBlock[4];
        private System.Windows.Shapes.Path _pomoArcPath;
        private TextBlock _pomoCountdownText;
        private TextBlock _pomoSubText;
        private StackPanel _pomoCustomRow;
        private TextBlock _pomoCustomValText;
        private NotchButton _pomoStartBtn;
        private TextBlock _pomoStartLabel;
        private System.Windows.Shapes.Path _pomoStartIcon;

        // System Tab elements
        private TextBlock _sysCpuVal;
        private TextBlock _sysRamVal;
        private TextBlock _sysRamSub;
        private Polyline _cpuPoly;
        private Polyline _ramPoly;
        private TextBlock _sysNetDown;
        private TextBlock _sysNetUp;
        private Polyline _netPoly;
        private TextBlock _sysPowerTitle;
        private TextBlock _sysPowerSub;
        private NotchButton _prefStyleBtn;
        private TextBlock _prefStyleLbl;
        private NotchButton _prefHoverBtn;
        private TextBlock _prefHoverLbl;
        private NotchButton _prefAutoBtn;
        private TextBlock _prefAutoLbl;
        private NotchButton _prefLangBtn;
        private TextBlock _prefLangLbl;
        private NotchButton _prefQuitBtn;
        private TextBlock _prefQuitLbl;

        private readonly double[] _specBuf = new double[SpectrumService.NUM_BARS];
        private static readonly int[] CompactBarIdx = new int[] { 1, 5, 10, 15, 20 };

        private class AppMixerRow
        {
            public Border Root;
            public Ellipse Dot;
            public TextBlock NameText;
            public NotchButton MuteBtn;
            public NotchSlider Slider;
            public TextBlock PctText;
            public bool LastMuted;
        }

        public NotchWindow(AppSettings settings)
        {
            _settings = settings;
            int jd;
            JalaliHelper.GetJalali(DateTime.Now, out _calYear, out _calMonth, out jd);

            Title = "Notch";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            Width = WINDOW_W;
            Height = WINDOW_H;
            FontFamily = Theme.UiFont;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);

            PositionTopCenter();
            BuildVisualTree();
            ApplyStyleAndDirection();
            SetupTray();

            if (_settings.Pinned)
            {
                _expanded = true;
                ApplyShellSizeImmediate();
                _compactView.Visibility = Visibility.Collapsed;
                _expandedView.Visibility = Visibility.Visible;
            }

            KeyDown += delegate(object s, KeyEventArgs e) {
                if (e.Key == Key.Escape && _expanded)
                {
                    Keyboard.ClearFocus();
                    if (_settings.Pinned) { _settings.Pinned = false; _settings.Save(); UpdatePinVisual(); RebuildTrayMenu(); }
                    SetExpanded(false);
                }
            };

            SystemEvents.DisplaySettingsChanged += delegate {
                Dispatcher.BeginInvoke(new Action(PositionTopCenter));
            };

            SourceInitialized += OnSourceInitialized;
            Loaded += OnLoaded;
            Closing += OnClosing;
        }

        private void PositionTopCenter()
        {
            UpdateCachedDpi();
            Left = Math.Round((SystemParameters.PrimaryScreenWidth - WINDOW_W) / 2.0);
            Top = 0;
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
            catch { }
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
            SetWindowLong(hwnd, GWL_EXSTYLE, ex | WS_EX_TOOLWINDOW);

            HwndSource src = HwndSource.FromHwnd(hwnd);
            if (src != null) src.AddHook(WndProc);

            if (!RegisterHotKey(hwnd, HOTKEY_ID, MOD_ALT, VK_SPACE))
            {
                RegisterHotKey(hwnd, HOTKEY_ID, MOD_CONTROL | MOD_SHIFT, VK_N);
            }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY && wParam.ToInt32() == HOTKEY_ID)
            {
                if (!IsVisible) { PositionTopCenter(); Show(); }
                SetExpanded(!_expanded);
                handled = true;
            }
            else if (Program.WM_NOTCH_ACTIVATE != 0 && (uint)msg == Program.WM_NOTCH_ACTIVATE)
            {
                PositionTopCenter();
                if (!IsVisible) Show();
                Activate();
                SetExpanded(true);
                handled = true;
            }
            return IntPtr.Zero;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            UpdateCachedDpi();
            _spectrumSvc.Start();

            // Background polling thread for SMTC, Core Audio, and System stats
            Thread pollThread = new Thread(BackgroundPollLoop);
            pollThread.IsBackground = true;
            pollThread.Start();

            _hoverExpandTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
            _hoverExpandTimer.Tick += delegate {
                _hoverExpandTimer.Stop();
                if (_settings.HoverExpand && !_expanded && IsCursorOverShell())
                    SetExpanded(true);
            };

            _hoverCollapseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(260) };
            _hoverCollapseTimer.Tick += delegate {
                _hoverCollapseTimer.Stop();
                if (!_settings.Pinned && _expanded && !IsCursorOverShell() && !(Keyboard.FocusedElement is TextBox))
                    SetExpanded(false);
            };

            _cursorWatchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(55) };
            _cursorWatchTimer.Tick += OnCursorWatchTick;
            _cursorWatchTimer.Start();

            _uiTickTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            _uiTickTimer.Tick += OnUiTick;
            _uiTickTimer.Start();

            _vizTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(42) };
            _vizTimer.Tick += OnVizTick;
            _vizTimer.Start();

            UpdateClockAndCalendar();
            UpdatePomodoroVisual();

            // Brief welcome expansion on startup so user immediately sees Notch at top-center
            if (!_settings.Pinned)
            {
                SetExpanded(true);
                DispatcherTimer introCollapse = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2400) };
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
            _pollWake.Set();
            _spectrumSvc.Stop();
            if (_uiTickTimer != null) _uiTickTimer.Stop();
            if (_vizTimer != null) _vizTimer.Stop();
            if (_cursorWatchTimer != null) _cursorWatchTimer.Stop();
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                UnregisterHotKey(hwnd, HOTKEY_ID);
            }
            catch { }
            if (_tray != null)
            {
                _tray.Visible = false;
                _tray.Dispose();
            }
        }

        private void BackgroundPollLoop()
        {
            int tick = 0;
            while (_running)
            {
                try
                {
                    MediaSnapshot ms = _mediaSvc.GetSnapshot();
                    bool needFastAudio = _expanded && _activeTab == 1;
                    AudioSnapshot aus = (tick == 0 || needFastAudio || tick % 2 == 0) ? _audioSvc.GetSnapshot() : null;
                    SystemSnapshot sys = (tick == 0 || tick % 3 == 0) ? _systemSvc.GetSnapshot() : null;

                    Dispatcher.BeginInvoke(new Action(delegate {
                        if (!_running) return;
                        if (ms != null) ApplyMediaSnapshot(ms);
                        if (aus != null) ApplyAudioSnapshot(aus);
                        if (sys != null) ApplySystemSnapshot(sys);
                    }), DispatcherPriority.Background);
                }
                catch { }
                tick++;
                _pollWake.WaitOne(550);
            }
        }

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

        private bool _wasInside = false;
        private int _topmostTicks = 0;
        private void OnCursorWatchTick(object sender, EventArgs e)
        {
            _topmostTicks++;
            if (_topmostTicks >= 55 && IsVisible)
            {
                _topmostTicks = 0;
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, 0x0013);
            }

            bool inside = IsCursorOverShell();
            if (inside && !_wasInside)
            {
                _hoverCollapseTimer.Stop();
                if (_settings.HoverExpand && !_expanded) _hoverExpandTimer.Start();
            }
            else if (!inside && _wasInside)
            {
                _hoverExpandTimer.Stop();
                if (!_settings.Pinned && _expanded && !(Keyboard.FocusedElement is TextBox)) _hoverCollapseTimer.Start();
            }
            _wasInside = inside;
        }

        // =====================================================================
        // VISUAL TREE CONSTRUCTION
        // =====================================================================
        private void BuildVisualTree()
        {
            Grid stage = new Grid();
            stage.Background = Brushes.Transparent;

            _shell = new Border();
            _shell.HorizontalAlignment = HorizontalAlignment.Center;
            _shell.VerticalAlignment = VerticalAlignment.Top;
            _shell.Width = COMPACT_W;
            _shell.Height = COMPACT_H;
            _shell.Background = Theme.ShellBg;
            _shell.BorderBrush = Theme.BorderHairline;
            _shell.BorderThickness = new Thickness(1);
            _shell.CornerRadius = new CornerRadius(19);
            _shell.ClipToBounds = true;
            _shell.Effect = new DropShadowEffect {
                Color = Colors.Black,
                BlurRadius = 26,
                ShadowDepth = 7,
                Direction = 270,
                Opacity = 0.62
            };

            _shellInner = new Grid();
            _compactView = BuildCompactView();
            _expandedView = BuildExpandedView();
            _expandedView.Visibility = Visibility.Collapsed;

            // Signature luminous cyan bottom edge line matching the reference theme
            Border bottomLaser = new Border {
                Height = 1.8,
                VerticalAlignment = VerticalAlignment.Bottom,
                Background = Theme.LaserEdgeBrush,
                IsHitTestVisible = false
            };

            _shellInner.Children.Add(_compactView);
            _shellInner.Children.Add(_expandedView);
            _shellInner.Children.Add(bottomLaser);
            _shell.Child = _shellInner;

            stage.Children.Add(_shell);
            Content = stage;
        }

        private Grid BuildCompactView()
        {
            Grid g = new Grid();
            g.Margin = new Thickness(9, 0, 9, 0);
            g.Cursor = Cursors.Hand;
            g.Background = Brushes.Transparent;
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            g.MouseLeftButtonUp += delegate { SetExpanded(true); };

            // Start slot (Mini album art or crisp clock)
            StackPanel startSlot = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _compactArtBox = new Border {
                Width = 16, Height = 16, CornerRadius = new CornerRadius(4),
                Background = Theme.SurfaceHover, Visibility = Visibility.Collapsed
            };
            _compactClockLeft = new TextBlock {
                Text = "00:00", FontSize = 11, FontWeight = FontWeights.SemiBold,
                Foreground = Theme.TextPrimary, VerticalAlignment = VerticalAlignment.Center
            };
            startSlot.Children.Add(_compactArtBox);
            startSlot.Children.Add(_compactClockLeft);
            Grid.SetColumn(startSlot, 0);
            g.Children.Add(startSlot);

            // Center slot (Short title when playing, Timer chip, or sleek micro bar)
            Grid centerSlot = new Grid { Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            _compactTitleText = new TextBlock {
                FontSize = 10.5, FontWeight = FontWeights.Medium, Foreground = Theme.TextPrimary,
                TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = HorizontalAlignment.Center,
                Visibility = Visibility.Collapsed
            };
            _compactIdleDash = new Border {
                Width = 18, Height = 3, CornerRadius = new CornerRadius(1.5),
                Background = Theme.Freeze(Color.FromArgb(46, 255, 255, 255)),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            _compactTimerChip = new StackPanel {
                Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
                Visibility = Visibility.Collapsed
            };
            _compactTimerDot = new Ellipse { Width = 5, Height = 5, Fill = _accentBrush, Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
            _compactTimerText = new TextBlock { FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextPrimary };
            _compactTimerChip.Children.Add(_compactTimerDot);
            _compactTimerChip.Children.Add(_compactTimerText);

            centerSlot.Children.Add(_compactIdleDash);
            centerSlot.Children.Add(_compactTitleText);
            centerSlot.Children.Add(_compactTimerChip);
            Grid.SetColumn(centerSlot, 1);
            g.Children.Add(centerSlot);

            // End slot (Mini 5-bar Visualizer or compact CPU%)
            StackPanel endSlot = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _compactVizPanel = new StackPanel {
                Orientation = Orientation.Horizontal, Height = 12,
                VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed,
                FlowDirection = FlowDirection.LeftToRight
            };
            for (int i = 0; i < 5; i++)
            {
                Border bar = new Border {
                    Width = 2.0, Height = 3, CornerRadius = new CornerRadius(1),
                    Background = _accentBrush, VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0.9, 0, 0.9, 0)
                };
                _compactVizBars[i] = bar;
                _compactVizPanel.Children.Add(bar);
            }
            _compactRightStat = new TextBlock {
                Text = "0%", FontSize = 10.5, FontWeight = FontWeights.Medium,
                Foreground = Theme.TextSecondary, VerticalAlignment = VerticalAlignment.Center
            };
            endSlot.Children.Add(_compactVizPanel);
            endSlot.Children.Add(_compactRightStat);
            Grid.SetColumn(endSlot, 2);
            g.Children.Add(endSlot);

            return g;
        }

        private Grid BuildExpandedView()
        {
            Grid root = new Grid { Margin = new Thickness(16, 12, 16, 14) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Topbar
            Border topBarBorder = new Border {
                BorderBrush = Theme.Freeze(Color.FromArgb(45, 31, 181, 202)),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(0, 0, 0, 9)
            };
            Grid topBar = new Grid();
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel tabsRow = new StackPanel { Orientation = Orientation.Horizontal };
            string[] tabIcons = new string[] { Icons.Music, Icons.Sliders, Icons.Clock, Icons.CheckList, Icons.Activity };
            bool[] tabStroke = new bool[] { false, true, true, true, true };
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(9, 0, 9, 0) };
                System.Windows.Shapes.Path ic = Icons.Make(tabIcons[i], 13, Theme.TextSecondary, tabStroke[i]);
                ic.Margin = new Thickness(0, 0, 5, 0);
                TextBlock lbl = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.Medium, Foreground = Theme.TextSecondary, VerticalAlignment = VerticalAlignment.Center };
                _tabLabels[i] = lbl;
                sp.Children.Add(ic);
                sp.Children.Add(lbl);

                NotchButton btn = new NotchButton(sp, 0, 30, 10, Brushes.Transparent, Theme.Surface, null);
                btn.Margin = new Thickness(0, 0, 3, 0);
                btn.Tag = ic;
                btn.Clicked += delegate { SwitchTab(idx); };
                _tabButtons[i] = btn;
                tabsRow.Children.Add(btn);
            }
            Grid.SetColumn(tabsRow, 0);
            topBar.Children.Add(tabsRow);

            // Top right Pin + Collapse
            StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Shapes.Path pinIc = Icons.Make(Icons.Pin, 13, Theme.TextSecondary, true);
            _pinBtn = new NotchButton(pinIc, 28, 28, 9, Theme.Surface, Theme.SurfaceHover, null);
            _pinBtn.Margin = new Thickness(0, 0, 6, 0);
            _pinBtn.Clicked += delegate {
                _settings.Pinned = !_settings.Pinned;
                _settings.Save();
                UpdatePinVisual();
                RebuildTrayMenu();
            };

            Border dash = new Border { Width = 11, Height = 2, CornerRadius = new CornerRadius(1), Background = Theme.TextSecondary };
            NotchButton collapseBtn = new NotchButton(dash, 28, 28, 9, Theme.Surface, Theme.SurfaceHover, null);
            collapseBtn.Clicked += delegate {
                if (_settings.Pinned) { _settings.Pinned = false; _settings.Save(); UpdatePinVisual(); RebuildTrayMenu(); }
                SetExpanded(false);
            };
            actions.Children.Add(_pinBtn);
            actions.Children.Add(collapseBtn);
            Grid.SetColumn(actions, 1);
            topBar.Children.Add(actions);

            topBarBorder.Child = topBar;
            Grid.SetRow(topBarBorder, 0);
            root.Children.Add(topBarBorder);

            // Tab panels host
            Grid body = new Grid { Margin = new Thickness(0, 11, 0, 0) };
            _tasksTabView = new TasksTabView(_prodSvc, StartTaskTimebox, delegate { Activate(); });
            _tabPanels[0] = BuildMediaTab();
            _tabPanels[1] = BuildAudioTab();
            _tabPanels[2] = BuildTimeTab();
            _tabPanels[3] = _tasksTabView;
            _tabPanels[4] = BuildSystemTab();

            for (int i = 0; i < 5; i++)
            {
                _tabPanels[i].Visibility = (i == 0) ? Visibility.Visible : Visibility.Collapsed;
                body.Children.Add(_tabPanels[i]);
            }

            Grid.SetRow(body, 1);
            root.Children.Add(body);
            SwitchTab(0);
            UpdatePinVisual();
            return root;
        }

        // ---------------------------------------------------------------------
        // TAB 1: MEDIA PLAYER
        // ---------------------------------------------------------------------
        private Grid BuildMediaTab()
        {
            Grid g = new Grid();

            // Empty state
            _mediaEmptyBox = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            Border iconWrap = new Border {
                Width = 46, Height = 46, CornerRadius = new CornerRadius(14),
                Background = Theme.Surface, BorderBrush = Theme.BorderHairline, BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 10),
                Child = Icons.Make(Icons.Music, 22, Theme.TextSecondary, false)
            };
            _mediaEmptyTitle = new TextBlock { FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextPrimary, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 0, 0, 5) };
            _mediaEmptyDesc = new TextBlock { FontSize = 12, Foreground = Theme.TextSecondary, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxWidth = 380 };
            _mediaEmptyBox.Children.Add(iconWrap);
            _mediaEmptyBox.Children.Add(_mediaEmptyTitle);
            _mediaEmptyBox.Children.Add(_mediaEmptyDesc);
            g.Children.Add(_mediaEmptyBox);

            // Active media grid
            _mediaActiveGrid = new Grid { Visibility = Visibility.Collapsed };
            _mediaActiveGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // sessions
            _mediaActiveGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // hero
            _mediaActiveGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // seek
            _mediaActiveGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // controls

            _sessionChipsPanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8), Visibility = Visibility.Collapsed };
            Grid.SetRow(_sessionChipsPanel, 0);
            _mediaActiveGrid.Children.Add(_sessionChipsPanel);

            // Hero row: Artwork + Meta + Visualizer
            Grid hero = new Grid { VerticalAlignment = VerticalAlignment.Center };
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _artFrame = new Border {
                Width = 80, Height = 80, CornerRadius = new CornerRadius(14),
                Background = Theme.Surface, BorderBrush = Theme.BorderHairline, BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 14, 0),
                Child = Icons.Make(Icons.Music, 28, _accentBrush, false)
            };
            Grid.SetColumn(_artFrame, 0);
            hero.Children.Add(_artFrame);

            StackPanel meta = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            Grid metaTop = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            metaTop.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            metaTop.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _mediaAppLabel = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextSecondary, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(_mediaAppLabel, 0);
            metaTop.Children.Add(_mediaAppLabel);

            _fullVizPanel = new StackPanel {
                Orientation = Orientation.Horizontal, Height = 22, Cursor = Cursors.Hand,
                FlowDirection = FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Center,
                Background = Brushes.Transparent
            };
            for (int i = 0; i < 24; i++)
            {
                Border b = new Border {
                    Width = 2.6, Height = 3, CornerRadius = new CornerRadius(1.3),
                    Background = _accentBrush, VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(1.2, 0, 1.2, 0)
                };
                _fullVizBars[i] = b;
                _fullVizPanel.Children.Add(b);
            }
            _fullVizPanel.MouseLeftButtonUp += delegate {
                _settings.VisualizerPaused = !_settings.VisualizerPaused;
                _settings.Save();
            };
            Grid.SetColumn(_fullVizPanel, 1);
            metaTop.Children.Add(_fullVizPanel);

            _mediaTitleText = new TextBlock { FontSize = 15, FontWeight = FontWeights.Bold, Foreground = Theme.TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 0, 2) };
            _mediaArtistText = new TextBlock { FontSize = 12.5, Foreground = Theme.TextSecondary, TextTrimming = TextTrimming.CharacterEllipsis };

            meta.Children.Add(metaTop);
            meta.Children.Add(_mediaTitleText);
            meta.Children.Add(_mediaArtistText);
            Grid.SetColumn(meta, 1);
            hero.Children.Add(meta);

            Grid.SetRow(hero, 1);
            _mediaActiveGrid.Children.Add(hero);

            // Seek row (always LTR)
            Grid seekRow = new Grid { FlowDirection = FlowDirection.LeftToRight, Margin = new Thickness(0, 8, 0, 8) };
            seekRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            seekRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            seekRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _seekPosText = new TextBlock { Text = "0:00", FontSize = 11, Foreground = Theme.TextSecondary, MinWidth = 36, VerticalAlignment = VerticalAlignment.Center };
            _seekSlider = new NotchSlider(6, _accentBrush);
            _seekSlider.Margin = new Thickness(8, 0, 8, 0);
            _seekSlider.DragCompleted += delegate(double ratio) {
                if (_mediaSnap != null && _mediaSnap.Active != null && _mediaSnap.Active.DurationMs > 0)
                {
                    long ms = (long)Math.Round(ratio * _mediaSnap.Active.DurationMs);
                    ThreadPool.QueueUserWorkItem(delegate { _mediaSvc.Seek(ms); Thread.Sleep(70); _pollWake.Set(); });
                }
            };
            _seekDurText = new TextBlock { Text = "--:--", FontSize = 11, Foreground = Theme.TextSecondary, MinWidth = 36, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };

            Grid.SetColumn(_seekPosText, 0);
            Grid.SetColumn(_seekSlider, 1);
            Grid.SetColumn(_seekDurText, 2);
            seekRow.Children.Add(_seekPosText);
            seekRow.Children.Add(_seekSlider);
            seekRow.Children.Add(_seekDurText);
            Grid.SetRow(seekRow, 2);
            _mediaActiveGrid.Children.Add(seekRow);

            // Transport + Quick Volume row
            Grid ctrlRow = new Grid { FlowDirection = FlowDirection.LeftToRight };
            ctrlRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ctrlRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel transport = new StackPanel { Orientation = Orientation.Horizontal };
            _prevBtn = new NotchButton(Icons.Make(Icons.Prev, 16, Theme.TextPrimary, false), 38, 36, 11, Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            _prevBtn.Margin = new Thickness(0, 0, 8, 0);
            _prevBtn.Clicked += delegate { ThreadPool.QueueUserWorkItem(delegate { _mediaSvc.Previous(); Thread.Sleep(90); _pollWake.Set(); }); };

            _playPauseBtn = new NotchButton(Icons.Make(Icons.Play, 18, Theme.Obsidian, false), 48, 38, 13, Theme.TextPrimary, Brushes.White, null);
            _playPauseBtn.Margin = new Thickness(0, 0, 8, 0);
            _playPauseBtn.Clicked += delegate { ThreadPool.QueueUserWorkItem(delegate { _mediaSvc.TogglePlayPause(); Thread.Sleep(70); _pollWake.Set(); }); };

            _nextBtn = new NotchButton(Icons.Make(Icons.Next, 16, Theme.TextPrimary, false), 38, 36, 11, Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            _nextBtn.Clicked += delegate { ThreadPool.QueueUserWorkItem(delegate { _mediaSvc.Next(); Thread.Sleep(90); _pollWake.Set(); }); };

            transport.Children.Add(_prevBtn);
            transport.Children.Add(_playPauseBtn);
            transport.Children.Add(_nextBtn);
            Grid.SetColumn(transport, 0);
            ctrlRow.Children.Add(transport);

            // Quick Volume
            Grid qVol = new Grid { HorizontalAlignment = HorizontalAlignment.Right, Width = 220, VerticalAlignment = VerticalAlignment.Center };
            qVol.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            qVol.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            qVol.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _quickMuteBtn = new NotchButton(Icons.Make(Icons.VolumeOn, 15, Theme.TextPrimary, true), 30, 30, 9, Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            _quickMuteBtn.Clicked += delegate { ThreadPool.QueueUserWorkItem(delegate { _audioSvc.ToggleMasterMute(); }); };

            _quickVolSlider = new NotchSlider(6, Theme.TextPrimary);
            _quickVolSlider.Margin = new Thickness(8, 0, 8, 0);
            _quickVolSlider.ValueChanged += delegate(double r) {
                double pct = Math.Round(r * 100.0);
                _quickVolPct.Text = _settings.Lang == "fa" ? JalaliHelper.ToFaDigits(((int)pct).ToString()) + "٪" : ((int)pct) + "%";
                ThreadPool.QueueUserWorkItem(delegate { _audioSvc.SetMasterVolume(pct); });
            };
            _quickVolPct = new TextBlock { Text = "0%", FontSize = 11.5, Foreground = Theme.TextSecondary, MinWidth = 34, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };

            Grid.SetColumn(_quickMuteBtn, 0);
            Grid.SetColumn(_quickVolSlider, 1);
            Grid.SetColumn(_quickVolPct, 2);
            qVol.Children.Add(_quickMuteBtn);
            qVol.Children.Add(_quickVolSlider);
            qVol.Children.Add(_quickVolPct);
            Grid.SetColumn(qVol, 1);
            ctrlRow.Children.Add(qVol);

            Grid.SetRow(ctrlRow, 3);
            _mediaActiveGrid.Children.Add(ctrlRow);

            g.Children.Add(_mediaActiveGrid);
            return g;
        }

        // ---------------------------------------------------------------------
        // TAB 2: AUDIO MIXER
        // ---------------------------------------------------------------------
        private Grid BuildAudioTab()
        {
            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Master output card
            Border masterCard = new Border {
                Background = Theme.Surface, BorderBrush = Theme.BorderHairline, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 10, 12, 10), Margin = new Thickness(0, 0, 0, 10)
            };
            StackPanel masterStack = new StackPanel();
            Grid head = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _audioDeviceLabel = new TextBlock { Text = "Audio Output", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis };
            _audioMasterPct = new TextBlock { Text = "0%", FontSize = 12.5, FontWeight = FontWeights.Bold, Foreground = Theme.TextPrimary };
            Grid.SetColumn(_audioDeviceLabel, 0);
            Grid.SetColumn(_audioMasterPct, 1);
            head.Children.Add(_audioDeviceLabel);
            head.Children.Add(_audioMasterPct);

            Grid masterRow = new Grid { FlowDirection = FlowDirection.LeftToRight };
            masterRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            masterRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _audioMasterMuteBtn = new NotchButton(Icons.Make(Icons.VolumeOn, 15, Theme.TextPrimary, true), 30, 30, 9, Theme.Obsidian, Theme.SurfaceHover, Theme.BorderHairline);
            _audioMasterMuteBtn.Margin = new Thickness(0, 0, 10, 0);
            _audioMasterMuteBtn.Clicked += delegate { ThreadPool.QueueUserWorkItem(delegate { _audioSvc.ToggleMasterMute(); }); };

            _audioMasterSlider = new NotchSlider(8, _accentBrush);
            _audioMasterSlider.ValueChanged += delegate(double r) {
                int pct = (int)Math.Round(r * 100.0);
                _audioMasterPct.Text = _settings.Lang == "fa" ? JalaliHelper.ToFaDigits(pct.ToString()) + "٪" : pct + "%";
                ThreadPool.QueueUserWorkItem(delegate { _audioSvc.SetMasterVolume(pct); });
            };
            Grid.SetColumn(_audioMasterMuteBtn, 0);
            Grid.SetColumn(_audioMasterSlider, 1);
            masterRow.Children.Add(_audioMasterMuteBtn);
            masterRow.Children.Add(_audioMasterSlider);

            masterStack.Children.Add(head);
            masterStack.Children.Add(masterRow);
            masterCard.Child = masterStack;
            Grid.SetRow(masterCard, 0);
            g.Children.Add(masterCard);

            // Apps header
            Grid appsHead = new Grid { Margin = new Thickness(2, 0, 2, 6) };
            appsHead.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            appsHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _audioAppsHeaderLabel = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextSecondary };
            _audioAppsCountLabel = new TextBlock { FontSize = 11, Foreground = Theme.TextMuted };
            Grid.SetColumn(_audioAppsHeaderLabel, 0);
            Grid.SetColumn(_audioAppsCountLabel, 1);
            appsHead.Children.Add(_audioAppsHeaderLabel);
            appsHead.Children.Add(_audioAppsCountLabel);
            Grid.SetRow(appsHead, 1);
            g.Children.Add(appsHead);

            // Apps list
            Grid listHost = new Grid();
            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            _audioAppsPanel = new StackPanel();
            sv.Content = _audioAppsPanel;

            _audioEmptyText = new TextBlock {
                FontSize = 12, Foreground = Theme.TextSecondary,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed
            };
            listHost.Children.Add(sv);
            listHost.Children.Add(_audioEmptyText);
            Grid.SetRow(listHost, 2);
            g.Children.Add(listHost);

            return g;
        }

        // ---------------------------------------------------------------------
        // TAB 3: CLOCK, JALALI CALENDAR & POMODORO
        // ---------------------------------------------------------------------
        private Grid BuildTimeTab()
        {
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.28, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Left: Clock + Jalali Calendar
            Grid left = new Grid();
            left.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            left.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Grid clockRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            clockRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            clockRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _clockBigText = new TextBlock {
                Text = "00:00:00", FontSize = 21, FontWeight = FontWeights.Bold,
                Foreground = Theme.TextPrimary, FlowDirection = FlowDirection.LeftToRight,
                VerticalAlignment = VerticalAlignment.Center
            };
            StackPanel dates = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            _jalaliFullText = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextPrimary, HorizontalAlignment = HorizontalAlignment.Right };
            _gregFullText = new TextBlock { FontSize = 10.5, Foreground = Theme.TextSecondary, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Right };
            dates.Children.Add(_jalaliFullText);
            dates.Children.Add(_gregFullText);

            Grid.SetColumn(_clockBigText, 0);
            Grid.SetColumn(dates, 1);
            clockRow.Children.Add(_clockBigText);
            clockRow.Children.Add(dates);
            Grid.SetRow(clockRow, 0);
            left.Children.Add(clockRow);

            // Jalali Monthly Calendar Card
            Border calCard = new Border {
                Background = Theme.Surface, BorderBrush = Theme.BorderHairline, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14), Padding = new Thickness(10, 8, 10, 8),
                FlowDirection = FlowDirection.RightToLeft
            };
            Grid calInner = new Grid();
            calInner.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            calInner.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            calInner.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Grid calHead = new Grid { Margin = new Thickness(0, 0, 0, 5) };
            calHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            calHead.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel nav = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            NotchButton prevM = new NotchButton(Icons.Make(Icons.ChevronRight, 11, Theme.TextPrimary, true), 22, 22, 6, Theme.SurfaceSoft, Theme.SurfaceHover, null);
            prevM.Clicked += delegate { ShiftCalendarMonth(-1); };
            _calMonthTitle = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextPrimary, MinWidth = 82, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0) };
            NotchButton nextM = new NotchButton(Icons.Make(Icons.ChevronLeft, 11, Theme.TextPrimary, true), 22, 22, 6, Theme.SurfaceSoft, Theme.SurfaceHover, null);
            nextM.Clicked += delegate { ShiftCalendarMonth(1); };
            nav.Children.Add(prevM);
            nav.Children.Add(_calMonthTitle);
            nav.Children.Add(nextM);
            Grid.SetColumn(nav, 0);
            calHead.Children.Add(nav);

            TextBlock todayLbl = new TextBlock { Text = "امروز", FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = _accentBrush, Margin = new Thickness(7, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
            _calTodayBtn = new NotchButton(todayLbl, 0, 22, 6, Brushes.Transparent, Theme.SurfaceHover, Theme.BorderHairline);
            _calTodayBtn.HorizontalAlignment = HorizontalAlignment.Right;
            _calTodayBtn.Visibility = Visibility.Collapsed;
            _calTodayBtn.Clicked += delegate {
                int jd;
                JalaliHelper.GetJalali(DateTime.Now, out _calYear, out _calMonth, out jd);
                RebuildCalendarGrid();
            };
            Grid.SetColumn(_calTodayBtn, 1);
            calHead.Children.Add(_calTodayBtn);
            Grid.SetRow(calHead, 0);
            calInner.Children.Add(calHead);

            Grid wdRow = new Grid { Margin = new Thickness(0, 0, 0, 3) };
            for (int c = 0; c < 7; c++)
            {
                wdRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                TextBlock wd = new TextBlock {
                    Text = JalaliHelper.PersianWeekdaysShort[c], FontSize = 10, FontWeight = FontWeights.SemiBold,
                    Foreground = (c == 6) ? Theme.FridayText : Theme.TextMuted,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                Grid.SetColumn(wd, c);
                wdRow.Children.Add(wd);
            }
            Grid.SetRow(wdRow, 1);
            calInner.Children.Add(wdRow);

            _calDaysGrid = new Grid();
            for (int c = 0; c < 7; c++) _calDaysGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            for (int r = 0; r < 6; r++) _calDaysGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            Grid.SetRow(_calDaysGrid, 2);
            calInner.Children.Add(_calDaysGrid);

            calCard.Child = calInner;
            Grid.SetRow(calCard, 1);
            left.Children.Add(calCard);

            Grid.SetColumn(left, 0);
            g.Children.Add(left);

            // Right: Pomodoro Card
            Border pomoCard = new Border {
                Background = Theme.Surface, BorderBrush = Theme.BorderHairline, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14), Padding = new Thickness(10)
            };
            Grid pomo = new Grid();
            pomo.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            pomo.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            pomo.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            pomo.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Border modesWrap = new Border { Background = Theme.SurfaceSoft, CornerRadius = new CornerRadius(9), Padding = new Thickness(3) };
            Grid modesGrid = new Grid();
            for (int i = 0; i < 4; i++)
            {
                int mIdx = i;
                modesGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                TextBlock ml = new TextBlock { FontSize = 10, FontWeight = FontWeights.Medium, Foreground = Theme.TextSecondary, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                _pomoModeLabels[i] = ml;
                NotchButton mb = new NotchButton(ml, 0, 22, 7, Brushes.Transparent, Theme.SurfaceHover, null);
                mb.Clicked += delegate { SelectPomodoroMode(mIdx); };
                _pomoModeBtns[i] = mb;
                Grid.SetColumn(mb, i);
                modesGrid.Children.Add(mb);
            }
            modesWrap.Child = modesGrid;
            Grid.SetRow(modesWrap, 0);
            pomo.Children.Add(modesWrap);

            // Circular Ring
            Grid ringHost = new Grid { Width = 96, Height = 96, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            Ellipse trackRing = new Ellipse { Width = 86, Height = 86, Stroke = Theme.TrackBg, StrokeThickness = 4.5 };
            _pomoArcPath = new System.Windows.Shapes.Path {
                Stroke = _accentBrush, StrokeThickness = 4.5,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                Width = 96, Height = 96
            };
            StackPanel readout = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            _pomoCountdownText = new TextBlock { Text = "25:00", FontSize = 19, FontWeight = FontWeights.Bold, Foreground = Theme.TextPrimary, HorizontalAlignment = HorizontalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };
            _pomoSubText = new TextBlock { Text = "تمرکز", FontSize = 10, Foreground = Theme.TextSecondary, HorizontalAlignment = HorizontalAlignment.Center };
            readout.Children.Add(_pomoCountdownText);
            readout.Children.Add(_pomoSubText);

            ringHost.Children.Add(trackRing);
            ringHost.Children.Add(_pomoArcPath);
            ringHost.Children.Add(readout);
            Grid.SetRow(ringHost, 1);
            pomo.Children.Add(ringHost);

            // Custom minutes stepper
            _pomoCustomRow = new StackPanel {
                Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 6), Visibility = Visibility.Collapsed,
                FlowDirection = FlowDirection.LeftToRight
            };
            NotchButton minusBtn = new NotchButton(new TextBlock { Text = "-", FontSize = 14, Foreground = Theme.TextPrimary, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }, 24, 22, 6, Theme.SurfaceHover, Theme.BorderStrong, Theme.BorderHairline);
            minusBtn.Clicked += delegate { ChangeCustomMinutes(-1); };
            _pomoCustomValText = new TextBlock { FontSize = 11, Foreground = Theme.TextPrimary, MinWidth = 56, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0) };
            NotchButton plusBtn = new NotchButton(new TextBlock { Text = "+", FontSize = 14, Foreground = Theme.TextPrimary, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }, 24, 22, 6, Theme.SurfaceHover, Theme.BorderStrong, Theme.BorderHairline);
            plusBtn.Clicked += delegate { ChangeCustomMinutes(1); };
            _pomoCustomRow.Children.Add(minusBtn);
            _pomoCustomRow.Children.Add(_pomoCustomValText);
            _pomoCustomRow.Children.Add(plusBtn);
            Grid.SetRow(_pomoCustomRow, 2);
            pomo.Children.Add(_pomoCustomRow);

            // Start / Pause + Reset buttons
            Grid pomoActions = new Grid();
            pomoActions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pomoActions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel startSp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            _pomoStartIcon = Icons.Make(Icons.Play, 12, Theme.Obsidian, false);
            _pomoStartIcon.Margin = new Thickness(0, 0, 6, 0);
            _pomoStartLabel = new TextBlock { Text = "شروع", FontSize = 12, FontWeight = FontWeights.Bold, Foreground = Theme.Obsidian, VerticalAlignment = VerticalAlignment.Center };
            startSp.Children.Add(_pomoStartIcon);
            startSp.Children.Add(_pomoStartLabel);

            _pomoStartBtn = new NotchButton(startSp, 0, 30, 9, _accentBrush, _accentBrush, null);
            _pomoStartBtn.Margin = new Thickness(0, 0, 6, 0);
            _pomoStartBtn.Clicked += TogglePomodoro;

            NotchButton resetBtn = new NotchButton(Icons.Make(Icons.Reset, 14, Theme.TextPrimary, true), 30, 30, 9, Theme.Obsidian, Theme.SurfaceHover, Theme.BorderHairline);
            resetBtn.Clicked += ResetPomodoro;

            Grid.SetColumn(_pomoStartBtn, 0);
            Grid.SetColumn(resetBtn, 1);
            pomoActions.Children.Add(_pomoStartBtn);
            pomoActions.Children.Add(resetBtn);
            Grid.SetRow(pomoActions, 3);
            pomo.Children.Add(pomoActions);

            pomoCard.Child = pomo;
            Grid.SetColumn(pomoCard, 2);
            g.Children.Add(pomoCard);

            return g;
        }

        // ---------------------------------------------------------------------
        // TAB 4: SYSTEM MONITOR & SETTINGS
        // ---------------------------------------------------------------------
        private Grid BuildSystemTab()
        {
            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Grid top = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.42, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Primary CPU + RAM chart panel
            Border chartCard = new Border {
                Background = Theme.Surface, BorderBrush = Theme.BorderHairline, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 10, 12, 10)
            };
            Grid chartInner = new Grid();
            chartInner.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            chartInner.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            StackPanel legend = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            StackPanel cpuRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 3) };
            cpuRow.Children.Add(new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(3), Background = _accentBrush, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
            cpuRow.Children.Add(new TextBlock { Text = "CPU", FontSize = 11.5, Foreground = Theme.TextSecondary, Margin = new Thickness(0, 0, 6, 0) });
            _sysCpuVal = new TextBlock { Text = "0%", FontSize = 11.5, FontWeight = FontWeights.Bold, Foreground = Theme.TextPrimary };
            cpuRow.Children.Add(_sysCpuVal);

            Grid ramRow = new Grid();
            ramRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ramRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            StackPanel ramLeft = new StackPanel { Orientation = Orientation.Horizontal };
            ramLeft.Children.Add(new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(3), Background = Theme.TextMuted, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
            ramLeft.Children.Add(new TextBlock { Text = "RAM", FontSize = 11.5, Foreground = Theme.TextSecondary, Margin = new Thickness(0, 0, 6, 0) });
            _sysRamVal = new TextBlock { Text = "0%", FontSize = 11.5, FontWeight = FontWeights.Bold, Foreground = Theme.TextPrimary };
            ramLeft.Children.Add(_sysRamVal);
            _sysRamSub = new TextBlock { Text = "0 / 0 GB", FontSize = 10.5, Foreground = Theme.TextMuted, HorizontalAlignment = HorizontalAlignment.Right, FlowDirection = FlowDirection.LeftToRight };
            Grid.SetColumn(ramLeft, 0);
            Grid.SetColumn(_sysRamSub, 1);
            ramRow.Children.Add(ramLeft);
            ramRow.Children.Add(_sysRamSub);

            legend.Children.Add(cpuRow);
            legend.Children.Add(ramRow);
            Grid.SetRow(legend, 0);
            chartInner.Children.Add(legend);

            Canvas sparkCanvas = new Canvas { ClipToBounds = true, Height = 64, VerticalAlignment = VerticalAlignment.Bottom, FlowDirection = FlowDirection.LeftToRight };
            Line midGuide = new Line { X1 = 0, X2 = 270, Y1 = 32, Y2 = 32, Stroke = Theme.Freeze(Color.FromArgb(20, 255, 255, 255)), StrokeDashArray = new DoubleCollection { 3, 3 } };
            _ramPoly = new Polyline { Stroke = Theme.TextMuted, StrokeThickness = 1.6, StrokeLineJoin = PenLineJoin.Round };
            _cpuPoly = new Polyline { Stroke = _accentBrush, StrokeThickness = 2.0, StrokeLineJoin = PenLineJoin.Round };
            sparkCanvas.Children.Add(midGuide);
            sparkCanvas.Children.Add(_ramPoly);
            sparkCanvas.Children.Add(_cpuPoly);
            Grid.SetRow(sparkCanvas, 1);
            chartInner.Children.Add(sparkCanvas);

            chartCard.Child = chartInner;
            Grid.SetColumn(chartCard, 0);
            top.Children.Add(chartCard);

            // Secondary column: Network + Power
            Grid side = new Grid();
            side.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            side.RowDefinitions.Add(new RowDefinition { Height = new GridLength(8) });
            side.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Border netCard = new Border {
                Background = Theme.Surface, BorderBrush = Theme.BorderHairline, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14), Padding = new Thickness(10, 8, 10, 8)
            };
            Grid netInner = new Grid();
            netInner.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            netInner.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Grid netSpeeds = new Grid { FlowDirection = FlowDirection.LeftToRight, Margin = new Thickness(0, 0, 0, 6) };
            netSpeeds.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            netSpeeds.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _sysNetDown = new TextBlock { Text = "↓ 0 KB/s", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextPrimary };
            _sysNetUp = new TextBlock { Text = "↑ 0 KB/s", FontSize = 11, Foreground = Theme.TextSecondary };
            Grid.SetColumn(_sysNetDown, 0);
            Grid.SetColumn(_sysNetUp, 1);
            netSpeeds.Children.Add(_sysNetDown);
            netSpeeds.Children.Add(_sysNetUp);
            Grid.SetRow(netSpeeds, 0);
            netInner.Children.Add(netSpeeds);

            Canvas netCanvas = new Canvas { ClipToBounds = true, Height = 34, VerticalAlignment = VerticalAlignment.Bottom, FlowDirection = FlowDirection.LeftToRight };
            _netPoly = new Polyline { Stroke = Theme.TextPrimary, StrokeThickness = 1.6, StrokeLineJoin = PenLineJoin.Round };
            netCanvas.Children.Add(_netPoly);
            Grid.SetRow(netCanvas, 1);
            netInner.Children.Add(netCanvas);

            netCard.Child = netInner;
            Grid.SetRow(netCard, 0);
            side.Children.Add(netCard);

            Border pwrCard = new Border {
                Background = Theme.Surface, BorderBrush = Theme.BorderHairline, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14), Padding = new Thickness(10, 8, 10, 8)
            };
            StackPanel pwrRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Shapes.Path batIc = Icons.Make(Icons.Battery, 18, Theme.TextPrimary, true);
            batIc.Margin = new Thickness(0, 0, 9, 0);
            StackPanel pwrText = new StackPanel();
            _sysPowerTitle = new TextBlock { Text = "AC Power", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextPrimary };
            _sysPowerSub = new TextBlock { Text = "Desktop PC", FontSize = 10.5, Foreground = Theme.TextSecondary };
            pwrText.Children.Add(_sysPowerTitle);
            pwrText.Children.Add(_sysPowerSub);
            pwrRow.Children.Add(batIc);
            pwrRow.Children.Add(pwrText);
            pwrCard.Child = pwrRow;
            Grid.SetRow(pwrCard, 2);
            side.Children.Add(pwrCard);

            Grid.SetColumn(side, 2);
            top.Children.Add(side);
            Grid.SetRow(top, 0);
            g.Children.Add(top);

            // Bottom Preferences Bar
            Border prefBar = new Border {
                BorderBrush = Theme.Freeze(Color.FromArgb(22, 255, 255, 255)),
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(0, 9, 0, 0)
            };
            Grid prefGrid = new Grid();
            prefGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            prefGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel chips = new StackPanel { Orientation = Orientation.Horizontal };
            _prefStyleLbl = new TextBlock { FontSize = 11, Margin = new Thickness(9, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center };
            _prefStyleBtn = new NotchButton(_prefStyleLbl, 0, 26, 8, Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            _prefStyleBtn.Margin = new Thickness(0, 0, 5, 0);
            _prefStyleBtn.Clicked += delegate {
                if (_settings.Style == "edge") _settings.Style = "peek";
                else if (_settings.Style == "peek") _settings.Style = "pill";
                else _settings.Style = "edge";
                _settings.Save();
                ApplyStyleAndDirection();
                RebuildTrayMenu();
            };

            _prefHoverLbl = new TextBlock { FontSize = 11, Margin = new Thickness(9, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center };
            _prefHoverBtn = new NotchButton(_prefHoverLbl, 0, 26, 8, Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            _prefHoverBtn.Margin = new Thickness(0, 0, 5, 0);
            _prefHoverBtn.Clicked += delegate {
                _settings.HoverExpand = !_settings.HoverExpand;
                _settings.Save();
                UpdateSettingsChips();
            };

            _prefAutoLbl = new TextBlock { FontSize = 11, Margin = new Thickness(9, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center };
            _prefAutoBtn = new NotchButton(_prefAutoLbl, 0, 26, 8, Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            _prefAutoBtn.Margin = new Thickness(0, 0, 5, 0);
            _prefAutoBtn.Clicked += delegate {
                _settings.AutoLaunch = !_settings.AutoLaunch;
                _settings.Save();
                UpdateSettingsChips();
                RebuildTrayMenu();
            };

            _prefLangLbl = new TextBlock { FontSize = 11, Margin = new Thickness(9, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center };
            _prefLangBtn = new NotchButton(_prefLangLbl, 0, 26, 8, Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            _prefLangBtn.Clicked += delegate {
                _settings.Lang = (_settings.Lang == "fa") ? "en" : "fa";
                _settings.Save();
                ApplyStyleAndDirection();
                RebuildTrayMenu();
            };

            chips.Children.Add(_prefStyleBtn);
            chips.Children.Add(_prefHoverBtn);
            chips.Children.Add(_prefAutoBtn);
            chips.Children.Add(_prefLangBtn);
            Grid.SetColumn(chips, 0);
            prefGrid.Children.Add(chips);

            _prefQuitLbl = new TextBlock { FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Theme.FridayText, Margin = new Thickness(10, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            _prefQuitBtn = new NotchButton(_prefQuitLbl, 0, 26, 8, Theme.DangerBg, Theme.Freeze(Color.FromArgb(62, 248, 113, 113)), Theme.Freeze(Color.FromArgb(90, 248, 113, 113)));
            _prefQuitBtn.Clicked += delegate { Close(); Application.Current.Shutdown(); };
            Grid.SetColumn(_prefQuitBtn, 1);
            prefGrid.Children.Add(_prefQuitBtn);

            prefBar.Child = prefGrid;
            Grid.SetRow(prefBar, 1);
            g.Children.Add(prefBar);

            return g;
        }

        // =====================================================================
        // DYNAMIC ISLAND ANIMATIONS & STATE UPDATES
        // =====================================================================
        private bool IsCompactActive()
        {
            bool isPlaying = _mediaSnap != null && _mediaSnap.Active != null && _mediaSnap.Active.Status == "Playing";
            return isPlaying || _pomoRunning;
        }

        private double TargetCompactWidth()
        {
            if (_settings.Style == "peek") return PEEK_W;
            return IsCompactActive() ? COMPACT_WIDE_W : COMPACT_W;
        }

        private double TargetCompactHeight()
        {
            if (_settings.Style == "peek") return PEEK_H;
            return IsCompactActive() ? COMPACT_WIDE_H : COMPACT_H;
        }

        private CornerRadius TargetCornerRadius(bool expanded)
        {
            bool isPill = _settings.Style == "pill";
            if (expanded)
                return isPill ? new CornerRadius(26) : new CornerRadius(0, 0, 26, 26);
            if (_settings.Style == "peek")
                return new CornerRadius(0, 0, 6, 6);
            return isPill ? new CornerRadius(13) : new CornerRadius(0, 0, 13, 13);
        }

        private void SetExpanded(bool expand)
        {
            if (_expanded == expand) return;
            _expanded = expand;

            double targetW = expand ? EXPANDED_W : TargetCompactWidth();
            double targetH = expand ? EXPANDED_H : TargetCompactHeight();
            _shell.CornerRadius = TargetCornerRadius(expand);

            if (expand)
            {
                _compactView.Visibility = Visibility.Collapsed;
                _expandedView.Visibility = Visibility.Visible;
                _expandedView.Opacity = 0;
                DoubleAnimation fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200));
                _expandedView.BeginAnimation(OpacityProperty, fadeIn);
            }
            else
            {
                _expandedView.Visibility = Visibility.Collapsed;
                _compactView.Visibility = (_settings.Style == "peek") ? Visibility.Collapsed : Visibility.Visible;
            }

            IEasingFunction ease = expand
                ? (IEasingFunction)new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.18 }
                : (IEasingFunction)new CubicEase { EasingMode = EasingMode.EaseOut };

            DoubleAnimation wAnim = new DoubleAnimation(targetW, TimeSpan.FromMilliseconds(280)) { EasingFunction = ease };
            DoubleAnimation hAnim = new DoubleAnimation(targetH, TimeSpan.FromMilliseconds(280)) { EasingFunction = ease };
            _shell.BeginAnimation(WidthProperty, wAnim);
            _shell.BeginAnimation(HeightProperty, hAnim);
        }

        private void ApplyShellSizeImmediate()
        {
            bool isPill = _settings.Style == "pill";
            _shell.Margin = new Thickness(0, isPill ? 3 : 0, 0, 0);
            _shell.BorderThickness = isPill ? new Thickness(1) : new Thickness(1, 0, 1, 1);
            double w = _expanded ? EXPANDED_W : TargetCompactWidth();
            double h = _expanded ? EXPANDED_H : TargetCompactHeight();
            _shell.BeginAnimation(WidthProperty, null);
            _shell.BeginAnimation(HeightProperty, null);
            _shell.Width = w;
            _shell.Height = h;
            _shell.CornerRadius = TargetCornerRadius(_expanded);
            if (!_expanded)
            {
                _compactView.Visibility = (_settings.Style == "peek") ? Visibility.Collapsed : Visibility.Visible;
            }
        }

        private void SwitchTab(int index)
        {
            _activeTab = index;
            for (int i = 0; i < 5; i++)
            {
                bool active = (i == index);
                _tabPanels[i].Visibility = active ? Visibility.Visible : Visibility.Collapsed;
                _tabButtons[i].SetColors(
                    active ? Theme.SurfaceHover : Brushes.Transparent,
                    active ? Theme.SurfaceHover : Theme.Surface,
                    active ? Theme.BorderHairline : null
                );
                _tabLabels[i].Foreground = active ? Theme.TextPrimary : Theme.TextSecondary;
                _tabLabels[i].FontWeight = active ? FontWeights.SemiBold : FontWeights.Medium;
                System.Windows.Shapes.Path ic = _tabButtons[i].Tag as System.Windows.Shapes.Path;
                if (ic != null)
                {
                    if (i == 0) ic.Fill = active ? Theme.TextPrimary : Theme.TextSecondary;
                    else ic.Stroke = active ? Theme.TextPrimary : Theme.TextSecondary;
                }
            }
        }

        private void UpdatePinVisual()
        {
            System.Windows.Shapes.Path ic = _pinBtn.Child as System.Windows.Shapes.Path;
            if (ic != null)
            {
                ic.Stroke = _settings.Pinned ? _accentBrush : Theme.TextSecondary;
                ic.Fill = _settings.Pinned ? _accentBrush : Brushes.Transparent;
            }
            _pinBtn.SetColors(Theme.Surface, Theme.SurfaceHover, _settings.Pinned ? _accentBrush : null);
        }

        private void ApplyStyleAndDirection()
        {
            bool isFa = _settings.Lang == "fa";
            FlowDirection dir = isFa ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            _expandedView.FlowDirection = dir;
            _compactView.FlowDirection = dir;

            _tabLabels[0].Text = isFa ? "مدیا" : "Media";
            _tabLabels[1].Text = isFa ? "صدا" : "Mixer";
            _tabLabels[2].Text = isFa ? "زمان" : "Time";
            _tabLabels[3].Text = isFa ? "کار و عادت" : "Tasks";
            _tabLabels[4].Text = isFa ? "سیستم" : "System";
            if (_tasksTabView != null) _tasksTabView.SetLanguage(isFa);

            _mediaEmptyTitle.Text = isFa ? "مدیایی در حال پخش نیست" : "No active media playing";
            _mediaEmptyDesc.Text = isFa
                ? "موسیقی یا ویدیویی در Spotify، مرورگر، تلگرام یا پلیر پخش کنید تا کنترل‌ها اینجا ظاهر شوند."
                : "Play audio or video in Spotify, your browser, Telegram, or VLC to control it here.";

            _audioAppsHeaderLabel.Text = isFa ? "میکسر برنامه‌های در حال اجرا" : "Per-App Audio Mixer";
            _audioEmptyText.Text = isFa ? "هیچ برنامه‌ای خروجی صوتی فعال ندارد." : "No active audio sessions found.";

            _pomoModeLabels[0].Text = isFa ? "تمرکز" : "Focus";
            _pomoModeLabels[1].Text = isFa ? "استراحت" : "Short";
            _pomoModeLabels[2].Text = isFa ? "طولانی" : "Long";
            _pomoModeLabels[3].Text = isFa ? "دلخواه" : "Custom";

            UpdateSettingsChips();
            UpdateClockAndCalendar();
            UpdatePomodoroVisual();
            ApplyShellSizeImmediate();
            if (_mediaSnap != null) ApplyMediaSnapshot(_mediaSnap);
            if (_audioSnap != null) ApplyAudioSnapshot(_audioSnap);
            if (_sysSnap != null) ApplySystemSnapshot(_sysSnap);
        }

        private void UpdateSettingsChips()
        {
            bool isFa = _settings.Lang == "fa";
            SolidColorBrush onBg = Theme.Freeze(Color.FromArgb(34, _accentColor.R, _accentColor.G, _accentColor.B));
            SolidColorBrush onBorder = Theme.Freeze(Color.FromArgb(120, _accentColor.R, _accentColor.G, _accentColor.B));

            if (_settings.Style == "edge")
                _prefStyleLbl.Text = isFa ? "حالت: ناتچ باریک بالا" : "Style: Slim Notch";
            else if (_settings.Style == "peek")
                _prefStyleLbl.Text = isFa ? "حالت: مخفی هوشمند" : "Style: Auto-Hide";
            else
                _prefStyleLbl.Text = isFa ? "حالت: قرص شناور" : "Style: Pill";
            _prefStyleLbl.Foreground = Theme.TextPrimary;
            _prefStyleBtn.SetColors(onBg, Theme.SurfaceHover, onBorder);

            _prefHoverLbl.Text = isFa ? "بازشدن با هاور" : "Hover Expand";
            _prefHoverLbl.Foreground = _settings.HoverExpand ? Theme.TextPrimary : Theme.TextSecondary;
            _prefHoverBtn.SetColors(_settings.HoverExpand ? onBg : Theme.Surface, Theme.SurfaceHover, _settings.HoverExpand ? onBorder : Theme.BorderHairline);

            _prefAutoLbl.Text = isFa ? "شروع با ویندوز" : "Auto-Start";
            _prefAutoLbl.Foreground = _settings.AutoLaunch ? Theme.TextPrimary : Theme.TextSecondary;
            _prefAutoBtn.SetColors(_settings.AutoLaunch ? onBg : Theme.Surface, Theme.SurfaceHover, _settings.AutoLaunch ? onBorder : Theme.BorderHairline);

            _prefLangLbl.Text = isFa ? "EN" : "فارسی";
            _prefLangLbl.Foreground = Theme.TextPrimary;

            _prefQuitLbl.Text = isFa ? "خروج" : "Quit";
        }

        private void ApplyAccentColor(Color c)
        {
            _accentColor = c;
            _accentBrush = Theme.Freeze(c);
            _seekSlider.SetFillBrush(_accentBrush);
            _audioMasterSlider.SetFillBrush(_accentBrush);
            _pomoArcPath.Stroke = _accentBrush;
            _compactTimerDot.Fill = _accentBrush;
            _cpuPoly.Stroke = _accentBrush;
            if (!_pomoRunning) _pomoStartBtn.SetColors(_accentBrush, _accentBrush, null);
            if (_tasksTabView != null) _tasksTabView.SetAccent(c, _accentBrush);
            UpdatePinVisual();
            UpdateSettingsChips();
        }

        // =====================================================================
        // DATA UPDATES
        // =====================================================================
        private void ApplyMediaSnapshot(MediaSnapshot snap)
        {
            _mediaSnap = snap;
            bool isFa = _settings.Lang == "fa";
            MediaSessionInfo active = snap.Active;

            if (!_expanded)
            {
                double desiredW = TargetCompactWidth();
                double desiredH = TargetCompactHeight();
                if (Math.Abs(_shell.Width - desiredW) > 1.0)
                {
                    _shell.BeginAnimation(WidthProperty, new DoubleAnimation(desiredW, TimeSpan.FromMilliseconds(240)) {
                        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                    });
                }
                if (Math.Abs(_shell.Height - desiredH) > 1.0)
                {
                    _shell.BeginAnimation(HeightProperty, new DoubleAnimation(desiredH, TimeSpan.FromMilliseconds(240)) {
                        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                    });
                }
            }

            if (active == null)
            {
                _mediaEmptyBox.Visibility = Visibility.Visible;
                _mediaActiveGrid.Visibility = Visibility.Collapsed;
                if (_lastTrackKey != null)
                {
                    _lastTrackKey = null;
                    _currentArt = null;
                    ApplyAccentColor(Theme.DefaultAccentColor);
                }
                UpdateCompactPill();
                return;
            }

            _mediaEmptyBox.Visibility = Visibility.Collapsed;
            _mediaActiveGrid.Visibility = Visibility.Visible;

            bool isPlaying = active.Status == "Playing";

            if (active.TrackKey != _lastTrackKey)
            {
                _lastTrackKey = active.TrackKey;
                _currentArt = JalaliHelper.BytesToBitmapImage(active.ThumbnailBytes);

                if (_currentArt != null)
                {
                    ImageBrush ib = new ImageBrush(_currentArt) { Stretch = Stretch.UniformToFill };
                    _artFrame.Child = null;
                    _artFrame.Background = ib;
                    _compactArtBox.Child = null;
                    _compactArtBox.Background = ib;
                }
                else
                {
                    _artFrame.Background = Theme.Surface;
                    _artFrame.Child = Icons.Make(Icons.Music, 28, _accentBrush, false);
                    _compactArtBox.Background = Theme.SurfaceHover;
                    _compactArtBox.Child = Icons.Make(Icons.Music, 9, _accentBrush, false);
                }
            }

            // Multi-session chips
            string idsKey = active.Id + "|";
            for (int i = 0; i < snap.Sessions.Count; i++) idsKey += snap.Sessions[i].Id + ":" + snap.Sessions[i].Status + ",";
            if (idsKey != _lastSessionIdsKey)
            {
                _lastSessionIdsKey = idsKey;
                _sessionChipsPanel.Children.Clear();
                if (snap.Sessions.Count > 1)
                {
                    _sessionChipsPanel.Visibility = Visibility.Visible;
                    for (int i = 0; i < snap.Sessions.Count; i++)
                    {
                        MediaSessionInfo s = snap.Sessions[i];
                        bool sel = s.Id == active.Id;
                        StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(9, 0, 9, 0) };
                        if (s.Status == "Playing")
                        {
                            sp.Children.Add(new Ellipse { Width = 6, Height = 6, Fill = _accentBrush, Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center });
                        }
                        sp.Children.Add(new TextBlock { Text = s.AppName, FontSize = 11, FontWeight = sel ? FontWeights.SemiBold : FontWeights.Medium, Foreground = sel ? Theme.TextPrimary : Theme.TextSecondary });
                        NotchButton chip = new NotchButton(sp, 0, 24, 8, sel ? Theme.SurfaceHover : Theme.Surface, Theme.SurfaceHover, sel ? Theme.BorderStrong : Theme.BorderHairline);
                        chip.Margin = new Thickness(0, 0, 6, 0);
                        string sid = s.Id;
                        chip.Clicked += delegate { ThreadPool.QueueUserWorkItem(delegate { _mediaSvc.SelectSession(sid); _pollWake.Set(); }); };
                        _sessionChipsPanel.Children.Add(chip);
                    }
                }
                else
                {
                    _sessionChipsPanel.Visibility = Visibility.Collapsed;
                }
            }

            _mediaAppLabel.Text = active.AppName;
            string title = string.IsNullOrEmpty(active.Title) ? active.AppName : active.Title;
            _mediaTitleText.Text = title;
            _mediaTitleText.FlowDirection = StartsWithRtl(title) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

            string sub = !string.IsNullOrEmpty(active.Artist) ? active.Artist
                : (!string.IsNullOrEmpty(active.Album) ? active.Album
                : (isPlaying ? (isFa ? "در حال پخش" : "Now Playing") : (isFa ? "متوقف شده" : "Paused")));
            _mediaArtistText.Text = sub;
            _mediaArtistText.FlowDirection = StartsWithRtl(sub) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

            _prevBtn.SetEnabled(active.CanPrev);
            _nextBtn.SetEnabled(active.CanNext);
            if (!_lastIsPlaying.HasValue || _lastIsPlaying.Value != isPlaying)
            {
                _lastIsPlaying = isPlaying;
                System.Windows.Shapes.Path pIcon = Icons.Make(isPlaying ? Icons.Pause : Icons.Play, 18, Theme.Obsidian, false);
                pIcon.IsHitTestVisible = false;
                _playPauseBtn.Child = pIcon;
            }
            _seekSlider.SetEnabled(active.CanSeek && active.DurationMs > 0);
            _seekDurText.Text = active.DurationMs > 0 ? JalaliHelper.FormatMs(active.DurationMs, isFa) : "--:--";

            UpdateMediaTimeline();
            UpdateCompactPill();
        }

        private void UpdateMediaTimeline()
        {
            if (_mediaSnap == null || _mediaSnap.Active == null || _seekSlider.IsDragging) return;
            MediaSessionInfo a = _mediaSnap.Active;
            long pos = a.PositionMs;
            if (a.Status == "Playing")
            {
                long elapsed = Math.Max(0, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - a.LastUpdatedMs);
                pos += elapsed;
                if (a.DurationMs > 0 && pos > a.DurationMs) pos = a.DurationMs;
            }
            _seekPosText.Text = JalaliHelper.FormatMs(pos, _settings.Lang == "fa");
            if (a.DurationMs > 0) _seekSlider.SetValue((double)pos / a.DurationMs);
            else _seekSlider.SetValue(0);
        }

        private void ApplyAudioSnapshot(AudioSnapshot snap)
        {
            _audioSnap = snap;
            bool isFa = _settings.Lang == "fa";
            int vol = snap.MasterMuted ? 0 : snap.MasterVolume;
            string pctStr = isFa ? JalaliHelper.ToFaDigits(vol.ToString()) + "٪" : vol + "%";

            _quickVolPct.Text = pctStr;
            _quickVolSlider.SetValue(vol / 100.0);
            _quickVolSlider.SetFillBrush(snap.MasterMuted ? Theme.TextMuted : Theme.TextPrimary);

            _audioDeviceLabel.Text = snap.DeviceName;
            _audioMasterPct.Text = pctStr;
            _audioMasterSlider.SetValue(vol / 100.0);
            _audioMasterSlider.SetPeak(snap.MasterMuted ? 0 : snap.MasterPeak);
            _audioMasterSlider.SetFillBrush(snap.MasterMuted ? Theme.TextMuted : _accentBrush);

            if (!_lastMasterMuted.HasValue || _lastMasterMuted.Value != snap.MasterMuted)
            {
                _lastMasterMuted = snap.MasterMuted;
                System.Windows.Shapes.Path qm = Icons.Make(snap.MasterMuted ? Icons.VolumeMuted : Icons.VolumeOn, 15, snap.MasterMuted ? Theme.DangerText : Theme.TextPrimary, true);
                qm.IsHitTestVisible = false;
                _quickMuteBtn.Child = qm;
                System.Windows.Shapes.Path am = Icons.Make(snap.MasterMuted ? Icons.VolumeMuted : Icons.VolumeOn, 15, snap.MasterMuted ? Theme.DangerText : Theme.TextPrimary, true);
                am.IsHitTestVisible = false;
                _audioMasterMuteBtn.Child = am;
            }

            _audioAppsCountLabel.Text = isFa
                ? JalaliHelper.ToFaDigits(snap.Sessions.Count.ToString()) + " برنامه"
                : snap.Sessions.Count + " apps";

            if (snap.Sessions.Count == 0)
            {
                _audioAppsPanel.Children.Clear();
                _appRows.Clear();
                _lastAudioPidsKey = "";
                _audioEmptyText.Visibility = Visibility.Visible;
                return;
            }

            _audioEmptyText.Visibility = Visibility.Collapsed;
            string pidsKey = "";
            for (int i = 0; i < snap.Sessions.Count; i++) pidsKey += snap.Sessions[i].Pid + ",";

            if (pidsKey != _lastAudioPidsKey)
            {
                _lastAudioPidsKey = pidsKey;
                _audioAppsPanel.Children.Clear();
                _appRows.Clear();
                for (int i = 0; i < snap.Sessions.Count; i++)
                {
                    AudioAppInfo app = snap.Sessions[i];
                    AppMixerRow row = CreateAppMixerRow(app);
                    _appRows[app.Pid] = row;
                    _audioAppsPanel.Children.Add(row.Root);
                }
            }

            for (int i = 0; i < snap.Sessions.Count; i++)
            {
                AudioAppInfo app = snap.Sessions[i];
                if (!_appRows.ContainsKey(app.Pid)) continue;
                AppMixerRow row = _appRows[app.Pid];
                int av = app.Muted ? 0 : app.Volume;
                row.Dot.Fill = (app.Active && !app.Muted) ? _accentBrush : Theme.Freeze(Color.FromArgb(55, 255, 255, 255));
                row.NameText.Text = app.Name;
                row.Slider.SetValue(av / 100.0);
                row.Slider.SetPeak(app.Muted ? 0 : app.Peak);
                row.Slider.SetFillBrush(app.Muted ? Theme.TextMuted : Theme.TextPrimary);
                row.PctText.Text = isFa ? JalaliHelper.ToFaDigits(av.ToString()) + "٪" : av + "%";
                if (row.LastMuted != app.Muted)
                {
                    row.LastMuted = app.Muted;
                    row.MuteBtn.Child = Icons.Make(app.Muted ? Icons.VolumeMuted : Icons.VolumeOn, 13, app.Muted ? Theme.DangerText : Theme.TextPrimary, true);
                }
            }
        }

        private AppMixerRow CreateAppMixerRow(AudioAppInfo app)
        {
            int pid = app.Pid;
            Border card = new Border {
                Background = Theme.Freeze(Color.FromArgb(10, 255, 255, 255)),
                BorderBrush = Theme.Freeze(Color.FromArgb(18, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(0, 0, 0, 6)
            };

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel info = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Ellipse dot = new Ellipse { Width = 6, Height = 6, Fill = Theme.TextMuted, Margin = new Thickness(0, 0, 8, 0) };
            TextBlock name = new TextBlock { Text = app.Name, FontSize = 12, FontWeight = FontWeights.Medium, Foreground = Theme.TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 210 };
            info.Children.Add(dot);
            info.Children.Add(name);
            Grid.SetColumn(info, 0);
            g.Children.Add(info);

            Grid ctls = new Grid { Width = 228, FlowDirection = FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Center };
            ctls.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ctls.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            ctls.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            NotchButton muteBtn = new NotchButton(Icons.Make(app.Muted ? Icons.VolumeMuted : Icons.VolumeOn, 13, app.Muted ? Theme.DangerText : Theme.TextPrimary, true), 26, 26, 8, Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            muteBtn.Clicked += delegate { ThreadPool.QueueUserWorkItem(delegate { _audioSvc.ToggleAppMute(pid); }); };

            NotchSlider slider = new NotchSlider(6, Theme.TextPrimary);
            slider.Margin = new Thickness(8, 0, 8, 0);
            TextBlock pct = new TextBlock { Text = "100%", FontSize = 11, Foreground = Theme.TextSecondary, MinWidth = 34, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };

            slider.ValueChanged += delegate(double r) {
                int v = (int)Math.Round(r * 100.0);
                pct.Text = _settings.Lang == "fa" ? JalaliHelper.ToFaDigits(v.ToString()) + "٪" : v + "%";
                ThreadPool.QueueUserWorkItem(delegate { _audioSvc.SetAppVolume(pid, v); });
            };

            Grid.SetColumn(muteBtn, 0);
            Grid.SetColumn(slider, 1);
            Grid.SetColumn(pct, 2);
            ctls.Children.Add(muteBtn);
            ctls.Children.Add(slider);
            ctls.Children.Add(pct);
            Grid.SetColumn(ctls, 1);
            g.Children.Add(ctls);

            card.Child = g;
            return new AppMixerRow { Root = card, Dot = dot, NameText = name, MuteBtn = muteBtn, Slider = slider, PctText = pct, LastMuted = app.Muted };
        }

        private void ApplySystemSnapshot(SystemSnapshot snap)
        {
            _sysSnap = snap;
            bool isFa = _settings.Lang == "fa";

            _cpuHistory.Add(snap.CpuPercent);
            if (_cpuHistory.Count > MAX_HIST) _cpuHistory.RemoveAt(0);
            _ramHistory.Add(snap.RamPercent);
            if (_ramHistory.Count > MAX_HIST) _ramHistory.RemoveAt(0);
            _netHistory.Add(snap.NetDownBps);
            if (_netHistory.Count > MAX_HIST) _netHistory.RemoveAt(0);

            int cpu = (int)Math.Round(snap.CpuPercent);
            _sysCpuVal.Text = isFa ? JalaliHelper.ToFaDigits(cpu.ToString()) + "٪" : cpu + "%";
            _sysRamVal.Text = isFa ? JalaliHelper.ToFaDigits(snap.RamPercent.ToString()) + "٪" : snap.RamPercent + "%";
            _sysRamSub.Text = snap.RamUsedGb.ToString("0.0", CultureInfo.InvariantCulture) + " / " + snap.RamTotalGb.ToString("0.0", CultureInfo.InvariantCulture) + " GB";

            UpdatePolyline(_cpuPoly, _cpuHistory, 270, 62, 100);
            UpdatePolyline(_ramPoly, _ramHistory, 270, 62, 100);

            _sysNetDown.Text = "↓ " + JalaliHelper.FormatSpeed(snap.NetDownBps, isFa);
            _sysNetUp.Text = "↑ " + JalaliHelper.FormatSpeed(snap.NetUpBps, isFa);
            double netPeak = 64 * 1024;
            for (int i = 0; i < _netHistory.Count; i++) if (_netHistory[i] > netPeak) netPeak = _netHistory[i];
            UpdatePolyline(_netPoly, _netHistory, 185, 32, netPeak);

            if (snap.HasBattery)
            {
                _sysPowerTitle.Text = isFa ? JalaliHelper.ToFaDigits(snap.BatteryPercent.ToString()) + "٪" : snap.BatteryPercent + "%";
                _sysPowerSub.Text = snap.IsCharging ? (isFa ? "در حال شارژ" : "Charging")
                    : (snap.AcOnline ? (isFa ? "متصل به برق" : "Plugged in") : (isFa ? "روی باتری" : "On battery"));
            }
            else
            {
                _sysPowerTitle.Text = isFa ? "برق مستقیم (AC)" : "AC Power";
                _sysPowerSub.Text = isFa ? "سیستم دسکتاپ" : "Desktop PC";
            }

            UpdateCompactPill();
        }

        private static void UpdatePolyline(Polyline poly, List<double> values, double w, double h, double maxVal)
        {
            PointCollection pts = new PointCollection();
            if (values.Count == 0) { poly.Points = pts; return; }
            double safeMax = Math.Max(maxVal, 1.0);
            double step = values.Count > 1 ? w / (values.Count - 1) : w;
            for (int i = 0; i < values.Count; i++)
            {
                double v = Math.Max(0, Math.Min(safeMax, values[i]));
                double x = i * step;
                double y = h - (v / safeMax) * (h - 4) - 2;
                pts.Add(new Point(x, y));
            }
            poly.Points = pts;
        }

        // =====================================================================
        // CLOCK, JALALI CALENDAR & POMODORO LOGIC
        // =====================================================================
        private int _lastSecond = -1;
        private int _lastDay = -1;

        private void OnUiTick(object sender, EventArgs e)
        {
            UpdateMediaTimeline();

            DateTime now = DateTime.Now;
            if (now.Second != _lastSecond)
            {
                _lastSecond = now.Second;
                UpdateClockAndCalendar();

                if (_pomoRunning)
                {
                    if (_pomoRemainSec <= 1)
                    {
                        _pomoRemainSec = 0;
                        _pomoRunning = false;
                        bool wasTaskBox = !string.IsNullOrEmpty(_activeTimeboxId);
                        if (_pomoMode == 0 || wasTaskBox) _pomoDoneCount++;
                        _activeTimeboxId = null;
                        _activeTimeboxTitle = null;
                        if (_tasksTabView != null) _tasksTabView.SetActiveTimeboxId(null);
                        SoundChime.PlayGentleChime();
                        SetExpanded(true);
                        SwitchTab(wasTaskBox ? 3 : 2);
                    }
                    else
                    {
                        _pomoRemainSec--;
                    }
                    UpdatePomodoroVisual();
                    UpdateCompactPill();
                }
            }
        }

        private void OnVizTick(object sender, EventArgs e)
        {
            double peak;
            _spectrumSvc.CopyBars(_specBuf, out peak);
            bool playing = (_mediaSnap != null && _mediaSnap.Active != null && _mediaSnap.Active.Status == "Playing") || peak > 0.012;
            bool paused = _settings.VisualizerPaused;

            if (!playing || paused)
            {
                if (_vizSettledSilent) return;
                _vizSettledSilent = true;
            }
            else
            {
                _vizSettledSilent = false;
            }

            if (!_expanded && _compactVizPanel.Visibility == Visibility.Visible)
            {
                for (int i = 0; i < 5; i++)
                {
                    double raw = paused ? 0.18 : (playing ? Math.Max(0.16, Math.Min(1.0, _specBuf[CompactBarIdx[i]])) : 0.14);
                    _compactVizBars[i].Height = Math.Max(2.5, raw * 12.0);
                    _compactVizBars[i].Background = (playing && !paused) ? _accentBrush : Theme.TextMuted;
                }
            }
            else if (_expanded && _activeTab == 0 && _mediaActiveGrid.Visibility == Visibility.Visible)
            {
                for (int i = 0; i < 24; i++)
                {
                    double raw = paused ? 0.16 : (playing ? Math.Max(0.12, Math.Min(1.0, _specBuf[i])) : 0.1);
                    _fullVizBars[i].Height = Math.Max(3, raw * 22.0);
                    _fullVizBars[i].Background = (playing && !paused) ? _accentBrush : Theme.TextMuted;
                    _fullVizBars[i].Opacity = (playing && !paused) ? (0.62 + raw * 0.38) : 0.42;
                }
            }
        }

        private void UpdateClockAndCalendar()
        {
            DateTime now = DateTime.Now;
            bool isFa = _settings.Lang == "fa";
            string hms = now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            _clockBigText.Text = isFa ? JalaliHelper.ToFaDigits(hms) : hms;
            _jalaliFullText.Text = JalaliHelper.FormatJalaliFull(now);
            _gregFullText.Text = JalaliHelper.FormatGregorianCompact(now);

            if (now.Day != _lastDay)
            {
                _lastDay = now.Day;
                RebuildCalendarGrid();
            }
            UpdateCompactPill();
        }

        private void ShiftCalendarMonth(int delta)
        {
            _calMonth += delta;
            if (_calMonth > 12) { _calMonth = 1; _calYear++; }
            else if (_calMonth < 1) { _calMonth = 12; _calYear--; }
            RebuildCalendarGrid();
        }

        private void RebuildCalendarGrid()
        {
            int ty, tm, td;
            JalaliHelper.GetJalali(DateTime.Now, out ty, out tm, out td);
            _calMonthTitle.Text = JalaliHelper.PersianMonths[_calMonth - 1] + " " + JalaliHelper.ToFaDigits(_calYear.ToString());
            _calTodayBtn.Visibility = (_calYear == ty && _calMonth == tm) ? Visibility.Collapsed : Visibility.Visible;

            _calDaysGrid.Children.Clear();
            List<JalaliCell> cells = JalaliHelper.BuildMonthGrid(_calYear, _calMonth, DateTime.Now);
            for (int i = 0; i < cells.Count && i < 42; i++)
            {
                JalaliCell cell = cells[i];
                if (cell.Day == 0) continue;
                int r = i / 7;
                int c = i % 7;

                Border b = new Border {
                    CornerRadius = new CornerRadius(6),
                    Background = cell.IsToday ? _accentBrush : Brushes.Transparent,
                    Margin = new Thickness(1)
                };
                TextBlock tb = new TextBlock {
                    Text = JalaliHelper.ToFaDigits(cell.Day.ToString()),
                    FontSize = 10.5,
                    FontWeight = cell.IsToday ? FontWeights.Bold : FontWeights.Normal,
                    Foreground = cell.IsToday ? Theme.Obsidian : (cell.IsFriday ? Theme.FridayText : Theme.TextPrimary),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                b.Child = tb;
                Grid.SetRow(b, r);
                Grid.SetColumn(b, c);
                _calDaysGrid.Children.Add(b);
            }
        }

        private void StartTaskTimebox(TodoItem item)
        {
            if (item == null) return;
            // Clicking play on already-running task toggles pause
            if (_activeTimeboxId == item.Id && _pomoRunning)
            {
                _pomoRunning = false;
                UpdatePomodoroVisual();
                UpdateCompactPill();
                return;
            }
            int mins = item.TimeBoxMinutes > 0 ? item.TimeBoxMinutes : 25;
            _activeTimeboxId = item.Id;
            _activeTimeboxTitle = item.Title;
            _pomoMode = 3;
            _customMins = mins;
            _pomoTotalSec = mins * 60;
            _pomoRemainSec = _pomoTotalSec;
            _pomoRunning = true;
            if (_tasksTabView != null) _tasksTabView.SetActiveTimeboxId(item.Id);
            UpdatePomodoroVisual();
            UpdateCompactPill();
            SwitchTab(2);
        }

        private void SelectPomodoroMode(int mode)
        {
            _pomoMode = mode;
            _activeTimeboxId = null;
            _activeTimeboxTitle = null;
            if (_tasksTabView != null) _tasksTabView.SetActiveTimeboxId(null);
            int mins = mode == 0 ? 25 : (mode == 1 ? 5 : (mode == 2 ? 15 : _customMins));
            _pomoTotalSec = mins * 60;
            _pomoRemainSec = _pomoTotalSec;
            _pomoRunning = false;
            UpdatePomodoroVisual();
            UpdateCompactPill();
        }

        private void ChangeCustomMinutes(int delta)
        {
            _customMins = Math.Max(1, Math.Min(120, _customMins + delta));
            if (_pomoMode == 3)
            {
                _pomoTotalSec = _customMins * 60;
                _pomoRemainSec = _pomoTotalSec;
                _pomoRunning = false;
            }
            UpdatePomodoroVisual();
        }

        private void TogglePomodoro()
        {
            if (_pomoRemainSec <= 0) _pomoRemainSec = _pomoTotalSec;
            _pomoRunning = !_pomoRunning;
            UpdatePomodoroVisual();
            UpdateCompactPill();
        }

        private void ResetPomodoro()
        {
            _pomoRunning = false;
            _pomoRemainSec = _pomoTotalSec;
            _activeTimeboxId = null;
            _activeTimeboxTitle = null;
            if (_tasksTabView != null) _tasksTabView.SetActiveTimeboxId(null);
            UpdatePomodoroVisual();
            UpdateCompactPill();
        }

        private void UpdatePomodoroVisual()
        {
            bool isFa = _settings.Lang == "fa";
            for (int i = 0; i < 4; i++)
            {
                bool active = (i == _pomoMode);
                _pomoModeBtns[i].SetColors(active ? Theme.SurfaceHover : Brushes.Transparent, Theme.SurfaceHover, null);
                _pomoModeLabels[i].Foreground = active ? Theme.TextPrimary : Theme.TextSecondary;
                _pomoModeLabels[i].FontWeight = active ? FontWeights.SemiBold : FontWeights.Medium;
            }

            _pomoCountdownText.Text = JalaliHelper.FormatCountdown(_pomoRemainSec, isFa);
            string[] modeNamesFa = new string[] { "تمرکز", "استراحت", "طولانی", "دلخواه" };
            string[] modeNamesEn = new string[] { "Focus", "Short", "Long", "Custom" };
            if (!string.IsNullOrEmpty(_activeTimeboxTitle))
            {
                string shortTask = _activeTimeboxTitle.Length > 14 ? _activeTimeboxTitle.Substring(0, 13) + "…" : _activeTimeboxTitle;
                _pomoSubText.Text = shortTask;
            }
            else
            {
                _pomoSubText.Text = _pomoDoneCount > 0
                    ? (isFa ? JalaliHelper.ToFaDigits(_pomoDoneCount.ToString()) + " دوره" : _pomoDoneCount + " done")
                    : (isFa ? modeNamesFa[_pomoMode] : modeNamesEn[_pomoMode]);
            }

            _pomoCustomRow.Visibility = (_pomoMode == 3 && !_pomoRunning) ? Visibility.Visible : Visibility.Collapsed;
            _pomoCustomValText.Text = isFa ? JalaliHelper.ToFaDigits(_customMins.ToString()) + " دقیقه" : _customMins + " min";

            _pomoStartLabel.Text = _pomoRunning ? (isFa ? "توقف" : "Pause") : (isFa ? "شروع" : "Start");
            _pomoStartLabel.Foreground = _pomoRunning ? Theme.TextPrimary : Theme.Obsidian;
            _pomoStartIcon.Data = Geometry.Parse(_pomoRunning ? Icons.Pause : Icons.Play);
            _pomoStartIcon.Fill = _pomoRunning ? Theme.TextPrimary : Theme.Obsidian;
            _pomoStartBtn.SetColors(_pomoRunning ? Theme.SurfaceHover : _accentBrush, _pomoRunning ? Theme.BorderStrong : _accentBrush, null);

            // Draw circular progress arc
            double progress = _pomoTotalSec > 0 ? Math.Max(0, Math.Min(1.0, 1.0 - (double)_pomoRemainSec / _pomoTotalSec)) : 0;
            _pomoArcPath.Data = BuildArcGeometry(48, 48, 43, progress);
        }

        private static Geometry BuildArcGeometry(double cx, double cy, double r, double progress)
        {
            if (progress <= 0.001) return Geometry.Empty;
            if (progress >= 0.999) progress = 0.999;
            double angle = progress * 360.0;
            double rad = (angle - 90.0) * Math.PI / 180.0;
            Point start = new Point(cx, cy - r);
            Point end = new Point(cx + r * Math.Cos(rad), cy + r * Math.Sin(rad));
            bool largeArc = angle > 180.0;

            PathFigure fig = new PathFigure { StartPoint = start, IsClosed = false };
            fig.Segments.Add(new ArcSegment(end, new System.Windows.Size(r, r), 0, largeArc, SweepDirection.Clockwise, true));
            PathGeometry geo = new PathGeometry();
            geo.Figures.Add(fig);
            return geo;
        }

        private void UpdateCompactPill()
        {
            if (_settings.Style == "peek")
            {
                _compactView.Visibility = Visibility.Collapsed;
                return;
            }
            if (!_expanded) _compactView.Visibility = Visibility.Visible;

            bool isFa = _settings.Lang == "fa";
            MediaSessionInfo m = _mediaSnap != null ? _mediaSnap.Active : null;
            bool isPlaying = m != null && m.Status == "Playing";
            bool timerActive = _pomoRunning;

            string hm = DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture);
            string timeStr = isFa ? JalaliHelper.ToFaDigits(hm) : hm;
            string timerStr = JalaliHelper.FormatCountdown(_pomoRemainSec, isFa);

            // Start slot: Mini art ONLY while actively playing, otherwise crisp clock
            _compactArtBox.Visibility = isPlaying ? Visibility.Visible : Visibility.Collapsed;
            _compactClockLeft.Visibility = isPlaying ? Visibility.Collapsed : Visibility.Visible;
            if (_compactClockLeft.Text != timeStr) _compactClockLeft.Text = timeStr;

            // Center slot: Short title ONLY when actively playing, timer chip when running, else sleek micro dash
            if (isPlaying && m != null)
            {
                _compactIdleDash.Visibility = Visibility.Collapsed;
                _compactTimerChip.Visibility = Visibility.Collapsed;
                _compactTitleText.Visibility = Visibility.Visible;
                string t = string.IsNullOrEmpty(m.Title) ? m.AppName : m.Title;
                if (_compactTitleText.Text != t) _compactTitleText.Text = t;
                _compactTitleText.Foreground = Theme.TextPrimary;
                _compactTitleText.FlowDirection = StartsWithRtl(t) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            }
            else if (timerActive)
            {
                _compactIdleDash.Visibility = Visibility.Collapsed;
                _compactTitleText.Visibility = Visibility.Collapsed;
                _compactTimerChip.Visibility = Visibility.Visible;
                if (_compactTimerText.Text != timerStr) _compactTimerText.Text = timerStr;
            }
            else
            {
                _compactTitleText.Visibility = Visibility.Collapsed;
                _compactTimerChip.Visibility = Visibility.Collapsed;
                _compactIdleDash.Visibility = Visibility.Visible;
            }

            // End slot: Live 5-bar visualizer while playing, timer if playing+timer, else compact CPU%
            if (isPlaying)
            {
                _compactVizPanel.Visibility = Visibility.Visible;
                _compactRightStat.Visibility = Visibility.Collapsed;
            }
            else
            {
                _compactVizPanel.Visibility = Visibility.Collapsed;
                _compactRightStat.Visibility = Visibility.Visible;
                string rightTxt;
                if (_sysSnap != null)
                {
                    int cpu = (int)Math.Round(_sysSnap.CpuPercent);
                    rightTxt = isFa ? JalaliHelper.ToFaDigits(cpu.ToString()) + "٪" : cpu + "%";
                    _compactRightStat.Foreground = Theme.TextSecondary;
                }
                else
                {
                    rightTxt = "•";
                    _compactRightStat.Foreground = Theme.TextMuted;
                }
                if (_compactRightStat.Text != rightTxt) _compactRightStat.Text = rightTxt;
            }
        }

        private static bool StartsWithRtl(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if ((c >= 0x0590 && c <= 0x08FF) || (c >= 0xFB50 && c <= 0xFDFF) || (c >= 0xFE70 && c <= 0xFEFF))
                    return true;
                if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z'))
                    return false;
            }
            return false;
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
                    using (System.Drawing.Pen pen = new System.Drawing.Pen(System.Drawing.Color.FromArgb(220, 45, 130, 142), 1.5f))
                        g.DrawPath(pen, path);
                }
                using (SolidBrush dot = new SolidBrush(System.Drawing.Color.FromArgb(255, 31, 181, 202)))
                    g.FillEllipse(dot, 20, 13, 6, 6);

                IntPtr hIcon = bmp.GetHicon();
                System.Drawing.Icon clone = (System.Drawing.Icon)System.Drawing.Icon.FromHandle(hIcon).Clone();
                DestroyIcon(hIcon);
                return clone;
            }
        }

        private void SetupTray()
        {
            _tray = new System.Windows.Forms.NotifyIcon();
            _tray.Icon = CreateTrayIcon();
            _tray.Text = "Notch: Windows Dynamic Island";
            _tray.Visible = true;
            _tray.MouseClick += delegate(object s, System.Windows.Forms.MouseEventArgs ev) {
                if (ev.Button == System.Windows.Forms.MouseButtons.Left)
                {
                    Dispatcher.BeginInvoke(new Action(delegate {
                        if (!IsVisible) { PositionTopCenter(); Show(); }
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
            System.Windows.Forms.ContextMenuStrip menu = new System.Windows.Forms.ContextMenuStrip();

            menu.Items.Add(isFa ? "باز / بسته کردن ناتچ (Alt+Space)" : "Toggle Notch (Alt+Space)", null, delegate {
                Dispatcher.BeginInvoke(new Action(delegate {
                    if (!IsVisible) { PositionTopCenter(); Show(); }
                    SetExpanded(!_expanded);
                }));
            });

            menu.Items.Add(isFa ? "نمایش / مخفی کردن" : "Show / Hide", null, delegate {
                Dispatcher.BeginInvoke(new Action(delegate {
                    if (IsVisible) Hide();
                    else { PositionTopCenter(); Show(); }
                }));
            });

            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());

            System.Windows.Forms.ToolStripMenuItem pinItem = new System.Windows.Forms.ToolStripMenuItem(isFa ? "پین در حالت باز" : "Pin Expanded");
            pinItem.Checked = _settings.Pinned;
            pinItem.Click += delegate {
                Dispatcher.BeginInvoke(new Action(delegate {
                    _settings.Pinned = !_settings.Pinned;
                    _settings.Save();
                    if (_settings.Pinned) SetExpanded(true);
                    UpdatePinVisual();
                    RebuildTrayMenu();
                }));
            };
            menu.Items.Add(pinItem);

            System.Windows.Forms.ToolStripMenuItem edgeItem = new System.Windows.Forms.ToolStripMenuItem(isFa ? "حالت ناتچ باریک بالا (پیشنهادی)" : "Slim Top Notch (Recommended)");
            edgeItem.Checked = _settings.Style == "edge";
            edgeItem.Click += delegate {
                Dispatcher.BeginInvoke(new Action(delegate {
                    _settings.Style = "edge"; _settings.Save(); ApplyStyleAndDirection(); RebuildTrayMenu();
                }));
            };
            menu.Items.Add(edgeItem);

            System.Windows.Forms.ToolStripMenuItem peekItem = new System.Windows.Forms.ToolStripMenuItem(isFa ? "حالت مخفی هوشمند (خط باریک ۶ پیکسل)" : "Auto-Hide Peek Lip (6px)");
            peekItem.Checked = _settings.Style == "peek";
            peekItem.Click += delegate {
                Dispatcher.BeginInvoke(new Action(delegate {
                    _settings.Style = "peek"; _settings.Save(); ApplyStyleAndDirection(); RebuildTrayMenu();
                }));
            };
            menu.Items.Add(peekItem);

            System.Windows.Forms.ToolStripMenuItem pillItem = new System.Windows.Forms.ToolStripMenuItem(isFa ? "حالت قرص شناور کوچک" : "Slim Floating Pill");
            pillItem.Checked = _settings.Style == "pill";
            pillItem.Click += delegate {
                Dispatcher.BeginInvoke(new Action(delegate {
                    _settings.Style = "pill"; _settings.Save(); ApplyStyleAndDirection(); RebuildTrayMenu();
                }));
            };
            menu.Items.Add(pillItem);

            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());

            System.Windows.Forms.ToolStripMenuItem autoItem = new System.Windows.Forms.ToolStripMenuItem(isFa ? "اجرای خودکار با ویندوز" : "Launch on Windows Startup");
            autoItem.Checked = _settings.AutoLaunch;
            autoItem.Click += delegate {
                Dispatcher.BeginInvoke(new Action(delegate {
                    _settings.AutoLaunch = !_settings.AutoLaunch; _settings.Save(); UpdateSettingsChips(); RebuildTrayMenu();
                }));
            };
            menu.Items.Add(autoItem);

            menu.Items.Add(isFa ? "زبان: فارسی / English" : "Language: فارسی / English", null, delegate {
                Dispatcher.BeginInvoke(new Action(delegate {
                    _settings.Lang = (_settings.Lang == "fa") ? "en" : "fa"; _settings.Save(); ApplyStyleAndDirection(); RebuildTrayMenu();
                }));
            });

            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());

            menu.Items.Add(isFa ? "خروج از ناتچ" : "Quit Notch", null, delegate {
                Dispatcher.BeginInvoke(new Action(delegate {
                    Close();
                    Application.Current.Shutdown();
                }));
            });

            _tray.ContextMenuStrip = menu;
        }
    }
}
