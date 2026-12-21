using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

internal static class Radio
{
    [StructLayout(LayoutKind.Sequential)]
    struct Search { public int size, authenticated, remembered, unknown, connected, inquiry; public byte timeout; public IntPtr radio; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Info
    {
        public int size;
        public ulong address;
        public uint deviceClass;
        public int connected, remembered, authenticated;
        public long seen1, seen2, used1, used2;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)] public string label;
    }
    [DllImport("BluetoothAPIs.dll")] static extern IntPtr BluetoothFindFirstDevice(ref Search s, ref Info info);
    [DllImport("BluetoothAPIs.dll")] static extern bool BluetoothFindNextDevice(IntPtr h, ref Info info);
    [DllImport("BluetoothAPIs.dll")] static extern bool BluetoothFindDeviceClose(IntPtr h);
    internal static Dictionary<string, (bool connected, int type)> Scan()
    {
        Dictionary<string, (bool, int)> found = new();
        var s = new Search { size = Marshal.SizeOf<Search>(), authenticated = 1, remembered = 1, connected = 1 };
        var i = new Info { size = Marshal.SizeOf<Info>() };
        var h = BluetoothFindFirstDevice(ref s, ref i);
        if (h == IntPtr.Zero) return found;
        try
        {
            do { found[i.address.ToString("x16")] = (i.connected != 0, (int)(i.deviceClass >> 2) & 63); }
            while (BluetoothFindNextDevice(h, ref i));
        }
        finally { BluetoothFindDeviceClose(h); }
        return found;
    }
}
