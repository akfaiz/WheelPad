using System.Windows;

namespace WheelPad;

public partial class App : Application
{
    Mutex? _one;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _one = new Mutex(true, @"Local\WheelPad.App", out bool first);
        if (!first) { MessageBox.Show("WheelPad is already open.", "WheelPad"); Shutdown(); return; }
        bool sim = e.Args.Contains("--sim");
        IWheelInput wheel;
        try { wheel = sim ? new SimWheel() : new MozaWheelInput(); }
        catch (Exception x) { wheel = new BrokenWheel("not working. Install Microsoft Visual C++ 2015-2022 (x64), or reinstall WheelPad. Then open it again. Details: " + x.Message); }
        int i = Array.IndexOf(e.Args, "--shot");
        new MainWindow(wheel, sim, i >= 0 && i + 1 < e.Args.Length ? e.Args[i + 1] : null, e.Args.Contains("--start")).Show();
    }
}

/// <summary>Fake wheel for testing without hardware (--sim).</summary>
sealed class SimWheel : IWheelInput
{
    readonly System.Diagnostics.Stopwatch _t = System.Diagnostics.Stopwatch.StartNew();
    public WheelState Read()
    {
        double t = _t.Elapsed.TotalSeconds;
        var w = new WheelState { Connected = true, Status = "Simulated wheel", Angle = 120 * Math.Sin(t), Gas = (Math.Sin(t * .7) + 1) / 2, Brake = Math.Max(0, -Math.Sin(t * .7)) };
        if ((int)t % 2 == 1) w.Pressed.Add(Inputs.Handbrake);
        return w;
    }
    public void Dispose() { }
}

sealed class NoForce : IWheelForce { public void Apply(ForceSet f) { } public void StopAll() { } public void Dispose() { } }

/// <summary>Pretend turning limit, kept in memory (--sim).</summary>
sealed class SimLimit : IWheelLimit
{
    (int, int) _v = (900, 900);
    public (int Limit, int Game)? Get() => _v;
    public bool Set(int limit, int game) { _v = (limit, game); return true; }
}

sealed class BrokenWheel(string why) : IWheelInput
{
    public WheelState Read() => new() { Status = why };
    public void Dispose() { }
}
