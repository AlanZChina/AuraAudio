using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using A = Hardware.Adapter;

internal static class RadioSwitch
{
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out uint node, string id, int flags);
    [DllImport("cfgmgr32.dll")] static extern int CM_Enable_DevNode(uint node, uint flags);
    [DllImport("cfgmgr32.dll")] static extern int CM_Disable_DevNode(uint node, uint flags);
    static bool Set(string id, bool enable)
    {
        if (CM_Locate_DevNodeW(out uint dev, id, 0) != 0) return false;
        const uint CM_DISABLE_PERSIST = 0x8;
        return (enable ? CM_Enable_DevNode(dev, 0) : CM_Disable_DevNode(dev, CM_DISABLE_PERSIST)) == 0;
    }
    internal static bool Ready(A a) => a != null && a.active && a.problem == 0 && a.protocol != "";
    internal static bool Allowed(A a) => a != null && a.manage && (a.problem is 0 or 22 or 31 or 10 or 43);
    internal static int Apply(string before, string after)
    {
        using var gate = new Mutex(false, @"Local\EZSOUND.RadioChange");
        if (!gate.WaitOne(0)) return 1;
        try { return Change(before, after, Hardware.Read, Set, () => Thread.Sleep(450)); }
        catch { return 1; }
        finally { gate.ReleaseMutex(); }
    }
    internal static int Change(string before, string after, Func<A[]> read, Func<string, bool, bool> set, Action wait)
    {
        A[] initial = read();
        var origin = initial.SingleOrDefault(a => a.id == before);
        var target = initial.SingleOrDefault(a => a.id == after);
        if (before == after || !Allowed(target) || target.active ||
           (before != "-" && (!Allowed(origin) || !Ready(origin))) ||
           initial.Any(a => a.id != before && (Ready(a) || a.active))) return 1;
        bool touched = false, changed = false;
        bool Poll(Func<A[], bool> check, int count)
        {
            for (int i = 0; i < count; i++)
            {
                wait();
                try { if (check(read())) return true; } catch { }
            }
            return false;
        }
        bool Success(A[] list) => list.Any(a => a.id == after && Ready(a)) && !list.Any(a => a.id != after && a.active);
        try
        {
            if (origin != null)
            {
                changed = true;
                if (!set(before, false) || !Poll(xs => xs.Any(a => a.id == before && !a.active && a.problem == 22), 8)) throw new InvalidOperationException();
            }
            var latest = read();
            var candidate = latest.SingleOrDefault(a => a.id == after);
            if (!Allowed(candidate)) throw new InvalidOperationException();
            if (!Success(latest))
            {
                touched = true;
                if (candidate.problem != 22 && !candidate.active)
                {
                    if (!set(after, false)) throw new InvalidOperationException();
                    wait();
                }
                if (!set(after, true)) throw new InvalidOperationException();
            }
            if (Poll(Success, 20)) { wait(); if (Success(read())) return 0; }
        }
        catch { }
        // Release the failed controller before bringing the original one back.
        try
        {
            if (touched && read().Any(a => a.id == after && Allowed(a))) set(after, false);
        }
        catch { }
        if (changed)
        {
            try { set(before, true); } catch { }
            if (!Poll(xs => xs.Any(a => a.id == before && Ready(a)), 20)) return 3;
        }
        if (touched && target.problem != 22)
        {
            try { if (read().Any(a => a.id == after && Allowed(a))) set(after, true); } catch { }
        }
        if (changed && !Poll(xs => xs.Any(a => a.id == before && Ready(a)), 4)) return 3;
        return changed ? 2 : 1;
    }
    internal static void Check()
    {
        A Sample(string id, bool running) => new(id, "Bluetooth", id, "", running ? "HCI" : "", "", "", running, running ? 0u : 22u, true);
        var single = new[] { Sample("only", false) };
        if (Change("-", "only", () => single, (id, on) => { single[0] = Sample(id, on); return true; }, () => { }) != 0 || !Ready(single[0]))
            throw new Exception("Re-enable original adapter");
        var unsupported = new[] { Sample("first", true), Sample("other", false) with { manage = false } };
        if (Change("first", "other", () => unsupported, (_, _) => throw new Exception(), () => { }) != 1) throw new Exception("Unsupported radio");
        foreach (bool fail in new[] { false, true })
        {
            var radios = new[] { Sample("first", true), Sample("second", false) };
            bool SetFake(string id, bool enable)
            {
                if (fail && enable && id == "second") return false;
                radios[id == "first" ? 0 : 1] = Sample(id, enable); return true;
            }
            if (Change("first", "first", () => radios, SetFake, () => { }) != 1 ||
               Change("first", "missing", () => radios, SetFake, () => { }) != 1 ||
               Change("first", "second", () => radios, SetFake, () => { }) != (fail ? 2 : 0) ||
               Ready(radios[0]) != fail || Ready(radios[1]) == fail) throw new Exception("Radio selection");
        }
    }
}
