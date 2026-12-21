using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Win32;

public partial class Aura
{
    bool busy;
    int hz, oldHz, allowed;
    const string Frequency = "LdacSamplingFrequency";
    void Frequencies()
    {
        Hz.Children.Clear();
        if (pending != 4 || mode!=Backend.Alternative) return;
        Hz.Children.Add(new TextBlock { Text = T("采样率"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 13, 4) });
        foreach (var (bit, text) in new[] { (32, "44.1"), (16, "48"), (8, "88.2"), (4, "96") })
        {
            if ((allowed & bit) == 0) continue;
            var b = Tile(text + " kHz", false); b.Tag = bit; b.Padding = new Thickness(11, 6, 11, 6);
            b.IsEnabled = Compatible() && oldHz > 0;
            b.Click += (_, _) => { hz = bit; Highlight(); Note.Text = T("保存后重新连接，确认实际采样率。"); };
            Hz.Children.Add(b);
        }
    }
    void Progress(string stage, string detail)
    {
        busy = true; Side.IsEnabled = MainPane.IsEnabled = false;
        Overlay.Visibility = Visibility.Visible; Stage.Text = stage; Detail.Text = detail;
        if (SystemParameters.ClientAreaAnimation)
        {
            Spinner.RenderTransform.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(850)) { RepeatBehavior = RepeatBehavior.Forever });
            Stage.BeginAnimation(OpacityProperty, new DoubleAnimation(.2, 1, TimeSpan.FromMilliseconds(200)));
        }
    }
    void Finish()
    {
        Spinner.RenderTransform.BeginAnimation(RotateTransform.AngleProperty, null);
        Overlay.Visibility = Visibility.Collapsed; busy = false; Side.IsEnabled = MainPane.IsEnabled = true;
    }
    async void Connect(object sender, RoutedEventArgs args)
    {
        if (busy || id == "") return;
        if (Save.IsEnabled && !SavePreference()) return;
        var key = id;
        var backend=mode;
        int expected=original;
        if(backend==Backend.Lab){Note.Text=T("等待编码服务应用设置。");return;}
        if(backend==Backend.Alternative && !monitor){Note.Text=T("读取失败，请刷新");return;}
        if(backend==Backend.Alternative && expected==2){
            Note.Text=T("请在驱动设置中确认 AAC 授权及编码。");return;
        }
        StopBands(); meter=null; meterKey=null; level=0;
        Progress(T("正在检查音频设备"), TitleText.Text);
        string result = T("未能连接，请在左侧打开蓝牙设置。");
        try
        {
            var endpoint = AudioLink.Find(key);
            if (endpoint.filter == null) { result = T("没有可用音频端点，请用系统蓝牙设置连接。"); return; }
            if (endpoint.active)
            {
                Progress(T("正在切换，请稍等"), T("暂时断开 ") + TitleText.Text);
                AudioLink.Send(endpoint.filter, false);
                for (int i = 0; i < 12; i++)
                {
                    await Task.Delay(350);
                    if (!(AudioLink.Find(key)).active) break; if (i == 11) { result = T("未确认断开，请在系统蓝牙设置中重连。"); return; }
                }
                await Task.Delay(650);
            }
            Progress(endpoint.active ? T("正在重新连接") : T("正在连接"), TitleText.Text + T("  ·  请保持设备开启"));
            AudioLink.Send(endpoint.filter, true);
            for (int i = 0; i < 24; i++)
            {
                await Task.Delay(500);
                if ((AudioLink.Find(key)).active)
                {
                    Progress(T("正在验证音频流"),TitleText.Text);
                    result=await VerifyConnection(key,backend,expected); return;
                }
            }
            result = T("连接超时，请确认设备已开机或用系统设置连接。");
        }
        catch (Exception) { result = T("系统未完成连接，请打开左侧蓝牙设置。"); }
        finally { Finish(); Refresh(null, null); Note.Text = result; }
    }
}

