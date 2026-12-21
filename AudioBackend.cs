using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

using Microsoft.Win32;
using BluetoothAudioSwitch.Interop;

internal enum Backend { Unknown, Windows, Alternative, Lab }
internal enum StreamState { Waiting, Different, Error, Call, Ready }
internal readonly record struct Transport(int Codec, int Kbps, bool Streaming, bool Call=false, int Error=0)
{
    internal StreamState Check(int expected) =>
        Call ? StreamState.Call : Error!=0 ? StreamState.Error :
        !Streaming || Codec==0 ? StreamState.Waiting :
        expected!=0 && Codec!=expected ? StreamState.Different :
        Kbps<=0 ? StreamState.Waiting : StreamState.Ready;
}

internal static class AudioBackend
{
    internal static Backend Resolve(string service) => service?.ToLowerInvariant() switch
    {
        "btha2dp" => Backend.Windows, "alta2dp" => Backend.Alternative,
        "eza2dp" => Backend.Lab, _ => Backend.Unknown
    };
    internal static bool Writable(Backend mode,int codec) => mode switch
    {
        Backend.Alternative => codec is 1 or 4 or 8 or 16 or 32,
        Backend.Lab => codec is 1 or 2 or 4, _ => false
    };
    internal static Transport Observe(Backend mode,string root,string id)
    {
        if(mode==Backend.Lab) return LabAudio.Status(LabAudio.Folder,id);
        if(mode!=Backend.Alternative)return default;
        using var key=Registry.LocalMachine.OpenSubKey(root+@"\Current\"+id);
        int Get(string label)=>key?.GetValue(label) is int v ? v : 0;
        int rate=Get("Bitrate");
        return new Transport(Get("Codec"),rate>=10000 ? rate/1000 : rate,Get("Opened")!=0,Get("ScoActive")!=0,Get("Error"));
    }
    internal static (bool active,bool isDefault) Route(string key)
    {
        var endpoint=AudioLink.Find(key);
        if(!endpoint.active)return default;
        var audio=AudioLink.Audio();
        audio.GetDefaultAudioEndpoint(EDataFlow.Render,1,out var current);
        current.GetId(out var deviceId);
        return (true,string.Equals(deviceId,endpoint.endpoint,StringComparison.OrdinalIgnoreCase));
    }
}

internal static class LabAudio
{
    internal static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),"EzA2dp");
    static string Address(string id,string separator)
    {
        if(id?.Length!=16 || !id.All(Uri.IsHexDigit))throw new InvalidDataException();
        return string.Join(separator,Enumerable.Range(0,6).Select(i=>id.Substring(4+i*2,2))).ToUpperInvariant();
    }
    static JsonObject Read(string file)
    {
        using var f=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
        if(f.Length>1048576)throw new InvalidDataException();
        return JsonNode.Parse(f)?.AsObject() ?? throw new InvalidDataException();
    }
    internal static Transport Status(string folder,string id)
    {
        string path=Path.Combine(folder,"status",Address(id,"-")+".json");
        var age=DateTime.UtcNow-File.GetLastWriteTimeUtc(path);
        if(age.TotalSeconds is <0 or >5)return default;
        var s=Read(path);
        int codec=s["codec"]?.GetValue<string>() switch {"SBC"=>1,"AAC"=>2,"LDAC"=>4,_=>0};
        return new Transport(codec,s["bitrateKbps"]?.GetValue<int>()??0,s["streaming"]?.GetValue<bool>()==true);
    }
    internal static int Preference(string folder,string id)
    {
        var path=Path.Combine(folder,"settings.json");
        if(!File.Exists(path))return 4;
        return Read(path)["devices"]?[Address(id,":")]?["codec"]?.GetValue<string>() switch
        {
            "SBC"=>1, "AAC"=>2, "LDAC" or null=>4, _=>throw new InvalidDataException()
        };
    }
    internal static void Save(string folder,string id,int before,int target)
    {
        if(!AudioBackend.Writable(Backend.Lab,target))throw new ArgumentException();
        string address=Address(id,":"), path=Path.Combine(folder,"settings.json");
        Directory.CreateDirectory(folder);
        using var guard=new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
        if(Preference(folder,id)!=before)throw new InvalidOperationException();
        JsonObject doc=File.Exists(path)?Read(path):new();
        var devices=(doc["devices"]??=new JsonObject()).AsObject();
        var device=(devices[address]??=new JsonObject()).AsObject();
        device["codec"]=target switch {1=>"SBC",2=>"AAC",_=>"LDAC"};
        string tmp=path+"."+Guid.NewGuid().ToString("N");
        try { File.WriteAllText(tmp,doc.ToJsonString()); File.Move(tmp,path,true); }
        finally { if(File.Exists(tmp))File.Delete(tmp); }
    }
}
