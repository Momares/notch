using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using NativeNotch.Services;

namespace NativeNotch.UI
{
    public class AudioTabView : Grid
    {
        public event Action WakePoll;

        private readonly AudioService _audioSvc;
        private bool _isFa = true;
        private AudioSnapshot _lastSnap = null;
        private bool? _lastMasterMuted = null;
        private string _lastPidsKey = "";

        private readonly Border _masterCard;
        private readonly TextBlock _deviceLabel;
        private readonly TextBlock _masterPct;
        private readonly NotchButton _masterMuteBtn;
        private readonly NotchSlider _masterSlider;
        private readonly TextBlock _appsHeaderLabel;
        private readonly TextBlock _appsCountLabel;
        private readonly StackPanel _appsPanel;
        private readonly TextBlock _emptyText;
        private readonly Dictionary<int, AppRow> _rows = new Dictionary<int, AppRow>();

        private class AppRow
        {
            public Border Root;
            public Ellipse Dot;
            public TextBlock NameText;
            public NotchButton MuteBtn;
            public NotchSlider Slider;
            public TextBlock PctText;
            public bool LastMuted;
        }

        public AudioTabView(AudioService audioSvc)
        {
            _audioSvc = audioSvc;

            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            _masterCard = new Border {
                Background = Theme.Surface, BorderBrush = Theme.BorderHairline, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 10, 12, 10), Margin = new Thickness(0, 0, 0, 10)
            };
            StackPanel masterStack = new StackPanel();
            Grid head = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _deviceLabel = new TextBlock { Text = "Audio Output", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis };
            _masterPct = new TextBlock { Text = "0%", FontSize = 12.5, FontWeight = FontWeights.Bold, Foreground = Theme.TextPrimary };
            Grid.SetColumn(_deviceLabel, 0);
            Grid.SetColumn(_masterPct, 1);
            head.Children.Add(_deviceLabel);
            head.Children.Add(_masterPct);

            Grid masterRow = new Grid { FlowDirection = FlowDirection.LeftToRight };
            masterRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            masterRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _masterMuteBtn = new NotchButton(Icons.Make(Icons.VolumeOn, 15, Theme.TextPrimary, true), 30, 30, 9, Theme.Obsidian, Theme.SurfaceHover, Theme.BorderHairline);
            _masterMuteBtn.Margin = new Thickness(0, 0, 10, 0);
            _masterMuteBtn.Clicked += delegate { ThreadPool.QueueUserWorkItem(delegate { _audioSvc.ToggleMasterMute(); Thread.Sleep(50); FireWake(); }); };

            _masterSlider = new NotchSlider(8, Theme.AccentBrush);
            _masterSlider.ValueChanged += delegate(double r) {
                int pct = (int)Math.Round(r * 100.0);
                _masterPct.Text = _isFa ? JalaliHelper.ToFaDigits(pct.ToString()) + "٪" : pct + "%";
                ThreadPool.QueueUserWorkItem(delegate { _audioSvc.SetMasterVolume(pct); });
            };
            Grid.SetColumn(_masterMuteBtn, 0);
            Grid.SetColumn(_masterSlider, 1);
            masterRow.Children.Add(_masterMuteBtn);
            masterRow.Children.Add(_masterSlider);

            masterStack.Children.Add(head);
            masterStack.Children.Add(masterRow);
            _masterCard.Child = masterStack;
            Grid.SetRow(_masterCard, 0);
            Children.Add(_masterCard);

            Grid appsHead = new Grid { Margin = new Thickness(2, 0, 2, 6) };
            appsHead.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            appsHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _appsHeaderLabel = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextSecondary };
            _appsCountLabel = new TextBlock { FontSize = 11, Foreground = Theme.TextMuted };
            Grid.SetColumn(_appsHeaderLabel, 0);
            Grid.SetColumn(_appsCountLabel, 1);
            appsHead.Children.Add(_appsHeaderLabel);
            appsHead.Children.Add(_appsCountLabel);
            Grid.SetRow(appsHead, 1);
            Children.Add(appsHead);

            Grid listHost = new Grid();
            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            _appsPanel = new StackPanel();
            sv.Content = _appsPanel;

            _emptyText = new TextBlock {
                FontSize = 12, Foreground = Theme.TextSecondary,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed
            };
            listHost.Children.Add(sv);
            listHost.Children.Add(_emptyText);
            Grid.SetRow(listHost, 2);
            Children.Add(listHost);
        }

        private void FireWake()
        {
            if (WakePoll != null) WakePoll();
        }

        public void SetLanguage(bool isFa)
        {
            _isFa = isFa;
            _appsHeaderLabel.Text = isFa ? "میکسر برنامه‌های در حال اجرا" : "Per-App Audio Mixer";
            _emptyText.Text = isFa ? "هیچ برنامه‌ای خروجی صوتی فعال ندارد." : "No active audio sessions found.";
            if (_lastSnap != null) UpdateAudio(_lastSnap);
        }

        public void ApplyTheme()
        {
            _masterCard.Background = Theme.Surface;
            _masterCard.BorderBrush = Theme.BorderHairline;
            _deviceLabel.Foreground = Theme.TextPrimary;
            _masterPct.Foreground = Theme.TextPrimary;
            _masterMuteBtn.SetColors(Theme.Obsidian, Theme.SurfaceHover, Theme.BorderHairline);
            bool muted = _lastMasterMuted.HasValue && _lastMasterMuted.Value;
            _masterMuteBtn.Child = Icons.Make(muted ? Icons.VolumeMuted : Icons.VolumeOn, 15, muted ? Theme.DangerText : Theme.TextPrimary, true);
            _masterSlider.ApplyTheme(muted ? Theme.TextMuted : Theme.AccentBrush);
            _appsHeaderLabel.Foreground = Theme.TextSecondary;
            _appsCountLabel.Foreground = Theme.TextMuted;
            _emptyText.Foreground = Theme.TextSecondary;
            _lastPidsKey = "";
            if (_lastSnap != null) UpdateAudio(_lastSnap);
        }

        public void UpdateAudio(AudioSnapshot snap)
        {
            _lastSnap = snap;
            int vol = snap.MasterMuted ? 0 : snap.MasterVolume;
            _deviceLabel.Text = snap.DeviceName;
            _masterPct.Text = _isFa ? JalaliHelper.ToFaDigits(vol.ToString()) + "٪" : vol + "%";
            _masterSlider.SetValue(vol / 100.0);
            _masterSlider.SetPeak(snap.MasterMuted ? 0 : snap.MasterPeak);
            _masterSlider.SetFillBrush(snap.MasterMuted ? Theme.TextMuted : Theme.AccentBrush);

            if (!_lastMasterMuted.HasValue || _lastMasterMuted.Value != snap.MasterMuted)
            {
                _lastMasterMuted = snap.MasterMuted;
                _masterMuteBtn.Child = Icons.Make(snap.MasterMuted ? Icons.VolumeMuted : Icons.VolumeOn, 15, snap.MasterMuted ? Theme.DangerText : Theme.TextPrimary, true);
            }

            if (!snap.IncludesSessions) return;

            _appsCountLabel.Text = _isFa
                ? JalaliHelper.ToFaDigits(snap.Sessions.Count.ToString()) + " برنامه"
                : snap.Sessions.Count + " apps";

            if (snap.Sessions.Count == 0)
            {
                _appsPanel.Children.Clear();
                _rows.Clear();
                _lastPidsKey = "";
                _emptyText.Visibility = Visibility.Visible;
                return;
            }

            _emptyText.Visibility = Visibility.Collapsed;
            string pidsKey = "";
            for (int i = 0; i < snap.Sessions.Count; i++) pidsKey += snap.Sessions[i].Pid + ",";

            if (pidsKey != _lastPidsKey)
            {
                _lastPidsKey = pidsKey;
                _appsPanel.Children.Clear();
                _rows.Clear();
                for (int i = 0; i < snap.Sessions.Count; i++)
                {
                    AppRow row = CreateRow(snap.Sessions[i]);
                    _rows[snap.Sessions[i].Pid] = row;
                    _appsPanel.Children.Add(row.Root);
                }
            }

            for (int i = 0; i < snap.Sessions.Count; i++)
            {
                AudioAppInfo app = snap.Sessions[i];
                if (!_rows.ContainsKey(app.Pid)) continue;
                AppRow row = _rows[app.Pid];
                int av = app.Muted ? 0 : app.Volume;
                row.Dot.Fill = (app.Active && !app.Muted) ? Theme.AccentBrush : Theme.BorderStrong;
                row.NameText.Text = app.Name;
                row.Slider.SetValue(av / 100.0);
                row.Slider.SetPeak(app.Muted ? 0 : app.Peak);
                row.Slider.SetFillBrush(app.Muted ? Theme.TextMuted : Theme.TextPrimary);
                row.PctText.Text = _isFa ? JalaliHelper.ToFaDigits(av.ToString()) + "٪" : av + "%";
                if (row.LastMuted != app.Muted)
                {
                    row.LastMuted = app.Muted;
                    row.MuteBtn.Child = Icons.Make(app.Muted ? Icons.VolumeMuted : Icons.VolumeOn, 13, app.Muted ? Theme.DangerText : Theme.TextPrimary, true);
                }
            }
        }

        private AppRow CreateRow(AudioAppInfo app)
        {
            int pid = app.Pid;
            Border card = new Border {
                Background = Theme.Surface,
                BorderBrush = Theme.BorderHairline,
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
            TextBlock name = new TextBlock { Text = app.Name, FontSize = 12, FontWeight = FontWeights.Medium, Foreground = Theme.TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 220 };
            info.Children.Add(dot);
            info.Children.Add(name);
            Grid.SetColumn(info, 0);
            g.Children.Add(info);

            Grid ctls = new Grid { Width = 236, FlowDirection = FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Center };
            ctls.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ctls.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            ctls.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            NotchButton muteBtn = new NotchButton(Icons.Make(app.Muted ? Icons.VolumeMuted : Icons.VolumeOn, 13, app.Muted ? Theme.DangerText : Theme.TextPrimary, true), 26, 26, 8, Theme.Obsidian, Theme.SurfaceHover, Theme.BorderHairline);
            muteBtn.Clicked += delegate { ThreadPool.QueueUserWorkItem(delegate { _audioSvc.ToggleAppMute(pid); Thread.Sleep(50); FireWake(); }); };

            NotchSlider slider = new NotchSlider(6, Theme.TextPrimary);
            slider.Margin = new Thickness(8, 0, 8, 0);
            TextBlock pct = new TextBlock { Text = "100%", FontSize = 11, Foreground = Theme.TextSecondary, MinWidth = 34, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };

            slider.ValueChanged += delegate(double r) {
                int v = (int)Math.Round(r * 100.0);
                pct.Text = _isFa ? JalaliHelper.ToFaDigits(v.ToString()) + "٪" : v + "%";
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
            return new AppRow { Root = card, Dot = dot, NameText = name, MuteBtn = muteBtn, Slider = slider, PctText = pct, LastMuted = app.Muted };
        }
    }
}
