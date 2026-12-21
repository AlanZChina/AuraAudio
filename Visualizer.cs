using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using NAudio.Dsp;


using static System.Math;

namespace EZVisual;

internal sealed class Bands : IDisposable
{
    OutputLoop capture;
    readonly Complex[] block = new Complex[2048];
    int pos;
    readonly float[] spectrum = new float[64];
    long last;
    public volatile bool failed;
    public Bands(string key)
    {
        try { capture = new OutputLoop(key); } catch { failed = true; }
    }
    void Accept(float v)
    {
        if (!float.IsFinite(v)) v = 0;
        block[pos].X = v * (float)FastFourierTransform.HannWindow(pos, 2048); block[pos].Y = 0;
        if (++pos < 2048) return;
        pos = 0; FastFourierTransform.FFT(true, 11, block);
        lock (spectrum)
        {
            for (int j = 0; j < 64; j++)
            {
                int start = Max(1, (int)(48 * Pow(320, j / 64d) * 2048 / capture.SampleRate));
                int end = Max(start + 1, (int)(48 * Pow(320, (j + 1) / 64d) * 2048 / capture.SampleRate));
                double max = 0;
                for (int k = start; k < Min(1024, end); k++) max = Max(max, block[k].X * block[k].X + block[k].Y * block[k].Y);
                spectrum[j] = (float)Clamp((10 * Log10(max + 1e-12) + 83) / 60, 0, 1);
            }
            last = Environment.TickCount64;
        }

    }
    public void Read(double[] destination)
    {
        try { capture.Poll(Accept); } catch { failed = true; Dispose(); }
        lock (spectrum)
        {
            for (int i = 0; i < 64; i++)
            {
                double val = Environment.TickCount64 - last > 250 ? 0 : spectrum[i];
                destination[i] += (val - destination[i]) * (val > destination[i] ? .61 : .17);
            }
        }
    }
    public void Dispose() { capture?.Dispose(); capture = null; Array.Clear(block); }
}
public sealed class Visualizer : FrameworkElement
{
    public int Mode;
    public readonly double[] Data = new double[64];
    double t;
    static Color C(string s) => (Color)ColorConverter.ConvertFromString(s);
    static SolidColorBrush B(string s) { var b = new SolidColorBrush(C(s)); b.Freeze(); return b; }
    static Brush Ramp(double angle, params string[] colors)
    {
        var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = angle == 90 ? new Point(0, 1) : new Point(1, 0) };
        for (int i = 0; i < colors.Length; i++) b.GradientStops.Add(new GradientStop(C(colors[i]), (double)i / (colors.Length - 1)));
        b.Freeze(); return b;
    }
    static readonly Brush Aurora = Ramp(0, "#29FFBD", "#47D8FF", "#6172FF", "#DD67FC", "#FFB6B5");
    static readonly Brush Ivory = Ramp(90, "#8491AB", "#E3E6F2", "#FBFAFF", "#B9C6D8");
    static readonly Brush Ebony = Ramp(90, "#010207", "#171824", "#242638", "#04040B");
    static readonly Brush shine = B("#A2FFFFFF"), keyFront = B("#69738A"), ink = B("#030413");
    static readonly Brush[] hue = Enumerable.Range(0, 256).Select(i =>
    {
        double a = i * PI / 128;
        byte v(double offset) => (byte)(150 + 104 * Cos(a + offset));
        var b = new SolidColorBrush(Color.FromRgb(v(0), v(-2.094), v(2.094))); b.Freeze(); return (Brush)b;
    }).ToArray();
    static void Glow(DrawingContext d, double x, double y, double w, double h, Color color, double opacity)
    {
        var g = new RadialGradientBrush(color, Color.FromArgb(0, color.R, color.G, color.B));
        d.PushOpacity(opacity); d.DrawEllipse(g, null, new Point(x, y), w, h); d.Pop();
    }
    readonly double[,] trails = new double[36, 28];
    int head;
    void Piano(DrawingContext d, double w, double h)
    {
        const int count = 28;
        double gap = w * .043, step = (w - gap * 2) / count, top = h * .65, length = h * .28;
        Glow(d, w * .5, h * .64, w * .56, h * .66, C("#39366C"), .46);
        for (int i = 0; i < count; i++)
        {
            double x = gap + step * i, v = trails[head, i], press = v * v * 8;
            var col = hue[140 + i * 3];
            for (int j = 0; j < 35; j++)
            {
                double history = trails[(head - j + 36) % 36, i];
                if (history < .08) continue;
                d.PushOpacity((1 - j / 35d) * history * .83);
                double wid = step * .51 * (.48 + history * .52);
                d.DrawRoundedRectangle(col, null, new Rect(x + step * .5 - wid / 2, top - (j + 1) * h * .0176, wid, h * .018 + 1), 3, 3);
                d.Pop();
            }
            d.DrawRoundedRectangle(keyFront, null, new Rect(x, top, step - 1.7, length + 10), 3, 3);
            d.DrawRoundedRectangle(Ivory, null, new Rect(x, top + press, step - 1.7, length), 3, 3);
            if (v > .1)
            {
                d.PushOpacity(v * .92);
                d.DrawRoundedRectangle(new LinearGradientBrush(((SolidColorBrush)col).Color, Colors.Transparent, 90), null, new Rect(x, top + press, step - 2, length * .94), 3, 3);
                d.Pop();
            }
        }
        for (int i = 0; i < count - 1; i++)
        {
            if (i % 7 == 2 || i % 7 == 6) continue;
            double x = gap + (i + 1) * step - step * .305, v = trails[head, i], len = length * .59 + v * 5;
            d.DrawRoundedRectangle(ink, null, new Rect(x - 1, top, step * .62, len + 7), 3, 3);
            d.DrawRoundedRectangle(Ebony, null, new Rect(x, top, step * .56, len), 2, 2);
            d.DrawLine(new Pen(white, 1), new Point(x + 2, top + len - 2), new Point(x + step * .56 - 2, top + len - 2));
        }
        d.DrawLine(new Pen(Aurora, 2), new Point(gap, top), new Point(w - gap, top));
    }
    static readonly SolidColorBrush white = B("#F0F8FF");
    static readonly Brush[] balls = Enumerable.Range(0, 4).Select(i =>
    {
        var b = new RadialGradientBrush { Center = new Point(.45, .45), GradientOrigin = new Point(.27, .19), RadiusX = .64, RadiusY = .68 };
        string[] stops = i switch
        {
            0 => new[] { "#FFECFFFF", "#FF6EBAFF", "#FF5432DE", "#FF110F3B", "#FFF495FF" },
            1 => new[] { "#FFFFFFFF", "#FFFFADD3", "#FFAF3065", "#FF240A44", "#FFFFB876" },
            2 => new[] { "#FFD1FFF9", "#FF4BECDB", "#FF076887", "#FF010F30", "#FF85E1FF" },
            _ => new[] { "#FFFFFAE8", "#FFFFB16A", "#FFCC4B21", "#FF500949", "#FFE39FFF" }
        };
        for (int j = 0; j < 5; j++) b.GradientStops.Add(new GradientStop(C(stops[j]), new[] { 0, .25, .64, .82, 1.0 }[j]));
        b.Freeze(); return (Brush)b;
    }).ToArray();
    public void Advance(double dt)
    {
        t += dt * (.37 + Data.Average() * 1.9); head = (head + 1) % 36;
        for (int i = 0; i < 28; i++)
        {
            int k = 5 + i * 2;
            double v = Clamp((Data[k] - .21) * 1.42 + Max(0, Data[k] - Data[k + 1]) * .8, 0, 1);
            trails[head, i] = Max(trails[(head + 35) % 36, i] * .75, v * v);
        }
        InvalidateVisual();
    }
    protected override void OnRender(DrawingContext d)
    {
        double w = ActualWidth, h = ActualHeight, x = w / 2, y = h / 2;
        if (w < 1 || h < 1) return;
        d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));
        double bass = Data.Take(10).Average();
        if (Mode == 4) { Piano(d, w, h); return; }
        if (Mode == 1 || Mode == 2)
        {
            Glow(d, x * .8, y, w * .44, h * .54, C("#37206C"), .45 + bass * .19);
            Glow(d, x * 1.44, y, w * .29, h * .49, C("#0B5070"), .46);
        }
        if (Mode == 0)
        {
            for (int i = 0; i < 64; i++)
            {
                double v = Data[i], height = 4 + v * h * .85 * (.65 + .35 * Sin(i * PI / 64)), bw = w / 64 * .68;
                d.PushOpacity(.38 + .62 * v); d.DrawRoundedRectangle(hue[(i * 3 + 112 + (int)(t * 6)) % 256], null, new Rect((i + .16) * w / 64, y - height / 2, bw, height), bw / 2, bw / 2); d.Pop();
            }
        }
        else if (Mode == 1)
        {
            for (int j = 0; j < 17; j++)
            {
                var line = new StreamGeometry();
                using (var c = line.Open())
                {
                    c.BeginFigure(new Point(0, y), false, false);
                    for (int i = 1; i <= 260; i++)
                    {
                        double u = i / 260d;
                        double z = (Sin(u * 12 + t * 2 + j * .16) + .4 * Cos(u * 22 - t * 1.8 + j * .2) + .23 * Sin(u * 31 + t * 2.6 - j * .36)) * Sin(u * PI);
                        double p = u * 62; int k = (int)p;
                        double v = Data[k] * (1 - p + k) + Data[k + 1] * (p - k);
                        c.LineTo(new Point(u * w, y + z * h * (.042 + .14 * bass + .074 * v)), true, true);
                    }
                }
                d.PushOpacity(.16 + .68 * j / 17d); d.DrawGeometry(null, new Pen(Aurora, 1 + j * .055), line); d.Pop();
            }
        }
        else if (Mode == 2)
        {
            for (int i = 0; i < 42; i++)
            {
                double z = (i + 1) / 42d, r = h * (.013 + .068 * z * z) * (1 + Data[i] * .86);
                double cx = w * (.07 + .86 * ((i * .61803399) % 1)) + .052 * w * Sin(t * .71 + i * 4.62);
                double cy = h * (.51 + .26 * Cos(i * 7.37 + t * .76) + .028 * Sin(t * 1.92 + i) - Data[i] * .04);
                d.PushOpacity(.42 + .58 * z); d.DrawEllipse(balls[i % 4], null, new Point(cx, cy), r, r);
                d.DrawEllipse(shine, null, new Point(cx - r * .3, cy - r * .48), r * .109, r * .06); d.Pop();
            }
        }
        else
        {
            double inner = h * (.22 + .052 * bass); Glow(d, x, y, h * .69, h * .5, C("#5524BE"), .35 + bass * .28);
            for (int i = 0; i < 192; i++)
            {
                double a = i * PI / 96 + t * .29, dx = Cos(a), dy = Sin(a), v = Data[Abs(i % 126 - 63)];
                double r = inner + 4 + v * h * .195;
                d.DrawLine(new Pen(hue[(int)(i * 256d / 192) % 256], 2.05), new Point(x + inner * dx, y + inner * dy), new Point(x + r * dx, y + r * dy));
                d.DrawEllipse(white, null, new Point(x + (r + 7) * dx, y + (r + 7) * dy), 1, 1);
            }
            d.DrawEllipse(balls[0], null, new Point(x, y), inner * .68, inner * .68);
        }
    }
}


