using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NativeNotch.Services;
using Brushes = System.Windows.Media.Brushes;
using DragDropEffects = System.Windows.DragDropEffects;
using DragEventArgs = System.Windows.DragEventArgs;
using DataFormats = System.Windows.DataFormats;
using DataObject = System.Windows.DataObject;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using Orientation = System.Windows.Controls.Orientation;

namespace NativeNotch.UI
{
    public class LauncherView : Grid
    {
        public event Action<LauncherItem> ItemLaunched;
        public event Action InputFocused;

        private readonly LauncherService _svc;
        private bool _isFa = true;
        private string _searchQuery = "";
        private string _editingId = null;

        private readonly NotchTextInput _searchInput;
        private readonly NotchButton _addFileBtn;
        private readonly TextBlock _addFileLbl;
        private readonly NotchButton _addFolderBtn;
        private readonly TextBlock _addFolderLbl;
        private readonly WrapPanel _gridPanel;
        private readonly TextBlock _emptyText;
        private readonly Border _renameBar;
        private readonly NotchTextInput _renameInput;
        private readonly NotchButton _renameSaveBtn;
        private readonly TextBlock _renameSaveLbl;

        private Point _dragStart;
        private string _dragItemId = null;
        private readonly List<LauncherItem> _filtered = new List<LauncherItem>();

        public LauncherView(LauncherService svc)
        {
            _svc = svc;
            AllowDrop = true;

            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Top bar: Search + Add App + Add Folder
            Grid top = new Grid { Margin = new Thickness(0, 0, 0, 7) };
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _searchInput = new NotchTextInput("جستجو و اجرا با Enter...", 26);
            _searchInput.Margin = new Thickness(0, 0, 6, 0);
            _searchInput.Box.PreviewMouseLeftButtonDown += delegate { if (InputFocused != null) InputFocused(); };
            _searchInput.Box.TextChanged += delegate {
                _searchQuery = (_searchInput.Box.Text ?? "").Trim();
                RefreshGrid();
            };
            _searchInput.Box.KeyDown += delegate(object s, KeyEventArgs e) {
                if (e.Key == Key.Enter && _filtered.Count > 0)
                {
                    e.Handled = true;
                    LaunchItem(_filtered[0]);
                }
            };
            Grid.SetColumn(_searchInput, 0);
            top.Children.Add(_searchInput);

            StackPanel addBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _addFileLbl = new TextBlock { FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = Theme.AccentDarkText, Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            _addFileBtn = new NotchButton(_addFileLbl, 0, 24, 6, Theme.AccentBrush, Theme.AccentBrush, null);
            _addFileBtn.Margin = new Thickness(0, 0, 4, 0);
            _addFileBtn.Clicked += BrowseAddFile;

            _addFolderLbl = new TextBlock { FontSize = 10, Foreground = Theme.TextPrimary, Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            _addFolderBtn = new NotchButton(_addFolderLbl, 0, 24, 6, Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            _addFolderBtn.Clicked += BrowseAddFolder;

            addBtns.Children.Add(_addFileBtn);
            addBtns.Children.Add(_addFolderBtn);
            Grid.SetColumn(addBtns, 1);
            top.Children.Add(addBtns);
            Grid.SetRow(top, 0);
            Children.Add(top);

            // Inline rename bar (hidden unless editing)
            _renameBar = new Border {
                Background = Theme.Surface, BorderBrush = Theme.AccentBorder, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8), Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(0, 0, 0, 7),
                Visibility = Visibility.Collapsed
            };
            Grid renGrid = new Grid();
            renGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            renGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _renameInput = new NotchTextInput("نام جدید...", 24);
            _renameInput.Margin = new Thickness(0, 0, 5, 0);
            _renameInput.Box.PreviewMouseLeftButtonDown += delegate { if (InputFocused != null) InputFocused(); };
            _renameInput.Box.KeyDown += delegate(object s, KeyEventArgs e) {
                if (e.Key == Key.Enter) { e.Handled = true; CommitRename(); }
                else if (e.Key == Key.Escape) { e.Handled = true; CancelRename(); }
            };
            Grid.SetColumn(_renameInput, 0);
            renGrid.Children.Add(_renameInput);

            StackPanel renActs = new StackPanel { Orientation = Orientation.Horizontal };
            _renameSaveLbl = new TextBlock { FontSize = 10, FontWeight = FontWeights.Bold, Foreground = Theme.AccentDarkText, Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            _renameSaveBtn = new NotchButton(_renameSaveLbl, 0, 24, 6, Theme.AccentBrush, Theme.AccentBrush, null);
            _renameSaveBtn.Margin = new Thickness(0, 0, 4, 0);
            _renameSaveBtn.Clicked += CommitRename;
            NotchButton cancelRen = new NotchButton(Icons.Make(Icons.CloseX, 10, Theme.TextSecondary, true), 24, 24, 6, Theme.Obsidian, Theme.SurfaceHover, Theme.BorderHairline);
            cancelRen.Clicked += CancelRename;
            renActs.Children.Add(_renameSaveBtn);
            renActs.Children.Add(cancelRen);
            Grid.SetColumn(renActs, 1);
            renGrid.Children.Add(renActs);
            _renameBar.Child = renGrid;
            Grid.SetRow(_renameBar, 1);
            Children.Add(_renameBar);

            // Launcher Tile Grid
            Grid body = new Grid();
            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            _gridPanel = new WrapPanel { Orientation = Orientation.Horizontal };
            sv.Content = _gridPanel;

            _emptyText = new TextBlock {
                FontSize = 11.5, Foreground = Theme.TextMuted, TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap, MaxWidth = 380,
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                Visibility = Visibility.Collapsed
            };
            body.Children.Add(sv);
            body.Children.Add(_emptyText);
            Grid.SetRow(body, 2);
            Children.Add(body);

            DragOver += delegate(object s, DragEventArgs e) {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    e.Effects = DragDropEffects.Copy;
                    e.Handled = true;
                }
            };
            Drop += delegate(object s, DragEventArgs e) {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
                    if (paths != null)
                    {
                        for (int i = 0; i < paths.Length; i++) _svc.AddPath(paths[i]);
                    }
                    e.Handled = true;
                }
            };

            _svc.Changed += RefreshGrid;
        }

        public void FocusSearch()
        {
            _searchInput.Box.Focus();
        }

        private void BrowseAddFile()
        {
            try
            {
                OpenFileDialog dlg = new OpenFileDialog();
                dlg.Title = _isFa ? "انتخاب برنامه، فایل یا میانبر" : "Select app, file, or shortcut";
                dlg.Filter = "Apps & Shortcuts (*.exe;*.lnk;*.bat;*.cmd;*.url)|*.exe;*.lnk;*.bat;*.cmd;*.url|All Files (*.*)|*.*";
                dlg.DereferenceLinks = false;
                if (dlg.ShowDialog() == DialogResult.OK && !string.IsNullOrEmpty(dlg.FileName))
                {
                    _svc.AddPath(dlg.FileName);
                }
            }
            catch (Exception ex) { AppLogger.Error("Launcher.BrowseFile", ex, 10); }
        }

        private void BrowseAddFolder()
        {
            try
            {
                using (FolderBrowserDialog dlg = new FolderBrowserDialog())
                {
                    dlg.Description = _isFa ? "انتخاب پوشه برای دسترسی سریع" : "Select folder for quick launch";
                    if (dlg.ShowDialog() == DialogResult.OK && !string.IsNullOrEmpty(dlg.SelectedPath))
                    {
                        _svc.AddPath(dlg.SelectedPath);
                    }
                }
            }
            catch (Exception ex) { AppLogger.Error("Launcher.BrowseFolder", ex, 10); }
        }

        private void StartRename(LauncherItem item)
        {
            _editingId = item.Id;
            _renameInput.Box.Text = item.Name;
            _renameBar.Visibility = Visibility.Visible;
            if (InputFocused != null) InputFocused();
            _renameInput.Box.Focus();
            _renameInput.Box.SelectAll();
        }

        private void CommitRename()
        {
            if (!string.IsNullOrEmpty(_editingId))
            {
                _svc.Rename(_editingId, _renameInput.Box.Text);
            }
            CancelRename();
        }

        private void CancelRename()
        {
            _editingId = null;
            _renameBar.Visibility = Visibility.Collapsed;
        }

        private void LaunchItem(LauncherItem item)
        {
            if (_svc.Launch(item) && ItemLaunched != null)
            {
                ItemLaunched(item);
            }
        }

        public void SetLanguage(bool isFa)
        {
            _isFa = isFa;
            _searchInput.Placeholder.Text = isFa ? "جستجوی سریع برنامه (Enter برای اجرا)..." : "Quick search (Enter to launch)...";
            _addFileLbl.Text = isFa ? "+ برنامه / فایل" : "+ App / File";
            _addFolderLbl.Text = isFa ? "+ پوشه" : "+ Folder";
            _renameSaveLbl.Text = isFa ? "ذخیره" : "Save";
            RefreshGrid();
        }

        public void ApplyTheme()
        {
            _searchInput.ApplyTheme();
            _renameBar.Background = Theme.Surface;
            _renameBar.BorderBrush = Theme.AccentBorder;
            _renameInput.ApplyTheme();
            _renameSaveBtn.SetColors(Theme.AccentBrush, Theme.AccentBrush, null);
            _renameSaveLbl.Foreground = Theme.AccentDarkText;
            _addFileBtn.SetColors(Theme.AccentBrush, Theme.AccentBrush, null);
            _addFileLbl.Foreground = Theme.AccentDarkText;
            _addFolderBtn.SetColors(Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            _addFolderLbl.Foreground = Theme.TextPrimary;
            _emptyText.Foreground = Theme.TextMuted;
            RefreshGrid();
        }

        public void RefreshGrid()
        {
            _gridPanel.Children.Clear();
            _filtered.Clear();

            for (int i = 0; i < _svc.Items.Count; i++)
            {
                LauncherItem it = _svc.Items[i];
                if (!string.IsNullOrEmpty(_searchQuery))
                {
                    bool match = (it.Name != null && it.Name.IndexOf(_searchQuery, StringComparison.OrdinalIgnoreCase) >= 0)
                              || (it.TargetPath != null && it.TargetPath.IndexOf(_searchQuery, StringComparison.OrdinalIgnoreCase) >= 0);
                    if (!match) continue;
                }
                _filtered.Add(it);
                _gridPanel.Children.Add(BuildTile(it));
            }

            if (_filtered.Count == 0)
            {
                _emptyText.Visibility = Visibility.Visible;
                _emptyText.Text = string.IsNullOrEmpty(_searchQuery)
                    ? (_isFa
                        ? "برنامه، پوشه یا میانبر دلخواه را اینجا بکشید و رها کنید یا از دکمه بالا اضافه کنید."
                        : "Drag & drop apps, folders, or shortcuts here, or click + App / File above.")
                    : (_isFa ? "میانبری یافت نشد." : "No matching shortcuts.");
            }
            else
            {
                _emptyText.Visibility = Visibility.Collapsed;
            }
        }

        private Border BuildTile(LauncherItem item)
        {
            string id = item.Id;
            string typeName;
            BitmapSource icon = ShellIconHelper.GetIcon(item.TargetPath, true, out typeName);

            Border tile = new Border {
                Width = 104,
                Height = 72,
                Background = Theme.Surface,
                BorderBrush = Theme.BorderHairline,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(6),
                Margin = new Thickness(0, 0, 7, 7),
                Cursor = System.Windows.Input.Cursors.Hand,
                AllowDrop = true,
                ToolTip = item.TargetPath
            };

            Grid g = new Grid();

            // Tile body (icon + name)
            StackPanel sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = System.Windows.HorizontalAlignment.Center };
            Border icHost = new Border { Width = 30, Height = 30, HorizontalAlignment = System.Windows.HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 4) };
            if (icon != null)
                icHost.Child = new Image { Source = icon, Width = 28, Height = 28, Stretch = Stretch.Uniform };
            else
                icHost.Child = Icons.Make(Icons.Rocket, 20, Theme.AccentBrush, true);

            TextBlock nameTb = new TextBlock {
                Text = item.Name, FontSize = 10.5, FontWeight = FontWeights.Medium,
                Foreground = Theme.TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 90, TextAlignment = TextAlignment.Center
            };
            sp.Children.Add(icHost);
            sp.Children.Add(nameTb);
            g.Children.Add(sp);

            // Hover mini actions (Rename & Delete)
            StackPanel mini = new StackPanel {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Visibility = Visibility.Collapsed
            };
            NotchButton editBtn = new NotchButton(Icons.Make(Icons.Edit, 9, Theme.TextPrimary, true), 18, 18, 5, Theme.Obsidian, Theme.SurfaceHover, Theme.BorderHairline);
            editBtn.Margin = new Thickness(0, 0, 2, 0);
            editBtn.ToolTip = _isFa ? "ویرایش نام" : "Rename";
            editBtn.Clicked += delegate { StartRename(item); };

            NotchButton delBtn = new NotchButton(Icons.Make(Icons.CloseX, 8, Theme.DangerText, true), 18, 18, 5, Theme.Obsidian, Theme.DangerBg, Theme.BorderHairline);
            delBtn.ToolTip = _isFa ? "حذف" : "Remove";
            delBtn.Clicked += delegate { _svc.Remove(id); };

            mini.Children.Add(editBtn);
            mini.Children.Add(delBtn);
            g.Children.Add(mini);

            tile.Child = g;

            tile.MouseEnter += delegate {
                tile.Background = Theme.SurfaceHover;
                tile.BorderBrush = Theme.AccentBorder;
                mini.Visibility = Visibility.Visible;
            };
            tile.MouseLeave += delegate {
                tile.Background = Theme.Surface;
                tile.BorderBrush = Theme.BorderHairline;
                mini.Visibility = Visibility.Collapsed;
            };

            // Click to launch OR drag onto another tile to reorder!
            tile.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) {
                _dragStart = e.GetPosition(null);
                _dragItemId = id;
            };
            tile.MouseMove += delegate(object s, MouseEventArgs e) {
                if (e.LeftButton == MouseButtonState.Pressed && _dragItemId == id)
                {
                    Point cur = e.GetPosition(null);
                    if (Math.Abs(cur.X - _dragStart.X) > 8 || Math.Abs(cur.Y - _dragStart.Y) > 8)
                    {
                        _dragItemId = null;
                        DragDrop.DoDragDrop(tile, new DataObject("NotchLauncherReorder", id), DragDropEffects.Move);
                    }
                }
            };
            tile.MouseLeftButtonUp += delegate {
                if (_dragItemId == id)
                {
                    _dragItemId = null;
                    LaunchItem(item);
                }
            };
            tile.DragOver += delegate(object s, DragEventArgs e) {
                if (e.Data.GetDataPresent("NotchLauncherReorder"))
                {
                    e.Effects = DragDropEffects.Move;
                    tile.BorderBrush = Theme.AccentBrush;
                    e.Handled = true;
                }
            };
            tile.DragLeave += delegate { tile.BorderBrush = Theme.BorderHairline; };
            tile.Drop += delegate(object s, DragEventArgs e) {
                tile.BorderBrush = Theme.BorderHairline;
                if (e.Data.GetDataPresent("NotchLauncherReorder"))
                {
                    string srcId = e.Data.GetData("NotchLauncherReorder") as string;
                    if (!string.IsNullOrEmpty(srcId)) _svc.MoveItem(srcId, id);
                    e.Handled = true;
                }
            };

            return tile;
        }
    }
}
