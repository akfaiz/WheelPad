using WheelPad;
using Xunit;

public class ProfileListTests
{
    readonly string _dir = Directory.CreateTempSubdirectory("wp").FullName;

    ProfileList Make(params string[] names)
    {
        var s = new ProfileStore(_dir);
        foreach (var n in names) s.Save(new Profile { Name = n });
        var l = new ProfileList(s); l.Load();
        return l;
    }

    Profile Get(ProfileList l, string name) => l.All.Single(p => p.Name == name);
    string[] Files() => [.. Directory.GetFiles(_dir).Select(f => Path.GetFileName(f)!).Order()];

    [Fact] public void Profiles_are_in_name_order() => Assert.Equal(["a", "B", "c"], Make("c", "B", "a").All.Select(p => p.Name));
    [Fact] public void Nothing_is_unsaved_after_loading() { var l = Make("A"); Assert.True(l.AllSaved); Assert.False(l.IsUnsaved(Get(l, "A"))); Assert.Equal("", l.UnsavedNames); }

    [Fact]
    public void Typed_text_is_kept_until_saved()
    {
        var l = Make("A", "B"); var a = Get(l, "A");
        l.MarkUnsaved(a, "A2", "game");
        Assert.Equal(("A2", "game"), l.Typed(a)); Assert.Equal("A", a.Name); // the profile itself is not renamed yet
        Assert.Equal(("B", ""), l.Typed(Get(l, "B")));
        Assert.True(l.IsUnsaved(a)); Assert.False(l.IsUnsaved(Get(l, "B"))); Assert.Equal("A", l.UnsavedNames);
        Assert.Null(l.Save(a));
        Assert.True(l.AllSaved); Assert.Equal(("A2", "game"), l.Typed(a));
    }

    [Fact]
    public void Renaming_removes_the_old_file()
    {
        var l = Make("A"); var a = Get(l, "A");
        l.MarkUnsaved(a, "  New ", " Game.EXE ");
        Assert.Null(l.Save(a));
        Assert.Equal(("New", "Game"), (a.Name, a.Game)); Assert.Equal(["New.json"], Files());
    }

    [Fact]
    public void Changing_only_capital_letters_keeps_the_file()
    {
        var l = Make("abc"); var a = Get(l, "abc");
        l.MarkUnsaved(a, "ABC", "");
        Assert.Null(l.Save(a));
        Assert.Equal("ABC", Assert.Single(new ProfileStore(_dir).Load()).Name);
    }

    [Theory] [InlineData("", "Give the profile a name first.")] [InlineData("   ", "Give the profile a name first.")] [InlineData("b", "Another profile already uses that name. Choose a different one.")]
    public void Bad_names_are_refused_and_stay_unsaved(string typed, string problem)
    {
        var l = Make("A", "B"); var a = Get(l, "A");
        l.MarkUnsaved(a, typed, "");
        Assert.Equal(problem, l.Save(a));
        Assert.Equal("A", a.Name); Assert.True(l.IsUnsaved(a)); Assert.Equal(["A.json", "B.json"], Files());
    }

    [Fact]
    public void A_failed_save_changes_nothing()
    {
        var l = Make("A"); var a = Get(l, "A");
        l.MarkUnsaved(a, "A", "game");
        using (File.Open(Path.Combine(_dir, "A.json"), FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.StartsWith("Could not save: ", l.Save(a));
        Assert.Equal(("A", ""), (a.Name, a.Game)); Assert.True(l.IsUnsaved(a)); Assert.Equal(("A", "game"), l.Typed(a));
        Assert.Null(l.Save(a));
    }

    [Fact]
    public void A_rename_that_cannot_remove_the_old_file_leaves_only_the_old_file()
    {
        var l = Make("A"); var a = Get(l, "A");
        l.MarkUnsaved(a, "New", "game");
        using (File.Open(Path.Combine(_dir, "A.json"), FileMode.Open, FileAccess.Read, FileShare.Read))
            Assert.StartsWith("Could not save: ", l.Save(a));
        Assert.Equal(["A.json"], Files()); Assert.Equal(("A", ""), (a.Name, a.Game)); Assert.Equal(("New", "game"), l.Typed(a));
        Assert.Null(l.Save(a)); Assert.Equal(["New.json"], Files());
    }

    [Fact]
    public void Save_all_stops_at_the_first_problem()
    {
        var l = Make("A", "B"); Profile a = Get(l, "A"), b = Get(l, "B");
        l.MarkUnsaved(a, "A2", ""); l.MarkUnsaved(b, "", "");
        Assert.Equal((b, ProfileList.NoName), l.SaveAll());
        Assert.False(l.IsUnsaved(a)); Assert.True(l.IsUnsaved(b));
        l.MarkUnsaved(b, "B2", "");
        Assert.Null(l.SaveAll()); Assert.True(l.AllSaved);
    }

    [Fact]
    public void Copies_get_free_names()
    {
        var l = Make("A"); var a = Get(l, "A");
        Assert.Equal(["A copy", "A copy 2", "A copy 3"], Enumerable.Range(0, 3).Select(_ => l.Copy(a).Name).ToArray());
        Assert.Equal(4, l.All.Count); Assert.Equal(4, Files().Length);
    }

    [Fact]
    public void An_exported_profile_comes_back_the_same()
    {
        var l = Make("A"); var a = Get(l, "A");
        a.Game = "MyGame"; a.SteeringRange = 300; a.HandbrakeUse = StickPush.LeftStickUp; a.Buttons = new() { [PadButton.Y] = 12 }; a.ComboKeys = [1]; a.Combos = [new(1, 2, PadButton.LookUp)];
        string json = ProfileStore.ToJson(a);
        var other = new ProfileList(new ProfileStore(Directory.CreateTempSubdirectory("wp").FullName)); other.Load();
        var (b, owner) = other.Import(json);
        Assert.Null(owner); Assert.Equal(json, ProfileStore.ToJson(b));
        Assert.Contains(other.All, p => p.Name == "A"); Assert.True(other.AllSaved);
    }

    [Fact]
    public void An_import_with_a_name_in_use_gets_a_number()
    {
        var l = Make("A", "A (2)");
        Assert.Equal("A (3)", l.Import(ProfileStore.ToJson(new Profile { Name = " A " })).Profile.Name);
        Assert.Equal(["A (2).json", "A (3).json", "A.json"], Files());
    }

    [Fact]
    public void An_import_leaves_out_a_game_in_use()
    {
        var l = Make("A"); var a = Get(l, "A"); a.Game = "MyGame";
        var (b, owner) = l.Import(ProfileStore.ToJson(new Profile { Name = "B", Game = "mygame.exe" }));
        Assert.Same(a, owner); Assert.Equal("", b.Game);
        Assert.Equal("Other", l.Import(ProfileStore.ToJson(new Profile { Name = "C", Game = "Other.EXE" })).Profile.Game);
    }

    [Theory]
    [InlineData("")] [InlineData("not json")] [InlineData("[]")] [InlineData("null")] [InlineData("{}")] [InlineData("{\"name\":\"A\"}")] [InlineData("{\"Name\":5}")] [InlineData("{\"Name\":\"A\",\"SteeringRange\":\"far\"}")]
    public void Other_files_are_refused(string json)
    {
        var l = Make("A");
        Assert.ThrowsAny<System.Text.Json.JsonException>(() => l.Import(json));
        Assert.Equal(["A.json"], Files()); Assert.Single(l.All);
    }

    [Fact]
    public void An_import_is_made_safe()
    {
        var l = Make();
        var p = l.Import("{\"Name\":\"X\",\"SteeringRange\":99999,\"CenterStrength\":5,\"Buttons\":{\"A\":3,\"999\":4},\"ClutchUse\":42}").Profile;
        Assert.Equal((1080d, 1d, StickPush.None), (p.SteeringRange, p.CenterStrength, p.ClutchUse));
        Assert.Equal(new Dictionary<PadButton, int> { [PadButton.A] = 3 }, p.Buttons);
    }

    // Fails if a new setting is added to Profile but not to Copy.
    [Fact]
    public void A_copy_has_every_setting_but_the_name_and_game()
    {
        var l = Make("A"); var a = Get(l, "A");
        a.Game = "game"; a.SteeringRange = 300; a.DeadZone = .1; a.SteeringCurve = 2; a.InvertSteering = true; a.CenterStrength = .1; a.ShakeStrength = .2; a.Smoothness = .3; a.CenterReach = .15; a.LightShake = .4;
        a.Gas = new() { Min = .1, Max = .8, Curve = 2, DeadZone = .1 }; a.Brake = new() { Min = .2, Max = .7, Curve = 1.5, DeadZone = .2 }; a.Buttons = new() { [PadButton.Y] = 12 };
        a.Clutch = new() { Min = .3, Max = .6, Curve = 2.5, DeadZone = .15 }; a.ClutchUse = StickPush.LeftStickDown;
        a.Handbrake = new() { Min = .1, Max = .9, Curve = .5, DeadZone = .25 }; a.HandbrakeUse = StickPush.RightStickUp;
        a.ComboKeys = [1]; a.Combos = [new(1, 2, PadButton.LookUp)];
        var c = l.Copy(a);
        Assert.Equal("", c.Game);
        var normal = new Profile();
        foreach (var f in typeof(Profile).GetProperties().Where(f => f.Name is not (nameof(Profile.Name) or nameof(Profile.Game))))
        {
            string Text(Profile p) => System.Text.Json.JsonSerializer.Serialize(f.GetValue(p));
            Assert.True(Text(a) != Text(normal), $"Give {f.Name} a value that is not the normal one in this test");
            Assert.True(Text(a) == Text(c), $"{f.Name} was not copied");
        }
        Assert.NotSame(a.Gas, c.Gas); Assert.NotSame(a.Brake, c.Brake); Assert.NotSame(a.Clutch, c.Clutch); Assert.NotSame(a.Handbrake, c.Handbrake); Assert.NotSame(a.Buttons, c.Buttons); Assert.NotSame(a.ComboKeys, c.ComboKeys); Assert.NotSame(a.Combos, c.Combos);
    }

    [Fact]
    public void Deleting_forgets_unsaved_changes_and_shows_the_first_one()
    {
        var l = Make("A", "B", "C"); var c = Get(l, "C");
        l.MarkUnsaved(c, "C2", "");
        Assert.Equal("A", l.Delete(c).Name);
        Assert.True(l.AllSaved); Assert.Equal(["A.json", "B.json"], Files());
    }

    [Fact] public void Deleting_the_last_one_leaves_a_default() { var l = Make("A"); Assert.Equal("Default", l.Delete(Get(l, "A")).Name); Assert.Single(l.All); }

    [Fact]
    public void Finds_the_profile_for_a_game()
    {
        var l = Make("A", "B"); Get(l, "B").Game = "Racer";
        Assert.Equal("B", l.ForGame("racer")?.Name); Assert.Null(l.ForGame("other")); Assert.Null(l.ForGame(""));
    }

    [Fact]
    public void The_first_name_wins_when_two_profiles_have_the_same_game()
    {
        var l = Make("B", "C"); Get(l, "B").Game = Get(l, "C").Game = "Racer";
        l.MarkUnsaved(Get(l, "C"), "A", "Racer"); Assert.Null(l.Save(Get(l, "C")));
        Assert.Equal("A", l.ForGame("Racer")?.Name);
    }
}
