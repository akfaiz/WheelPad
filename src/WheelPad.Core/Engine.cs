using System.Diagnostics;

namespace WheelPad;

/// <summary>Main loop: read wheel, apply profile, send. Runs on its own thread.</summary>
public sealed class Engine(IWheelInput wheel) : IDisposable
{
    readonly Lock _gate = new();
    Thread? _thread;
    volatile bool _stop;
    volatile bool _paused;
    volatile Profile _profile = new();
    volatile IVirtualPad? _pad;
    WheelState _last = new();
    PadFrame _frame;

    public Profile Profile { get => _profile; set => _profile = value; }
    public IVirtualPad? Pad { get => _pad; set => _pad = value; }
    /// <summary>While true, every input is sent as released.</summary>
    public bool Paused { get => _paused; set => _paused = value; }
    public double Rate { get; private set; }
    public string? Error { get; private set; }
    public event Action<int>? Pressed; // a wheel input went down

    public (WheelState Wheel, PadFrame Frame) Snapshot() { lock (_gate) return (_last, _frame); }

    public void Start() { _thread = new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.AboveNormal }; _thread.Start(); }

    void Loop()
    {
        using var timer = new PreciseTimer();
        var old = new HashSet<int>(); var sw = Stopwatch.StartNew(); int n = 0;
        while (!_stop)
        {
            var w = new WheelState(); PadFrame f = default;
            try { w = wheel.Read(); f = Mapper.Map(w, _profile); Error = null; }
            catch (Exception e) { w.Status = Error = e.Message; } // frame stays neutral
            if (_paused) f = default;
            try { if (_pad is { IsConnected: true } pad) pad.Send(f); } catch (IOException) { }
            lock (_gate) { _last = w; _frame = f; }
            foreach (var i in w.Pressed) if (!old.Contains(i)) Pressed?.Invoke(i);
            old = w.Pressed;
            if (++n == 100) { Rate = n / sw.Elapsed.TotalSeconds; n = 0; sw.Restart(); }
            timer.Wait(5);
        }
    }

    public void Dispose()
    {
        _stop = true; _thread?.Join(1000);
        try { if (_pad is { IsConnected: true } pad) pad.Send(default); } catch (IOException) { }
        wheel.Dispose();
    }
}
