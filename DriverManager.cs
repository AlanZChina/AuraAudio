using System.Linq;
using System.Windows.Controls;
using System.IO;
using System.Windows;
using System;
using System.Diagnostics;
using System.Threading.Tasks;

public partial class Aura
{
    async void Config(object sender, RoutedEventArgs args)
    {
        DriverDevice.Text = TitleText.Text;
        if (driverWork) return;
        DriverName.Text = mode switch
        {
            Backend.Windows => "Windows  ·  A2DP",
            Backend.Alternative => "Alternative A2DP Driver" + (Compatible() ? "  ·  1.9.0.1" : ""),
            _ => T("未识别音频驱动")
        };
        DriverHelp.Text = T(mode switch
        {
            Backend.Windows => "Windows 11 支持 SBC 和 AAC。系统根据耳机能力自动选择，本应用无法确认当前编码或强制切换。",
            Backend.Alternative when !Choices.Children.OfType<Button>().Any(b => b.Tag is 2) => "仅显示驱动报告的编码。修改设置后请刷新，再测试声音。",
            Backend.Alternative => "选择这副耳机，在驱动设置中确认 AAC 授权并启用 AAC。重连后回到这里刷新，再测试声音。若无声，请切回 SBC 或 LDAC。",
            _ => "连接耳机后刷新。识别驱动前不会写入编码偏好。"
        });
        DriverHint.Text = T("切换只影响这副耳机，播放会暂时中断。第三方驱动需另行授权。");
        DriverAction.Visibility = File.Exists(Driver) ? Visibility.Visible : Visibility.Collapsed;
        Side.IsEnabled = MainPane.IsEnabled = false;
        DriverPanel.Visibility = Visibility.Visible;
        DriverStatus.Text = "";
        DriverTab(LocalTab, null);
        DriverDone.Focus();
        UseWindows.IsEnabled = UseAlternative.IsEnabled = false;
        UseWindows.Content = T(mode == Backend.Windows ? "使用中" : "应用");
        UseAlternative.Content = T(mode == Backend.Alternative ? "使用中" : "应用");
        AltRow.Visibility = File.Exists(Driver) || mode == Backend.Alternative ? Visibility.Visible : Visibility.Collapsed;
        var key = id;
        if (mode == Backend.Unknown) return;
        try
        {
            string options = await Task.Run(() => DriverBinding.Run(key, "Check"));
            if (key != id || !DriverPanel.IsVisible || driverWork) return;
            UseWindows.IsEnabled = mode != Backend.Windows && options.Contains("Windows;");
            UseAlternative.IsEnabled = mode != Backend.Alternative && options.Contains("Alternative;") && File.Exists(Driver);
        }
        catch { DriverStatus.Text = T("读取失败，请刷新"); }
    }
    bool driverWork;
    static readonly string[] urls = { "https://github.com/Avazbek22/StereoKeeper", "https://github.com/ysc3839/AudioPlaybackConnector", "https://github.com/yariktop133/ldac-a2dp-windows" };
    static readonly string[] apps = { "OlimoffDev.StereoKeeper", "RichardYu.AudioPlaybackConnector" };
    void DriverTab(object sender, RoutedEventArgs args)
    {
        bool local = sender == LocalTab;
        LocalDrivers.Visibility = local ? Visibility.Visible : Visibility.Collapsed;
        OnlineDrivers.Visibility = local ? Visibility.Collapsed : Visibility.Visible;
        foreach (var b in new[] { LocalTab, OnlineTab })
        {
            b.Background = Paint(b == sender ? "#FFD73D" : "#303034"); b.Foreground = Paint(b == sender ? "#151516" : "#DDDEE3");
        }
        if (local) return;
        ToolRows.Children.Clear();
        for (int i = 0; i < apps.Length; i++)
        {
            var row = new DockPanel { Margin = new Thickness(0, 7, 0, 7) };
            var install = new Button { Content = T("安装"), Tag = i };
            var link = new Button { Content = "GitHub", Tag = i, Margin = new Thickness(0, 0, 8, 0) };
            install.Click += InstallTool; link.Click += ToolSite;
            foreach (var b in new[] { install, link }) { DockPanel.SetDock(b, Dock.Right); row.Children.Add(b); }
            var info = new StackPanel();
            info.Children.Add(new TextBlock { Text = apps[i].Split('.')[1], FontWeight = FontWeights.SemiBold });
            info.Children.Add(new TextBlock { Text = T(i == 0 ? "通话后恢复耳机立体声" : "用电脑接收手机蓝牙音频"), Style = (Style)FindResource("small") });
            row.Children.Add(info); ToolRows.Children.Add(row);
        }
    }
    void ToolSite(object sender, RoutedEventArgs args) => Launch(urls[Convert.ToInt32(((Button)sender).Tag)]);
    void Work(bool active)
    {
        driverWork = active;
        DriverDone.IsEnabled = LocalTab.IsEnabled = OnlineTab.IsEnabled = LocalDrivers.IsEnabled = OnlineDrivers.IsEnabled = !active;
        if (active) DriverStatus.Text = T("正在处理，请稍候…");
    }
    async void InstallTool(object sender, RoutedEventArgs args)
    {
        if (driverWork || Environment.GetCommandLineArgs().Contains("--preview")) return;
        int index = (int)((Button)sender).Tag;
        Work(true);
        try
        {
            string exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps", "winget.exe");
            using var p = Process.Start(new ProcessStartInfo(exe)
            {
                UseShellExecute = false,
                ArgumentList = { "install", "--exact", "--source", "winget", "--id", apps[index], "--no-upgrade" }
            });
            await p.WaitForExitAsync();
            DriverStatus.Text = apps[index].Split('.')[1] + "  ·  " + T(p.ExitCode == 0 ? "已安装" : "安装未完成，请查看 GitHub。");
        }
        catch { DriverStatus.Text = T("安装未完成，请查看 GitHub。"); }
        finally { Work(false); }
    }
    async void ApplyDriver(object sender, RoutedEventArgs args)
    {
        if (driverWork || Environment.GetCommandLineArgs().Contains("--preview")) return;
        string target = (string)((Button)sender).Tag, key = id;
        Work(true);
        string status = "未确认切换，请刷新或使用驱动设置。";
        try
        {
            using var p = Process.Start(new ProcessStartInfo(Environment.ProcessPath)
            {
                UseShellExecute = true,
                Verb = "runas",
                ArgumentList = { "--apply-audio", key, target }
            });
            await p.WaitForExitAsync();
            if (p.ExitCode == 3010) status = "需要重启才能生效。";
            await Task.Delay(900);
            Refresh(null, null);
            if (key == id && mode.ToString() == target && p.ExitCode == 0) status = "已切换，请重新连接耳机。";
        }
        catch { }
        finally
        {
            Work(false);
            Config(null, null);
            DriverStatus.Text = T(status);
        }
    }
    void CloseDrivers(object sender, RoutedEventArgs args)
    {
        if (driverWork) return;
        DriverPanel.Visibility = Visibility.Collapsed;
        Side.IsEnabled = MainPane.IsEnabled = true;
        Advanced.Focus();
    }
    void VendorSite(object sender, RoutedEventArgs args)
    {
        CloseDrivers(null, null);
        Launch("https://www.bluetoothgoodies.com/a2dp/download/");
    }
    void DriverSettings(object sender, RoutedEventArgs args)
    {
        CloseDrivers(null, null);
        if (File.Exists(Driver)) Launch(Driver);
    }
}
