using WheelPad;
using Xunit;

public class ButtonSetupTests
{
    static readonly HashSet<int> One = [1];

    [Fact] public void Order_has_every_button_once() => Assert.Equal(Enum.GetValues<PadButton>().Order(), ButtonSetup.Order.Order());
    [Fact] public void A_press_is_ignored_when_not_setting() => Assert.Null(new ButtonSetup().Press(1000, 1, One, []));

    [Fact]
    public void Sets_one_button()
    {
        var s = new ButtonSetup(); s.Start(PadButton.X);
        Assert.Equal(PadButton.X, s.Waiting); Assert.False(s.SettingAll);
        Assert.Equal((PadButton.X, null), s.Press(1000, 1, One, []));
        Assert.False(s.Next()); s.Stop(); Assert.Null(s.Waiting);
    }

    [Fact]
    public void Sets_all_in_order()
    {
        var s = new ButtonSetup(); s.StartAll();
        var got = new List<PadButton>(); double now = 0; int step = 1;
        do { Assert.True(s.SettingAll); Assert.Equal(step++, s.Step); got.Add(s.Press(now += 1000, 1, One, [])!.Value.Button); } while (s.Next());
        Assert.Equal(ButtonSetup.Order, got);
        s.Stop(); Assert.Null(s.Waiting); Assert.False(s.SettingAll);
    }

    [Fact]
    public void Skipping_goes_to_the_next_one() { var s = new ButtonSetup(); s.StartAll(); Assert.True(s.Next()); Assert.Equal(ButtonSetup.Order[1], s.Waiting); }

    [Fact]
    public void A_bounce_is_ignored()
    {
        var s = new ButtonSetup(); s.StartAll();
        Assert.Equal(ButtonSetup.Order[0], s.Press(1000, 1, One, [])?.Button); s.Next();
        Assert.Null(s.Press(1100, 1, One, [])); Assert.Null(s.Press(1299, 1, One, [])); Assert.Equal(ButtonSetup.Order[1], s.Press(1300, 1, One, [])?.Button);
    }

    [Fact]
    public void A_bounce_is_ignored_after_starting_again()
    {
        var s = new ButtonSetup(); s.Start(PadButton.A); s.Press(1000, 1, One, []); s.Stop(); s.Start(PadButton.B);
        Assert.Null(s.Press(1100, 1, One, []));
    }

    [Fact]
    public void Starting_one_button_ends_setting_all()
    {
        var s = new ButtonSetup(); s.StartAll(); s.Start(PadButton.Y);
        Assert.False(s.SettingAll); Assert.Equal(PadButton.Y, s.Waiting); Assert.False(s.Next());
    }

    [Fact]
    public void Set_replaces_the_buttons_and_tells_which_others_use_the_input()
    {
        var p = new Profile { Buttons = new() { [PadButton.A] = 9, [PadButton.B] = 9, [PadButton.X] = 4 } }; var old = p.Buttons;
        Assert.Equal([PadButton.A, PadButton.B], ButtonSetup.Set(p, PadButton.X, 9));
        Assert.NotSame(old, p.Buttons); Assert.Equal(4, old[PadButton.X]); // the engine may still read the old one
        Assert.Equal(9, p.Buttons[PadButton.X]);
        Assert.Equal([PadButton.A, PadButton.B], ButtonSetup.Set(p, PadButton.X, 9)); // not itself
    }

    [Fact]
    public void Clear_replaces_the_buttons()
    {
        var p = new Profile { Buttons = new() { [PadButton.A] = 9 } }; var old = p.Buttons;
        ButtonSetup.Clear(p, PadButton.A); ButtonSetup.Clear(p, PadButton.B);
        Assert.Empty(p.Buttons); Assert.Equal(9, old[PadButton.A]);
    }
}

public class ComboKeyTests
{
    static HashSet<int> Held(params int[] inputs) => [.. inputs];

    [Fact]
    public void A_key_alone_is_ignored_and_waits_for_the_input()
    {
        var s = new ButtonSetup(); s.Start(PadButton.LookUp);
        Assert.Null(s.Press(1000, 9, Held(9), [9])); Assert.Equal(PadButton.LookUp, s.Waiting);
        Assert.Equal((PadButton.LookUp, 9), s.Press(1100, 5, Held(5, 9), [9])); // a key press does not start the bounce time
    }

    [Fact] public void Without_a_key_held_it_is_a_single_button() { var s = new ButtonSetup(); s.Start(PadButton.A); Assert.Equal((PadButton.A, null), s.Press(1000, 5, Held(5), [9])); }
    [Fact] public void The_first_key_held_counts() { var s = new ButtonSetup(); s.Start(PadButton.A); Assert.Equal((PadButton.A, 7), s.Press(1000, 5, Held(5, 9, 7), [7, 9])); }

    [Fact]
    public void Setting_a_combination_replaces_the_single_button_and_back()
    {
        var p = new Profile { Buttons = new() { [PadButton.A] = 5 }, ComboKeys = [9], Combos = [new(9, 5, PadButton.Y)] }; var (oldButtons, oldCombos) = (p.Buttons, p.Combos);
        Assert.Equal([PadButton.Y], ButtonSetup.Set(p, PadButton.A, 5, 9));
        Assert.Empty(p.Buttons); Assert.Equal([new ButtonCombo(9, 5, PadButton.Y), new ButtonCombo(9, 5, PadButton.A)], p.Combos);
        Assert.Single(oldButtons); Assert.Single(oldCombos); // the engine may still read the old ones
        Assert.Empty(ButtonSetup.Set(p, PadButton.A, 6));
        Assert.Equal(6, p.Buttons[PadButton.A]); Assert.Equal([new ButtonCombo(9, 5, PadButton.Y)], p.Combos);
    }

    [Fact] public void Clear_removes_a_combination() { var p = new Profile { ComboKeys = [9], Combos = [new(9, 5, PadButton.Y)] }; ButtonSetup.Clear(p, PadButton.Y); Assert.Empty(p.Combos); }

    [Fact]
    public void A_new_key_clears_what_the_input_was_set_for()
    {
        var p = new Profile { Buttons = new() { [PadButton.A] = 5, [PadButton.B] = 6 }, ComboKeys = [9], Combos = [new(9, 5, PadButton.Y)] };
        Assert.Equal([PadButton.A, PadButton.Y], ButtonSetup.SetKey(p, 1, 5));
        Assert.Equal([9, 5], p.ComboKeys); Assert.Equal([PadButton.B], p.Buttons.Keys); Assert.Empty(p.Combos);
    }

    [Fact]
    public void Changing_a_key_moves_its_combinations()
    {
        var p = new Profile { ComboKeys = [9, 8], Combos = [new(9, 5, PadButton.Y), new(8, 5, PadButton.X)] };
        Assert.Empty(ButtonSetup.SetKey(p, 0, 70)!);
        Assert.Equal([70, 8], p.ComboKeys); Assert.Equal([new ButtonCombo(70, 5, PadButton.Y), new ButtonCombo(8, 5, PadButton.X)], p.Combos);
    }

    [Fact]
    public void A_key_cannot_be_set_twice_or_past_four()
    {
        var p = new Profile { ComboKeys = [1, 2, 3, 4] };
        Assert.Null(ButtonSetup.SetKey(p, 0, 2)); Assert.Null(ButtonSetup.SetKey(p, 4, 9)); Assert.Equal([1, 2, 3, 4], p.ComboKeys);
    }

    [Fact]
    public void Clearing_a_key_clears_its_combinations()
    {
        var p = new Profile { ComboKeys = [9, 8], Combos = [new(9, 5, PadButton.Y), new(8, 5, PadButton.X)] };
        Assert.Equal([PadButton.Y], ButtonSetup.ClearKey(p, 0));
        Assert.Equal([8], p.ComboKeys); Assert.Equal([new ButtonCombo(8, 5, PadButton.X)], p.Combos);
        Assert.Empty(ButtonSetup.ClearKey(p, 5));
    }

    [Fact]
    public void Setting_a_key_waits_for_one_press()
    {
        var s = new ButtonSetup(); s.StartKey(2);
        Assert.True(s.Busy); Assert.Null(s.Press(1000, 5, Held(5), [])); Assert.Equal(2, s.PressKey(1000)); Assert.Null(s.PressKey(1100));
        s.Stop(); Assert.False(s.Busy); Assert.Null(s.PressKey(5000));
    }
}
