using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace NativeNotch.Services
{
    public class FullscreenService
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        private const int GWL_STYLE = -16;
        private const int WS_CAPTION = 0x00C00000;
        private const int WS_THICKFRAME = 0x00040000;
        private const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;

        private const int QUNS_BUSY = 2;
        private const int QUNS_RUNNING_D3D_FULL_SCREEN = 3;
        private const int QUNS_PRESENTATION_MODE = 4;

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out RECT pvAttribute, int cbAttribute);

        [DllImport("shell32.dll")]
        private static extern int SHQueryUserNotificationState(out int pquns);

        private readonly int _selfPid = Process.GetCurrentProcess().Id;

        public bool IsFullscreenActiveOnScreen(Screen targetScreen)
        {
            try
            {
                if (targetScreen == null) targetScreen = Screen.PrimaryScreen;

                // 1. Check Windows Shell notification state (catches exclusive Direct3D games reliably)
                int quns;
                if (SHQueryUserNotificationState(out quns) == 0)
                {
                    if (quns == QUNS_RUNNING_D3D_FULL_SCREEN || quns == QUNS_PRESENTATION_MODE)
                    {
                        IntPtr fgCheck = GetForegroundWindow();
                        if (fgCheck != IntPtr.Zero)
                        {
                            Screen fgScr = Screen.FromHandle(fgCheck);
                            if (fgScr != null && fgScr.DeviceName == targetScreen.DeviceName)
                                return true;
                        }
                    }
                }

                // 2. Inspect foreground window geometry on target screen
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero) return false;

                uint pid;
                GetWindowThreadProcessId(fg, out pid);
                if (pid == 0 || (int)pid == _selfPid) return false;

                StringBuilder cls = new StringBuilder(64);
                GetClassName(fg, cls, cls.Capacity);
                string className = cls.ToString();
                if (className == "Progman" || className == "WorkerW" || className == "Shell_TrayWnd" ||
                    className == "Shell_SecondaryTrayWnd" || className == "Windows.UI.Core.CoreWindow")
                {
                    return false;
                }

                Screen fgScreen = Screen.FromHandle(fg);
                if (fgScreen == null || fgScreen.DeviceName != targetScreen.DeviceName)
                    return false;

                RECT r;
                int hr = DwmGetWindowAttribute(fg, DWMWA_EXTENDED_FRAME_BOUNDS, out r, Marshal.SizeOf(typeof(RECT)));
                if (hr != 0)
                {
                    if (!GetWindowRect(fg, out r)) return false;
                }

                Rectangle scr = targetScreen.Bounds;
                bool coversEntireMonitor =
                    r.Left <= scr.Left + 2 &&
                    r.Top <= scr.Top + 2 &&
                    r.Right >= scr.Right - 2 &&
                    r.Bottom >= scr.Bottom - 2;

                if (!coversEntireMonitor) return false;

                // Make sure it's genuine fullscreen (covers taskbar too), not merely a maximized window
                Rectangle work = targetScreen.WorkingArea;
                bool hasTaskbarSpace = (scr.Height - work.Height) > 8 || (scr.Width - work.Width) > 8;
                if (hasTaskbarSpace)
                {
                    // Covers full monitor including taskbar area -> true fullscreen (e.g. YouTube/PotPlayer/Game)
                    return true;
                }

                // If taskbar is auto-hidden, verify window lacks standard caption/frame
                int style = GetWindowLong(fg, GWL_STYLE);
                bool hasCaption = (style & WS_CAPTION) == WS_CAPTION && (style & WS_THICKFRAME) == WS_THICKFRAME;
                return !hasCaption;
            }
            catch (Exception ex)
            {
                AppLogger.Error("FullscreenService", ex, 60);
                return false;
            }
        }
    }
}
