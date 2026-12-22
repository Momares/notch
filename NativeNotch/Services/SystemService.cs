using System;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace NativeNotch.Services
{
    public class SystemSnapshot
    {
        public double CpuPercent;
        public int RamPercent;
        public double RamUsedGb;
        public double RamTotalGb;
        public double NetDownBps;
        public double NetUpBps;
        public bool HasBattery;
        public int BatteryPercent;
        public bool IsCharging;
        public bool AcOnline;
    }

    public struct PowerSnapshot
    {
        public bool HasBattery;
        public int BatteryPercent;
        public bool IsCharging;
        public bool AcOnline;
    }

    public class SystemService
    {
        [StructLayout(LayoutKind.Sequential)]
        struct FILETIME
        {
            public uint dwLowDateTime;
            public uint dwHighDateTime;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct SYSTEM_POWER_STATUS
        {
            public byte ACLineStatus;
            public byte BatteryFlag;
            public byte BatteryLifePercent;
            public byte SystemStatusFlag;
            public int BatteryLifeTime;
            public int BatteryFullLifeTime;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetSystemTimes(out FILETIME idleTime, out FILETIME kernelTime, out FILETIME userTime);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);

        private ulong _prevIdle = 0, _prevKernel = 0, _prevUser = 0;
        private bool _hasCpu = false;
        private long _prevRx = 0, _prevTx = 0;
        private DateTime _prevNet = DateTime.MinValue;

        private static ulong ToU64(FILETIME ft)
        {
            return ((ulong)ft.dwHighDateTime << 32) | ft.dwLowDateTime;
        }

        public PowerSnapshot GetPowerStatusOnly()
        {
            PowerSnapshot p = new PowerSnapshot { AcOnline = true, BatteryPercent = 100 };
            SYSTEM_POWER_STATUS pwr;
            if (GetSystemPowerStatus(out pwr))
            {
                p.HasBattery = (pwr.BatteryFlag & 128) == 0 && pwr.BatteryFlag != 255 && pwr.BatteryLifePercent <= 100;
                p.BatteryPercent = pwr.BatteryLifePercent <= 100 ? (int)pwr.BatteryLifePercent : 100;
                p.IsCharging = (pwr.BatteryFlag & 8) != 0;
                p.AcOnline = pwr.ACLineStatus == 1;
            }
            return p;
        }

        public SystemSnapshot GetSnapshot(bool includeNetwork)
        {
            SystemSnapshot snap = new SystemSnapshot();

            FILETIME idleFt, kernelFt, userFt;
            if (GetSystemTimes(out idleFt, out kernelFt, out userFt))
            {
                ulong idle = ToU64(idleFt);
                ulong kernel = ToU64(kernelFt);
                ulong user = ToU64(userFt);
                if (_hasCpu)
                {
                    ulong dIdle = idle - _prevIdle;
                    ulong total = (kernel - _prevKernel) + (user - _prevUser);
                    if (total > 0)
                    {
                        snap.CpuPercent = Math.Max(0.0, Math.Min(100.0, (1.0 - ((double)dIdle / total)) * 100.0));
                    }
                }
                _prevIdle = idle;
                _prevKernel = kernel;
                _prevUser = user;
                _hasCpu = true;
            }

            MEMORYSTATUSEX mem = new MEMORYSTATUSEX();
            mem.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            if (GlobalMemoryStatusEx(ref mem))
            {
                snap.RamPercent = (int)mem.dwMemoryLoad;
                snap.RamTotalGb = Math.Round(mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0), 1);
                snap.RamUsedGb = Math.Round((mem.ullTotalPhys - mem.ullAvailPhys) / (1024.0 * 1024.0 * 1024.0), 1);
            }

            if (includeNetwork)
            {
                long rx = 0, tx = 0;
                try
                {
                    NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                    for (int i = 0; i < nics.Length; i++)
                    {
                        NetworkInterface nic = nics[i];
                        if (nic.OperationalStatus != OperationalStatus.Up) continue;
                        if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                            nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                        IPv4InterfaceStatistics stats = nic.GetIPv4Statistics();
                        rx += stats.BytesReceived;
                        tx += stats.BytesSent;
                    }
                }
                catch (Exception ex) { AppLogger.Error("SystemService.Net", ex, 60); }

                DateTime now = DateTime.UtcNow;
                if (_prevNet != DateTime.MinValue)
                {
                    double secs = (now - _prevNet).TotalSeconds;
                    if (secs > 0.1)
                    {
                        if (rx >= _prevRx) snap.NetDownBps = (rx - _prevRx) / secs;
                        if (tx >= _prevTx) snap.NetUpBps = (tx - _prevTx) / secs;
                    }
                }
                _prevRx = rx;
                _prevTx = tx;
                _prevNet = now;
            }

            PowerSnapshot pwr = GetPowerStatusOnly();
            snap.HasBattery = pwr.HasBattery;
            snap.BatteryPercent = pwr.BatteryPercent;
            snap.IsCharging = pwr.IsCharging;
            snap.AcOnline = pwr.AcOnline;

            return snap;
        }
    }
}
