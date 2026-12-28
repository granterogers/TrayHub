using TrayHub.Core;
using Xunit;

namespace TrayHub.Tests;

public class AutoOutputRuleTests
{
    private static readonly SoundDevice Speakers = new("speakers", "Speakers", true, "pc");
    private static readonly SoundDevice Music = new("music", "Headphones", false, "headset");
    private static readonly SoundDevice Calls = new("calls", "Headset", false, "headset", CallQuality: true);

    private readonly AutoOutputRule _rule = new();

    private string? Next(double seconds, params SoundDevice[] devices) =>
        _rule.Next(TimeSpan.FromSeconds(seconds), new SoundChannel(devices, 0, false), id => id == "headset")?.Id;

    [Fact]
    public void Switches_once_when_a_chosen_headset_appears()
    {
        Assert.Null(Next(0, Speakers));
        Assert.Equal("music", Next(10, Speakers, Music));
        Assert.Null(Next(11, Speakers, Music));   // The user has gone back to the speakers.
    }

    [Fact]
    public void Leaves_alone_what_was_connected_when_the_app_started() => Assert.Null(Next(0, Speakers, Music));

    [Fact]
    public void Ignores_devices_that_were_not_chosen()
    {
        Next(0, Speakers);
        Assert.Null(Next(10, Speakers, Music with { Owner = "other" }));
        Assert.Null(Next(11, Speakers, new SoundDevice("usb", "USB", false)));
    }

    [Fact]
    public void Waits_for_the_good_output_and_never_uses_the_call_one()
    {
        Next(0, Speakers);
        Assert.Null(Next(10, Speakers, Calls));
        Assert.Equal("music", Next(11, Speakers, Calls, Music));
    }

    [Fact]
    public void Acts_even_when_windows_already_switched_as_another_program_may_undo_it()
    {
        Next(0, Speakers);
        Assert.Equal("music", Next(10, Speakers with { IsDefault = false }, Music with { IsDefault = true }));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(20, true)]
    public void A_brief_dropout_is_not_a_new_connection(double away, bool switches)
    {
        Next(0, Speakers);
        Next(10, Speakers, Music);
        Next(100, Speakers);
        Next(101, Speakers);
        Assert.Equal(switches, Next(100 + away, Speakers, Music) is not null);
    }
}
