using System;
using Microsoft.Win32;
internal static class Checks
{
    public static void Run()
    {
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
            Aura.Commit(root, "fixture", 4, 2);
            foreach (var (from, to) in new[] { (4, 1), (2, 8), (2, 3) })
            {
                try { Aura.Commit(root, "fixture", from, to); throw new Exception("Unexpected write"); }
                catch (InvalidOperationException) { }
            }
            using var n = root.OpenSubKey(@"Next\fixture");
            if ((int)n.GetValue("LdacSamplingFrequency") != 16 || (int)n.GetValue("Codec") != 2 || (int)n.GetValue("AbrEnable") != 1) throw new Exception("Invalid result");
        }
        finally { Registry.CurrentUser.DeleteSubKeyTree(path, false); }
    }
}
