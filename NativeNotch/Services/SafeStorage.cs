using System;
using System.IO;
using System.Text;

namespace NativeNotch.Services
{
    public static class SafeStorage
    {
        private static readonly object IoLock = new object();

        public static bool WriteAllTextAtomic(string filePath, string content)
        {
            lock (IoLock)
            {
                string tmpPath = filePath + ".tmp";
                string bakPath = filePath + ".bak";
                try
                {
                    string dir = Path.GetDirectoryName(filePath);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

                    File.WriteAllText(tmpPath, content, Encoding.UTF8);

                    if (File.Exists(filePath))
                    {
                        try
                        {
                            File.Replace(tmpPath, filePath, bakPath, true);
                        }
                        catch
                        {
                            try { File.Copy(filePath, bakPath, true); } catch { }
                            File.Copy(tmpPath, filePath, true);
                            try { File.Delete(tmpPath); } catch { }
                        }
                    }
                    else
                    {
                        File.Move(tmpPath, filePath);
                    }
                    return true;
                }
                catch (Exception ex)
                {
                    AppLogger.Error("SafeStorage.Write", "Failed saving " + filePath, ex);
                    try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { }
                    return false;
                }
            }
        }

        public static T ReadWithRecovery<T>(string filePath, Func<string, T> parser, Func<T> fallbackFactory)
        {
            lock (IoLock)
            {
                string bakPath = filePath + ".bak";

                if (File.Exists(filePath))
                {
                    try
                    {
                        string raw = File.ReadAllText(filePath, Encoding.UTF8);
                        if (!string.IsNullOrWhiteSpace(raw))
                        {
                            T parsed = parser(raw);
                            if (parsed != null) return parsed;
                        }
                    }
                    catch (Exception ex)
                    {
                        AppLogger.Error("SafeStorage.Read", "Primary file corrupted: " + filePath, ex);
                    }
                }

                // Attempt automatic recovery from .bak
                if (File.Exists(bakPath))
                {
                    try
                    {
                        string bakRaw = File.ReadAllText(bakPath, Encoding.UTF8);
                        if (!string.IsNullOrWhiteSpace(bakRaw))
                        {
                            T recovered = parser(bakRaw);
                            if (recovered != null)
                            {
                                AppLogger.Info("SafeStorage.Recover", "Recovered from backup: " + bakPath);
                                try { File.Copy(bakPath, filePath, true); } catch { }
                                return recovered;
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        AppLogger.Error("SafeStorage.Recover", "Backup recovery failed: " + bakPath, ex);
                    }
                }

                return fallbackFactory();
            }
        }
    }
}
