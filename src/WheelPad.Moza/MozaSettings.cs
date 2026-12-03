using mozaAPI;
using static mozaAPI.mozaAPI;

namespace WheelPad;

/// <summary>
/// The only Moza settings WheelPad uses: it reads hands-off protection, reversed force and force strength, and reads and sets the turning limit.
/// Needs MozaWheelInput to have started the SDK. Calls can block.
/// </summary>
public sealed class MozaSettings : IWheelLimit
{
    delegate int Reader(ref ERRORCODE err);

    public static MotorCheck Check() => new(MotorCheck.OnOff(Read(getMotorHandsOffProtection)), MotorCheck.OnOff(Read(getMotorFfbReverse)), MotorCheck.Percent(Read(getMotorFfbStrength)));

    /// <summary>-1 if the wheel did not say.</summary>
    static int Read(Reader get)
    {
        try { var err = ERRORCODE.NORMAL; int v = get(ref err); return err == ERRORCODE.NORMAL ? v : -1; }
        catch (Exception) { return -1; } // the SDK can throw its own errors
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
