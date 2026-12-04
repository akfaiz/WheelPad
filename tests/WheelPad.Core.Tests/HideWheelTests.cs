using WheelPad;
using Xunit;

public class HideWheelTests
{
    const string Me = @"\Device\HarddiskVolume3\Program Files\WheelPad\WheelPad.exe";
    const string Pit = @"\Device\HarddiskVolume3\Program Files (x86)\MOZA Pit House\MOZA Pit House.exe";
    const string Other = @"\Device\HarddiskVolume3\Tools\Other.exe";
    const string Wheel = @"HID\VID_346E&PID_0005&MI_02\8&1A2B&0&0000";

    sealed class Fake : IHidHide
    {
        public bool Active { get; set; } = true;
        public bool Inverse { get; set; }
        public List<string> List = [Other];
        public List<string> Hidden = [];
        public List<string> Calls = [];
        public bool Busy;
        public List<string> Allowed() => [.. List];
        public void Allow(IReadOnlyList<string> programs) { Calls.Add("allow"); List = [.. programs]; }
        public void Hide(IReadOnlyList<string> devices) { if (Busy) throw new IOException("busy"); Calls.Add("hide"); Hidden = [.. devices]; }
        public void ShowAll() { Calls.Add("show"); Hidden = []; }
        public void Dispose() { }
    }

    readonly Fake _h = new();
    List<string> _wheels = [Wheel], _running = [Pit, Other];

    WheelHider Make(Fake? h) => new(() => h, () => _wheels, () => _running, () => Me);

    [Fact]
    public void AllowsWheelPadAndPitHouseBeforeHiding()
    {
        var w = Make(_h); w.Hide();
        Assert.Equal(HideState.Hidden, w.State);
        Assert.Equal([Other, Me, Pit], _h.List); // what was allowed stays
        Assert.Equal([Wheel], _h.Hidden);
        Assert.Equal(["allow", "hide"], _h.Calls);
    }

    [Fact]
    public void DoesNotWriteTheListWhenNothingIsMissing()
    {
        _h.List = [Me.ToUpperInvariant(), Pit]; var w = Make(_h); w.Hide();
        Assert.Equal(["hide"], _h.Calls);
    }

    [Fact]
    public void NeverHidesTheWheelFromPitHouse()
    {
        _running = [Other]; var w = Make(_h); w.Hide();
        Assert.Equal(HideState.NoPitHouse, w.State); Assert.Empty(_h.Calls);
    }

    [Fact]
    public void PitHouseAllowedBeforeNeedNotRun()
    {
        _h.List = [Pit]; _running = []; var w = Make(_h); w.Hide();
        Assert.Equal(HideState.Hidden, w.State);
    }

    [Fact]
    public void SaysWhyNothingIsHidden()
    {
        var none = Make(null); none.Hide(); Assert.Equal(HideState.NotInstalled, none.State);
        _wheels = []; var w = Make(_h); w.Hide(); Assert.Equal(HideState.NoWheel, w.State); Assert.Empty(_h.Calls);
        _wheels = [Wheel]; _h.Busy = true; w.Hide(); Assert.Equal(HideState.Failed, w.State); Assert.Contains("busy", w.Message());
    }

    [Fact]
    public void HidHideSwitchedOffIsNotCalledHidden()
    {
        _h.Active = false; var w = Make(_h); w.Hide();
        Assert.Equal(HideState.Disabled, w.State);
    }

    [Fact]
    public void AnInvertedListHidesNothing()
    {
        var w = Make(_h); w.Hide(); _h.Inverse = true; w.Hide();
        Assert.Equal(HideState.Inverse, w.State); Assert.Empty(_h.Hidden);
    }

    [Fact]
    public void ShowStopsHidingOnlyAfterItHid()
    {
        var w = Make(_h); w.Show(); Assert.Empty(_h.Calls);
        w.Hide(); w.Show();
        Assert.Equal(HideState.Off, w.State); Assert.Empty(_h.Hidden); Assert.Equal("", w.Message());
    }

    [Theory]
    [InlineData(@"\\?\hid#vid_346e&pid_0005&mi_02#8&1a2b&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}", Wheel)]
    [InlineData("", null)] [InlineData(@"\\?\hid", null)] [InlineData(@"\\?\#{x}", null)]
    public void FindsTheDeviceId(string path, string? want) => Assert.Equal(want, WheelHider.InstanceId(path));

    [Theory] [InlineData] [InlineData("a")] [InlineData("a", "b c")]
    public void ListsGoThereAndBack(params string[] items)
    {
        var bytes = WheelHider.ToList(items);
        Assert.Equal(items, WheelHider.FromList(bytes));
        Assert.Equal(Math.Max(4, items.Sum(i => (i.Length + 1) * 2) + 2), bytes.Length); // the driver wants two zeros at the end
    }
}
