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
    static string Format(int n) => n == 0 ? "—" : Formats.GetValueOrDefault(n, T("其他"));
    static int Read(RegistryKey k, string name) => k?.GetValue(name) is int v ? v : 0;
    static bool Compatible() => Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Luculent Systems\Alternative A2DP Driver", "ProductVersion", null) is int v && v == 0x1090001;
    string id = "";
    bool monitor;
    Backend mode;
    int pending, original;
    Forms.NotifyIcon tray;
    bool quit;
    readonly System.Windows.Threading.DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(3) };
    [STAThread]
    public static void Main(string[] args)
    {
        if(args.Length==3 && args[0]=="--radio-change"){
            Environment.ExitCode=RadioSwitch.Apply(args[1],args[2]);return;
        }
        if(args.Length==3 && args[0]=="--apply-audio"){
            Environment.ExitCode=DriverBinding.Apply(args[1],args[2]);return;
        }
        if (args.Contains("--self-test")) { try { Checks.Run(); } catch (Exception ex) { File.WriteAllText("test-error.txt", ex.ToString()); Environment.ExitCode = 1; } return; }
        if(args.Contains("--lyric-check")){
            var body=SearchLyrics("Coldplay - Yellow (Official Video)","Coldplay",271,CancellationToken.None).GetAwaiter().GetResult();
            File.WriteAllText("lyrics-test.txt","lines="+ParseLrc(body.Split('\n')).Count); return;
        }
        bool preview = args.Contains("--preview");
        using var mutex = new Mutex(true, @"Local\EZSound.Control.v3", out bool first);
        using var signal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\EZSound.Show.v3");
        if (!first && !preview) { signal.Set(); return; }
        var app = new Application();
        var w = new Aura();
        if (preview)
        {
            w.ContentRendered += async (_, _) =>
            {
                if(args.Contains("--drivers")){
                    w.Config(null,null);
                    if(args.Contains("--online"))w.OnlineTab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    await System.Threading.Tasks.Task.Delay(600);
                }
                if(args.Contains("--aac-guide")){
                    int before=w.pending;
                    w.Choices.Children.OfType<Button>().Single(b=>b.Tag is 2).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    if(!w.DriverPanel.IsVisible || before!=w.pending){app.Shutdown(1);return;}
                }
                if(args.Contains("--silent-test"))
                {
                    try
                    {
                        string target=w.id;
                        var endpoint=AudioLink.Find(target);
                        if(!endpoint.active)throw new IOException("Endpoint inactive");
                        AudioLink.Control(endpoint.filter);
                        await System.Threading.Tasks.Task.Run(()=>TestTone.Play(endpoint.endpoint,true));
                        var result=await w.VerifyConnection(target,w.mode,w.original);
                        File.WriteAllText("route-test.txt",$"Render buffer drained. Backend={w.mode}, {result}");
                    }
                    catch(Exception ex){File.WriteAllText("route-test.txt",ex.ToString());app.Shutdown(1);return;}
                }
                if(args.Contains("--eq-check"))
                {
                    string real=w.id,test="Test-"+Guid.NewGuid().ToString("N");
                    try{
                        w.id=test;w.Sound(null,null);
                        ((Button)w.Presets.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        w.Bypass.IsChecked=true;w.CurveChange(null,null);
                        w.SaveEq.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        if(w.EqStatus.Text!=T("音效已保存")) throw new Exception("Save EQ");
                        w.EndSound(null,null);
                        w.Sound(null,null);
                        if(!w.Gains.SequenceEqual(new[]{5,3,0,-1,1}) || w.Bypass.IsChecked==true)throw new Exception("Reload EQ");
                        w.EndSound(null,null);
                    }finally{Registry.CurrentUser.DeleteSubKey(Preferences+@"\Equalizer\"+test,false);w.id=real;}
                    w.Sound(null,null);
                }
                if (args.Contains("--sound")) {
                    w.Sound(null,null);
                    ((Button)w.Presets.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
                if (args.Contains("--direct"))
                {
                    w.QuickFull.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    await System.Threading.Tasks.Task.Delay(350);
                    if(!w.fullscreen || !w.Player.IsVisible) throw new Exception("Quick full screen");
                    w.Back(null,null);
                    w.LeftCard.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,Environment.TickCount,System.Windows.Input.MouseButton.Left){RoutedEvent=MouseLeftButtonUpEvent});
                    await System.Threading.Tasks.Task.Delay(350);
                    if(!w.fullscreen || !w.Player.IsVisible) throw new Exception("Card full screen");
                    w.Back(null,null);
                }
                if (args.Contains("--panel")) w.ToggleTheme(null, null);
                if (args.Contains("--menu")) w.OpenLanguages(w.LanguageButton, null);
                if (args.Contains("--radio")) w.RadioDetails(null, null);
                if(args.Contains("--pair-demo")){
                    await System.Threading.Tasks.Task.Delay(600);
                    var sample=new Hardware.Adapter(@"USB\VID_DEMO&PID_0001\TEST","Bluetooth","USB Bluetooth · Demo","","","—","",false,22,true);
                    var list=w.adapters.Append(sample).ToArray();
                    w.arrivals.Add(sample.id);w.RenderAdapters(list);
                    ((Button)w.AdapterList.Children[list.Length-1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    if(w.selectedRadio!=sample.id || !w.RadioApply.IsVisible)throw new Exception("Radio selection");
                }
                if (args.Contains("--player"))
                {
                    if (args.Contains("--testfull"))
                    {
                        w.Full(null, null);
                        await System.Threading.Tasks.Task.Delay(250);
                        if (!w.fullscreen || w.ActualWidth < 1000) throw new Exception("Fullscreen");
                        w.Full(null, null);
                    }
                    w.OpenPlayer(null, null);
                    for (int i = 0; i < args.Count(a => a == "--cycle"); i++) w.Cycle(null, null);
                    await System.Threading.Tasks.Task.Delay(1600);
                    if(args.Contains("--sing")){
                        w.mediaClock.Stop();
                        w.ResetLyrics();w.manual=true;
                        w.lyrics.AddRange(ParseLrc(new[]{"[00:00.00]城市的灯慢慢亮起","[00:03.00]跟着节拍，唱出你的声音","[00:07.00]让每个音符落在星光里","[00:11.00]夜色里传来熟悉的旋律"}));
                        w.playing=false;w.seconds=5;
                        w.KButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        w.ShowLyrics(5);
                        if(args.Contains("--palettes")){
                            for(int pi=0;pi<4;pi++){
                                await System.Threading.Tasks.Task.Delay(450);
                                var image=new RenderTargetBitmap(1050,718,96,96,PixelFormats.Pbgra32);
                                image.Render(w.Shell);
                                var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(image));
                                using var file=File.Create($"palette{w.palette}.png");enc.Save(file);
                                w.PaletteButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                            }
                        }
                        if(w.SingPrev.Text!=w.lyrics[0].text || w.SingAfter.Text!=w.lyrics[3].text || w.SingLine.Text!=w.lyrics[1].text || w.SingNext.Text!=w.lyrics[2].text)throw new Exception("Karaoke timing");
                    }
                    if(args.Contains("--deck-test")){
                        w.playing=true;w.clockStamp=Environment.TickCount64;w.seconds=5;
                        if(args.Contains("--wide"))w.Full(null,null);
                        for(int f=0;f<14;f++){
                            await System.Threading.Tasks.Task.Delay(185);
                            var image=new RenderTargetBitmap((int)w.Shell.ActualWidth,(int)w.Shell.ActualHeight,96,96,PixelFormats.Pbgra32);
                            image.Render(w.Shell);
                            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(image));
                            using var file=File.Create($"deck{f:D2}.png");enc.Save(file);
                        }
                        w.Cycle(null,null);
                        if(w.Deck.IsVisible || !w.Scene.IsVisible)throw new Exception("Stage change");
                        for(int i=0;i<5;i++)w.Cycle(null,null);
                        if(!w.Deck.IsVisible)throw new Exception("Vinyl cycle");
                    }
                    if(args.Contains("--measure")){
                        w.Full(null,null);
                        var times=new List<long>();
                        void CountFrame(object o,EventArgs e)=>times.Add(Environment.TickCount64);
                        System.Windows.Media.CompositionTarget.Rendering+=CountFrame;
                        await System.Threading.Tasks.Task.Delay(2600);
                        System.Windows.Media.CompositionTarget.Rendering-=CountFrame;
                        File.WriteAllText("frames8.txt",string.Join(",",times));
                        w.Full(null,null);
                    }
                    File.WriteAllText("player-test.txt", $"media={w.session != null} controls={w.Play.IsEnabled} spectrum={w.bands?.failed == false} max={w.Scene.Data.Max()}");
                }
                if (args.Contains("--editor"))
                {
                    w.ChooseKind(null, null);
                    if (w.Models.Children.Count == 21 && args.Contains("--green")) ((Button)w.Swatches.Children[3]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
                if (args.Contains("--exercise"))
                {
                    try
                    {
                        foreach (var (model, expected) in new[] { ("WH-1000XM5", 6), ("WH-1000XM4", 7), ("WH-1000XM6", 8), ("WF-1000XM5", 9), ("My AirPods Pro", 10), ("AirPods", 11), ("AirPods Max", 12), ("Bose QC Ultra Earbuds", 13), ("EDIFIER D32", 14), ("WH-CH720N",15),("WH-CH520",16),("Beats Studio Pro",17),("WF-1000XM4",18),("LinkBuds",19),("OpenRun",20),("Unknown", 3) })
                        {
                            if (w.TypeOf("test-model", model) != expected) throw new Exception("Model matching: " + model);
                        }
                        for (int m = 0; m < shapes.Length; m++) for (int c = 0; c < colors.Length; c++) Picture(m, c, 40);
                        var lrc = ParseLrc(new[] { "[offset:50]", "[00:02.50][00:04.123]sample" });
                        if (lrc.Count != 2 || Math.Abs(lrc[1].time - 4.073) > .001) throw new Exception("LRC sync");
                        for (int m = 0; m < shapes.Length; m++) for (int i = 0; i <= 12; i++)
                        {
                            using var source = typeof(Aura).Assembly.GetManifestResourceStream($"AuraAudio.Spin.{shapes[m]}-{i:D2}.png");
                            if (source == null) throw new Exception("Missing orbit frame");
                        }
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
                        if (count > 0)
                        {
                            var real = w.id;
                            string sample = "test-" + Guid.NewGuid();
                            try
                            {
                                w.ChooseKind(null, null);
                                ((Button)w.Models.Children[18]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                                ((Button)w.Swatches.Children[4]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                                w.id = sample;
                                w.EndEdit(null, null);
                                if (w.TypeOf(sample, "") != 5 || w.ColorOf(sample) != 4) throw new Exception("Appearance test failed");
                            }
                            finally
                            {
                                foreach (var path in new[] { Kinds, Tint })
                                {
                                    using var k = Registry.CurrentUser.OpenSubKey(path, true);
                                    k?.DeleteValue(sample, false);
                                }
                                w.id = real; w.Refresh(null, null);
                            }
                        }
                        File.WriteAllText("ui-test.txt", $"PASS devices={count} audio={matches}");
                    }
                    catch (Exception ex) { File.WriteAllText("ui-test.txt", ex.Message); app.Shutdown(1); return; }
                }
                if (args.Contains("--meter"))
                {
                    for (int i = 0; i < 16; i++)
                    {
                        await System.Threading.Tasks.Task.Delay(90);
                        File.AppendAllText("meter.txt", $"{(w.meter != null)} {w.level}\n");
                    }
                }
                if (args.Contains("--cinema"))
                {
                    w.OpenPlayer(null, null); w.Full(null, null); await System.Threading.Tasks.Task.Delay(3200);
                }
                if (args.Contains("--showcase"))
                {
                    w.OpenPlayer(null, null);
                    await System.Threading.Tasks.Task.Delay(1100);
                    for (int q = 0; q < 5; q++)
                    {
                        for (int j = 0; j < 19; j++)
                        {
                            await System.Threading.Tasks.Task.Delay(65);
                            var snap = new RenderTargetBitmap(1050, 718, 96, 96, PixelFormats.Pbgra32);
                            snap.Render(w.Shell); var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(snap));
                            using var file = File.Create($"scene{q * 19 + j:D2}.png"); png.Save(file);
                        }
                        w.Cycle(null, null);
                    }
                    w.Back(null, null);
                }
                if (args.Contains("--motion")) w.Progress(T("正在切换，请稍等"), T("正在重新连接  ·  ") + w.TitleText.Text); bool capture = args.Contains("--wave"); bool motion = args.Contains("--motion") || capture; await System.Threading.Tasks.Task.Delay(motion ? 35 : 350);
                for (int frame = 0; frame < (capture ? 36 : motion ? 17 : 1); frame++)
                {
                    var g = w.Shell;
                    var b = new RenderTargetBitmap((int)g.ActualWidth, (int)g.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                    b.Render(g);
                    var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b));
                    using (var f = File.Create(capture ? $"wave{frame:D2}.png" : motion ? $"motion{frame:D2}.png" : "preview.png")) e.Save(f); if (motion) await System.Threading.Tasks.Task.Delay(44);
                }
                app.Shutdown();
            };
        }
        else
        {
            w.SetupTray();
            if(args.Contains("--karaoke"))
                w.Loaded += (_,_) => { w.OpenPlayer(null,null); if(!w.singing)w.ToggleKaraoke(null,null); };
            ThreadPool.RegisterWaitForSingleObject(signal, (_, _) => w.Dispatcher.BeginInvoke(w.Reveal), null, -1, false);
        }
        app.MainWindow = w;
        if (args.Contains("--installed")) w.Footer.Text = T("安装成功，已创建桌面快捷方式。");
        if (!args.Contains("--tray")) w.Show();
        app.Run();
    }
    public Aura()
    {
        InitializeComponent(); InitMeter(); InitLanguage(); InitTheme(); InitPlayer(); Loaded+=(_,_)=>LoadRadio();
        Start.IsChecked = Registry.GetValue(@"HKEY_CURRENT_USER\" + Run, "AuraAudio", null) != null;
        Refresh(null, null);
        timer.Tick += (_, _) => { if (busy || switchingRadio || Player.IsVisible || DriverPanel.IsVisible) return; LoadRadio(false); var now = Radio.Scan(); if (now.Count != radio.Count || now.Any(x => !radio.TryGetValue(x.Key, out var v) || v != x.Value)) Refresh(null, null); else { UpdateStatus(); BindMeter(); } };
        IsVisibleChanged += (_, _) => timer.IsEnabled = IsVisible;
        Closing += (_, e) => { if (!quit && tray != null) { e.Cancel=true; Minimize(null,null); } };
    }
    void Reveal() { Show(); WindowState = WindowState.Normal; Refresh(null, null); Activate(); }
    void SetupTray()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(T("打开 EZSOUND"), null, (_, _) => Reveal());
        menu.Items.Add(T("蓝牙设备管理"), null, (_, _) => Bluetooth(null, null));
        menu.Items.Add(T("退出"), null, (_, _) => { quit = true; Application.Current.Shutdown(); });
        tray = new Forms.NotifyIcon { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath), Text = "EZSOUND", ContextMenuStrip = menu, Visible = true };
        tray.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) Reveal(); };
        Application.Current.Exit += (_, _) => tray.Dispose();
    }
    static SolidColorBrush Paint(string s) => new((Color)ColorConverter.ConvertFromString(Shade(s)));
    static Button Tile(string label, bool active) => new() { Content = label, Background = Paint(active ? "#353432" : "#1A1A1D"), Foreground = Paint(active ? "#FFDB40" : "#E1E1E6"), Padding = new Thickness(13, 12, 13, 12), Margin = new Thickness(0, 0, 6, 5) };
    void Refresh(object sender, RoutedEventArgs args)
    {
        if (busy) return; Hz.Children.Clear(); radio = Radio.Scan(); Devices.Children.Clear(); Choices.Children.Clear();
        var handlers = new Dictionary<string,Backend>();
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
                        handlers[key]=AudioBackend.Resolve(instance?.GetValue("Service") as string);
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
            var glyph = Picture(TypeOf(key, label), ColorOf(key), 39);
            var icon = new Border { Width = 42, Height = 42, Background = Paint(key == id ? "#FBDC5C" : "#C2C2C5"), CornerRadius = new CornerRadius(12), Child = glyph, Margin = new Thickness(0, 0, 10, 0) };
            row.Children.Add(icon);
            var lines = new StackPanel();
            lines.Children.Add(new TextBlock { Text = label, TextTrimming = TextTrimming.CharacterEllipsis, FontWeight = FontWeights.SemiBold });
            lines.Children.Add(new TextBlock { Text = Category(TypeOf(key, label)) + "  ·  " + Link(key), FontSize = 12, Margin = new Thickness(0, 4, 0, 0), Foreground = Paint(radio.GetValueOrDefault(key).connected ? "#FFD83D" : "#B6B6BB") });
            row.Children.Add(lines); b.Content = row; b.ToolTip = label;
            b.Click += (_, _) => { id = key; Refresh(null, null); }; Devices.Children.Add(b);
        }
        TitleText.Text = list.GetValueOrDefault(id, Only.IsChecked == true ? T("没有已连接的设备") : T("暂无音频设备"));
        Kind.Visibility = id == "" ? Visibility.Collapsed : Visibility.Visible;
        Kind.ToolTip = T("设备外观");
        Kind.Content = Category(TypeOf(id, TitleText.Text)) + "";

        TestOutput.IsEnabled=id!="";Reconnect.Visibility=Visibility.Visible;
        Reconnect.IsEnabled = id != ""; Reconnect.Content = radio.GetValueOrDefault(id).connected ? T("立即重连") : T("立即连接"); TitleText.ToolTip = TitleText.Text; BindMeter();
        DrawWave();
        monitor = false; Save.IsEnabled = false;
        Note.Text = T("选择编码并保存，重新连接设备后生效。");
        Footer.Text = T("关闭窗口时最小化  ·  右键托盘图标可退出");
        Supported.Text = State.Text = "";
        Codec.Text = Rate.Text = Next.Text = "—";
        mode=handlers.GetValueOrDefault(id);
        if(Environment.GetCommandLineArgs().Contains("--preview")){
            if(Environment.GetCommandLineArgs().Contains("--native"))mode=Backend.Windows;
            if(Environment.GetCommandLineArgs().Contains("--unknown"))mode=Backend.Unknown;
        }
        bool external=mode==Backend.Alternative;
        ModeLabel.Text=id==""?"":T(external?"增强模式":mode==Backend.Windows?"基础模式":"仅检测");
        Save.Visibility=external ? Visibility.Visible : Visibility.Collapsed;
        pending=original=hz=oldHz=allowed=0;
        if(id==""){
            State.Text=Note.Text=T("请前往蓝牙设置连接设备");
            return;
        }
        if(!external){
            ShowIndependent();
            return;
        }
        try
        {
            using var c = Registry.LocalMachine.OpenSubKey(Root + @"\Capability\" + id);
            using var n = Registry.LocalMachine.OpenSubKey(Root + @"\Next\" + id);
            int mask = Read(c, "Codec");
            if(c==null || n==null || mask==0)throw new InvalidOperationException();
            monitor = true;
            pending = original = Read(n, "Codec"); hz = oldHz = Read(n, Frequency); allowed = Read(c, Frequency); Frequencies();
            Supported.Text = T("设备支持   ") + string.Join("   ·   ", Formats.Where(x => (mask & x.Key) != 0).Select(x => x.Value)) + ((mask & ~63) != 0 ? T("   ·   其他") : "");
            if (!Compatible()) Note.Text = T("此驱动版本仅供查看，请在驱动设置中修改。");
            foreach (var (code, label) in Formats)
            {
                if ((mask & code) == 0) continue;
                CodecButton(code,label,Compatible() && original!=0);
            }
            Highlight(); UpdateStatus();
            if((mask&2)!=0 && Compatible())Note.Text=T("AAC 请在驱动设置中启用。");
        }
        catch (Exception) { Note.Text = T("无法读取驱动，请检查安装后刷新。"); }
    }
    void Highlight()
    {
        foreach (Button b in Choices.Children)
        {
            bool on = (int)b.Tag == pending;
            b.Background = Paint(on ? "#FFD73D" : "#303034"); b.Foreground = Paint(on ? "#151516" : "#DDDEE3");
        }
        foreach (var b in Hz.Children.OfType<Button>())
        {
            b.Background = Paint((int)b.Tag == hz ? "#FFD73D" : "#303034"); b.Foreground = Paint((int)b.Tag == hz ? "#151516" : "#DDDEE3");
        }
        Save.IsEnabled = pending != original || (pending == 4 && hz != oldHz);
        Reconnect.Content = Save.IsEnabled ? T("保存并连接") : radio.GetValueOrDefault(id).connected ? T("立即重连") : T("立即连接");
        if (SystemParameters.ClientAreaAnimation) Choices.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(.5, 1, TimeSpan.FromMilliseconds(180)));
    }
    void UpdateStatus()
    {
        if(mode!=Backend.Alternative && id!=""){ RefreshIndependent(); return; }
        if (!monitor) return;
        try
        {
            using var n = Registry.LocalMachine.OpenSubKey(Root + @"\Next\" + id);
            DisplayStream(AudioBackend.Observe(mode,Root,id));
            Next.Text = Format(Read(n, "Codec")) + (Read(n, "Codec") == 4 ? Read(n, Frequency) switch { 4 => " · 96 kHz", 8 => " · 88.2 kHz", 16 => " · 48 kHz", 32 => " · 44.1 kHz", _ => "" } : "");
            if (Read(n, "Codec") != original || (pending == 4 && Read(n, Frequency) != oldHz)) { Save.IsEnabled = false; Note.Text = T("外部配置已变化，请刷新。"); }
        }
        catch (Exception) { State.Text = T("读取失败，请刷新"); Codec.Text = Rate.Text = Next.Text = "—"; }
    }
    internal static void Commit(RegistryKey root, string device, int before, int after, int expected = 0, int target = 0)
    {
        using var c = root.OpenSubKey(@"Capability\" + device);
        using var n = root.OpenSubKey(@"Next\" + device, RegistryKeyPermissionCheck.ReadWriteSubTree, System.Security.AccessControl.RegistryRights.ReadKey | System.Security.AccessControl.RegistryRights.SetValue);
        if (!AudioBackend.Writable(Backend.Alternative,after) || n == null || before == 0 || Read(n, "Codec") != before || !Formats.ContainsKey(after) || (Read(c, "Codec") & after) == 0) throw new InvalidOperationException();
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
            if (after!=before && Read(n,"Codec")==after) n.SetValue("Codec",before,RegistryValueKind.DWord);
            if (change && Read(n, Frequency) == target) n.SetValue(Frequency, old, RegistryValueKind.DWord);
            throw;
        }
    }
    bool SavePreference()
    {
        try
        {
            if (mode!=Backend.Alternative || !Compatible()) throw new InvalidOperationException();
            using var root = Registry.LocalMachine.OpenSubKey(Root);
            Commit(root, id, original, pending, oldHz, hz);
            original = pending; if (pending == 4) oldHz = hz;
            Highlight(); UpdateStatus(); Note.Text = T("已保存。请点击右侧按钮连接设备。");
            return true;
        }
        catch (Exception) { Note.Text = T("保存未确认，请刷新或检查驱动设置。"); return false; }
    }
    async void Apply(object sender, RoutedEventArgs args)
    {
        if (busy) return;
        Progress(T("正在保存偏好"), TitleText.Text + "  ·  " + Format(pending));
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
        catch (Exception) { Start.IsChecked = Start.IsChecked != true; Footer.Text = T("无法修改登录启动设置。"); }
    }
    void Launch(string path) { try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch (Exception) { Footer.Text = T("无法打开，请检查系统或驱动安装。"); } }
    void Bluetooth(object s, RoutedEventArgs e) => Launch("ms-settings:bluetooth");

    Dictionary<string, (bool connected, int type)> radio = new();
    const string Kinds = @"Software\AuraAudio\Types";
    static string[] types => new[] { T("头戴耳机"), T("入耳耳机"), T("音箱"), T("通用音频"), T("无线豆式"), T("耳挂式"), "WH-1000XM5", "WH-1000XM4", "WH-1000XM6", "WF-1000XM5", "AirPods Pro", "AirPods", "AirPods Max", "QC Ultra Buds", "EDIFIER D32", "WH-CH720N", "WH-CH520", "Beats Studio Pro","WF-1000XM4","LinkBuds","OpenRun" };
    int TypeOf(string key, string name)
    {
        if (Registry.GetValue(@"HKEY_CURRENT_USER\" + Kinds, key, null) is int v && v >= 0 && v < shapes.Length) return v;
        string s = name.ToLowerInvariant();
        var token = string.Concat(s.Where(char.IsLetterOrDigit));
        if(token.Contains("whch720n"))return 15;
        if(token.Contains("whch520"))return 16;
        if(token.Contains("beatsstudiopro"))return 17;
        if(token.Contains("wf1000xm4"))return 18;
        if(token.Contains("wfl900")||token=="linkbuds")return 19;
        if(token.Contains("openrun"))return 20;
        if (token.Contains("wh1000xm5")) return 6;
        if (token.Contains("wh1000xm4")) return 7;
        if (token.Contains("wh1000xm6")) return 8;
        if (token.Contains("wf1000xm5")) return 9;
        if (token.Contains("airpodspro")) return 10;
        if (token.Contains("airpodsmax")) return 12;
        if (token.Contains("airpods")) return 11;
        if (token.Contains("qcultraearbuds") || token.Contains("quietcomfortultraearbuds")) return 13;
        if (token.Contains("edifierd32")) return 14;
        if (s.Contains("earhook") || s.Contains("powerbeats")) return 5;
        if (s.Contains("galaxy buds") || s.Contains("wf-") || s.Contains("qc ultra earbuds")) return 4;
        if (new[] { "earbud", "airpods pro", "buds", "wf-", "入耳" }.Any(s.Contains)) return 1;
        if (new[] { "speaker", "音箱", "edifier d32", "charge ", "flip " }.Any(s.Contains)) return 2;
        if (s.Contains("wh-") || s.Contains("headphone")) return 0;
        return radio.GetValueOrDefault(key).type switch { 5 => 2, 6 => 0, _ => 3 };
    }
    string Category(int n) => types[n switch { 6 or 7 or 8 or 12 or 15 or 16 or 17 => 0, 9 or 13 or 18 or 19 => 4,20=>5, 10 or 11 => 1, 14 => 2, _ => n }];
    string Link(string key) => !radio.TryGetValue(key, out var r) ? T("状态未知") : r.connected ? T("已连接") : T("未连接");
}
