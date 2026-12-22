using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using NativeNotch.Services;

namespace NativeNotch.UI
{
    public class CompactNotchView : Grid
    {
        public event Action ExpandRequested;
        public event Action<int> VolumeScrolled;

        private bool _isFa = true;
        private bool _hasActiveHud = false;
        private bool _dragHoverActive = false;
        private int _fileShelfCount = 0;

        // Layer 1: Normal Smart Notch content
        private readonly Grid _normalGrid;
        private readonly Border _artBox;
        private readonly TextBlock _clockLeft;
        private readonly TextBlock _titleText;
        private readonly Border _idleDash;
        private readonly StackPanel _timerChip;
        private readonly Ellipse _timerDot;
        private readonly TextBlock _timerText;
        private readonly Border _fileBadge;
        private readonly System.Windows.Shapes.Path _fileBadgeIcon;
        private readonly TextBlock _fileBadgeCount;
        private readonly Border _dualTimerBadge;
        private readonly TextBlock _dualTimerText;
        private readonly StackPanel _vizPanel;
        private readonly Border[] _vizBars = new Border[5];
        private readonly TextBlock _rightStat;

        // Layer 2: Unified Smart Notch 2.0 HUD (EXACT Star-Grid progress bar — 0 layout timing bugs!)
        private readonly Grid _hudGrid;
        private readonly Border _hudIconHost;
        private readonly TextBlock _hudLabel;
        private readonly Border _hudBarTrack;
        private readonly ColumnDefinition _hudFillCol;
        private readonly ColumnDefinition _hudEmptyCol;
        private readonly Border _hudBarFill;
        private readonly TextBlock _hudValue;

        private BitmapImage _artImage = null;
        private bool _hasMediaPlaying = false;
        private bool _hasTimerRunning = false;
        private NotchNotification _lastNotif = null;

        public bool HasActiveHud { get { return _hasActiveHud; } }
        public bool IsDragHover { get { return _dragHoverActive; } }
        public bool IsWideState
        {
            get
            {
                if (_hasActiveHud || _dragHoverActive) return true;
                return _hasMediaPlaying || _hasTimerRunning || _fileShelfCount > 0;
            }
        }
        public bool IsExtraWideState
        {
            get
            {
                if (_hasActiveHud || _dragHoverActive) return false;
                return (_hasMediaPlaying && _hasTimerRunning) || (_hasMediaPlaying && _fileShelfCount > 0);
            }
        }

        public CompactNotchView()
        {
            Margin = new Thickness(9, 0, 9, 0);
            Cursor = Cursors.Hand;
            Background = Brushes.Transparent;

            MouseLeftButtonUp += delegate { if (ExpandRequested != null) ExpandRequested(); };
            MouseWheel += delegate(object s, MouseWheelEventArgs e) {
                e.Handled = true;
                int delta = e.Delta > 0 ? 4 : -4;
                if (VolumeScrolled != null) VolumeScrolled(delta);
            };

            // Layer 1: Normal Smart Notch content
            _normalGrid = new Grid();
            _normalGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _normalGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _normalGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel startSlot = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _artBox = new Border {
                Width = 16, Height = 16, CornerRadius = new CornerRadius(4),
                Background = Theme.SurfaceHover, Visibility = Visibility.Collapsed
            };
            _clockLeft = new TextBlock {
                Text = "00:00", FontSize = 11, FontWeight = FontWeights.SemiBold,
                Foreground = Theme.TextPrimary, VerticalAlignment = VerticalAlignment.Center
            };
            startSlot.Children.Add(_artBox);
            startSlot.Children.Add(_clockLeft);
            Grid.SetColumn(startSlot, 0);
            _normalGrid.Children.Add(startSlot);

            Grid centerSlot = new Grid { Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            _titleText = new TextBlock {
                FontSize = 10.5, FontWeight = FontWeights.Medium, Foreground = Theme.TextPrimary,
                TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = HorizontalAlignment.Center,
                Visibility = Visibility.Collapsed
            };
            _idleDash = new Border {
                Width = 18, Height = 3, CornerRadius = new CornerRadius(1.5),
                Background = Theme.BorderStrong, Opacity = 0.55,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            _timerChip = new StackPanel {
                Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
                Visibility = Visibility.Collapsed
            };
            _timerDot = new Ellipse { Width = 5, Height = 5, Fill = Theme.AccentBrush, Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
            _timerText = new TextBlock { FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextPrimary };
            _timerChip.Children.Add(_timerDot);
            _timerChip.Children.Add(_timerText);

            centerSlot.Children.Add(_idleDash);
            centerSlot.Children.Add(_titleText);
            centerSlot.Children.Add(_timerChip);
            Grid.SetColumn(centerSlot, 1);
            _normalGrid.Children.Add(centerSlot);

            StackPanel endSlot = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            // File Shelf count indicator badge (vector folder icon, zero emoji!)
            _fileBadge = new Border {
                CornerRadius = new CornerRadius(5),
                Background = Theme.SurfaceSoft,
                BorderBrush = Theme.BorderHairline,
                BorderThickness = new Thickness(0.8),
                Padding = new Thickness(4, 0, 4, 0),
                Margin = new Thickness(0, 0, 5, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed
            };
            StackPanel fbSp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _fileBadgeIcon = Icons.Make(Icons.Folder, 9, Theme.AccentBrush, true);
            _fileBadgeIcon.Margin = new Thickness(0, 0, 3, 0);
            _fileBadgeCount = new TextBlock { FontSize = 9.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextPrimary, VerticalAlignment = VerticalAlignment.Center };
            fbSp.Children.Add(_fileBadgeIcon);
            fbSp.Children.Add(_fileBadgeCount);
            _fileBadge.Child = fbSp;

            // Simultaneous Timer badge shown alongside Music visualizer
            _dualTimerBadge = new Border {
                CornerRadius = new CornerRadius(5),
                Background = Theme.AccentSoftBg,
                BorderBrush = Theme.AccentBorder,
                BorderThickness = new Thickness(0.8),
                Padding = new Thickness(4, 0, 4, 0),
                Margin = new Thickness(0, 0, 5, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed
            };
            _dualTimerText = new TextBlock {
                FontSize = 9.5, FontWeight = FontWeights.SemiBold,
                Foreground = Theme.AccentBrush, VerticalAlignment = VerticalAlignment.Center
            };
            _dualTimerBadge.Child = _dualTimerText;

            _vizPanel = new StackPanel {
                Orientation = Orientation.Horizontal, Height = 12,
                VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed,
                FlowDirection = FlowDirection.LeftToRight
            };
            for (int i = 0; i < 5; i++)
            {
                Border bar = new Border {
                    Width = 2.0, Height = 3, CornerRadius = new CornerRadius(1),
                    Background = Theme.AccentBrush, VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0.9, 0, 0.9, 0)
                };
                _vizBars[i] = bar;
                _vizPanel.Children.Add(bar);
            }
            _rightStat = new TextBlock {
                Text = "0%", FontSize = 10.5, FontWeight = FontWeights.Medium,
                Foreground = Theme.TextSecondary, VerticalAlignment = VerticalAlignment.Center
            };
            endSlot.Children.Add(_fileBadge);
            endSlot.Children.Add(_dualTimerBadge);
            endSlot.Children.Add(_vizPanel);
            endSlot.Children.Add(_rightStat);
            Grid.SetColumn(endSlot, 2);
            _normalGrid.Children.Add(endSlot);

            // Layer 2: Smart Notch 2.0 HUD with EXACT Star-Column WPF Progress Bar!
            _hudGrid = new Grid { Visibility = Visibility.Collapsed, FlowDirection = FlowDirection.LeftToRight };
            _hudGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _hudGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _hudGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _hudIconHost = new Border { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 7, 0) };
            Grid hudMid = new Grid { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 7, 0) };
            _hudLabel = new TextBlock {
                FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextPrimary,
                TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed
            };

            // Proportional Star-column track: immune to ActualWidth==0 & works across all sizes/DPIs!
            _hudBarTrack = new Border {
                Height = 5, CornerRadius = new CornerRadius(2.5),
                Background = Theme.TrackBg, VerticalAlignment = VerticalAlignment.Center,
                ClipToBounds = true, Visibility = Visibility.Collapsed
            };
            Grid barGrid = new Grid { FlowDirection = FlowDirection.LeftToRight };
            _hudFillCol = new ColumnDefinition { Width = new GridLength(0, GridUnitType.Star) };
            _hudEmptyCol = new ColumnDefinition { Width = new GridLength(100, GridUnitType.Star) };
            barGrid.ColumnDefinitions.Add(_hudFillCol);
            barGrid.ColumnDefinitions.Add(_hudEmptyCol);

            _hudBarFill = new Border {
                CornerRadius = new CornerRadius(2.5),
                Background = Theme.AccentBrush
            };
            Grid.SetColumn(_hudBarFill, 0);
            barGrid.Children.Add(_hudBarFill);
            _hudBarTrack.Child = barGrid;

            hudMid.Children.Add(_hudLabel);
            hudMid.Children.Add(_hudBarTrack);

            _hudValue = new TextBlock {
                FontSize = 10.5, FontWeight = FontWeights.Bold,
                Foreground = Theme.TextPrimary, VerticalAlignment = VerticalAlignment.Center
            };

            Grid.SetColumn(_hudIconHost, 0);
            Grid.SetColumn(hudMid, 1);
            Grid.SetColumn(_hudValue, 2);
            _hudGrid.Children.Add(_hudIconHost);
            _hudGrid.Children.Add(hudMid);
            _hudGrid.Children.Add(_hudValue);

            Children.Add(_normalGrid);
            Children.Add(_hudGrid);
        }

        public void SetLanguage(bool isFa)
        {
            _isFa = isFa;
            _normalGrid.FlowDirection = isFa ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        }

        public void ApplyTheme()
        {
            _clockLeft.Foreground = Theme.TextPrimary;
            _titleText.Foreground = Theme.TextPrimary;
            _idleDash.Background = Theme.BorderStrong;
            _timerDot.Fill = Theme.AccentBrush;
            _timerText.Foreground = Theme.TextPrimary;
            _fileBadge.Background = Theme.SurfaceSoft;
            _fileBadge.BorderBrush = Theme.BorderHairline;
            _fileBadgeIcon.Stroke = Theme.AccentBrush;
            _fileBadgeCount.Foreground = Theme.TextPrimary;
            _dualTimerBadge.Background = Theme.AccentSoftBg;
            _dualTimerBadge.BorderBrush = Theme.AccentBorder;
            _dualTimerText.Foreground = Theme.AccentBrush;
            _rightStat.Foreground = Theme.TextSecondary;
            _hudLabel.Foreground = Theme.TextPrimary;
            _hudBarTrack.Background = Theme.TrackBg;
            _hudValue.Foreground = Theme.TextPrimary;
            if (_artImage == null)
            {
                _artBox.Background = Theme.SurfaceHover;
                _artBox.Child = Icons.Make(Icons.Music, 9, Theme.AccentBrush, false);
            }
            if (_hasActiveHud && _lastNotif != null) ShowNotification(_lastNotif);
        }

        public void SetArtwork(BitmapImage img)
        {
            _artImage = img;
            if (img != null)
            {
                _artBox.Child = null;
                _artBox.Background = new ImageBrush(img) { Stretch = Stretch.UniformToFill };
            }
            else
            {
                _artBox.Background = Theme.SurfaceHover;
                _artBox.Child = Icons.Make(Icons.Music, 9, Theme.AccentBrush, false);
            }
        }

        public void SetFileShelfCount(int count)
        {
            _fileShelfCount = Math.Max(0, count);
            if (_fileShelfCount > 0)
            {
                _fileBadge.Visibility = Visibility.Visible;
                _fileBadgeCount.Text = _isFa ? JalaliHelper.ToFaDigits(_fileShelfCount.ToString()) : _fileShelfCount.ToString(CultureInfo.InvariantCulture);
            }
            else
            {
                _fileBadge.Visibility = Visibility.Collapsed;
            }
        }

        public void SetDragHover(bool hovering)
        {
            _dragHoverActive = hovering;
            if (hovering)
            {
                _normalGrid.Visibility = Visibility.Collapsed;
                _hudGrid.Visibility = Visibility.Visible;
                _hudIconHost.Child = Icons.Make(Icons.Folder, 13, Theme.AccentBrush, true);
                _hudBarTrack.Visibility = Visibility.Collapsed;
                _hudLabel.Visibility = Visibility.Visible;
                _hudLabel.Foreground = Theme.AccentBrush;
                _hudLabel.Text = _isFa ? "فایل را اینجا رها کنید" : "Drop files into Shelf";
                _hudValue.Text = "";
            }
            else if (!_hasActiveHud)
            {
                _hudGrid.Visibility = Visibility.Collapsed;
                _normalGrid.Visibility = Visibility.Visible;
            }
            else if (_lastNotif != null)
            {
                ShowNotification(_lastNotif);
            }
        }

        public void ShowNotification(NotchNotification notif)
        {
            if (notif == null) { ClearNotification(); return; }
            _lastNotif = notif;
            _hasActiveHud = true;
            _normalGrid.Visibility = Visibility.Collapsed;
            _hudGrid.Visibility = Visibility.Visible;

            Brush toneBrush = Theme.AccentBrush;
            if (notif.Tone == NotificationTone.Success) toneBrush = Theme.SuccessText;
            else if (notif.Tone == NotificationTone.Danger) toneBrush = Theme.DangerText;
            else if (notif.Tone == NotificationTone.Neutral) toneBrush = Theme.TextSecondary;

            string iconData = string.IsNullOrEmpty(notif.IconKey) ? Icons.Bell : notif.IconKey;
            _hudIconHost.Child = Icons.Make(iconData, 13, toneBrush, notif.IconStrokeOnly);

            if (notif.ShowProgressBar)
            {
                _hudLabel.Visibility = Visibility.Collapsed;
                _hudBarTrack.Visibility = Visibility.Visible;
                int v = Math.Max(0, Math.Min(100, notif.ProgressPercent));
                _hudBarFill.Background = toneBrush;
                _hudBarFill.Visibility = v <= 0 ? Visibility.Collapsed : Visibility.Visible;
                _hudFillCol.Width = new GridLength(v, GridUnitType.Star);
                _hudEmptyCol.Width = new GridLength(100 - v, GridUnitType.Star);
            }
            else
            {
                _hudBarTrack.Visibility = Visibility.Collapsed;
                _hudLabel.Visibility = Visibility.Visible;
                _hudLabel.Foreground = (notif.Tone == NotificationTone.Neutral) ? Theme.TextPrimary : toneBrush;
                _hudLabel.Text = notif.Title ?? "";
                _hudLabel.FlowDirection = StartsWithRtl(_hudLabel.Text) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            }

            _hudValue.Foreground = (notif.Tone == NotificationTone.Danger || notif.Tone == NotificationTone.Success) ? toneBrush : Theme.TextPrimary;
            _hudValue.Text = notif.ValueText ?? "";
        }

        public void ClearNotification()
        {
            _lastNotif = null;
            if (!_hasActiveHud) return;
            _hasActiveHud = false;
            if (!_dragHoverActive)
            {
                _hudGrid.Visibility = Visibility.Collapsed;
                _normalGrid.Visibility = Visibility.Visible;
            }
        }

        public void UpdateState(MediaSessionInfo media, bool timerRunning, int remainSec, string activeTaskTitle, SystemSnapshot sys)
        {
            bool isPlaying = media != null && media.Status == "Playing";
            _hasMediaPlaying = isPlaying;
            _hasTimerRunning = timerRunning;

            string hm = DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture);
            string timeStr = _isFa ? JalaliHelper.ToFaDigits(hm) : hm;
            string timerStr = JalaliHelper.FormatCountdown(remainSec, _isFa);

            _artBox.Visibility = isPlaying ? Visibility.Visible : Visibility.Collapsed;
            _clockLeft.Visibility = isPlaying ? Visibility.Collapsed : Visibility.Visible;
            if (_clockLeft.Text != timeStr) _clockLeft.Text = timeStr;

            if (isPlaying && media != null)
            {
                _idleDash.Visibility = Visibility.Collapsed;
                _timerChip.Visibility = Visibility.Collapsed;
                _titleText.Visibility = Visibility.Visible;
                string t = string.IsNullOrEmpty(media.Title) ? media.AppName : media.Title;
                if (_titleText.Text != t) _titleText.Text = t;
                _titleText.FlowDirection = StartsWithRtl(t) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            }
            else if (timerRunning)
            {
                _idleDash.Visibility = Visibility.Collapsed;
                _titleText.Visibility = Visibility.Collapsed;
                _timerChip.Visibility = Visibility.Visible;
                string chipTxt = string.IsNullOrEmpty(activeTaskTitle)
                    ? timerStr
                    : timerStr + " · " + (activeTaskTitle.Length > 10 ? activeTaskTitle.Substring(0, 9) + "…" : activeTaskTitle);
                if (_timerText.Text != chipTxt) _timerText.Text = chipTxt;
            }
            else
            {
                _titleText.Visibility = Visibility.Collapsed;
                _timerChip.Visibility = Visibility.Collapsed;
                _idleDash.Visibility = Visibility.Visible;
            }

            if (isPlaying)
            {
                _vizPanel.Visibility = Visibility.Visible;
                _rightStat.Visibility = Visibility.Collapsed;
                if (timerRunning)
                {
                    _dualTimerBadge.Visibility = Visibility.Visible;
                    if (_dualTimerText.Text != timerStr) _dualTimerText.Text = timerStr;
                }
                else
                {
                    _dualTimerBadge.Visibility = Visibility.Collapsed;
                }
            }
            else
            {
                _dualTimerBadge.Visibility = Visibility.Collapsed;
                _vizPanel.Visibility = Visibility.Collapsed;
                _rightStat.Visibility = Visibility.Visible;
                string rightTxt;
                if (sys != null)
                {
                    int cpu = (int)Math.Round(sys.CpuPercent);
                    rightTxt = _isFa ? JalaliHelper.ToFaDigits(cpu.ToString()) + "٪" : cpu + "%";
                    _rightStat.Foreground = Theme.TextSecondary;
                }
                else
                {
                    rightTxt = "•";
                    _rightStat.Foreground = Theme.TextMuted;
                }
                if (_rightStat.Text != rightTxt) _rightStat.Text = rightTxt;
            }
        }

        public void UpdateVisualizerBars(double[] specBuf, int[] indices, bool playing, bool paused)
        {
            if (_hasActiveHud || _dragHoverActive || _vizPanel.Visibility != Visibility.Visible) return;
            for (int i = 0; i < 5; i++)
            {
                double raw = paused ? 0.18 : (playing ? Math.Max(0.16, Math.Min(1.0, specBuf[indices[i]])) : 0.14);
                _vizBars[i].Height = Math.Max(2.5, raw * 12.0);
                _vizBars[i].Background = (playing && !paused) ? Theme.AccentBrush : Theme.TextMuted;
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
    }
}
