using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using Microsoft.Win32;
using NativeNotch.Services;
using NativeNotch.UI;

[assembly: AssemblyTitle("Notch")]
[assembly: AssemblyProduct("Notch Windows Dynamic Island")]
[assembly: AssemblyVersion("1.3.0.0")]
[assembly: AssemblyFileVersion("1.3.0.0")]

namespace NativeNotch
{
    public class AppSettings
    {
        public string Style = "edge";         // "edge" | "peek" | "pill"
        public string ThemeName = "teal";     // "teal" | "black" | "glass" | "light"
        public string AccentHex = "#1FB5CA";
        public string SizePreset = "medium";  // "small" | "medium" | "large"
        public string MonitorMode = "primary";// "primary" | "active" | "0" | "1" ...
        public bool HoverExpand = true;
        public bool Pinned = false;
        public bool HideInFullscreen = true;
        public bool SmartNotifications = true;
        public bool DoNotDisturb = false;
        public int NotificationDurationMs = 2200;
        public bool NotifVolume = true;
        public bool NotifAudioDevice = true;
        public bool NotifPower = true;
        public bool NotifFileDrop = true;
        public bool NotifClipboard = true;
        public bool NotifTimer = true;
        public bool NotifLockKeys = false;

        // v1.3 Tools & Privacy
        public bool PersistFileDrop = false;
        public bool ClipboardEnabled = false; // Opt-in by user for privacy
        public bool ClipboardPaused = false;
        public int ClipboardCapacity = 50;    // 20 | 50 | 100
        public bool ClipboardPersistEncrypted = false; // In-memory by default; opt-in DPAPI
        public string HotkeyClipboard = "Ctrl+Shift+V";
        public string HotkeyLauncher = "Alt+Q";
        public bool AutoCheckUpdates = false;

        public string Lang = "fa";            // "fa" | "en"
        public bool AutoLaunch = false;
        public bool VisualizerPaused = false;

        public List<string> TabOrder = new List<string> { "media", "audio", "time", "tasks", "tools", "system" };
        public List<string> HiddenTabs = new List<string>();

        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
        public static readonly string[] AllTabIds = new string[] { "media", "audio", "time", "tasks", "tools", "system" };

        public static string GetAppDataDir()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NotchWindows");
            Directory.CreateDirectory(dir);
            return dir;
        }

        private static string GetPath()
        {
            return Path.Combine(GetAppDataDir(), "native-settings.json");
        }

        public void NormalizeTabs()
        {
            if (TabOrder == null) TabOrder = new List<string>();
            if (HiddenTabs == null) HiddenTabs = new List<string>();

            List<string> cleaned = new List<string>();
            for (int i = 0; i < TabOrder.Count; i++)
            {
                string id = TabOrder[i];
                if (Array.IndexOf(AllTabIds, id) >= 0 && !cleaned.Contains(id))
                    cleaned.Add(id);
            }
            for (int i = 0; i < AllTabIds.Length; i++)
            {
                if (!cleaned.Contains(AllTabIds[i]))
                {
                    // Place newly introduced "tools" cleanly right before "system"
                    if (AllTabIds[i] == "tools" && cleaned.Contains("system"))
                        cleaned.Insert(cleaned.IndexOf("system"), "tools");
                    else
                        cleaned.Add(AllTabIds[i]);
                }
            }
            TabOrder = cleaned;
            HiddenTabs.Remove("system");
        }

        public static AppSettings Load()
        {
            AppSettings loaded = SafeStorage.ReadWithRecovery<AppSettings>(
                GetPath(),
                ParseSettings,
                delegate { return new AppSettings(); }
            );
            loaded.NormalizeTabs();
            return loaded;
        }

        private static bool GetBool(Dictionary<string, object> d, string k, bool def)
        {
            return d.ContainsKey(k) ? Convert.ToBoolean(d[k]) : def;
        }

        private static int GetInt(Dictionary<string, object> d, string k, int def)
        {
            return d.ContainsKey(k) ? Convert.ToInt32(d[k]) : def;
        }

        private static string GetStr(Dictionary<string, object> d, string k, string def)
        {
            return d.ContainsKey(k) ? (Convert.ToString(d[k]) ?? def) : def;
        }

        private static AppSettings ParseSettings(string raw)
        {
            Dictionary<string, object> d = Json.Deserialize<Dictionary<string, object>>(raw);
            if (d == null) throw new InvalidDataException("Empty settings JSON");
            AppSettings s = new AppSettings();
            s.Style = GetStr(d, "Style", s.Style);
            s.ThemeName = GetStr(d, "ThemeName", s.ThemeName);
            s.AccentHex = GetStr(d, "AccentHex", s.AccentHex);
            s.SizePreset = GetStr(d, "SizePreset", s.SizePreset);
            s.MonitorMode = GetStr(d, "MonitorMode", s.MonitorMode);
            s.HoverExpand = GetBool(d, "HoverExpand", s.HoverExpand);
            s.Pinned = GetBool(d, "Pinned", s.Pinned);
            s.HideInFullscreen = GetBool(d, "HideInFullscreen", s.HideInFullscreen);
            s.SmartNotifications = GetBool(d, "SmartNotifications", s.SmartNotifications);
            s.DoNotDisturb = GetBool(d, "DoNotDisturb", s.DoNotDisturb);
            s.NotificationDurationMs = GetInt(d, "NotificationDurationMs", s.NotificationDurationMs);
            s.NotifVolume = GetBool(d, "NotifVolume", s.NotifVolume);
            s.NotifAudioDevice = GetBool(d, "NotifAudioDevice", s.NotifAudioDevice);
            s.NotifPower = GetBool(d, "NotifPower", s.NotifPower);
            s.NotifFileDrop = GetBool(d, "NotifFileDrop", s.NotifFileDrop);
            s.NotifClipboard = GetBool(d, "NotifClipboard", s.NotifClipboard);
            s.NotifTimer = GetBool(d, "NotifTimer", s.NotifTimer);
            s.NotifLockKeys = GetBool(d, "NotifLockKeys", s.NotifLockKeys);
            s.PersistFileDrop = GetBool(d, "PersistFileDrop", s.PersistFileDrop);
            s.ClipboardEnabled = GetBool(d, "ClipboardEnabled", s.ClipboardEnabled);
            s.ClipboardPaused = GetBool(d, "ClipboardPaused", s.ClipboardPaused);
            s.ClipboardCapacity = GetInt(d, "ClipboardCapacity", s.ClipboardCapacity);
            s.ClipboardPersistEncrypted = GetBool(d, "ClipboardPersistEncrypted", s.ClipboardPersistEncrypted);
            s.HotkeyClipboard = GetStr(d, "HotkeyClipboard", s.HotkeyClipboard);
            s.HotkeyLauncher = GetStr(d, "HotkeyLauncher", s.HotkeyLauncher);
            s.AutoCheckUpdates = GetBool(d, "AutoCheckUpdates", s.AutoCheckUpdates);
            s.Lang = GetStr(d, "Lang", s.Lang);
            s.AutoLaunch = GetBool(d, "AutoLaunch", s.AutoLaunch);
            s.VisualizerPaused = GetBool(d, "VisualizerPaused", s.VisualizerPaused);

            if (d.ContainsKey("TabOrder"))
            {
                IEnumerable seq = d["TabOrder"] as IEnumerable;
                if (seq != null)
                {
                    List<string> list = new List<string>();
                    foreach (object o in seq) list.Add(Convert.ToString(o));
                    s.TabOrder = list;
                }
            }
            if (d.ContainsKey("HiddenTabs"))
            {
                IEnumerable seq = d["HiddenTabs"] as IEnumerable;
                if (seq != null)
                {
                    List<string> list = new List<string>();
                    foreach (object o in seq) list.Add(Convert.ToString(o));
                    s.HiddenTabs = list;
                }
            }
            s.NormalizeTabs();
            return s;
        }

        public void Save()
        {
            NormalizeTabs();
            try
            {
                Dictionary<string, object> d = new Dictionary<string, object> {
                    { "Style", Style },
                    { "ThemeName", ThemeName },
                    { "AccentHex", AccentHex },
                    { "SizePreset", SizePreset },
                    { "MonitorMode", MonitorMode },
                    { "HoverExpand", HoverExpand },
                    { "Pinned", Pinned },
                    { "HideInFullscreen", HideInFullscreen },
                    { "SmartNotifications", SmartNotifications },
                    { "DoNotDisturb", DoNotDisturb },
                    { "NotificationDurationMs", NotificationDurationMs },
                    { "NotifVolume", NotifVolume },
                    { "NotifAudioDevice", NotifAudioDevice },
                    { "NotifPower", NotifPower },
                    { "NotifFileDrop", NotifFileDrop },
                    { "NotifClipboard", NotifClipboard },
                    { "NotifTimer", NotifTimer },
                    { "NotifLockKeys", NotifLockKeys },
                    { "PersistFileDrop", PersistFileDrop },
                    { "ClipboardEnabled", ClipboardEnabled },
                    { "ClipboardPaused", ClipboardPaused },
                    { "ClipboardCapacity", ClipboardCapacity },
                    { "ClipboardPersistEncrypted", ClipboardPersistEncrypted },
                    { "HotkeyClipboard", HotkeyClipboard },
                    { "HotkeyLauncher", HotkeyLauncher },
                    { "AutoCheckUpdates", AutoCheckUpdates },
                    { "Lang", Lang },
                    { "AutoLaunch", AutoLaunch },
                    { "VisualizerPaused", VisualizerPaused },
                    { "TabOrder", TabOrder },
                    { "HiddenTabs", HiddenTabs }
                };
                SafeStorage.WriteAllTextAtomic(GetPath(), Json.Serialize(d));
            }
            catch (Exception ex)
            {
                AppLogger.Error("AppSettings.Save", ex, 10);
            }

            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (key != null)
                    {
                        if (AutoLaunch)
                            key.SetValue("NotchWindows", "\"" + Assembly.GetExecutingAssembly().Location + "\"");
                        else
                            key.DeleteValue("NotchWindows", false);
                    }
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("AppSettings.AutoLaunch", ex, 60);
            }
        }
    }

    static class Program
    {
        public static uint WM_NOTCH_ACTIVATE;

        [DllImport("shcore.dll")]
        private static extern int SetProcessDpiAwareness(int awareness);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint RegisterWindowMessage(string lpString);

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        private static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);

        [STAThread]
        static void Main(string[] args)
        {
            WM_NOTCH_ACTIVATE = RegisterWindowMessage("NotchNativeWPF_Activate_v2");

            bool createdNew;
            using (Mutex mutex = new Mutex(true, "NotchNativeWPF_SingleInstance_v2", out createdNew))
            {
                if (!createdNew)
                {
                    PostMessage(HWND_BROADCAST, WM_NOTCH_ACTIVATE, IntPtr.Zero, IntPtr.Zero);
                    return;
                }

                try { SetProcessDpiAwareness(2); }
                catch { try { SetProcessDPIAware(); } catch { } }

                AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs ev) {
                    Exception ex = ev.ExceptionObject as Exception;
                    if (ex != null) AppLogger.Error("UnhandledException", "Fatal domain exception", ex);
                };

                try
                {
                    AppLogger.Info("Startup", "Notch v" + AppVersion.Current + " starting...");
                    Application app = new Application();
                    app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                    app.DispatcherUnhandledException += delegate(object s, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs ev) {
                        AppLogger.Error("DispatcherUnhandledException", "UI exception", ev.Exception);
                        ev.Handled = true;
                    };

                    AppSettings settings = AppSettings.Load();
                    Theme.ApplyTheme(settings.ThemeName, settings.AccentHex);
                    NotchWindow win = new NotchWindow(settings);
                    win.Show();
                    app.Run();
                }
                catch (Exception ex)
                {
                    AppLogger.Error("Main", "Startup failed", ex);
                    MessageBox.Show("Notch startup error:\n" + ex.Message, "Notch", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
    }
}
