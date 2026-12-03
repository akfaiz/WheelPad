namespace WheelPad;

/// <summary>Turns a wheel reading into a controller state. No hardware code.</summary>
public static class Mapper
{
    // The dead zone boost fades in over the first 2% of travel, so the car does not jump at center.
    const double CenterRamp = 0.02;

    public static PadFrame Map(WheelState w, Profile p)
    {
        if (!w.Connected) return default;
        ushort buttons = 0;
        foreach (var (pad, input) in p.Buttons) if (w.Pressed.Contains(input)) buttons |= (ushort)pad;
        return new PadFrame(buttons, Pedal(w.Brake, p.Brake), Pedal(w.Gas, p.Gas), Steer(w.Angle, p), 0, 0, 0);
    }

    public static short Steer(double angle, Profile p)
    {
        if (!double.IsFinite(angle)) return 0;
        double x = Math.Clamp(angle / (p.SteeringRange / 2), -1, 1);
        if (p.InvertSteering) x = -x;
        double m = Math.Abs(x);
        if (m == 0) return 0;
        double boost = p.DeadZone * Math.Min(1, m / CenterRamp);
        double y = boost + (1 - boost) * Math.Pow(m, p.SteeringCurve);
        return (short)Math.Round(Math.Sign(x) * Math.Min(1, y) * 32767);
    }

    public static byte Pedal(double v, PedalSettings s)
    {
        if (!double.IsFinite(v)) return 0;
        double x = Math.Clamp((v - s.Min) / (s.Max - s.Min), 0, 1);
        return (byte)Math.Round(Math.Pow(x, s.Curve) * 255);
    }
}
