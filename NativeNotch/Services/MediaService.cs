using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Windows.Foundation;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace NativeNotch.Services
{
    public class MediaSessionInfo
    {
        public string Id;
        public string AppName;
        public string Title;
        public string Artist;
        public string Album;
        public string Status;
        public long PositionMs;
        public long StartMs;
        public long DurationMs;
        public long LastUpdatedMs;
        public bool CanPlay;
        public bool CanPause;
        public bool CanNext;
        public bool CanPrev;
        public bool CanSeek;
        public string TrackKey;
        public byte[] ThumbnailBytes;
        public bool IsNativeWin32;
        public IntPtr NativeHwnd;
    }

    public class MediaSnapshot
    {
        public MediaSessionInfo Active;
        public bool IsManualSelection;
        public List<MediaSessionInfo> Sessions = new List<MediaSessionInfo>();
        public long TimestampMs;
    }

    public class MediaService
    {
        public event Action MediaChanged;

        private const string POTPLAYER_ID = "native::potplayer";

        private const uint WM_COMMAND = 0x0111;
        private const uint WM_USER = 0x0400;
        private const int POT_GET_TOTAL_TIME = 0x5002;
        private const int POT_GET_CURRENT_TIME = 0x5004;
        private const int POT_SET_CURRENT_TIME = 0x5005;
        private const int POT_GET_PLAY_STATUS = 0x5006;
        private const int POT_CMD_PAUSE = 20000;
        private const int POT_CMD_PLAY = 20001;
        private const int POT_CMD_TOGGLE = 10014;
        private const int POT_CMD_PREV = 10123;
        private const int POT_CMD_NEXT = 10124;

        private const byte VK_MEDIA_NEXT_TRACK = 0xB0;
        private const byte VK_MEDIA_PREV_TRACK = 0xB1;
        private const byte VK_MEDIA_PLAY_PAUSE = 0xB3;
        private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
        private const uint KEYEVENTF_KEYUP = 0x0002;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        private GlobalSystemMediaTransportControlsSessionManager _manager;
        private bool _eventsHooked = false;
        private readonly object _lock = new object();
        private readonly int _selfPid = Process.GetCurrentProcess().Id;

        private string _manualSelectedId = null;
        private string _lastActiveResolvedId = null;
        private string _lastPlayingId = null;
        private readonly Dictionary<string, long> _lastPlayingTicks = new Dictionary<string, long>();
        private string _lastForegroundProcName = "";
        private readonly Dictionary<string, byte[]> _thumbCache = new Dictionary<string, byte[]>();
        private DateTime _lastInitAttempt = DateTime.MinValue;

        private static void SendMediaKey(byte vk)
        {
            keybd_event(vk, 0, KEYEVENTF_EXTENDEDKEY, UIntPtr.Zero);
            keybd_event(vk, 0, KEYEVENTF_EXTENDEDKEY | KEYEVENTF_KEYUP, UIntPtr.Zero);
        }

        private static long SafeSendPotQuery(IntPtr hwnd, int potCmd)
        {
            IntPtr result;
            IntPtr ok = SendMessageTimeout(hwnd, WM_USER, (IntPtr)potCmd, IntPtr.Zero, 0x0002, 220, out result);
            if (ok == IntPtr.Zero) return -1;
            return result.ToInt64();
        }

        private static T AwaitOp<T>(IAsyncOperation<T> op)
        {
            if (op == null) return default(T);
            if (op.Status == AsyncStatus.Completed) return op.GetResults();
            using (ManualResetEventSlim mre = new ManualResetEventSlim(false))
            {
                op.Completed = delegate(IAsyncOperation<T> sender, AsyncStatus status) {
                    try { mre.Set(); } catch { }
                };
                if (op.Status == AsyncStatus.Started)
                {
                    mre.Wait(2200);
                }
            }
            if (op.Status == AsyncStatus.Completed) return op.GetResults();
            return default(T);
        }

        private void EnsureManager()
        {
            if (_manager != null) return;
            if ((DateTime.UtcNow - _lastInitAttempt).TotalSeconds < 2) return;
            _lastInitAttempt = DateTime.UtcNow;
            try
            {
                _manager = AwaitOp(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
                if (_manager != null && !_eventsHooked)
                {
                    _eventsHooked = true;
                    _manager.SessionsChanged += delegate { FireMediaChanged(); };
                    _manager.CurrentSessionChanged += delegate { FireMediaChanged(); };
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("MediaService.Init", ex, 60);
                _manager = null;
            }
        }

        private void FireMediaChanged()
        {
            Action cb = MediaChanged;
            if (cb != null)
            {
                try { cb(); } catch { }
            }
        }

        private void UpdateForegroundHint()
        {
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero) return;
                uint pid;
                GetWindowThreadProcessId(fg, out pid);
                if (pid == 0 || (int)pid == _selfPid) return;
                using (Process p = Process.GetProcessById((int)pid))
                {
                    if (p != null && !string.IsNullOrEmpty(p.ProcessName))
                        _lastForegroundProcName = p.ProcessName.ToLowerInvariant();
                }
            }
            catch { }
        }

        private static IntPtr FindPotPlayerHwnd()
        {
            IntPtr h = FindWindow("PotPlayer64", null);
            if (h != IntPtr.Zero) return h;
            h = FindWindow("PotPlayer", null);
            if (h != IntPtr.Zero) return h;

            string[] names = new string[] { "PotPlayerMini64", "PotPlayerMini", "PotPlayer64", "PotPlayer" };
            for (int n = 0; n < names.Length; n++)
            {
                try
                {
                    Process[] procs = Process.GetProcessesByName(names[n]);
                    for (int i = 0; i < procs.Length; i++)
                    {
                        try
                        {
                            if (procs[i].MainWindowHandle != IntPtr.Zero)
                                return procs[i].MainWindowHandle;
                        }
                        finally { procs[i].Dispose(); }
                    }
                }
                catch { }
            }
            return IntPtr.Zero;
        }

        private MediaSessionInfo ReadPotPlayerSession()
        {
            IntPtr hwnd = FindPotPlayerHwnd();
            if (hwnd == IntPtr.Zero) return null;

            long statusVal = SafeSendPotQuery(hwnd, POT_GET_PLAY_STATUS);
            long totalMs = SafeSendPotQuery(hwnd, POT_GET_TOTAL_TIME);
            long posMs = SafeSendPotQuery(hwnd, POT_GET_CURRENT_TIME);

            StringBuilder sb = new StringBuilder(512);
            GetWindowText(hwnd, sb, sb.Capacity);
            string rawTitle = sb.ToString().Trim();

            string title = rawTitle;
            if (title.EndsWith(" - PotPlayer", StringComparison.OrdinalIgnoreCase))
                title = title.Substring(0, title.Length - " - PotPlayer".Length).Trim();
            else if (title.EndsWith(" - Daum PotPlayer", StringComparison.OrdinalIgnoreCase))
                title = title.Substring(0, title.Length - " - Daum PotPlayer".Length).Trim();

            if (totalMs <= 0 && statusVal <= 0 && (string.IsNullOrEmpty(title) || title.Equals("PotPlayer", StringComparison.OrdinalIgnoreCase)))
                return null;

            string status = "Stopped";
            if (statusVal == 2) status = "Playing";
            else if (statusVal == 1) status = "Paused";

            MediaSessionInfo info = new MediaSessionInfo();
            info.Id = POTPLAYER_ID;
            info.AppName = "PotPlayer";
            info.Title = string.IsNullOrEmpty(title) ? "PotPlayer" : title;
            info.Artist = "";
            info.Album = "";
            info.Status = status;
            info.StartMs = 0;
            info.PositionMs = posMs > 0 ? posMs : 0;
            info.DurationMs = totalMs > 0 ? totalMs : 0;
            info.LastUpdatedMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            info.CanPlay = true;
            info.CanPause = true;
            info.CanNext = true;
            info.CanPrev = true;
            info.CanSeek = info.DurationMs > 0;
            info.TrackKey = POTPLAYER_ID + "|" + info.Title;
            info.IsNativeWin32 = true;
            info.NativeHwnd = hwnd;
            return info;
        }

        public void SelectSession(string appId)
        {
            lock (_lock)
            {
                if (string.IsNullOrEmpty(appId))
                {
                    _manualSelectedId = null;
                    return;
                }
                // Clicking an already manually-selected session returns to Auto mode
                if (string.Equals(_manualSelectedId, appId, StringComparison.OrdinalIgnoreCase))
                    _manualSelectedId = null;
                else
                    _manualSelectedId = appId;
            }
        }

        public void ClearManualSelection()
        {
            lock (_lock)
            {
                _manualSelectedId = null;
            }
        }

        private bool IsPotPlayerTarget()
        {
            string targetId = !string.IsNullOrEmpty(_manualSelectedId) ? _manualSelectedId : _lastActiveResolvedId;
            return string.Equals(targetId, POTPLAYER_ID, StringComparison.OrdinalIgnoreCase);
        }

        private GlobalSystemMediaTransportControlsSession GetTargetSmtcSession()
        {
            EnsureManager();
            if (_manager == null) return null;

            IReadOnlyList<GlobalSystemMediaTransportControlsSession> sessions = _manager.GetSessions();
            if (sessions == null || sessions.Count == 0) return null;

            string preferredId = !string.IsNullOrEmpty(_manualSelectedId) ? _manualSelectedId : _lastActiveResolvedId;
            if (!string.IsNullOrEmpty(preferredId) && preferredId != POTPLAYER_ID)
            {
                for (int i = 0; i < sessions.Count; i++)
                {
                    if (string.Equals(sessions[i].SourceAppUserModelId, preferredId, StringComparison.OrdinalIgnoreCase))
                        return sessions[i];
                }
            }

            GlobalSystemMediaTransportControlsSession current = _manager.GetCurrentSession();
            return current != null ? current : sessions[0];
        }

        public void TogglePlayPause()
        {
            bool handled = false;
            lock (_lock)
            {
                if (IsPotPlayerTarget())
                {
                    IntPtr hwnd = FindPotPlayerHwnd();
                    if (hwnd != IntPtr.Zero)
                    {
                        long st = SafeSendPotQuery(hwnd, POT_GET_PLAY_STATUS);
                        if (st == 2)
                            handled = PostMessage(hwnd, WM_COMMAND, (IntPtr)POT_CMD_PAUSE, IntPtr.Zero);
                        else if (st == 1)
                            handled = PostMessage(hwnd, WM_COMMAND, (IntPtr)POT_CMD_PLAY, IntPtr.Zero);
                        else
                            handled = PostMessage(hwnd, WM_COMMAND, (IntPtr)POT_CMD_TOGGLE, IntPtr.Zero);
                    }
                }
                else
                {
                    GlobalSystemMediaTransportControlsSession s = GetTargetSmtcSession();
                    if (s != null)
                    {
                        try
                        {
                            GlobalSystemMediaTransportControlsSessionPlaybackInfo pi = s.GetPlaybackInfo();
                            bool isPlaying = (pi != null && pi.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing);
                            if (isPlaying)
                            {
                                handled = AwaitOp(s.TryPauseAsync());
                                if (!handled) handled = AwaitOp(s.TryTogglePlayPauseAsync());
                            }
                            else
                            {
                                handled = AwaitOp(s.TryPlayAsync());
                                if (!handled) handled = AwaitOp(s.TryTogglePlayPauseAsync());
                            }
                        }
                        catch (Exception ex)
                        {
                            AppLogger.Error("MediaService.Toggle", ex, 15);
                            handled = false;
                        }
                    }
                }
            }
            if (!handled) SendMediaKey(VK_MEDIA_PLAY_PAUSE);
        }

        public void Next()
        {
            bool handled = false;
            lock (_lock)
            {
                if (IsPotPlayerTarget())
                {
                    IntPtr hwnd = FindPotPlayerHwnd();
                    if (hwnd != IntPtr.Zero)
                        handled = PostMessage(hwnd, WM_COMMAND, (IntPtr)POT_CMD_NEXT, IntPtr.Zero);
                }
                else
                {
                    GlobalSystemMediaTransportControlsSession s = GetTargetSmtcSession();
                    if (s != null)
                    {
                        try { handled = AwaitOp(s.TrySkipNextAsync()); }
                        catch (Exception ex) { AppLogger.Error("MediaService.Next", ex, 15); }
                    }
                }
            }
            if (!handled) SendMediaKey(VK_MEDIA_NEXT_TRACK);
        }

        public void Previous()
        {
            bool handled = false;
            lock (_lock)
            {
                if (IsPotPlayerTarget())
                {
                    IntPtr hwnd = FindPotPlayerHwnd();
                    if (hwnd != IntPtr.Zero)
                        handled = PostMessage(hwnd, WM_COMMAND, (IntPtr)POT_CMD_PREV, IntPtr.Zero);
                }
                else
                {
                    GlobalSystemMediaTransportControlsSession s = GetTargetSmtcSession();
                    if (s != null)
                    {
                        try { handled = AwaitOp(s.TrySkipPreviousAsync()); }
                        catch (Exception ex) { AppLogger.Error("MediaService.Prev", ex, 15); }
                    }
                }
            }
            if (!handled) SendMediaKey(VK_MEDIA_PREV_TRACK);
        }

        public void Seek(long positionMs)
        {
            lock (_lock)
            {
                if (IsPotPlayerTarget())
                {
                    IntPtr hwnd = FindPotPlayerHwnd();
                    if (hwnd != IntPtr.Zero)
                        PostMessage(hwnd, WM_USER, (IntPtr)POT_SET_CURRENT_TIME, (IntPtr)positionMs);
                }
                else
                {
                    GlobalSystemMediaTransportControlsSession s = GetTargetSmtcSession();
                    if (s != null)
                    {
                        try { AwaitOp(s.TryChangePlaybackPositionAsync(positionMs * 10000L)); }
                        catch (Exception ex) { AppLogger.Error("MediaService.Seek", ex, 15); }
                    }
                }
            }
        }

        private bool MatchesForeground(MediaSessionInfo info)
        {
            if (string.IsNullOrEmpty(_lastForegroundProcName) || info == null) return false;
            if (info.Id == POTPLAYER_ID && _lastForegroundProcName.Contains("potplayer")) return true;
            string idLower = (info.Id ?? "").ToLowerInvariant();
            if (idLower.Contains(_lastForegroundProcName)) return true;
            string appLower = (info.AppName ?? "").ToLowerInvariant();
            if (_lastForegroundProcName.Contains("edge") && appLower == "edge") return true;
            if (_lastForegroundProcName.Contains("chrome") && appLower == "chrome") return true;
            if (_lastForegroundProcName.Contains("firefox") && appLower == "firefox") return true;
            if (_lastForegroundProcName.Contains("brave") && appLower == "brave") return true;
            if (_lastForegroundProcName.Contains("spotify") && appLower == "spotify") return true;
            if (_lastForegroundProcName.Contains("telegram") && appLower == "telegram") return true;
            if (_lastForegroundProcName.Contains("vlc") && appLower == "vlc") return true;
            return false;
        }

        public MediaSnapshot GetSnapshot()
        {
            lock (_lock)
            {
                UpdateForegroundHint();
                EnsureManager();

                MediaSnapshot snap = new MediaSnapshot();
                long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                snap.TimestampMs = nowMs;

                List<MediaSessionInfo> all = new List<MediaSessionInfo>();
                HashSet<string> seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                // 1. Native PotPlayer session
                MediaSessionInfo pot = ReadPotPlayerSession();
                bool hasNativePot = (pot != null);
                if (pot != null)
                {
                    all.Add(pot);
                    seenIds.Add(pot.Id);
                }

                // 2. Windows SMTC sessions (deduplicated, excluding closed/stale and duplicate PotPlayer)
                Dictionary<string, GlobalSystemMediaTransportControlsSession> smtcMap = new Dictionary<string, GlobalSystemMediaTransportControlsSession>(StringComparer.OrdinalIgnoreCase);
                string smtcCurrentId = null;
                if (_manager != null)
                {
                    try
                    {
                        GlobalSystemMediaTransportControlsSession cur = _manager.GetCurrentSession();
                        if (cur != null) smtcCurrentId = cur.SourceAppUserModelId;
                    }
                    catch { }

                    IReadOnlyList<GlobalSystemMediaTransportControlsSession> sessions = _manager.GetSessions();
                    if (sessions != null)
                    {
                        for (int i = 0; i < sessions.Count; i++)
                        {
                            GlobalSystemMediaTransportControlsSession s = sessions[i];
                            try
                            {
                                string rawId = s.SourceAppUserModelId ?? "";
                                // Prevent duplicate PotPlayer entry if SMTC plugin is installed
                                if (hasNativePot && rawId.ToLowerInvariant().Contains("potplayer")) continue;
                                if (seenIds.Contains(rawId)) continue;

                                MediaSessionInfo info = ReadSmtcSession(s, false);
                                if (info == null) continue;
                                // Filter out closed or empty stale sessions
                                if (info.Status == "Closed") continue;
                                if (info.Status == "Stopped" && string.IsNullOrEmpty(info.Title) && string.IsNullOrEmpty(info.Artist) && info.DurationMs <= 0)
                                    continue;

                                seenIds.Add(info.Id);
                                all.Add(info);
                                smtcMap[info.Id] = s;
                            }
                            catch (Exception ex) { AppLogger.Error("MediaService.SessionRead", ex, 60); }
                        }
                    }
                }

                bool isManual;
                MediaSessionInfo chosen = ResolveActiveSession(all, _lastForegroundProcName, smtcCurrentId, out isManual);
                if (chosen == null) return snap;

                // Load cached thumbnail for chosen SMTC session
                if (!chosen.IsNativeWin32 && smtcMap.ContainsKey(chosen.Id))
                {
                    MediaSessionInfo withThumb = ReadSmtcSession(smtcMap[chosen.Id], true);
                    if (withThumb != null) chosen.ThumbnailBytes = withThumb.ThumbnailBytes;
                }

                snap.IsManualSelection = isManual;
                snap.Sessions = all;
                snap.Active = chosen;
                return snap;
            }
        }

        public MediaSessionInfo ResolveActiveSession(List<MediaSessionInfo> all, string foregroundProcName, string smtcCurrentId, out bool isManual)
        {
            isManual = false;
            _lastForegroundProcName = (foregroundProcName ?? "").ToLowerInvariant();

            HashSet<string> seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (all != null)
            {
                for (int i = 0; i < all.Count; i++) seenIds.Add(all[i].Id);
            }

            List<string> staleKeys = new List<string>();
            foreach (string k in _lastPlayingTicks.Keys)
            {
                if (!seenIds.Contains(k)) staleKeys.Add(k);
            }
            for (int i = 0; i < staleKeys.Count; i++) _lastPlayingTicks.Remove(staleKeys[i]);
            if (_lastPlayingId != null && !seenIds.Contains(_lastPlayingId)) _lastPlayingId = null;

            if (all == null || all.Count == 0)
            {
                _manualSelectedId = null;
                _lastActiveResolvedId = null;
                _lastPlayingId = null;
                return null;
            }

            long nowTicks = DateTime.UtcNow.Ticks;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].Status == "Playing")
                {
                    if (!_lastPlayingTicks.ContainsKey(all[i].Id))
                        _lastPlayingTicks[all[i].Id] = nowTicks;
                }
                else
                {
                    _lastPlayingTicks.Remove(all[i].Id);
                }
            }

            // STRICT 5-TIER AUTO-SELECTION PRIORITY:
            MediaSessionInfo chosen = null;

            // Tier 1: Manual user selection (while still valid)
            if (!string.IsNullOrEmpty(_manualSelectedId))
            {
                for (int i = 0; i < all.Count; i++)
                {
                    if (string.Equals(all[i].Id, _manualSelectedId, StringComparison.OrdinalIgnoreCase))
                    {
                        chosen = all[i];
                        isManual = true;
                        break;
                    }
                }
                if (chosen == null) _manualSelectedId = null;
            }

            // Tier 2: Playing session in the active Foreground Window
            if (chosen == null)
            {
                for (int i = 0; i < all.Count; i++)
                {
                    if (all[i].Status == "Playing" && MatchesForeground(all[i]))
                    {
                        chosen = all[i];
                        break;
                    }
                }
            }

            // Tier 3: Last actively playing session (if STILL playing — prevents erratic switching!)
            if (chosen == null && !string.IsNullOrEmpty(_lastPlayingId))
            {
                for (int i = 0; i < all.Count; i++)
                {
                    if (all[i].Status == "Playing" && string.Equals(all[i].Id, _lastPlayingId, StringComparison.OrdinalIgnoreCase))
                    {
                        chosen = all[i];
                        break;
                    }
                }
            }

            // Tier 4: Any other actively Playing session (prefer SMTC current if playing, else newest)
            if (chosen == null)
            {
                for (int i = 0; i < all.Count; i++)
                {
                    if (all[i].Status == "Playing" && !string.IsNullOrEmpty(smtcCurrentId) &&
                        string.Equals(all[i].Id, smtcCurrentId, StringComparison.OrdinalIgnoreCase))
                    {
                        chosen = all[i];
                        break;
                    }
                }
                if (chosen == null)
                {
                    long bestTicks = -1;
                    for (int i = 0; i < all.Count; i++)
                    {
                        if (all[i].Status == "Playing")
                        {
                            long t = _lastPlayingTicks.ContainsKey(all[i].Id) ? _lastPlayingTicks[all[i].Id] : 0;
                            if (chosen == null || t >= bestTicks)
                            {
                                bestTicks = t;
                                chosen = all[i];
                            }
                        }
                    }
                }
            }

            // Tier 5: Paused / Stopped session ONLY when NO session anywhere is Playing!
            if (chosen == null)
            {
                for (int i = 0; i < all.Count; i++)
                {
                    if (MatchesForeground(all[i])) { chosen = all[i]; break; }
                }
                if (chosen == null && !string.IsNullOrEmpty(_lastPlayingId))
                {
                    for (int i = 0; i < all.Count; i++)
                    {
                        if (string.Equals(all[i].Id, _lastPlayingId, StringComparison.OrdinalIgnoreCase))
                        { chosen = all[i]; break; }
                    }
                }
                if (chosen == null && !string.IsNullOrEmpty(_lastActiveResolvedId))
                {
                    for (int i = 0; i < all.Count; i++)
                    {
                        if (string.Equals(all[i].Id, _lastActiveResolvedId, StringComparison.OrdinalIgnoreCase))
                        { chosen = all[i]; break; }
                    }
                }
                if (chosen == null) chosen = all[0];
            }

            if (chosen.Status == "Playing") _lastPlayingId = chosen.Id;
            _lastActiveResolvedId = chosen.Id;
            return chosen;
        }

        private MediaSessionInfo ReadSmtcSession(GlobalSystemMediaTransportControlsSession s, bool includeThumb)
        {
            string appId = s.SourceAppUserModelId ?? "";
            GlobalSystemMediaTransportControlsSessionMediaProperties props = null;
            try { props = AwaitOp(s.TryGetMediaPropertiesAsync()); } catch { }

            GlobalSystemMediaTransportControlsSessionPlaybackInfo playback = null;
            try { playback = s.GetPlaybackInfo(); } catch { }

            GlobalSystemMediaTransportControlsSessionTimelineProperties timeline = null;
            try { timeline = s.GetTimelineProperties(); } catch { }

            MediaSessionInfo info = new MediaSessionInfo();
            info.Id = appId;
            info.AppName = FriendlyAppName(appId);
            info.Title = props != null ? (props.Title ?? "") : "";
            info.Artist = props != null ? (props.Artist ?? "") : "";
            info.Album = props != null ? (props.AlbumTitle ?? "") : "";
            info.TrackKey = appId + "|" + info.Title + "|" + info.Artist;

            info.Status = "Stopped";
            info.CanPlay = true;
            info.CanPause = true;
            info.CanNext = true;
            info.CanPrev = true;
            info.CanSeek = false;

            if (playback != null)
            {
                info.Status = playback.PlaybackStatus.ToString();
                if (playback.Controls != null)
                {
                    info.CanPlay = playback.Controls.IsPlayEnabled || playback.Controls.IsPlayPauseToggleEnabled;
                    info.CanPause = playback.Controls.IsPauseEnabled || playback.Controls.IsPlayPauseToggleEnabled;
                    info.CanNext = playback.Controls.IsNextEnabled;
                    info.CanPrev = playback.Controls.IsPreviousEnabled;
                    info.CanSeek = playback.Controls.IsPlaybackPositionEnabled;
                }
            }

            info.LastUpdatedMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            if (timeline != null)
            {
                info.StartMs = (long)timeline.StartTime.TotalMilliseconds;
                info.DurationMs = (long)timeline.EndTime.TotalMilliseconds;
                info.PositionMs = (long)timeline.Position.TotalMilliseconds;
                if (timeline.LastUpdatedTime != DateTimeOffset.MinValue)
                    info.LastUpdatedMs = timeline.LastUpdatedTime.ToUnixTimeMilliseconds();
            }

            if (includeThumb && props != null && props.Thumbnail != null)
            {
                if (_thumbCache.ContainsKey(info.TrackKey))
                {
                    info.ThumbnailBytes = _thumbCache[info.TrackKey];
                }
                else
                {
                    byte[] bytes = ReadThumbnailBytes(props.Thumbnail);
                    if (_thumbCache.Count > 24) _thumbCache.Clear();
                    _thumbCache[info.TrackKey] = bytes;
                    info.ThumbnailBytes = bytes;
                }
            }

            return info;
        }

        private byte[] ReadThumbnailBytes(IRandomAccessStreamReference thumbRef)
        {
            try
            {
                IRandomAccessStreamWithContentType stream = AwaitOp(thumbRef.OpenReadAsync());
                if (stream == null) return null;
                using (stream)
                {
                    ulong size = stream.Size;
                    if (size == 0 || size > 4 * 1024 * 1024) return null;
                    using (DataReader reader = new DataReader(stream.GetInputStreamAt(0)))
                    {
                        AwaitOp(reader.LoadAsync((uint)size));
                        byte[] bytes = new byte[size];
                        reader.ReadBytes(bytes);
                        return bytes;
                    }
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("MediaService.Thumb", ex, 60);
                return null;
            }
        }

        private static string FriendlyAppName(string appId)
        {
            if (string.IsNullOrEmpty(appId)) return "Media";
            string lower = appId.ToLowerInvariant();
            if (lower.Contains("spotify")) return "Spotify";
            if (lower.Contains("chrome")) return "Chrome";
            if (lower.Contains("msedge") || lower.Contains("edge")) return "Edge";
            if (lower.Contains("firefox")) return "Firefox";
            if (lower.Contains("brave")) return "Brave";
            if (lower.Contains("opera")) return "Opera";
            if (lower.Contains("telegram")) return "Telegram";
            if (lower.Contains("vlc")) return "VLC";
            if (lower.Contains("zunemusic") || lower.Contains("mediaplayer")) return "Media Player";
            if (lower.Contains("applemusic")) return "Apple Music";
            if (lower.Contains("discord")) return "Discord";
            if (lower.Contains("potplayer")) return "PotPlayer";
            if (lower.Contains("foobar")) return "Foobar2000";
            if (lower.Contains("mpv")) return "mpv";

            string cleaned = appId;
            int bang = cleaned.IndexOf('!');
            if (bang > 0) cleaned = cleaned.Substring(0, bang);
            int dot = cleaned.LastIndexOf('.');
            if (dot >= 0 && dot < cleaned.Length - 1 && cleaned.Substring(dot + 1).Equals("exe", StringComparison.OrdinalIgnoreCase))
                cleaned = cleaned.Substring(0, dot);
            int slash = cleaned.LastIndexOf('\\');
            if (slash >= 0) cleaned = cleaned.Substring(slash + 1);
            return cleaned.Length > 20 ? cleaned.Substring(0, 20) : cleaned;
        }
    }
}
