using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Security.Principal;
using static WheelPad.Lang;

namespace WheelPad;

/// <summary>Starts the controller program (admin prompt) and sends it controller states.</summary>
sealed class PadClient : IPadLink
{
    readonly Lock _gate = new();
    readonly byte[] _buf = new byte[PadFrame.Size];
    NamedPipeClientStream? _pipe;

    public bool IsConnected => _pipe is { IsConnected: true };
    public event Action<byte, byte>? Vibration;

    public static string LogDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WheelPad", "logs");

    /// <summary>Throws with a plain message if the controller cannot start.</summary>
    public async Task ConnectAsync()
    {
        Directory.CreateDirectory(LogDir);
        if (!await TryPipe(300)) // reuse one that is still running
        {
            // The installer puts both programs in one folder. A developer build uses a PadHost folder.
            string exe = Path.Combine(AppContext.BaseDirectory, "WheelPad.PadHost.exe");
            if (!File.Exists(exe)) exe = Path.Combine(AppContext.BaseDirectory, "PadHost", "WheelPad.PadHost.exe");
            if (!File.Exists(exe)) throw new InvalidOperationException(T($"WheelPad.PadHost.exe is missing. Reinstall WheelPad."));
            try
            {
                Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, Verb = "runas", Arguments = $"guard {WindowsIdentity.GetCurrent().User!.Value} \"{LogDir}\"" });
            }
            catch (System.ComponentModel.Win32Exception) { throw new InvalidOperationException(T($"The admin prompt was not accepted, so the controller did not start.")); }
            if (!await TryPipe(30000)) throw new InvalidOperationException(T($"The controller did not start. See the logs in {LogDir}"));
        }
    }

    /// <summary>Waits for the controller program to come back by itself. Never shows an admin prompt.</summary>
    public Task<bool> ReconnectAsync(int ms, CancellationToken ct)
    {
        lock (_gate) { _pipe?.Dispose(); _pipe = null; }
        return TryPipe(ms, ct);
    }

    async Task<bool> TryPipe(int ms, CancellationToken ct = default)
    {
        var p = new NamedPipeClientStream(".", PadFrame.PipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        try { await p.ConnectAsync(ms, ct); }
        catch (Exception e) when (e is TimeoutException or IOException or OperationCanceledException) { p.Dispose(); return false; }
        if (ct.IsCancellationRequested) { p.Dispose(); return false; }
        lock (_gate) _pipe = p;
        _ = Listen(p);
        return true;
    }

    async Task Listen(NamedPipeClientStream p)
    {
        var r = new byte[2];
        try { while (true) { await p.ReadExactlyAsync(r); Vibration?.Invoke(r[0], r[1]); } }
        catch (Exception e) when (e is IOException or ObjectDisposedException or InvalidOperationException) { }
    }

    public void Send(PadFrame f) { lock (_gate) { if (_pipe is not { IsConnected: true } p) return; f.Write(_buf); p.Write(_buf); } }

    /// <summary>Removes the controller.</summary>
    public void Stop()
    {
        lock (_gate)
        {
            if (_pipe is not { } p) return;
            try { if (p.IsConnected) { default(PadFrame).Write(_buf, PadFrame.Stop); p.Write(_buf); p.WaitForPipeDrain(); } } catch (IOException) { }
            p.Dispose(); _pipe = null;
        }
    }

    public void Dispose() => Stop();
}
