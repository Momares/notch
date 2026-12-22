using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace NativeNotch.Services
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct WAVEFORMATEX
    {
        public ushort wFormatTag;
        public ushort nChannels;
        public uint nSamplesPerSec;
        public uint nAvgBytesPerSec;
        public ushort nBlockAlign;
        public ushort wBitsPerSample;
        public ushort cbSize;
    }

    [Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioClient
    {
        [PreserveSig]
        int Initialize(int ShareMode, int StreamFlags, long hnsBufferDuration, long hnsPeriodicity, IntPtr pFormat, IntPtr AudioSessionGuid);
        [PreserveSig]
        int GetBufferSize(out uint pNumBufferFrames);
        [PreserveSig]
        int GetStreamLatency(out long phnsLatency);
        [PreserveSig]
        int GetCurrentPadding(out uint pNumPaddingFrames);
        [PreserveSig]
        int IsFormatSupported(int ShareMode, IntPtr pFormat, out IntPtr ppClosestMatch);
        [PreserveSig]
        int GetMixFormat(out IntPtr ppDeviceFormat);
        [PreserveSig]
        int GetDevicePeriod(out long phnsDefaultDevicePeriod, out long phnsMinimumDevicePeriod);
        [PreserveSig]
        int Start();
        [PreserveSig]
        int Stop();
        [PreserveSig]
        int Reset();
        [PreserveSig]
        int SetEventHandle(IntPtr eventHandle);
        [PreserveSig]
        int GetService(ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);
    }

    [Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioCaptureClient
    {
        [PreserveSig]
        int GetBuffer(out IntPtr ppData, out uint pNumFramesToRead, out uint pdwFlags, out ulong pu64DevicePosition, out ulong pu64QPCPosition);
        [PreserveSig]
        int ReleaseBuffer(uint NumFramesRead);
        [PreserveSig]
        int GetNextPacketSize(out uint pNumFramesInNextPacket);
    }

    public class SpectrumService
    {
        private volatile bool _stop = false;
        private volatile bool _paused = false;
        private readonly ManualResetEventSlim _activeSignal = new ManualResetEventSlim(true);
        private Thread _thread;
        private const int FFT_SIZE = 256;
        public const int NUM_BARS = 24;

        private static readonly Guid IID_IAudioClient = new Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2");
        private static readonly Guid IID_IAudioCaptureClient = new Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317");

        private readonly double[] _ring = new double[FFT_SIZE];
        private int _ringPos = 0;
        private readonly double[] _hann = new double[FFT_SIZE];
        private readonly double[] _smoothBars = new double[NUM_BARS];
        private readonly object _barLock = new object();
        private double _peak = 0.0;

        public SpectrumService()
        {
            for (int i = 0; i < FFT_SIZE; i++)
            {
                _hann[i] = 0.5 * (1.0 - Math.Cos(2.0 * Math.PI * i / (FFT_SIZE - 1)));
            }
        }

        public void Start(bool startPaused)
        {
            if (_thread != null) return;
            _stop = false;
            SetPaused(startPaused);
            _thread = new Thread(CaptureLoop);
            _thread.IsBackground = true;
            _thread.Name = "NotchSpectrumLoopback";
            _thread.Start();
        }

        public void SetPaused(bool paused)
        {
            _paused = paused;
            if (paused)
            {
                _activeSignal.Reset();
                lock (_barLock)
                {
                    for (int b = 0; b < NUM_BARS; b++) _smoothBars[b] = 0;
                    _peak = 0;
                }
            }
            else
            {
                _activeSignal.Set();
            }
        }

        public void Stop()
        {
            _stop = true;
            _activeSignal.Set();
        }

        public void CopyBars(double[] dest, out double peak)
        {
            lock (_barLock)
            {
                int n = Math.Min(dest.Length, NUM_BARS);
                for (int i = 0; i < n; i++) dest[i] = _smoothBars[i];
                peak = _peak;
            }
        }

        private void CaptureLoop()
        {
            while (!_stop)
            {
                // True pause: release all WASAPI resources and sleep with 0% CPU until resumed
                if (_paused)
                {
                    try { _activeSignal.Wait(500); } catch { }
                    continue;
                }

                IMMDevice dev = null;
                IAudioClient client = null;
                IAudioCaptureClient capture = null;
                IntPtr pFormat = IntPtr.Zero;

                try
                {
                    IMMDeviceEnumerator enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
                    int hr = enumerator.GetDefaultAudioEndpoint(0, 1, out dev);
                    Marshal.ReleaseComObject(enumerator);
                    if (hr != 0 || dev == null) { Thread.Sleep(1200); continue; }

                    Guid iidClient = IID_IAudioClient;
                    object objClient;
                    if (dev.Activate(ref iidClient, 23, IntPtr.Zero, out objClient) != 0 || objClient == null)
                    { Thread.Sleep(1200); continue; }
                    client = (IAudioClient)objClient;

                    if (client.GetMixFormat(out pFormat) != 0 || pFormat == IntPtr.Zero)
                    { Thread.Sleep(1200); continue; }

                    WAVEFORMATEX fmt = (WAVEFORMATEX)Marshal.PtrToStructure(pFormat, typeof(WAVEFORMATEX));
                    int channels = Math.Max(1, (int)fmt.nChannels);
                    int bits = (int)fmt.wBitsPerSample;
                    bool isFloat = (fmt.wFormatTag == 3) || (fmt.wFormatTag == 0xFFFE && bits == 32);

                    hr = client.Initialize(0, 0x00020000, 1000000, 0, pFormat, IntPtr.Zero);
                    if (hr != 0) { Thread.Sleep(1200); continue; }

                    Guid iidCap = IID_IAudioCaptureClient;
                    object objCap;
                    if (client.GetService(ref iidCap, out objCap) != 0 || objCap == null)
                    { Thread.Sleep(1200); continue; }
                    capture = (IAudioCaptureClient)objCap;

                    if (client.Start() != 0) { Thread.Sleep(1200); continue; }

                    int bytesPerFrame = fmt.nBlockAlign;
                    byte[] rawBuf = new byte[65536];

                    while (!_stop && !_paused)
                    {
                        uint packetLen = 0;
                        if (capture.GetNextPacketSize(out packetLen) != 0) break;

                        bool gotSamples = false;
                        double framePeak = 0.0;

                        while (packetLen > 0)
                        {
                            IntPtr pData;
                            uint numFrames, flags;
                            ulong devPos, qpcPos;
                            if (capture.GetBuffer(out pData, out numFrames, out flags, out devPos, out qpcPos) != 0) break;

                            int byteCount = (int)(numFrames * bytesPerFrame);
                            bool silent = (flags & 0x2) != 0;

                            if (!silent && byteCount > 0 && pData != IntPtr.Zero)
                            {
                                if (byteCount > rawBuf.Length) rawBuf = new byte[byteCount];
                                Marshal.Copy(pData, rawBuf, 0, byteCount);

                                for (int f = 0; f < numFrames; f++)
                                {
                                    int offset = f * bytesPerFrame;
                                    double mono = 0.0;
                                    if (isFloat && bits == 32)
                                    {
                                        for (int c = 0; c < channels; c++)
                                            mono += BitConverter.ToSingle(rawBuf, offset + c * 4);
                                        mono /= channels;
                                    }
                                    else if (bits == 16)
                                    {
                                        for (int c = 0; c < channels; c++)
                                            mono += BitConverter.ToInt16(rawBuf, offset + c * 2) / 32768.0;
                                        mono /= channels;
                                    }
                                    double absVal = Math.Abs(mono);
                                    if (absVal > framePeak) framePeak = absVal;
                                    _ring[_ringPos] = mono;
                                    _ringPos = (_ringPos + 1) % FFT_SIZE;
                                }
                                gotSamples = true;
                            }

                            capture.ReleaseBuffer(numFrames);
                            if (capture.GetNextPacketSize(out packetLen) != 0) break;
                        }

                        if (!gotSamples)
                        {
                            lock (_barLock)
                            {
                                for (int b = 0; b < NUM_BARS; b++)
                                {
                                    _smoothBars[b] *= 0.72;
                                    if (_smoothBars[b] < 0.005) _smoothBars[b] = 0;
                                }
                                _peak *= 0.7;
                            }
                            Thread.Sleep(35);
                        }
                        else
                        {
                            ComputeBars(framePeak);
                            Thread.Sleep(22);
                        }
                    }
                }
                catch (Exception ex)
                {
                    AppLogger.Error("SpectrumService", ex, 60);
                    Thread.Sleep(1200);
                }
                finally
                {
                    if (client != null) { try { client.Stop(); } catch { } Marshal.ReleaseComObject(client); }
                    if (capture != null) Marshal.ReleaseComObject(capture);
                    if (pFormat != IntPtr.Zero) Marshal.FreeCoTaskMem(pFormat);
                    if (dev != null) Marshal.ReleaseComObject(dev);
                }
            }
        }

        private void ComputeBars(double framePeak)
        {
            double[] re = new double[FFT_SIZE];
            double[] im = new double[FFT_SIZE];
            for (int i = 0; i < FFT_SIZE; i++)
            {
                int idx = (_ringPos + i) % FFT_SIZE;
                re[i] = _ring[idx] * _hann[i];
            }

            int n = FFT_SIZE;
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i < j)
                {
                    double tr = re[i]; re[i] = re[j]; re[j] = tr;
                    double ti = im[i]; im[i] = im[j]; im[j] = ti;
                }
            }

            for (int len = 2; len <= n; len <<= 1)
            {
                double ang = -2.0 * Math.PI / len;
                double wlenR = Math.Cos(ang);
                double wlenI = Math.Sin(ang);
                for (int i = 0; i < n; i += len)
                {
                    double wR = 1.0, wI = 0.0;
                    int half = len >> 1;
                    for (int j = 0; j < half; j++)
                    {
                        double uR = re[i + j], uI = im[i + j];
                        double vR = re[i + j + half] * wR - im[i + j + half] * wI;
                        double vI = re[i + j + half] * wI + im[i + j + half] * wR;
                        re[i + j] = uR + vR;
                        im[i + j] = uI + vI;
                        re[i + j + half] = uR - vR;
                        im[i + j + half] = uI - vI;
                        double nextWR = wR * wlenR - wI * wlenI;
                        wI = wR * wlenI + wI * wlenR;
                        wR = nextWR;
                    }
                }
            }

            int halfN = FFT_SIZE / 2;
            lock (_barLock)
            {
                for (int b = 0; b < NUM_BARS; b++)
                {
                    int startBin = (int)Math.Floor(Math.Pow(halfN - 1, (double)b / NUM_BARS));
                    int endBin = (int)Math.Ceiling(Math.Pow(halfN - 1, (double)(b + 1) / NUM_BARS));
                    if (startBin < 1) startBin = 1;
                    if (endBin <= startBin) endBin = startBin + 1;
                    if (endBin > halfN) endBin = halfN;

                    double sum = 0.0;
                    int count = 0;
                    for (int k = startBin; k < endBin; k++)
                    {
                        sum += Math.Sqrt(re[k] * re[k] + im[k] * im[k]) / (FFT_SIZE * 0.25);
                        count++;
                    }
                    double avg = count > 0 ? sum / count : 0.0;
                    double tilt = 0.75 + (b / (double)NUM_BARS) * 1.45;
                    double val = Math.Log10(1.0 + avg * 18.0 * tilt) / 1.35;
                    if (val > 1.0) val = 1.0;
                    if (val < 0.0) val = 0.0;

                    if (val > _smoothBars[b])
                        _smoothBars[b] = _smoothBars[b] * 0.35 + val * 0.65;
                    else
                        _smoothBars[b] = _smoothBars[b] * 0.76 + val * 0.24;
                }
                _peak = Math.Min(1.0, framePeak);
            }
        }
    }
}
