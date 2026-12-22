using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Media.Imaging;

namespace NativeNotch.Services
{
    public struct JalaliCell
    {
        public int Day; // 0 = empty
        public bool IsToday;
        public bool IsFriday;
    }

    public static class JalaliHelper
    {
        private static readonly PersianCalendar Pc = new PersianCalendar();

        public static readonly string[] PersianMonths = new string[] {
            "فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور",
            "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند"
        };

        public static readonly string[] PersianWeekdaysFull = new string[] {
            "شنبه", "یکشنبه", "دوشنبه", "سه‌شنبه", "چهارشنبه", "پنجشنبه", "جمعه"
        };

        public static readonly string[] PersianWeekdaysShort = new string[] {
            "ش", "ی", "د", "س", "چ", "پ", "ج"
        };

        private static readonly char[] FaDigits = new char[] {
            '۰', '۱', '۲', '۳', '۴', '۵', '۶', '۷', '۸', '۹'
        };

        public static string ToFaDigits(string input)
        {
            if (string.IsNullOrEmpty(input)) return "";
            StringBuilder sb = new StringBuilder(input.Length);
            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                if (c >= '0' && c <= '9') sb.Append(FaDigits[c - '0']);
                else sb.Append(c);
            }
            return sb.ToString();
        }

        public static string FmtNum(int value, bool isFa)
        {
            string s = value.ToString(CultureInfo.InvariantCulture);
            return isFa ? ToFaDigits(s) : s;
        }

        public static void GetJalali(DateTime dt, out int jy, out int jm, out int jd)
        {
            jy = Pc.GetYear(dt);
            jm = Pc.GetMonth(dt);
            jd = Pc.GetDayOfMonth(dt);
        }

        public static string FormatJalaliFull(DateTime dt)
        {
            int jy, jm, jd;
            GetJalali(dt, out jy, out jm, out jd);
            int wd = ((int)dt.DayOfWeek + 1) % 7; // Sat = 0 .. Fri = 6
            return PersianWeekdaysFull[wd] + "، " + ToFaDigits(jd.ToString()) + " " + PersianMonths[jm - 1] + " " + ToFaDigits(jy.ToString());
        }

        public static string FormatGregorianCompact(DateTime dt)
        {
            return dt.ToString("ddd, MMM d, yyyy", CultureInfo.InvariantCulture);
        }

        public static List<JalaliCell> BuildMonthGrid(int jy, int jm, DateTime today)
        {
            int ty, tm, td;
            GetJalali(today, out ty, out tm, out td);

            DateTime firstDay = Pc.ToDateTime(jy, jm, 1, 0, 0, 0, 0);
            int firstWd = ((int)firstDay.DayOfWeek + 1) % 7;
            int daysInMonth = Pc.GetDaysInMonth(jy, jm);

            List<JalaliCell> list = new List<JalaliCell>();
            for (int i = 0; i < firstWd; i++)
            {
                list.Add(new JalaliCell { Day = 0, IsToday = false, IsFriday = false });
            }
            for (int d = 1; d <= daysInMonth; d++)
            {
                int col = (firstWd + d - 1) % 7;
                list.Add(new JalaliCell {
                    Day = d,
                    IsToday = (jy == ty && jm == tm && d == td),
                    IsFriday = (col == 6)
                });
            }
            return list;
        }

        public static string FormatMs(long ms, bool isFa)
        {
            if (ms < 0) ms = 0;
            long totalSec = ms / 1000;
            long hrs = totalSec / 3600;
            long mins = (totalSec % 3600) / 60;
            long secs = totalSec % 60;
            string s = hrs > 0
                ? string.Format(CultureInfo.InvariantCulture, "{0}:{1:D2}:{2:D2}", hrs, mins, secs)
                : string.Format(CultureInfo.InvariantCulture, "{0}:{1:D2}", mins, secs);
            return isFa ? ToFaDigits(s) : s;
        }

        public static string FormatCountdown(int totalSec, bool isFa)
        {
            if (totalSec < 0) totalSec = 0;
            int mins = totalSec / 60;
            int secs = totalSec % 60;
            string s = string.Format(CultureInfo.InvariantCulture, "{0:D2}:{1:D2}", mins, secs);
            return isFa ? ToFaDigits(s) : s;
        }

        public static string FormatSpeed(double bps, bool isFa)
        {
            if (bps <= 0) return isFa ? "۰ KB/s" : "0 KB/s";
            double kb = bps / 1024.0;
            string s;
            if (kb < 1024.0)
            {
                s = kb >= 100.0
                    ? Math.Round(kb).ToString(CultureInfo.InvariantCulture) + " KB/s"
                    : kb.ToString("0.0", CultureInfo.InvariantCulture) + " KB/s";
            }
            else
            {
                double mb = kb / 1024.0;
                s = mb >= 10.0
                    ? mb.ToString("0.0", CultureInfo.InvariantCulture) + " MB/s"
                    : mb.ToString("0.00", CultureInfo.InvariantCulture) + " MB/s";
            }
            return isFa ? ToFaDigits(s) : s;
        }

        public static BitmapImage BytesToBitmapImage(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return null;
            try
            {
                BitmapImage img = new BitmapImage();
                using (MemoryStream ms = new MemoryStream(bytes))
                {
                    img.BeginInit();
                    img.CacheOption = BitmapCacheOption.OnLoad;
                    img.DecodePixelWidth = 160;
                    img.StreamSource = ms;
                    img.EndInit();
                }
                img.Freeze();
                return img;
            }
            catch
            {
                return null;
            }
        }

        public static System.Windows.Media.Color ExtractAccentColor(byte[] imageBytes, System.Windows.Media.Color fallback)
        {
            if (imageBytes == null || imageBytes.Length == 0) return fallback;
            try
            {
                using (MemoryStream ms = new MemoryStream(imageBytes))
                using (Bitmap raw = new Bitmap(ms))
                using (Bitmap small = new Bitmap(raw, new Size(16, 16)))
                {
                    double rSum = 0, gSum = 0, bSum = 0, wSum = 0;
                    for (int y = 0; y < 16; y++)
                    {
                        for (int x = 0; x < 16; x++)
                        {
                            Color c = small.GetPixel(x, y);
                            int max = Math.Max(c.R, Math.Max(c.G, c.B));
                            int min = Math.Min(c.R, Math.Min(c.G, c.B));
                            double sat = max == 0 ? 0.0 : (double)(max - min) / max;
                            double lum = (c.R + c.G + c.B) / 3.0;
                            if (lum < 28 || lum > 238) continue;
                            double w = 0.25 + sat * 2.6;
                            rSum += c.R * w;
                            gSum += c.G * w;
                            bSum += c.B * w;
                            wSum += w;
                        }
                    }
                    if (wSum < 0.01) return fallback;
                    int r = (int)Math.Round(rSum / wSum);
                    int g = (int)Math.Round(gSum / wSum);
                    int b = (int)Math.Round(bSum / wSum);

                    double perceived = 0.2126 * r + 0.7152 * g + 0.0722 * b;
                    if (perceived < 118)
                    {
                        double boost = 122.0 / Math.Max(perceived, 22.0);
                        r = Math.Min(255, (int)Math.Round(r * boost));
                        g = Math.Min(255, (int)Math.Round(g * boost));
                        b = Math.Min(255, (int)Math.Round(b * boost));
                    }
                    return System.Windows.Media.Color.FromRgb((byte)r, (byte)g, (byte)b);
                }
            }
            catch
            {
                return fallback;
            }
        }
    }
}
