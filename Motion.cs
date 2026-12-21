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
    readonly DispatcherTimer ticker = new() { Interval = TimeSpan.FromMilliseconds(42) };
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
            var bar = new Rectangle { Width = 3.4, Height = 3, RadiusX = 1.7, RadiusY = 1.7, Margin = new Thickness(1.65, 0, 1.65, 0), Fill = Paint("#FFD739"), Opacity = .35, VerticalAlignment = VerticalAlignment.Center };
            bars[i] = bar; Wave.Children.Add(bar);
        }
        ticker.Tick += (_, _) => Pulse();
        IsVisibleChanged += (_, _) => { if (IsVisible) { BindMeter(); ticker.Start(); } else { ticker.Stop(); meter = null; } };
    }
    void BindMeter()
    {
        if (!IsVisible) return;
        if (id == meterKey && meter != null) return;
        meterKey = id; meter = null; Array.Clear(peaks);
        try { if (id != "") AudioLink.Find(id, m => meter = m); } catch (Exception) { meter = null; }
    }
    void Pulse()
    {
        PlayerTick(); SpinTick(); float v = 0;
        try { if (meter != null && meter.GetPeakValue(out v) < 0) meter = null; } catch (Exception) { meter = null; }
        level = Math.Max(v, level * .81);
        if (!SystemParameters.ClientAreaAnimation) return;
        for (int i = peaks.Length - 1; i > 0; i--) peaks[i] = peaks[i - 1];
        peaks[0] = Math.Min(1, Math.Sqrt(Math.Max(0, v)) * 1.75);
        for (int i = 0; i < bars.Length; i++)
        {
            var peak = peaks[47 - i];
            var taper = Math.Sin((i + 1) * Math.PI / 49);
            bars[i].Height = 3 + peak * (14 + 22 * taper);
            bars[i].Opacity = .23 + .76 * peak;
        }
    }
    void Drag(object sender, MouseButtonEventArgs e)
    {
        if (!fullscreen && e.ChangedButton == MouseButton.Left && e.LeftButton == MouseButtonState.Pressed) DragMove();
    }
    void Minimize(object s, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    void ToTray(object s, RoutedEventArgs e) => Hide();
}
