using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using Microsoft.Win32;
using NativeNotch.UI;

namespace NativeNotch
{
    public class AppSettings
    {
        public string Style = "edge"; // "edge" | "peek" | "pill"
        public bool HoverExpand = true;
        public bool Pinned = false;
        public string Lang = "fa";    // "fa" | "en"
        public bool AutoLaunch = false;
        public bool VisualizerPaused = false;

        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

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

        public static AppSettings Load()
        {
            AppSettings s = new AppSettings();
            try
            {
                string p = GetPath();
                if (File.Exists(p))
                {
                    Dictionary<string, object> d = Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(p, Encoding.UTF8));
                    if (d != null)
                    {
                        if (d.ContainsKey("Style")) s.Style = Convert.ToString(d["Style"]);
                        if (d.ContainsKey("HoverExpand")) s.HoverExpand = Convert.ToBoolean(d["HoverExpand"]);
                        if (d.ContainsKey("Pinned")) s.Pinned = Convert.ToBoolean(d["Pinned"]);
                        if (d.ContainsKey("Lang")) s.Lang = Convert.ToString(d["Lang"]);
                        if (d.ContainsKey("AutoLaunch")) s.AutoLaunch = Convert.ToBoolean(d["AutoLaunch"]);
                        if (d.ContainsKey("VisualizerPaused")) s.VisualizerPaused = Convert.ToBoolean(d["VisualizerPaused"]);
                    }
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                Dictionary<string, object> d = new Dictionary<string, object> {
                    { "Style", Style },
                    { "HoverExpand", HoverExpand },
                    { "Pinned", Pinned },
                    { "Lang", Lang },
                    { "AutoLaunch", AutoLaunch },
                    { "VisualizerPaused", VisualizerPaused }
                };
                File.WriteAllText(GetPath(), Json.Serialize(d), Encoding.UTF8);
            }
            catch { }

            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (key != null)
                    {
                        if (AutoLaunch)
                            key.SetValue("NotchWindows", "\"" + System.Reflection.Assembly.GetExecutingAssembly().Location + "\"");
                        else
                            key.DeleteValue("NotchWindows", false);
                    }
                }
            }
            catch { }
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

        private static void LogError(string context, Exception ex)
        {
            try
            {
                string logFile = Path.Combine(AppSettings.GetAppDataDir(), "error.log");
                File.AppendAllText(logFile, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " [" + context + "] " + ex.ToString() + Environment.NewLine, Encoding.UTF8);
            }
            catch { }
        }

        [STAThread]
        static void Main(string[] args)
        {
            WM_NOTCH_ACTIVATE = RegisterWindowMessage("NotchNativeWPF_Activate_v2");

            bool createdNew;
            using (Mutex mutex = new Mutex(true, "NotchNativeWPF_SingleInstance_v2", out createdNew))
            {
                if (!createdNew)
                {
                    // Signal existing instance to show & expand immediately
                    PostMessage(HWND_BROADCAST, WM_NOTCH_ACTIVATE, IntPtr.Zero, IntPtr.Zero);
                    return;
                }

                try { SetProcessDpiAwareness(2); }
                catch { try { SetProcessDPIAware(); } catch { } }

                AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs ev) {
                    Exception ex = ev.ExceptionObject as Exception;
                    if (ex != null) LogError("UnhandledException", ex);
                };

                try
                {
                    Application app = new Application();
                    app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                    app.DispatcherUnhandledException += delegate(object s, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs ev) {
                        LogError("DispatcherUnhandledException", ev.Exception);
                        ev.Handled = true;
                    };

                    NotchWindow win = new NotchWindow(AppSettings.Load());
                    win.Show();
                    app.Run();
                }
                catch (Exception ex)
                {
                    LogError("Main", ex);
                    MessageBox.Show("Notch startup error:\n" + ex.Message, "Notch", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
    }
}
