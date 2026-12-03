using WheelPad;
using Xunit;

public class RestartLimitTests
{
    [Fact]
    public void Stops_after_the_limit()
    {
        var r = new RestartLimit(3, 120000);
        Assert.True(r.TryUse(0)); Assert.True(r.TryUse(1000)); Assert.True(r.TryUse(2000));
        Assert.False(r.TryUse(3000)); Assert.False(r.TryUse(119000));
    }

    [Fact]
    public void Allows_again_when_old_restarts_are_out_of_the_window()
    {
        var r = new RestartLimit(3, 120000);
        r.TryUse(0); r.TryUse(1000); r.TryUse(2000);
        Assert.True(r.TryUse(120001));   // the first one is now too old
        Assert.False(r.TryUse(120500));  // the others still count
    }

    [Fact]
    public void A_refused_try_does_not_count()
    {
        var r = new RestartLimit(1, 1000);
        Assert.True(r.TryUse(0)); Assert.False(r.TryUse(500)); Assert.False(r.TryUse(900)); Assert.True(r.TryUse(1001));
    }
}
