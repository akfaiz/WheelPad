using System.Diagnostics;
using System.Runtime.InteropServices;
using HIDMaestro;

namespace WheelPad;

/// <summary>
/// Watches the host. The two share pipes, so each one notices at once when the other dies.
/// If the host dies or hangs, removes its controller and starts a new host, a few times at most.
/// </summary>
static class Guard
{
    const int HangMs = 500;
    const int MaxRestarts = 3, RestartWindowMs = 120000;

    public static int Run(string sid, string dir)
    {
        var log = new Log(Path.Combine(dir, "guard.log"));
        // Only one guard at a time. A second one would make a second controller.
        using var one = new Mutex(false, "WheelPad.PadHost.Guard");
        bool mine;
        try { mine = one.WaitOne(3000); } catch (AbandonedMutexException) { mine = true; }
        if (!mine) { log.Line("ANOTHER GUARD is running, quitting"); return 5; }
        try
        {
            Priority(log);
            Sweep(log); // leftovers from an earlier run
            var limit = new RestartLimit(MaxRestarts, RestartWindowMs);
            while (true)
            {
                int code = Watch(sid, dir, log, out bool wasReady);
                if (code == 0) return 0;
                if (!Sweep(log)) return 3;
                if (!wasReady) { log.Line("HOST never got ready, giving up"); return 2; }
                if (!limit.TryUse(Environment.TickCount64)) { log.Line("TOO MANY RESTARTS, giving up"); return 2; }
                log.Line("RESTARTING host");
            }
        }
        finally { one.ReleaseMutex(); }
    }

    /// <summary>Runs one host until it ends. Returns its exit code.</summary>
    static int Watch(string sid, string dir, Log log, out bool wasReady)
    {
        var psi = new ProcessStartInfo(Environment.ProcessPath!)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true,
        };
        psi.ArgumentList.Add("host"); psi.ArgumentList.Add(sid); psi.ArgumentList.Add(dir);
        using var host = Process.Start(psi)!;
        log.Line($"GUARD pid={Environment.ProcessId} host={host.Id}");

        long lastBeat = 0; // 0 = not ready yet
        var reader = new Thread(() =>
        {
            while (host.StandardOutput.ReadLine() is not null) Volatile.Write(ref lastBeat, Environment.TickCount64);
        }) { IsBackground = true, Priority = ThreadPriority.AboveNormal };
        reader.Start();

        long lastLook = Environment.TickCount64, worstGap = 0;
        while (!host.WaitForExit(25))
        {
            long now = Environment.TickCount64, beat = Volatile.Read(ref lastBeat);
            worstGap = Math.Max(worstGap, now - lastLook); lastLook = now;
            if (beat == 0 || now - beat <= HangMs) continue;
            // Kill first. Writing details could be slow if the PC is struggling.
            string cpu; try { cpu = $"{host.TotalProcessorTime.TotalMilliseconds:0} ms"; } catch (Exception) { cpu = "?"; }
            try { host.Kill(); } catch (InvalidOperationException) { }
            log.Line($"HOST HUNG, killed. silent={now - beat} ms, longest pause in this guard={worstGap} ms, host cpu={cpu}, {Memory()}");
            host.WaitForExit();
            break;
        }
        wasReady = Volatile.Read(ref lastBeat) != 0;
        log.Line($"HOST EXIT code={host.ExitCode}");
        return host.ExitCode;
    }

    /// <summary>High priority, so a busy game is less likely to hold us up.</summary>
    public static void Priority(Log log)
    {
        try { using var p = Process.GetCurrentProcess(); p.PriorityClass = ProcessPriorityClass.High; }
        catch (Exception e) { log.Line("PRIORITY not set: " + e.Message); }
    }

    /// <summary>Removes only controllers whose owner is dead. Keeps the driver installed.</summary>
    public static bool Sweep(Log log)
    {
        for (int attempt = 1; attempt <= 5; attempt++)
        {
            try
            {
                var sw = Stopwatch.StartNew();
                HMContext.RemoveAllVirtualControllers(preserveInstall: true);
                log.Line($"SWEEP done in {sw.ElapsedMilliseconds} ms");
                return true;
            }
            catch (Exception e) { log.Line($"SWEEP attempt {attempt} failed: {e.Message}"); Thread.Sleep(100); }
        }
        return false;
    }

    static string Memory()
    {
        var m = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        return GlobalMemoryStatusEx(ref m) ? $"memory used={m.Load}% free={m.AvailPhys >> 20} MB" : "memory=?";
    }

    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemoryStatus m);
    [StructLayout(LayoutKind.Sequential)]
    struct MemoryStatus { public uint Length, Load; public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirtual, AvailVirtual, AvailExt; }
}
