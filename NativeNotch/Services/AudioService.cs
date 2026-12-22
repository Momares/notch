using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace NativeNotch.Services
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    internal class MMDeviceEnumeratorComObject { }

    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDeviceEnumerator
    {
        int NotImpl1();
        [PreserveSig]
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppDevice);
    }

    [Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDevice
    {
        [PreserveSig]
        int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
        [PreserveSig]
        int OpenPropertyStore(int stgmAccess, out IPropertyStore ppProperties);
        [PreserveSig]
        int GetId([MarshalAs(UnmanagedType.LPWStr)] out string ppstrId);
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PROPERTYKEY
    {
        public Guid fmtid;
        public uint pid;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PROPVARIANT
    {
        public ushort vt;
        public ushort r1;
        public ushort r2;
        public ushort r3;
        public IntPtr p;
        public IntPtr p2;
    }

    [Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPropertyStore
    {
        int GetCount(out int cProps);
        int GetAt(int iProp, out PROPERTYKEY pkey);
        [PreserveSig]
        int GetValue(ref PROPERTYKEY key, out PROPVARIANT pv);
    }

    [Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioEndpointVolume
    {
        int RegisterControlChangeNotify(IntPtr pNotify);
        int UnregisterControlChangeNotify(IntPtr pNotify);
        int GetChannelCount(out int pnChannelCount);
        int SetMasterVolumeLevel(float fLevelDB, ref Guid pguidEventContext);
        [PreserveSig]
        int SetMasterVolumeLevelScalar(float fLevel, ref Guid pguidEventContext);
        int GetMasterVolumeLevel(out float pfLevelDB);
        [PreserveSig]
        int GetMasterVolumeLevelScalar(out float pfLevel);
        int SetChannelVolumeLevel(uint nChannel, float fLevelDB, ref Guid pguidEventContext);
        int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, ref Guid pguidEventContext);
        int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
        int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
        [PreserveSig]
        int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid pguidEventContext);
        [PreserveSig]
        int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
    }

    [Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioMeterInformation
    {
        [PreserveSig]
        int GetPeakValue(out float pfPeak);
    }

    [Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioSessionManager2
    {
        int NotImpl1();
        int NotImpl2();
        [PreserveSig]
        int GetSessionEnumerator(out IAudioSessionEnumerator SessionEnum);
    }

    [Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioSessionEnumerator
    {
        [PreserveSig]
        int GetCount(out int SessionCount);
        [PreserveSig]
        int GetSession(int SessionCount, out IAudioSessionControl Session);
    }

    [Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioSessionControl
    {
        [PreserveSig]
        int GetState(out int pRetVal);
        [PreserveSig]
        int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
    }

    [Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioSessionControl2
    {
        [PreserveSig]
        int GetState(out int pRetVal);
        [PreserveSig]
        int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
        int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string Value, ref Guid EventContext);
        int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
        int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string Value, ref Guid EventContext);
        int GetGroupingParam(out Guid pRetVal);
        int SetGroupingParam(ref Guid Override, ref Guid EventContext);
        int RegisterAudioSessionNotification(IntPtr NewNotifications);
        int UnregisterAudioSessionNotification(IntPtr NewNotifications);
        [PreserveSig]
        int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
        [PreserveSig]
        int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
        [PreserveSig]
        int GetProcessId(out uint pRetVal);
        [PreserveSig]
        int IsSystemSoundsSession();
    }

    [Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ISimpleAudioVolume
    {
        [PreserveSig]
        int SetMasterVolume(float fLevel, ref Guid EventContext);
        [PreserveSig]
        int GetMasterVolume(out float pfLevel);
        [PreserveSig]
        int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid EventContext);
        [PreserveSig]
        int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
    }

    public class AudioAppInfo
    {
        public int Pid;
        public string Name;
        public int Volume;
        public bool Muted;
        public double Peak;
        public bool Active;
    }

    public class AudioSnapshot
    {
        public string DeviceId = "";
        public string DeviceName = "Audio Output";
        public int MasterVolume;
        public bool MasterMuted;
        public double MasterPeak;
        public bool IncludesSessions;
        public List<AudioAppInfo> Sessions = new List<AudioAppInfo>();
    }

    public class AudioService
    {
        private readonly object _lock = new object();
        private readonly int _selfPid = Process.GetCurrentProcess().Id;
        private string _cachedDeviceId = "";
        private string _cachedDeviceName = "Audio Output";

        private static readonly Guid IID_IAudioEndpointVolume = new Guid("5CDF2C82-841E-4546-9722-0CF74078229A");
        private static readonly Guid IID_IAudioMeterInformation = new Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064");
        private static readonly Guid IID_IAudioSessionManager2 = new Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F");
        private static readonly PROPERTYKEY PKEY_Device_FriendlyName = new PROPERTYKEY {
            fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"),
            pid = 14
        };

        [DllImport("ole32.dll")]
        private static extern int PropVariantClear(ref PROPVARIANT pvar);

        private IMMDevice GetDefaultDevice()
        {
            IMMDeviceEnumerator enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            IMMDevice device;
            int hr = enumerator.GetDefaultAudioEndpoint(0, 1, out device);
            Marshal.ReleaseComObject(enumerator);
            return hr == 0 ? device : null;
        }

        private string GetDeviceName(IMMDevice device)
        {
            try
            {
                IPropertyStore store;
                if (device.OpenPropertyStore(0, out store) == 0 && store != null)
                {
                    PROPERTYKEY key = PKEY_Device_FriendlyName;
                    PROPVARIANT pv;
                    if (store.GetValue(ref key, out pv) == 0)
                    {
                        string name = (pv.vt == 31 && pv.p != IntPtr.Zero) ? Marshal.PtrToStringUni(pv.p) : "Speakers";
                        PropVariantClear(ref pv);
                        Marshal.ReleaseComObject(store);
                        return name;
                    }
                    Marshal.ReleaseComObject(store);
                }
            }
            catch { }
            return "Audio Output";
        }

        public void SetMasterVolume(double percent)
        {
            lock (_lock)
            {
                float scalar = (float)Math.Max(0.0, Math.Min(1.0, percent / 100.0));
                IMMDevice dev = GetDefaultDevice();
                if (dev == null) return;
                try
                {
                    Guid iid = IID_IAudioEndpointVolume;
                    object obj;
                    if (dev.Activate(ref iid, 23, IntPtr.Zero, out obj) == 0 && obj != null)
                    {
                        IAudioEndpointVolume vol = (IAudioEndpointVolume)obj;
                        Guid ctx = Guid.Empty;
                        vol.SetMasterVolumeLevelScalar(scalar, ref ctx);
                        if (scalar > 0.005f) vol.SetMute(false, ref ctx);
                        Marshal.ReleaseComObject(vol);
                    }
                }
                finally { Marshal.ReleaseComObject(dev); }
            }
        }

        public void ToggleMasterMute()
        {
            lock (_lock)
            {
                IMMDevice dev = GetDefaultDevice();
                if (dev == null) return;
                try
                {
                    Guid iid = IID_IAudioEndpointVolume;
                    object obj;
                    if (dev.Activate(ref iid, 23, IntPtr.Zero, out obj) == 0 && obj != null)
                    {
                        IAudioEndpointVolume vol = (IAudioEndpointVolume)obj;
                        bool muted;
                        vol.GetMute(out muted);
                        Guid ctx = Guid.Empty;
                        vol.SetMute(!muted, ref ctx);
                        Marshal.ReleaseComObject(vol);
                    }
                }
                finally { Marshal.ReleaseComObject(dev); }
            }
        }

        public void SetAppVolume(int targetPid, double percent)
        {
            lock (_lock)
            {
                float scalar = (float)Math.Max(0.0, Math.Min(1.0, percent / 100.0));
                ForEachAppSession(delegate(uint pid, IAudioSessionControl2 ctl) {
                    if ((int)pid == targetPid)
                    {
                        ISimpleAudioVolume sav = ctl as ISimpleAudioVolume;
                        if (sav != null)
                        {
                            Guid ctx = Guid.Empty;
                            sav.SetMasterVolume(scalar, ref ctx);
                            if (scalar > 0.005f) sav.SetMute(false, ref ctx);
                        }
                    }
                });
            }
        }

        public void ToggleAppMute(int targetPid)
        {
            lock (_lock)
            {
                bool? newMute = null;
                ForEachAppSession(delegate(uint pid, IAudioSessionControl2 ctl) {
                    if ((int)pid == targetPid)
                    {
                        ISimpleAudioVolume sav = ctl as ISimpleAudioVolume;
                        if (sav != null)
                        {
                            if (!newMute.HasValue)
                            {
                                bool m;
                                sav.GetMute(out m);
                                newMute = !m;
                            }
                            Guid ctx = Guid.Empty;
                            sav.SetMute(newMute.Value, ref ctx);
                        }
                    }
                });
            }
        }

        private void ForEachAppSession(Action<uint, IAudioSessionControl2> callback)
        {
            IMMDevice dev = GetDefaultDevice();
            if (dev == null) return;
            try
            {
                Guid iid = IID_IAudioSessionManager2;
                object obj;
                if (dev.Activate(ref iid, 23, IntPtr.Zero, out obj) == 0 && obj != null)
                {
                    IAudioSessionManager2 mgr = (IAudioSessionManager2)obj;
                    IAudioSessionEnumerator enumerator;
                    if (mgr.GetSessionEnumerator(out enumerator) == 0 && enumerator != null)
                    {
                        int count;
                        enumerator.GetCount(out count);
                        for (int i = 0; i < count; i++)
                        {
                            IAudioSessionControl ctl;
                            if (enumerator.GetSession(i, out ctl) == 0 && ctl != null)
                            {
                                try
                                {
                                    IAudioSessionControl2 ctl2 = ctl as IAudioSessionControl2;
                                    if (ctl2 != null)
                                    {
                                        uint pid;
                                        ctl2.GetProcessId(out pid);
                                        callback(pid, ctl2);
                                    }
                                }
                                catch { }
                                finally { Marshal.ReleaseComObject(ctl); }
                            }
                        }
                        Marshal.ReleaseComObject(enumerator);
                    }
                    Marshal.ReleaseComObject(mgr);
                }
            }
            finally { Marshal.ReleaseComObject(dev); }
        }

        public int AdjustMasterVolume(int deltaPercent)
        {
            lock (_lock)
            {
                IMMDevice dev = GetDefaultDevice();
                if (dev == null) return 0;
                try
                {
                    Guid iid = IID_IAudioEndpointVolume;
                    object obj;
                    if (dev.Activate(ref iid, 23, IntPtr.Zero, out obj) == 0 && obj != null)
                    {
                        IAudioEndpointVolume vol = (IAudioEndpointVolume)obj;
                        float current = 0f;
                        vol.GetMasterVolumeLevelScalar(out current);
                        int curPct = (int)Math.Round(current * 100f);
                        int nextPct = Math.Max(0, Math.Min(100, curPct + deltaPercent));
                        Guid ctx = Guid.Empty;
                        vol.SetMasterVolumeLevelScalar(nextPct / 100f, ref ctx);
                        if (nextPct > 0) vol.SetMute(false, ref ctx);
                        Marshal.ReleaseComObject(vol);
                        return nextPct;
                    }
                }
                catch (Exception ex)
                {
                    AppLogger.Error("AudioService.Adjust", ex, 30);
                }
                finally { Marshal.ReleaseComObject(dev); }
                return 0;
            }
        }

        public AudioSnapshot GetSnapshot(bool includeSessions)
        {
            lock (_lock)
            {
                AudioSnapshot snap = new AudioSnapshot();
                snap.IncludesSessions = includeSessions;
                Dictionary<int, AudioAppInfo> byPid = new Dictionary<int, AudioAppInfo>();

                IMMDevice dev = GetDefaultDevice();
                if (dev != null)
                {
                    try
                    {
                        string devId = "";
                        if (dev.GetId(out devId) == 0 && devId != null) snap.DeviceId = devId;
                        if (snap.DeviceId != _cachedDeviceId || string.IsNullOrEmpty(_cachedDeviceName))
                        {
                            _cachedDeviceId = snap.DeviceId;
                            _cachedDeviceName = GetDeviceName(dev);
                        }
                        snap.DeviceName = _cachedDeviceName;

                        Guid iidVol = IID_IAudioEndpointVolume;
                        object objVol;
                        if (dev.Activate(ref iidVol, 23, IntPtr.Zero, out objVol) == 0 && objVol != null)
                        {
                            IAudioEndpointVolume vol = (IAudioEndpointVolume)objVol;
                            float level;
                            if (vol.GetMasterVolumeLevelScalar(out level) == 0)
                                snap.MasterVolume = (int)Math.Round(level * 100f);
                            vol.GetMute(out snap.MasterMuted);
                            Marshal.ReleaseComObject(vol);
                        }

                        if (includeSessions)
                        {
                            Guid iidMeter = IID_IAudioMeterInformation;
                            object objMeter;
                            if (dev.Activate(ref iidMeter, 23, IntPtr.Zero, out objMeter) == 0 && objMeter != null)
                            {
                                IAudioMeterInformation meter = (IAudioMeterInformation)objMeter;
                                float peak;
                                if (meter.GetPeakValue(out peak) == 0) snap.MasterPeak = peak;
                                Marshal.ReleaseComObject(meter);
                            }

                            Guid iidMgr = IID_IAudioSessionManager2;
                            object objMgr;
                            if (dev.Activate(ref iidMgr, 23, IntPtr.Zero, out objMgr) == 0 && objMgr != null)
                            {
                                IAudioSessionManager2 mgr = (IAudioSessionManager2)objMgr;
                                IAudioSessionEnumerator enumerator;
                                if (mgr.GetSessionEnumerator(out enumerator) == 0 && enumerator != null)
                                {
                                    int count;
                                    enumerator.GetCount(out count);
                                    for (int i = 0; i < count; i++)
                                    {
                                        IAudioSessionControl ctl;
                                        if (enumerator.GetSession(i, out ctl) == 0 && ctl != null)
                                        {
                                            try
                                            {
                                                IAudioSessionControl2 ctl2 = ctl as IAudioSessionControl2;
                                                if (ctl2 == null) continue;
                                                int state;
                                                ctl2.GetState(out state);
                                                if (state == 2) continue;

                                                uint pid;
                                                ctl2.GetProcessId(out pid);
                                                bool isSys = (ctl2.IsSystemSoundsSession() == 0) || pid == 0;
                                                if (isSys || (int)pid == _selfPid) continue;

                                                string dispName = "";
                                                ctl2.GetDisplayName(out dispName);
                                                string name = ResolveAppName((int)pid, dispName);
                                                if (string.IsNullOrEmpty(name)) continue;

                                                float volScalar = 1f;
                                                bool muted = false;
                                                ISimpleAudioVolume sav = ctl as ISimpleAudioVolume;
                                                if (sav != null)
                                                {
                                                    sav.GetMasterVolume(out volScalar);
                                                    sav.GetMute(out muted);
                                                }

                                                float peak = 0f;
                                                IAudioMeterInformation appMeter = ctl as IAudioMeterInformation;
                                                if (appMeter != null) appMeter.GetPeakValue(out peak);

                                                int ipid = (int)pid;
                                                if (byPid.ContainsKey(ipid))
                                                {
                                                    if (peak > byPid[ipid].Peak) byPid[ipid].Peak = peak;
                                                    if (state == 1) byPid[ipid].Active = true;
                                                }
                                                else
                                                {
                                                    byPid[ipid] = new AudioAppInfo {
                                                        Pid = ipid,
                                                        Name = name,
                                                        Volume = (int)Math.Round(volScalar * 100f),
                                                        Muted = muted,
                                                        Peak = peak,
                                                        Active = (state == 1)
                                                    };
                                                }
                                            }
                                            catch (Exception ex) { AppLogger.Error("AudioService.Session", ex, 60); }
                                            finally { Marshal.ReleaseComObject(ctl); }
                                        }
                                    }
                                    Marshal.ReleaseComObject(enumerator);
                                }
                                Marshal.ReleaseComObject(mgr);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        AppLogger.Error("AudioService.Snapshot", ex, 30);
                    }
                    finally { Marshal.ReleaseComObject(dev); }
                }

                if (includeSessions)
                {
                    snap.Sessions.AddRange(byPid.Values);
                    snap.Sessions.Sort(delegate(AudioAppInfo a, AudioAppInfo b) {
                        if (a.Active != b.Active) return b.Active.CompareTo(a.Active);
                        return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                    });
                }
                return snap;
            }
        }

        private static string ResolveAppName(int pid, string displayName)
        {
            if (!string.IsNullOrEmpty(displayName) && !displayName.StartsWith("@") && !displayName.StartsWith("%"))
                return displayName;
            try
            {
                using (Process p = Process.GetProcessById(pid))
                {
                    if (p != null)
                    {
                        string pname = p.ProcessName;
                        string lower = pname.ToLowerInvariant();
                        if (lower == "chrome") return "Google Chrome";
                        if (lower == "msedge") return "Microsoft Edge";
                        if (lower == "firefox") return "Firefox";
                        if (lower == "brave") return "Brave";
                        if (lower == "spotify") return "Spotify";
                        if (lower == "telegram") return "Telegram";
                        if (lower == "discord") return "Discord";
                        if (lower == "vlc") return "VLC Media Player";
                        if (lower.StartsWith("potplayer")) return "PotPlayer";
                        if (lower == "whatsapp") return "WhatsApp";
                        if (lower == "code") return "VS Code";
                        if (pname.Length > 0) return char.ToUpperInvariant(pname[0]) + pname.Substring(1);
                    }
                }
            }
            catch { }
            return "App #" + pid;
        }
    }
}
