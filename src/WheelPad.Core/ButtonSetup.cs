namespace WheelPad;

/// <summary>Sets controller buttons by pressing wheel buttons: one of them, or all of them in order. No window code.</summary>
public sealed class ButtonSetup
{
    public static readonly IReadOnlyList<PadButton> Order = [PadButton.LB, PadButton.RB, PadButton.A, PadButton.B, PadButton.X, PadButton.Y, PadButton.Back, PadButton.Start, PadButton.Guide, PadButton.DpadUp, PadButton.DpadDown, PadButton.DpadLeft, PadButton.DpadRight, PadButton.L3, PadButton.R3, PadButton.LookUp, PadButton.LookDown, PadButton.LookLeft, PadButton.LookRight];
    const double BounceMs = 300; // a button that bounces must not be set twice

    readonly Queue<PadButton> _rest = []; // the rest of "set all"
    double _after;

    /// <summary>The next wheel button is set for this one. Null if not setting any.</summary>
    public PadButton? Waiting { get; private set; }
    public bool SettingAll { get; private set; }
    /// <summary>While setting all: which one this is, from 1.</summary>
    public int Step => Order.Count - _rest.Count;

    public void Start(PadButton b) { Stop(); Waiting = b; }

    public void StartAll()
    {
        Stop();
        foreach (var b in Order) _rest.Enqueue(b);
        SettingAll = true; Next();
    }

    /// <summary>Goes to the next button. False if there is none, and then call Stop.</summary>
    public bool Next()
    {
        if (!_rest.TryDequeue(out var b)) return false;
        Waiting = b; return true;
    }

    public void Stop() { Waiting = null; SettingAll = false; _rest.Clear(); }

    /// <summary>A wheel button was pressed. Returns the controller button to set, or null to ignore the press.</summary>
    public PadButton? Press(double nowMs)
    {
        if (Waiting is not { } b || nowMs < _after) return null;
        _after = nowMs + BounceMs;
        return b;
    }

    /// <summary>Returns the other controller buttons that use the same wheel button.</summary>
    public static List<PadButton> Set(Profile p, PadButton b, int input)
    {
        List<PadButton> also = [.. p.Buttons.Where(x => x.Value == input && x.Key != b).Select(x => x.Key)];
        // Replace the dictionary instead of changing it: the engine thread may be reading the old one.
        p.Buttons = new(p.Buttons) { [b] = input };
        return also;
    }

    public static void Clear(Profile p, PadButton b) { var d = new Dictionary<PadButton, int>(p.Buttons); d.Remove(b); p.Buttons = d; }
}
