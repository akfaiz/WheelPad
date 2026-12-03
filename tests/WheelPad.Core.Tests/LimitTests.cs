using WheelPad;
using Xunit;

public class LimitTests : IDisposable
{
    sealed class Fake : IWheelLimit
    {
        public int Limit = 900, Game = 900; public bool Silent, Refuse; public List<(int, int)> Sets = [];
        public (int, int)? Get() => Silent ? null : (Limit, Game);
        public bool Set(int l, int g) { Sets.Add((l, g)); if (Refuse) return false; Limit = l; Game = g; return true; }
    }
    readonly string _dir = Path.Combine(Path.GetTempPath(), "wheelpad-limit-" + Guid.NewGuid());
    string FilePath => Path.Combine(_dir, "limit.json");
    LimitKeeper K(Fake f) => new(f, FilePath, _ => { });
    public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

    [Fact]
    public void Does_nothing_until_asked()
    {
        var f = new Fake(); var k = K(f);
        k.Step(true, 0, null);
        Assert.Empty(f.Sets); Assert.False(k.Pending);
    }

    [Fact]
    public void Sets_and_puts_back()
    {
        var f = new Fake { Limit = 900, Game = 540 }; var k = K(f);
        k.Step(true, 0, 270); Assert.Equal((270, 270), (f.Limit, f.Game)); Assert.True(File.Exists(FilePath));
        k.Step(true, 100, 270); Assert.Single(f.Sets); // no repeated writes
        k.Step(true, 0, null); Assert.Equal((900, 540), (f.Limit, f.Game)); Assert.False(File.Exists(FilePath));
    }

    [Theory] [InlineData(21)] [InlineData(-400)] [InlineData(double.NaN)]
    public void Never_changes_the_limit_while_the_wheel_is_turned(double angle)
    {
        var f = new Fake(); K(f).Step(true, angle, 270);
        Assert.Empty(f.Sets);
    }

    [Fact]
    public void Does_nothing_while_disconnected()
    {
        var f = new Fake(); K(f).Step(false, 0, 270);
        Assert.Empty(f.Sets); Assert.False(File.Exists(FilePath));
    }

    [Fact]
    public void Does_not_touch_a_limit_it_could_not_put_back()
    {
        var f = new Fake { Limit = 2700 }; var k = K(f);
        k.Step(true, 0, 270);
        Assert.Empty(f.Sets); Assert.NotNull(k.Error); Assert.False(k.Pending);
    }

    [Fact]
    public void Does_not_touch_a_wheel_that_does_not_answer()
    {
        var f = new Fake { Silent = true }; var k = K(f);
        k.Step(true, 0, 270);
        Assert.Empty(f.Sets); Assert.NotNull(k.Error);
    }

    [Fact]
    public void Puts_back_after_a_crash()
    {
        var f = new Fake(); K(f).Step(true, 0, 270);   // then the app "crashes"
        var k = K(f); Assert.True(k.Pending);
        k.Step(true, 0, null); Assert.Equal(900, f.Limit); Assert.False(File.Exists(FilePath));
    }

    [Fact]
    public void Crash_before_the_second_change_still_puts_back()
    {
        var f = new Fake(); var k = K(f); k.Step(true, 0, 270);
        f.Refuse = true; k.Step(true, 0, 400);          // the file says 400, but the wheel still has 270
        f.Refuse = false; var k2 = K(f); k2.Step(true, 0, null);
        Assert.Equal(900, f.Limit);
    }

    [Fact]
    public void Two_changes_keep_the_first_old_limit()
    {
        var f = new Fake(); var k = K(f);
        k.Step(true, 0, 270); k.Step(true, 0, 400); k.Step(true, 0, null);
        Assert.Equal(900, f.Limit);
    }

    [Fact]
    public void Keeps_a_limit_the_user_changed_elsewhere()
    {
        var f = new Fake(); var k = K(f); k.Step(true, 0, 270);
        f.Limit = 720; k.Step(true, 0, null);
        Assert.Equal(720, f.Limit); Assert.False(File.Exists(FilePath));
    }

    [Fact]
    public void Does_not_put_back_a_smaller_limit_while_the_wheel_is_turned()
    {
        var f = new Fake { Limit = 180, Game = 180 }; var k = K(f); k.Step(true, 0, 900);
        k.Step(true, 300, null); Assert.Equal(900, f.Limit); Assert.True(k.Pending);
        k.Step(true, 0, null); Assert.Equal(180, f.Limit);
    }

    [Fact]
    public void Gives_up_putting_back_but_keeps_the_file()
    {
        var f = new Fake(); var k = K(f); k.Step(true, 0, 270); f.Refuse = true;
        for (int i = 0; i < 10; i++) k.Step(true, 0, null);
        Assert.Equal(4, f.Sets.Count); Assert.NotNull(k.Error); Assert.True(File.Exists(FilePath));
    }

    [Fact]
    public void A_refused_limit_stops_trying()
    {
        var f = new Fake { Refuse = true }; var k = K(f);
        for (int i = 0; i < 5; i++) k.Step(true, 0, 270);
        Assert.Single(f.Sets); Assert.NotNull(k.Error);
    }

    [Theory] [InlineData("")] [InlineData("not json")] [InlineData("{\"OldLimit\":5,\"OldGame\":5,\"Set\":270,\"Before\":5}")]
    public void A_bad_file_is_never_sent_to_the_wheel(string text)
    {
        Directory.CreateDirectory(_dir); File.WriteAllText(FilePath, text);
        var f = new Fake { Limit = 270 }; var k = K(f); k.Step(true, 0, null);
        Assert.Empty(f.Sets); Assert.NotNull(k.Error);
    }
}
