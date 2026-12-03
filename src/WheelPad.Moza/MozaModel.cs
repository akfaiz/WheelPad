using Vortice.DirectInput;

namespace WheelPad;

/// <summary>The name Windows gives the wheel base, such as "R3 Racing Wheel and Pedals". Only lists devices, and opens none.</summary>
public static class MozaModel
{
    /// <summary>Null if there is no name. Can take a moment, so call it away from the window's thread.</summary>
    public static string? Name()
    {
        try
        {
            using var di = DInput.DirectInput8Create();
            string? name = Find(di)?.ProductName?.Trim();
            return string.IsNullOrEmpty(name) ? null : name;
        }
        catch (Exception) { return null; } // the name is only for show
    }

    /// <summary>The Moza device with a motor, which is the base.</summary>
    internal static DeviceInstance? Find(IDirectInput8 di) => di.GetDevices(DeviceClass.GameControl, DeviceEnumerationFlags.AttachedOnly | DeviceEnumerationFlags.ForceFeedback)
        .FirstOrDefault(d => (BitConverter.ToUInt32(d.ProductGuid.ToByteArray(), 0) & 0xFFFF) == 0x346E);
}
