using System.Runtime.InteropServices;

namespace WheelPad;

enum Answer { Cancel = 2, Yes = 6, No = 7 }

/// <summary>Windows' own message boxes. They wait for the answer, and screen readers know them.</summary>
static class Ask
{
    const uint YesNo = 4, YesNoCancel = 3, Warning = 0x30, NoIsDefault = 0x100;

    public static void Tell(string text) => MessageBoxW(0, text, "WheelPad", 0);
    public static bool Question(nint owner, string text) => Show(owner, text, YesNo) == Answer.Yes;
    /// <summary>No is the default button.</summary>
    public static bool Careful(nint owner, string text) => Show(owner, text, YesNo | Warning | NoIsDefault) == Answer.Yes;
    public static Answer OrCancel(nint owner, string text) => Show(owner, text, YesNoCancel);

    static Answer Show(nint owner, string text, uint kind) => (Answer)MessageBoxW(owner, text, "WheelPad", kind);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int MessageBoxW(nint owner, string text, string title, uint kind);
}
