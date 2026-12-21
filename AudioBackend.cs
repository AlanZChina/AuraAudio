using System;
using Microsoft.Win32;
using BluetoothAudioSwitch.Interop;

internal enum Backend { Unknown, Windows, Alternative }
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
        _ => Backend.Unknown
    };
    internal static bool Writable(Backend mode,int codec) => mode switch
    {
        Backend.Alternative => codec is 1 or 4 or 8 or 16 or 32,
        _ => false
    };
    internal static Transport Observe(Backend mode,string root,string id)
    {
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
