using WheelPad;
using Xunit;

[Collection("Language")]
public class MotorCheckTests
{
    [Theory] [InlineData(0, false)] [InlineData(1, true)] [InlineData(2, null)] [InlineData(-1, null)]
    public void OnOff(int v, bool? want) => Assert.Equal(want, MotorCheck.OnOff(v));

    [Theory] [InlineData(0, 0)] [InlineData(60, 60)] [InlineData(100, 100)] [InlineData(101, null)] [InlineData(-1, null)]
    public void Percent(int v, int? want) => Assert.Equal(want, MotorCheck.Percent(v));

    [Fact] public void Unknown_hands_off_gives_a_warning() => Assert.StartsWith("Hands-off protection could not be read", Assert.Single(MotorCheck.Unknown.Warnings()));
    [Fact] public void Unknown_reverse_and_strength_give_no_warning() => Assert.Empty(new MotorCheck(true, null, null).Warnings());
    [Fact] public void Safe_settings_give_no_warning() => Assert.Empty(new MotorCheck(true, false, 60).Warnings());

    [Fact]
    public void Each_problem_gives_its_own_warning()
    {
        Assert.StartsWith("Hands-off protection is OFF", Assert.Single(new MotorCheck(false, false, 60).Warnings()));
        Assert.StartsWith("Force feedback is reversed", Assert.Single(new MotorCheck(true, true, 60).Warnings()));
        Assert.StartsWith("Force feedback strength is 0%", Assert.Single(new MotorCheck(true, false, 0).Warnings()));
        Assert.Equal(3, new MotorCheck(false, true, 0).Warnings().Count);
    }
}
