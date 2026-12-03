using WheelPad;
using Xunit;

public class MapperTests
{
    static Profile P(double range = 270, double dz = 0, double curve = 1) => new() { SteeringRange = range, DeadZone = dz, SteeringCurve = curve };

    [Theory]
    [InlineData(0, 0)] [InlineData(135, 32767)] [InlineData(-135, -32767)] [InlineData(900, 32767)] [InlineData(-900, -32767)] [InlineData(67.5, 16384)]
    public void Steering(double angle, int want) => Assert.InRange(Mapper.Steer(angle, P()), want - 1, want + 1);

    [Theory] [InlineData(double.NaN)] [InlineData(double.PositiveInfinity)]
    public void BadAngleIsCenter(double a) => Assert.Equal(0, Mapper.Steer(a, P()));

    [Theory] [InlineData(0, 1)] [InlineData(.24, 1)] [InlineData(.5, .3)] [InlineData(.24, 3)]
    public void SteeringNeverJumpsOrReverses(double dz, double curve)
    {
        var p = P(dz: dz, curve: curve); int prev = Mapper.Steer(-140, p);
        for (double a = -140; a <= 140; a += 0.05)
        {
            int v = Mapper.Steer(a, p);
            Assert.True(v >= prev, $"reversed at {a}");
            if (curve >= 1) Assert.True(v - prev < 700, $"jump {v - prev} at {a}");
            prev = v;
        }
    }

    [Fact] public void DeadZoneIsSkipped() => Assert.True(Mapper.Steer(135 * 0.03, P(dz: .24)) > 7849);
    [Fact] public void Symmetric() { for (double a = 0; a < 140; a += .7) Assert.Equal(Mapper.Steer(a, P(dz: .2)), -Mapper.Steer(-a, P(dz: .2))); }
    [Fact] public void Invert() { var p = P(); p.InvertSteering = true; Assert.Equal(-32767, Mapper.Steer(135, p)); }

    [Theory] [InlineData(0, 0)] [InlineData(0.01, 0)] [InlineData(.5, 128)] [InlineData(1, 255)] [InlineData(double.NaN, 0)]
    public void Pedals(double v, int want) => Assert.InRange(Mapper.Pedal(v, new PedalSettings()), want - 1, want + 1);

    [Fact]
    public void DisconnectedReleasesEverything()
    {
        var w = new WheelState { Connected = false, Angle = 90, Gas = 1, Brake = 1 }; w.Pressed.Add(3);
        var p = P(); p.Buttons[PadButton.B] = 3;
        Assert.Equal(default, Mapper.Map(w, p));
    }

    [Fact]
    public void GasIsRightTriggerBrakeIsLeft()
    {
        var w = new WheelState { Connected = true, Gas = 1, Brake = 0 }; w.Pressed.Add(3);
        var p = P(); p.Buttons[PadButton.RB] = 3;
        Assert.Equal(new PadFrame(0x200, 0, 255, 0, 0, 0, 0), Mapper.Map(w, p));
    }
}

public class FrameAndProfileTests
{
    [Fact]
    public void FrameRoundTrip()
    {
        var f = new PadFrame(0xF3FF, 1, 254, -32768, 32767, -5, 7); var b = new byte[PadFrame.Size]; f.Write(b);
        Assert.Equal(f, PadFrame.Read(b)); Assert.Equal(PadFrame.State, b[0]);
    }

    [Theory] [InlineData("Dark", "Dark")] [InlineData("Pink", "System")]
    public void SettingsSaveLoad(string theme, string want)
    {
        var f = Path.Combine(Tmp(), "a", "settings.json"); new AppSettings { Theme = theme }.Save(f);
        Assert.Equal(want, AppSettings.Load(f).Theme);
    }

    [Theory] [InlineData("Indonesian", "Indonesian")] [InlineData("English", "English")] [InlineData("Klingon", "System")]
    public void LanguageSaveLoad(string language, string want)
    {
        var f = Path.Combine(Tmp(), "settings.json"); new AppSettings { Language = language, Theme = "Dark" }.Save(f);
        Assert.Equal((want, "Dark"), (AppSettings.Load(f).Language, AppSettings.Load(f).Theme));
    }

    [Fact]
    public void OldSettingsFollowTheLanguageOfWindows() { var f = Path.Combine(Tmp(), "settings.json"); File.WriteAllText(f, "{\"Theme\":\"Dark\"}"); Assert.Equal(("Dark", "System"), (AppSettings.Load(f).Theme, AppSettings.Load(f).Language)); }

    [Fact]
    public void BrokenSettingsAreNormalSettings()
    {
        var f = Path.Combine(Tmp(), "settings.json"); Assert.Equal("System", AppSettings.Load(f).Theme);
        File.WriteAllText(f, "{oops"); Assert.Equal("System", AppSettings.Load(f).Theme);
    }

    static string Tmp() => Directory.CreateTempSubdirectory("wp").FullName;

    [Fact]
    public void SaveLoad()
    {
        var s = new ProfileStore(Tmp());
        var p = new Profile { Name = "My game: test/..", Game = "MyGame", SteeringRange = 300 }; p.Buttons[PadButton.Y] = 12; s.Save(p);
        var q = Assert.Single(s.Load());
        Assert.Equal(("My game: test/..", "MyGame", 300d, 12), (q.Name, q.Game, q.SteeringRange, q.Buttons[PadButton.Y]));
        s.Delete(p.Name); Assert.Equal("Default", Assert.Single(s.Load()).Name);
    }

    [Theory]
    [InlineData("v1.5", "v1_5", true)] [InlineData("F1: 24", "f1_ 24", true)] [InlineData("A", "A", true)] [InlineData("A", "B", false)]
    public void SameFile(string a, string b, bool want) => Assert.Equal(want, new ProfileStore(Tmp()).SameFile(a, b));

    // Screen readers read this out.
    [Fact] public void ProfileTextIsItsName() => Assert.Equal("My game", new Profile { Name = "My game" }.ToString());

    [Fact]
    public void BrokenFileIsReportedAndSkipped()
    {
        var d = Tmp(); File.WriteAllText(Path.Combine(d, "x.json"), "{oops"); var s = new ProfileStore(d);
        Assert.Single(s.Load()); Assert.Equal(["x.json"], s.Problems);
    }

    [Fact]
    public void BadNumbersAreLimited()
    {
        var p = new Profile { SteeringRange = 0, DeadZone = 9, SteeringCurve = double.NaN, Gas = new() { Min = 1, Max = 0 } }.Sanitize();
        Assert.Equal(40, p.SteeringRange); Assert.Equal(.5, p.DeadZone); Assert.Equal(1, p.SteeringCurve); Assert.True(p.Gas.Max > p.Gas.Min);
    }
}
