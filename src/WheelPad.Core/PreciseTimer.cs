using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace WheelPad;

/// <summary>Waits about 1 ms accurately. Thread.Sleep rounds up to about 16 ms.</summary>
public sealed partial class PreciseTimer : IDisposable
{
    readonly SafeWaitHandle _h = CreateWaitableTimerExW(0, 0, 2 /* high resolution */, 0x1F0003);

    public void Wait(double ms)
    {
        long due = -(long)(ms * 10000);
        if (_h.IsInvalid || !SetWaitableTimer(_h, in due, 0, 0, 0, false)) { Thread.Sleep(1); return; }
        WaitForSingleObject(_h, 1000);
    }

    public void Dispose() => _h.Dispose();

    [LibraryImport("kernel32.dll", SetLastError = true)] private static partial SafeWaitHandle CreateWaitableTimerExW(nint attr, nint name, uint flags, uint access);
    [LibraryImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWaitableTimer(SafeWaitHandle h, in long due, int period, nint fn, nint arg, [MarshalAs(UnmanagedType.Bool)] bool resume);
    [LibraryImport("kernel32.dll")] private static partial uint WaitForSingleObject(SafeWaitHandle h, uint ms);
}
