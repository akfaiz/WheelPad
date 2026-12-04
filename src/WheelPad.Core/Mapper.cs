namespace WheelPad;

/// <summary>Turns a wheel reading into a controller state. No hardware code.</summary>
public static class Mapper
{
    // The dead zone boost fades in over the first 2% of travel, so the car does not jump at center.
    const double CenterRamp = 0.02;

    public static PadFrame Map(WheelState w, Profile p)
    {
        if (!w.Connected) return default;
        uint held = Held(w, p);
        var (rx, ry) = Stick(held, PadButton.LookLeft, PadButton.LookRight, PadButton.LookUp, PadButton.LookDown);
        var (wx, wy) = Stick(held, PadButton.WalkLeft, PadButton.WalkRight, PadButton.WalkUp, PadButton.WalkDown);
        double clutch = Output(w.Clutch, p.Clutch), hand = Output(w.Handbrake, p.Handbrake);
        // In each direction the strongest push wins, so two pushes never go past full.
        int Toward(StickPush d) => (int)Math.Round(Math.Max(p.ClutchUse == d ? clutch : 0, p.HandbrakeUse == d ? hand : 0) * 32767);
        int ly = Math.Max(wy, Toward(StickPush.LeftStickUp)) - Math.Max(-wy, Toward(StickPush.LeftStickDown));
        int look = Math.Max(ry, Toward(StickPush.RightStickUp)) - Math.Max(-ry, Toward(StickPush.RightStickDown));
        // While a Walk button is held the wheel does not steer, so a turned wheel never makes you walk sideways.
        short lx = (held & Walk) != 0 ? wx : Steer(w.Angle, p);
        return new PadFrame((ushort)(held & 0xFFFF), Pedal(w.Brake, p.Brake), Pedal(w.Gas, p.Gas), lx, (short)ly, rx, (short)look);
    }

    const uint Walk = (uint)(PadButton.WalkUp | PadButton.WalkDown | PadButton.WalkLeft | PadButton.WalkRight);

    /// <summary>The controller buttons held now, including the Look and Walk ones above 16 bits.</summary>
    public static uint Held(WheelState w, Profile p)
    {
        if (!w.Connected) return 0;
        uint held = 0; var combos = p.Combos;
        foreach (var c in combos) if (c.HeldIn(w.Pressed)) held |= (uint)c.Button;
        foreach (var (pad, input) in p.Buttons) if (w.Pressed.Contains(input) && !InHeldCombo(input, w.Pressed, combos)) held |= (uint)pad;
        return held;
    }

    /// <summary>While a combination is held, its input does not send its own button.</summary>
    static bool InHeldCombo(int input, IReadOnlySet<int> pressed, IReadOnlyList<ButtonCombo> combos)
    {
        foreach (var c in combos) if (c.Input == input && c.HeldIn(pressed)) return true;
        return false;
    }

    /// <summary>A stick pushed fully by the buttons held. Opposite ones cancel out.</summary>
    static (short X, short Y) Stick(uint held, PadButton left, PadButton right, PadButton up, PadButton down)
    {
        int One(PadButton b) => (held & (uint)b) != 0 ? 1 : 0;
        int x = One(right) - One(left), y = One(up) - One(down);
        double full = x != 0 && y != 0 ? 32767 / Math.Sqrt(2) : 32767; // a real stick moves in a circle
        return ((short)Math.Round(x * full), (short)Math.Round(y * full));
    }

    /// <summary>True if the game gets this one now. Held is from <see cref="Held"/>: a Walk one counts only while it is held, because the wheel moves the left stick too.</summary>
    public static bool Sends(PadFrame f, uint held, PadButton b) => b switch
    {
        PadButton.LookUp => f.Ry > 0, PadButton.LookDown => f.Ry < 0, PadButton.LookLeft => f.Rx < 0, PadButton.LookRight => f.Rx > 0,
        PadButton.WalkUp or PadButton.WalkDown or PadButton.WalkLeft or PadButton.WalkRight when (held & (uint)b) == 0 => false,
        PadButton.WalkUp => f.Ly > 0, PadButton.WalkDown => f.Ly < 0, PadButton.WalkLeft => f.Lx < 0, PadButton.WalkRight => f.Lx > 0,
        _ => (f.Buttons & (uint)b) != 0,
    };

    public static short Steer(double angle, Profile p)
    {
        if (!double.IsFinite(angle)) return 0;
        double x = Math.Clamp(angle / (p.SteeringRange / 2), -1, 1);
        if (p.InvertSteering) x = -x;
        double m = Math.Abs(x);
        if (m == 0) return 0;
        double y = Skip(Math.Pow(m, p.SteeringCurve), m, p.DeadZone);
        return (short)Math.Round(Math.Sign(x) * y * 32767);
    }

    /// <summary>Starts y past the game's dead zone. The boost fades in with the travel m, so noise does not jump.</summary>
    static double Skip(double y, double m, double deadZone)
    {
        double boost = deadZone * Math.Min(1, m / CenterRamp);
        return Math.Min(1, boost + (1 - boost) * y);
    }

    public static byte Pedal(double v, PedalSettings s) => (byte)Math.Round(Output(v, s) * 255);

    /// <summary>What the game gets for this pedal, 0..1. Nothing at all until it is past its start.</summary>
    public static double Output(double v, PedalSettings s)
    {
        double m = double.IsFinite(v) ? Math.Clamp((v - s.Min) / (s.Max - s.Min), 0, 1) : 0;
        return m == 0 ? 0 : Skip(Math.Pow(m, s.Curve), m, s.DeadZone);
    }
}
