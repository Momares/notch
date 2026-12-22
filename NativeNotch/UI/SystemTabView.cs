using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using NativeNotch.Services;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using Orientation = System.Windows.Controls.Orientation;
using Point = System.Windows.Point;

namespace NativeNotch.UI
{
    public class SystemTabView : Grid
    {
        public event Action SettingsChanged;
        public event Action HotkeysChanged;
        public event Action QuitRequested;
        public event Action InputFocused;
        public event Action<string> ApplyUpdateRequested;

        private readonly AppSettings _settings;
        private readonly UpdateService _updateSvc;
        private bool _isFa = true;
        private int _subPage = 0; // 0=Monitor, 1=Personalize+Notif, 2=Updates
        private SystemSnapshot _lastSnap = null;
        private UpdateCheckResult _lastUpdateResult = null;
        private bool _checkingUpdate = false;
        private bool _downloadingUpdate = false;

        private readonly List<double> _cpuHistory = new List<double>();
        private readonly List<double> _ramHistory = new List<double>();
        private readonly List<double> _netHistory = new List<double>();
        private const int MAX_HIST = 42;

        // Top sub-bar
        private readonly NotchButton[] _subBtns = new NotchButton[3];
        private readonly TextBlock[] _subLbls = new TextBlock[3];
        private readonly NotchButton _quitBtn;
        private readonly TextBlock _quitLbl;

        private readonly Grid _monitorPage;
        private readonly ScrollViewer _customScroll;
        private readonly Grid _updatePage;

        // Monitor UI
        private readonly Border _chartCard;
        private readonly Border _cpuSwatch;
        private readonly TextBlock _cpuVal;
        private readonly TextBlock _ramVal;
        private readonly TextBlock _ramSub;
        private readonly Polyline _cpuPoly;
        private readonly Polyline _ramPoly;
        private readonly Border _netCard;
        private readonly TextBlock _netDown;
        private readonly TextBlock _netUp;
        private readonly Polyline _netPoly;
        private readonly Border _pwrCard;
        private readonly System.Windows.Shapes.Path _batIcon;
        private readonly TextBlock _pwrTitle;
        private readonly TextBlock _pwrSub;

        // Quick bottom toggles on Monitor page
        private readonly NotchButton _styleBtn;
        private readonly TextBlock _styleLbl;
        private readonly NotchButton _hoverBtn;
        private readonly TextBlock _hoverLbl;
        private readonly NotchButton _fsBtn;
        private readonly TextBlock _fsLbl;
        private readonly NotchButton _dndBtn;
        private readonly TextBlock _dndLbl;
        private readonly NotchButton _autoBtn;
        private readonly TextBlock _autoLbl;
        private readonly NotchButton _langBtn;
        private readonly TextBlock _langLbl;

        // Customize page controls
        private readonly TextBlock _lblThemes;
        private readonly NotchButton[] _themeBtns = new NotchButton[4];
        private readonly TextBlock[] _themeLbls = new TextBlock[4];
        private static readonly string[] ThemeIds = new string[] { "teal", "black", "glass", "light" };

        private readonly TextBlock _lblAccent;
        private readonly StackPanel _swatchPanel;
        private readonly NotchTextInput _hexInput;
        private static readonly string[] AccentPresets = new string[] {
            "#1FB5CA", "#F59E0B", "#10B981", "#8B5CF6", "#F43F5E", "#3B82F6"
        };

        private readonly TextBlock _lblSizeMon;
        private readonly NotchButton[] _sizeBtns = new NotchButton[3];
        private readonly TextBlock[] _sizeLbls = new TextBlock[3];
        private static readonly string[] SizeIds = new string[] { "small", "medium", "large" };
        private readonly NotchButton _monitorBtn;
        private readonly TextBlock _monitorLbl;
        private readonly NotchButton _hkClipBtn;
        private readonly TextBlock _hkClipLbl;
        private readonly NotchButton _hkLaunchBtn;
        private readonly TextBlock _hkLaunchLbl;

        private readonly TextBlock _lblNotifs;
        private readonly WrapPanel _notifPanel;
        private readonly TextBlock _lblTabs;
        private readonly StackPanel _tabsConfigPanel;

        // Updates page controls
        private readonly Border _updCard;
        private readonly TextBlock _updVersionText;
        private readonly TextBlock _updStatusText;
        private readonly TextBlock _updNotesText;
        private readonly NotchButton _updCheckBtn;
        private readonly TextBlock _updCheckLbl;
        private readonly NotchButton _updAutoBtn;
        private readonly TextBlock _updAutoLbl;
        private readonly NotchButton _updInstallBtn;
        private readonly TextBlock _updInstallLbl;
        private readonly NotchButton _updRepoBtn;
        private readonly TextBlock _updRepoLbl;

        public SystemTabView(AppSettings settings, UpdateService updateSvc)
        {
            _settings = settings;
            _updateSvc = updateSvc;

            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Top sub-bar: Monitor | Customize | Updates + Quit
            Grid subBar = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            subBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            subBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel subBtns = new StackPanel { Orientation = Orientation.Horizontal };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                TextBlock sl = new TextBlock { FontSize = 10.5, FontWeight = FontWeights.Medium, Margin = new Thickness(9, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center };
                NotchButton sb = new NotchButton(sl, 0, 24, 8, Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
                sb.Margin = new Thickness(0, 0, 4, 0);
                sb.Clicked += delegate { SwitchSubPage(idx); };
                _subLbls[i] = sl;
                _subBtns[i] = sb;
                subBtns.Children.Add(sb);
            }
            Grid.SetColumn(subBtns, 0);
            subBar.Children.Add(subBtns);

            _quitLbl = new TextBlock { FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.DangerText, Margin = new Thickness(10, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            _quitBtn = new NotchButton(_quitLbl, 0, 24, 8, Theme.DangerBg, Theme.Freeze(Color.FromArgb(62, 248, 113, 113)), Theme.Freeze(Color.FromArgb(90, 248, 113, 113)));
            _quitBtn.Clicked += delegate { if (QuitRequested != null) QuitRequested(); };
            Grid.SetColumn(_quitBtn, 1);
            subBar.Children.Add(_quitBtn);
            Grid.SetRow(subBar, 0);
            Children.Add(subBar);

            // =================================================================
            // PAGE 0: SYSTEM MONITOR
            // =================================================================
            _monitorPage = new Grid();
            _monitorPage.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            _monitorPage.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Grid top = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.42, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _chartCard = new Border {
                Background = Theme.Surface, BorderBrush = Theme.BorderHairline, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 9, 12, 9)
            };
            Grid chartInner = new Grid();
            chartInner.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            chartInner.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            StackPanel legend = new StackPanel { Margin = new Thickness(0, 0, 0, 6) };
            StackPanel cpuRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 3) };
            _cpuSwatch = new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(3), Background = Theme.AccentBrush, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            cpuRow.Children.Add(_cpuSwatch);
            cpuRow.Children.Add(new TextBlock { Text = "CPU", FontSize = 11.5, Foreground = Theme.TextSecondary, Margin = new Thickness(0, 0, 6, 0) });
            _cpuVal = new TextBlock { Text = "0%", FontSize = 11.5, FontWeight = FontWeights.Bold, Foreground = Theme.TextPrimary };
            cpuRow.Children.Add(_cpuVal);

            Grid ramRow = new Grid();
            ramRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ramRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            StackPanel ramLeft = new StackPanel { Orientation = Orientation.Horizontal };
            ramLeft.Children.Add(new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(3), Background = Theme.TextMuted, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
            ramLeft.Children.Add(new TextBlock { Text = "RAM", FontSize = 11.5, Foreground = Theme.TextSecondary, Margin = new Thickness(0, 0, 6, 0) });
            _ramVal = new TextBlock { Text = "0%", FontSize = 11.5, FontWeight = FontWeights.Bold, Foreground = Theme.TextPrimary };
            ramLeft.Children.Add(_ramVal);
            _ramSub = new TextBlock { Text = "0 / 0 GB", FontSize = 10.5, Foreground = Theme.TextMuted, HorizontalAlignment = System.Windows.HorizontalAlignment.Right, FlowDirection = System.Windows.FlowDirection.LeftToRight };
            Grid.SetColumn(ramLeft, 0);
            Grid.SetColumn(_ramSub, 1);
            ramRow.Children.Add(ramLeft);
            ramRow.Children.Add(_ramSub);

            legend.Children.Add(cpuRow);
            legend.Children.Add(ramRow);
            Grid.SetRow(legend, 0);
            chartInner.Children.Add(legend);

            Canvas sparkCanvas = new Canvas { ClipToBounds = true, Height = 64, VerticalAlignment = VerticalAlignment.Bottom, FlowDirection = System.Windows.FlowDirection.LeftToRight };
            Line midGuide = new Line { X1 = 0, X2 = 290, Y1 = 32, Y2 = 32, Stroke = Theme.BorderHairline, StrokeDashArray = new DoubleCollection { 3, 3 } };
            _ramPoly = new Polyline { Stroke = Theme.TextMuted, StrokeThickness = 1.6, StrokeLineJoin = PenLineJoin.Round };
            _cpuPoly = new Polyline { Stroke = Theme.AccentBrush, StrokeThickness = 2.0, StrokeLineJoin = PenLineJoin.Round };
            sparkCanvas.Children.Add(midGuide);
            sparkCanvas.Children.Add(_ramPoly);
            sparkCanvas.Children.Add(_cpuPoly);
            Grid.SetRow(sparkCanvas, 1);
            chartInner.Children.Add(sparkCanvas);
            _chartCard.Child = chartInner;
            Grid.SetColumn(_chartCard, 0);
            top.Children.Add(_chartCard);

            Grid side = new Grid();
            side.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            side.RowDefinitions.Add(new RowDefinition { Height = new GridLength(8) });
            side.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            _netCard = new Border {
                Background = Theme.Surface, BorderBrush = Theme.BorderHairline, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14), Padding = new Thickness(10, 8, 10, 8)
            };
            Grid netInner = new Grid();
            netInner.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            netInner.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            Grid netSpeeds = new Grid { FlowDirection = System.Windows.FlowDirection.LeftToRight, Margin = new Thickness(0, 0, 0, 5) };
            netSpeeds.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            netSpeeds.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _netDown = new TextBlock { Text = "↓ 0 KB/s", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextPrimary };
            _netUp = new TextBlock { Text = "↑ 0 KB/s", FontSize = 11, Foreground = Theme.TextSecondary };
            Grid.SetColumn(_netDown, 0);
            Grid.SetColumn(_netUp, 1);
            netSpeeds.Children.Add(_netDown);
            netSpeeds.Children.Add(_netUp);
            Grid.SetRow(netSpeeds, 0);
            netInner.Children.Add(netSpeeds);

            Canvas netCanvas = new Canvas { ClipToBounds = true, Height = 32, VerticalAlignment = VerticalAlignment.Bottom, FlowDirection = System.Windows.FlowDirection.LeftToRight };
            _netPoly = new Polyline { Stroke = Theme.TextPrimary, StrokeThickness = 1.6, StrokeLineJoin = PenLineJoin.Round };
            netCanvas.Children.Add(_netPoly);
            Grid.SetRow(netCanvas, 1);
            netInner.Children.Add(netCanvas);
            _netCard.Child = netInner;
            Grid.SetRow(_netCard, 0);
            side.Children.Add(_netCard);

            _pwrCard = new Border {
                Background = Theme.Surface, BorderBrush = Theme.BorderHairline, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14), Padding = new Thickness(10, 8, 10, 8)
            };
            StackPanel pwrRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _batIcon = Icons.Make(Icons.Battery, 18, Theme.TextPrimary, true);
            _batIcon.Margin = new Thickness(0, 0, 9, 0);
            StackPanel pwrText = new StackPanel();
            _pwrTitle = new TextBlock { Text = "AC Power", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextPrimary };
            _pwrSub = new TextBlock { Text = "Desktop PC", FontSize = 10.5, Foreground = Theme.TextSecondary };
            pwrText.Children.Add(_pwrTitle);
            pwrText.Children.Add(_pwrSub);
            pwrRow.Children.Add(_batIcon);
            pwrRow.Children.Add(pwrText);
            _pwrCard.Child = pwrRow;
            Grid.SetRow(_pwrCard, 2);
            side.Children.Add(_pwrCard);

            Grid.SetColumn(side, 2);
            top.Children.Add(side);
            Grid.SetRow(top, 0);
            _monitorPage.Children.Add(top);

            WrapPanel quickChips = new WrapPanel { Margin = new Thickness(0, 2, 0, 0) };
            _styleLbl = new TextBlock { FontSize = 10, Margin = new Thickness(7, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
            _styleBtn = new NotchButton(_styleLbl, 0, 24, 7, Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            _styleBtn.Margin = new Thickness(0, 0, 4, 4);
            _styleBtn.Clicked += delegate {
                if (_settings.Style == "edge") _settings.Style = "peek";
                else if (_settings.Style == "peek") _settings.Style = "pill";
                else _settings.Style = "edge";
                NotifySettings();
            };

            _hoverLbl = new TextBlock { FontSize = 10, Margin = new Thickness(7, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
            _hoverBtn = new NotchButton(_hoverLbl, 0, 24, 7, Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            _hoverBtn.Margin = new Thickness(0, 0, 4, 4);
            _hoverBtn.Clicked += delegate { _settings.HoverExpand = !_settings.HoverExpand; NotifySettings(); };

            _fsLbl = new TextBlock { FontSize = 10, Margin = new Thickness(7, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
            _fsBtn = new NotchButton(_fsLbl, 0, 24, 7, Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            _fsBtn.Margin = new Thickness(0, 0, 4, 4);
            _fsBtn.Clicked += delegate { _settings.HideInFullscreen = !_settings.HideInFullscreen; NotifySettings(); };

            _dndLbl = new TextBlock { FontSize = 10, Margin = new Thickness(7, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
            _dndBtn = new NotchButton(_dndLbl, 0, 24, 7, Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            _dndBtn.Margin = new Thickness(0, 0, 4, 4);
            _dndBtn.Clicked += delegate { _settings.DoNotDisturb = !_settings.DoNotDisturb; NotifySettings(); };

            _autoLbl = new TextBlock { FontSize = 10, Margin = new Thickness(7, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
            _autoBtn = new NotchButton(_autoLbl, 0, 24, 7, Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            _autoBtn.Margin = new Thickness(0, 0, 4, 4);
            _autoBtn.Clicked += delegate { _settings.AutoLaunch = !_settings.AutoLaunch; NotifySettings(); };

            _langLbl = new TextBlock { FontSize = 10, Margin = new Thickness(7, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
            _langBtn = new NotchButton(_langLbl, 0, 24, 7, Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            _langBtn.Margin = new Thickness(0, 0, 0, 4);
            _langBtn.Clicked += delegate { _settings.Lang = (_settings.Lang == "fa") ? "en" : "fa"; NotifySettings(); };

            quickChips.Children.Add(_styleBtn);
            quickChips.Children.Add(_hoverBtn);
            quickChips.Children.Add(_fsBtn);
            quickChips.Children.Add(_dndBtn);
            quickChips.Children.Add(_autoBtn);
            quickChips.Children.Add(_langBtn);
            Grid.SetRow(quickChips, 1);
            _monitorPage.Children.Add(quickChips);
            Grid.SetRow(_monitorPage, 1);
            Children.Add(_monitorPage);

            // =================================================================
            // PAGE 1: PERSONALIZATION, SMART NOTCH 2.0 & TABS
            // =================================================================
            _customScroll = new ScrollViewer {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Visibility = Visibility.Collapsed
            };
            StackPanel custStack = new StackPanel { Margin = new Thickness(0, 0, 4, 0) };

            _lblThemes = new TextBlock { FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextSecondary, Margin = new Thickness(0, 0, 0, 4) };
            StackPanel themeRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            for (int i = 0; i < 4; i++)
            {
                string tid = ThemeIds[i];
                TextBlock tl = new TextBlock { FontSize = 10.5, Margin = new Thickness(9, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center };
                _themeLbls[i] = tl;
                NotchButton tb = new NotchButton(tl, 0, 24, 7, Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
                tb.Margin = new Thickness(0, 0, 5, 0);
                tb.Clicked += delegate {
                    _settings.ThemeName = tid;
                    Theme.ApplyTheme(_settings.ThemeName, _settings.AccentHex);
                    NotifySettings();
                };
                _themeBtns[i] = tb;
                themeRow.Children.Add(tb);
            }
            custStack.Children.Add(_lblThemes);
            custStack.Children.Add(themeRow);

            _lblAccent = new TextBlock { FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextSecondary, Margin = new Thickness(0, 0, 0, 4) };
            StackPanel accentRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8), VerticalAlignment = VerticalAlignment.Center };
            _swatchPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            BuildAccentSwatches();

            _hexInput = new NotchTextInput("#1FB5CA", 24);
            _hexInput.Width = 84;
            _hexInput.FlowDirection = System.Windows.FlowDirection.LeftToRight;
            _hexInput.Margin = new Thickness(6, 0, 0, 0);
            _hexInput.Box.Text = _settings.AccentHex;
            _hexInput.Box.PreviewMouseLeftButtonDown += delegate { if (InputFocused != null) InputFocused(); };
            _hexInput.Box.KeyDown += delegate(object s, System.Windows.Input.KeyEventArgs e) {
                if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    Color parsed = Theme.ParseHexColor(_hexInput.Box.Text, Theme.AccentColor);
                    _settings.AccentHex = Theme.ToHex(parsed);
                    _hexInput.Box.Text = _settings.AccentHex;
                    Theme.ApplyTheme(_settings.ThemeName, _settings.AccentHex);
                    NotifySettings();
                }
            };
            accentRow.Children.Add(_swatchPanel);
            accentRow.Children.Add(_hexInput);
            custStack.Children.Add(_lblAccent);
            custStack.Children.Add(accentRow);

            _lblSizeMon = new TextBlock { FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextSecondary, Margin = new Thickness(0, 0, 0, 4) };
            WrapPanel sizeMonRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            for (int i = 0; i < 3; i++)
            {
                string sid = SizeIds[i];
                TextBlock sl = new TextBlock { FontSize = 10, Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
                _sizeLbls[i] = sl;
                NotchButton sb = new NotchButton(sl, 0, 23, 7, Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
                sb.Margin = new Thickness(0, 0, 4, 4);
                sb.Clicked += delegate { _settings.SizePreset = sid; NotifySettings(); };
                _sizeBtns[i] = sb;
                sizeMonRow.Children.Add(sb);
            }

            _monitorLbl = new TextBlock { FontSize = 10, Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            _monitorBtn = new NotchButton(_monitorLbl, 0, 23, 7, Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            _monitorBtn.Margin = new Thickness(0, 0, 4, 4);
            _monitorBtn.Clicked += CycleMonitorMode;
            sizeMonRow.Children.Add(_monitorBtn);

            _hkClipLbl = new TextBlock { FontSize = 10, Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            _hkClipBtn = new NotchButton(_hkClipLbl, 0, 23, 7, Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            _hkClipBtn.Margin = new Thickness(0, 0, 4, 4);
            _hkClipBtn.Clicked += delegate {
                if (_settings.HotkeyClipboard == "Ctrl+Shift+V") _settings.HotkeyClipboard = "Alt+Shift+V";
                else if (_settings.HotkeyClipboard == "Alt+Shift+V") _settings.HotkeyClipboard = "Off";
                else _settings.HotkeyClipboard = "Ctrl+Shift+V";
                NotifySettings();
                if (HotkeysChanged != null) HotkeysChanged();
            };
            sizeMonRow.Children.Add(_hkClipBtn);

            _hkLaunchLbl = new TextBlock { FontSize = 10, Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            _hkLaunchBtn = new NotchButton(_hkLaunchLbl, 0, 23, 7, Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            _hkLaunchBtn.Margin = new Thickness(0, 0, 4, 4);
            _hkLaunchBtn.Clicked += delegate {
                if (_settings.HotkeyLauncher == "Alt+Q") _settings.HotkeyLauncher = "Ctrl+Shift+L";
                else if (_settings.HotkeyLauncher == "Ctrl+Shift+L") _settings.HotkeyLauncher = "Off";
                else _settings.HotkeyLauncher = "Alt+Q";
                NotifySettings();
                if (HotkeysChanged != null) HotkeysChanged();
            };
            sizeMonRow.Children.Add(_hkLaunchBtn);

            custStack.Children.Add(_lblSizeMon);
            custStack.Children.Add(sizeMonRow);

            // Smart Notch 2.0 Notification Toggles & Duration
            _lblNotifs = new TextBlock { FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextSecondary, Margin = new Thickness(0, 0, 0, 4) };
            _notifPanel = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            custStack.Children.Add(_lblNotifs);
            custStack.Children.Add(_notifPanel);

            // Tab Customization
            _lblTabs = new TextBlock { FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextSecondary, Margin = new Thickness(0, 0, 0, 4) };
            _tabsConfigPanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            custStack.Children.Add(_lblTabs);
            custStack.Children.Add(_tabsConfigPanel);

            _customScroll.Content = custStack;
            Grid.SetRow(_customScroll, 1);
            Children.Add(_customScroll);

            // =================================================================
            // PAGE 2: GITHUB UPDATES (Momares/notch)
            // =================================================================
            _updatePage = new Grid { Visibility = Visibility.Collapsed };
            _updCard = new Border {
                Background = Theme.Surface, BorderBrush = Theme.BorderHairline, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14), Padding = new Thickness(14, 12, 14, 12)
            };
            Grid ug = new Grid();
            ug.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            ug.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            ug.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            ug.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Grid uHead = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            uHead.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            uHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _updVersionText = new TextBlock { FontSize = 13, FontWeight = FontWeights.Bold, Foreground = Theme.TextPrimary, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(_updVersionText, 0);
            uHead.Children.Add(_updVersionText);

            _updRepoLbl = new TextBlock { Text = "GitHub", FontSize = 10, Foreground = Theme.AccentBrush, Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            _updRepoBtn = new NotchButton(_updRepoLbl, 0, 22, 6, Theme.Obsidian, Theme.SurfaceHover, Theme.BorderHairline);
            _updRepoBtn.Clicked += delegate {
                try { Process.Start(new ProcessStartInfo("https://github.com/Momares/notch/releases") { UseShellExecute = true }); } catch { }
            };
            Grid.SetColumn(_updRepoBtn, 1);
            uHead.Children.Add(_updRepoBtn);
            Grid.SetRow(uHead, 0);
            ug.Children.Add(uHead);

            _updStatusText = new TextBlock { FontSize = 11.5, Foreground = Theme.TextSecondary, Margin = new Thickness(0, 0, 0, 8), TextWrapping = TextWrapping.Wrap };
            Grid.SetRow(_updStatusText, 1);
            ug.Children.Add(_updStatusText);

            ScrollViewer notesScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            _updNotesText = new TextBlock { FontSize = 10.5, Foreground = Theme.TextMuted, TextWrapping = TextWrapping.Wrap };
            notesScroll.Content = _updNotesText;
            Grid.SetRow(notesScroll, 2);
            ug.Children.Add(notesScroll);

            StackPanel uActions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            _updCheckLbl = new TextBlock { FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Theme.AccentDarkText, Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            _updCheckBtn = new NotchButton(_updCheckLbl, 0, 28, 8, Theme.AccentBrush, Theme.AccentBrush, null);
            _updCheckBtn.Margin = new Thickness(0, 0, 6, 0);
            _updCheckBtn.Clicked += OnCheckUpdatesClicked;

            _updInstallLbl = new TextBlock { FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Theme.AccentDarkText, Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            _updInstallBtn = new NotchButton(_updInstallLbl, 0, 28, 8, Theme.SuccessText, Theme.SuccessText, null);
            _updInstallBtn.Margin = new Thickness(0, 0, 6, 0);
            _updInstallBtn.Visibility = Visibility.Collapsed;
            _updInstallBtn.Clicked += OnDownloadInstallClicked;

            _updAutoLbl = new TextBlock { FontSize = 10.5, Margin = new Thickness(9, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center };
            _updAutoBtn = new NotchButton(_updAutoLbl, 0, 28, 8, Theme.Obsidian, Theme.SurfaceHover, Theme.BorderHairline);
            _updAutoBtn.Clicked += delegate { _settings.AutoCheckUpdates = !_settings.AutoCheckUpdates; NotifySettings(); };

            uActions.Children.Add(_updCheckBtn);
            uActions.Children.Add(_updInstallBtn);
            uActions.Children.Add(_updAutoBtn);
            Grid.SetRow(uActions, 3);
            ug.Children.Add(uActions);

            _updCard.Child = ug;
            _updatePage.Children.Add(_updCard);
            Grid.SetRow(_updatePage, 1);
            Children.Add(_updatePage);

            SwitchSubPage(0);
        }

        public void TriggerSilentAutoUpdateCheck(Action<UpdateCheckResult> onAvailable)
        {
            if (!_settings.AutoCheckUpdates) return;
            _updateSvc.CheckForUpdatesAsync(delegate(UpdateCheckResult res) {
                Dispatcher.BeginInvoke(new Action(delegate {
                    _lastUpdateResult = res;
                    RefreshUpdateUi();
                    if (res != null && res.Success && res.UpdateAvailable && onAvailable != null)
                        onAvailable(res);
                }));
            });
        }

        private void OnCheckUpdatesClicked()
        {
            if (_checkingUpdate || _downloadingUpdate) return;
            _checkingUpdate = true;
            _updStatusText.Foreground = Theme.TextSecondary;
            _updStatusText.Text = _isFa ? "در حال بررسی GitHub Releases..." : "Checking GitHub Releases...";
            _updInstallBtn.Visibility = Visibility.Collapsed;

            _updateSvc.CheckForUpdatesAsync(delegate(UpdateCheckResult res) {
                Dispatcher.BeginInvoke(new Action(delegate {
                    _checkingUpdate = false;
                    _lastUpdateResult = res;
                    RefreshUpdateUi();
                }));
            });
        }

        private void OnDownloadInstallClicked()
        {
            if (_downloadingUpdate || _lastUpdateResult == null || !_lastUpdateResult.UpdateAvailable) return;
            if (string.IsNullOrEmpty(_lastUpdateResult.DownloadUrl))
            {
                try { Process.Start(new ProcessStartInfo(_lastUpdateResult.ReleasePageUrl) { UseShellExecute = true }); } catch { }
                return;
            }

            string msg = _isFa
                ? "نسخه " + _lastUpdateResult.LatestVersion + " دانلود و پس از بررسی سلامت فایل جایگزین Notch.exe شود؟ (تنظیمات و اطلاعات شما حفظ می‌شود)"
                : "Download v" + _lastUpdateResult.LatestVersion + ", verify integrity, and replace Notch.exe? (All your settings and data are preserved.)";
            MessageBoxResult confirm = System.Windows.MessageBox.Show(msg, "Notch Update", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            _downloadingUpdate = true;
            _updInstallBtn.SetEnabled(false);
            _updStatusText.Foreground = Theme.AccentBrush;
            _updStatusText.Text = _isFa ? "در حال دانلود... ۰٪" : "Downloading... 0%";

            _updateSvc.DownloadAndVerifyAsync(
                _lastUpdateResult,
                delegate(int pct) {
                    Dispatcher.BeginInvoke(new Action(delegate {
                        _updStatusText.Text = _isFa
                            ? "در حال دانلود و بررسی فایل... " + JalaliHelper.ToFaDigits(pct.ToString()) + "٪"
                            : "Downloading & verifying... " + pct + "%";
                    }));
                },
                delegate(bool ok, string path, string err) {
                    Dispatcher.BeginInvoke(new Action(delegate {
                        _downloadingUpdate = false;
                        _updInstallBtn.SetEnabled(true);
                        if (!ok)
                        {
                            _updStatusText.Foreground = Theme.DangerText;
                            _updStatusText.Text = (_isFa ? "خطا در دانلود/تایید فایل: " : "Download/verification failed: ") + err;
                            return;
                        }
                        _updStatusText.Foreground = Theme.SuccessText;
                        _updStatusText.Text = _isFa ? "فایل تایید شد. در حال اعمال به‌روزرسانی..." : "Verified. Applying update...";
                        if (ApplyUpdateRequested != null) ApplyUpdateRequested(path);
                    }));
                }
            );
        }

        private void RefreshUpdateUi()
        {
            _updVersionText.Text = (_isFa ? "نسخه فعلی: Notch " : "Current Version: Notch ") + "v" + AppVersion.Current;
            _updCheckLbl.Text = _isFa ? "بررسی به‌روزرسانی" : "Check for Updates";
            _updAutoLbl.Text = _isFa ? "بررسی خودکار" : "Auto-Check";
            _updAutoLbl.Foreground = _settings.AutoCheckUpdates ? Theme.TextPrimary : Theme.TextSecondary;
            _updAutoBtn.SetColors(_settings.AutoCheckUpdates ? Theme.AccentSoftBg : Theme.Obsidian, Theme.SurfaceHover, _settings.AutoCheckUpdates ? Theme.AccentBorder : Theme.BorderHairline);

            if (_lastUpdateResult == null)
            {
                _updStatusText.Foreground = Theme.TextSecondary;
                _updStatusText.Text = _isFa
                    ? "برای بررسی انتشار نسخه جدید از مخزن رسمی Momares/notch کلیک کنید."
                    : "Click Check for Updates to query github.com/Momares/notch.";
                _updNotesText.Text = "";
                _updInstallBtn.Visibility = Visibility.Collapsed;
                return;
            }

            if (!_lastUpdateResult.Success)
            {
                _updStatusText.Foreground = Theme.DangerText;
                _updStatusText.Text = (_isFa ? "خطا در اتصال به GitHub: " : "GitHub connection failed: ") + _lastUpdateResult.ErrorMessage;
                _updNotesText.Text = "";
                _updInstallBtn.Visibility = Visibility.Collapsed;
            }
            else if (_lastUpdateResult.NoReleasesYet)
            {
                _updStatusText.Foreground = Theme.TextSecondary;
                _updStatusText.Text = _isFa ? "هنوز هیچ Release رسمی در مخزن منتشر نشده است." : "No official GitHub releases published yet.";
                _updNotesText.Text = "";
                _updInstallBtn.Visibility = Visibility.Collapsed;
            }
            else if (_lastUpdateResult.UpdateAvailable)
            {
                _updStatusText.Foreground = Theme.SuccessText;
                _updStatusText.Text = _isFa
                    ? "نسخه جدید v" + _lastUpdateResult.LatestVersion + " آماده دریافت است!"
                    : "New version v" + _lastUpdateResult.LatestVersion + " is available!";
                _updNotesText.Text = string.IsNullOrWhiteSpace(_lastUpdateResult.ReleaseNotes)
                    ? (_isFa ? "توضیحات انتشار ثبت نشده است." : "No release notes provided.")
                    : _lastUpdateResult.ReleaseNotes.Trim();
                _updInstallLbl.Text = string.IsNullOrEmpty(_lastUpdateResult.DownloadUrl)
                    ? (_isFa ? "باز کردن صفحه دانلود" : "Open Release Page")
                    : (_isFa ? "دانلود و نصب نسخه جدید" : "Download & Install");
                _updInstallBtn.Visibility = Visibility.Visible;
            }
            else
            {
                _updStatusText.Foreground = Theme.SuccessText;
                _updStatusText.Text = _isFa
                    ? "برنامه شما به‌روز است (آخرین نسخه: v" + _lastUpdateResult.LatestVersion + ")."
                    : "You are up to date (latest: v" + _lastUpdateResult.LatestVersion + ").";
                _updNotesText.Text = "";
                _updInstallBtn.Visibility = Visibility.Collapsed;
            }
        }

        private void BuildAccentSwatches()
        {
            _swatchPanel.Children.Clear();
            for (int i = 0; i < AccentPresets.Length; i++)
            {
                string hex = AccentPresets[i];
                Color c = Theme.ParseHexColor(hex, Theme.DefaultAccentColor);
                bool selected = string.Equals(_settings.AccentHex, hex, StringComparison.OrdinalIgnoreCase);
                SolidColorBrush b = Theme.Freeze(c);
                NotchButton sw = new NotchButton(null, 21, 21, 10.5, b, b, selected ? Theme.TextPrimary : Theme.BorderHairline);
                sw.BorderThickness = new Thickness(selected ? 2 : 1);
                sw.Margin = new Thickness(0, 0, 6, 0);
                sw.Clicked += delegate {
                    _settings.AccentHex = hex;
                    _hexInput.Box.Text = hex;
                    Theme.ApplyTheme(_settings.ThemeName, _settings.AccentHex);
                    NotifySettings();
                };
                _swatchPanel.Children.Add(sw);
            }
        }

        private void RebuildNotifToggles()
        {
            _notifPanel.Children.Clear();

            // Master + DND + Duration + Per-category toggles
            AddToggleChip(_notifPanel, _isFa ? "اعلان پویا" : "Smart HUD", _settings.SmartNotifications, delegate { _settings.SmartNotifications = !_settings.SmartNotifications; NotifySettings(); });
            AddToggleChip(_notifPanel, _isFa ? "مزاحم نشوید (DND)" : "Do Not Disturb", _settings.DoNotDisturb, delegate { _settings.DoNotDisturb = !_settings.DoNotDisturb; NotifySettings(); });

            string durTxt = (_isFa ? "مدت: " : "Dur: ") + (_settings.NotificationDurationMs / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) + "s";
            AddToggleChip(_notifPanel, durTxt, true, delegate {
                if (_settings.NotificationDurationMs <= 1600) _settings.NotificationDurationMs = 2200;
                else if (_settings.NotificationDurationMs <= 2400) _settings.NotificationDurationMs = 3200;
                else _settings.NotificationDurationMs = 1500;
                NotifySettings();
            });

            AddToggleChip(_notifPanel, _isFa ? "ولوم" : "Volume", _settings.NotifVolume, delegate { _settings.NotifVolume = !_settings.NotifVolume; NotifySettings(); });
            AddToggleChip(_notifPanel, _isFa ? "هندزفری" : "Audio Dev", _settings.NotifAudioDevice, delegate { _settings.NotifAudioDevice = !_settings.NotifAudioDevice; NotifySettings(); });
            AddToggleChip(_notifPanel, _isFa ? "شارژر" : "Power", _settings.NotifPower, delegate { _settings.NotifPower = !_settings.NotifPower; NotifySettings(); });
            AddToggleChip(_notifPanel, _isFa ? "قفسه فایل" : "File Drop", _settings.NotifFileDrop, delegate { _settings.NotifFileDrop = !_settings.NotifFileDrop; NotifySettings(); });
            AddToggleChip(_notifPanel, _isFa ? "کلیپ‌بورد" : "Clipboard", _settings.NotifClipboard, delegate { _settings.NotifClipboard = !_settings.NotifClipboard; NotifySettings(); });
            AddToggleChip(_notifPanel, _isFa ? "تایمر" : "Timer", _settings.NotifTimer, delegate { _settings.NotifTimer = !_settings.NotifTimer; NotifySettings(); });
            AddToggleChip(_notifPanel, "Caps/Num", _settings.NotifLockKeys, delegate { _settings.NotifLockKeys = !_settings.NotifLockKeys; NotifySettings(); });
        }

        private void AddToggleChip(WrapPanel parent, string text, bool isOn, Action onClick)
        {
            TextBlock tb = new TextBlock { Text = text, FontSize = 10, Foreground = isOn ? Theme.TextPrimary : Theme.TextSecondary, Margin = new Thickness(7, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
            NotchButton btn = new NotchButton(tb, 0, 22, 6, isOn ? Theme.AccentSoftBg : Theme.Surface, Theme.SurfaceHover, isOn ? Theme.AccentBorder : Theme.BorderHairline);
            btn.Margin = new Thickness(0, 0, 4, 4);
            btn.Clicked += onClick;
            parent.Children.Add(btn);
        }

        private void CycleMonitorMode()
        {
            Screen[] screens = Screen.AllScreens;
            List<string> modes = new List<string> { "primary", "active" };
            if (screens.Length > 1)
            {
                for (int i = 0; i < screens.Length; i++) modes.Add(i.ToString(CultureInfo.InvariantCulture));
            }
            int idx = modes.IndexOf(_settings.MonitorMode);
            _settings.MonitorMode = modes[(idx + 1) % modes.Count];
            NotifySettings();
        }

        private void SwitchSubPage(int p)
        {
            _subPage = p;
            _monitorPage.Visibility = (p == 0) ? Visibility.Visible : Visibility.Collapsed;
            _customScroll.Visibility = (p == 1) ? Visibility.Visible : Visibility.Collapsed;
            _updatePage.Visibility = (p == 2) ? Visibility.Visible : Visibility.Collapsed;
            if (p == 2) RefreshUpdateUi();
            UpdateSubButtonsVisual();
        }

        private void UpdateSubButtonsVisual()
        {
            for (int i = 0; i < 3; i++)
            {
                bool active = (_subPage == i);
                _subBtns[i].SetColors(active ? Theme.AccentSoftBg : Theme.Surface, Theme.SurfaceHover, active ? Theme.AccentBorder : Theme.BorderHairline);
                _subLbls[i].Foreground = active ? Theme.TextPrimary : Theme.TextSecondary;
                _subLbls[i].FontWeight = active ? FontWeights.SemiBold : FontWeights.Medium;
            }
        }

        private void NotifySettings()
        {
            _settings.Save();
            RefreshSettingsLabels();
            if (SettingsChanged != null) SettingsChanged();
        }

        public void SetLanguage(bool isFa)
        {
            _isFa = isFa;
            _subLbls[0].Text = isFa ? "مانیتور سیستم" : "Monitor";
            _subLbls[1].Text = isFa ? "شخصی‌سازی و اعلان" : "Appearance";
            _subLbls[2].Text = isFa ? "به‌روزرسانی" : "Updates";
            _quitLbl.Text = isFa ? "خروج" : "Quit";
            _lblThemes.Text = isFa ? "تم ظاهری" : "Theme";
            _lblAccent.Text = isFa ? "رنگ تاکیدی (یا کد Hex + Enter)" : "Accent Color (or Hex + Enter)";
            _lblSizeMon.Text = isFa ? "اندازه، نمایشگر و میانبرها" : "Size, Display & Shortcuts";
            _lblNotifs.Text = isFa ? "اعلان‌های هوشمند (Smart Notch 2.0)" : "Smart Notch 2.0 Notifications";
            _lblTabs.Text = isFa ? "نمایش و ترتیب تب‌ها (کلیک: مخفی / ⇄: جابه‌جایی)" : "Tabs (click: toggle / ⇄: swap)";

            string[] themeFa = new string[] { "فیروزه‌ای", "مشکی خالص", "شیشه‌ای", "روشن" };
            string[] themeEn = new string[] { "Petroleum", "Pure Black", "Glass", "Light" };
            for (int i = 0; i < 4; i++) _themeLbls[i].Text = isFa ? themeFa[i] : themeEn[i];

            string[] sizeFa = new string[] { "کوچک", "متوسط", "بزرگ" };
            string[] sizeEn = new string[] { "Small", "Medium", "Large" };
            for (int i = 0; i < 3; i++) _sizeLbls[i].Text = isFa ? sizeFa[i] : sizeEn[i];

            RefreshSettingsLabels();
            RefreshUpdateUi();
            if (_lastSnap != null) UpdateSystem(_lastSnap);
        }

        public void ApplyTheme()
        {
            _chartCard.Background = Theme.Surface;
            _chartCard.BorderBrush = Theme.BorderHairline;
            _cpuSwatch.Background = Theme.AccentBrush;
            _cpuVal.Foreground = Theme.TextPrimary;
            _ramVal.Foreground = Theme.TextPrimary;
            _ramSub.Foreground = Theme.TextMuted;
            _cpuPoly.Stroke = Theme.AccentBrush;
            _ramPoly.Stroke = Theme.TextMuted;

            _netCard.Background = Theme.Surface;
            _netCard.BorderBrush = Theme.BorderHairline;
            _netDown.Foreground = Theme.TextPrimary;
            _netUp.Foreground = Theme.TextSecondary;
            _netPoly.Stroke = Theme.TextPrimary;

            _pwrCard.Background = Theme.Surface;
            _pwrCard.BorderBrush = Theme.BorderHairline;
            _batIcon.Stroke = Theme.TextPrimary;
            _pwrTitle.Foreground = Theme.TextPrimary;
            _pwrSub.Foreground = Theme.TextSecondary;

            _updCard.Background = Theme.Surface;
            _updCard.BorderBrush = Theme.BorderHairline;
            _updVersionText.Foreground = Theme.TextPrimary;
            _updNotesText.Foreground = Theme.TextMuted;
            _updCheckBtn.SetColors(Theme.AccentBrush, Theme.AccentBrush, null);
            _updCheckLbl.Foreground = Theme.AccentDarkText;
            _updRepoBtn.SetColors(Theme.Obsidian, Theme.SurfaceHover, Theme.BorderHairline);
            _updRepoLbl.Foreground = Theme.AccentBrush;

            _lblThemes.Foreground = Theme.TextSecondary;
            _lblAccent.Foreground = Theme.TextSecondary;
            _lblSizeMon.Foreground = Theme.TextSecondary;
            _lblNotifs.Foreground = Theme.TextSecondary;
            _lblTabs.Foreground = Theme.TextSecondary;
            _hexInput.ApplyTheme();
            _quitLbl.Foreground = Theme.DangerText;

            UpdateSubButtonsVisual();
            RefreshSettingsLabels();
            RefreshUpdateUi();
        }

        public void RefreshSettingsLabels()
        {
            if (_settings.Style == "edge") _styleLbl.Text = _isFa ? "ناتچ باریک" : "Slim Notch";
            else if (_settings.Style == "peek") _styleLbl.Text = _isFa ? "مخفی ۶px" : "Peek 6px";
            else _styleLbl.Text = _isFa ? "قرص شناور" : "Pill";
            _styleLbl.Foreground = Theme.TextPrimary;
            _styleBtn.SetColors(Theme.AccentSoftBg, Theme.SurfaceHover, Theme.AccentBorder);

            _hoverLbl.Text = _isFa ? "هاور" : "Hover";
            _hoverLbl.Foreground = _settings.HoverExpand ? Theme.TextPrimary : Theme.TextSecondary;
            _hoverBtn.SetColors(_settings.HoverExpand ? Theme.AccentSoftBg : Theme.Surface, Theme.SurfaceHover, _settings.HoverExpand ? Theme.AccentBorder : Theme.BorderHairline);

            _fsLbl.Text = _isFa ? "تمام‌صفحه" : "Fullscreen";
            _fsLbl.Foreground = _settings.HideInFullscreen ? Theme.TextPrimary : Theme.TextSecondary;
            _fsBtn.SetColors(_settings.HideInFullscreen ? Theme.AccentSoftBg : Theme.Surface, Theme.SurfaceHover, _settings.HideInFullscreen ? Theme.AccentBorder : Theme.BorderHairline);

            _dndLbl.Text = _isFa ? "سکوت (DND)" : "DND";
            _dndLbl.Foreground = _settings.DoNotDisturb ? Theme.DangerText : Theme.TextSecondary;
            _dndBtn.SetColors(_settings.DoNotDisturb ? Theme.DangerBg : Theme.Surface, Theme.SurfaceHover, _settings.DoNotDisturb ? Theme.DangerText : Theme.BorderHairline);

            _autoLbl.Text = _isFa ? "شروع خودکار" : "Auto-Start";
            _autoLbl.Foreground = _settings.AutoLaunch ? Theme.TextPrimary : Theme.TextSecondary;
            _autoBtn.SetColors(_settings.AutoLaunch ? Theme.AccentSoftBg : Theme.Surface, Theme.SurfaceHover, _settings.AutoLaunch ? Theme.AccentBorder : Theme.BorderHairline);

            _langLbl.Text = _isFa ? "EN" : "فارسی";
            _langLbl.Foreground = Theme.TextPrimary;
            _langBtn.SetColors(Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);

            for (int i = 0; i < 4; i++)
            {
                bool on = string.Equals(_settings.ThemeName, ThemeIds[i], StringComparison.OrdinalIgnoreCase);
                _themeLbls[i].Foreground = on ? Theme.TextPrimary : Theme.TextSecondary;
                _themeBtns[i].SetColors(on ? Theme.AccentSoftBg : Theme.Surface, Theme.SurfaceHover, on ? Theme.AccentBorder : Theme.BorderHairline);
            }

            for (int i = 0; i < 3; i++)
            {
                bool on = string.Equals(_settings.SizePreset, SizeIds[i], StringComparison.OrdinalIgnoreCase);
                _sizeLbls[i].Foreground = on ? Theme.TextPrimary : Theme.TextSecondary;
                _sizeBtns[i].SetColors(on ? Theme.AccentSoftBg : Theme.Surface, Theme.SurfaceHover, on ? Theme.AccentBorder : Theme.BorderHairline);
            }

            if (_settings.MonitorMode == "active") _monitorLbl.Text = _isFa ? "نمایشگر: فعال" : "Monitor: Active";
            else if (_settings.MonitorMode == "primary") _monitorLbl.Text = _isFa ? "نمایشگر: اصلی" : "Monitor: Primary";
            else _monitorLbl.Text = (_isFa ? "نمایشگر: " : "Display #") + _settings.MonitorMode;
            _monitorLbl.Foreground = Theme.TextPrimary;
            _monitorBtn.SetColors(Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);

            _hkClipLbl.Text = (_isFa ? "کلیپ‌بورد: " : "Clip: ") + _settings.HotkeyClipboard;
            _hkClipLbl.Foreground = _settings.HotkeyClipboard != "Off" ? Theme.TextPrimary : Theme.TextMuted;
            _hkClipBtn.SetColors(_settings.HotkeyClipboard != "Off" ? Theme.AccentSoftBg : Theme.Surface, Theme.SurfaceHover, _settings.HotkeyClipboard != "Off" ? Theme.AccentBorder : Theme.BorderHairline);

            _hkLaunchLbl.Text = (_isFa ? "لانچر: " : "Launch: ") + _settings.HotkeyLauncher;
            _hkLaunchLbl.Foreground = _settings.HotkeyLauncher != "Off" ? Theme.TextPrimary : Theme.TextMuted;
            _hkLaunchBtn.SetColors(_settings.HotkeyLauncher != "Off" ? Theme.AccentSoftBg : Theme.Surface, Theme.SurfaceHover, _settings.HotkeyLauncher != "Off" ? Theme.AccentBorder : Theme.BorderHairline);

            BuildAccentSwatches();
            RebuildNotifToggles();
            RebuildTabsConfig();
            RefreshUpdateUi();
        }

        private string TabName(string id)
        {
            if (id == "media") return _isFa ? "مدیا" : "Media";
            if (id == "audio") return _isFa ? "صدا" : "Mixer";
            if (id == "time") return _isFa ? "زمان" : "Time";
            if (id == "tasks") return _isFa ? "کارها" : "Tasks";
            if (id == "tools") return _isFa ? "ابزارها" : "Tools";
            return _isFa ? "سیستم" : "System";
        }

        private void RebuildTabsConfig()
        {
            _tabsConfigPanel.Children.Clear();
            _settings.NormalizeTabs();
            for (int i = 0; i < _settings.TabOrder.Count; i++)
            {
                string id = _settings.TabOrder[i];
                int idx = i;
                bool isSystem = (id == "system");
                bool hidden = _settings.HiddenTabs.Contains(id);

                Border chip = new Border {
                    Background = hidden ? Theme.Obsidian : Theme.Surface,
                    BorderBrush = hidden ? Theme.BorderHairline : Theme.AccentBorder,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(6, 3, 6, 3),
                    Margin = new Thickness(0, 0, 4, 0)
                };
                StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

                TextBlock nameTb = new TextBlock {
                    Text = TabName(id), FontSize = 10,
                    Foreground = hidden ? Theme.TextMuted : Theme.TextPrimary,
                    TextDecorations = hidden ? TextDecorations.Strikethrough : null,
                    Cursor = isSystem ? System.Windows.Input.Cursors.Arrow : System.Windows.Input.Cursors.Hand,
                    VerticalAlignment = VerticalAlignment.Center
                };
                if (!isSystem)
                {
                    nameTb.MouseLeftButtonUp += delegate {
                        if (_settings.HiddenTabs.Contains(id)) _settings.HiddenTabs.Remove(id);
                        else _settings.HiddenTabs.Add(id);
                        NotifySettings();
                    };
                }
                sp.Children.Add(nameTb);

                if (idx < _settings.TabOrder.Count - 1)
                {
                    TextBlock moveBtn = new TextBlock {
                        Text = " ⇄", FontSize = 10, Foreground = Theme.AccentBrush,
                        Cursor = System.Windows.Input.Cursors.Hand, Margin = new Thickness(2, 0, 0, 0),
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    moveBtn.MouseLeftButtonUp += delegate {
                        string tmp = _settings.TabOrder[idx];
                        _settings.TabOrder[idx] = _settings.TabOrder[idx + 1];
                        _settings.TabOrder[idx + 1] = tmp;
                        NotifySettings();
                    };
                    sp.Children.Add(moveBtn);
                }

                chip.Child = sp;
                _tabsConfigPanel.Children.Add(chip);
            }
        }

        public void UpdateSystem(SystemSnapshot snap)
        {
            _lastSnap = snap;
            _cpuHistory.Add(snap.CpuPercent);
            if (_cpuHistory.Count > MAX_HIST) _cpuHistory.RemoveAt(0);
            _ramHistory.Add(snap.RamPercent);
            if (_ramHistory.Count > MAX_HIST) _ramHistory.RemoveAt(0);
            _netHistory.Add(snap.NetDownBps);
            if (_netHistory.Count > MAX_HIST) _netHistory.RemoveAt(0);

            int cpu = (int)Math.Round(snap.CpuPercent);
            _cpuVal.Text = _isFa ? JalaliHelper.ToFaDigits(cpu.ToString()) + "٪" : cpu + "%";
            _ramVal.Text = _isFa ? JalaliHelper.ToFaDigits(snap.RamPercent.ToString()) + "٪" : snap.RamPercent + "%";
            _ramSub.Text = snap.RamUsedGb.ToString("0.0", CultureInfo.InvariantCulture) + " / " + snap.RamTotalGb.ToString("0.0", CultureInfo.InvariantCulture) + " GB";

            UpdatePolyline(_cpuPoly, _cpuHistory, 290, 62, 100);
            UpdatePolyline(_ramPoly, _ramHistory, 290, 62, 100);

            _netDown.Text = "↓ " + JalaliHelper.FormatSpeed(snap.NetDownBps, _isFa);
            _netUp.Text = "↑ " + JalaliHelper.FormatSpeed(snap.NetUpBps, _isFa);
            double netPeak = 64 * 1024;
            for (int i = 0; i < _netHistory.Count; i++) if (_netHistory[i] > netPeak) netPeak = _netHistory[i];
            UpdatePolyline(_netPoly, _netHistory, 195, 30, netPeak);

            if (snap.HasBattery)
            {
                _pwrTitle.Text = _isFa ? JalaliHelper.ToFaDigits(snap.BatteryPercent.ToString()) + "٪" : snap.BatteryPercent + "%";
                _pwrSub.Text = snap.IsCharging ? (_isFa ? "در حال شارژ" : "Charging")
                    : (snap.AcOnline ? (_isFa ? "متصل به برق" : "Plugged in") : (_isFa ? "روی باتری" : "On battery"));
            }
            else
            {
                _pwrTitle.Text = _isFa ? "برق مستقیم (AC)" : "AC Power";
                _pwrSub.Text = _isFa ? "سیستم دسکتاپ" : "Desktop PC";
            }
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
    }
}
