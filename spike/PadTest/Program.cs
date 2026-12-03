// Step 1 spike. "host <log> <seconds>" (elevated) creates the virtual pad and cycles known states.
// "check <seconds>" (normal user, like a game) reads XInput, sends vibration, verifies the states.
using System.Runtime.InteropServices;
using HIDMaestro;

return args.Length > 0 && args[0] == "host" ? Host(args[1], int.Parse(args[2]))
     : args.Length > 0 && args[0] == "check" ? Check(int.Parse(args[1]))
     : 64;

static int Host(string logPath, int seconds)
{
    using var log = new StreamWriter(new FileStream(logPath, FileMode.Create, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
    var gate = new object();
    void L(string s) { lock (gate) log.WriteLine($"{DateTime.Now:HH:mm:ss.fff} {s}"); }
    try
    {
        // Umdf2 is forced: never fall back to the usbip-win2 kernel driver.
        using var ctx = new HMContext(HMBackend.Umdf2);
        L($"profiles={ctx.LoadDefaultProfiles()}");
        ctx.InstallDriver();
        L("driver installed");
        var profile = ctx.GetProfile("xbox-360-wired") ?? throw new Exception("profile missing");
        using var pad = ctx.CreateController(profile, "wheelpad-0", HMBackend.Umdf2);
        pad.OutputReceived += (_, p) => L($"OUTPUT source={p.Source} id=0x{p.ReportId:X2} data={Convert.ToHexString(p.Data.ToArray())}");
        L("READY");
        var end = DateTime.UtcNow.AddSeconds(seconds);
        for (int i = 0; DateTime.UtcNow < end; i = (i + 1) % Steps.All.Length)
        {
            var until = DateTime.UtcNow.AddMilliseconds(600);
            while (DateTime.UtcNow < until) { pad.SubmitState(Steps.All[i].State); Thread.Sleep(5); }
        }
        pad.SubmitState(new HMGamepadState());
        Thread.Sleep(100);
        L("DONE");
        return 0;
    }
    catch (Exception e) { L("ERROR " + e); return 1; }
}

static int Check(int seconds)
{
    int slot = -1;
    var wait = DateTime.UtcNow.AddSeconds(10);
    while (slot < 0 && DateTime.UtcNow < wait)
    {
        for (uint i = 0; i < 4 && slot < 0; i++) if (X.Get(i, out _) == 0) slot = (int)i;
        Thread.Sleep(100);
    }
    int count = 0; for (uint i = 0; i < 4; i++) if (X.Get(i, out _) == 0) count++;
    Console.WriteLine($"XInput controllers={count} slot={slot}");
    if (slot < 0) return 1;

    var seen = new HashSet<string>(); var raw = new HashSet<string>();
    var end = DateTime.UtcNow.AddSeconds(seconds);
    var nextRumble = DateTime.UtcNow.AddSeconds(1); bool on = false;
    while (DateTime.UtcNow < end)
    {
        if (X.Get((uint)slot, out var s) == 0)
        {
            raw.Add($"lx={s.lx} ly={s.ly} rx={s.rx} ry={s.ry} lt={s.lt} rt={s.rt} btn={s.btn:X4}");
            foreach (var st in Steps.All) if (st.Match(s)) seen.Add(st.Name);
        }
        if (DateTime.UtcNow > nextRumble)
        {
            on = !on; var v = new X.Vib { l = on ? (ushort)0xC000 : (ushort)0, r = on ? (ushort)0x4000 : (ushort)0 };
            Console.WriteLine($"rumble {(on ? "on" : "off")} rc={X.Set((uint)slot, ref v)}");
            nextRumble = DateTime.UtcNow.AddSeconds(2);
        }
        Thread.Sleep(4);
    }
    var zero = new X.Vib(); X.Set((uint)slot, ref zero);
    int bad = 0;
    foreach (var st in Steps.All) { bool ok = seen.Contains(st.Name); if (!ok) bad++; Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {st.Name}"); }
    if (bad > 0) { Console.WriteLine("observed:"); foreach (var r in raw.Take(60)) Console.WriteLine("  " + r); }
    Console.WriteLine($"RESULT {Steps.All.Length - bad}/{Steps.All.Length}");
    return bad;
}

record Step(string Name, HMGamepadState State, Func<X.State, bool> Match);

static class Steps
{
    static HMGamepadState S(HMButton b = HMButton.None, HMHat hat = HMHat.None, params (HMAxis a, float v)[] ax)
    {
        var st = new HMGamepadState { Buttons = b, Hat = hat };
        if (ax.Length > 0) st.Axes = ax.ToDictionary(x => x.a, x => x.v);
        return st;
    }
    static bool Near(int v, int t, int tol) => Math.Abs(v - t) <= tol;
    static bool Neutral(X.State s) => Near(s.lx, 0, 300) && s.lt == 0 && s.rt == 0;
    static Step Btn(string n, HMButton b, ushort bit) => new(n, S(b), s => s.btn == bit && Neutral(s));
    static Step Hat(string n, HMHat h, ushort bit) => new(n, S(hat: h), s => s.btn == bit && Neutral(s));
    static Step Steer(string n, float v, int t) => new(n, S(ax: (HMAxis.X, v)), s => Near(s.lx, t, 400) && s.btn == 0 && s.lt == 0 && s.rt == 0);

    public static readonly Step[] All =
    [
        new("neutral", S(), s => s.btn == 0 && Neutral(s) && Near(s.ly, 0, 300)),
        Steer("steer full left", 0f, -32768), Steer("steer half left", 0.25f, -16384),
        Steer("steer half right", 0.75f, 16384), Steer("steer full right", 1f, 32767),
        new("right trigger (gas) 100%", S(ax: (HMAxis.Vy, 1f)), s => s.rt == 255 && s.lt == 0),
        new("right trigger (gas) 50%", S(ax: (HMAxis.Vy, .5f)), s => Near(s.rt, 128, 3) && s.lt == 0),
        new("left trigger (brake) 100%", S(ax: (HMAxis.Vx, 1f)), s => s.lt == 255 && s.rt == 0),
        new("gas and brake together", S(HMButton.None, HMHat.None, (HMAxis.Vx, 1f), (HMAxis.Vy, 1f)), s => s.lt == 255 && s.rt == 255),
        Btn("A", HMButton.A, 0x1000), Btn("B", HMButton.B, 0x2000), Btn("X", HMButton.X, 0x4000), Btn("Y", HMButton.Y, 0x8000),
        Btn("LB", HMButton.LeftBumper, 0x100), Btn("RB", HMButton.RightBumper, 0x200),
        Btn("Back", HMButton.Back, 0x20), Btn("Start", HMButton.Start, 0x10),
        Btn("L3", HMButton.LeftStick, 0x40), Btn("R3", HMButton.RightStick, 0x80),
        Hat("D-pad up", HMHat.North, 1), Hat("D-pad down", HMHat.South, 2), Hat("D-pad left", HMHat.West, 4), Hat("D-pad right", HMHat.East, 8),
    ];
}

static class X
{
    [StructLayout(LayoutKind.Sequential)] public struct State { public uint pkt; public ushort btn; public byte lt, rt; public short lx, ly, rx, ry; }
    [StructLayout(LayoutKind.Sequential)] public struct Vib { public ushort l, r; }
    [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")] public static extern uint Get(uint i, out State s);
    [DllImport("xinput1_4.dll", EntryPoint = "XInputSetState")] public static extern uint Set(uint i, ref Vib v);
}
