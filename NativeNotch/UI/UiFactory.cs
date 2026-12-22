using System;
using System.IO;
using System.Media;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace NativeNotch.UI
{
    public static class Theme
    {
        public static readonly SolidColorBrush Obsidian = Freeze(Color.FromArgb(250, 21, 23, 24));
        public static readonly LinearGradientBrush ShellBg = MakeShellBg();
        public static readonly LinearGradientBrush LaserEdgeBrush = MakeLaserEdge();
        public static readonly SolidColorBrush Surface = Freeze(Color.FromArgb(255, 24, 33, 34));
        public static readonly SolidColorBrush SurfaceHover = Freeze(Color.FromArgb(255, 31, 45, 47));
        public static readonly SolidColorBrush SurfaceSoft = Freeze(Color.FromArgb(24, 31, 181, 202));
        public static readonly SolidColorBrush BorderHairline = Freeze(Color.FromArgb(52, 62, 130, 140));
        public static readonly SolidColorBrush BorderStrong = Freeze(Color.FromArgb(115, 31, 181, 202));
        public static readonly SolidColorBrush TextPrimary = Freeze(Color.FromRgb(236, 246, 248));
        public static readonly SolidColorBrush TextSecondary = Freeze(Color.FromRgb(155, 181, 185));
        public static readonly SolidColorBrush TextMuted = Freeze(Color.FromRgb(130, 160, 164));
        public static readonly SolidColorBrush AccentDarkText = Freeze(Color.FromRgb(11, 18, 19));
        public static readonly SolidColorBrush FridayText = Freeze(Color.FromRgb(252, 165, 165));
        public static readonly SolidColorBrush DangerText = Freeze(Color.FromRgb(248, 113, 113));
        public static readonly SolidColorBrush DangerBg = Freeze(Color.FromArgb(34, 248, 113, 113));
        public static readonly SolidColorBrush TrackBg = Freeze(Color.FromArgb(46, 155, 181, 185));
        public static readonly SolidColorBrush PeakFill = Freeze(Color.FromArgb(68, 31, 181, 202));
        public static readonly Color DefaultAccentColor = Color.FromRgb(31, 181, 202);
        public static readonly FontFamily UiFont = LoadEmbeddedVazirmatn();

        private static LinearGradientBrush MakeShellBg()
        {
            LinearGradientBrush b = new LinearGradientBrush();
            b.StartPoint = new Point(0, 0);
            b.EndPoint = new Point(0, 1);
            b.GradientStops.Add(new GradientStop(Color.FromArgb(250, 21, 24, 24), 0.0));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(250, 23, 31, 32), 0.65));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(252, 24, 39, 41), 1.0));
            b.Freeze();
            return b;
        }

        private static LinearGradientBrush MakeLaserEdge()
        {
            LinearGradientBrush b = new LinearGradientBrush();
            b.StartPoint = new Point(0, 0.5);
            b.EndPoint = new Point(1, 0.5);
            b.GradientStops.Add(new GradientStop(Color.FromArgb(40, 26, 98, 107), 0.0));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(190, 29, 140, 154), 0.28));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(255, 31, 181, 202), 0.62));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(255, 31, 198, 220), 0.82));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(50, 26, 98, 107), 1.0));
            b.Freeze();
            return b;
        }

        private static FontFamily LoadEmbeddedVazirmatn()
        {
            try
            {
                string fontsDir = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "NotchWindows",
                    "Fonts"
                );
                Directory.CreateDirectory(fontsDir);

                Assembly asm = Assembly.GetExecutingAssembly();
                string[] files = new string[] {
                    "Vazirmatn-Regular.ttf",
                    "Vazirmatn-Medium.ttf",
                    "Vazirmatn-SemiBold.ttf",
                    "Vazirmatn-Bold.ttf"
                };

                bool anyReady = false;
                for (int i = 0; i < files.Length; i++)
                {
                    string targetPath = System.IO.Path.Combine(fontsDir, files[i]);
                    if (!File.Exists(targetPath) || new FileInfo(targetPath).Length < 10000)
                    {
                        using (Stream src = asm.GetManifestResourceStream(files[i]))
                        {
                            if (src != null)
                            {
                                using (FileStream dst = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.Read))
                                {
                                    src.CopyTo(dst);
                                }
                                anyReady = true;
                            }
                        }
                    }
                    else
                    {
                        anyReady = true;
                    }
                }

                if (anyReady)
                {
                    Uri baseUri = new Uri(fontsDir.TrimEnd('\\') + "\\", UriKind.Absolute);
                    return new FontFamily(baseUri, "./#Vazirmatn, Segoe UI");
                }
            }
            catch { }
            return new FontFamily("Segoe UI, Tahoma");
        }

        public static SolidColorBrush Freeze(Color c)
        {
            SolidColorBrush b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }
    }

    public static class Icons
    {
        public static System.Windows.Shapes.Path Make(string data, double size, Brush fill, bool strokeOnly)
        {
            System.Windows.Shapes.Path p = new System.Windows.Shapes.Path();
            p.FlowDirection = FlowDirection.LeftToRight;
            p.Data = Geometry.Parse(data);
            p.Width = size;
            p.Height = size;
            p.Stretch = Stretch.Uniform;
            p.SnapsToDevicePixels = false;
            if (strokeOnly)
            {
                p.Stroke = fill;
                p.StrokeThickness = 1.9;
                p.StrokeStartLineCap = PenLineCap.Round;
                p.StrokeEndLineCap = PenLineCap.Round;
                p.StrokeLineJoin = PenLineJoin.Round;
            }
            else
            {
                p.Fill = fill;
            }
            return p;
        }

        public const string Play = "M7.5,4.8 C7.5,3.7 8.7,3.0 9.7,3.6 L19.8,9.8 C20.7,10.3 20.7,11.7 19.8,12.2 L9.7,18.4 C8.7,19.0 7.5,18.3 7.5,17.2 Z";
        public const string Pause = "M6,4.5 H10.2 V19.5 H6 Z M13.8,4.5 H18 V19.5 H13.8 Z";
        public const string Prev = "M4.5,5.5 H6.9 V18.5 H4.5 Z M18.6,6.2 C18.6,5.2 17.5,4.6 16.7,5.2 L8.2,11.0 C7.5,11.5 7.5,12.5 8.2,13.0 L16.7,18.8 C17.5,19.4 18.6,18.8 18.6,17.8 Z";
        public const string Next = "M17.1,5.5 H19.5 V18.5 H17.1 Z M5.4,6.2 C5.4,5.2 6.5,4.6 7.3,5.2 L15.8,11.0 C16.5,11.5 16.5,12.5 15.8,13.0 L7.3,18.8 C6.5,19.4 5.4,18.8 5.4,17.8 Z";
        public const string VolumeOn = "M3,9.2 H7.5 L12.8,4.8 V19.2 L7.5,14.8 H3 Z M15.8,8.8 C17.4,10.5 17.4,13.5 15.8,15.2 M18.5,6.2 C21.2,9.3 21.2,14.7 18.5,17.8";
        public const string VolumeMuted = "M3,9.2 H7.5 L12.8,4.8 V19.2 L7.5,14.8 H3 Z M16,9.5 L20.5,14.5 M20.5,9.5 L16,14.5";
        public const string Music = "M19,3.6 L10.5,5 V15.3 A3.2,3.2 0 1 0 12.5,18.2 V9.1 L19,8 V13.3 A3.2,3.2 0 1 0 21,16.2 V3.6 Z";
        public const string Sliders = "M6,4 V20 M12,4 V20 M18,4 V20 M4,9 H8 M10,15 H14 M16,11 H20";
        public const string Clock = "M12,3.5 A8.5,8.5 0 1 1 11.99,3.5 Z M12,7.5 V12.3 L15.2,14.2";
        public const string Activity = "M3,13 H7.2 L9.8,6.5 L14.2,17.5 L16.8,11 H21";
        public const string Pin = "M15.5,4.5 L19.5,8.5 L16,12 L16.5,16 L12.5,12 L8,16.5 L6.5,19.5 L9.5,18 L14,13.5 L10,9.5 L14,10 Z";
        public const string Reset = "M4.5,12 A7.5,7.5 0 1 0 6.7,6.7 L4.5,9 M4.5,4.5 V9 H9";
        public const string ChevronRight = "M9.5,6 L15.5,12 L9.5,18";
        public const string ChevronLeft = "M14.5,6 L8.5,12 L14.5,18";
        public const string Battery = "M2.5,7 H19.5 V17 H2.5 Z M21,10.2 V13.8";
        public const string CheckList = "M4,7 L6.2,9.2 L10,5.2 M13,7.5 H20 M4,13 L6.2,15.2 L10,11.2 M13,13.5 H20 M4,19 H20";
        public const string Check = "M5,12.5 L9.8,17.2 L19,7.5";
        public const string CloseX = "M6.5,6.5 L17.5,17.5 M17.5,6.5 L6.5,17.5";
        public const string Plus = "M12,5 V19 M5,12 H19";
    }

    public class NotchTextInput : Border
    {
        public readonly TextBox Box;
        public readonly TextBlock Placeholder;

        public NotchTextInput(string placeholderText, double height)
        {
            Height = height;
            CornerRadius = new CornerRadius(8);
            Background = Theme.Obsidian;
            BorderBrush = Theme.BorderHairline;
            BorderThickness = new Thickness(1);
            Padding = new Thickness(8, 0, 8, 0);

            Grid g = new Grid();
            Placeholder = new TextBlock {
                Text = placeholderText,
                FontSize = 11.5,
                Foreground = Theme.TextMuted,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };

            Box = new TextBox {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = Theme.TextPrimary,
                CaretBrush = Theme.TextPrimary,
                FontSize = 11.5,
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(0)
            };

            Box.TextChanged += delegate {
                Placeholder.Visibility = string.IsNullOrEmpty(Box.Text) ? Visibility.Visible : Visibility.Collapsed;
            };
            Box.GotFocus += delegate {
                BorderBrush = Theme.BorderStrong;
            };
            Box.LostFocus += delegate {
                BorderBrush = Theme.BorderHairline;
            };

            g.Children.Add(Placeholder);
            g.Children.Add(Box);
            Child = g;
        }
    }

    public class NotchButton : Border
    {
        public event Action Clicked;
        private Brush _normalBg;
        private Brush _hoverBg;
        private bool _isEnabled = true;

        public NotchButton(UIElement content, double width, double height, double radius, Brush normalBg, Brush hoverBg, Brush borderBrush)
        {
            _normalBg = normalBg;
            _hoverBg = hoverBg;
            if (width > 0) Width = width;
            if (height > 0) Height = height;
            CornerRadius = new CornerRadius(radius);
            Background = normalBg;
            BorderBrush = borderBrush ?? Brushes.Transparent;
            BorderThickness = new Thickness(borderBrush != null ? 1 : 0);
            Cursor = Cursors.Hand;
            SnapsToDevicePixels = true;

            if (content != null)
            {
                content.IsHitTestVisible = false;
                Child = content;
            }

            MouseEnter += delegate { if (_isEnabled) Background = _hoverBg; };
            MouseLeave += delegate { Background = _normalBg; Opacity = _isEnabled ? 1.0 : 0.38; };
            MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) {
                if (!_isEnabled) return;
                e.Handled = true;
                Opacity = 0.82;
                CaptureMouse();
            };
            LostMouseCapture += delegate {
                Opacity = _isEnabled ? 1.0 : 0.38;
                Background = IsMouseOver && _isEnabled ? _hoverBg : _normalBg;
            };
            MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) {
                if (!IsMouseCaptured) return;
                e.Handled = true;
                ReleaseMouseCapture();
                Opacity = _isEnabled ? 1.0 : 0.38;
                Point pt = e.GetPosition(this);
                if (_isEnabled && pt.X >= -4 && pt.X <= ActualWidth + 4 && pt.Y >= -4 && pt.Y <= ActualHeight + 4)
                {
                    if (Clicked != null) Clicked();
                }
            };
        }

        public void SetColors(Brush normalBg, Brush hoverBg, Brush borderBrush)
        {
            _normalBg = normalBg;
            _hoverBg = hoverBg;
            Background = IsMouseOver && _isEnabled ? hoverBg : normalBg;
            if (borderBrush != null)
            {
                BorderBrush = borderBrush;
                BorderThickness = new Thickness(1);
            }
            else
            {
                BorderBrush = Brushes.Transparent;
                BorderThickness = new Thickness(0);
            }
        }

        public void SetEnabled(bool enabled)
        {
            _isEnabled = enabled;
            Cursor = enabled ? Cursors.Hand : Cursors.Arrow;
            Opacity = enabled ? 1.0 : 0.38;
            if (!enabled) Background = _normalBg;
        }
    }

    public class NotchSlider : Grid
    {
        public event Action<double> ValueChanged;
        public event Action<double> DragCompleted;

        private readonly Border _track;
        private readonly Border _peakBar;
        private readonly Border _fillBar;
        private readonly Ellipse _thumb;
        private double _value = 0; // 0..1
        private double _peak = 0;  // 0..1
        private bool _dragging = false;
        private bool _enabled = true;

        public bool IsDragging { get { return _dragging; } }

        public NotchSlider(double trackHeight, Brush fillBrush)
        {
            Height = 20;
            Background = Brushes.Transparent;
            Cursor = Cursors.Hand;
            FlowDirection = FlowDirection.LeftToRight;

            _track = new Border();
            _track.Height = trackHeight;
            _track.CornerRadius = new CornerRadius(trackHeight / 2.0);
            _track.Background = Theme.TrackBg;
            _track.VerticalAlignment = VerticalAlignment.Center;
            _track.ClipToBounds = true;

            Grid inner = new Grid();
            _peakBar = new Border();
            _peakBar.HorizontalAlignment = HorizontalAlignment.Left;
            _peakBar.Background = Theme.PeakFill;
            _peakBar.CornerRadius = new CornerRadius(trackHeight / 2.0);
            _peakBar.Width = 0;

            _fillBar = new Border();
            _fillBar.HorizontalAlignment = HorizontalAlignment.Left;
            _fillBar.Background = fillBrush;
            _fillBar.CornerRadius = new CornerRadius(trackHeight / 2.0);
            _fillBar.Width = 0;

            inner.Children.Add(_peakBar);
            inner.Children.Add(_fillBar);
            _track.Child = inner;

            _thumb = new Ellipse();
            _thumb.Width = 12;
            _thumb.Height = 12;
            _thumb.Fill = Brushes.White;
            _thumb.Stroke = Theme.Freeze(Color.FromArgb(110, 0, 0, 0));
            _thumb.StrokeThickness = 1;
            _thumb.HorizontalAlignment = HorizontalAlignment.Left;
            _thumb.VerticalAlignment = VerticalAlignment.Center;
            _thumb.IsHitTestVisible = false;

            Children.Add(_track);
            Children.Add(_thumb);

            SizeChanged += delegate { UpdateVisual(); };
            MouseEnter += delegate { if (_enabled) { _thumb.Width = 14; _thumb.Height = 14; UpdateVisual(); } };
            MouseLeave += delegate { if (!_dragging) { _thumb.Width = 12; _thumb.Height = 12; UpdateVisual(); } };
            MouseLeftButtonDown += OnDown;
            MouseMove += OnMove;
            MouseLeftButtonUp += OnUp;
        }

        public void SetFillBrush(Brush b)
        {
            _fillBar.Background = b;
        }

        public void SetEnabled(bool enabled)
        {
            _enabled = enabled;
            Cursor = enabled ? Cursors.Hand : Cursors.Arrow;
            Opacity = enabled ? 1.0 : 0.45;
        }

        public void SetValue(double ratio)
        {
            if (_dragging) return;
            _value = Math.Max(0.0, Math.Min(1.0, ratio));
            UpdateVisual();
        }

        public void SetPeak(double ratio)
        {
            _peak = Math.Max(0.0, Math.Min(1.0, ratio));
            double w = ActualWidth;
            if (w > 0) _peakBar.Width = w * _peak;
        }

        private void UpdateVisual()
        {
            double w = ActualWidth;
            if (w <= 0) return;
            _fillBar.Width = w * _value;
            _peakBar.Width = w * _peak;
            double thumbLeft = Math.Max(0, Math.Min(w - _thumb.Width, w * _value - _thumb.Width / 2.0));
            _thumb.Margin = new Thickness(thumbLeft, 0, 0, 0);
        }

        private double RatioFromPoint(Point p)
        {
            if (ActualWidth <= 0) return 0;
            return Math.Max(0.0, Math.Min(1.0, p.X / ActualWidth));
        }

        private void OnDown(object sender, MouseButtonEventArgs e)
        {
            if (!_enabled) return;
            e.Handled = true;
            _dragging = true;
            CaptureMouse();
            _value = RatioFromPoint(e.GetPosition(this));
            UpdateVisual();
            if (ValueChanged != null) ValueChanged(_value);
        }

        private void OnMove(object sender, MouseEventArgs e)
        {
            if (!_dragging) return;
            _value = RatioFromPoint(e.GetPosition(this));
            UpdateVisual();
            if (ValueChanged != null) ValueChanged(_value);
        }

        private void OnUp(object sender, MouseButtonEventArgs e)
        {
            if (!_dragging) return;
            _dragging = false;
            ReleaseMouseCapture();
            _value = RatioFromPoint(e.GetPosition(this));
            UpdateVisual();
            if (DragCompleted != null) DragCompleted(_value);
            if (!IsMouseOver) { _thumb.Width = 12; _thumb.Height = 12; UpdateVisual(); }
        }
    }

    public static class SoundChime
    {
        public static void PlayGentleChime()
        {
            try
            {
                // Generate a soft 450ms harmonic sine chime WAV in memory (zero external files)
                int sampleRate = 22050;
                double durationSec = 0.55;
                int samples = (int)(sampleRate * durationSec);
                using (MemoryStream ms = new MemoryStream())
                using (BinaryWriter bw = new BinaryWriter(ms))
                {
                    int dataLen = samples * 2;
                    bw.Write(new char[] { 'R', 'I', 'F', 'F' });
                    bw.Write(36 + dataLen);
                    bw.Write(new char[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                    bw.Write(16);
                    bw.Write((short)1); // PCM
                    bw.Write((short)1); // Mono
                    bw.Write(sampleRate);
                    bw.Write(sampleRate * 2);
                    bw.Write((short)2);
                    bw.Write((short)16);
                    bw.Write(new char[] { 'd', 'a', 't', 'a' });
                    bw.Write(dataLen);

                    for (int i = 0; i < samples; i++)
                    {
                        double t = (double)i / sampleRate;
                        double env = Math.Exp(-t * 5.8) * Math.Min(1.0, t / 0.015);
                        double s = 0.55 * Math.Sin(2.0 * Math.PI * 587.33 * t)
                                 + 0.35 * Math.Sin(2.0 * Math.PI * 880.0 * t)
                                 + 0.20 * Math.Sin(2.0 * Math.PI * 1174.66 * t);
                        short val = (short)(s * env * 11000.0);
                        bw.Write(val);
                    }
                    bw.Flush();
                    ms.Position = 0;
                    using (SoundPlayer sp = new SoundPlayer(ms))
                    {
                        sp.Play();
                    }
                }
            }
            catch
            {
                try { SystemSounds.Asterisk.Play(); } catch { }
            }
        }
    }
}
