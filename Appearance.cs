using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

public partial class Aura
{
    static readonly string[] shapes = { "headphones", "in-ear", "speaker", "sound", "buds", "hooks", "xm5", "xm4", "xm6", "wf5", "pro", "air", "max", "qc", "d32","ch720","ch520","studio","wf4","linkbuds","openrun" };
    static readonly string[] colors = { "#B9C5CB", "#353B49", "#F2E5CF", "#63BC95", "#679CEE", "#B59BE4", "#ED909F", "#E7A353" };
    const string Tint = @"Software\AuraAudio\Colors";
    int shape, shade;
    int ColorOf(string key) => Registry.GetValue(@"HKEY_CURRENT_USER\" + Tint, key, null) is int c && c >= 0 && c < colors.Length ? c : 0;
    static readonly System.Collections.Generic.Dictionary<(int, int), BitmapImage> renders = new();
    static FrameworkElement Picture(int type, int color, double size)
    {
        if (!renders.TryGetValue((type, color), out var bitmap))
        {
            using var stream = typeof(Aura).Assembly.GetManifestResourceStream($"AuraAudio.Icons.{shapes[type]}-{color}.png");
            bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            bitmap.Freeze();
            renders[(type, color)] = bitmap;
        }
        var image = new Image { Source = bitmap, Width = size, Height = size, Stretch = Stretch.Uniform };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        return image;
    }

    void DrawWave()
    {
        Art.Children.Clear(); spinModel = -1; spinPos = 6; Array.Clear(frames);
        if (id == "") return;
        var image = Picture(TypeOf(id, TitleText.Text), ColorOf(id), 210);
        if (ColorOf(id) == 0) { spinModel = TypeOf(id, TitleText.Text); frames[6] = (BitmapImage)((Image)image).Source; }
        image.Effect = new System.Windows.Media.Effects.DropShadowEffect { Opacity = .17, BlurRadius = 12, ShadowDepth = 7 };
        Canvas.SetTop(image, 5); Canvas.SetLeft(image, 17); Art.Children.Add(image);
        if (SystemParameters.ClientAreaAnimation) Art.BeginAnimation(OpacityProperty, new DoubleAnimation(.25, 1, TimeSpan.FromMilliseconds(240)));
    }
    void ChooseKind(object sender, RoutedEventArgs e)
    {
        if (id == "" || busy) return;
        busy = true; Side.IsEnabled = MainPane.IsEnabled = false;
        shape = TypeOf(id, TitleText.Text); shade = ColorOf(id);
        Editor.Visibility = Visibility.Visible; EditName.Text = TitleText.Text; RenderPicker();
        if (SystemParameters.ClientAreaAnimation) Editor.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
    }
    void RenderPicker()
    {
        Models.Children.Clear(); Swatches.Children.Clear();
        foreach (int n in new[] { 6,7,8,15,16,9,18,10,11,12,13,17,19,20,14,0,1,4,5,2,3 })
        {
            var box = new StackPanel();
            box.Children.Add(Picture(n, shade, 74));
            box.Children.Add(new TextBlock { FontSize = 12, Text = types[n], HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) });
            var b = new Button { Content = box, Padding = new Thickness(4, 8, 4, 8), Margin = new Thickness(4), Foreground = Paint(n == shape ? "#17171A" : "#E8E8EB"), Background = Paint(n == shape ? "#FED94B" : "#37373C") };
            b.Click += (_, _) => { shape = n; RenderPicker(); }; Models.Children.Add(b);
        }
        for (int i = 0; i < colors.Length; i++)
        {
            int c = i;
            var sw = new Button { Background = Paint(i == 0 ? "#E8EBEF" : colors[i]), Content = i == 0 ? (shade == 0 ? "◐ ✓" : "◐") : i == shade ? "✓" : "", Foreground = i == 1 ? Brushes.White : Brushes.Black, Width = 38, Height = 35, Padding = new Thickness(0), Margin = new Thickness(6, 0, 6, 0), ToolTip = colors[i] };
            sw.Click += (_, _) => { shade = c; RenderPicker(); }; Swatches.Children.Add(sw);
        }
    }
    void EndEdit(object sender, RoutedEventArgs e)
    {
        Editor.Visibility = Visibility.Collapsed; busy = false; Side.IsEnabled = MainPane.IsEnabled = true;
        if (sender == CancelEdit) return;
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(Kinds);
            using var c = Registry.CurrentUser.CreateSubKey(Tint);
            if (sender == ResetIcon) { k.DeleteValue(id, false); c.DeleteValue(id, false); }
            else { k.SetValue(id, shape); c.SetValue(id, shade); }
            int codec = pending, freq = hz; bool changed = Save.IsEnabled; var key = id;
            Refresh(null, null);
            if (changed && id == key && monitor) { pending = codec; hz = freq; Frequencies(); Highlight(); }
        }
        catch (Exception) { Footer.Text = T("无法保存设备类型。"); }
    }
}


