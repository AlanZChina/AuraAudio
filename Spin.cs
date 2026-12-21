using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
public partial class Aura
{
    int spinModel = -1, spinPos = 6;
    readonly BitmapImage[] frames = new BitmapImage[13];
    void SpinTick()
    {
        if (spinModel < 0 || !Art.IsVisible || Art.Children.Count == 0 || !SystemParameters.ClientAreaAnimation) return;
        int target = Art.IsMouseOver ? Math.Clamp((int)Math.Round(System.Windows.Input.Mouse.GetPosition(Art).X / 252 * 12), 0, 12) : 6;
        if (spinPos == target) return;
        spinPos += Math.Sign(target - spinPos);
        if (frames[spinPos] == null)
        {
            using var stream = typeof(Aura).Assembly.GetManifestResourceStream($"AuraAudio.Spin.{shapes[spinModel]}-{spinPos:D2}.png");
            if (stream == null) { spinModel = -1; return; }
            var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = stream; b.EndInit(); b.Freeze();
            frames[spinPos] = b;
        }
        ((Image)Art.Children[0]).Source = frames[spinPos];
    }
}
