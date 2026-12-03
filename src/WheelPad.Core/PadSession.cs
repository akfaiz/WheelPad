using static WheelPad.Lang;

namespace WheelPad;

/// <summary>The program that has the fake controller.</summary>
public interface IPadLink : IVirtualPad
{
    /// <summary>Throws with a plain message if the controller cannot start.</summary>
    Task ConnectAsync();
    /// <summary>Waits for the controller program to come back by itself. False if it did not.</summary>
    Task<bool> ReconnectAsync(int ms, CancellationToken ct);
    /// <summary>Removes the controller.</summary>
    void Stop();
}

public enum PadState { Off, Starting, On, Restarting }

/// <summary>
/// Starts and stops the controller, and waits for it to come back if it fails. No window code.
/// Call from one thread only. <paramref name="use"/> gets the pad to send to, or null to send nothing.
/// </summary>
public sealed class PadSession(IPadLink pad, Action<IVirtualPad?> use)
{
    const int ReconnectMs = 20000;

    CancellationTokenSource? _reconnect; // set while waiting for the controller to come back

    public PadState State { get; private set; }
    /// <summary>The controller is on, or should be.</summary>
    public bool Running => State is PadState.On or PadState.Restarting;
    public event Action<string>? Message;
    /// <summary>The controller is gone, so its vibration must end.</summary>
    public event Action? Gone;

    public async Task StartAsync()
    {
        if (State != PadState.Off) return;
        State = PadState.Starting; Message?.Invoke("");
        try { await pad.ConnectAsync(); use(pad); State = PadState.On; Message?.Invoke(""); }
        catch (Exception e) when (e is InvalidOperationException or IOException or UnauthorizedAccessException) { Message?.Invoke(e.Message); }
        finally { if (State == PadState.Starting) State = PadState.Off; }
    }

    /// <summary>Call often. Starts waiting if the controller is gone.</summary>
    public Task CheckAsync() => State == PadState.On && !pad.IsConnected ? ReconnectAsync() : Task.CompletedTask;

    // The guard removes a failed controller and starts a new one. Nothing is sent until it is back.
    async Task ReconnectAsync()
    {
        var cts = _reconnect = new CancellationTokenSource();
        State = PadState.Restarting; use(null); Gone?.Invoke();
        Message?.Invoke(T($"The controller stopped, and every input was released. Restarting it..."));
        bool back = false;
        try { back = await pad.ReconnectAsync(ReconnectMs, cts.Token); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        if (cts.IsCancellationRequested) return; // the user stopped it, or the window closed
        _reconnect = null;
        if (back) { use(pad); State = PadState.On; Message?.Invoke(T($"The controller stopped once and was restarted.")); }
        else Stop(T($"The controller did not come back. Every input was released. Click Start controller to try again."));
    }

    public void Stop(string message) { Cancel(); _reconnect = null; use(null); pad.Stop(); State = PadState.Off; Gone?.Invoke(); Message?.Invoke(message); }

    /// <summary>Stops waiting for the controller. For when the window closes.</summary>
    public void Cancel() => _reconnect?.Cancel();
}
