using EZVisual;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Threading;
using System.Text.RegularExpressions;
using Windows.Media.Control;
using Manager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;

public partial class Aura
{
    Manager manager; Session session; bool querying, playing, fullscreen;
    Rect prior;
    Bands bands;
    long frameTime;
    string track = "";
    readonly List<(double time, string text)> lyrics = new();
    readonly DispatcherTimer mediaClock = new() { Interval = TimeSpan.FromMilliseconds(1100) };
    long activity;
    void Controls(bool show)
    {
        var visibility = show ? Visibility.Visible : Visibility.Hidden;
        if (PlayerHeader.Visibility == visibility) return;
        PlayerHeader.Visibility = PlayerControls.Visibility = visibility;
        Deck.Cursor=Scene.Cursor = show ? Cursors.Hand : Cursors.None;
    }
    void InitPlayer()
    {
        if(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\"+Preferences,"KaraokeTheme",0) is int stored)palette=Math.Clamp(stored,0,themes.Length-1);
        AutoLrc.IsChecked = (int?)Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\"+Preferences,"AutoLyrics",1)!=0;
        StateChanged += (_,_) => {
            if(WindowState==WindowState.Minimized){ StopBands(); CancelLookup(); mediaClock.Stop(); ticker.Stop(); timer.Stop(); }
            else if(IsVisible){ ticker.Start(); timer.Start(); mediaClock.Start(); if(Player.IsVisible) StartBands(); ReadSong(); }
        };
        Player.PreviewMouseMove += (_, _) => { activity = Environment.TickCount64; Controls(true); };
        Scene.MouseLeftButtonUp += (_, _) => Cycle(null, null); mediaClock.Tick += (_, _) => ReadSong();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) { mediaClock.Start(); ReadSong(); if (Player.IsVisible) StartBands(); }
            else { mediaClock.Stop(); StopBands(); }
        };
        Closed += (_, _) => { CancelLookup(); StopBands(); StopAudio(); };
        PreviewKeyDown += (_, e) =>
        {
            if(e.Key==Key.K && !e.IsRepeat && Player.IsVisible){ ToggleKaraoke(null,null);e.Handled=true; }
            if (e.Key == Key.Escape)
            {
                if (DriverPanel.IsVisible) CloseDrivers(null,null);
                else if (SoundPanel.IsVisible) EndSound(null,null);
                else if (RadioInfo.IsVisible && !switchingRadio) RadioInfo.Visibility = Visibility.Collapsed;
                else if (LangPopup.IsVisible) LangPopup.Visibility = Visibility.Collapsed;
                else if (Editor.IsVisible) EndEdit(CancelEdit, null);
                else if (fullscreen) Full(null, null);
                else if (Player.IsVisible) Back(null, null);
            }
            if (e.Key == Key.F11 && !DriverPanel.IsVisible && !e.IsRepeat) {
                if(Player.IsVisible) Full(null,null);
                else if(!Editor.IsVisible && !RadioInfo.IsVisible && !LangPopup.IsVisible && !SoundPanel.IsVisible) DirectFull(null,null);
            }
        };
        PreviewMouseDown += (_, _) => { if (LangPopup.IsVisible && !LangPopup.IsMouseOver && !LanguageButton.IsMouseOver && !ThemeButton.IsMouseOver) LangPopup.Visibility = Visibility.Collapsed; };
        ModeText.Text = T("频谱");
    }
    async void ReadSong()
    {
        if (querying || WindowState==WindowState.Minimized) return;
        querying = true;
        try
        {
            manager ??= await Manager.RequestAsync();
            session = manager?.GetCurrentSession();
            var info = session?.GetPlaybackInfo();
            var data = session == null ? null : await session.TryGetMediaPropertiesAsync();
            var key = (data?.Title ?? "") + "|" + data?.Artist + "|" + session?.SourceAppUserModelId;
            if (key != track) { ResetLyrics(); track = key; }
            TrackName.Text = MiniSong.Text = string.IsNullOrWhiteSpace(data?.Title) ? T("暂无播放信息") : data.Title;
            Artist.Text = string.IsNullOrWhiteSpace(data?.Artist) ? T("系统媒体会话") : data.Artist;
            playing = info?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            Play.Content = playing ? "\uE769" : "\uE768";
            Play.IsEnabled = info?.Controls.IsPlayPauseToggleEnabled == true || (playing ? info?.Controls.IsPauseEnabled == true : info?.Controls.IsPlayEnabled == true);
            Prev.IsEnabled = info?.Controls.IsPreviousEnabled == true;
            NextTrack.IsEnabled = info?.Controls.IsNextEnabled == true;
            if (session != null)
            {
                var timeline = session.GetTimelineProperties();
                playRate=info.PlaybackRate??1; seconds = timeline.Position.TotalSeconds;
                double age = (DateTimeOffset.Now - timeline.LastUpdatedTime).TotalSeconds;
                if (playing && age >= 0 && age < 43200) seconds += age * (info.PlaybackRate ?? 1);
                clockStamp = Environment.TickCount64;
                if(data!=null) MatchLyrics(data.Title,data.Artist,timeline.EndTime.TotalSeconds);
            }
        }
        catch
        {
            if(manual || lyrics.Count>0)return;
            ResetLyrics(); session = null; TrackName.Text = MiniSong.Text = T("暂无播放信息"); Artist.Text = T("系统媒体会话");
            Prev.IsEnabled = NextTrack.IsEnabled = Play.IsEnabled = false;
        }
        finally { querying = false; }
    }
    double seconds; long clockStamp;
    async void ControlSong(object sender, RoutedEventArgs e)
    {
        var s = session; if (s == null) return;
        try
        {
            var controls = s.GetPlaybackInfo().Controls;
            bool ok = sender == Prev ? await s.TrySkipPreviousAsync() : sender == NextTrack ? await s.TrySkipNextAsync() : controls.IsPlayPauseToggleEnabled ? await s.TryTogglePlayPauseAsync() : playing ? await s.TryPauseAsync() : await s.TryPlayAsync();
            if (!ok) Lyric.Text = T("播放器未响应");
            ReadSong();
        }
        catch { Lyric.Text = T("播放器未响应"); }
    }
    static List<(double time, string text)> ParseLrc(string[] lines)
    {
        var list = new List<(double time, string text)>();
        int offset = 0;
        foreach (var line in lines)
        {
            var meta = Regex.Match(line, @"\[offset:([+-]?\d+)\]", RegexOptions.IgnoreCase);
            if (meta.Success) int.TryParse(meta.Groups[1].Value, out offset);
            var tags = Regex.Matches(line, @"\[(\d{1,3}):(\d{2})(?:[.:](\d{1,3}))?\]");
            if (tags.Count == 0) continue;
            var last = tags[tags.Count - 1];
            foreach (Match m in tags) list.Add((int.Parse(m.Groups[1].Value) * 60 + int.Parse(m.Groups[2].Value) + int.Parse(m.Groups[3].Value.PadRight(3, '0')) / 1000d, line[(last.Index + last.Length)..].Trim()));
        }
        return list.OrderBy(x => x.time).Select(x => (x.time - offset / 1000d, x.text)).ToList();
    }
    void Lrc(object sender, RoutedEventArgs e)
    {
        var picker = new Microsoft.Win32.OpenFileDialog { Filter = "LRC|*.lrc" };
        if (picker.ShowDialog(this) != true) return;
        try
        {
            if (new FileInfo(picker.FileName).Length > 2000000) throw new IOException();
            var parsed=ParseLrc(File.ReadAllLines(picker.FileName));
            if(parsed.Count==0) throw new FormatException();
            ResetLyrics(); manual=true; lyrics.AddRange(parsed);
            Lyric.Text = T("歌词已载入");
        }
        catch { Lyric.Text = T("请选择带时间戳的 LRC"); }
    }
    void StartBands()
    {
        StopBands(); bands = new Bands(id); frameTime = Environment.TickCount64;
    }
    void StopBands() { bands?.Dispose(); bands = null; }
    void PlayerTick()
    {
        if (!Player.IsVisible) return;
        long now = Environment.TickCount64; if (fullscreen && now - activity > 2800) Controls(false);
        if (bands != null && !bands.failed) bands.Read(Scene.Data);
        else for (int i = 0; i < 64; i++) Scene.Data[i] = peaks[i % 48];
        if(SystemParameters.ClientAreaAnimation){
            double dt=Math.Clamp((now-frameTime)/1000d,0,.09);
            if(singing)Dust.Move(dt);
            if(singing && vinyl)Record.Step(dt,playing,Scene.Data);
            else Scene.Advance(dt);
        }
        frameTime = now;
        ShowLyrics(seconds + (playing ? (now-clockStamp)/1000d*playRate : 0));
    }
    double playRate=1;
    bool singing,vinyl=true;
    int shownLine=int.MinValue;
    void NextStage(object sender,MouseButtonEventArgs e)=>Cycle(null,null);
    void LayoutStage(){
        bool deck=singing && vinyl;
        Deck.Visibility=deck?Visibility.Visible:Visibility.Collapsed;
        Scene.Visibility=deck?Visibility.Collapsed:Visibility.Visible;
        bool tall=singing && Shell.Height>Shell.Width;
        PortraitLyrics.Height=tall?new GridLength(.84,GridUnitType.Star):new GridLength(0);
        System.Windows.Controls.Grid.SetColumnSpan(Scene,singing&&!tall?1:2);
        System.Windows.Controls.Grid.SetColumnSpan(Deck,tall?2:1);
        System.Windows.Controls.Grid.SetColumnSpan(SingPanel,tall?2:1);
        System.Windows.Controls.Grid.SetColumn(SingPanel,tall?0:1);
        System.Windows.Controls.Grid.SetRow(SingPanel,tall?1:0);
        SingPanel.MaxHeight=tall?560:430;
        SingPanel.Margin=tall?new Thickness(46,0,46,30):new Thickness(24,24,10,24);
        SingPrev.TextAlignment=SingNext.TextAlignment=SingLine.TextAlignment=SingAfter.TextAlignment=tall?TextAlignment.Center:TextAlignment.Left;
        CurrentBox.HorizontalAlignment=UpcomingBox.HorizontalAlignment=tall?HorizontalAlignment.Center:HorizontalAlignment.Left;
        SingLine.Width=SingNext.Width=tall?880:510;
        SingLine.FontSize=tall?56:40;
        SingLine.LineHeight=tall?72:51;
        SingNext.FontSize=tall?49:36;
        SingNext.LineHeight=tall?65:48;
        SingPrev.FontSize=SingAfter.FontSize=tall?30:21;
        ModeText.Text=deck?T("黑胶唱片"):T(new[]{"频谱","流光","气泡","光环","钢琴"}[Scene.Mode]);
        Scene.InvalidateVisual();
    }
    void ToggleKaraoke(object sender,RoutedEventArgs args)
    {
        singing=!singing;shownLine=int.MinValue;LayoutStage();
        EffectHint.Visibility=singing?Visibility.Collapsed:Visibility.Visible;
        Atmosphere.Visibility=PaletteButton.Visibility=SingPanel.Visibility=singing?Visibility.Visible:Visibility.Collapsed;
        LyricStrip.Visibility=singing?Visibility.Collapsed:Visibility.Visible;
        KButton.Background=singing?Brushes.Gold:new SolidColorBrush(Color.FromRgb(41,41,45));
        KButton.Foreground=singing?Brushes.Black:Brushes.White;
        if(singing)DressStage();
        activity=Environment.TickCount64;
        Controls(true);
    }
    void ShowLyrics(double pos)
    {
        if(lyrics.Count==0){
            string msg=AutoLrc.IsChecked!=true?T("开启自动歌词或导入 LRC"):
                lookupState.Length>0?lookupState:T("等待播放器提供歌曲信息");
            if(!singing){if(!manual && lookupState.Length>0)Lyric.Text=msg;return;}
            SingPrev.Text=SingNext.Text=SingAfter.Text="";SingLine.Text=msg;shownLine=int.MinValue;return;
        }
        int n=lyrics.FindLastIndex(l=>l.time<=pos);
        string line=n>=0?lyrics[n].text:"",next=n+1<lyrics.Count?lyrics[n+1].text:"";
        if(!singing){Lyric.Text=line;Following.Text=next;return;}
        if(shownLine==n)return;
        string Nearby(int index,int direction){
            while(index>=0 && index<lyrics.Count){
                if(!string.IsNullOrWhiteSpace(lyrics[index].text))return lyrics[index].text;
                index+=direction;
            }
            return "";
        }
        int upcoming=n+1;
        while(upcoming<lyrics.Count && string.IsNullOrWhiteSpace(lyrics[upcoming].text))upcoming++;
        SingPrev.Text=Nearby(n-1,-1);
        SingLine.Text=string.IsNullOrWhiteSpace(line)?"♪  "+T("间奏"):line;
        SingNext.Text=Nearby(upcoming,1);
        SingAfter.Text=Nearby(upcoming+1,1);
        if(SystemParameters.ClientAreaAnimation && shownLine!=int.MinValue && n==shownLine+1){
            var rise=new System.Windows.Media.Animation.DoubleAnimation(24,0,TimeSpan.FromMilliseconds(270)){
                EasingFunction=new System.Windows.Media.Animation.CubicEase{EasingMode=System.Windows.Media.Animation.EasingMode.EaseOut}};
            LineShift.BeginAnimation(TranslateTransform.YProperty,rise);
            SingLine.BeginAnimation(OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(.66,1,TimeSpan.FromMilliseconds(200)));
        }
        shownLine=n;
    }
    void OpenPlayer(object sender, RoutedEventArgs e)
    {
        if (busy) return; activity=Environment.TickCount64; Player.Visibility = Visibility.Visible; MainPane.Visibility = Side.Visibility = Visibility.Hidden;
        ticker.Interval=TimeSpan.FromMilliseconds(16); StartBands(); ReadSong(); LayoutStage(); if(singing)DressStage();
    }
    void Back(object sender, RoutedEventArgs e)
    {
        ticker.Interval=TimeSpan.FromMilliseconds(22); if (fullscreen) Full(null, null); CancelLookup(); StopBands(); Player.Visibility = Visibility.Collapsed; MainPane.Visibility = Side.Visibility = Visibility.Visible;
    }
    void Cycle(object sender, RoutedEventArgs e)
    {
        if(singing && vinyl){vinyl=false;Scene.Mode=0;}
        else if(singing && Scene.Mode==4)vinyl=true;
        else Scene.Mode=(Scene.Mode+1)%5;
        LayoutStage();
        if (SystemParameters.ClientAreaAnimation) Scene.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(.24, 1, TimeSpan.FromMilliseconds(280)));
    }
    void Full(object sender, RoutedEventArgs e)
    {

        if (!fullscreen)
        {
            prior = new Rect(Left, Top, Width, Height);
            var transform = PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice;
            var r = System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle).Bounds;
            Left = r.Left * transform.M11; Top = r.Top * transform.M22; Width = r.Width * transform.M11; Height = r.Height * transform.M22;
            Shell.Width = Math.Max(1050, 718 * Width / Height); Shell.Height = Shell.Width * Height / Width; activity = Environment.TickCount64;
            Shell.Clip = new RectangleGeometry(new Rect(0, 0, Shell.Width, Shell.Height)); Background = Brushes.Black;
            FullBtn.Content = T("退出全屏"); fullscreen = true;
        }
        else
        {
            Controls(true); Shell.Width = 1050; Shell.Height = 718; Left = prior.Left; Top = prior.Top; Width = prior.Width; Height = prior.Height; Background = Brushes.Transparent;
            Shell.Clip = new RectangleGeometry(new Rect(0, 0, 1050, 718), 24, 24); FullBtn.SetResourceReference(System.Windows.Controls.ContentControl.ContentProperty, "全屏"); fullscreen = false;
        }
        LayoutStage();
    }
}
