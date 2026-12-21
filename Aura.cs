using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

public partial class Aura : Window
{
    const string Root = @"SYSTEM\CurrentControlSet\Services\AltA2DP\Parameters\Devices";
    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static readonly string Driver = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Luculent Systems\AltA2DP\AltA2dpConfig.exe");
    static readonly Dictionary<int, string> Formats = new() { { 4, "LDAC" }, { 2, "AAC" }, { 1, "SBC" }, { 8, "aptX" }, { 16, "aptX HD" }, { 32, "aptX LL" } };
    static string Format(int n) => n == 0 ? "—" : Formats.GetValueOrDefault(n, "其他");
    static int Read(RegistryKey k, string name) => k?.GetValue(name) is int v ? v : 0;
    static bool Compatible() => Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Luculent Systems\Alternative A2DP Driver", "ProductVersion", null) is int v && v == 0x1090001;
    string id = "";
    bool monitor;
    int pending, original;
    Forms.NotifyIcon tray;
    bool quit;
    readonly System.Windows.Threading.DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(3) };
    [STAThread]
    public static void Main(string[] args)
    {
        if (args.Contains("--self-test")) { try { Checks.Run(); } catch (Exception ex) { File.WriteAllText("test-error.txt", ex.ToString()); Environment.ExitCode = 1; } return; }
        bool preview = args.Contains("--preview");
        using var mutex = new Mutex(true, @"Local\AuraAudio.Control.v1", out bool first);
        using var signal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\AuraAudio.Show.v1");
        if (!first && !preview) { signal.Set(); return; }
        var app = new Application();
        var w = new Aura();
        if (preview)
        {
            w.ContentRendered += async (_, _) =>
            {
                if (args.Contains("--exercise"))
                {
                    try
                    {
                        int matches = 0; int count = w.Devices.Children.Count;
                        foreach (Button tile in w.Devices.Children.Cast<Button>().ToArray())
                        {
                            tile.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                            if (AudioLink.Find(w.id).filter != null) matches++; if (w.Art.Children.Count == 0) throw new Exception("Device illustration missing");
                        }
                        w.Only.IsChecked = true; w.Refresh(null, null);
                        if (w.Devices.Children.Count > count || w.Devices.Children.Count > w.radio.Values.Count(x => x.connected)) throw new Exception("Filter failed");
                        w.Only.IsChecked = false; w.Refresh(null, null);
                        if (w.Devices.Children.Count != count) throw new Exception("Reset failed");
                        File.WriteAllText("ui-test.txt", $"PASS devices={count} audio={matches}");
                    }
                    catch (Exception ex) { File.WriteAllText("ui-test.txt", ex.Message); app.Shutdown(1); return; }
                }
                if (args.Contains("--motion")) w.Progress("正在切换，请稍等", "正在重新连接  ·  " + w.TitleText.Text); bool motion = args.Contains("--motion"); await System.Threading.Tasks.Task.Delay(motion ? 35 : 350);
                for (int frame = 0; frame < (motion ? 17 : 1); frame++)
                {
                    var g = (Grid)w.Content;
                    var b = new RenderTargetBitmap((int)g.ActualWidth, (int)g.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                    b.Render(g);
                    var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b));
                    using (var f = File.Create(motion ? $"motion{frame:D2}.png" : "preview.png")) e.Save(f); if (motion) await System.Threading.Tasks.Task.Delay(44);
                }
                app.Shutdown();
            };
        }
        else
        {
            w.SetupTray();
            ThreadPool.RegisterWaitForSingleObject(signal, (_, _) => w.Dispatcher.BeginInvoke(w.Reveal), null, -1, false);
        }
        app.MainWindow = w;
        if (!args.Contains("--tray")) w.Show();
        app.Run();
    }
    public Aura()
    {
        InitializeComponent();
        Start.IsChecked = Registry.GetValue(@"HKEY_CURRENT_USER\" + Run, "AuraAudio", null) != null;
        Advanced.IsEnabled = File.Exists(Driver);
        Refresh(null, null);
        timer.Tick += (_, _) => { if (busy) return; var now = Radio.Scan(); if (now.Count != radio.Count || now.Any(x => !radio.TryGetValue(x.Key, out var v) || v != x.Value)) Refresh(null, null); else UpdateStatus(); };
        IsVisibleChanged += (_, _) => timer.IsEnabled = IsVisible;
        Closing += (_, e) => { if (!quit && tray != null) { e.Cancel = true; Hide(); } };
    }
    void Reveal() { Show(); WindowState = WindowState.Normal; Refresh(null, null); Activate(); }
    void SetupTray()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("打开 Aura Audio", null, (_, _) => Reveal());
        menu.Items.Add("蓝牙设备管理", null, (_, _) => Bluetooth(null, null));
        menu.Items.Add("退出", null, (_, _) => { quit = true; Application.Current.Shutdown(); });
        tray = new Forms.NotifyIcon { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath), Text = "Aura Audio", ContextMenuStrip = menu, Visible = true };
        tray.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) Reveal(); };
        Application.Current.Exit += (_, _) => tray.Dispose();
    }
    static SolidColorBrush Paint(string s) => new((Color)ColorConverter.ConvertFromString(s));
    static Button Tile(string label, bool active) => new() { Content = label, Background = Paint(active ? "#FFFFFF" : "#E9EDEC"), Foreground = Paint(active ? "#13754A" : "#344361"), Padding = new Thickness(13, 12, 13, 12), Margin = new Thickness(0, 0, 6, 5) };
    void Refresh(object sender, RoutedEventArgs args)
    {
        if (busy) return; Hz.Children.Clear(); radio = Radio.Scan(); Devices.Children.Clear(); Choices.Children.Clear();
        var managed = new HashSet<string>();
        var list = new Dictionary<string, string>();
        try
        {
            using var tree = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\BTHENUM");
            foreach (var group in tree?.GetSubKeyNames() ?? [])
            {
                if (!group.StartsWith("{0000110b-", StringComparison.OrdinalIgnoreCase)) continue;
                using var g = tree.OpenSubKey(group);
                foreach (var child in g?.GetSubKeyNames() ?? [])
                {
                    var addr = child.Split('&').Last().Split('_')[0].ToLowerInvariant();
                    if (addr.Length != 12 || !addr.All(Uri.IsHexDigit)) continue;
                    using var paired = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\BTHPORT\Parameters\Devices\" + addr);
                    using var instance = g.OpenSubKey(child);
                    if (paired?.GetValue("Name") is byte[] name)
                    {
                        string key = "0000" + addr;
                        list[key] = System.Text.Encoding.UTF8.GetString(name).TrimEnd('\0');
                        if (string.Equals(instance?.GetValue("Service") as string, "AltA2DP", StringComparison.OrdinalIgnoreCase)) managed.Add(key);
                    }
                }
            }
        }
        catch (Exception) { list.Clear(); }
        if (Only.IsChecked == true) list = list.Where(x => radio.GetValueOrDefault(x.Key).connected).ToDictionary();
        list = list.OrderByDescending(x => radio.GetValueOrDefault(x.Key).connected).ThenBy(x => TypeOf(x.Key, x.Value)).ToDictionary();
        if (!list.ContainsKey(id)) id = list.Keys.FirstOrDefault() ?? "";
        foreach (var (key, label) in list)
        {
            var b = Tile(label, key == id);
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            var row = new DockPanel();
            var glyph = new TextBlock { Text = TypeOf(key, label) switch { 0 => "\uE7F6", 1 => "\uE7F6", 2 => "\uE7F5", _ => "\uE95D" }, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 18, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var icon = new Border { Width = 35, Height = 35, Background = Paint(key == id ? "#DCF7E7" : "#F9FBFA"), CornerRadius = new CornerRadius(12), Child = glyph, Margin = new Thickness(0, 0, 10, 0) };
            row.Children.Add(icon);
            var lines = new StackPanel();
            lines.Children.Add(new TextBlock { Text = label, TextTrimming = TextTrimming.CharacterEllipsis, FontWeight = FontWeights.SemiBold });
            lines.Children.Add(new TextBlock { Text = types[TypeOf(key, label)] + "  ·  " + Link(key), FontSize = 12, Margin = new Thickness(0, 4, 0, 0), Foreground = Paint(radio.GetValueOrDefault(key).connected ? "#12824B" : "#586864") });
            row.Children.Add(lines); b.Content = row; b.ToolTip = label;
            b.Click += (_, _) => { id = key; Refresh(null, null); }; Devices.Children.Add(b);
        }
        TitleText.Text = list.GetValueOrDefault(id, Only.IsChecked == true ? "没有已连接的设备" : "暂无音频设备");
        Kind.Visibility = id == "" ? Visibility.Collapsed : Visibility.Visible;
        Kind.ToolTip = "点此修改识别类型，仅影响图标和分类";
        Kind.Content = types[TypeOf(id, TitleText.Text)] + "  ▾";

        Reconnect.IsEnabled = id != ""; Reconnect.Content = radio.GetValueOrDefault(id).connected ? "立即重连" : "立即连接"; TitleText.ToolTip = TitleText.Text;
        DrawWave();
        monitor = false; Save.IsEnabled = false;
        Note.Text = "选择编码并保存，重新连接设备后生效。";
        Footer.Text = "关闭窗口后保留在托盘  ·  右键托盘图标可退出";
        Supported.Text = State.Text = "";
        Codec.Text = Rate.Text = Next.Text = "—";
        if (id == "" || !managed.Contains(id))
        {
            State.Text = id == "" ? "请前往蓝牙设置连接设备" : Link(id) + "  ·  Windows 蓝牙音频";
            monitor = false;
            Note.Text = id == "" ? "请检查连接，或关闭仅显示已连接。" : "需要单独安装 Alternative A2DP Driver 并连接耳机。";
            return;
        }
        try
        {
            using var c = Registry.LocalMachine.OpenSubKey(Root + @"\Capability\" + id);
            using var n = Registry.LocalMachine.OpenSubKey(Root + @"\Next\" + id);
            int mask = Read(c, "Codec");
            monitor = true;
            pending = original = Read(n, "Codec"); hz = oldHz = Read(n, Frequency); allowed = Read(c, Frequency); Frequencies();
            Supported.Text = "设备支持   " + string.Join("   ·   ", Formats.Where(x => (mask & x.Key) != 0).Select(x => x.Value)) + ((mask & ~63) != 0 ? "   ·   其他" : "");
            if (!Compatible()) Note.Text = "此驱动版本仅供查看，请在高级设置中修改。";
            foreach (var (code, label) in Formats)
            {
                if ((mask & code) == 0) continue;
                var b = Tile(label, false); b.Tag = code; b.Padding = new Thickness(14, 8, 14, 8);
                b.IsEnabled = Compatible() && original != 0;
                b.Click += (_, _) => { pending = code; Frequencies(); Highlight(); Note.Text = "点击保存偏好，或直接保存并连接。"; };
                Choices.Children.Add(b);
            }
            Highlight(); UpdateStatus();
        }
        catch (Exception) { Note.Text = "无法读取驱动，请检查安装后刷新。"; }
    }
    void Highlight()
    {
        foreach (Button b in Choices.Children)
        {
            bool on = (int)b.Tag == pending;
            b.Background = Paint(on ? "#D9F6E4" : "#F0F3F8"); b.Foreground = Paint(on ? "#0D7541" : "#435169");
        }
        foreach (var b in Hz.Children.OfType<Button>())
        {
            b.Background = Paint((int)b.Tag == hz ? "#D9F6E4" : "#F0F3F8"); b.Foreground = Paint((int)b.Tag == hz ? "#0D7541" : "#435169");
        }
        Save.IsEnabled = pending != original || (pending == 4 && hz != oldHz);
        Reconnect.Content = Save.IsEnabled ? "保存并连接" : radio.GetValueOrDefault(id).connected ? "立即重连" : "立即连接";
        if (SystemParameters.ClientAreaAnimation) Choices.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(.5, 1, TimeSpan.FromMilliseconds(180)));
    }
    void UpdateStatus()
    {
        if (!monitor) return;
        try
        {
            using var c = Registry.LocalMachine.OpenSubKey(Root + @"\Current\" + id);
            using var n = Registry.LocalMachine.OpenSubKey(Root + @"\Next\" + id);
            int rate = Read(c, "Bitrate");
            bool open = Read(c, "Opened") != 0;
            State.Text = Link(id) + (Read(c, "ScoActive") != 0 ? "  ·  通话中" : open ? "  ·  音频流已打开" : "");
            Codec.Text = open ? Format(Read(c, "Codec")) : "—";
            Rate.Text = open && rate > 0 ? (rate >= 10000 ? rate / 1000.0 : rate).ToString("0.#") + " kbps" : "—";
            Next.Text = Format(Read(n, "Codec")) + (Read(n, "Codec") == 4 ? Read(n, Frequency) switch { 4 => " · 96 kHz", 8 => " · 88.2 kHz", 16 => " · 48 kHz", 32 => " · 44.1 kHz", _ => "" } : "");
            if (Read(n, "Codec") != original || (pending == 4 && Read(n, Frequency) != oldHz)) { Save.IsEnabled = false; Note.Text = "外部配置已变化，请刷新。"; }
        }
        catch (Exception) { State.Text = "读取失败，请刷新"; Codec.Text = Rate.Text = Next.Text = "—"; }
    }
    internal static void Commit(RegistryKey root, string device, int before, int after, int expected = 0, int target = 0)
    {
        using var c = root.OpenSubKey(@"Capability\" + device);
        using var n = root.OpenSubKey(@"Next\" + device, RegistryKeyPermissionCheck.ReadWriteSubTree, System.Security.AccessControl.RegistryRights.ReadKey | System.Security.AccessControl.RegistryRights.SetValue);
        if (n == null || before == 0 || Read(n, "Codec") != before || !Formats.ContainsKey(after) || (Read(c, "Codec") & after) == 0) throw new InvalidOperationException();
        var old = Read(n, Frequency);
        bool change = after == 4 && target != 0 && target != old;
        if (after == 4 && target != 0 && (old != expected || target is not (4 or 8 or 16 or 32) || (Read(c, Frequency) & target) == 0)) throw new InvalidOperationException();
        try
        {
            if (change) n.SetValue(Frequency, target, RegistryValueKind.DWord);
            if (after != before) n.SetValue("Codec", after, RegistryValueKind.DWord);
            if (Read(n, "Codec") != after || (change && Read(n, Frequency) != target)) throw new IOException();
        }
        catch
        {
            if (change && Read(n, Frequency) == target) n.SetValue(Frequency, old, RegistryValueKind.DWord);
            throw;
        }
    }
    bool SavePreference()
    {
        try
        {
            if (!Compatible()) throw new InvalidOperationException();
            using var root = Registry.LocalMachine.OpenSubKey(Root);
            Commit(root, id, original, pending, oldHz, hz);
            original = pending; if (pending == 4) oldHz = hz;
            Highlight(); UpdateStatus(); Note.Text = "已保存。请点击右侧按钮连接设备。";
            return true;
        }
        catch (Exception) { Note.Text = "保存未确认，请刷新或检查高级设置。"; return false; }
    }
    async void Apply(object sender, RoutedEventArgs args)
    {
        if (busy) return;
        Progress("正在保存偏好", TitleText.Text + "  ·  " + Format(pending));
        await System.Threading.Tasks.Task.Delay(400);
        SavePreference(); Finish();
    }

    void Startup(object sender, RoutedEventArgs e)
    {
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(Run);
            if (Start.IsChecked == true) k.SetValue("AuraAudio", "\"" + Environment.ProcessPath + "\" --tray");
            else k.DeleteValue("AuraAudio", false);
        }
        catch (Exception) { Start.IsChecked = Start.IsChecked != true; Footer.Text = "无法修改登录启动设置。"; }
    }
    void Launch(string path) { try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch (Exception) { Footer.Text = "无法打开，请检查系统或驱动安装。"; } }
    void Bluetooth(object s, RoutedEventArgs e) => Launch("ms-settings:bluetooth");
    void Sound(object s, RoutedEventArgs e) => Launch("ms-settings:sound");
    void Config(object s, RoutedEventArgs e) => Launch(Driver);
    Dictionary<string, (bool connected, int type)> radio = new();
    const string Kinds = @"Software\AuraAudio\Types";
    static readonly string[] types = { "头戴耳机", "入耳耳机", "音箱", "音频设备" };
    int TypeOf(string key, string name)
    {
        if (Registry.GetValue(@"HKEY_CURRENT_USER\" + Kinds, key, null) is int v && v >= 0 && v < 4) return v;
        string s = name.ToLowerInvariant();
        if (new[] { "earbud", "airpods pro", "buds", "wf-", "入耳" }.Any(s.Contains)) return 1;
        if (new[] { "speaker", "音箱", "edifier d32", "charge ", "flip " }.Any(s.Contains)) return 2;
        if (s.Contains("wh-") || s.Contains("headphone")) return 0;
        return radio.GetValueOrDefault(key).type switch { 5 => 2, 6 => 0, _ => 3 };
    }
    string Link(string key) => !radio.TryGetValue(key, out var r) ? "状态未知" : r.connected ? "已连接" : "未连接";
    void ChooseKind(object sender, RoutedEventArgs args)
    {
        var menu = new ContextMenu { PlacementTarget = Kind, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        for (int i = -1; i < 4; i++)
        {
            int val = i;
            var item = new MenuItem { Header = i < 0 ? "自动识别" : types[i] };
            item.Click += (_, _) =>
            {
                try
                {
                    using var k = Registry.CurrentUser.CreateSubKey(Kinds);
                    if (val < 0) k.DeleteValue(id, false); else k.SetValue(id, val);
                    Refresh(null, null);
                }
                catch (Exception) { Footer.Text = "无法保存设备类型。"; }
            }; menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }
    void DrawWave()
    {
        Art.Children.Clear();
        if (id == "") return;
        int type = TypeOf(id, TitleText.Text);
        var metal = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, .38) };
        foreach (var (s, v) in new[] { ("#65716E", 0d), ("#E8EEEB", .21), ("#FFFFFF", .36), ("#B1BFBB", .75), ("#768580", 1d) }) metal.GradientStops.Add(new GradientStop(Paint(s).Color, v));
        void Shape(string path, Brush fill, Brush stroke = null, double width = 1)
        {
            Art.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse(path), Fill = fill, Stroke = stroke, StrokeThickness = width, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
        }
        var dark = Paint("#384441");
        var mid = Paint("#74837E");
        var shadow = new System.Windows.Shapes.Ellipse { Width = 120, Height = 9, Fill = dark, Opacity = .24, Effect = new System.Windows.Media.Effects.BlurEffect { Radius = 8 } };
        Canvas.SetTop(shadow, 157); Canvas.SetLeft(shadow, 39); Art.Children.Add(shadow);
        if (type == 0)
        {
            const string band = "M40,105 C11,0 186,0 157,105";
            Shape(band, null, dark, 13); Shape(band, null, metal, 9);
            Shape("M42,94 Q46,82 60,85 L69,89 Q78,94 74,108 L65,141 Q61,152 48,148 L37,143 Q27,137 31,125Z M155,94 Q151,82 137,85 L128,89 Q119,94 123,108 L132,141 Q136,152 149,148 L160,143 Q170,137 166,125Z", dark);
            Shape("M31,95 Q38,77 56,86 Q64,90 60,106 L51,137 Q47,147 34,140 Q19,133 25,114Z M166,95 Q159,77 141,86 Q133,90 137,106 L146,137 Q150,147 163,140 Q178,133 172,114Z", metal, mid);
        }
        else if (type == 1)
        {
            Shape("M74,52 Q107,53 92,76 L69,80Z M125,52 Q92,53 107,76 L130,80Z", dark);
            Shape("M40,72 C20,25 95,19 82,65 Q79,79 61,83 L67,133 Q67,150 51,144Z M159,72 C179,25 104,19 117,65 Q120,79 138,83 L132,133 Q132,150 148,144Z", metal, mid);
            Shape("M44,54 L47,64 M155,54 L152,64", null, dark, 7);
        }
        else
        {
            Shape("M41,40 H158 Q175,40 175,57 V129 Q175,146 158,146 H41 Q24,146 24,129 V57 Q24,40 41,40Z", metal, mid);
            Shape("M44,49 H155 Q166,49 166,61 V124 Q166,136 155,136 H44 Q33,136 33,124 V61 Q33,49 44,49Z", dark);
            for (int x = 42; x < 162; x += 5) Shape($"M{x},58 V126", null, mid, 1);
            Shape("M94,44 H105", null, Paint("#13B46F"), 3);
        }
        if (SystemParameters.ClientAreaAnimation) Art.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(.3, 1, TimeSpan.FromMilliseconds(240)));
    }
}





