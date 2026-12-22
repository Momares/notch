using System;
using System.Globalization;
using System.IO;
using System.Media;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using NativeNotch.Services;

namespace NativeNotch.UI
{
    public static class Theme
    {
        public static event Action Changed;

        public static string CurrentThemeName { get; private set; }
        public static bool IsLight { get; private set; }

        public static SolidColorBrush Obsidian { get; private set; }
        public static Brush ShellBg { get; private set; }
        public static Brush LaserEdgeBrush { get; private set; }
        public static SolidColorBrush Surface { get; private set; }
        public static SolidColorBrush SurfaceHover { get; private set; }
        public static SolidColorBrush SurfaceSoft { get; private set; }
        public static SolidColorBrush BorderHairline { get; private set; }
        public static SolidColorBrush BorderStrong { get; private set; }
        public static SolidColorBrush TextPrimary { get; private set; }
        public static SolidColorBrush TextSecondary { get; private set; }
        public static SolidColorBrush TextMuted { get; private set; }
        public static SolidColorBrush AccentDarkText { get; private set; }
        public static SolidColorBrush FridayText { get; private set; }
        public static SolidColorBrush DangerText { get; private set; }
        public static SolidColorBrush DangerBg { get; private set; }
        public static SolidColorBrush SuccessText { get; private set; }
        public static SolidColorBrush SuccessBg { get; private set; }
        public static SolidColorBrush TrackBg { get; private set; }
        public static SolidColorBrush PeakFill { get; private set; }
        public static Color AccentColor { get; private set; }
        public static SolidColorBrush AccentBrush { get; private set; }
        public static SolidColorBrush AccentSoftBg { get; private set; }
        public static SolidColorBrush AccentBorder { get; private set; }

        public static readonly Color DefaultAccentColor = Color.FromRgb(31, 181, 202);
        public static readonly FontFamily UiFont = LoadEmbeddedVazirmatn();

        static Theme()
        {
            ApplyTheme("teal", "#1FB5CA");
        }

        public static Color ParseHexColor(string hex, Color fallback)
        {
            if (string.IsNullOrWhiteSpace(hex)) return fallback;
            string s = hex.Trim().TrimStart('#');
            if (s.Length == 6)
            {
                try
                {
                    byte r = byte.Parse(s.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    byte g = byte.Parse(s.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    byte b = byte.Parse(s.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    return Color.FromRgb(r, g, b);
                }
                catch { }
            }
            return fallback;
        }

        public static string ToHex(Color c)
        {
            return string.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
        }

        private static double RelativeLuminance(Color c)
        {
            double r = c.R / 255.0; r = r <= 0.03928 ? r / 12.92 : Math.Pow((r + 0.055) / 1.055, 2.4);
            double g = c.G / 255.0; g = g <= 0.03928 ? g / 12.92 : Math.Pow((g + 0.055) / 1.055, 2.4);
            double b = c.B / 255.0; b = b <= 0.03928 ? b / 12.92 : Math.Pow((b + 0.055) / 1.055, 2.4);
            return 0.2126 * r + 0.7152 * g + 0.0722 * b;
        }

        public static void ApplyTheme(string themeName, string accentHex)
        {
            string t = string.IsNullOrEmpty(themeName) ? "teal" : themeName.ToLowerInvariant();
            if (t != "teal" && t != "black" && t != "glass" && t != "light") t = "teal";
            CurrentThemeName = t;
            IsLight = (t == "light");

            Color acc = ParseHexColor(accentHex, DefaultAccentColor);
            AccentColor = acc;
            AccentBrush = Freeze(acc);
            AccentSoftBg = Freeze(Color.FromArgb((byte)(IsLight ? 36 : 34), acc.R, acc.G, acc.B));
            AccentBorder = Freeze(Color.FromArgb((byte)(IsLight ? 140 : 120), acc.R, acc.G, acc.B));

            double lum = RelativeLuminance(acc);
            AccentDarkText = lum > 0.34
                ? Freeze(Color.FromRgb(10, 16, 18))
                : Freeze(Color.FromRgb(255, 255, 255));

            SuccessText = IsLight ? Freeze(Color.FromRgb(5, 122, 85)) : Freeze(Color.FromRgb(52, 211, 153));
            SuccessBg = Freeze(Color.FromArgb(36, 16, 185, 129));
            DangerText = IsLight ? Freeze(Color.FromRgb(200, 30, 30)) : Freeze(Color.FromRgb(248, 113, 113));
            DangerBg = Freeze(Color.FromArgb(34, 248, 113, 113));

            if (t == "black")
            {
                Obsidian = Freeze(Color.FromArgb(254, 5, 5, 6));
                ShellBg = Freeze(Color.FromArgb(254, 6, 6, 8));
                Surface = Freeze(Color.FromArgb(255, 18, 18, 21));
                SurfaceHover = Freeze(Color.FromArgb(255, 30, 30, 36));
                SurfaceSoft = Freeze(Color.FromArgb(20, 255, 255, 255));
                BorderHairline = Freeze(Color.FromArgb(34, 255, 255, 255));
                BorderStrong = Freeze(Color.FromArgb(72, 255, 255, 255));
                TextPrimary = Freeze(Color.FromRgb(246, 246, 248));
                TextSecondary = Freeze(Color.FromRgb(176, 176, 186));
                TextMuted = Freeze(Color.FromRgb(140, 140, 152));
                FridayText = Freeze(Color.FromRgb(252, 165, 165));
                TrackBg = Freeze(Color.FromArgb(44, 255, 255, 255));
                PeakFill = Freeze(Color.FromArgb(64, acc.R, acc.G, acc.B));
                LaserEdgeBrush = MakeLaserEdge(acc, 165);
            }
            else if (t == "glass")
            {
                Obsidian = Freeze(Color.FromArgb(196, 16, 20, 24));
                LinearGradientBrush gbg = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
                gbg.GradientStops.Add(new GradientStop(Color.FromArgb(202, 22, 28, 34), 0.0));
                gbg.GradientStops.Add(new GradientStop(Color.FromArgb(186, 14, 19, 24), 1.0));
                gbg.Freeze();
                ShellBg = gbg;
                Surface = Freeze(Color.FromArgb(156, 28, 36, 44));
                SurfaceHover = Freeze(Color.FromArgb(195, 42, 54, 64));
                SurfaceSoft = Freeze(Color.FromArgb(34, 255, 255, 255));
                BorderHairline = Freeze(Color.FromArgb(62, 255, 255, 255));
                BorderStrong = Freeze(Color.FromArgb(120, 255, 255, 255));
                TextPrimary = Freeze(Color.FromRgb(248, 251, 253));
                TextSecondary = Freeze(Color.FromRgb(194, 210, 220));
                TextMuted = Freeze(Color.FromRgb(156, 176, 190));
                FridayText = Freeze(Color.FromRgb(253, 175, 175));
                TrackBg = Freeze(Color.FromArgb(56, 255, 255, 255));
                PeakFill = Freeze(Color.FromArgb(78, acc.R, acc.G, acc.B));
                LaserEdgeBrush = MakeLaserEdge(acc, 210);
            }
            else if (t == "light")
            {
                Obsidian = Freeze(Color.FromArgb(248, 245, 247, 250));
                LinearGradientBrush lbg = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
                lbg.GradientStops.Add(new GradientStop(Color.FromArgb(250, 250, 251, 253), 0.0));
                lbg.GradientStops.Add(new GradientStop(Color.FromArgb(250, 238, 242, 246), 1.0));
                lbg.Freeze();
                ShellBg = lbg;
                Surface = Freeze(Color.FromArgb(255, 255, 255, 255));
                SurfaceHover = Freeze(Color.FromArgb(255, 230, 236, 242));
                SurfaceSoft = Freeze(Color.FromArgb(20, 15, 23, 42));
                BorderHairline = Freeze(Color.FromArgb(32, 15, 23, 42));
                BorderStrong = Freeze(Color.FromArgb(72, 15, 23, 42));
                TextPrimary = Freeze(Color.FromRgb(17, 24, 39));
                TextSecondary = Freeze(Color.FromRgb(71, 85, 105));
                TextMuted = Freeze(Color.FromRgb(100, 116, 139));
                FridayText = Freeze(Color.FromRgb(185, 28, 28));
                TrackBg = Freeze(Color.FromArgb(36, 15, 23, 42));
                PeakFill = Freeze(Color.FromArgb(62, acc.R, acc.G, acc.B));
                LaserEdgeBrush = MakeLaserEdge(acc, 235);
            }
            else // "teal" — user's signature petroleum-teal slate
            {
                Obsidian = Freeze(Color.FromArgb(250, 21, 23, 24));
                LinearGradientBrush sbg = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
                sbg.GradientStops.Add(new GradientStop(Color.FromArgb(250, 21, 24, 24), 0.0));
                sbg.GradientStops.Add(new GradientStop(Color.FromArgb(250, 23, 31, 32), 0.65));
                sbg.GradientStops.Add(new GradientStop(Color.FromArgb(252, 24, 39, 41), 1.0));
                sbg.Freeze();
                ShellBg = sbg;
                Surface = Freeze(Color.FromArgb(255, 24, 33, 34));
                SurfaceHover = Freeze(Color.FromArgb(255, 31, 45, 47));
                SurfaceSoft = Freeze(Color.FromArgb(24, acc.R, acc.G, acc.B));
                BorderHairline = Freeze(Color.FromArgb(52, 62, 130, 140));
                BorderStrong = Freeze(Color.FromArgb(115, acc.R, acc.G, acc.B));
                TextPrimary = Freeze(Color.FromRgb(236, 246, 248));
                TextSecondary = Freeze(Color.FromRgb(155, 181, 185));
                TextMuted = Freeze(Color.FromRgb(130, 160, 164));
                FridayText = Freeze(Color.FromRgb(252, 165, 165));
                TrackBg = Freeze(Color.FromArgb(46, 155, 181, 185));
                PeakFill = Freeze(Color.FromArgb(68, acc.R, acc.G, acc.B));
                LaserEdgeBrush = MakeLaserEdge(acc, 255);
            }

            if (Changed != null) Changed();
        }

        private static LinearGradientBrush MakeLaserEdge(Color acc, byte peakAlpha)
        {
            LinearGradientBrush b = new LinearGradientBrush { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5) };
            b.GradientStops.Add(new GradientStop(Color.FromArgb(35, acc.R, acc.G, acc.B), 0.0));
            b.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(peakAlpha * 0.72), acc.R, acc.G, acc.B), 0.28));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(peakAlpha, acc.R, acc.G, acc.B), 0.68));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(45, acc.R, acc.G, acc.B), 1.0));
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
            catch (Exception ex)
            {
                AppLogger.Error("Theme.FontLoad", ex, 60);
            }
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
            p.IsHitTestVisible = false;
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
        public const string Bolt = "M13,2.5 L5.5,13 H11.5 L10.5,21.5 L18.5,10.5 H12.5 Z";
        public const string Headphones = "M4,13 V11 A8,8 0 0 1 20,11 V13 M4,13 H6.5 A1.5,1.5 0 0 1 8,14.5 V17.5 A1.5,1.5 0 0 1 6.5,19 H5 A2,2 0 0 1 3,17 V14 A1,1 0 0 1 4,13 Z M20,13 H17.5 A1.5,1.5 0 0 0 16,14.5 V17.5 A1.5,1.5 0 0 0 17.5,19 H19 A2,2 0 0 0 21,17 V14 A1,1 0 0 0 20,13 Z";
        public const string CheckList = "M4,7 L6.2,9.2 L10,5.2 M13,7.5 H20 M4,13 L6.2,15.2 L10,11.2 M13,13.5 H20 M4,19 H20";
        public const string Check = "M5,12.5 L9.8,17.2 L19,7.5";
        public const string CloseX = "M6.5,6.5 L17.5,17.5 M17.5,6.5 L6.5,17.5";
        public const string Plus = "M12,5 V19 M5,12 H19";
        public const string Tools = "M4,4 H10 V10 H4 Z M14,4 H20 V10 H14 Z M4,14 H10 V20 H4 Z M14,14 H20 V20 H14 Z";
        public const string Folder = "M3,6.5 C3,5.4 3.9,4.5 5,4.5 H9.5 L11.5,6.8 H19 C20.1,6.8 21,7.7 21,8.8 V17.5 C21,18.6 20.1,19.5 19,19.5 H5 C3.9,19.5 3,18.6 3,17.5 Z";
        public const string ClipboardIcon = "M9,3.5 H15 V6 H9 Z M6.5,5 H5 C4.2,5 3.5,5.7 3.5,6.5 V19.5 C3.5,20.3 4.2,21 5,21 H19 C19.8,21 20.5,20.3 20.5,19.5 V6.5 C20.5,5.7 19.8,5 19,5 H17.5";
        public const string Rocket = "M4.5,16.5 C3,17.8 3,20.5 3,20.5 C3,20.5 5.7,20.5 7,19 C7.7,18.3 7.7,17.2 7,16.5 C6.3,15.8 5.2,15.8 4.5,16.5 Z M12,15 L9,12 C10.4,8.6 13.7,5.2 20,4 C18.8,10.3 15.4,13.6 12,15 Z";
        public const string Copy = "M8,8 H19 V19 H8 Z M5,16 H4 V4 H16 V5";
        public const string Edit = "M4,20 H8 L18.5,9.5 L14.5,5.5 L4,16 Z";
        public const string External = "M14,4 H20 V10 M10,14 L20,4 M18,13 V19 H5 V6 H11";
        public const string Bell = "M18,8 A6,6 0 0 0 6,8 C6,15 3,17 3,17 H21 C21,17 18,15 18,8 Z M10.3,20 A2,2 0 0 0 13.7,20";
        public const string Download = "M12,4 V15 M7,11 L12,16 L17,11 M4,19 H20";
        public const string KeyCap = "M4,5 H20 V19 H4 Z M8,14 L12,9 L16,14 H8 Z";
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

        public void ApplyTheme()
        {
            Background = Theme.Obsidian;
            BorderBrush = Box.IsFocused ? Theme.BorderStrong : Theme.BorderHairline;
            Placeholder.Foreground = Theme.TextMuted;
            Box.Foreground = Theme.TextPrimary;
            Box.CaretBrush = Theme.TextPrimary;
        }
    }

    public class NotchButton : Border
    {
        public event Action Clicked;
        private Brush _normalBg;
        private Brush _hoverBg;
        private Brush _normalBorder;
        private bool _isEnabled = true;

        public NotchButton(UIElement content, double width, double height, double radius, Brush normalBg, Brush hoverBg, Brush borderBrush)
        {
            _normalBg = normalBg;
            _hoverBg = hoverBg;
            _normalBorder = borderBrush ?? Brushes.Transparent;
            if (width > 0) Width = width;
            if (height > 0) Height = height;
            CornerRadius = new CornerRadius(radius);
            Background = normalBg;
            BorderBrush = _normalBorder;
            BorderThickness = new Thickness(borderBrush != null ? 1 : 0);
            Cursor = Cursors.Hand;
            SnapsToDevicePixels = true;
            Focusable = true;
            FocusVisualStyle = null;

            if (content != null)
            {
                content.IsHitTestVisible = false;
                Child = content;
            }

            GotKeyboardFocus += delegate {
                if (!_isEnabled) return;
                BorderBrush = Theme.AccentBrush;
                BorderThickness = new Thickness(1.6);
            };
            LostKeyboardFocus += delegate {
                BorderBrush = _normalBorder;
                BorderThickness = new Thickness(_normalBorder != Brushes.Transparent ? 1 : 0);
            };
            KeyDown += delegate(object s, KeyEventArgs e) {
                if (!_isEnabled) return;
                if (e.Key == Key.Enter || e.Key == Key.Space)
                {
                    e.Handled = true;
                    if (Clicked != null) Clicked();
                }
            };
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
            _normalBorder = borderBrush ?? Brushes.Transparent;
            Background = IsMouseOver && _isEnabled ? hoverBg : normalBg;
            if (IsKeyboardFocused)
            {
                BorderBrush = Theme.AccentBrush;
                BorderThickness = new Thickness(1.6);
            }
            else if (borderBrush != null)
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
        private double _value = 0;
        private double _peak = 0;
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
            _thumb.Stroke = Theme.Freeze(Color.FromArgb(120, 0, 0, 0));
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

        public void ApplyTheme(Brush fillBrush)
        {
            _track.Background = Theme.TrackBg;
            _peakBar.Background = Theme.PeakFill;
            _fillBar.Background = fillBrush;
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
                    bw.Write((short)1);
                    bw.Write((short)1);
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
            catch (Exception ex)
            {
                AppLogger.Error("SoundChime", ex, 60);
                try { SystemSounds.Asterisk.Play(); } catch { }
            }
        }
    }
}
