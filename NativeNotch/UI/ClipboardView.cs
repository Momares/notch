using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NativeNotch.Services;

namespace NativeNotch.UI
{
    public class ClipboardView : Grid
    {
        public event Action<string> ItemCopied;
        public event Action InputFocused;
        public event Action SettingsChanged;

        private readonly ClipboardService _svc;
        private readonly AppSettings _settings;
        private bool _isFa = true;
        private string _searchQuery = "";

        private readonly NotchTextInput _searchInput;
        private readonly NotchButton _enableBtn;
        private readonly TextBlock _enableLbl;
        private readonly NotchButton _pauseBtn;
        private readonly TextBlock _pauseLbl;
        private readonly NotchButton _capBtn;
        private readonly TextBlock _capLbl;
        private readonly NotchButton _dpapiBtn;
        private readonly TextBlock _dpapiLbl;
        private readonly NotchButton _clearBtn;
        private readonly TextBlock _clearLbl;
        private readonly StackPanel _listPanel;
        private readonly TextBlock _emptyText;
        private readonly Border _optInBanner;
        private readonly TextBlock _optInTitle;
        private readonly TextBlock _optInDesc;
        private readonly NotchButton _optInActionBtn;
        private readonly TextBlock _optInActionLbl;
        private readonly ScrollViewer _scroll;

        public ClipboardView(ClipboardService svc, AppSettings settings)
        {
            _svc = svc;
            _settings = settings;

            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Top controls row
            Grid top = new Grid { Margin = new Thickness(0, 0, 0, 7) };
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _searchInput = new NotchTextInput("جستجو در کلیپ‌بورد...", 26);
            _searchInput.Margin = new Thickness(0, 0, 6, 0);
            _searchInput.Box.PreviewMouseLeftButtonDown += delegate { if (InputFocused != null) InputFocused(); };
            _searchInput.Box.TextChanged += delegate {
                _searchQuery = (_searchInput.Box.Text ?? "").Trim();
                RefreshList();
            };
            Grid.SetColumn(_searchInput, 0);
            top.Children.Add(_searchInput);

            StackPanel controls = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            _enableLbl = new TextBlock { FontSize = 10, Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            _enableBtn = new NotchButton(_enableLbl, 0, 24, 6, Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            _enableBtn.Margin = new Thickness(0, 0, 4, 0);
            _enableBtn.Clicked += delegate {
                _settings.ClipboardEnabled = !_settings.ClipboardEnabled;
                if (_settings.ClipboardEnabled) _settings.ClipboardPaused = false;
                _settings.Save();
                UpdateControlsVisual();
                RefreshList();
                if (SettingsChanged != null) SettingsChanged();
            };

            _pauseLbl = new TextBlock { FontSize = 10, Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            _pauseBtn = new NotchButton(_pauseLbl, 0, 24, 6, Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            _pauseBtn.Margin = new Thickness(0, 0, 4, 0);
            _pauseBtn.Clicked += delegate {
                _settings.ClipboardPaused = !_settings.ClipboardPaused;
                _settings.Save();
                UpdateControlsVisual();
                if (SettingsChanged != null) SettingsChanged();
            };

            _capLbl = new TextBlock { FontSize = 10, Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            _capBtn = new NotchButton(_capLbl, 0, 24, 6, Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            _capBtn.Margin = new Thickness(0, 0, 4, 0);
            _capBtn.Clicked += delegate {
                if (_settings.ClipboardCapacity == 20) _settings.ClipboardCapacity = 50;
                else if (_settings.ClipboardCapacity == 50) _settings.ClipboardCapacity = 100;
                else _settings.ClipboardCapacity = 20;
                _settings.Save();
                _svc.EnforceLimits();
                UpdateControlsVisual();
                RefreshList();
            };

            _dpapiLbl = new TextBlock { FontSize = 10, Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            _dpapiBtn = new NotchButton(_dpapiLbl, 0, 24, 6, Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            _dpapiBtn.Margin = new Thickness(0, 0, 4, 0);
            _dpapiBtn.Clicked += delegate {
                _settings.ClipboardPersistEncrypted = !_settings.ClipboardPersistEncrypted;
                _settings.Save();
                _svc.SaveIfEncryptedEnabled();
                UpdateControlsVisual();
            };

            _clearLbl = new TextBlock { FontSize = 10, Foreground = Theme.DangerText, Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            _clearBtn = new NotchButton(_clearLbl, 0, 24, 6, Theme.DangerBg, Theme.Freeze(Color.FromArgb(60, 248, 113, 113)), null);
            _clearBtn.Clicked += delegate { _svc.ClearHistory(true); };

            controls.Children.Add(_enableBtn);
            controls.Children.Add(_pauseBtn);
            controls.Children.Add(_capBtn);
            controls.Children.Add(_dpapiBtn);
            controls.Children.Add(_clearBtn);
            Grid.SetColumn(controls, 1);
            top.Children.Add(controls);
            Grid.SetRow(top, 0);
            Children.Add(top);

            // Body
            Grid body = new Grid();

            // Opt-in privacy consent banner when Clipboard Manager is not yet enabled
            _optInBanner = new Border {
                Background = Theme.Surface,
                BorderBrush = Theme.BorderHairline,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(16),
                Visibility = Visibility.Collapsed
            };
            StackPanel optSp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            optSp.Children.Add(Icons.Make(Icons.ClipboardIcon, 22, Theme.AccentBrush, true));
            _optInTitle = new TextBlock { FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextPrimary, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 7, 0, 4) };
            _optInDesc = new TextBlock { FontSize = 10.5, Foreground = Theme.TextSecondary, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxWidth = 410, Margin = new Thickness(0, 0, 0, 10) };
            _optInActionLbl = new TextBlock { FontSize = 11, FontWeight = FontWeights.Bold, Foreground = Theme.AccentDarkText, Margin = new Thickness(14, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
            _optInActionBtn = new NotchButton(_optInActionLbl, 0, 28, 8, Theme.AccentBrush, Theme.AccentBrush, null);
            _optInActionBtn.HorizontalAlignment = HorizontalAlignment.Center;
            _optInActionBtn.Clicked += delegate {
                _settings.ClipboardEnabled = true;
                _settings.ClipboardPaused = false;
                _settings.Save();
                UpdateControlsVisual();
                RefreshList();
                if (SettingsChanged != null) SettingsChanged();
            };
            optSp.Children.Add(_optInTitle);
            optSp.Children.Add(_optInDesc);
            optSp.Children.Add(_optInActionBtn);
            _optInBanner.Child = optSp;

            _scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            _listPanel = new StackPanel();
            _scroll.Content = _listPanel;

            _emptyText = new TextBlock {
                FontSize = 11.5, Foreground = Theme.TextMuted, TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center,
                Visibility = Visibility.Collapsed
            };

            body.Children.Add(_optInBanner);
            body.Children.Add(_scroll);
            body.Children.Add(_emptyText);
            Grid.SetRow(body, 1);
            Children.Add(body);

            _svc.Changed += RefreshList;
        }

        public void FocusSearch()
        {
            if (_settings.ClipboardEnabled)
            {
                _searchInput.Box.Focus();
            }
        }

        public void SetLanguage(bool isFa)
        {
            _isFa = isFa;
            _searchInput.Placeholder.Text = isFa ? "جستجو در تاریخچه کلیپ‌بورد..." : "Search clipboard history...";
            _clearLbl.Text = isFa ? "پاکسازی" : "Clear";
            _optInTitle.Text = isFa ? "مدیریت کلیپ‌بورد غیرفعال است (حفظ حریم خصوصی)" : "Clipboard History is Off (Privacy First)";
            _optInDesc.Text = isFa
                ? "تاریخچه به‌صورت پیش‌فرض فقط در RAM نگهداری می‌شود، رمزهای علامت‌گذاری‌شده و موارد محرمانه ویندوز را ثبت نمی‌کند و هیچ داده‌ای در لاگ یا اینترنت ارسال نمی‌شود."
                : "History stays in RAM by default, respects Windows Clipboard Exclusion & password managers, and never writes to logs or network.";
            _optInActionLbl.Text = isFa ? "فعال‌سازی ثبت تاریخچه کلیپ‌بورد" : "Enable Clipboard History";
            UpdateControlsVisual();
            RefreshList();
        }

        public void ApplyTheme()
        {
            _searchInput.ApplyTheme();
            _optInBanner.Background = Theme.Surface;
            _optInBanner.BorderBrush = Theme.BorderHairline;
            _optInTitle.Foreground = Theme.TextPrimary;
            _optInDesc.Foreground = Theme.TextSecondary;
            _optInActionBtn.SetColors(Theme.AccentBrush, Theme.AccentBrush, null);
            _optInActionLbl.Foreground = Theme.AccentDarkText;
            _emptyText.Foreground = Theme.TextMuted;
            _clearLbl.Foreground = Theme.DangerText;
            UpdateControlsVisual();
            RefreshList();
        }

        private void UpdateControlsVisual()
        {
            _enableLbl.Text = _settings.ClipboardEnabled ? (_isFa ? "فعال" : "On") : (_isFa ? "خاموش" : "Off");
            _enableLbl.Foreground = _settings.ClipboardEnabled ? Theme.TextPrimary : Theme.TextSecondary;
            _enableBtn.SetColors(_settings.ClipboardEnabled ? Theme.AccentSoftBg : Theme.Surface, Theme.SurfaceHover, _settings.ClipboardEnabled ? Theme.AccentBorder : Theme.BorderHairline);

            _pauseBtn.Visibility = _settings.ClipboardEnabled ? Visibility.Visible : Visibility.Collapsed;
            _pauseLbl.Text = _settings.ClipboardPaused ? (_isFa ? "متوقف" : "Paused") : (_isFa ? "در حال ثبت" : "Recording");
            _pauseLbl.Foreground = _settings.ClipboardPaused ? Theme.DangerText : Theme.SuccessText;
            _pauseBtn.SetColors(_settings.ClipboardPaused ? Theme.DangerBg : Theme.SuccessBg, Theme.SurfaceHover, null);

            _capLbl.Text = _isFa ? JalaliHelper.ToFaDigits(_settings.ClipboardCapacity.ToString()) : _settings.ClipboardCapacity.ToString();
            _capLbl.Foreground = Theme.TextPrimary;
            _capBtn.SetColors(Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            _capBtn.ToolTip = _isFa ? "ظرفیت تاریخچه (۲۰ / ۵۰ / ۱۰۰)" : "History capacity (20 / 50 / 100)";

            _dpapiLbl.Text = _settings.ClipboardPersistEncrypted ? "DPAPI" : "RAM";
            _dpapiLbl.Foreground = _settings.ClipboardPersistEncrypted ? Theme.AccentBrush : Theme.TextSecondary;
            _dpapiBtn.SetColors(_settings.ClipboardPersistEncrypted ? Theme.AccentSoftBg : Theme.Surface, Theme.SurfaceHover, _settings.ClipboardPersistEncrypted ? Theme.AccentBorder : Theme.BorderHairline);
            _dpapiBtn.ToolTip = _isFa
                ? "حالت ذخیره: RAM (موقت) یا DPAPI (ذخیره رمزگذاری‌شده ویندوز)"
                : "Storage: RAM only vs Windows DPAPI encrypted persistence";
        }

        public void RefreshList()
        {
            _listPanel.Children.Clear();
            if (!_settings.ClipboardEnabled)
            {
                _optInBanner.Visibility = Visibility.Visible;
                _scroll.Visibility = Visibility.Collapsed;
                _emptyText.Visibility = Visibility.Collapsed;
                return;
            }

            _optInBanner.Visibility = Visibility.Collapsed;
            _scroll.Visibility = Visibility.Visible;

            int shown = 0;
            for (int i = 0; i < _svc.Entries.Count; i++)
            {
                ClipboardEntry e = _svc.Entries[i];
                if (!string.IsNullOrEmpty(_searchQuery))
                {
                    bool match = (e.Text != null && e.Text.IndexOf(_searchQuery, StringComparison.OrdinalIgnoreCase) >= 0)
                              || (e.Preview != null && e.Preview.IndexOf(_searchQuery, StringComparison.OrdinalIgnoreCase) >= 0);
                    if (!match) continue;
                }
                _listPanel.Children.Add(BuildEntryRow(e));
                shown++;
            }

            if (shown == 0)
            {
                _emptyText.Visibility = Visibility.Visible;
                _emptyText.Text = string.IsNullOrEmpty(_searchQuery)
                    ? (_isFa ? "هنوز متن یا تصویری کپی نشده است." : "No copied text or images captured yet.")
                    : (_isFa ? "موردی مطابق جستجو یافت نشد." : "No matching clipboard entries.");
            }
            else
            {
                _emptyText.Visibility = Visibility.Collapsed;
            }
        }

        private Border BuildEntryRow(ClipboardEntry entry)
        {
            string id = entry.Id;
            Border card = new Border {
                Background = entry.Pinned ? Theme.AccentSoftBg : Theme.Surface,
                BorderBrush = entry.Pinned ? Theme.AccentBorder : Theme.BorderHairline,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(8, 5, 8, 5),
                Margin = new Thickness(0, 0, 0, 5),
                Cursor = System.Windows.Input.Cursors.Hand
            };

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Left content (clickable to copy back in 1 click)
            Grid contentArea = new Grid { Background = Brushes.Transparent };
            contentArea.MouseLeftButtonUp += delegate {
                if (_svc.CopyBackToClipboard(id) && ItemCopied != null)
                    ItemCopied(entry.Kind == ClipboardItemKind.Image ? (_isFa ? "تصویر" : "Image") : entry.Preview);
            };

            if (entry.Kind == ClipboardItemKind.Image)
            {
                StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                BitmapImage thumb = _svc.GetPreviewThumbnail(entry);
                if (thumb != null)
                {
                    Border imgFrame = new Border {
                        Width = 42, Height = 28, CornerRadius = new CornerRadius(5),
                        ClipToBounds = true, Margin = new Thickness(0, 0, 8, 0),
                        Background = Theme.Obsidian,
                        Child = new Image { Source = thumb, Stretch = Stretch.UniformToFill }
                    };
                    sp.Children.Add(imgFrame);
                }
                StackPanel imgMeta = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                imgMeta.Children.Add(new TextBlock { Text = _isFa ? "تصویر کلیپ‌بورد" : "Clipboard Image", FontSize = 11, FontWeight = FontWeights.Medium, Foreground = Theme.TextPrimary });
                imgMeta.Children.Add(new TextBlock { Text = entry.Preview + " px", FontSize = 9.5, Foreground = Theme.TextMuted, FlowDirection = FlowDirection.LeftToRight });
                sp.Children.Add(imgMeta);
                contentArea.Children.Add(sp);
            }
            else
            {
                TextBlock txt = new TextBlock {
                    Text = entry.Preview,
                    FontSize = 11,
                    Foreground = Theme.TextPrimary,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                };
                contentArea.Children.Add(txt);
            }
            Grid.SetColumn(contentArea, 0);
            g.Children.Add(contentArea);

            // Right actions: Copy, Pin, Delete
            StackPanel acts = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };

            NotchButton copyBtn = new NotchButton(Icons.Make(Icons.Copy, 11, Theme.TextPrimary, true), 23, 23, 6, Theme.Obsidian, Theme.SurfaceHover, Theme.BorderHairline);
            copyBtn.Margin = new Thickness(0, 0, 4, 0);
            copyBtn.ToolTip = _isFa ? "کپی مجدد" : "Copy again";
            copyBtn.Clicked += delegate {
                if (_svc.CopyBackToClipboard(id) && ItemCopied != null)
                    ItemCopied(entry.Kind == ClipboardItemKind.Image ? (_isFa ? "تصویر" : "Image") : entry.Preview);
            };

            NotchButton pinBtn = new NotchButton(Icons.Make(Icons.Pin, 11, entry.Pinned ? Theme.AccentBrush : Theme.TextMuted, !entry.Pinned), 23, 23, 6, Theme.Obsidian, Theme.SurfaceHover, entry.Pinned ? Theme.AccentBorder : Theme.BorderHairline);
            pinBtn.Margin = new Thickness(0, 0, 4, 0);
            pinBtn.ToolTip = entry.Pinned ? (_isFa ? "برداشتن سنجاق" : "Unpin") : (_isFa ? "سنجاق کردن" : "Pin");
            pinBtn.Clicked += delegate { _svc.TogglePin(id); };

            NotchButton delBtn = new NotchButton(Icons.Make(Icons.CloseX, 9.5, Theme.TextMuted, true), 23, 23, 6, Brushes.Transparent, Theme.DangerBg, null);
            delBtn.ToolTip = _isFa ? "حذف" : "Delete";
            delBtn.Clicked += delegate { _svc.Delete(id); };

            acts.Children.Add(copyBtn);
            acts.Children.Add(pinBtn);
            acts.Children.Add(delBtn);
            Grid.SetColumn(acts, 1);
            g.Children.Add(acts);

            card.Child = g;
            return card;
        }
    }
}
