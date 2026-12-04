using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using static WheelPad.Lang;

namespace WheelPad;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            string[] args = desktop.Args ?? [];
            bool sim = args.Contains("--sim");
            IWheelInput wheel;
            try { wheel = sim ? new SimWheel() : new MozaWheelInput(); }
            catch (Exception x) { wheel = new BrokenWheel(() => T($"not working. Install Microsoft Visual C++ 2015-2022 (x64), or reinstall WheelPad. Then open it again. Details: {x.Message}")); }
            int i = Array.IndexOf(args, "--shot");
            desktop.MainWindow = new MainWindow(wheel, sim, i >= 0 && i + 1 < args.Length ? args[i + 1] : null, args.Contains("--start"));
        }
        base.OnFrameworkInitializationCompleted();
    }
}

/// <summary>Fake wheel for testing without hardware (--sim).</summary>
sealed class SimWheel : IWheelInput
{
    readonly System.Diagnostics.Stopwatch _t = System.Diagnostics.Stopwatch.StartNew();
    public WheelState Read()
    {
        double t = _t.Elapsed.TotalSeconds;
        var w = new WheelState { Connected = true, Status = T($"Simulated wheel"), Angle = 120 * Math.Sin(t), Gas = (Math.Sin(t * .7) + 1) / 2, Brake = Math.Max(0, -Math.Sin(t * .7)), Clutch = Math.Max(0, Math.Sin(t * .5)), Handbrake = Math.Max(0, Math.Sin(t * .9)) };
        if (w.Handbrake > .5) w.Pressed.Add(Inputs.Handbrake);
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

sealed class BrokenWheel(Func<string> why) : IWheelInput
{
    public WheelState Read() => new() { Status = why() };
    public void Dispose() { }
}
