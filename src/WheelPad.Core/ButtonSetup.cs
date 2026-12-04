namespace WheelPad;

/// <summary>Sets controller buttons by pressing wheel buttons: one of them, or all of them in order. Also sets combination keys. No window code.</summary>
public sealed class ButtonSetup
{
    public static readonly IReadOnlyList<PadButton> Order = [PadButton.LB, PadButton.RB, PadButton.A, PadButton.B, PadButton.X, PadButton.Y, PadButton.Back, PadButton.Start, PadButton.Guide, PadButton.DpadUp, PadButton.DpadDown, PadButton.DpadLeft, PadButton.DpadRight, PadButton.L3, PadButton.R3, PadButton.LookUp, PadButton.LookDown, PadButton.LookLeft, PadButton.LookRight, PadButton.WalkUp, PadButton.WalkDown, PadButton.WalkLeft, PadButton.WalkRight];
    const double BounceMs = 300; // a button that bounces must not be set twice

    readonly Queue<PadButton> _rest = []; // the rest of "set all"
    double _after;

    /// <summary>The next wheel button is set for this one. Null if not setting any.</summary>
    public PadButton? Waiting { get; private set; }
    /// <summary>The next wheel button becomes combination key number this, from 0. A number past the last one adds a key.</summary>
    public int? WaitingKey { get; private set; }
    public bool Busy => Waiting is not null || WaitingKey is not null;
    public bool SettingAll { get; private set; }
    /// <summary>While setting all: which one this is, from 1.</summary>
    public int Step => Order.Count - _rest.Count;

    public void Start(PadButton b) { Stop(); Waiting = b; }
    public void StartKey(int slot) { Stop(); WaitingKey = slot; }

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

    public void Stop() { Waiting = null; WaitingKey = null; SettingAll = false; _rest.Clear(); }

    /// <summary>A wheel input went down. Returns the controller button to set, and the combination key held, if any. Null to ignore the press.
    /// A combination key alone is ignored: it waits for the input pressed with it.</summary>
    public (PadButton Button, int? Key)? Press(double nowMs, int input, IReadOnlySet<int> held, IReadOnlyList<int> keys)
    {
        if (Waiting is not { } b || nowMs < _after || keys.Contains(input)) return null;
        _after = nowMs + BounceMs;
        foreach (var k in keys) if (held.Contains(k)) return (b, k);
        return (b, null);
    }

    /// <summary>A wheel input went down. Returns the key number to set, or null to ignore the press.</summary>
    public int? PressKey(double nowMs)
    {
        if (WaitingKey is not { } slot || nowMs < _after) return null;
        _after = nowMs + BounceMs;
        return slot;
    }

    /// <summary>Sets the controller button to one wheel input, or to a combination key and an input. Returns the other controller buttons set the same way.</summary>
    public static List<PadButton> Set(Profile p, PadButton b, int input, int? key = null)
    {
        Clear(p, b);
        // Replace the dictionary and list instead of changing them: the engine thread may be reading the old ones.
        if (key is { } k)
        {
            List<PadButton> same = [.. p.Combos.Where(c => c.Key == k && c.Input == input).Select(c => c.Button)];
            p.Combos = [.. p.Combos, new(k, input, b)];
            return same;
        }
        List<PadButton> also = [.. p.Buttons.Where(x => x.Value == input).Select(x => x.Key)];
        p.Buttons = new(p.Buttons) { [b] = input };
        return also;
    }

    public static void Clear(Profile p, PadButton b)
    {
        if (p.Buttons.ContainsKey(b)) { var d = new Dictionary<PadButton, int>(p.Buttons); d.Remove(b); p.Buttons = d; }
        if (p.Combos.Any(c => c.Button == b)) p.Combos = [.. p.Combos.Where(c => c.Button != b)];
    }

    /// <summary>Makes the input combination key number slot, or adds it when slot is past the last one. Its combinations move to the new input.
    /// Returns the controller buttons the input was set for, which are cleared. Null if it is already a key.</summary>
    public static List<PadButton>? SetKey(Profile p, int slot, int input)
    {
        if (p.ComboKeys.Contains(input)) return null;
        List<int> keys = [.. p.ComboKeys];
        int? old = slot < keys.Count ? keys[slot] : null;
        if (old is null && keys.Count >= Profile.MaxKeys) return null;
        List<PadButton> cleared = [.. p.Buttons.Where(x => x.Value == input).Select(x => x.Key), .. p.Combos.Where(c => c.Input == input).Select(c => c.Button)];
        foreach (var b in cleared) Clear(p, b);
        if (old is { } o) { keys[slot] = input; p.Combos = [.. p.Combos.Select(c => c.Key == o ? c with { Key = input } : c)]; }
        else keys.Add(input);
        p.ComboKeys = keys;
        return cleared;
    }

    /// <summary>Removes combination key number slot, and its combinations. Returns the controller buttons that are cleared.</summary>
    public static List<PadButton> ClearKey(Profile p, int slot)
    {
        if (slot >= p.ComboKeys.Count) return [];
        int key = p.ComboKeys[slot];
        List<PadButton> cleared = [.. p.Combos.Where(c => c.Key == key).Select(c => c.Button)];
        p.Combos = [.. p.Combos.Where(c => c.Key != key)];
        p.ComboKeys = [.. p.ComboKeys.Where(k => k != key)];
        return cleared;
    }
}

