using System.Linq;
using System.Windows.Controls;
using System.IO;
using System.Windows;

public partial class Aura
{
    void Config(object sender,RoutedEventArgs args)
    {
        DriverDevice.Text=TitleText.Text;
        DriverName.Text=mode switch {
            Backend.Windows=>"Windows  ·  A2DP",
            Backend.Alternative=>"Alternative A2DP Driver"+(Compatible()?"  ·  1.9.0.1":""),
            _=>T("未识别音频驱动")
        };
        DriverHelp.Text=T(mode switch {
            Backend.Windows=>"系统自动协商编码，无需购买驱动。播放音乐后，可用「测试声音」检查耳机输出。",
            Backend.Alternative when !Choices.Children.OfType<Button>().Any(b=>b.Tag is 2)=>"仅显示驱动报告的编码。修改设置后请刷新，再测试声音。",
            Backend.Alternative=>"选择这副耳机，在驱动设置中确认 AAC 授权并启用 AAC。重连后回到这里刷新，再测试声音。若无声，请切回 SBC 或 LDAC。",
            _=>"连接耳机后刷新。识别驱动前不会写入编码偏好。"
        });
        DriverHint.Text=T("EZ Sound 免费，不安装驱动。LDAC 等扩展功能取决于耳机和第三方驱动，可能需要另购授权。");
        DriverAction.Visibility=mode==Backend.Alternative && File.Exists(Driver)?Visibility.Visible:Visibility.Collapsed;
        Side.IsEnabled=MainPane.IsEnabled=false;
        DriverPanel.Visibility=Visibility.Visible;
        DriverDone.Focus();
    }
    void CloseDrivers(object sender,RoutedEventArgs args)
    {
        DriverPanel.Visibility=Visibility.Collapsed;
        Side.IsEnabled=MainPane.IsEnabled=true;
        Advanced.Focus();
    }
    void VendorSite(object sender,RoutedEventArgs args)
    {
        CloseDrivers(null,null);
        Launch("https://www.bluetoothgoodies.com/a2dp/download/");
    }
    void DriverSettings(object sender,RoutedEventArgs args)
    {
        CloseDrivers(null,null);
        if(File.Exists(Driver))Launch(Driver);
    }
}
