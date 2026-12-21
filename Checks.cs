using System;
using Microsoft.Win32;
internal static class Checks
{
    public static void Run()
    {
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

