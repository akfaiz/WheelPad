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

    [Theory] [InlineData(0, 0)] [InlineData(0.02, 0)] [InlineData(0.5, 159)] [InlineData(1, 255)] [InlineData(double.NaN, 0)]
    public void PedalSkipsTheGameDeadZone(double v, int want) => Assert.InRange(Mapper.Pedal(v, new PedalSettings { DeadZone = .24 }), want - 1, want + 1);

    [Theory] [InlineData(0, 1)] [InlineData(.4, 1)] [InlineData(.24, 2.5)] [InlineData(.24, .5)]
    public void PedalNeverReversesAndFullStaysFull(double dz, double curve)
    {
        var s = new PedalSettings { DeadZone = dz, Curve = curve }; double prev = 0;
        for (double v = 0; v <= 1; v += 0.001) { double o = Mapper.Output(v, s); Assert.InRange(o, prev, 1); prev = o; }
        Assert.Equal(1, Mapper.Output(1, s), 9);
    }

    [Fact] public void ALightTouchGetsPastTheGameDeadZone() => Assert.True(Mapper.Output(.05, new PedalSettings { DeadZone = .2 }) > .2);
    [Fact] public void HandbrakePushSkipsItsDeadZone() => Assert.True(Mapper.Map(new WheelState { Connected = true, Handbrake = .05 }, new Profile { HandbrakeUse = StickPush.RightStickUp, Handbrake = new() { DeadZone = .24 } }).Ry > 7849);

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

    static (WheelState, Profile) Holding(double angle, PadButton[] held)
    {
        var w = new WheelState { Connected = true, Angle = angle }; var p = P(); p.Buttons = [];
        foreach (var b in Enum.GetValues<PadButton>()) { int i = p.Buttons.Count + 1; p.Buttons[b] = i; if (held.Contains(b)) w.Pressed.Add(i); }
        return (w, p);
    }
    static PadFrame Look(params PadButton[] held) => At(0, held);
    static PadFrame At(double angle, params PadButton[] held) { var (w, p) = Holding(angle, held); return Mapper.Map(w, p); }

    [Theory]
    [InlineData(PadButton.LookUp, 0, 32767)] [InlineData(PadButton.LookDown, 0, -32767)] [InlineData(PadButton.LookLeft, -32767, 0)] [InlineData(PadButton.LookRight, 32767, 0)]
    public void LookPushesOnlyTheRightStick(PadButton b, int x, int y) => Assert.Equal(new PadFrame(0, 0, 0, 0, 0, (short)x, (short)y), Look(b));

    [Fact] public void LookSlantedStaysInACircle() => Assert.Equal(new PadFrame(0, 0, 0, 0, 0, -23170, 23170), Look(PadButton.LookUp, PadButton.LookLeft));
    [Fact] public void OppositeLooksCancelOut() => Assert.Equal(default, Look(PadButton.LookUp, PadButton.LookDown, PadButton.LookLeft, PadButton.LookRight));
    [Fact] public void LookWorksWithButtons() => Assert.Equal(new PadFrame(0x1000, 0, 0, 0, 0, 32767, 0), Look(PadButton.A, PadButton.LookRight));

    [Theory]
    [InlineData(PadButton.WalkUp, 0, 32767)] [InlineData(PadButton.WalkDown, 0, -32767)] [InlineData(PadButton.WalkLeft, -32767, 0)] [InlineData(PadButton.WalkRight, 32767, 0)]
    public void WalkPushesOnlyTheLeftStick(PadButton b, int x, int y) => Assert.Equal(new PadFrame(0, 0, 0, (short)x, (short)y, 0, 0), Look(b));

    [Fact] public void WalkSlantedStaysInACircle() => Assert.Equal(new PadFrame(0, 0, 0, 23170, 23170, 0, 0), Look(PadButton.WalkUp, PadButton.WalkRight));
    [Fact] public void WalkAndLookTogether() => Assert.Equal(new PadFrame(0, 0, 0, 0, 32767, -32767, 0), Look(PadButton.WalkUp, PadButton.LookLeft));

    [Theory] [InlineData(PadButton.WalkUp, 0)] [InlineData(PadButton.WalkLeft, -32767)]
    public void WhileWalkingATurnedWheelDoesNotSteer(PadButton b, int x) => Assert.Equal((short)x, At(100, b).Lx);

    [Fact] public void TheWheelSteersAgainAfterWalking() => Assert.Equal(Mapper.Steer(100, P()), At(100).Lx);
    [Fact] public void OppositeWalksStopButStillHoldTheWheel() => Assert.Equal(new PadFrame(0, 0, 0, 0, 0, 0, 0), At(100, PadButton.WalkLeft, PadButton.WalkRight));

    [Fact]
    public void WalkAndClutchOnTheLeftStickDoNotAddUp()
    {
        var (w, p) = Holding(0, [PadButton.WalkUp]); p.ClutchUse = StickPush.LeftStickUp; w.Clutch = 1;
        Assert.Equal(32767, Mapper.Map(w, p).Ly);
        p.ClutchUse = StickPush.LeftStickDown; Assert.Equal(0, Mapper.Map(w, p).Ly);
    }

    [Fact]
    public void SendsTellsWhatTheGameGets()
    {
        foreach (var b in Enum.GetValues<PadButton>())
        {
            var (w, p) = Holding(0, [b]); var f = Mapper.Map(w, p); uint held = Mapper.Held(w, p);
            Assert.Equal([b], Enum.GetValues<PadButton>().Where(x => Mapper.Sends(f, held, x)));
        }
        Assert.DoesNotContain(Enum.GetValues<PadButton>(), x => Mapper.Sends(default, 0, x));
        var (sw, sp) = Holding(100, []); // steering is not walking
        Assert.DoesNotContain(Enum.GetValues<PadButton>(), x => Mapper.Sends(Mapper.Map(sw, sp), Mapper.Held(sw, sp), x));
    }

    static PadFrame Clutch(StickPush use, double v, params PadButton[] held)
    {
        var w = new WheelState { Connected = true, Clutch = v }; var p = P(); p.ClutchUse = use; p.Buttons = [];
        foreach (var b in held) { int i = p.Buttons.Count + 1; p.Buttons[b] = i; w.Pressed.Add(i); }
        return Mapper.Map(w, p);
    }

    [Theory]
    [InlineData(StickPush.None, 0, 0)] [InlineData(StickPush.RightStickUp, 0, 32767)] [InlineData(StickPush.RightStickDown, 0, -32767)] [InlineData(StickPush.LeftStickUp, 32767, 0)] [InlineData(StickPush.LeftStickDown, -32767, 0)]
    public void ClutchPushesOnlyItsStick(StickPush use, int ly, int ry)
    {
        Assert.Equal(new PadFrame(0, 0, 0, 0, (short)ly, 0, (short)ry), Clutch(use, 1));
        Assert.Equal(default, Clutch(use, 0)); Assert.Equal(default, Clutch(use, double.NaN));
    }

    [Fact] public void ClutchIsGradual() => Assert.InRange(Clutch(StickPush.RightStickUp, .5).Ry, 16383, 16384);

    [Fact]
    public void ClutchAndLookTogetherStayInRange()
    {
        Assert.Equal(32767, Clutch(StickPush.RightStickUp, 1, PadButton.LookUp).Ry);
        Assert.Equal(-32767, Clutch(StickPush.RightStickDown, 1, PadButton.LookDown).Ry);
        Assert.Equal(0, Clutch(StickPush.RightStickUp, 1, PadButton.LookDown).Ry);
    }

    [Fact] public void ClutchLeavesSteeringAlone() { var w = new WheelState { Connected = true, Angle = 135, Clutch = 1 }; var p = P(); p.ClutchUse = StickPush.LeftStickUp; Assert.Equal((32767, 32767), (Mapper.Map(w, p).Lx, Mapper.Map(w, p).Ly)); }
    static PadFrame Hand(StickPush use, double v, StickPush clutchUse = StickPush.None, double clutch = 0)
    {
        var p = P(); p.HandbrakeUse = use; p.ClutchUse = clutchUse; p.Buttons = [];
        return Mapper.Map(new WheelState { Connected = true, Handbrake = v, Clutch = clutch }, p);
    }

    [Theory]
    [InlineData(StickPush.None, 0, 0)] [InlineData(StickPush.RightStickUp, 0, 32767)] [InlineData(StickPush.RightStickDown, 0, -32767)] [InlineData(StickPush.LeftStickUp, 32767, 0)] [InlineData(StickPush.LeftStickDown, -32767, 0)]
    public void HandbrakePushesOnlyItsStick(StickPush use, int ly, int ry)
    {
        Assert.Equal(new PadFrame(0, 0, 0, 0, (short)ly, 0, (short)ry), Hand(use, 1));
        Assert.Equal(default, Hand(use, 0)); Assert.Equal(default, Hand(use, double.NaN));
    }

    [Fact] public void HandbrakeIsGradual() => Assert.InRange(Hand(StickPush.LeftStickDown, .5).Ly, -16384, -16383);

    [Fact]
    public void ClutchAndHandbrakeTogetherStayInRange()
    {
        Assert.Equal(32767, Hand(StickPush.LeftStickUp, 1, StickPush.LeftStickUp, 1).Ly); // the same way: the stronger one
        Assert.InRange(Hand(StickPush.LeftStickUp, .5, StickPush.LeftStickUp, .25).Ly, 16383, 16384);
        Assert.Equal(0, Hand(StickPush.RightStickUp, 1, StickPush.RightStickDown, 1).Ry); // opposite ways cancel out
        var both = Hand(StickPush.RightStickUp, 1, StickPush.LeftStickDown, 1); Assert.Equal((-32767, 32767), ((int)both.Ly, (int)both.Ry));
    }

    [Fact] public void BadHandbrakeUseIsOff() => Assert.Equal(StickPush.None, new Profile { HandbrakeUse = (StickPush)99 }.Sanitize().HandbrakeUse);
    [Fact] public void BadClutchUseIsOff() => Assert.Equal(StickPush.None, new Profile { ClutchUse = (StickPush)99 }.Sanitize().ClutchUse);
    [Fact] public void DisconnectedReleasesClutch() => Assert.Equal(default, Mapper.Map(new WheelState { Clutch = 1 }, new Profile { ClutchUse = StickPush.LeftStickUp }));

    // Inputs 1, 2 and 3 send A, B and X. 8 and 9 are combination keys.
    static PadFrame Combo(int[] held, params ButtonCombo[] combos)
    {
        var w = new WheelState { Connected = true }; foreach (var i in held) w.Pressed.Add(i);
        var p = P(); p.Buttons = new() { [PadButton.A] = 1, [PadButton.B] = 2, [PadButton.X] = 3 }; p.ComboKeys = [8, 9]; p.Combos = combos;
        return Mapper.Map(w, p);
    }

    [Fact] public void ComboSendsItsButtonInsteadOfTheInputs() => Assert.Equal(new PadFrame(0, 0, 0, 0, 0, 0, 32767), Combo([8, 2], new ButtonCombo(8, 2, PadButton.LookUp)));
    [Fact] public void AKeyAloneSendsNothing() => Assert.Equal(default, Combo([8], new ButtonCombo(8, 2, PadButton.LookUp)));
    [Fact] public void TheInputAloneSendsItsOwnButton() => Assert.Equal(new PadFrame(0x2000, 0, 0, 0, 0, 0, 0), Combo([2], new ButtonCombo(8, 2, PadButton.Y)));
    [Fact] public void AnInputWithNoComboForTheKeySendsItsOwnButton() => Assert.Equal(new PadFrame(0x1000, 0, 0, 0, 0, 0, 0), Combo([8, 1], new ButtonCombo(8, 2, PadButton.Y)));
    [Fact] public void EachKeyHasItsOwnCombos() => Assert.Equal(new PadFrame(0x0010, 0, 0, 0, 0, 0, 0), Combo([9, 2], new ButtonCombo(8, 2, PadButton.Y), new ButtonCombo(9, 2, PadButton.Start)));
    [Fact] public void ComboLeavesOtherButtonsAlone() => Assert.Equal(new PadFrame(0x8000 | 0x4000, 0, 0, 0, 0, 0, 0), Combo([8, 2, 3], new ButtonCombo(8, 2, PadButton.Y)));
    [Fact] public void DisconnectedReleasesCombos() => Assert.Equal(default, Mapper.Map(new WheelState { Pressed = { 1, 2 } }, new Profile { ComboKeys = [1], Combos = [new(1, 2, PadButton.A)] }));

    [Fact]
    public void BadKeysAndCombosAreRemoved()
    {
        var p = new Profile
        {
            ComboKeys = [1, 1, 2, 3, 4, 5], Buttons = new() { [PadButton.A] = 1, [PadButton.B] = 7, [PadButton.X] = 8 },
            Combos = [new(1, 7, PadButton.Y), new(6, 7, PadButton.Back), new(1, 2, PadButton.Start), new(1, 9, (PadButton)3), new(1, 9, PadButton.X), new(2, 9, PadButton.Y), null!],
        }.Sanitize();
        Assert.Equal([1, 2, 3, 4], p.ComboKeys); // at most 4, each once
        Assert.Equal(new Dictionary<PadButton, int> { [PadButton.B] = 7, [PadButton.X] = 8 }, p.Buttons); // a key is not a button
        Assert.Equal([new ButtonCombo(1, 7, PadButton.Y)], p.Combos); // unknown key, key as input, bad button, button set twice
        Assert.Empty(new Profile { ComboKeys = null!, Combos = null! }.Sanitize().Combos);
    }

    [Fact]
    public void DisconnectedReleasesLook()
    {
        var w = new WheelState(); w.Pressed.Add(3);
        var p = P(); p.Buttons[PadButton.LookLeft] = 3;
        Assert.Equal(default, Mapper.Map(w, p));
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
        var p = new Profile { Name = "My game: test/..", Game = "MyGame", SteeringRange = 300 }; p.Buttons[PadButton.Y] = 12; p.Buttons[PadButton.LookLeft] = 13; p.ComboKeys = [Inputs.Clutch]; p.Combos = [new(Inputs.Clutch, 4, PadButton.LookUp)]; p.ClutchUse = StickPush.RightStickDown; p.Clutch.Min = .2; p.HandbrakeUse = StickPush.LeftStickUp; p.Handbrake.Max = .8; s.Save(p);
        var q = Assert.Single(s.Load());
        Assert.Equal(("My game: test/..", "MyGame", 300d, 12, 13, StickPush.RightStickDown, .2), (q.Name, q.Game, q.SteeringRange, q.Buttons[PadButton.Y], q.Buttons[PadButton.LookLeft], q.ClutchUse, q.Clutch.Min));
        Assert.Equal((StickPush.LeftStickUp, .8), (q.HandbrakeUse, q.Handbrake.Max));
        Assert.Equal([Inputs.Clutch], q.ComboKeys); Assert.Equal([new ButtonCombo(Inputs.Clutch, 4, PadButton.LookUp)], q.Combos);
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
        var q = new Profile { CenterReach = 0, LightShake = double.NaN, Brake = new() { DeadZone = 9 } }.Sanitize();
        Assert.Equal((.05, 1d, .5), (q.CenterReach, q.LightShake, q.Brake.DeadZone));
    }

    [Fact]
    public void ProfilesFromBeforeKeepTheirFeel()
    {
        var p = ProfileStore.Read("""{"Name":"Old","ShakeStrength":0.5,"Gas":{"Min":0.1}}""");
        Assert.Equal((.3, 1d, 0d), (p.CenterReach, p.LightShake, p.Gas.DeadZone));
    }
}
