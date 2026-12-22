using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace NativeNotch.Services
{
    public static class AppLogger
    {
        private static readonly object LockObj = new object();
        private static readonly Dictionary<string, DateTime> LastByKey = new Dictionary<string, DateTime>();
        private const long MaxBytes = 512 * 1024;

        private static string GetLogPath()
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "NotchWindows"
            );
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "notch.log");
        }

        public static void Info(string area, string message)
        {
            Write("INFO", area, message, null, 0);
        }

        public static void Warn(string area, string message, int throttleSeconds)
        {
            Write("WARN", area, message, null, throttleSeconds);
        }

        public static void Error(string area, Exception ex, int throttleSeconds)
        {
            string msg = ex != null ? ex.GetType().Name + ": " + ex.Message : "Unknown error";
            Write("ERROR", area, msg, ex, throttleSeconds);
        }

        public static void Error(string area, string message, Exception ex)
        {
            Write("ERROR", area, message, ex, 0);
        }

        private static void Write(string level, string area, string message, Exception ex, int throttleSeconds)
        {
            try
            {
                lock (LockObj)
                {
                    if (throttleSeconds > 0)
                    {
                        string key = level + "|" + area + "|" + message;
                        DateTime now = DateTime.UtcNow;
                        if (LastByKey.ContainsKey(key) && (now - LastByKey[key]).TotalSeconds < throttleSeconds)
                        {
                            return;
                        }
                        if (LastByKey.Count > 128) LastByKey.Clear();
                        LastByKey[key] = now;
                    }

                    string path = GetLogPath();
                    if (File.Exists(path))
                    {
                        FileInfo fi = new FileInfo(path);
                        if (fi.Length > MaxBytes)
                        {
                            string oldPath = path + ".old";
                            if (File.Exists(oldPath)) File.Delete(oldPath);
                            File.Move(path, oldPath);
                        }
                    }

                    StringBuilder sb = new StringBuilder();
                    sb.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"));
                    sb.Append(" [").Append(level).Append("] [").Append(area).Append("] ");
                    sb.AppendLine(message);
                    if (ex != null && throttleSeconds == 0)
                    {
                        sb.AppendLine(ex.ToString());
                    }

                    File.AppendAllText(path, sb.ToString(), Encoding.UTF8);
                }
            }
            catch
            {
                // Logger itself must never crash the app
            }
        }
    }
}
