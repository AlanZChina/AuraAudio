using System;
using Microsoft.Win32;
using System.IO;
using System.Linq;
internal static class Checks
{
    public static void Run()
    {
        RadioSwitch.Check();
        if(AudioBackend.Resolve("BthA2dp")!=Backend.Windows || AudioBackend.Resolve("AltA2DP")!=Backend.Alternative ||
            AudioBackend.Resolve("EzA2dp")!=Backend.Unknown || AudioBackend.Resolve(null)!=Backend.Unknown ||
            AudioBackend.Writable(Backend.Windows,2) || AudioBackend.Writable(Backend.Alternative,2) ||
            !AudioBackend.Writable(Backend.Alternative,4))throw new Exception("Backend isolation");
        if(DriverBinding.Apply("bad","Windows")!=1 || DriverBinding.Apply("bad","Unexpected")!=1)
            throw new Exception("Invalid driver request");
        foreach(var (current,status) in new[]{
            (new Transport(2,160,true),StreamState.Ready),
            (new Transport(2,0,true),StreamState.Waiting),
            (new Transport(2,160,false),StreamState.Waiting),
            (new Transport(1,328,true),StreamState.Different),
            (new Transport(2,160,true,true),StreamState.Call),
            (new Transport(2,160,true,false,1),StreamState.Error)
        }) if(current.Check(2)!=status)throw new Exception("Stream verification");
        foreach(int rate in new[]{44100,48000,96000}){
            var pcm=TestTone.Generate(rate,2);
            if(pcm.Length!=rate || pcm[0]!=0 || pcm[^1]!=0 || pcm.Max()>.036 || pcm.Max()<.03)
                throw new Exception("Tone envelope");
        }
        var tone=new NAudio.Wave.SampleProviders.SignalGenerator(48000,1){Frequency=1000,Gain=.2};
        var eq=new PreviewEq(tone);
        float[] samples=new float[4800];
        double Energy(){
            eq.Read(samples,0,samples.Length);
            double sum=0;for(int i=2400;i<samples.Length;i++)sum+=samples[i]*samples[i];return sum;
        }
        double dry=Energy();eq.Set(new[]{0,0,-9,0,0});
        if(dry<=0 || Energy()>.2*dry)throw new Exception("EQ attenuation");
        eq.Set(new int[5]);if(Math.Abs(Energy()-dry)>.01)throw new Exception("EQ bypass");
        eq.Set(new[]{5,3,0,-1,1});
        double mid=Energy();
        tone.Frequency=60;
        double low=Energy();
        double contrast=10*Math.Log10(low/mid);
        if(!double.IsFinite(contrast) || contrast<4 || contrast>7)throw new Exception("Bass preset");
        var path = @"Software\AuraAudio-Test-" + Guid.NewGuid();
        try
        {
            using (var r = Registry.CurrentUser.CreateSubKey(path))
            {
                using var cap = r.CreateSubKey(@"Capability\fixture");
                using var next = r.CreateSubKey(@"Next\fixture");
                cap.SetValue("LdacSamplingFrequency", 52); next.SetValue("LdacSamplingFrequency", 4); cap.SetValue("Codec", 7); next.SetValue("Codec", 4); next.SetValue("AbrEnable", 1);
            }
            using var root = Registry.CurrentUser.OpenSubKey(path);
            Aura.Commit(root, "fixture", 4, 4, 4, 16); try { Aura.Commit(root, "fixture", 4, 4, 16, 8); throw new Exception("Invalid frequency"); } catch (InvalidOperationException) { }
            try { Aura.Commit(root,"fixture",4,2); throw new Exception("AAC write"); } catch(InvalidOperationException){}
            Aura.Commit(root,"fixture",4,1);
            foreach (var (from, to) in new[] { (4, 1), (1, 8), (1, 3) })
            {
                try { Aura.Commit(root, "fixture", from, to); throw new Exception("Unexpected write"); }
                catch (InvalidOperationException) { }
            }
            using var n = root.OpenSubKey(@"Next\fixture");
            if ((int)n.GetValue("LdacSamplingFrequency") != 16 || (int)n.GetValue("Codec") != 1 || (int)n.GetValue("AbrEnable") != 1) throw new Exception("Invalid result");
        }
        finally { Registry.CurrentUser.DeleteSubKeyTree(path, false); }
    }
}
