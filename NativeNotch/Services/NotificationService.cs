using System;
using System.Collections.Generic;
using System.Windows.Threading;

namespace NativeNotch.Services
{
    public enum NotificationCategory
    {
        Volume,
        AudioDevice,
        Power,
        FileDrop,
        Clipboard,
        Timer,
        LockKey,
        Update,
        System
    }

    public enum NotificationPriority
    {
        Low = 0,
        Normal = 1,
        High = 2,
        Urgent = 3
    }

    public enum NotificationTone
    {
        Accent,
        Success,
        Danger,
        Neutral
    }

    public class NotchNotification
    {
        public NotificationCategory Category;
        public NotificationPriority Priority = NotificationPriority.Normal;
        public NotificationTone Tone = NotificationTone.Accent;
        public string MergeKey = "";
        public string IconKey = "";
        public bool IconStrokeOnly = true;
        public string Title = "";
        public string ValueText = "";
        public bool ShowProgressBar = false;
        public int ProgressPercent = 0; // 0..100 exact
        public int DurationMs = 2200;
    }

    public class NotificationService
    {
        public event Action<NotchNotification> NotificationShown;
        public event Action NotificationCleared;

        private readonly AppSettings _settings;
        private readonly DispatcherTimer _hideTimer;
        private readonly List<NotchNotification> _queue = new List<NotchNotification>();
        private NotchNotification _current = null;

        public NotchNotification Current { get { return _current; } }
        public Func<bool> IsSuppressedCallback;

        public NotificationService(AppSettings settings, Dispatcher dispatcher)
        {
            _settings = settings;
            _hideTimer = new DispatcherTimer(DispatcherPriority.Normal, dispatcher);
            _hideTimer.Tick += OnTimerTick;
        }

        public bool IsCategoryEnabled(NotificationCategory cat)
        {
            if (!_settings.SmartNotifications) return false;
            if (_settings.DoNotDisturb && cat != NotificationCategory.Volume) return false;

            if (cat == NotificationCategory.Volume) return _settings.NotifVolume;
            if (cat == NotificationCategory.AudioDevice) return _settings.NotifAudioDevice;
            if (cat == NotificationCategory.Power) return _settings.NotifPower;
            if (cat == NotificationCategory.FileDrop) return _settings.NotifFileDrop;
            if (cat == NotificationCategory.Clipboard) return _settings.NotifClipboard;
            if (cat == NotificationCategory.Timer) return _settings.NotifTimer;
            if (cat == NotificationCategory.LockKey) return _settings.NotifLockKeys;
            return true;
        }

        public void Post(NotchNotification notif)
        {
            if (notif == null) return;
            if (!IsCategoryEnabled(notif.Category)) return;
            if (IsSuppressedCallback != null && IsSuppressedCallback()) return;

            int baseDuration = Math.Max(1000, Math.Min(6000, _settings.NotificationDurationMs));
            if (notif.DurationMs <= 0) notif.DurationMs = baseDuration;
            else if (notif.Category != NotificationCategory.Volume) notif.DurationMs = Math.Max(notif.DurationMs, baseDuration);

            // In-place merge if same MergeKey is currently displayed (e.g., rapid volume scroll!)
            if (_current != null && !string.IsNullOrEmpty(notif.MergeKey) &&
                string.Equals(_current.MergeKey, notif.MergeKey, StringComparison.OrdinalIgnoreCase))
            {
                ShowNow(notif);
                return;
            }

            // Replace pending queued item with same MergeKey
            if (!string.IsNullOrEmpty(notif.MergeKey))
            {
                for (int i = _queue.Count - 1; i >= 0; i--)
                {
                    if (string.Equals(_queue[i].MergeKey, notif.MergeKey, StringComparison.OrdinalIgnoreCase))
                        _queue.RemoveAt(i);
                }
            }

            if (_current == null)
            {
                ShowNow(notif);
                return;
            }

            // Higher priority preempts current notification cleanly
            if (notif.Priority > _current.Priority)
            {
                if (_current.Priority >= NotificationPriority.Normal && _current.Category != NotificationCategory.Volume)
                {
                    _queue.Insert(0, _current);
                }
                ShowNow(notif);
                return;
            }

            // Queue with priority order (cap queue at 6 items to prevent stale bursts)
            if (_queue.Count >= 6) _queue.RemoveAt(_queue.Count - 1);
            int insertIdx = _queue.Count;
            for (int i = 0; i < _queue.Count; i++)
            {
                if (notif.Priority > _queue[i].Priority)
                {
                    insertIdx = i;
                    break;
                }
            }
            _queue.Insert(insertIdx, notif);
        }

        public void DismissCurrent()
        {
            _hideTimer.Stop();
            _current = null;
            _queue.Clear();
            if (NotificationCleared != null) NotificationCleared();
        }

        private void ShowNow(NotchNotification notif)
        {
            _current = notif;
            _hideTimer.Stop();
            _hideTimer.Interval = TimeSpan.FromMilliseconds(notif.DurationMs);
            _hideTimer.Start();
            if (NotificationShown != null) NotificationShown(notif);
        }

        private void OnTimerTick(object sender, EventArgs e)
        {
            _hideTimer.Stop();
            if (_queue.Count > 0)
            {
                NotchNotification next = _queue[0];
                _queue.RemoveAt(0);
                if (IsSuppressedCallback != null && IsSuppressedCallback())
                {
                    _current = null;
                    _queue.Clear();
                    if (NotificationCleared != null) NotificationCleared();
                    return;
                }
                ShowNow(next);
            }
            else
            {
                _current = null;
                if (NotificationCleared != null) NotificationCleared();
            }
        }
    }
}
