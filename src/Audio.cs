using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace Rimlight
{
    // The fast envelope follows kicks. The slow one adapts the response to the mix.
    internal sealed class Meter
    {
        double low, floor = 0.025, peak;
        internal double Update(double rms, double bass, double seconds)
        {
            double energy = rms * .45 + bass * .85;
            floor += (Math.Max(.009, energy) - floor) * (1 - Math.Exp(-seconds / 1.6));
            double pulse = Math.Max(0, (energy / floor - 1.04) * .95);
            double target = Math.Min(1, pulse + .42 * energy / (floor + .018));
            peak = Math.Max(target, peak * Math.Exp(-seconds / .17));
            return peak;
        }

        internal unsafe double Analyze(IntPtr data, int frames, int channels, int bits, bool floating, int rate)
        {
            double power = 0, bass = 0;
            double k = 1 - Math.Exp(-2 * Math.PI * 155 / rate);
            byte* p = (byte*)data;
            for (int i = 0; i < frames; ++i)
            {
                double mono = 0;
                for (int c = 0; c < channels; c++, p += bits / 8)
                {
                    double v = floating ? *(float*)p :
                        bits == 16 ? *(short*)p / 32768.0 :
                        bits == 24 ? ((p[0] << 8) | (p[1] << 16) | (p[2] << 24)) / 2147483648.0 :
                        *(int*)p / 2147483648.0;
                    mono += v;
                    power += v * v;
                }
                low += k * (mono / channels - low);
                bass += low * low;
            }
            return Update(Math.Sqrt(power / (frames * channels)), Math.Sqrt(bass / frames), (double)frames / rate);
        }
    }

    internal sealed class Loopback : IDisposable
    {
        internal volatile bool Connected, Saver;
        readonly ManualResetEvent enabledSignal=new ManualResetEvent(false);
        internal bool Enabled
        {
            get { return enabledSignal.WaitOne(0); }
            set { if(value!=Enabled) { if(value) enabledSignal.Set(); else enabledSignal.Reset(); } }
        }
        internal volatile float Level;
        internal volatile string Error;
        readonly ManualResetEvent stop = new ManualResetEvent(false);
        readonly Thread worker;

        internal Loopback()
        {
            worker = new Thread(Run) { IsBackground = true, Name = "Output meter" };
            worker.SetApartmentState(ApartmentState.MTA);
            worker.Start();
        }

        void Run()
        {
            var signals=new WaitHandle[]{stop,enabledSignal};
            while(WaitHandle.WaitAny(signals)==1)
            {
                try { Listen(); }
                catch (Exception ex) { Error = ex.Message; stop.WaitOne(1800); }
            }
        }

        static void Release(object value)
        {
            if (value != null) Marshal.ReleaseComObject(value);
        }

        void Listen()
        {
            IDevices devices = null;
            IDevice output = null;
            IAudio client = null;
            ICapture packets = null;
            IntPtr format = IntPtr.Zero;
            bool started = false;
            try
            {
                devices = (IDevices)new DeviceEnumerator();
                devices.Default(0, 0, out output);
                string id;
                output.Id(out id);
                Guid iid = typeof(IAudio).GUID;
                object service;
                output.Activate(ref iid, 23, IntPtr.Zero, out service);
                client = (IAudio)service;
                client.MixFormat(out format);
                int type = (ushort)Marshal.ReadInt16(format);
                int channels = Marshal.ReadInt16(format, 2);
                int rate = Marshal.ReadInt32(format, 4);
                int bits = Marshal.ReadInt16(format, 14);
                if (type == 65534 && Marshal.ReadInt16(format, 16) >= 22)
                    type = Marshal.ReadInt32(format, 24);
                if (!((type == 3 && bits == 32) || (type == 1 && (bits == 16 || bits == 24 || bits == 32)))
                    || channels < 1 || rate < 1 || Marshal.ReadInt16(format, 12) != channels * bits / 8)
                    throw new NotSupportedException("Unsupported output format");
                // Shared-mode WASAPI loopback on the default rendering endpoint.
                client.Initialize(0, 0x20000, 1000000, 0, format, IntPtr.Zero);
                iid = typeof(ICapture).GUID;
                client.Service(ref iid, out service);
                packets = (ICapture)service;
                client.Start();
                started = Connected = true;
                Error = null;
                var meter = new Meter();
                var check = System.Diagnostics.Stopwatch.StartNew();
                int wait=20;
                while (Enabled && !stop.WaitOne(wait))
                {
                    int frames, flags;
                    packets.Next(out frames);
                    if (frames == 0) Level = (float)meter.Update(0, 0, wait*.001);
                    wait=Level<.01 ? 44 : Saver ? 32 : 18;
                    while (frames > 0)
                    {
                        IntPtr data;
                        packets.Buffer(out data, out frames, out flags, IntPtr.Zero, IntPtr.Zero);
                        try
                        {
                            if (frames > 0)
                                Level = (float)(((flags & 2) != 0 || data == IntPtr.Zero)
                                    ? meter.Update(0, 0, (double)frames / rate)
                                    : meter.Analyze(data, frames, channels, bits, type == 3, rate));
                        }
                        finally { packets.Release(frames); }
                        packets.Next(out frames);
                    }
                    if (check.ElapsedMilliseconds < 2000) continue;
                    check.Restart();
                    IDevice current = null;
                    try
                    {
                        devices.Default(0, 0, out current);
                        string now;
                        current.Id(out now);
                        if (now != id) break;
                    }
                    finally { Release(current); }
                }
            }
            finally
            {
                Connected = false;
                Level = 0;
                if (started) client.Stop();
                Marshal.FreeCoTaskMem(format);
                Release(packets); Release(client); Release(output); Release(devices);
            }
        }

        public void Dispose()
        {
            stop.Set();
            if (worker.Join(1200)) { stop.Dispose(); enabledSignal.Dispose(); }
        }

        // COM members must follow the native vtable order, including unused slots.
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        class DeviceEnumerator {}
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDevices
        {
            void Enumerate();
            void Default(int flow, int role, out IDevice device);
        }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDevice
        {
            void Activate(ref Guid iid, int context, IntPtr args, [MarshalAs(UnmanagedType.IUnknown)] out object obj);
            void Store();
            void Id([MarshalAs(UnmanagedType.LPWStr)] out string id);
        }
        [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudio
        {
            void Initialize(int mode, int flags, long duration, long period, IntPtr format, IntPtr session);
            void Size(); void Latency(); void Padding(); void Supported();
            void MixFormat(out IntPtr format);
            void Period();
            void Start();
            [PreserveSig] int Stop();
            void Reset(); void Handle();
            void Service(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object obj);
        }
        [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ICapture
        {
            void Buffer(out IntPtr data, out int frames, out int flags, IntPtr position, IntPtr time);
            void Release(int frames);
            void Next(out int frames);
        }
    }
}
