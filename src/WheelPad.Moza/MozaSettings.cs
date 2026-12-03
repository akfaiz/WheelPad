using mozaAPI;
using static mozaAPI.mozaAPI;

namespace WheelPad;

/// <summary>
/// The only Moza settings WheelPad uses: it reads hands-off protection, and reads and sets the turning limit.
/// Needs MozaWheelInput to have started the SDK. Calls can block.
/// </summary>
public sealed class MozaSettings : IWheelLimit
{
    /// <summary>True = on, false = off, null = the wheel did not say.</summary>
    public static bool? HandsOffProtection()
    {
        try
        {
            var err = ERRORCODE.NORMAL;
            int v = getMotorHandsOffProtection(ref err);
            return err != ERRORCODE.NORMAL ? null : v switch { 0 => false, 1 => true, _ => null };
        }
        catch (Exception) { return null; } // the SDK can throw its own errors
    }

    public (int Limit, int Game)? Get()
    {
        try
        {
            var err = ERRORCODE.NORMAL;
            var v = getMotorLimitAngle(ref err);
            return err != ERRORCODE.NORMAL || v is null ? null : (v.Item1, v.Item2);
        }
        catch (Exception) { return null; }
    }

    public bool Set(int limit, int game)
    {
        if (limit is < LimitKeeper.Min or > LimitKeeper.Max || game < LimitKeeper.Min || game > limit) return false;
        try { return setMotorLimitAngle(limit, game) == ERRORCODE.NORMAL; }
        catch (Exception) { return false; }
    }
}
