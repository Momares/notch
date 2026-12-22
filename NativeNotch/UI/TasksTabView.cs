using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using NativeNotch.Services;

namespace NativeNotch.UI
{
    public class TasksTabView : Grid
    {
        private readonly ProductivityService _svc;
        private readonly Action<TodoItem> _onStartTimebox;
        private readonly Action _onInputFocus;

        private bool _isFa = true;
        private string _activeTimeboxId = null;

        // New Todo composer state
        private int _newDurationIdx = 2; // default 25 min!
        private static readonly int[] DurationPresets = new int[] { 0, 15, 25, 45, 60 };
        private int _slotOffsetSteps = 0; // 0 = no time slot, 1..6 = next 30-min slots

        // UI references
        private Border _todoCard;
        private Border _habitCard;
        private NotchButton _addTodoBtn;
        private NotchButton _addHabitBtn;
        private TextBlock _todoHeaderTitle;
        private TextBlock _todoCountLabel;
        private NotchButton _clearDoneBtn;
        private TextBlock _clearDoneLbl;
        private NotchTextInput _todoInput;
        private NotchButton _durChipBtn;
        private TextBlock _durChipLbl;
        private NotchButton _slotChipBtn;
        private TextBlock _slotChipLbl;
        private StackPanel _todoListPanel;
        private TextBlock _todoEmptyText;

        private TextBlock _habitHeaderTitle;
        private TextBlock _habitCountLabel;
        private NotchTextInput _habitInput;
        private StackPanel _habitListPanel;
        private TextBlock _habitEmptyText;

        public TasksTabView(ProductivityService svc, Action<TodoItem> onStartTimebox, Action onInputFocus)
        {
            _svc = svc;
            _onStartTimebox = onStartTimebox;
            _onInputFocus = onInputFocus;

            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.42, GridUnitType.Star) });
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });

            _todoCard = BuildTodoColumn();
            Grid.SetColumn(_todoCard, 0);
            Children.Add(_todoCard);

            _habitCard = BuildHabitColumn();
            Grid.SetColumn(_habitCard, 2);
            Children.Add(_habitCard);

            RefreshAll();
        }

        private Border BuildTodoColumn()
        {
            Border card = new Border {
                Background = Theme.Surface,
                BorderBrush = Theme.BorderHairline,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(10, 9, 10, 9)
            };

            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // header
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // input
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // list

            // Header
            Grid head = new Grid { Margin = new Thickness(0, 0, 0, 7) };
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel hLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _todoHeaderTitle = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextPrimary, Margin = new Thickness(0, 0, 6, 0) };
            _todoCountLabel = new TextBlock { FontSize = 10.5, Foreground = Theme.TextMuted, VerticalAlignment = VerticalAlignment.Center };
            hLeft.Children.Add(_todoHeaderTitle);
            hLeft.Children.Add(_todoCountLabel);
            Grid.SetColumn(hLeft, 0);
            head.Children.Add(hLeft);

            _clearDoneLbl = new TextBlock { FontSize = 10, Foreground = Theme.TextSecondary, Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            _clearDoneBtn = new NotchButton(_clearDoneLbl, 0, 20, 6, Brushes.Transparent, Theme.SurfaceHover, Theme.BorderHairline);
            _clearDoneBtn.Visibility = Visibility.Collapsed;
            _clearDoneBtn.Clicked += delegate {
                _svc.ClearCompletedTodos();
                RefreshTodos();
            };
            Grid.SetColumn(_clearDoneBtn, 1);
            head.Children.Add(_clearDoneBtn);
            Grid.SetRow(head, 0);
            g.Children.Add(head);

            // Add Todo + Timebox Composer
            StackPanel composer = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };

            Grid inputRow = new Grid { Margin = new Thickness(0, 0, 0, 5) };
            inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(5) });
            inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _todoInput = new NotchTextInput("کار جدید...", 28);
            _todoInput.Box.PreviewMouseLeftButtonDown += delegate { if (_onInputFocus != null) _onInputFocus(); };
            _todoInput.Box.KeyDown += delegate(object s, KeyEventArgs e) {
                if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    SubmitNewTodo();
                }
            };
            Grid.SetColumn(_todoInput, 0);
            inputRow.Children.Add(_todoInput);

            _addTodoBtn = new NotchButton(Icons.Make(Icons.Plus, 13, Theme.AccentDarkText, true), 28, 28, 8, Theme.AccentBrush, Theme.AccentBrush, null);
            _addTodoBtn.Clicked += SubmitNewTodo;
            Grid.SetColumn(_addTodoBtn, 2);
            inputRow.Children.Add(_addTodoBtn);

            // Timeboxing quick chips
            StackPanel tbRow = new StackPanel { Orientation = Orientation.Horizontal };
            _durChipLbl = new TextBlock { FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextPrimary, Margin = new Thickness(7, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
            _durChipBtn = new NotchButton(_durChipLbl, 0, 21, 6, Theme.SurfaceSoft, Theme.SurfaceHover, Theme.BorderHairline);
            _durChipBtn.Margin = new Thickness(0, 0, 5, 0);
            _durChipBtn.Clicked += delegate {
                _newDurationIdx = (_newDurationIdx + 1) % DurationPresets.Length;
                UpdateComposerChips();
            };

            _slotChipLbl = new TextBlock { FontSize = 10, Foreground = Theme.TextSecondary, Margin = new Thickness(7, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
            _slotChipBtn = new NotchButton(_slotChipLbl, 0, 21, 6, Theme.Obsidian, Theme.SurfaceHover, Theme.BorderHairline);
            _slotChipBtn.Clicked += delegate {
                _slotOffsetSteps = (_slotOffsetSteps + 1) % 7;
                UpdateComposerChips();
            };

            tbRow.Children.Add(_durChipBtn);
            tbRow.Children.Add(_slotChipBtn);

            composer.Children.Add(inputRow);
            composer.Children.Add(tbRow);
            Grid.SetRow(composer, 1);
            g.Children.Add(composer);

            // List
            Grid listHost = new Grid();
            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            _todoListPanel = new StackPanel();
            sv.Content = _todoListPanel;

            _todoEmptyText = new TextBlock {
                FontSize = 11,
                Foreground = Theme.TextMuted,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(8),
                Visibility = Visibility.Collapsed
            };
            listHost.Children.Add(sv);
            listHost.Children.Add(_todoEmptyText);
            Grid.SetRow(listHost, 2);
            g.Children.Add(listHost);

            card.Child = g;
            return card;
        }

        private Border BuildHabitColumn()
        {
            Border card = new Border {
                Background = Theme.Surface,
                BorderBrush = Theme.BorderHairline,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(10, 9, 10, 9)
            };

            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Grid head = new Grid { Margin = new Thickness(0, 0, 0, 7) };
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _habitHeaderTitle = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextPrimary };
            _habitCountLabel = new TextBlock { FontSize = 10.5, Foreground = Theme.TextSecondary, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(_habitHeaderTitle, 0);
            Grid.SetColumn(_habitCountLabel, 1);
            head.Children.Add(_habitHeaderTitle);
            head.Children.Add(_habitCountLabel);
            Grid.SetRow(head, 0);
            g.Children.Add(head);

            // Add Habit Input
            Grid inputRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(5) });
            inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _habitInput = new NotchTextInput("عادت روزانه...", 28);
            _habitInput.Box.PreviewMouseLeftButtonDown += delegate { if (_onInputFocus != null) _onInputFocus(); };
            _habitInput.Box.KeyDown += delegate(object s, KeyEventArgs e) {
                if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    SubmitNewHabit();
                }
            };
            Grid.SetColumn(_habitInput, 0);
            inputRow.Children.Add(_habitInput);

            _addHabitBtn = new NotchButton(Icons.Make(Icons.Plus, 13, Theme.TextPrimary, true), 28, 28, 8, Theme.SurfaceHover, Theme.BorderStrong, Theme.BorderHairline);
            _addHabitBtn.Clicked += SubmitNewHabit;
            Grid.SetColumn(_addHabitBtn, 2);
            inputRow.Children.Add(_addHabitBtn);
            Grid.SetRow(inputRow, 1);
            g.Children.Add(inputRow);

            // Habit list
            Grid listHost = new Grid();
            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            _habitListPanel = new StackPanel();
            sv.Content = _habitListPanel;

            _habitEmptyText = new TextBlock {
                FontSize = 11,
                Foreground = Theme.TextMuted,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(8),
                Visibility = Visibility.Collapsed
            };
            listHost.Children.Add(sv);
            listHost.Children.Add(_habitEmptyText);
            Grid.SetRow(listHost, 2);
            g.Children.Add(listHost);

            card.Child = g;
            return card;
        }

        private string ComputeSelectedSlotTime()
        {
            if (_slotOffsetSteps <= 0) return "";
            DateTime now = DateTime.Now;
            int mins = now.Minute < 30 ? 30 : 60;
            DateTime baseSlot = new DateTime(now.Year, now.Month, now.Day, now.Hour, 0, 0).AddMinutes(mins);
            DateTime target = baseSlot.AddMinutes((_slotOffsetSteps - 1) * 30);
            return target.ToString("HH:mm", CultureInfo.InvariantCulture);
        }

        private void SubmitNewTodo()
        {
            string title = _todoInput.Box.Text.Trim();
            if (title.Length == 0) return;
            int mins = DurationPresets[_newDurationIdx];
            string slot = ComputeSelectedSlotTime();
            _svc.AddTodo(title, mins, slot);
            _todoInput.Box.Text = "";
            _slotOffsetSteps = 0;
            UpdateComposerChips();
            RefreshTodos();
        }

        private void SubmitNewHabit()
        {
            string title = _habitInput.Box.Text.Trim();
            if (title.Length == 0) return;
            _svc.AddHabit(title);
            _habitInput.Box.Text = "";
            RefreshHabits();
        }

        public void SetLanguage(bool isFa)
        {
            _isFa = isFa;
            _todoHeaderTitle.Text = isFa ? "تودو و تایم‌باکس" : "To-Do & Timebox";
            _clearDoneLbl.Text = isFa ? "پاک کردن انجام‌شده‌ها" : "Clear done";
            _todoInput.Placeholder.Text = isFa ? "کار جدید بنویسید..." : "Add a task...";
            _todoEmptyText.Text = isFa
                ? "هنوز کاری ثبت نشده است. بالا یک کار بنویسید و مدت تایم‌باکس را انتخاب کنید."
                : "No tasks yet. Type a task above and pick a timebox duration.";

            _habitHeaderTitle.Text = isFa ? "عادت‌های امروز" : "Daily Habits";
            _habitInput.Placeholder.Text = isFa ? "عادت روزانه جدید..." : "New daily habit...";
            _habitEmptyText.Text = isFa
                ? "عادت‌های روزانه‌تان را اضافه کنید تا زنجیره ۷ روزه آن‌ها را ببینید."
                : "Add daily habits to track your 7-day consistency.";

            UpdateComposerChips();
            RefreshAll();
        }

        public void ApplyTheme()
        {
            _todoCard.Background = Theme.Surface;
            _todoCard.BorderBrush = Theme.BorderHairline;
            _habitCard.Background = Theme.Surface;
            _habitCard.BorderBrush = Theme.BorderHairline;
            _todoHeaderTitle.Foreground = Theme.TextPrimary;
            _todoCountLabel.Foreground = Theme.TextMuted;
            _clearDoneLbl.Foreground = Theme.TextSecondary;
            _clearDoneBtn.SetColors(Brushes.Transparent, Theme.SurfaceHover, Theme.BorderHairline);
            _todoInput.ApplyTheme();
            _addTodoBtn.SetColors(Theme.AccentBrush, Theme.AccentBrush, null);
            _addTodoBtn.Child = Icons.Make(Icons.Plus, 13, Theme.AccentDarkText, true);
            _todoEmptyText.Foreground = Theme.TextMuted;

            _habitHeaderTitle.Foreground = Theme.TextPrimary;
            _habitCountLabel.Foreground = Theme.TextSecondary;
            _habitInput.ApplyTheme();
            _addHabitBtn.SetColors(Theme.SurfaceHover, Theme.BorderStrong, Theme.BorderHairline);
            _addHabitBtn.Child = Icons.Make(Icons.Plus, 13, Theme.TextPrimary, true);
            _habitEmptyText.Foreground = Theme.TextMuted;

            UpdateComposerChips();
            RefreshAll();
        }

        public void SetActiveTimeboxId(string todoId)
        {
            _activeTimeboxId = todoId;
            RefreshTodos();
        }

        private void UpdateComposerChips()
        {
            int mins = DurationPresets[_newDurationIdx];

            if (mins > 0)
            {
                _durChipLbl.Text = _isFa
                    ? "تایم‌باکس: " + JalaliHelper.ToFaDigits(mins.ToString()) + " دقیقه"
                    : "Box: " + mins + "m";
                _durChipLbl.Foreground = Theme.TextPrimary;
                _durChipBtn.SetColors(Theme.AccentSoftBg, Theme.SurfaceHover, Theme.AccentBorder);
            }
            else
            {
                _durChipLbl.Text = _isFa ? "بدون تایم‌باکس" : "No timebox";
                _durChipLbl.Foreground = Theme.TextSecondary;
                _durChipBtn.SetColors(Theme.Obsidian, Theme.SurfaceHover, Theme.BorderHairline);
            }

            string slot = ComputeSelectedSlotTime();
            if (!string.IsNullOrEmpty(slot))
            {
                _slotChipLbl.Text = _isFa ? "ساعت " + JalaliHelper.ToFaDigits(slot) : "@ " + slot;
                _slotChipLbl.Foreground = Theme.TextPrimary;
                _slotChipBtn.SetColors(Theme.AccentSoftBg, Theme.SurfaceHover, Theme.AccentBorder);
            }
            else
            {
                _slotChipLbl.Text = _isFa ? "+ زمان شروع" : "+ Start time";
                _slotChipLbl.Foreground = Theme.TextSecondary;
                _slotChipBtn.SetColors(Theme.Obsidian, Theme.SurfaceHover, Theme.BorderHairline);
            }
        }

        public void RefreshAll()
        {
            RefreshTodos();
            RefreshHabits();
        }

        private void RefreshTodos()
        {
            _todoListPanel.Children.Clear();
            var list = _svc.Data.Todos;
            int doneCount = 0;
            for (int i = 0; i < list.Count; i++) if (list[i].Done) doneCount++;

            _todoCountLabel.Text = list.Count == 0
                ? ""
                : (_isFa
                    ? "(" + JalaliHelper.ToFaDigits(doneCount.ToString()) + "/" + JalaliHelper.ToFaDigits(list.Count.ToString()) + ")"
                    : "(" + doneCount + "/" + list.Count + ")");
            _clearDoneBtn.Visibility = doneCount > 0 ? Visibility.Visible : Visibility.Collapsed;

            if (list.Count == 0)
            {
                _todoEmptyText.Visibility = Visibility.Visible;
                return;
            }
            _todoEmptyText.Visibility = Visibility.Collapsed;

            for (int i = 0; i < list.Count; i++)
            {
                TodoItem item = list[i];
                _todoListPanel.Children.Add(BuildTodoRow(item));
            }
        }

        private Border BuildTodoRow(TodoItem item)
        {
            string id = item.Id;
            bool isRunningBox = (!string.IsNullOrEmpty(_activeTimeboxId) && _activeTimeboxId == item.Id);

            Border row = new Border {
                Background = isRunningBox ? Theme.AccentSoftBg : Theme.Obsidian,
                BorderBrush = isRunningBox ? Theme.AccentBorder : Theme.BorderHairline,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(7, 5, 7, 5),
                Margin = new Thickness(0, 0, 0, 5)
            };

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // checkbox
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // title + timebox
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // play + del

            // Checkbox
            UIElement checkContent = item.Done ? (UIElement)Icons.Make(Icons.Check, 11, Theme.AccentDarkText, true) : null;
            NotchButton chk = new NotchButton(
                checkContent, 18, 18, 9,
                item.Done ? Theme.AccentBrush : Brushes.Transparent,
                item.Done ? Theme.AccentBrush : Theme.SurfaceHover,
                item.Done ? Theme.AccentBrush : Theme.BorderStrong
            );
            chk.VerticalAlignment = VerticalAlignment.Center;
            chk.Margin = new Thickness(0, 0, 7, 0);
            chk.Clicked += delegate {
                _svc.ToggleTodo(id);
                RefreshTodos();
            };
            Grid.SetColumn(chk, 0);
            g.Children.Add(chk);

            // Title & Timebox subtitle
            StackPanel body = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            TextBlock titleTb = new TextBlock {
                Text = item.Title,
                FontSize = 11.5,
                FontWeight = item.Done ? FontWeights.Normal : FontWeights.Medium,
                Foreground = item.Done ? Theme.TextMuted : Theme.TextPrimary,
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextDecorations = item.Done ? TextDecorations.Strikethrough : null
            };
            body.Children.Add(titleTb);

            if (item.TimeBoxMinutes > 0 || !string.IsNullOrEmpty(item.StartTime))
            {
                string meta = "";
                if (!string.IsNullOrEmpty(item.StartTime))
                    meta += _isFa ? JalaliHelper.ToFaDigits(item.StartTime) : item.StartTime;
                if (item.TimeBoxMinutes > 0)
                {
                    if (meta.Length > 0) meta += " · ";
                    meta += _isFa
                        ? JalaliHelper.ToFaDigits(item.TimeBoxMinutes.ToString()) + " دقیقه"
                        : item.TimeBoxMinutes + " min";
                }
                TextBlock metaTb = new TextBlock {
                    Text = meta,
                    FontSize = 9.5,
                    Foreground = isRunningBox ? Theme.AccentBrush : Theme.TextSecondary,
                    Cursor = Cursors.Hand
                };
                metaTb.MouseLeftButtonUp += delegate {
                    _svc.CycleTodoTimeBox(id);
                    RefreshTodos();
                };
                body.Children.Add(metaTb);
            }
            Grid.SetColumn(body, 1);
            g.Children.Add(body);

            // Actions: Start Timebox + Delete
            StackPanel acts = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
            if (!item.Done)
            {
                NotchButton focusBtn = new NotchButton(
                    Icons.Make(Icons.Play, 10, isRunningBox ? Theme.AccentDarkText : Theme.TextPrimary, false),
                    22, 22, 7,
                    isRunningBox ? Theme.AccentBrush : Theme.Obsidian,
                    isRunningBox ? Theme.AccentBrush : Theme.SurfaceHover,
                    isRunningBox ? Theme.AccentBrush : Theme.BorderHairline
                );
                focusBtn.ToolTip = _isFa ? "شروع تایم‌باکس در ناتچ" : "Start Timebox";
                focusBtn.Margin = new Thickness(0, 0, 4, 0);
                TodoItem captured = item;
                focusBtn.Clicked += delegate {
                    if (_onStartTimebox != null) _onStartTimebox(captured);
                };
                acts.Children.Add(focusBtn);
            }

            NotchButton delBtn = new NotchButton(Icons.Make(Icons.CloseX, 9, Theme.TextMuted, true), 20, 20, 6, Brushes.Transparent, Theme.DangerBg, null);
            delBtn.ToolTip = _isFa ? "حذف" : "Delete";
            delBtn.Clicked += delegate {
                _svc.DeleteTodo(id);
                RefreshTodos();
            };
            acts.Children.Add(delBtn);

            Grid.SetColumn(acts, 2);
            g.Children.Add(acts);

            row.Child = g;
            return row;
        }

        private void RefreshHabits()
        {
            _habitListPanel.Children.Clear();
            var list = _svc.Data.Habits;
            DateTime today = DateTime.Now;
            string todayKey = ProductivityService.DateKey(today);

            int doneToday = 0;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].IsDoneOn(todayKey)) doneToday++;
            }

            _habitCountLabel.Text = list.Count == 0
                ? ""
                : (_isFa
                    ? JalaliHelper.ToFaDigits(doneToday.ToString()) + "/" + JalaliHelper.ToFaDigits(list.Count.ToString())
                    : doneToday + "/" + list.Count);

            if (list.Count == 0)
            {
                _habitEmptyText.Visibility = Visibility.Visible;
                return;
            }
            _habitEmptyText.Visibility = Visibility.Collapsed;

            for (int i = 0; i < list.Count; i++)
            {
                _habitListPanel.Children.Add(BuildHabitRow(list[i], today, todayKey));
            }
        }

        private Border BuildHabitRow(HabitItem habit, DateTime today, string todayKey)
        {
            string id = habit.Id;
            bool doneToday = habit.IsDoneOn(todayKey);
            int streak = habit.GetStreak(today);

            Border row = new Border {
                Background = doneToday ? Theme.AccentSoftBg : Theme.Obsidian,
                BorderBrush = doneToday ? Theme.AccentBorder : Theme.BorderHairline,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(7, 5, 7, 5),
                Margin = new Thickness(0, 0, 0, 5)
            };

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            UIElement checkContent = doneToday ? (UIElement)Icons.Make(Icons.Check, 11, Theme.AccentDarkText, true) : null;
            NotchButton chk = new NotchButton(
                checkContent, 20, 20, 10,
                doneToday ? Theme.AccentBrush : Brushes.Transparent,
                doneToday ? Theme.AccentBrush : Theme.SurfaceHover,
                doneToday ? Theme.AccentBrush : Theme.BorderStrong
            );
            chk.VerticalAlignment = VerticalAlignment.Center;
            chk.Margin = new Thickness(0, 0, 7, 0);
            chk.Clicked += delegate {
                _svc.ToggleHabitToday(id);
                RefreshHabits();
            };
            Grid.SetColumn(chk, 0);
            g.Children.Add(chk);

            // Title + 7-day consistency strip
            StackPanel body = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            TextBlock titleTb = new TextBlock {
                Text = habit.Title,
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                Foreground = Theme.TextPrimary,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            body.Children.Add(titleTb);

            StackPanel weekRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            StackPanel dots = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Center };
            for (int d = 6; d >= 0; d--)
            {
                string key = ProductivityService.DateKey(today.AddDays(-d));
                bool hit = habit.IsDoneOn(key);
                Border dot = new Border {
                    Width = (d == 0) ? 7 : 5.5,
                    Height = 5.5,
                    CornerRadius = new CornerRadius(2.5),
                    Background = hit ? Theme.AccentBrush : Theme.TrackBg,
                    Margin = new Thickness(0, 0, 2.5, 0)
                };
                dots.Children.Add(dot);
            }
            weekRow.Children.Add(dots);

            if (streak > 0)
            {
                TextBlock stTb = new TextBlock {
                    Text = _isFa ? JalaliHelper.ToFaDigits(streak.ToString()) + " روز" : streak + "d",
                    FontSize = 9.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Theme.AccentBrush,
                    Margin = new Thickness(5, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                weekRow.Children.Add(stTb);
            }
            body.Children.Add(weekRow);
            Grid.SetColumn(body, 1);
            g.Children.Add(body);

            NotchButton delBtn = new NotchButton(Icons.Make(Icons.CloseX, 9, Theme.TextMuted, true), 20, 20, 6, Brushes.Transparent, Theme.DangerBg, null);
            delBtn.ToolTip = _isFa ? "حذف عادت" : "Delete habit";
            delBtn.VerticalAlignment = VerticalAlignment.Center;
            delBtn.Clicked += delegate {
                _svc.DeleteHabit(id);
                RefreshHabits();
            };
            Grid.SetColumn(delBtn, 2);
            g.Children.Add(delBtn);

            row.Child = g;
            return row;
        }
    }
}
