using System;
using System.Linq;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using NAudio.Dsp;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

[ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IEndpointVolume
{
    void RegisterControlChangeNotify(IntPtr callback);
    void UnregisterControlChangeNotify(IntPtr callback);
    void GetChannelCount(out uint count);
    void SetMasterVolumeLevel(float db, ref Guid context);
    void SetMasterVolumeLevelScalar(float value, ref Guid context);
    void GetMasterVolumeLevel(out float db);
    void GetMasterVolumeLevelScalar(out float value);
}
sealed class PreviewEq(ISampleProvider source) : ISampleProvider
{
    internal static readonly int[] Hz={60,250,1000,4000,12000};
    public WaveFormat WaveFormat=>source.WaveFormat;
    volatile int[] settings=new int[5];
    int[] applied;
    BiQuadFilter[][] filters;
    float headroom;
    internal void Set(int[] gains)=>settings=gains;
    public int Read(float[] data,int offset,int count)
    {
        var g=settings;
        if(applied!=g)
        {
            filters=Enumerable.Range(0,WaveFormat.Channels).Select(_=>Hz.Select((f,i)=>
                f<WaveFormat.SampleRate*.48 && g[i]!=0 ? BiQuadFilter.PeakingEQ(WaveFormat.SampleRate,f,.9f,g[i]):null).ToArray()).ToArray();
            headroom=(float)Math.Pow(10,-Math.Max(0,g.Max())/20d);
            applied=g;
        }
        int n=source.Read(data,offset,count);
        for(int i=0;i<n;i++){
            float v=data[i+offset]*headroom;
            foreach(var filter in filters[i%filters.Length]) if(filter!=null)v=filter.Transform(v);
            data[i+offset]=Math.Clamp(v,-1,1);
        }
        return n;
    }
}
public partial class Aura
{
    IEndpointVolume volumeDevice;
    readonly Slider[] knobs=new Slider[5];
    readonly TextBlock[] gainLabels=new TextBlock[5];
    int[] Gains=>knobs.Select(k=>(int)Math.Round(k.Value)).ToArray();
    string eqKey;
    int[] savedCurve;
    static int[] BandValues(RegistryKey key)=>Enumerable.Range(0,5).Select(i=>Math.Clamp(Read(key,"Band"+i),-9,9)).ToArray();
    void PreviewState()
    {
        PreviewStatus.Text=T(output?.PlaybackState!=PlaybackState.Playing ? "未在试听" :
            Bypass.IsChecked==true || Gains.All(v=>v==0) ? "原声试听中" : "音效试听中");
    }
    WaveOutEvent output;
    MediaFoundationReader reader;
    PreviewEq fx;
    void Sound(object sender,RoutedEventArgs e)
    {
        if(busy)return;
        SoundPanel.Visibility=Visibility.Visible;
        Side.IsEnabled=MainPane.IsEnabled=false;
        eqKey=Preferences+@"\Equalizer\"+(id==""?"Default":id);
        Volume.ValueChanged-=Adjust;
        VolText.Text=T("音量不可用"); Volume.IsEnabled=false; Volume.Value=0;
        try{
            var end=AudioLink.Find(id).endpoint;
            if(end!=null){
                AudioLink.Audio().GetDevice(end,out var dev);
                Guid iid=typeof(IEndpointVolume).GUID;
                dev.Activate(ref iid,23,IntPtr.Zero,out var result);
                volumeDevice=(IEndpointVolume)result;
                volumeDevice.GetMasterVolumeLevelScalar(out float value);
                Volume.Value=100*value; VolText.Text=$"{Volume.Value:F0}%"; Volume.IsEnabled=true;
                Volume.ValueChanged+=Adjust;
            }
        }catch{volumeDevice=null;}
        FileLabel.Text=""; Bypass.IsChecked=false;
        EqSliders.Children.Clear(); Presets.Children.Clear();
        using var key=Registry.CurrentUser.OpenSubKey(eqKey);
        savedCurve=key==null ? null : BandValues(key);
        for(int i=0;i<5;i++){
            var stack=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center};
            stack.Children.Add(gainLabels[i]=new TextBlock{HorizontalAlignment=HorizontalAlignment.Center});
            knobs[i]=new Slider{Orientation=Orientation.Vertical,Height=96,Minimum=-9,Maximum=9,IsSnapToTickEnabled=true,Value=savedCurve?[i]??0,Margin=new Thickness(0,6,0,6)};
            knobs[i].ValueChanged+=CurveChange;
            stack.Children.Add(knobs[i]);
            stack.Children.Add(new TextBlock{Text=new[]{"60 Hz","250 Hz","1 kHz","4 kHz","12 kHz"}[i],HorizontalAlignment=HorizontalAlignment.Center});
            EqSliders.Children.Add(stack);
        }
        foreach(var (label,values) in new[]{("原声",new int[5]),("低音",new[]{5,3,0,-1,1}),("人声",new[]{-2,-1,3,4,1}),("明亮",new[]{-1,0,1,3,4})}){
            var button=Tile(T(label),false);
            button.Click+=(_,_)=>{Bypass.IsChecked=false;for(int i=0;i<5;i++)knobs[i].Value=values[i];CurveChange(null,null);};
            Presets.Children.Add(button);
        }
        CurveChange(null,null);
    }
    void Adjust(object s,RoutedPropertyChangedEventArgs<double> e)
    {
        try{Guid guid=Guid.Empty; volumeDevice.SetMasterVolumeLevelScalar((float)e.NewValue/100,ref guid); VolText.Text=$"{e.NewValue:F0}%";}
        catch{Volume.IsEnabled=false;VolText.Text=T("音量不可用");}
    }
    void CurveChange(object sender,RoutedEventArgs e)
    {
        int[] g=Gains;
        PreviewState();
        EqStatus.Text=savedCurve!=null && savedCurve.SequenceEqual(g) ? T("音效已保存") : T("尚未保存");
        for(int i=0;i<5;i++)gainLabels[i].Text=$"{g[i]:+0;-0;0} dB";
        if(Bypass.IsChecked==true)g=new int[5];
        fx?.Set(g);
        var path=new StreamGeometry();
        using(var c=path.Open()){
            double Y(int i)=>44-4*g[i];
            c.BeginFigure(new Point(0,Y(0)),false,false);
            c.LineTo(new Point(66,Y(0)),true,true);
            for(int i=1;i<5;i++)c.BezierTo(new Point(132*i,Y(i-1)),new Point(132*i,Y(i)),new Point(132*i+66,Y(i)),true,true);
            c.LineTo(new Point(660,Y(4)),true,true);
        }
        Response.Data=path;
    }
    void SaveCurve(object s,RoutedEventArgs e)=>PersistCurve();
    bool PersistCurve()
    {
        try
        {
            var g=Gains;
            using var key=Registry.CurrentUser.CreateSubKey(eqKey);
            for(int i=0;i<5;i++)key.SetValue("Band"+i,g[i],RegistryValueKind.DWord);
            if(!BandValues(key).SequenceEqual(g))throw new IOException();
            savedCurve=g;
            EqStatus.Text=T("音效已保存");
            return true;
        }
        catch{EqStatus.Text=T("保存失败");return false;}
    }
    void EndSound(object s,RoutedEventArgs e)
    {
        if((savedCurve==null || !savedCurve.SequenceEqual(Gains)) && !PersistCurve())return;
        StopAudio(); volumeDevice=null;
        Side.IsEnabled=MainPane.IsEnabled=true;SoundPanel.Visibility=Visibility.Collapsed;
    }
    void StopAudio()
    {
        var old=output;output=null;old?.Dispose();reader?.Dispose();reader=null;fx=null;PreviewState();
    }
    void StopListen(object s,RoutedEventArgs e){StopAudio();FileLabel.Text="";}
    void Listen(object s,RoutedEventArgs e)
    {
        var picker=new OpenFileDialog{Filter="Audio|*.mp3;*.wav;*.m4a;*.flac;*.aac"};
        if(picker.ShowDialog(this)!=true)return;
        StopAudio();
        try{
            reader=new MediaFoundationReader(picker.FileName);
            fx=new PreviewEq(reader.ToSampleProvider());CurveChange(null,null);
            output=new WaveOutEvent{DesiredLatency=125};
            output.Init(new SampleToWaveProvider16(fx));
            output.PlaybackStopped+=(o,args)=>Dispatcher.InvokeAsync(()=>{if(o==output){StopAudio();FileLabel.Text=args.Exception==null?"":T("试听失败");}});
            output.Play();PreviewState();FileLabel.Text=Path.GetFileName(picker.FileName);
        }catch{StopAudio();FileLabel.Text=T("试听失败");}
    }
    void Export(object s,RoutedEventArgs e)
    {
        var picker=new SaveFileDialog{FileName="EZ Sound EQ.txt",Filter="Equalizer APO|*.txt"};
        if(picker.ShowDialog(this)!=true)return;
        var g=Gains;
        try{File.WriteAllLines(picker.FileName,new[]{$"Preamp: {-Math.Max(0,g.Max())} dB"}.Concat(PreviewEq.Hz.Select((f,i)=>$"Filter {i+1}: ON PK Fc {f} Hz Gain {g[i]} dB Q 0.9")));}
        catch{FileLabel.Text=T("保存失败");}
    }
}
