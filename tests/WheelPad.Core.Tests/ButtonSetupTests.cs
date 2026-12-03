using WheelPad;
using Xunit;

public class ButtonSetupTests
{
    [Fact] public void Order_has_every_button_once() => Assert.Equal(Enum.GetValues<PadButton>().Order(), ButtonSetup.Order.Order());
    [Fact] public void A_press_is_ignored_when_not_setting() => Assert.Null(new ButtonSetup().Press(1000));

    [Fact]
    public void Sets_one_button()
    {
        var s = new ButtonSetup(); s.Start(PadButton.X);
        Assert.Equal(PadButton.X, s.Waiting); Assert.False(s.SettingAll);
        Assert.Equal(PadButton.X, s.Press(1000));
        Assert.False(s.Next()); s.Stop(); Assert.Null(s.Waiting);
    }

    [Fact]
    public void Sets_all_in_order()
    {
        var s = new ButtonSetup(); s.StartAll();
        var got = new List<PadButton>(); double now = 0; int step = 1;
        do { Assert.True(s.SettingAll); Assert.Equal(step++, s.Step); got.Add(s.Press(now += 1000)!.Value); } while (s.Next());
        Assert.Equal(ButtonSetup.Order, got);
        s.Stop(); Assert.Null(s.Waiting); Assert.False(s.SettingAll);
    }

    [Fact]
    public void Skipping_goes_to_the_next_one() { var s = new ButtonSetup(); s.StartAll(); Assert.True(s.Next()); Assert.Equal(ButtonSetup.Order[1], s.Waiting); }

    [Fact]
    public void A_bounce_is_ignored()
    {
        var s = new ButtonSetup(); s.StartAll();
        Assert.Equal(ButtonSetup.Order[0], s.Press(1000)); s.Next();
        Assert.Null(s.Press(1100)); Assert.Null(s.Press(1299)); Assert.Equal(ButtonSetup.Order[1], s.Press(1300));
    }

    [Fact]
    public void A_bounce_is_ignored_after_starting_again()
    {
        var s = new ButtonSetup(); s.Start(PadButton.A); s.Press(1000); s.Stop(); s.Start(PadButton.B);
        Assert.Null(s.Press(1100));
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
