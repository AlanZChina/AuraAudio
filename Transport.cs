using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using EZVisual;

public partial class Aura
{
    void CodecButton(int code,string label,bool enabled)
    {
        var b=Tile(label,false); b.Tag=code; b.Padding=new Thickness(14,8,14,8);
        b.IsEnabled=enabled && AudioBackend.Writable(mode,code);
        if(code==2 && mode==Backend.Alternative){
            b.ToolTip=T("请在驱动设置中确认 AAC 授权及编码。");
            ToolTipService.SetShowOnDisabled(b,true);
        }
        b.Click+=(_,_)=>{
            if(!AudioBackend.Writable(mode,code))return;
            pending=code; Frequencies(); Highlight();
            Note.Text=T(mode==Backend.Lab?"保存后编码服务会重新协商。":"点击保存偏好，或直接保存并连接。");
        };
        Choices.Children.Add(b);
    }
    void ShowIndependent()
    {
        if(mode==Backend.Lab){
            Supported.Text="EZ Sound Lab   ·   LDAC   ·   AAC   ·   SBC";
            Reconnect.Visibility=Visibility.Collapsed;
            try{
                pending=original=LabAudio.Preference(LabAudio.Folder,id);
                CodecButton(4,"LDAC",true);CodecButton(2,"AAC",true);CodecButton(1,"SBC",true);Highlight();
                Note.Text=T("等待编码服务应用设置。");
            }catch{Note.Text=T("读取失败，请刷新");}
        }else{
            Supported.Text=mode==Backend.Windows ? "Windows   /   A2DP" : "A2DP";
            var option=Tile(T("系统自动"),true);
            option.IsHitTestVisible=false;option.Focusable=false; Choices.Children.Add(option);
            Note.Text=T(mode==Backend.Windows?"Windows 自动协商编码，可测试此耳机。":"未识别驱动，仅检测输出。");
        }
        RefreshIndependent();
    }
    void RefreshIndependent()
    {
        try{
            if(mode==Backend.Lab){
                var info=AudioBackend.Observe(mode,Root,id);
                DisplayStream(info);Next.Text=Format(original);
                if(info.Streaming && info.Codec!=original && !Save.IsEnabled)Note.Text=T("编码与偏好不符，请检查驱动设置。");
                if(info.Streaming && info.Codec==original && !Save.IsEnabled)Note.Text=T("检测到编码流");
                if(!info.Streaming){
                    State.Text=Link(id);
                    if(!Save.IsEnabled)Note.Text=T("未检测到编码服务的数据。");
                }
                return;
            }
            var route=AudioBackend.Route(id);
            Codec.Text=Rate.Text="—"; Next.Text=T("系统自动");
            State.Text=Link(id)+(route.active ? "  ·  "+T(route.isDefault?"默认输出":"其他输出") : "");
            if(route.active && meter!=null)
                Supported.Text=(mode==Backend.Windows?"Windows   /   A2DP":"A2DP")+"   ·   "+T(level>.0001?"检测到音频":"未检测到音频");
            else Supported.Text=mode==Backend.Windows?"Windows   /   A2DP":"A2DP";
        }catch{State.Text=T("读取失败，请刷新");Codec.Text=Rate.Text="—";}
    }
    void DisplayStream(Transport info)
    {
        var status=info.Check(original);
        bool flow=info.Streaming && !info.Call && info.Error==0;
        Codec.Text=flow?Format(info.Codec):"—";
        Rate.Text=flow && info.Kbps>0 ? info.Kbps+" kbps":"—";
        string extra=status switch{
            StreamState.Call=>T("  ·  通话中"),
            StreamState.Error=>"  ·  0x"+info.Error.ToString("X8"),
            StreamState.Waiting=>"",
            _=>"  ·  "+T(level>.0001?"检测到音频":"未检测到音频")
        };
        State.Text=Link(id)+extra;
    }
    async Task<string> VerifyConnection(string key,Backend backend,int expected)
    {
        IPeakMeter check=null;
        var endpoint=AudioLink.Find(key,m=>check=m);
        if(!endpoint.active)return T("未能连接，请在左侧打开蓝牙设置。");
        bool signal=false;
        StreamState status=StreamState.Waiting;
        for(int i=0;i<16;i++){
            await Task.Delay(180);
            if(check!=null && check.GetPeakValue(out float v)>=0 && v>.0001f)signal=true;
            status=AudioBackend.Observe(backend,Root,key).Check(expected);
            if(signal && (backend!=Backend.Alternative || status==StreamState.Ready))break;
        }
        var route=AudioBackend.Route(key);
        if(!route.active)return T("未能连接，请在左侧打开蓝牙设置。");
        if(backend==Backend.Alternative && status!=StreamState.Ready)
            return status switch{
                StreamState.Different=>T("编码与偏好不符，请检查驱动设置。"),
                StreamState.Call=>Link(key)+T("  ·  通话中"),
                StreamState.Error=>T("驱动报告错误，请检查驱动设置。"),
                _=>T("已连接，尚未确认编码。")
            };
        if(!signal)return T(route.isDefault?"已连接，尚未检测到音频。":"已连接，当前默认输出是其他设备。");
        return (backend==Backend.Alternative?Format(expected)+"  ·  ":"")+T("检测到音频");
    }
    async void PlayCheck(object sender,RoutedEventArgs e)
    {
        if(busy||id=="")return;
        var key=id;
        Progress(T("正在播放轻声测试音"),TitleText.Text);
        try{
            var endpoint=AudioLink.Find(key).endpoint ?? throw new IOException();
            await Task.Run(()=>TestTone.Play(endpoint));
            Note.Text=T("测试音已发送，请确认耳机是否有声。");
        }catch{Note.Text=T("测试音发送失败，请检查耳机连接。");}
        finally{Finish();UpdateStatus();}
    }
}

[ComImport,Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IRender
{
    void GetBuffer(uint frames,out IntPtr data);
    void ReleaseBuffer(uint frames,uint flags);
}

internal static class TestTone
{
    internal static float[] Generate(int rate,int channels)
    {
        if(rate is <8000 or >384000 || channels is <1 or >32)throw new NotSupportedException();
        int frames=rate/2;
        float[] data=new float[frames*channels];
        for(int i=0;i<frames;i++){
            double envelope=Math.Min(1,Math.Min(i,frames-1-i)*50d/rate);
            float v=(float)(.035*envelope*Math.Sin(2*Math.PI*523.25*i/rate));
            for(int c=0;c<Math.Min(2,channels);c++)data[i*channels+c]=v;
        }
        return data;
    }
    internal static void Play(string endpoint,bool silent=false)
    {
        AudioLink.Audio().GetDevice(endpoint,out var device);
        Guid iid=typeof(IClient).GUID;
        device.Activate(ref iid,23,IntPtr.Zero,out var obj);
        var client=(IClient)obj;
        IRender render=null;
        bool started=false;
        try{
            client.GetMixFormat(out var format);
            int channels,rate;
            try{
                channels=Marshal.ReadInt16(format,2);rate=Marshal.ReadInt32(format,4);
                ushort tag=(ushort)Marshal.ReadInt16(format);
                if(Marshal.ReadInt16(format,14)!=32 || Marshal.ReadInt16(format,12)!=channels*4 ||
                   !(tag==3 || tag==65534 && Marshal.ReadInt16(format,16)>=22 &&
                       Marshal.PtrToStructure<Guid>(format+24)==new Guid("00000003-0000-0010-8000-00aa00389b71")))
                    throw new NotSupportedException();
                client.Initialize(0,0,1000000,0,format,IntPtr.Zero);
            }finally{Marshal.FreeCoTaskMem(format);}
            var data=Generate(rate,channels);
            if(silent)Array.Clear(data);
            client.GetBufferSize(out uint size);
            iid=typeof(IRender).GUID;
            client.GetService(ref iid,out var output);
            render=(IRender)output;
            long end=Environment.TickCount64+3000;
            int pos=0;
            while(Environment.TickCount64<end){
                client.GetCurrentPadding(out uint queued);
                if(queued==0 && pos==data.Length)return;
                int count=Math.Min((int)(size-queued),(data.Length-pos)/channels);
                if(count>0){
                    render.GetBuffer((uint)count,out var buffer);
                    Marshal.Copy(data,pos,buffer,count*channels);
                    render.ReleaseBuffer((uint)count,0);
                    pos+=count*channels;
                    if(!started){client.Start();started=true;}
                }
                Thread.Sleep(8);
            }
            throw new TimeoutException();
        }finally{
            if(started)client.Stop();
            if(render!=null)Marshal.ReleaseComObject(render);
            Marshal.ReleaseComObject(client);
        }
    }
}
