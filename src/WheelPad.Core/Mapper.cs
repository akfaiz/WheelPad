namespace WheelPad;

/// <summary>Turns a wheel reading into a controller state. No hardware code.</summary>
public static class Mapper
{
    // The dead zone boost fades in over the first 2% of travel, so the car does not jump at center.
    const double CenterRamp = 0.02;

    public static PadFrame Map(WheelState w, Profile p)
    {
        if (!w.Connected) return default;
        uint held = 0; var combos = p.Combos;
        foreach (var c in combos) if (c.HeldIn(w.Pressed)) held |= (uint)c.Button;
        foreach (var (pad, input) in p.Buttons) if (w.Pressed.Contains(input) && !InHeldCombo(input, w.Pressed, combos)) held |= (uint)pad;
        var (rx, ry) = Look(held);
        double clutch = Travel(w.Clutch, p.Clutch), hand = Travel(w.Handbrake, p.Handbrake);
        // In each direction the strongest push wins, so two pushes never go past full.
        int Toward(StickPush d) => (int)Math.Round(Math.Max(p.ClutchUse == d ? clutch : 0, p.HandbrakeUse == d ? hand : 0) * 32767);
        int ly = Toward(StickPush.LeftStickUp) - Toward(StickPush.LeftStickDown);
        int look = Math.Max(ry, Toward(StickPush.RightStickUp)) - Math.Max(-ry, Toward(StickPush.RightStickDown));
        return new PadFrame((ushort)(held & 0xFFFF), Pedal(w.Brake, p.Brake), Pedal(w.Gas, p.Gas), Steer(w.Angle, p), (short)ly, rx, (short)look);
    }

    /// <summary>While a combination is held, its input does not send its own button.</summary>
    static bool InHeldCombo(int input, IReadOnlySet<int> pressed, IReadOnlyList<ButtonCombo> combos)
    {
        foreach (var c in combos) if (c.Input == input && c.HeldIn(pressed)) return true;
        return false;
    }

    /// <summary>The right stick for the Look buttons held. Opposite ones cancel out.</summary>
    static (short X, short Y) Look(uint held)
    {
        int One(PadButton b) => (held & (uint)b) != 0 ? 1 : 0;
        int x = One(PadButton.LookRight) - One(PadButton.LookLeft), y = One(PadButton.LookUp) - One(PadButton.LookDown);
        double full = x != 0 && y != 0 ? 32767 / Math.Sqrt(2) : 32767; // a real stick moves in a circle
        return ((short)Math.Round(x * full), (short)Math.Round(y * full));
    }

    /// <summary>True if the game gets this one now.</summary>
    public static bool Sends(PadFrame f, PadButton b) => b switch
    {
        PadButton.LookUp => f.Ry > 0, PadButton.LookDown => f.Ry < 0, PadButton.LookLeft => f.Rx < 0, PadButton.LookRight => f.Rx > 0,
        _ => (f.Buttons & (uint)b) != 0,
    };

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

    public static byte Pedal(double v, PedalSettings s) => (byte)Math.Round(Travel(v, s) * 255);

    /// <summary>How far the pedal counts as pressed, 0..1.</summary>
    public static double Travel(double v, PedalSettings s) => double.IsFinite(v) ? Math.Pow(Math.Clamp((v - s.Min) / (s.Max - s.Min), 0, 1), s.Curve) : 0;
}
