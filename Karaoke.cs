using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using static System.Math;
using System.Linq;

namespace EZVisual
{
    public sealed class Starlight : FrameworkElement
    {
        Brush[] sparks;
        double time;
        int theme;
        public void Set(int index, Color color)
        {
            theme = index;
            sparks = Enumerable.Range(0, 10).Select(i =>
            {
                var b = new SolidColorBrush(Color.FromArgb((byte)(10 + 16 * i), color.R, color.G, color.B));
                b.Freeze(); return (Brush)b;
            }).ToArray();
            InvalidateVisual();
        }
        public void Move(double dt) { time += dt; InvalidateVisual(); }
        protected override void OnRender(DrawingContext d)
        {
            if (sparks == null) return;
            for (int i = 0; i < 72; i++)
            {
                double p = i * 7.331, q = i * .6180339, t = time * (.1 + (i % 5) * .024);
                double x = (q % 1) * ActualWidth + Sin(t + p) * 18;
                double y = ((i * .3547 + 1 - t * .12 % 1) % 1) * ActualHeight;
                int intensity = (int)((.5 + .49 * Cos(p + t * 4)) * (x > ActualWidth * .45 ? 3 : 9));
                double r = .6 + (i % 7) * .18;
                var b = sparks[intensity];
                if (theme == 2 && i % 4 == 0) d.DrawEllipse(sparks[intensity / 3], null, new Point(x, y), r * 5, r * 5);
                else if (theme == 1 && i % 3 == 0) d.DrawRoundedRectangle(b, null, new Rect(x, y, 1, 5 + r), .5, .5);
                else if (theme == 3) d.DrawEllipse(b, null, new Point(x, ActualHeight * (.75 + .15 * Sin(q * .32 + t) + .04 * Sin(q))), r, r);
                else d.DrawEllipse(b, null, new Point(x, y), r, r);
            }
        }
    }
}
public partial class Aura
{
    int palette;
    static readonly (string title, string light, string vivid, string deep, string edge)[] themes ={
        ("琥珀","FFF3BF","FFD35A","FFA05A","613214"),
        ("星海","E2FAFF","89E6FF","9594FF","213E78"),
        ("晚樱","FFEAF2","FFA9CF","C591FF","702C59"),
        ("极光","D8FFF2","6BF8CE","67BFFF","0C534D")};
    void ChangePalette(object sender, RoutedEventArgs e)
    {
        palette = (palette + 1) % themes.Length;
        if (!Environment.GetCommandLineArgs().Contains("--preview"))
            try { using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Preferences); k.SetValue("KaraokeTheme", palette); } catch { }
        DressStage();
        if (SystemParameters.ClientAreaAnimation)
            Atmosphere.BeginAnimation(OpacityProperty, new DoubleAnimation(.45, 1, TimeSpan.FromMilliseconds(380)));
    }
    void DressStage()
    {
        var p = themes[palette];
        Color ToColor(string hex) => (Color)ColorConverter.ConvertFromString("#" + hex);
        var light = ToColor(p.light); var accent = ToColor(p.vivid); var deep = ToColor(p.deep); var edge = ToColor(p.edge);
        var title = new LinearGradientBrush(light, deep, 12);
        title.GradientStops.Add(new GradientStop(accent, .47));
        SingLine.Foreground = title;
        SingPrev.Foreground = SingAfter.Foreground = new SolidColorBrush(Color.FromArgb(151, light.R, light.G, light.B));
        SingNext.Foreground = new LinearGradientBrush(Colors.White, light, 75);
        Atmosphere.Background = new RadialGradientBrush(edge, Color.FromRgb(5, 5, 10))
        {
            Center = new Point(.23, .48),
            GradientOrigin = new Point(.23, .48),
            RadiusX = .82,
            RadiusY = .8
        };
        Dust.Set(palette, light);
        Record.Tint(accent, deep);
        KButton.Background = new SolidColorBrush(accent);
        PaletteButton.Foreground = title;
        PaletteButton.Content = "✦  " + T(p.title);
    }
}
