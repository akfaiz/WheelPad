using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using HIDMaestro;

namespace WheelPad;

static class Host
{
    const int StaleMs = 200;       // no new frame for this long = release everything
    const int NoAppMs = 20000;     // no app for this long = remove the controller and quit
    static readonly AutoResetEvent NewFrame = new(false);
    static long _appGoneTick = Environment.TickCount64; // 0 = app is connected

    static volatile bool _stop;
    static readonly object Gate = new();
    static PadFrame _frame;
    static long _frameTick;
    static volatile string _step = "start"; // what the main loop is doing, for the log
    static long _loopTick;                    // 0 = main loop not running yet

    public static int Run(string sid, string dir)
    {
        var log = new Log(Path.Combine(dir, "host.log"));
        Guard.Priority(log);
        try
        {
            // The guard holds our stdin open. End of file means the guard is gone.
            new Thread(() => { while (Console.In.Read() >= 0) { } log.Line("GUARD GONE, stopping"); _stop = true; NewFrame.Set(); }) { IsBackground = true }.Start();

            // Umdf2 is forced: never use the usbip-win2 kernel driver.
            using var ctx = new HMContext(HMBackend.Umdf2);
            ctx.LoadDefaultProfiles();
            ctx.InstallDriver();
            using var pad = ctx.CreateController(ctx.GetProfile("xbox-360-wired")!, "wheelpad-0", HMBackend.Umdf2);
            int rumble = 0;
            pad.OutputReceived += (_, p) =>
            {
                var d = p.Data.Span; // XInput vibration: 00 00 LL RR 02
                if (d.Length == 5 && d[4] == 2) Volatile.Write(ref rumble, d[2] << 8 | d[3]);
            };
            new Thread(() => Serve(sid, log, () => Volatile.Read(ref rumble))) { IsBackground = true }.Start();
            log.Line("READY");
            // Says where the main loop is stuck. If this says nothing, the whole program was held up.
            new Thread(() => WatchLoop(log)) { IsBackground = true }.Start();

            var axes = new Dictionary<HMAxis, float>();
            bool wasStale = true; long nextBeat = 0;
            while (!_stop)
            {
                long now = Environment.TickCount64;
                Volatile.Write(ref _loopTick, now); _step = "prepare";
                PadFrame f; bool stale;
                lock (Gate) { stale = now - _frameTick > StaleMs || _frameTick == 0; f = stale ? default : _frame; }
                if (stale != wasStale) { log.Line(stale ? "NO INPUT, released everything" : "INPUT ok"); wasStale = stale; }
                _step = "send to controller"; pad.SubmitState(ToState(f, axes));
                _step = "tell guard";
                if (now >= nextBeat) { Console.Out.WriteLine("hb"); Console.Out.Flush(); nextBeat = now + 100; }
                long gone = Volatile.Read(ref _appGoneTick);
                if (gone != 0 && now - gone > NoAppMs) { log.Line("NO APP, quitting"); break; }
                _step = "wait"; NewFrame.WaitOne(25);
            }
            Volatile.Write(ref _loopTick, 0);
            pad.SubmitState(ToState(default, axes));
            Thread.Sleep(20);
            log.Line("STOPPED");
            return 0;
        }
        catch (IOException) when (_stop || !Console.IsOutputRedirected) { return 0; }
        catch (Exception e) { log.Line("ERROR " + e); return 1; }
    }

    static void WatchLoop(Log log)
    {
        long reported = 0, lastLook = Environment.TickCount64;
        while (!_stop)
        {
            Thread.Sleep(50);
            long now = Environment.TickCount64, loop = Volatile.Read(ref _loopTick);
            if (now - lastLook > 250) log.Line($"HELD UP for {now - lastLook} ms");
            lastLook = now;
            if (loop != 0 && loop != reported && now - loop > 200) { reported = loop; log.Line($"LOOP STUCK {now - loop} ms at: {_step}"); }
        }
    }

    // Accepts one app at a time, from this Windows user on this PC only.
    static void Serve(string sid, Log log, Func<int> rumble)
    {
        var sec = new PipeSecurity();
        sec.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));
        sec.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(sid), PipeAccessRights.ReadWrite, AccessControlType.Allow));
        sec.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User!, PipeAccessRights.FullControl, AccessControlType.Allow));
        while (!_stop)
        {
            try
            {
                using var pipe = NamedPipeServerStreamAcl.Create(PadFrame.PipeName, PipeDirection.InOut, 1,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 4096, 4096, sec);
                pipe.WaitForConnection();
                Volatile.Write(ref _appGoneTick, 0);
                log.Line("APP connected");
                var buf = new byte[PadFrame.Size]; int lastRumble = -1;
                while (true)
                {
                    pipe.ReadExactly(buf);
                    if (buf[0] == PadFrame.Stop) { log.Line("APP asked to stop"); _stop = true; NewFrame.Set(); return; }
                    if (buf[0] != PadFrame.State) throw new IOException("bad frame");
                    lock (Gate) { _frame = PadFrame.Read(buf); _frameTick = Environment.TickCount64; }
                    NewFrame.Set();
                    int r = rumble();
                    if (r != lastRumble) { lastRumble = r; pipe.Write([(byte)(r >> 8), (byte)r]); }
                }
            }
            catch (Exception e) when (e is IOException or EndOfStreamException)
            {
                lock (Gate) _frameTick = 0; // release at once
                Volatile.Write(ref _appGoneTick, Environment.TickCount64);
                NewFrame.Set();
                log.Line("APP gone");
                Thread.Sleep(20);
            }
            catch (Exception e) { log.Line("PIPE ERROR " + e.Message); Thread.Sleep(200); }
        }
    }

    static HMGamepadState ToState(PadFrame f, Dictionary<HMAxis, float> axes)
    {
        static float N(short v) => v == 0 ? 0.5f : (v + 32768) / 65535f;
        axes[HMAxis.X] = N(f.Lx); axes[HMAxis.Y] = 1f - N(f.Ly);
        axes[HMAxis.Rx] = N(f.Rx); axes[HMAxis.Ry] = 1f - N(f.Ry);
        axes[HMAxis.Vx] = f.Lt / 255f; axes[HMAxis.Vy] = f.Rt / 255f;

        var b = HMButton.None;
        void Map(int bit, HMButton m) { if ((f.Buttons & bit) != 0) b |= m; }
        Map(0x0010, HMButton.Start); Map(0x0020, HMButton.Back); Map(0x0040, HMButton.LeftStick); Map(0x0080, HMButton.RightStick);
        Map(0x0100, HMButton.LeftBumper); Map(0x0200, HMButton.RightBumper); Map(0x0400, HMButton.Guide);
        Map(0x1000, HMButton.A); Map(0x2000, HMButton.B); Map(0x4000, HMButton.X); Map(0x8000, HMButton.Y);

        bool u = (f.Buttons & 1) != 0, d = (f.Buttons & 2) != 0, l = (f.Buttons & 4) != 0, r = (f.Buttons & 8) != 0;
        if (u && d) u = d = false;
        if (l && r) l = r = false;
        var hat = (u, d, l, r) switch
        {
            (true, _, true, _) => HMHat.NorthWest, (true, _, _, true) => HMHat.NorthEast, (true, _, _, _) => HMHat.North,
            (_, true, true, _) => HMHat.SouthWest, (_, true, _, true) => HMHat.SouthEast, (_, true, _, _) => HMHat.South,
            (_, _, true, _) => HMHat.West, (_, _, _, true) => HMHat.East, _ => HMHat.None,
        };
        return new HMGamepadState { Axes = axes, Buttons = b, Hat = hat };
    }
}
