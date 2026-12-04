using static WheelPad.Lang;

namespace WheelPad;

/// <summary>The wheel's own motor settings that matter before turning forces on. Only read, never changed. Null = the wheel did not say.</summary>
public sealed record MotorCheck(bool? HandsOff, bool? Reversed, int? Strength)
{
    public static readonly MotorCheck Unknown = new(null, null, null);

    public static bool? OnOff(int v) => v switch { 0 => false, 1 => true, _ => null };
    public static int? Percent(int v) => v is >= 0 and <= 100 ? v : null;

    /// <summary>What to look out for. Made when shown, so it follows the language.</summary>
    public List<string> Warnings()
    {
        var list = new List<string>();
        if (HandsOff == false) list.Add(T($"Hands-off protection is OFF in Pit House."));
        if (HandsOff is null) list.Add(T($"Hands-off protection could not be read. Open Pit House and check that it is on."));
        if (Reversed == true) list.Add(T($"Force feedback is reversed in Pit House. Center pull may push the wheel away from the middle."));
        if (Strength == 0) list.Add(T($"Force feedback strength is 0% in Pit House, so you may feel nothing."));
        return list;
    }
}
