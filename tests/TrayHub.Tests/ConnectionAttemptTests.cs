using TrayHub.Core;
using Xunit;

namespace TrayHub.Tests;

public class ConnectionAttemptTests
{
    private static readonly LinkSnapshot AllOff = default;
    private static readonly LinkSnapshot Ready = new(true, true, false, TimeSpan.FromSeconds(1));

    private static TimeSpan S(double seconds) => TimeSpan.FromSeconds(seconds);

    [Fact]
    public void Connect_succeeds_once_sound_is_ready_and_the_link_has_settled() =>
        Assert.Equal(AttemptStep.Succeeded, new ConnectionAttempt(true).Next(S(2), Ready));

    [Theory]
    [InlineData(true, false, 5)]    // link only: nothing would play
    [InlineData(false, true, 0)]    // stale endpoint without a link
    [InlineData(true, true, 0.5)]   // link still settling
    public void Connect_is_not_claimed_early(bool link, bool output, double held) =>
        Assert.Equal(AttemptStep.Wait, new ConnectionAttempt(true).Next(S(1), new LinkSnapshot(link, output, true, S(held))));

    [Fact]
    public void A_missing_microphone_does_not_block_success() =>
        Assert.True(ConnectionAttempt.IsConnected(Ready with { InputActive = false }));

    [Fact]
    public void It_retries_exactly_once_then_fails_at_the_limit()
    {
        ConnectionAttempt attempt = new(true);
        List<AttemptStep> steps = [.. Enumerable.Range(0, 31).Select(i => attempt.Next(S(i * 0.5), AllOff))];
        Assert.Equal(1, steps.Count(s => s == AttemptStep.SendAgain));
        Assert.Equal(AttemptStep.SendAgain, steps[10]);
        Assert.Equal(AttemptStep.Failed, steps[30]);
        Assert.DoesNotContain(AttemptStep.Failed, steps[..30]);
    }

    [Fact]
    public void Success_at_the_time_limit_still_counts() =>
        Assert.Equal(AttemptStep.Succeeded, new ConnectionAttempt(true).Next(S(15), Ready));

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void Disconnect_is_not_claimed_while_anything_remains(bool link, bool output, bool input) =>
        Assert.Equal(AttemptStep.Wait, new ConnectionAttempt(false).Next(S(1), new LinkSnapshot(link, output, input, S(9))));

    [Fact]
    public void Disconnect_succeeds_when_everything_has_gone() =>
        Assert.Equal(AttemptStep.Succeeded, new ConnectionAttempt(false).Next(S(1), AllOff));
}
