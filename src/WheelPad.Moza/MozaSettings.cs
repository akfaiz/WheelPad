using mozaAPI;
using static mozaAPI.mozaAPI;

namespace WheelPad;

/// <summary>
/// The only Moza settings WheelPad uses. It only reads them: hands-off protection, reversed force and force strength.
/// It never changes the turning limit: after that, the SDK reported the angle on the wrong scale.
/// Needs MozaWheelInput to have started the SDK. Calls can block.
/// </summary>
public static class MozaSettings
{
    delegate int Reader(ref ERRORCODE err);

    public static MotorCheck Check() => new(MotorCheck.OnOff(Read(getMotorHandsOffProtection)), MotorCheck.OnOff(Read(getMotorFfbReverse)), MotorCheck.Percent(Read(getMotorFfbStrength)));

    /// <summary>-1 if the wheel did not say.</summary>
    static int Read(Reader get)
    {
        try { var err = ERRORCODE.NORMAL; int v = get(ref err); return err == ERRORCODE.NORMAL ? v : -1; }
        catch (Exception) { return -1; } // the SDK can throw its own errors
    }
}
