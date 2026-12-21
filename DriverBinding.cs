using System;
using System.Runtime.InteropServices;
using System.ComponentModel;
using System.Linq;
using Microsoft.Win32;
internal static class DriverBinding
{
    // Restrict the helper to one paired classic audio sink and two inbox/store providers.
    static string Instance(string address)
    {
        if (address.Length != 16 || !address.StartsWith("0000") || !address.All(Uri.IsHexDigit)) throw new ArgumentException();
        using var tree = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\BTHENUM");
        string found = null;
        foreach (string group in tree.GetSubKeyNames().Where(s => s.StartsWith("{0000110b-", StringComparison.OrdinalIgnoreCase)))
        {
            using var g = tree.OpenSubKey(group);
            foreach (string child in g.GetSubKeyNames())
            {
                if (!child.Split('&').Last().Split('_')[0].Equals(address.Substring(4), StringComparison.OrdinalIgnoreCase)) continue;
                using var node = g.OpenSubKey(child);
                if (found != null || AudioBackend.Resolve(node?.GetValue("Service") as string) == Backend.Unknown) throw new InvalidOperationException();
                found = @"BTHENUM\" + group + @"\" + child;
            }
        }
        return found ?? throw new InvalidOperationException();
    }
    public static int Apply(string address, string target)
    {
        try
        {
            if (target != "Windows" && target != "Alternative") return 1;
            return Run(address, target) == "reboot" ? 3010 : 0;
        }
        catch { return 1; }
    }

    [StructLayout(LayoutKind.Sequential)] struct Device { public int size; public Guid cls; public uint dev; public IntPtr reserved; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Driver
    {
        public int size, type; public IntPtr reserved;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string description;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string manufacturer;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string provider;
        public System.Runtime.InteropServices.ComTypes.FILETIME date; public ulong version;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Detail
    {
        public int size; public System.Runtime.InteropServices.ComTypes.FILETIME date; public uint offset, len; public IntPtr reserved;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string section;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string inf;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string desc;
        public ushort id;
    }
    [DllImport("setupapi.dll", SetLastError = true)] static extern IntPtr SetupDiCreateDeviceInfoList(IntPtr c, IntPtr w);
    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool SetupDiOpenDeviceInfo(IntPtr h, string id, IntPtr w, int flags, ref Device d);
    [DllImport("setupapi.dll", SetLastError = true)] static extern bool SetupDiBuildDriverInfoList(IntPtr h, ref Device d, int type);
    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool SetupDiEnumDriverInfo(IntPtr h, ref Device d, int type, int i, ref Driver r);
    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool SetupDiGetDriverInfoDetail(IntPtr h, ref Device d, ref Driver r, IntPtr b, int size, out int needed);
    [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr h);
    [DllImport("newdev.dll", SetLastError = true)] static extern bool DiInstallDevice(IntPtr w, IntPtr h, ref Device d, ref Driver r, int flags, out bool reboot);
    static void Check(bool ok) { if (!ok) throw new Win32Exception(Marshal.GetLastWin32Error()); }
    internal static string Run(string address, string mode)
    {
        if (mode != "Check" && mode != "Windows" && mode != "Alternative") throw new ArgumentException();
        string id = Instance(address);
        IntPtr h = SetupDiCreateDeviceInfoList(IntPtr.Zero, IntPtr.Zero);
        Check(h != new IntPtr(-1));
        IntPtr b = Marshal.AllocHGlobal(65536);
        try
        {
            Device d = new Device(); d.size = Marshal.SizeOf(d);
            Check(SetupDiOpenDeviceInfo(h, id, IntPtr.Zero, 0, ref d)); Check(SetupDiBuildDriverInfoList(h, ref d, 2));
            Driver r = new Driver(); r.size = Marshal.SizeOf(r);
            string names = "";
            for (int i = 0; SetupDiEnumDriverInfo(h, ref d, 2, i, ref r); i++)
            {
                Marshal.WriteInt32(b, Marshal.SizeOf(typeof(Detail))); int needed;
                Check(SetupDiGetDriverInfoDetail(h, ref d, ref r, b, 65536, out needed));
                string inf = System.IO.Path.GetFileName(((Detail)Marshal.PtrToStructure(b, typeof(Detail))).inf).ToLowerInvariant();
                string option = inf == "microsoft_bluetooth_a2dp_src.inf" && r.provider == "Microsoft" ? "Windows" :
                   inf.StartsWith("oem") && inf.EndsWith(".inf") && r.provider == "Luculent Systems, LLC" ? "Alternative" : null;
                if (option == null) continue;
                names += option + ";";
                if (mode == option)
                {
                    bool reboot; Check(DiInstallDevice(IntPtr.Zero, h, ref d, ref r, 0, out reboot)); return reboot ? "reboot" : "applied";
                }
            }
            if (mode != "Check") throw new Exception("No matching package"); return names;
        }
        finally { Marshal.FreeHGlobal(b); SetupDiDestroyDeviceInfoList(h); }
    }
}
