using SharpGen.Runtime;
using Vortice.DirectInput;
using static WheelPad.Lang;

namespace WheelPad;

/// <summary>
/// Moza motor through Windows DirectInput. The Moza SDK's own force calls only work while our window is in front,
/// so they cannot work in a game. Touches nothing until the first Apply. Call from one thread only.
/// </summary>
public sealed class DirectInputForce(nint window) : IWheelForce
{
    const int LifeUs = 600_000;  // forces are set to end by themselves if the app freezes
    const int LowShakeUs = 40_000;   // 25 shakes per second, like the heavy left motor
    const int HighShakeUs = 16_000;  // about 62 per second, like the light right motor

    IDirectInput8? _di;
    IDirectInputDevice8? _dev;
    // One slot per force.
    IDirectInputEffect? _spring, _damper, _low, _high;
    bool _springOn, _damperOn, _lowOn, _highOn;
    string _step = "";

    public void Apply(ForceSet f)
    {
        try
        {
            Open();
            One(ref _spring, ref _springOn, f.SpringLimit > 0, EffectGuid.Spring, Condition(f.Spring, f.SpringLimit), "center pull");
            One(ref _damper, ref _damperOn, f.DamperLimit > 0, EffectGuid.Damper, Condition(f.Damper, f.DamperLimit), "smoothness");
            One(ref _low, ref _lowOn, f.ShakeLow > 0, EffectGuid.Sine, Sine(f.ShakeLow, LowShakeUs), "heavy shaking");
            One(ref _high, ref _highOn, f.ShakeHigh > 0, EffectGuid.Sine, Sine(f.ShakeHigh, HighShakeUs), "light shaking");
        }
        catch (SharpGenException e) { throw new InvalidOperationException($"{_step} (0x{e.ResultCode.Code:X8})", e); }
    }

    void One(ref IDirectInputEffect? effect, ref bool on, bool want, Guid kind, EffectParameters p, string name)
    {
        if (want) { on = true; Play(ref effect, kind, p, name); }
        else if (on) { on = false; _step = "stop " + name; effect?.Stop().CheckError(); }
    }

    void Open()
    {
        if (_dev is not null) return;
        _step = "find wheel";
        _di ??= DInput.DirectInput8Create();
        var found = _di.GetDevices(DeviceClass.GameControl, DeviceEnumerationFlags.AttachedOnly | DeviceEnumerationFlags.ForceFeedback)
            .FirstOrDefault(d => (BitConverter.ToUInt32(d.ProductGuid.ToByteArray(), 0) & 0xFFFF) == 0x346E);
        if (found is null) throw new InvalidOperationException(T($"no Moza wheel with a motor was found"));
        _step = "open wheel";
        var dev = _di.CreateDevice(found.InstanceGuid);
        try
        {
            dev.SetDataFormat<RawJoystickState>().CheckError();
            _step = "get motor access";
            dev.SetCooperativeLevel(window, CooperativeLevel.Exclusive | CooperativeLevel.Background).CheckError();
            dev.Acquire().CheckError();
        }
        catch { dev.Dispose(); throw; }
        _dev = dev;
    }

    void Play(ref IDirectInputEffect? effect, Guid kind, EffectParameters p, string name)
    {
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                if (effect is null) { _step = "create " + name; effect = _dev!.CreateEffect(kind, p); }
                else { _step = "set " + name; effect.SetParameters(p, EffectParameterFlags.Duration | EffectParameterFlags.TypeSpecificParameters | EffectParameterFlags.NoRestart); }
                _step = "start " + name;
                effect.Start(1).CheckError();
                return;
            }
            // Access can be lost, for example after sleep. Ask for it again once.
            catch (SharpGenException) when (attempt == 0) { var failed = _step; _dev!.Unacquire(); _step = failed + ", then get access again"; _dev.Acquire().CheckError(); }
        }
    }

    static EffectParameters Base(TypeSpecificParameters p) => new()
    {
        Flags = EffectFlags.Cartesian | EffectFlags.ObjectOffsets, Duration = LifeUs, Gain = 10000, SamplePeriod = 0,
        TriggerButton = -1, TriggerRepeatInterval = 0, StartDelay = 0, Axes = [0], Directions = [1], Parameters = p,
    };

    static EffectParameters Condition(int k, int limit) => Base(new ConditionSet
    {
        Conditions = [new Condition { PositiveCoefficient = k, NegativeCoefficient = k, PositiveSaturation = limit, NegativeSaturation = limit }],
    });

    static EffectParameters Sine(int magnitude, int periodUs) => Base(new PeriodicForce { Magnitude = magnitude, Period = periodUs });

    public void StopAll()
    {
        if (_dev is null) return; // never touched the motor
        // Try every step even if one fails, then let go of the wheel.
        var errors = new List<Exception>();
        void Do(Action a) { try { a(); } catch (Exception e) { errors.Add(e); } }
        IDirectInputEffect?[] all = [_spring, _damper, _low, _high];
        foreach (var e in all) if (e is not null) Do(() => e.Stop().CheckError());
        Do(() => _dev.SendForceFeedbackCommand(ForceFeedbackCommand.StopAll));
        foreach (var e in all) Do(() => e?.Dispose());
        Do(() => _dev.Unacquire()); Do(() => _dev.Dispose());
        _spring = _damper = _low = _high = null; _dev = null; _springOn = _damperOn = _lowOn = _highOn = false;
        if (errors.Count > 0) throw errors[0];
    }

    public void Dispose() { try { StopAll(); } catch (Exception) { } _di?.Dispose(); _di = null; }
}
