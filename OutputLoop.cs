using System;
using System.Runtime.InteropServices;
using BluetoothAudioSwitch.Interop;

namespace EZVisual;

[ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IClient
{
    void Initialize(int mode, uint flags, long duration, long periodicity, IntPtr format, IntPtr session);
    void GetBufferSize(out uint frames);
    void GetStreamLatency(out long latency);
    void GetCurrentPadding(out uint padding);
    void IsFormatSupported(int mode, IntPtr format, out IntPtr closest);
    void GetMixFormat(out IntPtr format);
    void GetDevicePeriod(out long d, out long m);
    void Start();
    void Stop();
    void Reset();
    void SetEventHandle(IntPtr h);
    void GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object service);
}
[ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ILoop
{
    void GetBuffer(out IntPtr data, out uint frames, out uint flags, IntPtr devicePos, IntPtr qpc);
    void ReleaseBuffer(uint frames);
    void GetNextPacketSize(out uint frames);
}
sealed class OutputLoop : IDisposable
{
    IClient client; ILoop loop; int channels;
    internal int SampleRate;
    float[] temp = Array.Empty<float>();
    internal OutputLoop(string key)
    {
        try
        {
            var audio = AudioLink.Audio();
            var endpoint = AudioLink.Find(key).endpoint;
            IMMDevice device;
            if (endpoint != null) audio.GetDevice(endpoint, out device);
            else audio.GetDefaultAudioEndpoint(EDataFlow.Render, 1, out device);
            var iid = typeof(IClient).GUID;
            device.Activate(ref iid, ComIds.ClsCtxAll, IntPtr.Zero, out var result);
            client = (IClient)result;
            client.GetMixFormat(out var fmt);
            try
            {
                channels = Marshal.ReadInt16(fmt, 2); SampleRate = Marshal.ReadInt32(fmt, 4);
                var tag = (ushort)Marshal.ReadInt16(fmt);
                if (channels < 1 || channels > 32 || Marshal.ReadInt16(fmt, 14) != 32 ||
                    !(tag == 3 || (tag == 65534 && Marshal.ReadInt32(fmt, 24) == 3))) throw new NotSupportedException();
                client.Initialize(0, 0x20000, 2000000, 0, fmt, IntPtr.Zero);
            }
            finally { Marshal.FreeCoTaskMem(fmt); }
            var loopId = typeof(ILoop).GUID; client.GetService(ref loopId, out var service);
            loop = (ILoop)service; client.Start();
        }
        catch { Dispose(); throw; }
    }
    internal void Poll(Action<float> accept)
    {
        for (int n = 0; n < 30; n++)
        {
            loop.GetNextPacketSize(out var count); if (count == 0) break;
            loop.GetBuffer(out var ptr, out var frames, out var flags, IntPtr.Zero, IntPtr.Zero);
            try
            {
                if ((flags & 2) != 0 || ptr == IntPtr.Zero) continue;
                int length = checked((int)frames * channels);
                if (temp.Length < length) temp = new float[length];
                Marshal.Copy(ptr, temp, 0, length);
                for (int i = 0; i < length; i += channels) accept(channels == 1 ? temp[i] : (temp[i] + temp[i + 1]) * .5f);
            }
            finally { loop.ReleaseBuffer(frames); }
        }
    }
    public void Dispose()
    {
        try { client?.Stop(); } catch { }
        if (loop != null) Marshal.ReleaseComObject(loop);
        if (client != null) Marshal.ReleaseComObject(client);
        client = null; loop = null; Array.Clear(temp);
    }
}
