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
    internal record Adapter(string id, string kind, string name, string version, string protocol, string driver, string port, bool active, uint problem, bool manage);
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
                bool manage = bus == "USB" && cls == "{e0cbf06c-cd8b-4647-bb8a-263b43f0f974}" && string.Equals(node.GetValue("Service") as string, "BTHUSB", StringComparison.OrdinalIgnoreCase);
                if (!bt) continue;
                if (CM_Locate_DevNodeW(out var dev, id, 0) != 0 || CM_Get_DevNode_Status(out var state, out var problem, dev, 0) != 0) continue;
                string key = node.GetValue("Driver") as string;
                using var sw = key == null ? null : Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\" + key);
                string name = node.GetValue("FriendlyName") as string ?? sw?.GetValue("DriverDesc") as string ?? (node.GetValue("DeviceDesc") as string)?.Split(';').Last() ?? bus;
                var (version, protocol) = Protocol(id);
                result.Add(new(id, "Bluetooth", name, version, protocol, sw?.GetValue("DriverVersion") as string ?? "—",
                    node.GetValue("LocationInformation") as string ?? "", (state & 8) != 0, problem, manage));
            }
            catch (UnauthorizedAccessException) { }
        }
        return result.OrderBy(x => x.id).ToArray();
    }
}
public partial class Aura
{
    bool scanning, switchingRadio;
    string selectedRadio;
    Hardware.Adapter[] adapters;
    readonly HashSet<string> arrivals = new(StringComparer.OrdinalIgnoreCase);
    async void LoadRadio(bool force = true)
    {
        if (scanning || switchingRadio) return;
        scanning = true;
        try
        {
            var list = await System.Threading.Tasks.Task.Run(Hardware.Read);
            if (switchingRadio) return;
            if (!force && adapters != null && list.SequenceEqual(adapters)) return;
            if (adapters != null)
            {
                arrivals.RemoveWhere(id => !list.Any(a => a.id == id));
                foreach (var a in list) if (!adapters.Any(old => old.id == a.id)) arrivals.Add(a.id);
            }
            adapters = list;
            RenderAdapters(list);
        }
        catch { AdapterVersion.Text = MiniAdapter.Text = T("读取失败，请刷新"); }
        finally { scanning = false; }
    }
    void RenderAdapters(Hardware.Adapter[] list)
    {
        var active = list.FirstOrDefault(RadioSwitch.Ready);
        if (!list.Any(a => a.id == selectedRadio)) selectedRadio = (active ?? list.FirstOrDefault())?.id;
        string counts = "Bluetooth   ×   " + list.Length;
        MiniAdapter.Text = (list.Length == 1 && active != null ? active.version : counts) + (arrivals.Count > 0 ? "   +" : "");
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
            string state = RadioSwitch.Ready(a) ? T("使用中") : a.problem == 22 ? T("已禁用") : a.problem != 0 ? "Code " + a.problem : a.active ? T("已启动") : T("未启动");
            Row((arrivals.Contains(a.id) ? T("新设备") + "   ·   " : "") + (a.version == "" ? a.kind : a.version) + "   ·   " + state, 13, true);
            Row(a.name, 16);
            if (list.Count(x => x.name == a.name) > 1) Row(a.port != "" ? a.port : tokens.Last());
            if (selectedRadio == a.id)
            {
                Row(tokens[0] + "   ·   " + tokens[1].Replace("&", "   "));
                Row(T("适配器驱动版本") + "   " + a.driver);
                if (a.protocol != "") Row(a.protocol);
            }
            var card = new Button { Content = block, HorizontalContentAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(16, 10, 16, 10), ToolTip = a.id + "  " + a.port };
            card.SetResourceReference(BackgroundProperty, selectedRadio == a.id ? "Z303034" : "Z151517");
            card.Click += (_, _) => { selectedRadio = a.id; RadioStatus.Text = ""; RenderAdapters(list); };
            AdapterList.Children.Add(card);
        }
        if (list.Length == 0) AdapterVersion.Text = T("未识别适配器");
        var target = list.FirstOrDefault(a => a.id == selectedRadio);
        RadioApply.Visibility = RadioSwitch.Allowed(target) && !target.active && (active == null || active.manage) && !list.Any(a => a.active && a != active) ? Visibility.Visible : Visibility.Collapsed;
        RadioApply.Content = T(active == null ? "启用此适配器" : "切换到此适配器");
    }
    async void ChangeRadio(object sender, RoutedEventArgs args)
    {
        if (switchingRadio || adapters == null || Environment.GetCommandLineArgs().Contains("--preview")) return;
        var target = adapters.FirstOrDefault(a => a.id == selectedRadio);
        var source = adapters.FirstOrDefault(RadioSwitch.Ready);
        if (!RadioSwitch.Allowed(target) || RadioSwitch.Ready(target)) return;
        if (MessageBox.Show(this, (source?.name ?? "Bluetooth") + "  →  " + target.name + "\n\n" + T("蓝牙耳机、键盘和鼠标会断开。请准备触控板或有线输入设备，可能需要重新配对。继续吗？"), "EZSOUND", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        switchingRadio = true; RadioInfo.IsEnabled = false;
        RadioStatus.Text = T("正在处理，请稍候…");
        int result = 1;
        try
        {
            using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath)
            {
                UseShellExecute = true,
                Verb = "runas",
                ArgumentList = { "--radio-change", source?.id ?? "-", target.id }
            });
            await p.WaitForExitAsync();
            result = p.ExitCode;
        }
        catch { }
        finally
        {
            switchingRadio = false; RadioInfo.IsEnabled = true;
            RadioStatus.Text = T(result switch { 0 => "适配器已启用，请重新连接蓝牙设备。", 2 => "切换失败，已恢复原适配器。", 3 => "恢复未确认，请选中原适配器并重新启用。", _ => "未切换，请检查适配器状态。" });
            selectedRadio = result == 0 ? target.id : source?.id;
            LoadRadio(); Refresh(null, null);
        }
    }
    void RadioDetails(object s, RoutedEventArgs e)
    {
        if (switchingRadio) return; RadioStatus.Text = ""; LoadRadio(); RadioInfo.Visibility = Visibility.Visible;
        SinkName.Text = TitleText.Text;
        SinkFormats.Text = string.IsNullOrEmpty(Supported.Text) ? T("未报告编码能力") : Supported.Text;
        LiveFormat.Text = Codec.Text + "    " + Rate.Text;
    }
    void CloseRadio(object s, RoutedEventArgs e) => RadioInfo.Visibility = Visibility.Collapsed;
}
