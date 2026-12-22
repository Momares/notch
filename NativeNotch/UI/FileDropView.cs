using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NativeNotch.Services;

namespace NativeNotch.UI
{
    public class FileDropView : Grid
    {
        public event Action<int> FilesAdded;
        public event Action SettingsChanged;

        private readonly FileDropService _svc;
        private readonly AppSettings _settings;
        private bool _isFa = true;

        private readonly Border _dropZone;
        private readonly TextBlock _dropZoneTitle;
        private readonly TextBlock _dropZoneSub;
        private readonly TextBlock _countLabel;
        private readonly NotchButton _dragAllBtn;
        private readonly TextBlock _dragAllLbl;
        private readonly NotchButton _persistBtn;
        private readonly TextBlock _persistLbl;
        private readonly NotchButton _clearBtn;
        private readonly TextBlock _clearLbl;
        private readonly StackPanel _listPanel;
        private readonly ScrollViewer _scroll;

        private Point _dragStartPoint;
        private string _dragPendingPath = null;

        public FileDropView(FileDropService svc, AppSettings settings)
        {
            _svc = svc;
            _settings = settings;
            AllowDrop = true;

            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Header / Action strip
            Grid top = new Grid { Margin = new Thickness(0, 0, 0, 7) };
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _countLabel = new TextBlock { FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextSecondary, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(_countLabel, 0);
            top.Children.Add(_countLabel);

            StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            _dragAllLbl = new TextBlock { FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = Theme.AccentDarkText, Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            _dragAllBtn = new NotchButton(_dragAllLbl, 0, 22, 6, Theme.AccentBrush, Theme.AccentBrush, null);
            _dragAllBtn.Margin = new Thickness(0, 0, 5, 0);
            _dragAllBtn.Visibility = Visibility.Collapsed;
            _dragAllBtn.PreviewMouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) {
                string[] valid = _svc.GetExistingPaths();
                if (valid.Length > 0)
                {
                    e.Handled = true;
                    DataObject data = new DataObject(DataFormats.FileDrop, valid);
                    DragDrop.DoDragDrop(_dragAllBtn, data, DragDropEffects.Copy | DragDropEffects.Link);
                }
            };

            _persistLbl = new TextBlock { FontSize = 10, Margin = new Thickness(7, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
            _persistBtn = new NotchButton(_persistLbl, 0, 22, 6, Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            _persistBtn.Margin = new Thickness(0, 0, 5, 0);
            _persistBtn.Clicked += delegate {
                _settings.PersistFileDrop = !_settings.PersistFileDrop;
                _settings.Save();
                _svc.PersistIfEnabled();
                UpdatePersistVisual();
                if (SettingsChanged != null) SettingsChanged();
            };

            _clearLbl = new TextBlock { FontSize = 10, Foreground = Theme.DangerText, Margin = new Thickness(7, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
            _clearBtn = new NotchButton(_clearLbl, 0, 22, 6, Theme.DangerBg, Theme.Freeze(Color.FromArgb(60, 248, 113, 113)), null);
            _clearBtn.Visibility = Visibility.Collapsed;
            _clearBtn.Clicked += delegate { _svc.Clear(); };

            actions.Children.Add(_dragAllBtn);
            actions.Children.Add(_persistBtn);
            actions.Children.Add(_clearBtn);
            Grid.SetColumn(actions, 1);
            top.Children.Add(actions);
            Grid.SetRow(top, 0);
            Children.Add(top);

            // Body: Drop Zone (when empty) or File Shelf List
            Grid body = new Grid();

            _dropZone = new Border {
                Background = Theme.Surface,
                BorderBrush = Theme.BorderStrong,
                BorderThickness = new Thickness(1.2),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(16),
                AllowDrop = true
            };
            StackPanel dzStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            dzStack.Children.Add(Icons.Make(Icons.Folder, 24, Theme.AccentBrush, true));
            _dropZoneTitle = new TextBlock { FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextPrimary, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 7, 0, 3) };
            _dropZoneSub = new TextBlock { FontSize = 11, Foreground = Theme.TextSecondary, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxWidth = 380 };
            dzStack.Children.Add(_dropZoneTitle);
            dzStack.Children.Add(_dropZoneSub);
            _dropZone.Child = dzStack;

            _scroll = new ScrollViewer {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Visibility = Visibility.Collapsed,
                AllowDrop = true
            };
            _listPanel = new StackPanel();
            _scroll.Content = _listPanel;

            body.Children.Add(_dropZone);
            body.Children.Add(_scroll);
            Grid.SetRow(body, 1);
            Children.Add(body);

            DragOver += OnDragOverFiles;
            Drop += OnDropFiles;
            _svc.Changed += RefreshList;
        }

        private void OnDragOverFiles(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = DragDropEffects.Copy;
                _dropZone.BorderBrush = Theme.AccentBrush;
                _dropZone.Background = Theme.AccentSoftBg;
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }
            e.Handled = true;
        }

        private void OnDropFiles(object sender, DragEventArgs e)
        {
            _dropZone.BorderBrush = Theme.BorderStrong;
            _dropZone.Background = Theme.Surface;
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (paths != null && paths.Length > 0)
                {
                    int added = _svc.AddPaths(paths);
                    if (added > 0 && FilesAdded != null) FilesAdded(added);
                }
            }
            e.Handled = true;
        }

        public void SetLanguage(bool isFa)
        {
            _isFa = isFa;
            _dropZoneTitle.Text = isFa ? "فایل‌ها یا پوشه‌ها را اینجا بکشید و رها کنید" : "Drag & drop files or folders here";
            _dropZoneSub.Text = isFa
                ? "فایل‌ها فقط به شکل ارجاع موقت نگه داشته می‌شوند و به فایل اصلی هیچ تغییری داده نمی‌شود. برای انتقال به برنامه دیگر، فایل را از لیست بیرون بکشید."
                : "Held safely by path reference only (original files are never modified). Drag any item back out to Telegram, browser, or Explorer.";
            _dragAllLbl.Text = isFa ? "کشیدن همه" : "Drag All";
            _clearLbl.Text = isFa ? "پاکسازی" : "Clear";
            UpdatePersistVisual();
            RefreshList();
        }

        public void ApplyTheme()
        {
            _countLabel.Foreground = Theme.TextSecondary;
            _dropZone.Background = Theme.Surface;
            _dropZone.BorderBrush = Theme.BorderStrong;
            _dropZoneTitle.Foreground = Theme.TextPrimary;
            _dropZoneSub.Foreground = Theme.TextSecondary;
            _dragAllBtn.SetColors(Theme.AccentBrush, Theme.AccentBrush, null);
            _dragAllLbl.Foreground = Theme.AccentDarkText;
            _clearLbl.Foreground = Theme.DangerText;
            UpdatePersistVisual();
            RefreshList();
        }

        private void UpdatePersistVisual()
        {
            _persistLbl.Text = _isFa ? "حفظ بعد از ریستارت" : "Keep on Restart";
            _persistLbl.Foreground = _settings.PersistFileDrop ? Theme.TextPrimary : Theme.TextSecondary;
            _persistBtn.SetColors(_settings.PersistFileDrop ? Theme.AccentSoftBg : Theme.Surface, Theme.SurfaceHover, _settings.PersistFileDrop ? Theme.AccentBorder : Theme.BorderHairline);
        }

        public void OnShown()
        {
            _svc.RefreshExistence();
            RefreshList();
        }

        public void RefreshList()
        {
            _listPanel.Children.Clear();
            int count = _svc.Items.Count;
            _countLabel.Text = count == 0
                ? (_isFa ? "قفسه فایل خالی است" : "File Shelf is empty")
                : (_isFa ? JalaliHelper.ToFaDigits(count.ToString()) + " مورد در قفسه (برای انتقال بکشید)" : count + " items held (drag out to drop)");

            _clearBtn.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
            _dragAllBtn.Visibility = count > 1 ? Visibility.Visible : Visibility.Collapsed;

            if (count == 0)
            {
                _dropZone.Visibility = Visibility.Visible;
                _scroll.Visibility = Visibility.Collapsed;
                return;
            }

            _dropZone.Visibility = Visibility.Collapsed;
            _scroll.Visibility = Visibility.Visible;

            for (int i = 0; i < _svc.Items.Count; i++)
            {
                _listPanel.Children.Add(BuildRow(_svc.Items[i]));
            }
        }

        private Border BuildRow(FileDropItem item)
        {
            string path = item.Path;
            string shellType;
            BitmapSource icon = ShellIconHelper.GetIcon(path, false, out shellType);

            Border card = new Border {
                Background = Theme.Surface,
                BorderBrush = item.Exists ? Theme.BorderHairline : Theme.DangerText,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(8, 5, 8, 5),
                Margin = new Thickness(0, 0, 0, 5),
                Cursor = item.Exists ? Cursors.Hand : Cursors.Arrow,
                Opacity = item.Exists ? 1.0 : 0.65
            };

            // Drag-out + double-click open
            card.PreviewMouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) {
                if (e.ClickCount == 2 && item.Exists)
                {
                    e.Handled = true;
                    _svc.OpenItem(path);
                    return;
                }
                if (item.Exists)
                {
                    _dragStartPoint = e.GetPosition(null);
                    _dragPendingPath = path;
                }
            };
            card.PreviewMouseMove += delegate(object s, MouseEventArgs e) {
                if (e.LeftButton == MouseButtonState.Pressed && _dragPendingPath == path && item.Exists)
                {
                    Point cur = e.GetPosition(null);
                    if (Math.Abs(cur.X - _dragStartPoint.X) > SystemParameters.MinimumHorizontalDragDistance ||
                        Math.Abs(cur.Y - _dragStartPoint.Y) > SystemParameters.MinimumVerticalDragDistance)
                    {
                        _dragPendingPath = null;
                        DataObject data = new DataObject(DataFormats.FileDrop, new string[] { path });
                        DragDrop.DoDragDrop(card, data, DragDropEffects.Copy | DragDropEffects.Link);
                    }
                }
            };
            card.PreviewMouseLeftButtonUp += delegate { _dragPendingPath = null; };

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border iconBox = new Border { Width = 22, Height = 22, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            if (icon != null)
                iconBox.Child = new Image { Source = icon, Width = 20, Height = 20, Stretch = Stretch.Uniform };
            else
                iconBox.Child = Icons.Make(Icons.Folder, 16, Theme.AccentBrush, true);
            Grid.SetColumn(iconBox, 0);
            g.Children.Add(iconBox);

            StackPanel meta = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            TextBlock nameTb = new TextBlock {
                Text = item.Name, FontSize = 11.5, FontWeight = FontWeights.Medium,
                Foreground = Theme.TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis
            };
            string subText = item.Exists
                ? (item.IsDirectory ? (_isFa ? "پوشه" : "Folder") : (item.TypeLabel + " · " + FileDropService.FormatSize(item.SizeBytes, _isFa)))
                : (_isFa ? "فایل حذف یا جابه‌جا شده است" : "File moved or deleted");
            TextBlock subTb = new TextBlock {
                Text = subText, FontSize = 9.5,
                Foreground = item.Exists ? Theme.TextMuted : Theme.DangerText,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            meta.Children.Add(nameTb);
            meta.Children.Add(subTb);
            Grid.SetColumn(meta, 1);
            g.Children.Add(meta);

            StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
            if (item.Exists)
            {
                NotchButton openExp = new NotchButton(Icons.Make(Icons.External, 11, Theme.TextSecondary, true), 24, 24, 6, Theme.Obsidian, Theme.SurfaceHover, Theme.BorderHairline);
                openExp.ToolTip = _isFa ? "نمایش در Explorer" : "Reveal in Explorer";
                openExp.Margin = new Thickness(0, 0, 4, 0);
                openExp.Clicked += delegate { _svc.RevealInExplorer(path); };
                btns.Children.Add(openExp);
            }

            NotchButton delBtn = new NotchButton(Icons.Make(Icons.CloseX, 10, Theme.TextMuted, true), 24, 24, 6, Brushes.Transparent, Theme.DangerBg, null);
            delBtn.ToolTip = _isFa ? "حذف از قفسه (فایل اصلی حذف نمی‌شود)" : "Remove from shelf";
            delBtn.Clicked += delegate { _svc.Remove(path); };
            btns.Children.Add(delBtn);

            Grid.SetColumn(btns, 2);
            g.Children.Add(btns);

            card.Child = g;
            return card;
        }
    }
}
