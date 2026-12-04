using System.Text.Json;
using System.Text.Json.Serialization;
using static WheelPad.Lang;

namespace WheelPad;

/// <summary>The wheel's own turning limit, in degrees from lock to lock.</summary>
public interface IWheelLimit
{
    /// <summary>Null if the wheel did not answer.</summary>
    (int Limit, int Game)? Get();
    bool Set(int limit, int game);
}

/// <summary>
/// Changes the wheel's turning limit and puts the old one back. The old limit is written to a file before
/// anything changes, so a crash cannot lose it. Methods can block, so call them away from the window's thread.
/// </summary>
public sealed partial class LimitKeeper
{
    public const int Min = 90, Max = 2000;  // what the SDK accepts
    const double NearMiddle = 20;           // a new limit must never shove a turned wheel back
    const int RestoreTries = 3;

    /// <summary>Set and Before: the limits we may have left on the wheel. Old values are the user's own.</summary>
    sealed record Saved(int OldLimit, int OldGame, int Set, int Before);
    /// <summary>Made when building, so trimming the setup file cannot break it.</summary>
    [JsonSerializable(typeof(Saved))] sealed partial class SavedJson : JsonSerializerContext;

    readonly Lock _gate = new();
    readonly IWheelLimit _wheel;
    readonly string _file;
    readonly Action<int> _sleep;
    Saved? _saved;
    bool _done;   // the wheel is known to have _saved.Set
    int _restoreFails;
    Func<string>? _error, _status; // made when shown, so they follow the language

    public LimitKeeper(IWheelLimit wheel, string file, Action<int>? sleep = null)
    {
        _wheel = wheel; _file = file; _sleep = sleep ?? Thread.Sleep;
        try { if (File.Exists(file)) _saved = JsonSerializer.Deserialize(File.ReadAllText(file), SavedJson.Default.Saved); }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { _error = () => T($"The saved wheel limit could not be read. Check the limit in Pit House."); }
        if (_saved is { } s && (!Ok(s.OldLimit) || !Ok(s.OldGame))) { _saved = null; _error = () => T($"The saved wheel limit is not valid. Check the limit in Pit House."); }
    }

    /// <summary>Set when something failed. Nothing more is changed until Reset.</summary>
    public string? Error => _error?.Invoke();
    public string Status => _status?.Invoke() ?? "";
    /// <summary>True while an old limit is waiting to be put back.</summary>
    public bool Pending { get { lock (_gate) return _saved is not null; } }

    public void Reset() { lock (_gate) { _error = null; _restoreFails = 0; } }

    /// <summary>want = degrees to limit to, or null to put the old limit back.</summary>
    public void Step(bool connected, double angle, int? want)
    {
        lock (_gate)
        {
            if (!connected || !double.IsFinite(angle)) { if (want is not null) _status = () => T($"Waiting for the wheel."); return; }
            if (want is { } r) Apply(Math.Clamp(r, Min, Max), angle); else Restore(angle);
        }
    }

    void Apply(int r, double angle)
    {
        if (_error is not null) return;
        if (_done && _saved?.Set == r) { _status = () => T($"The wheel stops at {r / 2}° on each side."); return; }
        if (Math.Abs(angle) > Math.Min(NearMiddle, r / 4.0)) { _status = () => T($"Hold the wheel near the middle to change its limit."); return; }

        int before;
        if (_saved is null)
        {
            if (_wheel.Get() is not { } now) { Fail(() => T($"The wheel did not tell its limit, so nothing was changed. Check that Pit House is open.")); return; }
            // It could not be put back, so do not touch it.
            if (!Ok(now.Limit) || !Ok(now.Game)) { Fail(() => T($"The wheel's limit ({now.Limit}°) could not be put back later, so nothing was changed.")); return; }
            _saved = new(now.Limit, now.Game, r, now.Limit); before = now.Limit;
            if (!Write()) { _saved = null; Fail(() => T($"The old limit could not be saved, so nothing was changed.")); return; }
        }
        else
        {
            var old = _saved; before = old.Set;
            _saved = old with { Set = r, Before = before };
            if (!Write()) { _saved = old; Fail(() => T($"The old limit could not be saved, so nothing was changed.")); return; }
        }
        _done = false;
        if (!_wheel.Set(r, r) || !Becomes(r)) { Fail(() => T($"The wheel did not accept the limit. Check that Pit House is open.")); return; }
        _done = true;
        _status = () => T($"The wheel stops at {r / 2}° on each side.");
    }

    void Restore(double angle)
    {
        _status = null;
        if (_saved is not { } s || _restoreFails >= RestoreTries) return;
        if (_wheel.Get() is not { } now) { RestoreFailed(); return; }
        // Another limit means someone changed it since, for example in Pit House. Keep theirs.
        if (now.Limit != s.Set && now.Limit != s.Before) { Forget(); return; }
        if (now.Limit != s.OldLimit || now.Game != s.OldGame)
        {
            if (Math.Abs(angle) > Math.Max(0, s.OldLimit / 2.0 - 10)) { _status = () => T($"Turn the wheel to the middle to put its old limit back."); return; }
            if (!_wheel.Set(s.OldLimit, s.OldGame) || !Becomes(s.OldLimit)) { RestoreFailed(); return; }
        }
        Forget();
    }

    void RestoreFailed()
    {
        int old = _saved!.OldLimit; // it may be gone when the text is shown
        if (++_restoreFails >= RestoreTries) _error = () => T($"The old wheel limit ({old}°) could not be put back. WheelPad will try again when it next starts, or set it in Pit House.");
    }

    // The wheel can take a moment to report a new limit.
    bool Becomes(int limit)
    {
        for (int i = 0; i < 6; i++) { if (_wheel.Get()?.Limit == limit) return true; _sleep(150); }
        return false;
    }

    void Forget()
    {
        _saved = null; _done = false; _restoreFails = 0;
        try { File.Delete(_file); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    bool Write()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            File.WriteAllText(_file + ".tmp", JsonSerializer.Serialize(_saved!, SavedJson.Default.Saved));
            File.Move(_file + ".tmp", _file, overwrite: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    void Fail(Func<string> why) { _error = why; _status = null; }
    static bool Ok(int v) => v is >= Min and <= Max;
}
