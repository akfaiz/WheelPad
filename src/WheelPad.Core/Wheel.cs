using static WheelPad.Lang;

namespace WheelPad;

/// <summary>One reading of the wheel. Pedals are 0..1. Angle is degrees, positive = right.</summary>
public sealed class WheelState
{
    public bool Connected;
    public string Status = "";
    public double Angle;
    public double Gas, Brake, Clutch, Handbrake;
    /// <summary>Inputs held now. 1-127 = wheel buttons, others = <see cref="Inputs"/>.</summary>
    public readonly HashSet<int> Pressed = [];
}

/// <summary>Numbers for inputs with a name. The D-pad numbers match the Moza R3 wheel.</summary>
public static class Inputs
{
    public const int DpadUp = 5, DpadRight = 6, DpadDown = 7, DpadLeft = 8;
    public const int Clutch = 230, Handbrake = 231;

    public static string Name(int i) => i switch
    {
        DpadUp => T($"D-pad up"), DpadRight => T($"D-pad right"), DpadDown => T($"D-pad down"), DpadLeft => T($"D-pad left"),
        Clutch => T($"Clutch"), Handbrake => T($"Handbrake"), _ => T($"Button {i}"),
    };
}

public interface IWheelInput : IDisposable { WheelState Read(); }

public interface IVirtualPad : IDisposable
{
    bool IsConnected { get; }
    void Send(PadFrame frame);
}
