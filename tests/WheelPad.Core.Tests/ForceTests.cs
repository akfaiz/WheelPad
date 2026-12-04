using WheelPad;
using Xunit;

public class ForceTests
{
    sealed class Fake : IWheelForce
    {
        public List<(int S, int L, int V)> Calls = []; public int Stops; public bool Throw;
        public void Apply(ForceSet x) { if (Throw) throw new Exception("x"); Calls.Add((x.Spring, x.SpringLimit, x.ShakeLow + x.ShakeHigh)); }
        public void StopAll() => Stops++;
        public void Dispose() { }
    }
    static Profile P(double c = 1, double s = 1) => new() { CenterStrength = c, ShakeStrength = s };

    [Fact] public void NewProfileHasNoForce() => Assert.Equal(default, ForceController.Compute(new Profile(), 255, 255, 1));

    [Fact]
    public void OffUntilEnabled()
    {
        var f = new Fake(); var c = new ForceController(f);
        for (int t = 0; t < 2000; t += 50) c.Tick(true, P(), 255, 255, t);
        Assert.Empty(f.Calls); Assert.Equal(0, f.Stops);
    }

    [Theory] [InlineData(1, 1)] [InlineData(99, 99)] [InlineData(double.NaN, double.PositiveInfinity)]
    public void NeverAboveTheLimit(double center, double shake)
    {
        foreach (var (l, r) in new (byte, byte)[] { (0, 0), (255, 0), (0, 255), (255, 255), (90, 200) })
        {
            var x = ForceController.Compute(new Profile { CenterStrength = center, ShakeStrength = shake, Smoothness = center, LightShake = shake, CenterReach = center }, l, r, 50);
            Assert.InRange(x.Total, 0, ForceController.MaxForce);
            foreach (int v in new[] { x.Spring, x.SpringLimit, x.Damper, x.DamperLimit, x.ShakeLow, x.ShakeHigh }) Assert.InRange(v, 0, 10000);
        }
    }

    [Fact]
    public void GrowsSlowly()
    {
        var f = new Fake(); var c = new ForceController(f); c.Enable();
        c.Tick(true, P(), 0, 0, 0); c.Tick(true, P(), 0, 0, 100); c.Tick(true, P(), 0, 0, 2000);
        Assert.Equal(300, f.Calls[0].L); Assert.Equal(3000, f.Calls[^1].L);
    }

    [Fact]
    public void RefreshesSoTheForceStaysAlive()
    {
        var f = new Fake(); var c = new ForceController(f); c.Enable();
        for (int t = 0; t <= 1000; t += 50) c.Tick(true, P(), 0, 0, t);
        int n = f.Calls.Count; for (int t = 1050; t <= 2000; t += 50) c.Tick(true, P(), 0, 0, t);
        Assert.InRange(f.Calls.Count - n, 4, 6);
    }

    [Fact]
    public void DisconnectTurnsOff()
    {
        var f = new Fake(); var c = new ForceController(f); c.Enable();
        c.Tick(true, P(), 0, 0, 0); c.Tick(true, P(), 0, 0, 500); c.Tick(false, P(), 0, 0, 550);
        Assert.False(c.Enabled); Assert.Equal(1, f.Stops);
        int n = f.Calls.Count; c.Tick(true, P(), 0, 0, 600); Assert.Equal(n, f.Calls.Count); // stays off
    }

    [Fact]
    public void MotorErrorTurnsOff()
    {
        var f = new Fake { Throw = true }; var c = new ForceController(f); c.Enable();
        c.Tick(true, P(), 0, 0, 0); c.Tick(true, P(), 0, 0, 500);
        Assert.False(c.Enabled); Assert.Equal(1, f.Stops); Assert.NotNull(c.Error);
    }

    [Fact]
    public void EachGameMotorHasItsOwnShake()
    {
        var left = ForceController.Compute(P(0), 255, 0, 1); var right = ForceController.Compute(P(0), 0, 255, 1); var both = ForceController.Compute(P(0), 255, 255, 1);
        Assert.Equal((3000, 0), (left.ShakeLow, left.ShakeHigh)); Assert.Equal((0, 3000), (right.ShakeLow, right.ShakeHigh));
        Assert.Equal((1500, 1500), (both.ShakeLow, both.ShakeHigh));
    }

    [Fact]
    public void SmoothnessAloneIsOnlyADamper()
    {
        var x = ForceController.Compute(new Profile { Smoothness = .5 }, 0, 0, 1);
        Assert.Equal(new ForceSet(0, 0, 5000, 1500, 0, 0), x);
    }

    [Theory] [InlineData(.05, .3, 500)] [InlineData(1, .3, 10000)] [InlineData(.5, .3, 5000)] [InlineData(.05, .05, 3000)] [InlineData(.05, .6, 250)] [InlineData(1, .05, 10000)]
    public void CenterReachSetsHowSteepThePullIs(double strength, double reach, int steep)
    {
        var x = ForceController.Compute(new Profile { CenterStrength = strength, CenterReach = reach }, 0, 0, 1);
        Assert.Equal(steep, x.Spring);
        Assert.Equal((int)(strength * ForceController.MaxForce), x.SpringLimit); // reach never changes how strong it gets
    }

    [Fact]
    public void LightShakeTurnsDownOnlyTheLightMotor()
    {
        var p = P(0); p.LightShake = .5;
        var right = ForceController.Compute(p, 0, 255, 1); var both = ForceController.Compute(p, 255, 255, 1);
        Assert.Equal((0, 1500), (right.ShakeLow, right.ShakeHigh));
        Assert.Equal((1500, 750), (both.ShakeLow, both.ShakeHigh));
    }

    [Fact]
    public void ShakingStopsWhenTheGameStops()
    {
        var f = new Fake(); var c = new ForceController(f); c.Enable();
        c.Tick(true, P(0), 200, 0, 0); c.Tick(true, P(0), 200, 0, 1000); c.Tick(true, P(0), 0, 0, 1050);
        Assert.Equal(1, f.Stops); Assert.True(c.Enabled);
    }
}
