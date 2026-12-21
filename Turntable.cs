using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using static System.Math;

namespace EZVisual;

// A tilted record. The light pattern on the concentric grooves stays fixed
// relative to the room while the printed label rotates with the platter.
public sealed class Turntable : Grid
{
    readonly RotateTransform spindle = new();
    readonly Halo halo = new();
    bool ready;
    Ellipse print;
    Color bright = Colors.Gold, dark = Colors.Orange;
    public void Tint(Color a, Color b)
    {
        bright = a; dark = b; halo.Tint(a);
        if (print != null) print.Fill = Label();
    }
    public Turntable()
    {
        Children.Add(halo);
        IsVisibleChanged += (_, _) => { if (IsVisible && !ready) Build(); };
    }
    public void Step(double seconds, bool playing, double[] spectrum)
    {
        if (!ready) return;
        if (playing) spindle.Angle = (spindle.Angle + 27 * seconds) % 360;
        halo.Update(spectrum, playing);
    }
    static ImageBrush Texture(BitmapSource source)
    {
        source.Freeze();
        var brush = new ImageBrush(source);
        brush.Freeze();
        return brush;
    }
    static ImageBrush Vinyl()
    {
        const int size = 1024;
        var pixels = new int[size * size];
        // Precompute anisotropic reflections and the alternating groove pitch.
        for (int j = 0; j < size; j++)
            for (int i = 0; i < size; i++)
            {
                double x = (i + .5) / 512 - 1, y = (j + .5) / 512 - 1, r = Sqrt(x * x + y * y);
                if (r > 1.01 || r < .3) continue;
                double a = Atan2(y, x);
                double light = Pow(Abs(Cos(a - .83)), 14) * .69 + Pow(Abs(Cos(a + .42)), 48) * .32;
                double groove = Cos(r * 610) + .48 * Sin(r * 227) + .36 * Cos(r * 79);
                double tone = 17 + light * 85 + groove * (3.8 + light * 11);
                if (r < .398 || r > .976 || Abs(r - .545) < .006 || Abs(r - .721) < .005 || Abs(r - .85) < .004) tone = 10 + light * 50;
                if (r > .989 || Abs(r - .405) < .002 || Abs(r - .968) < .002) tone += 34 + light * 112;
                int b = (int)Clamp(tone, 0, 220), gold = (int)(18 * Max(0, -y) * light);
                pixels[j * size + i] = unchecked((int)0xff000000) | ((b + gold) << 16) | ((b + 2) << 8) | (b + 8);
            }
        return Texture(BitmapSource.Create(size, size, 96, 96, PixelFormats.Bgra32, null, pixels, size * 4));
    }
    ImageBrush Label()
    {
        var visual = new DrawingVisual();
        using (var d = visual.RenderOpen())
        {
            var yellow = new LinearGradientBrush(bright, dark, 57);
            var black = new SolidColorBrush(Color.FromRgb(26, 20, 15));
            var center = new Point(256, 256);
            d.DrawRectangle(yellow, null, new Rect(0, 0, 512, 512));
            foreach (int radius in new[] { 233, 226, 68, 62 }) d.DrawEllipse(null, new Pen(black, 2), center, radius, radius);
            void Print(string text, double y, double font)
            {
                var f = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Black, FontStretches.Normal), font, black, 1);
                d.DrawText(f, new Point(256 - f.Width / 2, y));
            }
            Print("EZSOUND", 90, 59);
            Print("STEREO", 341, 29);
            Print("A", 231, 33);
            for (int i = 0; i < 15; i++)
            {
                double h = 7 + 37 * Abs(Sin(i * .77)) * Sin(PI * i / 15);
                d.DrawRoundedRectangle(black, null, new Rect(84 + i * 5, 256 - h / 2, 3.5, h), 1, 1);
                d.DrawRoundedRectangle(black, null, new Rect(358 + i * 5, 256 - h / 2, 3.5, h), 1, 1);
            }
            d.DrawEllipse(black, null, center, 26, 26);
            d.DrawEllipse(new LinearGradientBrush(Colors.White, Colors.DimGray, 45), null, center, 17, 17);
        }
        var bmp = new RenderTargetBitmap(512, 512, 96, 96, PixelFormats.Pbgra32); bmp.Render(visual);
        return Texture(bmp);
    }
    // Orthographically project the circular faces of a cylinder. Keeping them
    // in the same WPF compositor as the halo avoids a separate GPU 3D surface.
    const double Tilt = 25 * PI / 180;
    const double Roll = 12;
    void Build()
    {
        var plate = new Grid { RenderTransformOrigin = new Point(.5,.5) };
        var projection = new TransformGroup();
        projection.Children.Add(new ScaleTransform(1,Cos(Tilt)));
        projection.Children.Add(new RotateTransform(Roll));
        plate.RenderTransform = projection;
        double diameter = Width * 2 / 2.68;
        Ellipse Face(Brush material, double scale)
        {
            var face = new Ellipse {
                Width = diameter * scale, Height = diameter * scale,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Fill = material, RenderTransformOrigin = new Point(.5,.5)
            };
            RenderOptions.SetBitmapScalingMode(face, BitmapScalingMode.HighQuality);
            plate.Children.Add(face);
            return face;
        }
        var metal = new LinearGradientBrush(Color.FromRgb(37,38,45),Color.FromRgb(18,18,22),0);
        metal.GradientStops.Add(new GradientStop(Colors.Silver,.22));
        metal.GradientStops.Add(new GradientStop(Color.FromRgb(63,63,72),.65));
        var rim = Face(metal,1);
        rim.RenderTransform = new TranslateTransform(0,diameter*.065*Tan(Tilt)/2);
        Face(Vinyl(),1);
        print = Face(Label(),.37);
        print.RenderTransform = spindle;
        Children.Add(plate);
        ready = true;
    }
    sealed class Halo : FrameworkElement
    {
        readonly double[] energy = new double[64];
        readonly Pen gold = new(new SolidColorBrush(Color.FromRgb(255, 209, 79)), 2.4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        Brush glow = Brushes.Transparent;
        public void Tint(Color c)
        {
            gold.Brush = new SolidColorBrush(c);
            glow = new RadialGradientBrush(Color.FromArgb(115, c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B));
            InvalidateVisual();
        }
        public void Update(double[] spectrum, bool playing)
        {
            for (int i = 0; i < 64; i++) energy[i] += ((playing ? spectrum[i] : 0) - energy[i]) * .23;
            InvalidateVisual();
        }
        protected override void OnRender(DrawingContext d)
        {
            double r = ActualWidth / 2.68;
            d.PushTransform(new TranslateTransform(ActualWidth / 2, ActualHeight / 2));
            d.PushTransform(new RotateTransform(Roll));
            d.PushTransform(new ScaleTransform(1, Cos(Tilt)));
            d.DrawEllipse(glow, null, new Point(), r * 1.32, r * 1.32);
            for (int i = 0; i < 128; i++)
            {
                double a = i * PI / 64, x = Cos(a) * r, y = Sin(a) * r;
                double v = energy[i < 64 ? i : 127 - i], end = 1.073 + .205 * v * v;
                d.DrawLine(gold, new Point(x * 1.061, y * 1.061), new Point(x * end, y * end));
            }
            d.Pop(); d.Pop(); d.Pop();
        }
    }
}
