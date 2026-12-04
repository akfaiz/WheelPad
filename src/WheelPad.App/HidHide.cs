using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using static WheelPad.Lang;

namespace WheelPad;

/// <summary>
/// Talks to the HidHide driver. Needs no admin rights. Only the session list is used for hiding,
/// which Windows forgets when WheelPad ends. See HidHide's Shared/HidHideIoctlContract.h for the codes.
/// </summary>
sealed class HidHide : IHidHide
{
    const uint GetAllowed = 0x80016000, SetAllowed = 0x80016004, GetActive = 0x80016010, GetInverse = 0x80016018, AddSession = 0x80016020, ClearSession = 0x80016024;

    readonly SafeFileHandle _device;

    HidHide(SafeFileHandle device) => _device = device;

    /// <summary>Null if HidHide is not installed.</summary>
    public static HidHide? Open()
    {
        var h = CreateFileW(@"\\.\HidHide", 0x80000000, 3, 0, 3, 0x80, 0); // read, shared, existing
        if (!h.IsInvalid) return new(h);
        int error = Marshal.GetLastPInvokeError(); h.Dispose();
        if (error is 2 or 3) return null; // no such device
        throw new IOException(error == 5 ? T($"HidHide is busy. Close HidHide Configuration Client.") : new Win32Exception(error).Message);
    }

    public bool Active => Get(GetActive, 1) is [not 0];
    public bool Inverse => Get(GetInverse, 1) is [not 0];
    public List<string> Allowed() => WheelHider.FromList(Get(GetAllowed, 1 << 18));
    public void Allow(IReadOnlyList<string> programs) => Call(SetAllowed, WheelHider.ToList(programs), []);
    public void Hide(IReadOnlyList<string> devices) { ShowAll(); Call(AddSession, WheelHider.ToList(devices), []); } // cleared first, or they pile up
    public void ShowAll() => Call(ClearSession, [], []);

    byte[] Get(uint code, int max) { var buffer = new byte[max]; int n = Call(code, [], buffer); return buffer[..n]; }

    int Call(uint code, byte[] input, byte[] output)
    {
        if (DeviceIoControl(_device, code, input, input.Length, output, output.Length, out int n, 0)) return n;
        int error = Marshal.GetLastPInvokeError();
        // Versions before the session list answer "invalid parameter".
        throw new IOException(error == 87 && code is AddSession or ClearSession ? T($"This HidHide version is too old. Install the newest one.") : new Win32Exception(error).Message);
    }

    public void Dispose() => _device.Dispose();

    /// <summary>The path of a program in the \Device\HarddiskVolume form HidHide compares. Null if Windows will not say.</summary>
    static string? ProgramPath(int pid)
    {
        using var process = OpenProcess(0x1000, false, pid); // may ask about elevated programs too
        if (process.IsInvalid) return null;
        var path = new StringBuilder(32768);
        int size = path.Capacity;
        return QueryFullProcessImageNameW(process, 1, path, ref size) ? path.ToString() : null;
    }

    public static string OwnPath() => ProgramPath(Environment.ProcessId) ?? throw new IOException(new Win32Exception(Marshal.GetLastPInvokeError()).Message);

    public static List<string> Running()
    {
        var found = new List<string>();
        foreach (var p in Process.GetProcesses())
            using (p) if (ProgramPath(p.Id) is { } path) found.Add(path);
        return found;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFileW(string name, uint access, uint share, nint security, uint disposition, uint flags, nint template);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool DeviceIoControl(SafeFileHandle device, uint code, byte[] input, int inputSize, byte[] output, int outputSize, out int returned, nint overlapped);
    [DllImport("kernel32.dll", SetLastError = true)] static extern SafeProcessHandle OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool QueryFullProcessImageNameW(SafeProcessHandle process, uint flags, StringBuilder path, ref int size);
}
