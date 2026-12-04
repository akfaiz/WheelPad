using static WheelPad.Lang;

namespace WheelPad;

/// <summary>
/// HidHide's control device. Only one program can have it open, so close it right away.
/// Every call throws IOException with a plain message if it fails.
/// </summary>
public interface IHidHide : IDisposable
{
    /// <summary>HidHide's own "Enable device hiding" switch. Nothing is hidden while it is off.</summary>
    bool Active { get; }
    /// <summary>The allowed list works backwards: listed programs are the ones that cannot see.</summary>
    bool Inverse { get; }
    List<string> Allowed();
    /// <summary>Replaces the whole allowed list.</summary>
    void Allow(IReadOnlyList<string> programs);
    /// <summary>Hides these devices until this program ends, in place of the ones it hid before.</summary>
    void Hide(IReadOnlyList<string> devices);
    /// <summary>Stops hiding what this program hid.</summary>
    void ShowAll();
}

public enum HideState { Off, Hidden, NotInstalled, Disabled, Inverse, NoWheel, NoPitHouse, Failed }

/// <summary>
/// Hides the real wheel from other programs, so a game sees only the fake controller. WheelPad and Pit House stay allowed.
/// HidHide forgets what is hidden when WheelPad ends, even after a crash. No window code. One call at a time.
/// </summary>
/// <param name="open">Null if HidHide is not installed.</param>
/// <param name="wheels">Device instance IDs of the wheel.</param>
/// <param name="running">Full paths of the running programs, in the form HidHide compares.</param>
/// <param name="self">WheelPad's own path, in the same form. Throws if Windows will not say.</param>
public sealed class WheelHider(Func<IHidHide?> open, Func<IReadOnlyList<string>> wheels, Func<IReadOnlyList<string>> running, Func<string> self)
{
    bool _hid;

    public HideState State { get; private set; }
    string _problem = "";

    public void Hide()
    {
        try
        {
            // Looked up first, so HidHide is held only for a moment.
            var found = wheels(); var programs = running(); string me = self();
            using var h = open();
            State = h is null ? HideState.NotInstalled : Hide(h, found, programs, me);
        }
        catch (Exception e) { State = HideState.Failed; _problem = e.Message; }
    }

    HideState Hide(IHidHide h, IReadOnlyList<string> found, IReadOnlyList<string> programs, string me)
    {
        // With the list backwards, WheelPad itself would be the one shut out.
        if (h.Inverse) { Release(h); return HideState.Inverse; }
        if (found.Count == 0) return HideState.NoWheel;
        var allowed = h.Allowed();
        var pitHouse = programs.Where(IsPitHouse).ToList();
        // Never hide the wheel from Pit House.
        if (pitHouse.Count == 0 && !allowed.Any(IsPitHouse)) return HideState.NoPitHouse;
        var missing = pitHouse.Prepend(me).Distinct(StringComparer.OrdinalIgnoreCase).Except(allowed, StringComparer.OrdinalIgnoreCase).ToList();
        if (missing.Count > 0) h.Allow([.. allowed, .. missing]); // other programs on the list are kept
        h.Hide(found); _hid = true; // allowed first, so WheelPad is never shut out
        return h.Active ? HideState.Hidden : HideState.Disabled;
    }

    public void Show()
    {
        try
        {
            if (_hid) { using var h = open(); if (h is not null) Release(h); }
            State = HideState.Off;
        }
        catch (Exception e) { State = HideState.Failed; _problem = e.Message; }
    }

    void Release(IHidHide h) { if (_hid) { h.ShowAll(); _hid = false; } }

    /// <summary>What to show. Made when shown, so it follows the language.</summary>
    public string Message() => State switch
    {
        HideState.Hidden => T($"The wheel is hidden from other programs. Start your game now. A game that was already open still sees it."),
        HideState.NotInstalled => T($"HidHide is not installed. Install it from github.com/nefarius/HidHide, restart Windows, then open WheelPad again."),
        HideState.Disabled => T($"Not hidden yet. Open HidHide Configuration Client, tick Enable device hiding, then close it."),
        HideState.Inverse => T($"Not hidden. HidHide has its application list inverted. Turn that off in HidHide Configuration Client, then close it."),
        HideState.NoWheel => T($"Waiting for the wheel."),
        HideState.NoPitHouse => T($"Not hidden yet. Open Pit House, so it can be allowed to see the wheel."),
        HideState.Failed => T($"Could not change HidHide: {_problem}"),
        _ => "",
    };

    /// <summary>Pit House and its helper programs live in a folder or file with its name.</summary>
    public static bool IsPitHouse(string path) => path.Contains("Pit House", StringComparison.OrdinalIgnoreCase) || path.Contains("PitHouse", StringComparison.OrdinalIgnoreCase);

    /// <summary>The device instance ID HidHide wants, from a device interface path like \\?\hid#vid_x#7&amp;1#{guid}. Null if it is not one.</summary>
    public static string? InstanceId(string interfacePath)
    {
        if (!interfacePath.StartsWith(@"\\?\", StringComparison.Ordinal)) return null;
        int guid = interfacePath.LastIndexOf("#{", StringComparison.Ordinal);
        return guid <= 4 ? null : interfacePath[4..guid].Replace('#', '\\').ToUpperInvariant();
    }

    /// <summary>A list of texts as Windows wants it: each ends with a zero, and one more zero ends the list.</summary>
    public static byte[] ToList(IReadOnlyList<string> items) => System.Text.Encoding.Unicode.GetBytes(items.Count == 0 ? "\0\0" : string.Join('\0', items) + "\0\0");

    public static List<string> FromList(ReadOnlySpan<byte> bytes) => [.. System.Text.Encoding.Unicode.GetString(bytes).Split('\0', StringSplitOptions.RemoveEmptyEntries)];
}
