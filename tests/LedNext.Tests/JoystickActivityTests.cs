using LedNext.Core.Shows;

namespace LedNext.Tests;

public class JoystickActivityTests
{
    private static JoystickValue Axis(long value, long id = 1) => new(id, value, 0, 1023, false);
    private static JoystickValue Hat(long value) => new(99, value, 0, 7, true);
    private static readonly long[] None = [];

    [Fact]
    public void TheFirstReportIsOnlyRemembered()
    {
        var a = new JoystickActivity();
        Assert.Null(a.Update([1], [Axis(900)]));
    }

    [Fact]
    public void AnalogWobbleIsNotInput()
    {
        var a = new JoystickActivity();
        a.Update(None, [Axis(512), Axis(1000, id: 2)]);   // a pedal resting at the top of its range
        foreach (var v in new[] { 515, 508, 530, 490, 512, 600 })
            Assert.Null(a.Update(None, [Axis(v), Axis(1000 - (v % 7), id: 2)]));
    }

    [Fact]
    public void AStickPushedFarIsInput()
    {
        var a = new JoystickActivity();
        a.Update(None, [Axis(512)]);
        Assert.Equal("axis", a.Update(None, [Axis(1023)]));
        Assert.Equal("axis", a.Update(None, [Axis(100)]));
    }

    [Fact]
    public void ButtonsAndHatsCountAtOnce()
    {
        var a = new JoystickActivity();
        a.Update(None, [Hat(8)]);
        Assert.Equal("button", a.Update([0x90001], [Hat(8)]));
        Assert.Null(a.Update([0x90001], [Hat(8)]));         // still held: nothing new
        Assert.Equal("button", a.Update(None, [Hat(8)]));    // released
        Assert.Equal("hat", a.Update(None, [Hat(2)]));
    }

    [Fact]
    public void SignedAxesUseTheirRange()
    {
        var a = new JoystickActivity();
        a.Update(None, [new JoystickValue(1, 0, -32768, 32767, false)]);
        Assert.Null(a.Update(None, [new JoystickValue(1, -900, -32768, 32767, false)]));
        Assert.Equal("axis", a.Update(None, [new JoystickValue(1, -30000, -32768, 32767, false)]));
    }
}
