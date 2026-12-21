using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

static class Hardware
{
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_List_SizeW(out int size, string filter, int flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_ListW(string filter, [Out] char[] list, int size, int flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out uint dev, string id, int flags);
    [DllImport("cfgmgr32.dll")] static extern int CM_Get_DevNode_Status(out uint state, out uint problem, uint dev, int flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_Interface_ListW(ref Guid cls, string id, [Out] char[] list, int size, int flags);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern SafeFileHandle CreateFileW(string path, uint access, int share, IntPtr sa, int creation, int attrs, IntPtr template);
    [DllImport("kernel32.dll")] static extern bool DeviceIoControl(SafeFileHandle h, uint code, IntPtr input, uint len, [Out] byte[] buffer, int size, out int returned, IntPtr overlap);
    static readonly string[] Versions = { "1.0b", "1.1", "1.2", "2.0", "2.1", "3.0", "4.0", "4.1", "4.2", "5.0", "5.1", "5.2", "5.3", "5.4", "6.0", "6.1", "6.2" };
    internal record Adapter(string id, string kind, string name, string version, string protocol, string driver, string port, bool active, uint problem);
    static (string version, string protocol) Protocol(string id)
    {
        var cls = new Guid("0850302a-b344-4fda-9be9-90576b8d46f0");
        var paths = new char[4096];
        if (CM_Get_Device_Interface_ListW(ref cls, id, paths, paths.Length, 0) != 0) return ("", "");
        foreach (var path in new string(paths).Split('\0', StringSplitOptions.RemoveEmptyEntries))
        {
            using var h = CreateFileW(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            var info = new byte[292];
            if (h.IsInvalid || !DeviceIoControl(h, 0x410000, IntPtr.Zero, 0, info, info.Length, out int n, IntPtr.Zero) || n != 292) continue;
            return (info[291] < Versions.Length ? "Bluetooth " + Versions[info[291]] : "Bluetooth",
                $"HCI {info[278]}.{BitConverter.ToUInt16(info, 276)}   ·   LMP {info[291]}.{BitConverter.ToUInt16(info, 289)}");
        }
        return ("", "");
    }
    internal static Adapter[] Read()
    {
        const int present = 0x100;
        if (CM_Get_Device_ID_List_SizeW(out int size, null, present) != 0) throw new InvalidOperationException();
        var buffer = new char[size + 2048];
        if (CM_Get_Device_ID_ListW(null, buffer, buffer.Length, present) != 0) throw new InvalidOperationException();
        var result = new List<Adapter>();
        foreach (string id in new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries))
        {
            var bus = id.Split('\\')[0].ToUpperInvariant();
            if (bus is not ("USB" or "PCI" or "ACPI" or "SD" or "UART")) continue;
            try
            {
                using var node = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\" + id);
                if (node == null) continue;
                var cls = node.GetValue("ClassGUID")?.ToString()?.ToLowerInvariant();
                bool bt = cls == "{e0cbf06c-cd8b-4647-bb8a-263b43f0f974}" || string.Equals(node.GetValue("Service") as string, "BTHUSB", StringComparison.OrdinalIgnoreCase);
                bool net = cls == "{4d36e972-e325-11ce-bfc1-08002be10318}";
                if (!bt && !net && (bus != "USB" || cls != null)) continue;
                if (CM_Locate_DevNodeW(out var dev, id, 0) != 0 || CM_Get_DevNode_Status(out var state, out var problem, dev, 0) != 0) continue;
                string key = node.GetValue("Driver") as string;
                using var sw = key == null ? null : Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\" + key);
                if (net && sw?.GetValue("*IfType")?.ToString() != "71" && sw?.GetValue("*PhysicalMediaType")?.ToString() is not ("9" or "1")) continue;
                if (!bt && !net && problem == 0) continue;
                string name = node.GetValue("FriendlyName") as string ?? sw?.GetValue("DriverDesc") as string ?? (node.GetValue("DeviceDesc") as string)?.Split(';').Last() ?? bus;
                var (version, protocol) = bt ? Protocol(id) : ("", "");
                result.Add(new(id, bt ? "Bluetooth" : net ? "Wi-Fi" : "USB", name, version, protocol, sw?.GetValue("DriverVersion") as string ?? "—",
                    node.GetValue("LocationInformation") as string ?? "", (state & 8) != 0, problem));
            }
            catch (UnauthorizedAccessException) { }
        }
        return result.OrderBy(x => x.kind == "Bluetooth" ? 0 : x.kind == "Wi-Fi" ? 1 : 2).ThenBy(x => x.id).ToArray();
    }
}
public partial class Aura
{
    bool scanning;
    Hardware.Adapter[] adapters;
    readonly HashSet<string> arrivals = new(StringComparer.OrdinalIgnoreCase);
    async void LoadRadio(bool force = true)
    {
        if (scanning) return;
        scanning = true;
        try
        {
            var list = await System.Threading.Tasks.Task.Run(Hardware.Read);
            if (!force && adapters != null && list.SequenceEqual(adapters)) return;
            if (adapters != null)
            {
                arrivals.RemoveWhere(id => !list.Any(a => a.id == id));
                foreach (var a in list) if (!adapters.Any(old => old.id == a.id)) arrivals.Add(a.id);
            }
            adapters = list;
            var bt = list.Where(a => a.kind == "Bluetooth").ToArray();
            string counts = $"Bluetooth  {bt.Length}     ·     Wi-Fi  {list.Count(a => a.kind == "Wi-Fi")}";
            MiniAdapter.Text = counts + (arrivals.Count > 0 ? "   +" : "");
            AdapterVersion.Text = counts;
            AdapterList.Children.Clear();
            foreach (var a in list)
            {
                var block = new StackPanel();
                void Row(string text, int size = 13, bool accent = false)
                {
                    var line = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = size, Margin = new Thickness(0, 2, 0, 2), FontWeight = size > 14 ? FontWeights.SemiBold : FontWeights.Normal };
                    line.SetResourceReference(TextBlock.ForegroundProperty, accent ? "ZFFD739" : size > 14 ? "ZF8F8F8" : "ZB8B8BE");
                    block.Children.Add(line);
                }
                var tokens = a.id.Split('\\');
                string state = a.problem != 0 ? "Code " + a.problem : a.active ? T("已启动") : T("未启动");
                Row((arrivals.Contains(a.id) ? T("新设备") + "   ·   " : "") + (a.version == "" ? a.kind : a.version) + "   ·   " + state, 13, true);
                Row(a.name, 16);
                Row(tokens[0] + "   ·   " + tokens[1].Replace("&", "   ").Split("   SUBSYS")[0] + "   ·   " + a.driver);
                if (a.protocol != "") Row(a.protocol);
                if (list.Count(x => x.name == a.name) > 1) Row(a.port != "" ? a.port : tokens.Last());
                var card = new Border { Child = block, CornerRadius = new CornerRadius(14), Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(16, 10, 16, 10), ToolTip = a.id + "  " + a.port };
                card.SetResourceReference(Border.BackgroundProperty, "Z151517");
                AdapterList.Children.Add(card);
            }
            if (list.Length == 0) AdapterVersion.Text = T("未识别适配器");
        }
        catch { AdapterVersion.Text = MiniAdapter.Text = T("读取失败，请刷新"); }
        finally { scanning = false; }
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
