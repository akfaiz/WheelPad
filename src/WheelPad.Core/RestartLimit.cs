namespace WheelPad;

/// <summary>Allows only a few restarts in a time window, so a program that keeps failing is not restarted forever.</summary>
public sealed class RestartLimit(int max, long windowMs)
{
    readonly Queue<long> _times = new();

    public bool TryUse(long nowMs)
    {
        while (_times.Count > 0 && nowMs - _times.Peek() > windowMs) _times.Dequeue();
        if (_times.Count >= max) return false;
        _times.Enqueue(nowMs);
        return true;
    }
}
