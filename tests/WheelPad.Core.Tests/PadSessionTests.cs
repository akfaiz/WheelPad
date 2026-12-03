using WheelPad;
using Xunit;

public class PadSessionTests
{
    sealed class Fake : IPadLink
    {
        public bool IsConnected { get; set; }
        public Exception? Fail;
        public TaskCompletionSource? Start;
        public readonly List<TaskCompletionSource<bool>> Reconnects = [];
        public CancellationToken Token;
        public int Stops, Connects;
        public async Task ConnectAsync() { Connects++; if (Start is { } s) await s.Task; if (Fail is { } e) throw e; IsConnected = true; }
        public Task<bool> ReconnectAsync(int ms, CancellationToken ct) { Assert.Equal(20000, ms); Token = ct; var t = new TaskCompletionSource<bool>(); Reconnects.Add(t); return t.Task; }
        public void Stop() { Stops++; IsConnected = false; }
        public void Send(PadFrame f) { }
        public void Dispose() { }
    }

    readonly Fake _pad = new();
    readonly PadSession _s;
    IVirtualPad? _used;
    string _text = "none";
    int _gone;

    public PadSessionTests() { _s = new(_pad, p => _used = p); _s.Message += m => _text = m; _s.Gone += () => _gone++; }

    // The controller is on and then fails. Returns the wait for it to come back.
    async Task<Task> Fail() { await _s.StartAsync(); _pad.IsConnected = false; return _s.CheckAsync(); }

    [Fact]
    public async Task Starts_and_stops()
    {
        Assert.Equal(PadState.Off, _s.State); Assert.False(_s.Running);
        await _s.StartAsync();
        Assert.Equal(PadState.On, _s.State); Assert.Same(_pad, _used); Assert.True(_s.Running); Assert.Equal("", _text);
        _s.Stop("bye");
        Assert.Equal(PadState.Off, _s.State); Assert.Null(_used); Assert.Equal(1, _pad.Stops); Assert.Equal(1, _gone); Assert.Equal("bye", _text);
    }

    [Fact]
    public async Task A_failed_start_is_off_and_tells_why()
    {
        _pad.Fail = new InvalidOperationException("no"); await _s.StartAsync();
        Assert.Equal(PadState.Off, _s.State); Assert.Null(_used); Assert.Equal("no", _text);
        _pad.Fail = null; await _s.StartAsync(); Assert.Equal(PadState.On, _s.State);
    }

    [Fact]
    public async Task Other_errors_are_not_hidden_and_it_is_off()
    {
        _pad.Fail = new NotSupportedException();
        await Assert.ThrowsAsync<NotSupportedException>(_s.StartAsync); Assert.Equal(PadState.Off, _s.State);
    }

    [Fact]
    public async Task Starting_twice_starts_once()
    {
        _pad.Start = new(); var first = _s.StartAsync();
        Assert.Equal(PadState.Starting, _s.State); Assert.False(_s.Running);
        await _s.StartAsync(); Assert.Equal(1, _pad.Connects);
        _pad.Start.SetResult(); await first; Assert.Equal(PadState.On, _s.State);
    }

    [Fact] public async Task A_healthy_controller_is_left_alone() { await _s.StartAsync(); await _s.CheckAsync(); Assert.Empty(_pad.Reconnects); }
    [Fact] public async Task Nothing_is_checked_while_off() { await _s.CheckAsync(); Assert.Empty(_pad.Reconnects); }

    [Fact]
    public async Task Sends_nothing_until_the_controller_is_back()
    {
        var wait = await Fail();
        Assert.Equal(PadState.Restarting, _s.State); Assert.True(_s.Running); Assert.Null(_used); Assert.Equal(1, _gone);
        await _s.CheckAsync(); Assert.Single(_pad.Reconnects); // it only waits once
        _pad.IsConnected = true; _pad.Reconnects[0].SetResult(true); await wait;
        Assert.Equal(PadState.On, _s.State); Assert.Same(_pad, _used); Assert.Equal("The controller stopped once and was restarted.", _text);
    }

    [Fact]
    public async Task Is_off_if_the_controller_does_not_come_back()
    {
        var wait = await Fail();
        _pad.Reconnects[0].SetResult(false); await wait;
        Assert.Equal(PadState.Off, _s.State); Assert.Null(_used); Assert.Equal(1, _pad.Stops); Assert.StartsWith("The controller did not come back.", _text);
    }

    [Fact]
    public async Task A_pipe_error_counts_as_not_back()
    {
        var wait = await Fail();
        _pad.Reconnects[0].SetException(new IOException()); await wait;
        Assert.Equal(PadState.Off, _s.State); Assert.Null(_used);
    }

    [Fact]
    public async Task Stopping_while_waiting_is_final()
    {
        var wait = await Fail();
        _s.Stop("bye"); Assert.True(_pad.Token.IsCancellationRequested);
        _pad.Reconnects[0].SetResult(true); await wait;
        Assert.Equal(PadState.Off, _s.State); Assert.Null(_used); Assert.Equal("bye", _text); Assert.Equal(1, _pad.Stops);
    }

    [Fact]
    public async Task An_old_wait_does_not_disturb_a_new_start()
    {
        var wait = await Fail();
        _s.Stop("bye"); await _s.StartAsync();
        _pad.Reconnects[0].SetResult(false); await wait;
        Assert.Equal(PadState.On, _s.State); Assert.Same(_pad, _used); Assert.Equal(1, _pad.Stops);
    }

    [Fact]
    public async Task Closing_the_window_ends_the_wait_quietly()
    {
        var wait = await Fail(); string before = _text;
        _s.Cancel(); _pad.Reconnects[0].SetResult(true); await wait;
        Assert.Null(_used); Assert.Equal(before, _text);
    }
}
