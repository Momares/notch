using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NativeNotch.Services;

namespace NativeNotch.UI
{
    public class ToolsTabView : Grid
    {
        public readonly FileDropView FileDrop;
        public readonly ClipboardView Clipboard;
        public readonly LauncherView Launcher;

        private bool _isFa = true;
        private int _activeSub = 0; // 0=FileDrop, 1=Clipboard, 2=Launcher

        private readonly Border _switcherWrap;
        private readonly NotchButton[] _subBtns = new NotchButton[3];
        private readonly TextBlock[] _subLabels = new TextBlock[3];
        private readonly System.Windows.Shapes.Path[] _subIcons = new System.Windows.Shapes.Path[3];

        public ToolsTabView(FileDropService fileDropSvc, ClipboardService clipSvc, LauncherService launcherSvc, AppSettings settings)
        {
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Clean 3-segment switcher: File Drop | Clipboard | Launcher
            _switcherWrap = new Border {
                Background = Theme.Surface,
                BorderBrush = Theme.BorderHairline,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(3),
                Margin = new Thickness(0, 0, 0, 8)
            };
            Grid swGrid = new Grid();
            string[] icons = new string[] { Icons.Folder, Icons.ClipboardIcon, Icons.Rocket };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                swGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                System.Windows.Shapes.Path ic = Icons.Make(icons[i], 12, Theme.TextSecondary, true);
                ic.Margin = new Thickness(0, 0, 5, 0);
                TextBlock lbl = new TextBlock { FontSize = 11, FontWeight = FontWeights.Medium, Foreground = Theme.TextSecondary, VerticalAlignment = VerticalAlignment.Center };
                _subIcons[i] = ic;
                _subLabels[i] = lbl;
                sp.Children.Add(ic);
                sp.Children.Add(lbl);

                NotchButton btn = new NotchButton(sp, 0, 24, 7, Brushes.Transparent, Theme.SurfaceHover, null);
                btn.Clicked += delegate { SwitchSub(idx); };
                _subBtns[i] = btn;
                Grid.SetColumn(btn, i);
                swGrid.Children.Add(btn);
            }
            _switcherWrap.Child = swGrid;
            Grid.SetRow(_switcherWrap, 0);
            Children.Add(_switcherWrap);

            // Body views
            Grid body = new Grid();
            FileDrop = new FileDropView(fileDropSvc, settings);
            Clipboard = new ClipboardView(clipSvc, settings);
            Launcher = new LauncherView(launcherSvc);

            body.Children.Add(FileDrop);
            body.Children.Add(Clipboard);
            body.Children.Add(Launcher);
            Grid.SetRow(body, 1);
            Children.Add(body);

            SwitchSub(0);
        }

        public void SwitchSub(int idx)
        {
            _activeSub = idx;
            FileDrop.Visibility = (idx == 0) ? Visibility.Visible : Visibility.Collapsed;
            Clipboard.Visibility = (idx == 1) ? Visibility.Visible : Visibility.Collapsed;
            Launcher.Visibility = (idx == 2) ? Visibility.Visible : Visibility.Collapsed;

            if (idx == 0) FileDrop.OnShown();
            UpdateSwitcherVisual();
        }

        private void UpdateSwitcherVisual()
        {
            for (int i = 0; i < 3; i++)
            {
                bool active = (i == _activeSub);
                _subBtns[i].SetColors(active ? Theme.AccentSoftBg : Brushes.Transparent, Theme.SurfaceHover, active ? Theme.AccentBorder : null);
                _subLabels[i].Foreground = active ? Theme.TextPrimary : Theme.TextSecondary;
                _subLabels[i].FontWeight = active ? FontWeights.SemiBold : FontWeights.Medium;
                _subIcons[i].Stroke = active ? Theme.AccentBrush : Theme.TextSecondary;
            }
        }

        public void SetLanguage(bool isFa)
        {
            _isFa = isFa;
            _subLabels[0].Text = isFa ? "قفسه فایل (File Drop)" : "File Drop";
            _subLabels[1].Text = isFa ? "کلیپ‌بورد" : "Clipboard";
            _subLabels[2].Text = isFa ? "لانچر سریع" : "Launcher";
            FileDrop.SetLanguage(isFa);
            Clipboard.SetLanguage(isFa);
            Launcher.SetLanguage(isFa);
        }

        public void ApplyTheme()
        {
            _switcherWrap.Background = Theme.Surface;
            _switcherWrap.BorderBrush = Theme.BorderHairline;
            UpdateSwitcherVisual();
            FileDrop.ApplyTheme();
            Clipboard.ApplyTheme();
            Launcher.ApplyTheme();
        }
    }
}
