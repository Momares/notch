using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using NativeNotch.Services;

namespace NativeNotch.UI
{
    public class MediaTabView : Grid
    {
        public event Action WakePoll;
        public event Action ToggleVisualizerPaused;

        private readonly MediaService _mediaSvc;
        private readonly AudioService _audioSvc;

        private bool _isFa = true;
        private MediaSnapshot _mediaSnap = null;
        private string _lastSessionIdsKey = "";
        private bool? _lastIsPlaying = null;
        private bool? _lastMasterMuted = null;
        private BitmapImage _currentArt = null;

        private readonly StackPanel _emptyBox;
        private readonly Border _emptyIconWrap;
        private readonly TextBlock _emptyTitle;
        private readonly TextBlock _emptyDesc;

        private readonly Grid _activeGrid;
        private readonly StackPanel _sessionChipsPanel;
        private readonly Border _artFrame;
        private readonly TextBlock _appLabel;
        private readonly TextBlock _titleText;
        private readonly TextBlock _artistText;
        private readonly StackPanel _fullVizPanel;
        private readonly Border[] _fullVizBars = new Border[24];
        private readonly TextBlock _seekPosText;
        private readonly TextBlock _seekDurText;
        private readonly NotchSlider _seekSlider;
        private readonly NotchButton _prevBtn;
        private readonly NotchButton _playPauseBtn;
        private readonly NotchButton _nextBtn;
        private readonly NotchButton _quickMuteBtn;
        private readonly NotchSlider _quickVolSlider;
        private readonly TextBlock _quickVolPct;

        public MediaTabView(MediaService mediaSvc, AudioService audioSvc)
        {
            _mediaSvc = mediaSvc;
            _audioSvc = audioSvc;

            // Empty state
            _emptyBox = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            _emptyIconWrap = new Border {
                Width = 46, Height = 46, CornerRadius = new CornerRadius(14),
                Background = Theme.Surface, BorderBrush = Theme.BorderHairline, BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 10),
                Child = Icons.Make(Icons.Music, 22, Theme.TextSecondary, false)
            };
            _emptyTitle = new TextBlock { FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextPrimary, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 0, 0, 5) };
            _emptyDesc = new TextBlock { FontSize = 12, Foreground = Theme.TextSecondary, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxWidth = 390 };
            _emptyBox.Children.Add(_emptyIconWrap);
            _emptyBox.Children.Add(_emptyTitle);
            _emptyBox.Children.Add(_emptyDesc);
            Children.Add(_emptyBox);

            // Active media grid
            _activeGrid = new Grid { Visibility = Visibility.Collapsed };
            _activeGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _activeGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            _activeGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _activeGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            _sessionChipsPanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8), Visibility = Visibility.Collapsed };
            Grid.SetRow(_sessionChipsPanel, 0);
            _activeGrid.Children.Add(_sessionChipsPanel);

            Grid hero = new Grid { VerticalAlignment = VerticalAlignment.Center };
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _artFrame = new Border {
                Width = 82, Height = 82, CornerRadius = new CornerRadius(14),
                Background = Theme.Surface, BorderBrush = Theme.BorderHairline, BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 14, 0),
                Child = Icons.Make(Icons.Music, 28, Theme.AccentBrush, false)
            };
            Grid.SetColumn(_artFrame, 0);
            hero.Children.Add(_artFrame);

            StackPanel meta = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            Grid metaTop = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            metaTop.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            metaTop.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _appLabel = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextSecondary, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(_appLabel, 0);
            metaTop.Children.Add(_appLabel);

            _fullVizPanel = new StackPanel {
                Orientation = Orientation.Horizontal, Height = 22, Cursor = Cursors.Hand,
                FlowDirection = FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Center,
                Background = Brushes.Transparent
            };
            for (int i = 0; i < 24; i++)
            {
                Border b = new Border {
                    Width = 2.6, Height = 3, CornerRadius = new CornerRadius(1.3),
                    Background = Theme.AccentBrush, VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(1.2, 0, 1.2, 0)
                };
                _fullVizBars[i] = b;
                _fullVizPanel.Children.Add(b);
            }
            _fullVizPanel.MouseLeftButtonUp += delegate {
                if (ToggleVisualizerPaused != null) ToggleVisualizerPaused();
            };
            Grid.SetColumn(_fullVizPanel, 1);
            metaTop.Children.Add(_fullVizPanel);

            _titleText = new TextBlock { FontSize = 15, FontWeight = FontWeights.Bold, Foreground = Theme.TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 0, 2) };
            _artistText = new TextBlock { FontSize = 12.5, Foreground = Theme.TextSecondary, TextTrimming = TextTrimming.CharacterEllipsis };

            meta.Children.Add(metaTop);
            meta.Children.Add(_titleText);
            meta.Children.Add(_artistText);
            Grid.SetColumn(meta, 1);
            hero.Children.Add(meta);
            Grid.SetRow(hero, 1);
            _activeGrid.Children.Add(hero);

            // Seek bar
            Grid seekRow = new Grid { FlowDirection = FlowDirection.LeftToRight, Margin = new Thickness(0, 8, 0, 8) };
            seekRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            seekRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            seekRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _seekPosText = new TextBlock { Text = "0:00", FontSize = 11, Foreground = Theme.TextSecondary, MinWidth = 36, VerticalAlignment = VerticalAlignment.Center };
            _seekSlider = new NotchSlider(6, Theme.AccentBrush);
            _seekSlider.Margin = new Thickness(8, 0, 8, 0);
            _seekSlider.DragCompleted += delegate(double ratio) {
                if (_mediaSnap != null && _mediaSnap.Active != null && _mediaSnap.Active.DurationMs > 0)
                {
                    long ms = (long)Math.Round(ratio * _mediaSnap.Active.DurationMs);
                    ThreadPool.QueueUserWorkItem(delegate { _mediaSvc.Seek(ms); Thread.Sleep(70); FireWake(); });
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
            _activeGrid.Children.Add(seekRow);

            // Transport & Quick Volume
            Grid ctrlRow = new Grid { FlowDirection = FlowDirection.LeftToRight };
            ctrlRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ctrlRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel transport = new StackPanel { Orientation = Orientation.Horizontal };
            _prevBtn = new NotchButton(Icons.Make(Icons.Prev, 16, Theme.TextPrimary, false), 38, 36, 11, Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            _prevBtn.Margin = new Thickness(0, 0, 8, 0);
            _prevBtn.Clicked += delegate { ThreadPool.QueueUserWorkItem(delegate { _mediaSvc.Previous(); Thread.Sleep(90); FireWake(); }); };

            _playPauseBtn = new NotchButton(Icons.Make(Icons.Play, 18, Theme.AccentDarkText, false), 48, 38, 13, Theme.AccentBrush, Theme.AccentBrush, null);
            _playPauseBtn.Margin = new Thickness(0, 0, 8, 0);
            _playPauseBtn.Clicked += delegate { ThreadPool.QueueUserWorkItem(delegate { _mediaSvc.TogglePlayPause(); Thread.Sleep(70); FireWake(); }); };

            _nextBtn = new NotchButton(Icons.Make(Icons.Next, 16, Theme.TextPrimary, false), 38, 36, 11, Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            _nextBtn.Clicked += delegate { ThreadPool.QueueUserWorkItem(delegate { _mediaSvc.Next(); Thread.Sleep(90); FireWake(); }); };

            transport.Children.Add(_prevBtn);
            transport.Children.Add(_playPauseBtn);
            transport.Children.Add(_nextBtn);
            Grid.SetColumn(transport, 0);
            ctrlRow.Children.Add(transport);

            Grid qVol = new Grid { HorizontalAlignment = HorizontalAlignment.Right, Width = 230, VerticalAlignment = VerticalAlignment.Center };
            qVol.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            qVol.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            qVol.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _quickMuteBtn = new NotchButton(Icons.Make(Icons.VolumeOn, 15, Theme.TextPrimary, true), 30, 30, 9, Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            _quickMuteBtn.Clicked += delegate { ThreadPool.QueueUserWorkItem(delegate { _audioSvc.ToggleMasterMute(); Thread.Sleep(50); FireWake(); }); };

            _quickVolSlider = new NotchSlider(6, Theme.TextPrimary);
            _quickVolSlider.Margin = new Thickness(8, 0, 8, 0);
            _quickVolSlider.ValueChanged += delegate(double r) {
                double pct = Math.Round(r * 100.0);
                _quickVolPct.Text = _isFa ? JalaliHelper.ToFaDigits(((int)pct).ToString()) + "٪" : ((int)pct) + "%";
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
            _activeGrid.Children.Add(ctrlRow);
            Children.Add(_activeGrid);
        }

        private void FireWake()
        {
            if (WakePoll != null) WakePoll();
        }

        public void SetLanguage(bool isFa)
        {
            _isFa = isFa;
            _emptyTitle.Text = isFa ? "مدیایی در حال پخش نیست" : "No active media playing";
            _emptyDesc.Text = isFa
                ? "موسیقی یا ویدیویی در PotPlayer، مرورگر، Spotify، تلگرام یا VLC پخش کنید تا کنترل‌ها اینجا ظاهر شوند."
                : "Play audio or video in PotPlayer, browser, Spotify, Telegram, or VLC to control it here.";
            _fullVizPanel.ToolTip = isFa ? "کلیک برای توقف / شروع تحلیل صوتی ویژوالایزر" : "Click to pause / resume live audio visualizer";
            if (_mediaSnap != null) UpdateMedia(_mediaSnap, _currentArt);
        }

        public void ApplyTheme()
        {
            _emptyIconWrap.Background = Theme.Surface;
            _emptyIconWrap.BorderBrush = Theme.BorderHairline;
            _emptyIconWrap.Child = Icons.Make(Icons.Music, 22, Theme.TextSecondary, false);
            _emptyTitle.Foreground = Theme.TextPrimary;
            _emptyDesc.Foreground = Theme.TextSecondary;

            _artFrame.BorderBrush = Theme.BorderHairline;
            if (_currentArt == null)
            {
                _artFrame.Background = Theme.Surface;
                _artFrame.Child = Icons.Make(Icons.Music, 28, Theme.AccentBrush, false);
            }
            _appLabel.Foreground = Theme.TextSecondary;
            _titleText.Foreground = Theme.TextPrimary;
            _artistText.Foreground = Theme.TextSecondary;
            _seekPosText.Foreground = Theme.TextSecondary;
            _seekDurText.Foreground = Theme.TextSecondary;
            _seekSlider.ApplyTheme(Theme.AccentBrush);

            _prevBtn.SetColors(Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            _prevBtn.Child = Icons.Make(Icons.Prev, 16, Theme.TextPrimary, false);
            _nextBtn.SetColors(Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            _nextBtn.Child = Icons.Make(Icons.Next, 16, Theme.TextPrimary, false);

            bool playing = _lastIsPlaying.HasValue && _lastIsPlaying.Value;
            _playPauseBtn.SetColors(Theme.AccentBrush, Theme.AccentBrush, null);
            _playPauseBtn.Child = Icons.Make(playing ? Icons.Pause : Icons.Play, 18, Theme.AccentDarkText, false);

            _quickMuteBtn.SetColors(Theme.Surface, Theme.SurfaceHover, Theme.BorderHairline);
            bool muted = _lastMasterMuted.HasValue && _lastMasterMuted.Value;
            _quickMuteBtn.Child = Icons.Make(muted ? Icons.VolumeMuted : Icons.VolumeOn, 15, muted ? Theme.DangerText : Theme.TextPrimary, true);
            _quickVolSlider.ApplyTheme(muted ? Theme.TextMuted : Theme.TextPrimary);
            _quickVolPct.Foreground = Theme.TextSecondary;
            _lastSessionIdsKey = "";
            if (_mediaSnap != null) UpdateMedia(_mediaSnap, _currentArt);
        }

        public void UpdateMedia(MediaSnapshot snap, BitmapImage art)
        {
            _mediaSnap = snap;
            _currentArt = art;
            MediaSessionInfo active = snap != null ? snap.Active : null;

            if (active == null)
            {
                _emptyBox.Visibility = Visibility.Visible;
                _activeGrid.Visibility = Visibility.Collapsed;
                return;
            }

            _emptyBox.Visibility = Visibility.Collapsed;
            _activeGrid.Visibility = Visibility.Visible;
            bool isPlaying = active.Status == "Playing";

            if (art != null)
            {
                _artFrame.Child = null;
                _artFrame.Background = new ImageBrush(art) { Stretch = Stretch.UniformToFill };
            }
            else
            {
                _artFrame.Background = Theme.Surface;
                _artFrame.Child = Icons.Make(Icons.Music, 28, Theme.AccentBrush, false);
            }

            string idsKey = active.Id + "|" + (snap.IsManualSelection ? "M|" : "A|");
            for (int i = 0; i < snap.Sessions.Count; i++) idsKey += snap.Sessions[i].Id + ":" + snap.Sessions[i].Status + ",";
            if (idsKey != _lastSessionIdsKey)
            {
                _lastSessionIdsKey = idsKey;
                _sessionChipsPanel.Children.Clear();
                if (snap.Sessions.Count > 1 || snap.IsManualSelection)
                {
                    _sessionChipsPanel.Visibility = Visibility.Visible;

                    if (snap.IsManualSelection)
                    {
                        TextBlock autoLbl = new TextBlock {
                            Text = _isFa ? "خودکار" : "Auto",
                            FontSize = 10.5, FontWeight = FontWeights.SemiBold,
                            Foreground = Theme.AccentBrush,
                            Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center
                        };
                        NotchButton autoBtn = new NotchButton(autoLbl, 0, 24, 8, Theme.AccentSoftBg, Theme.SurfaceHover, Theme.AccentBorder);
                        autoBtn.Margin = new Thickness(0, 0, 6, 0);
                        autoBtn.ToolTip = _isFa ? "بازگشت به انتخاب خودکار پخش‌کننده" : "Return to automatic player selection";
                        autoBtn.Clicked += delegate { ThreadPool.QueueUserWorkItem(delegate { _mediaSvc.ClearManualSelection(); FireWake(); }); };
                        _sessionChipsPanel.Children.Add(autoBtn);
                    }

                    for (int i = 0; i < snap.Sessions.Count; i++)
                    {
                        MediaSessionInfo s = snap.Sessions[i];
                        bool sel = s.Id == active.Id;
                        StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(9, 0, 9, 0) };
                        if (s.Status == "Playing")
                            sp.Children.Add(new Ellipse { Width = 6, Height = 6, Fill = Theme.AccentBrush, Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center });
                        sp.Children.Add(new TextBlock { Text = s.AppName, FontSize = 11, FontWeight = sel ? FontWeights.SemiBold : FontWeights.Medium, Foreground = sel ? Theme.TextPrimary : Theme.TextSecondary });
                        NotchButton chip = new NotchButton(sp, 0, 24, 8, sel ? Theme.SurfaceHover : Theme.Surface, Theme.SurfaceHover, sel ? (snap.IsManualSelection ? Theme.AccentBorder : Theme.BorderStrong) : Theme.BorderHairline);
                        chip.Margin = new Thickness(0, 0, 6, 0);
                        string sid = s.Id;
                        chip.Clicked += delegate { ThreadPool.QueueUserWorkItem(delegate { _mediaSvc.SelectSession(sid); FireWake(); }); };
                        _sessionChipsPanel.Children.Add(chip);
                    }
                }
                else
                {
                    _sessionChipsPanel.Visibility = Visibility.Collapsed;
                }
            }

            _appLabel.Text = active.AppName;
            string title = string.IsNullOrEmpty(active.Title) ? active.AppName : active.Title;
            _titleText.Text = title;
            _titleText.FlowDirection = StartsWithRtl(title) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

            string sub = !string.IsNullOrEmpty(active.Artist) ? active.Artist
                : (!string.IsNullOrEmpty(active.Album) ? active.Album
                : (isPlaying ? (_isFa ? "در حال پخش" : "Now Playing") : (_isFa ? "متوقف شده" : "Paused")));
            _artistText.Text = sub;
            _artistText.FlowDirection = StartsWithRtl(sub) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

            _prevBtn.SetEnabled(active.CanPrev);
            _nextBtn.SetEnabled(active.CanNext);
            if (!_lastIsPlaying.HasValue || _lastIsPlaying.Value != isPlaying)
            {
                _lastIsPlaying = isPlaying;
                _playPauseBtn.Child = Icons.Make(isPlaying ? Icons.Pause : Icons.Play, 18, Theme.AccentDarkText, false);
            }
            _seekSlider.SetEnabled(active.CanSeek && active.DurationMs > 0);
            _seekDurText.Text = active.DurationMs > 0 ? JalaliHelper.FormatMs(active.DurationMs, _isFa) : "--:--";
            UpdateTimeline();
        }

        public void UpdateTimeline()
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
            _seekPosText.Text = JalaliHelper.FormatMs(pos, _isFa);
            if (a.DurationMs > 0) _seekSlider.SetValue((double)pos / a.DurationMs);
            else _seekSlider.SetValue(0);
        }

        public void UpdateQuickVolume(int masterVolume, bool masterMuted)
        {
            int vol = masterMuted ? 0 : masterVolume;
            _quickVolPct.Text = _isFa ? JalaliHelper.ToFaDigits(vol.ToString()) + "٪" : vol + "%";
            _quickVolSlider.SetValue(vol / 100.0);
            _quickVolSlider.SetFillBrush(masterMuted ? Theme.TextMuted : Theme.TextPrimary);
            if (!_lastMasterMuted.HasValue || _lastMasterMuted.Value != masterMuted)
            {
                _lastMasterMuted = masterMuted;
                _quickMuteBtn.Child = Icons.Make(masterMuted ? Icons.VolumeMuted : Icons.VolumeOn, 15, masterMuted ? Theme.DangerText : Theme.TextPrimary, true);
            }
        }

        public void UpdateVisualizerBars(double[] specBuf, bool playing, bool paused)
        {
            if (_activeGrid.Visibility != Visibility.Visible) return;
            for (int i = 0; i < 24; i++)
            {
                double raw = paused ? 0.16 : (playing ? Math.Max(0.12, Math.Min(1.0, specBuf[i])) : 0.1);
                _fullVizBars[i].Height = Math.Max(3, raw * 22.0);
                _fullVizBars[i].Background = (playing && !paused) ? Theme.AccentBrush : Theme.TextMuted;
                _fullVizBars[i].Opacity = (playing && !paused) ? (0.62 + raw * 0.38) : 0.42;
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
