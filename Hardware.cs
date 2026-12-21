using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
static class Hardware
{
    [DllImport("BluetoothAPIs.dll")] static extern IntPtr BluetoothFindFirstRadio(ref int p, out IntPtr h);
    [DllImport("BluetoothAPIs.dll")] static extern bool BluetoothFindNextRadio(IntPtr f, out IntPtr h);
    [DllImport("BluetoothAPIs.dll")] static extern bool BluetoothFindRadioClose(IntPtr f);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll")] static extern bool DeviceIoControl(IntPtr h, uint code, IntPtr input, uint len, [Out] byte[] buffer, int size, out int returned, IntPtr overlap);
    internal static readonly string[] Versions = { "1.0b", "1.1", "1.2", "2.0", "2.1", "3.0", "4.0", "4.1", "4.2", "5.0", "5.1", "5.2", "5.3", "5.4", "6.0", "6.1", "6.2" };
    internal static (string name, string version, string driver, string protocol) Read()
    {
        string name = "", version = "—", driver = "—", protocol = "—";
        try
        {
            var radios = new List<byte[]>();
            int size = 4; var f = BluetoothFindFirstRadio(ref size, out var h);
            if (f != IntPtr.Zero)
            {
                try
                {
                    do
                    {
                        try
                        {
                            // BTH_LOCAL_RADIO_INFO packed to 1 byte: 272 bytes device info,
                            // 4 flags, 2 HCI revision, 1 HCI version, 13 BTH_RADIO_INFO.
                            var info = new byte[292];
                            if (DeviceIoControl(h, 0x410000, IntPtr.Zero, 0, info, info.Length, out int n, IntPtr.Zero) && n == 292) radios.Add(info);
                        }
                        finally { CloseHandle(h); }
                    } while (BluetoothFindNextRadio(f, out h));
                }
                finally { BluetoothFindRadioClose(f); }
            }
            if (radios.Count > 0)
            {
                version = string.Join(" / ", radios.Select(x => x[291] < Versions.Length ? "Bluetooth " + Versions[x[291]] : "LMP " + x[291]));
                protocol = string.Join("   /   ", radios.Select(x => $"HCI {x[278]}.{BitConverter.ToUInt16(x, 276)}    ·    LMP {x[291]}.{BitConverter.ToUInt16(x, 289)}"));
            }
            using var usb = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\BTHUSB\Enum");
            if (radios.Count == 1 && usb?.GetValue("Count") is int count && count == 1)
            {
                using var device = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\" + usb.GetValue("0"));
                name = (device?.GetValue("FriendlyName") as string) ?? (device?.GetValue("DeviceDesc") as string)?.Split(';').Last() ?? "";
                using var software = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\" + device?.GetValue("Driver"));
                driver = software?.GetValue("DriverVersion") as string ?? "—";
            }
        }
        catch { }
        return (name, version, driver, protocol);
    }
}
public partial class Aura
{
    void LoadRadio()
    {
        var h = Hardware.Read();
        AdapterName.Text = h.name == "" ? T("未识别适配器") : h.name;
        AdapterVersion.Text = MiniAdapter.Text = h.version == "—" ? T("蓝牙硬件") : h.version;
        AdapterDriver.Text = h.driver; AdapterProtocol.Text = h.protocol;
    }
    void RadioDetails(object s, RoutedEventArgs e)
    {
        LoadRadio(); RadioInfo.Visibility = Visibility.Visible;
        SinkName.Text = TitleText.Text;
        SinkFormats.Text = string.IsNullOrEmpty(Supported.Text) ? T("未报告编码能力") : Supported.Text;
        LiveFormat.Text = Codec.Text + "    " + Rate.Text;
    }
    void CloseRadio(object s, RoutedEventArgs e) => RadioInfo.Visibility = Visibility.Collapsed;
}
