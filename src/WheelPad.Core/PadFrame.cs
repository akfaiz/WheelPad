using System.Buffers.Binary;

namespace WheelPad;

/// <summary>One controller state sent from the app to the host. Same units as XInput.</summary>
public readonly record struct PadFrame(ushort Buttons, byte Lt, byte Rt, short Lx, short Ly, short Rx, short Ry)
{
    public const string PipeName = "WheelPad.PadHost";
    public const int Size = 13;
    public const byte State = 1, Stop = 0xFF;

    public void Write(Span<byte> b, byte kind = State)
    {
        b[0] = kind;
        BinaryPrimitives.WriteUInt16LittleEndian(b[1..], Buttons);
        b[3] = Lt; b[4] = Rt;
        BinaryPrimitives.WriteInt16LittleEndian(b[5..], Lx);
        BinaryPrimitives.WriteInt16LittleEndian(b[7..], Ly);
        BinaryPrimitives.WriteInt16LittleEndian(b[9..], Rx);
        BinaryPrimitives.WriteInt16LittleEndian(b[11..], Ry);
    }

    public static PadFrame Read(ReadOnlySpan<byte> b) => new(
        BinaryPrimitives.ReadUInt16LittleEndian(b[1..]), b[3], b[4],
        BinaryPrimitives.ReadInt16LittleEndian(b[5..]), BinaryPrimitives.ReadInt16LittleEndian(b[7..]),
        BinaryPrimitives.ReadInt16LittleEndian(b[9..]), BinaryPrimitives.ReadInt16LittleEndian(b[11..]));
}
