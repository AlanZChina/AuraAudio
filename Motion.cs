using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Input;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using System.Windows.Shapes;

[ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IPeakMeter
{
    [PreserveSig] int GetPeakValue(out float peak);
}
public partial class Aura
{
    readonly DispatcherTimer ticker = new() { Interval = TimeSpan.FromMilliseconds(22) };
    IPeakMeter meter;
    string meterKey;
    double level;
    readonly Rectangle[] bars = new Rectangle[48];
    readonly double[] peaks = new double[48];
    void InitMeter()
    {
        var scale = Math.Min(1, Math.Min((SystemParameters.WorkArea.Width - 18) / 1050, (SystemParameters.WorkArea.Height - 18) / 718));
        Width = 1050 * scale; Height = 718 * scale;
        for (int i = 0; i < bars.Length; i++)
        {
            var bar = new Rectangle { Width = 2.7, Height = 3, RadiusX = 1.7, RadiusY = 1.7, Margin = new Thickness(1.55, 0, 1.65, 0), Fill = Paint("#FFD739"), Opacity = .35, VerticalAlignment = VerticalAlignment.Center };
            bars[i] = bar; Wave.Children.Add(bar);
        }
        ticker.Tick += (_, _) => Pulse();
        IsVisibleChanged += (_, _) => { if (IsVisible) { BindMeter(); ticker.Start(); } else { ticker.Stop(); meter = null; } };
    }
    void BindMeter()
    {
        if (!IsVisible || WindowState==WindowState.Minimized || Player.IsVisible) return;
        if (id == meterKey && meter != null) return;
        StopBands(); Array.Clear(Scene.Data); meterKey = id; meter = null; Array.Clear(peaks); Array.Clear(sustained); mean=0;
        try { if (id != "") AudioLink.Find(id, m => meter = m); } catch (Exception) { meter = null; }
    }
    readonly double[] sustained=new double[48];
    double mean;
    void Pulse()
    {
        if(WindowState==WindowState.Minimized || busy) return;
        if(meter!=null && bands==null && !Player.IsVisible && SystemParameters.ClientAreaAnimation) StartBands();
        PlayerTick(); SpinTick(); float v = 0;
        try { if (meter != null && meter.GetPeakValue(out v) < 0) meter = null; } catch (Exception) { meter = null; }
        level = Math.Max(v, level * .81);
        if (!SystemParameters.ClientAreaAnimation) return;
        mean += (v-mean)*.048;
        for (int i=47;i>0;i--) peaks[i]=peaks[i-1];
        peaks[0]=Math.Clamp(.47*v+Math.Max(0,v-mean)*1.2,0,1);
        if(Player.IsVisible) return;
        bool fft = bands!=null && !bands.failed && meter!=null;
        if(fft) bands.Read(Scene.Data);
        for(int i=0;i<bars.Length;i++)
        {
            double peak=fft ? Scene.Data[4+i*58/47] : peaks[47-i];
            sustained[i]+=(peak-sustained[i])*.08;
            double accent=Math.Max(0,peak-sustained[i]);
            peak=Math.Min(1,.28*peak+.41*peak*peak+.95*accent);
            bars[i].Height=2.5+23*peak;
            bars[i].Opacity=.32+.68*Math.Min(1,peak*1.65);
        }
    }
    void Drag(object sender, MouseButtonEventArgs e)
    {
        if (!fullscreen && e.ChangedButton == MouseButton.Left && e.LeftButton == MouseButtonState.Pressed) DragMove();
    }
    void Minimize(object s, RoutedEventArgs e){if(fullscreen)Full(null,null);WindowState=WindowState.Minimized;}
    void DirectFull(object s,RoutedEventArgs e){if(busy||fullscreen||Kind.IsMouseOver&&s is System.Windows.Controls.Border)return;OpenPlayer(null,null);Full(null,null);}
}
