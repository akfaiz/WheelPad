using mozaAPI;
using static mozaAPI.mozaAPI;
using static WheelPad.Lang;

namespace WheelPad;

/// <summary>Reads a Moza wheel. Makes no motor, force or settings calls.</summary>
public sealed class MozaWheelInput : IWheelInput
{
    bool _disposed;

    public MozaWheelInput() => installMozaSDK();

    public int LostReports { get; private set; }

    public WheelState Read()
    {
        var err = ERRORCODE.NORMAL;
        var d = getHIDData(ref err);
        if (err == ERRORCODE.COLLECTIONCYCLEDATALOSS) LostReports++;
        else if (err != ERRORCODE.NORMAL)
            return new WheelState { Status = err == ERRORCODE.NODEVICES ? T($"Wheel not connected") : T($"Wheel not ready ({err}). Check that Pit House is open.") };

        // No angle yet means no wheel data yet.
        if (float.IsNaN(d.fSteeringWheelAngle)) return new WheelState { Status = T($"Waiting for wheel data") };

        var w = new WheelState
        {
            Connected = true, Status = T($"Connected"), Angle = d.fSteeringWheelAngle,
            Gas = Axis(d.throttle), Brake = Axis(d.brake), Clutch = Axis(d.clutch), Handbrake = Axis(d.handbrake),
        };
        // LastPressState is the state now. IsPressed can stay true after release.
        // Slot 0 is unused and always reads as pressed. The D-pad is buttons 5-8; the SDK's rocker data missed left in testing.
        for (int i = 1; i < d.buttons.Length && i < 128; i++) if (d.buttons[i].LastPressState()) w.Pressed.Add(i);
        if (w.Clutch > 0.5) w.Pressed.Add(Inputs.Clutch);
        if (w.Handbrake > 0.5 || d.buttonHandbrake) w.Pressed.Add(Inputs.Handbrake);
        return w;
    }

    // -32768 and -32767 are the SDK's "no data" marks, and both come out as not pressed.
    static double Axis(short v) => v <= -32767 ? 0 : (v + 32768) / 65535.0;

    public void Dispose() { if (_disposed) return; _disposed = true; removeMozaSDK(); }
}
