using static WheelPad.Lang;

namespace WheelPad;

/// <summary>What the motor should do. Values are 0..10000. ShakeLow is the game's left motor, ShakeHigh the right.</summary>
public readonly record struct ForceSet(int Spring, int SpringLimit, int Damper, int DamperLimit, int ShakeLow, int ShakeHigh)
{
    public int Total => SpringLimit + DamperLimit + ShakeLow + ShakeHigh;
}

/// <summary>Wheel motor. Values are 0..10000. A force must end by itself soon after the last Apply.</summary>
public interface IWheelForce : IDisposable
{
    void Apply(ForceSet f);
    void StopAll();
}

/// <summary>Decides how strong the forces are. Off until turned on, every time the app starts.</summary>
public sealed class ForceController(IWheelForce device)
{
    /// <summary>Hard limit for all forces together, 30% of what the motor accepts. No setting can go above it.</summary>
    public const int MaxForce = 3000;
    const double RampMs = 1000;   // forces grow slowly after being turned on
    const double RefreshMs = 190; // each Apply lasts longer than this, see the device class

    bool _active;
    double _level, _lastTick = -1, _lastApply = -1e9;
    ForceSet _last;

    public bool Enabled { get; private set; }
    public string? Error { get; private set; }

    public void Enable() { Error = null; _level = 0; _lastTick = -1; _lastApply = -1e9; Enabled = true; }

    public void Disable()
    {
        Enabled = false; _level = 0;
        if (!_active) return;
        _active = false;
        try { device.StopAll(); } catch (Exception e) { Error = e.Message; }
    }

    /// <summary>Call often. Turns itself off if the wheel is gone or the motor call fails.</summary>
    public void Tick(bool wheelConnected, Profile p, byte vibLeft, byte vibRight, double nowMs)
    {
        if (!Enabled) return;
        if (!wheelConnected) { Disable(); Error = T($"The wheel disconnected, so forces were turned off."); return; }
        double dt = _lastTick < 0 ? 0 : nowMs - _lastTick;
        _lastTick = nowMs;
        _level = Math.Min(1, _level + dt / RampMs);

        var want = Compute(p, vibLeft, vibRight, _level);
        if (want == default) { if (_active) { _active = false; try { device.StopAll(); } catch (Exception e) { Fail(e); } } _last = want; return; }
        if (want == _last && nowMs - _lastApply < RefreshMs) return;
        try { _active = true; device.Apply(want); _last = want; _lastApply = nowMs; }
        catch (Exception e) { Fail(e); }
    }

    void Fail(Exception e) { Disable(); Error = T($"The motor did not respond, so forces were turned off: {e.Message}"); }

    public static ForceSet Compute(Profile p, byte l, byte r, double level)
    {
        static double C(double v) => double.IsFinite(v) ? Math.Clamp(v, 0, 1) : 0;
        level = C(level);
        double center = C(p.CenterStrength) * level, smooth = C(p.Smoothness) * level;
        // Together the two motors are as strong as the stronger one alone.
        double a = l / 255.0, b = r / 255.0, shake = a + b == 0 ? 0 : C(p.ShakeStrength) * level * Math.Max(a, b) / (a + b);
        double low = shake * a, high = shake * b * C(p.LightShake);
        double total = center + smooth + low + high, fit = total > 1 ? 1 / total : 1; // never above MaxForce in all
        int Part(double v) => (int)(v * fit * MaxForce);
        // The spring grows from the middle and holds its limit from CenterReach on. The device takes at most 10000 as the steepness.
        double reach = double.IsFinite(p.CenterReach) ? Math.Clamp(p.CenterReach, 0.05, 0.6) : 0.3;
        int steep = (int)Math.Min(10000, Math.Round(center * MaxForce / reach));
        return new(steep, Part(center), (int)(smooth * 10000), Part(smooth), Part(low), Part(high));
    }
}
