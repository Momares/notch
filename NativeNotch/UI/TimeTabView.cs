using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using NativeNotch.Services;

namespace NativeNotch.UI
{
    public class TimeTabView : Grid
    {
        public event Action StateChanged;
        public event Action<bool> TimerFinished;

        private bool _isFa = true;
        private int _calYear;
        private int _calMonth;
        private int _lastDay = -1;

        // Drift-free end-timestamp timer state
        private int _mode = 0; // 0=focus, 1=short, 2=long, 3=custom
        private int _customMins = 10;
        private int _totalSec = 25 * 60;
        private int _pausedRemainSec = 25 * 60;
        private DateTime _endUtc = DateTime.MinValue;
        private bool _running = false;
        private int _doneCount = 0;
        private string _activeTaskId = null;
        private string _activeTaskTitle = null;

        public bool IsRunning { get { return _running; } }
        public string ActiveTaskId { get { return _activeTaskId; } }
        public string ActiveTaskTitle { get { return _activeTaskTitle; } }
        public int RemainingSec
        {
            get
            {
                if (!_running) return _pausedRemainSec;
                int rem = (int)Math.Ceiling((_endUtc - DateTime.UtcNow).TotalSeconds);
                return Math.Max(0, rem);
            }
        }

        private readonly TextBlock _clockBigText;
        private readonly TextBlock _jalaliFullText;
        private readonly TextBlock _gregFullText;
        private readonly Border _calCard;
        private readonly NotchButton _prevMonthBtn;
        private readonly NotchButton _nextMonthBtn;
        private readonly TextBlock _calMonthTitle;
        private readonly NotchButton _calTodayBtn;
        private readonly TextBlock _calTodayLbl;
        private readonly Grid _calDaysGrid;
        private readonly TextBlock[] _wdLabels = new TextBlock[7];

        private readonly Border _pomoCard;
        private readonly Border _modesWrap;
        private readonly NotchButton[] _modeBtns = new NotchButton[4];
        private readonly TextBlock[] _modeLabels = new TextBlock[4];
        private readonly Ellipse _trackRing;
        private readonly System.Windows.Shapes.Path _arcPath;
        private readonly TextBlock _countdownText;
        private readonly TextBlock _subText;
        private readonly StackPanel _customRow;
        private readonly NotchButton _minusBtn;
        private readonly NotchButton _plusBtn;
        private readonly TextBlock _customValText;
        private readonly NotchButton _startBtn;
        private readonly TextBlock _startLabel;
        private readonly System.Windows.Shapes.Path _startIcon;
        private readonly NotchButton _resetBtn;

        public TimeTabView()
        {
            int jd;
            JalaliHelper.GetJalali(DateTime.Now, out _calYear, out _calMonth, out jd);

            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.28, GridUnitType.Star) });
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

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

            _calCard = new Border {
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
            _prevMonthBtn = new NotchButton(Icons.Make(Icons.ChevronRight, 11, Theme.TextPrimary, true), 22, 22, 6, Theme.SurfaceSoft, Theme.SurfaceHover, null);
            _prevMonthBtn.Clicked += delegate { ShiftCalendarMonth(-1); };
            _calMonthTitle = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextPrimary, MinWidth = 82, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0) };
            _nextMonthBtn = new NotchButton(Icons.Make(Icons.ChevronLeft, 11, Theme.TextPrimary, true), 22, 22, 6, Theme.SurfaceSoft, Theme.SurfaceHover, null);
            _nextMonthBtn.Clicked += delegate { ShiftCalendarMonth(1); };
            nav.Children.Add(_prevMonthBtn);
            nav.Children.Add(_calMonthTitle);
            nav.Children.Add(_nextMonthBtn);
            Grid.SetColumn(nav, 0);
            calHead.Children.Add(nav);

            _calTodayLbl = new TextBlock { Text = "امروز", FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.AccentBrush, Margin = new Thickness(7, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
            _calTodayBtn = new NotchButton(_calTodayLbl, 0, 22, 6, Brushes.Transparent, Theme.SurfaceHover, Theme.BorderHairline);
            _calTodayBtn.HorizontalAlignment = HorizontalAlignment.Right;
            _calTodayBtn.Visibility = Visibility.Collapsed;
            _calTodayBtn.Clicked += delegate {
                int curDay;
                JalaliHelper.GetJalali(DateTime.Now, out _calYear, out _calMonth, out curDay);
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
                _wdLabels[c] = wd;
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

            _calCard.Child = calInner;
            Grid.SetRow(_calCard, 1);
            left.Children.Add(_calCard);
            Grid.SetColumn(left, 0);
            Children.Add(left);

            // Right: Pomodoro Card
            _pomoCard = new Border {
                Background = Theme.Surface, BorderBrush = Theme.BorderHairline, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14), Padding = new Thickness(10)
            };
            Grid pomo = new Grid();
            pomo.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            pomo.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            pomo.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            pomo.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            _modesWrap = new Border { Background = Theme.SurfaceSoft, CornerRadius = new CornerRadius(9), Padding = new Thickness(3) };
            Grid modesGrid = new Grid();
            for (int i = 0; i < 4; i++)
            {
                int mIdx = i;
                modesGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                TextBlock ml = new TextBlock { FontSize = 10, FontWeight = FontWeights.Medium, Foreground = Theme.TextSecondary, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                _modeLabels[i] = ml;
                NotchButton mb = new NotchButton(ml, 0, 22, 7, Brushes.Transparent, Theme.SurfaceHover, null);
                mb.Clicked += delegate { SelectMode(mIdx); };
                _modeBtns[i] = mb;
                Grid.SetColumn(mb, i);
                modesGrid.Children.Add(mb);
            }
            _modesWrap.Child = modesGrid;
            Grid.SetRow(_modesWrap, 0);
            pomo.Children.Add(_modesWrap);

            Grid ringHost = new Grid { Width = 96, Height = 96, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            _trackRing = new Ellipse { Width = 86, Height = 86, Stroke = Theme.TrackBg, StrokeThickness = 4.5 };
            _arcPath = new System.Windows.Shapes.Path {
                Stroke = Theme.AccentBrush, StrokeThickness = 4.5,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                Width = 96, Height = 96
            };
            StackPanel readout = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            _countdownText = new TextBlock { Text = "25:00", FontSize = 19, FontWeight = FontWeights.Bold, Foreground = Theme.TextPrimary, HorizontalAlignment = HorizontalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };
            _subText = new TextBlock { Text = "تمرکز", FontSize = 10, Foreground = Theme.TextSecondary, HorizontalAlignment = HorizontalAlignment.Center };
            readout.Children.Add(_countdownText);
            readout.Children.Add(_subText);

            ringHost.Children.Add(_trackRing);
            ringHost.Children.Add(_arcPath);
            ringHost.Children.Add(readout);
            Grid.SetRow(ringHost, 1);
            pomo.Children.Add(ringHost);

            _customRow = new StackPanel {
                Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 6), Visibility = Visibility.Collapsed,
                FlowDirection = FlowDirection.LeftToRight
            };
            _minusBtn = new NotchButton(new TextBlock { Text = "-", FontSize = 14, Foreground = Theme.TextPrimary, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }, 24, 22, 6, Theme.SurfaceHover, Theme.BorderStrong, Theme.BorderHairline);
            _minusBtn.Clicked += delegate { ChangeCustomMinutes(-1); };
            _customValText = new TextBlock { FontSize = 11, Foreground = Theme.TextPrimary, MinWidth = 56, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0) };
            _plusBtn = new NotchButton(new TextBlock { Text = "+", FontSize = 14, Foreground = Theme.TextPrimary, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }, 24, 22, 6, Theme.SurfaceHover, Theme.BorderStrong, Theme.BorderHairline);
            _plusBtn.Clicked += delegate { ChangeCustomMinutes(1); };
            _customRow.Children.Add(_minusBtn);
            _customRow.Children.Add(_customValText);
            _customRow.Children.Add(_plusBtn);
            Grid.SetRow(_customRow, 2);
            pomo.Children.Add(_customRow);

            Grid pomoActions = new Grid();
            pomoActions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pomoActions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel startSp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            _startIcon = Icons.Make(Icons.Play, 12, Theme.AccentDarkText, false);
            _startIcon.Margin = new Thickness(0, 0, 6, 0);
            _startLabel = new TextBlock { Text = "شروع", FontSize = 12, FontWeight = FontWeights.Bold, Foreground = Theme.AccentDarkText, VerticalAlignment = VerticalAlignment.Center };
            startSp.Children.Add(_startIcon);
            startSp.Children.Add(_startLabel);

            _startBtn = new NotchButton(startSp, 0, 30, 9, Theme.AccentBrush, Theme.AccentBrush, null);
            _startBtn.Margin = new Thickness(0, 0, 6, 0);
            _startBtn.Clicked += ToggleTimer;

            _resetBtn = new NotchButton(Icons.Make(Icons.Reset, 14, Theme.TextPrimary, true), 30, 30, 9, Theme.Obsidian, Theme.SurfaceHover, Theme.BorderHairline);
            _resetBtn.Clicked += ResetTimer;

            Grid.SetColumn(_startBtn, 0);
            Grid.SetColumn(_resetBtn, 1);
            pomoActions.Children.Add(_startBtn);
            pomoActions.Children.Add(_resetBtn);
            Grid.SetRow(pomoActions, 3);
            pomo.Children.Add(pomoActions);

            _pomoCard.Child = pomo;
            Grid.SetColumn(_pomoCard, 2);
            Children.Add(_pomoCard);

            UpdateClockAndCalendar();
            UpdateTimerVisual();
        }

        public void SetLanguage(bool isFa)
        {
            _isFa = isFa;
            _modeLabels[0].Text = isFa ? "تمرکز" : "Focus";
            _modeLabels[1].Text = isFa ? "استراحت" : "Short";
            _modeLabels[2].Text = isFa ? "طولانی" : "Long";
            _modeLabels[3].Text = isFa ? "دلخواه" : "Custom";
            _calTodayLbl.Text = isFa ? "امروز" : "Today";
            UpdateClockAndCalendar();
            UpdateTimerVisual();
        }

        public void ApplyTheme()
        {
            _clockBigText.Foreground = Theme.TextPrimary;
            _jalaliFullText.Foreground = Theme.TextPrimary;
            _gregFullText.Foreground = Theme.TextSecondary;
            _calCard.Background = Theme.Surface;
            _calCard.BorderBrush = Theme.BorderHairline;
            _calMonthTitle.Foreground = Theme.TextPrimary;
            _calTodayLbl.Foreground = Theme.AccentBrush;
            _calTodayBtn.SetColors(Brushes.Transparent, Theme.SurfaceHover, Theme.BorderHairline);
            _prevMonthBtn.SetColors(Theme.SurfaceSoft, Theme.SurfaceHover, null);
            _prevMonthBtn.Child = Icons.Make(Icons.ChevronRight, 11, Theme.TextPrimary, true);
            _nextMonthBtn.SetColors(Theme.SurfaceSoft, Theme.SurfaceHover, null);
            _nextMonthBtn.Child = Icons.Make(Icons.ChevronLeft, 11, Theme.TextPrimary, true);
            for (int c = 0; c < 7; c++) _wdLabels[c].Foreground = (c == 6) ? Theme.FridayText : Theme.TextMuted;

            _pomoCard.Background = Theme.Surface;
            _pomoCard.BorderBrush = Theme.BorderHairline;
            _modesWrap.Background = Theme.SurfaceSoft;
            _trackRing.Stroke = Theme.TrackBg;
            _arcPath.Stroke = Theme.AccentBrush;
            _countdownText.Foreground = Theme.TextPrimary;
            _subText.Foreground = Theme.TextSecondary;
            _customValText.Foreground = Theme.TextPrimary;
            _minusBtn.SetColors(Theme.SurfaceHover, Theme.BorderStrong, Theme.BorderHairline);
            _plusBtn.SetColors(Theme.SurfaceHover, Theme.BorderStrong, Theme.BorderHairline);
            _resetBtn.SetColors(Theme.Obsidian, Theme.SurfaceHover, Theme.BorderHairline);
            _resetBtn.Child = Icons.Make(Icons.Reset, 14, Theme.TextPrimary, true);

            RebuildCalendarGrid();
            UpdateTimerVisual();
        }

        public void Tick()
        {
            UpdateClockAndCalendar();
            if (_running)
            {
                int rem = RemainingSec;
                if (rem <= 0)
                {
                    _running = false;
                    _pausedRemainSec = 0;
                    bool wasTask = !string.IsNullOrEmpty(_activeTaskId);
                    if (_mode == 0 || wasTask) _doneCount++;
                    _activeTaskId = null;
                    _activeTaskTitle = null;
                    UpdateTimerVisual();
                    SoundChime.PlayGentleChime();
                    if (StateChanged != null) StateChanged();
                    if (TimerFinished != null) TimerFinished(wasTask);
                }
                else
                {
                    UpdateTimerVisual();
                }
            }
        }

        // Fixed bug: resuming the SAME paused task continues from remaining time instead of resetting!
        public void StartOrResumeTaskTimebox(TodoItem item)
        {
            if (item == null) return;
            if (_activeTaskId == item.Id)
            {
                if (_running)
                {
                    // Pause cleanly preserving remaining time
                    _pausedRemainSec = RemainingSec;
                    _running = false;
                }
                else
                {
                    // Resume from remaining time (or full if already 0)
                    if (_pausedRemainSec <= 0) _pausedRemainSec = _totalSec;
                    _endUtc = DateTime.UtcNow.AddSeconds(_pausedRemainSec);
                    _running = true;
                }
                UpdateTimerVisual();
                if (StateChanged != null) StateChanged();
                return;
            }

            // Switching to a new task timebox
            int mins = item.TimeBoxMinutes > 0 ? item.TimeBoxMinutes : 25;
            _activeTaskId = item.Id;
            _activeTaskTitle = item.Title;
            _mode = 3;
            _customMins = mins;
            _totalSec = mins * 60;
            _pausedRemainSec = _totalSec;
            _endUtc = DateTime.UtcNow.AddSeconds(_totalSec);
            _running = true;
            UpdateTimerVisual();
            if (StateChanged != null) StateChanged();
        }

        private void SelectMode(int mode)
        {
            _mode = mode;
            _activeTaskId = null;
            _activeTaskTitle = null;
            int mins = mode == 0 ? 25 : (mode == 1 ? 5 : (mode == 2 ? 15 : _customMins));
            _totalSec = mins * 60;
            _pausedRemainSec = _totalSec;
            _running = false;
            UpdateTimerVisual();
            if (StateChanged != null) StateChanged();
        }

        private void ChangeCustomMinutes(int delta)
        {
            _customMins = Math.Max(1, Math.Min(120, _customMins + delta));
            if (_mode == 3)
            {
                _totalSec = _customMins * 60;
                _pausedRemainSec = _totalSec;
                _running = false;
            }
            UpdateTimerVisual();
        }

        private void ToggleTimer()
        {
            if (_running)
            {
                _pausedRemainSec = RemainingSec;
                _running = false;
            }
            else
            {
                if (_pausedRemainSec <= 0) _pausedRemainSec = _totalSec;
                _endUtc = DateTime.UtcNow.AddSeconds(_pausedRemainSec);
                _running = true;
            }
            UpdateTimerVisual();
            if (StateChanged != null) StateChanged();
        }

        private void ResetTimer()
        {
            _running = false;
            _pausedRemainSec = _totalSec;
            _activeTaskId = null;
            _activeTaskTitle = null;
            UpdateTimerVisual();
            if (StateChanged != null) StateChanged();
        }

        private void UpdateClockAndCalendar()
        {
            DateTime now = DateTime.Now;
            string hms = now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            string formatted = _isFa ? JalaliHelper.ToFaDigits(hms) : hms;
            if (_clockBigText.Text != formatted) _clockBigText.Text = formatted;
            string jf = JalaliHelper.FormatJalaliFull(now);
            if (_jalaliFullText.Text != jf) _jalaliFullText.Text = jf;
            string gf = JalaliHelper.FormatGregorianCompact(now);
            if (_gregFullText.Text != gf) _gregFullText.Text = gf;

            if (now.Day != _lastDay)
            {
                _lastDay = now.Day;
                RebuildCalendarGrid();
            }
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
                    Background = cell.IsToday ? Theme.AccentBrush : Brushes.Transparent,
                    Margin = new Thickness(1)
                };
                TextBlock tb = new TextBlock {
                    Text = JalaliHelper.ToFaDigits(cell.Day.ToString()),
                    FontSize = 10.5,
                    FontWeight = cell.IsToday ? FontWeights.Bold : FontWeights.Normal,
                    Foreground = cell.IsToday ? Theme.AccentDarkText : (cell.IsFriday ? Theme.FridayText : Theme.TextPrimary),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                b.Child = tb;
                Grid.SetRow(b, r);
                Grid.SetColumn(b, c);
                _calDaysGrid.Children.Add(b);
            }
        }

        private void UpdateTimerVisual()
        {
            for (int i = 0; i < 4; i++)
            {
                bool active = (i == _mode);
                _modeBtns[i].SetColors(active ? Theme.SurfaceHover : Brushes.Transparent, Theme.SurfaceHover, null);
                _modeLabels[i].Foreground = active ? Theme.TextPrimary : Theme.TextSecondary;
                _modeLabels[i].FontWeight = active ? FontWeights.SemiBold : FontWeights.Medium;
            }

            int rem = RemainingSec;
            _countdownText.Text = JalaliHelper.FormatCountdown(rem, _isFa);

            string[] modeNamesFa = new string[] { "تمرکز", "استراحت", "طولانی", "دلخواه" };
            string[] modeNamesEn = new string[] { "Focus", "Short", "Long", "Custom" };
            if (!string.IsNullOrEmpty(_activeTaskTitle))
            {
                _subText.Text = _activeTaskTitle.Length > 14 ? _activeTaskTitle.Substring(0, 13) + "…" : _activeTaskTitle;
            }
            else
            {
                _subText.Text = _doneCount > 0
                    ? (_isFa ? JalaliHelper.ToFaDigits(_doneCount.ToString()) + " دوره" : _doneCount + " done")
                    : (_isFa ? modeNamesFa[_mode] : modeNamesEn[_mode]);
            }

            _customRow.Visibility = (_mode == 3 && !_running && string.IsNullOrEmpty(_activeTaskId)) ? Visibility.Visible : Visibility.Collapsed;
            _customValText.Text = _isFa ? JalaliHelper.ToFaDigits(_customMins.ToString()) + " دقیقه" : _customMins + " min";

            _startLabel.Text = _running ? (_isFa ? "توقف" : "Pause") : (_isFa ? "شروع" : "Start");
            _startLabel.Foreground = _running ? Theme.TextPrimary : Theme.AccentDarkText;
            _startIcon.Data = Geometry.Parse(_running ? Icons.Pause : Icons.Play);
            _startIcon.Fill = _running ? Theme.TextPrimary : Theme.AccentDarkText;
            _startBtn.SetColors(_running ? Theme.SurfaceHover : Theme.AccentBrush, _running ? Theme.BorderStrong : Theme.AccentBrush, null);

            double progress = _totalSec > 0 ? Math.Max(0, Math.Min(1.0, 1.0 - (double)rem / _totalSec)) : 0;
            _arcPath.Data = BuildArcGeometry(48, 48, 43, progress);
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
    }
}
