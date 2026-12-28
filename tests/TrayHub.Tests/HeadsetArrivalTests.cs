using TrayHub.Core;
using Xunit;

namespace TrayHub.Tests;

public class HeadsetArrivalTests
{
    private static readonly SoundDevice Headset = new("music", "Headphones", false, "headset");

    private readonly FakeSound _sound = new();
    private readonly HashSet<SoundDirection> _picked = [];
    private int _waits;
    private TimeSpan _longestWait;
    private Action _onWait = () => { };

    private Task<OperationResult?> RunAsync() => new HeadsetArrival(_sound, Headset, _picked.Contains, time =>
    {
        _longestWait = time > _longestWait ? time : _longestWait;
        _waits++;
        _onWait();
        return Task.CompletedTask;
    }).RunAsync();

    [Fact]
    public async Task Tries_again_when_another_program_takes_the_sound_back()
    {
        _sound.Failures = 2;
        Assert.True((await RunAsync())!.Succeeded);
        Assert.Equal(3, _sound.Switches);
    }

    [Fact]
    public async Task Never_waits_long_enough_to_notice()
    {
        _sound.Failures = 3;
        await RunAsync();
        Assert.InRange(_longestWait, TimeSpan.Zero, TimeSpan.FromMilliseconds(250));
    }

    [Fact]
    public async Task Gives_up_in_the_end_and_says_so()
    {
        _sound.Failures = int.MaxValue;
        Assert.False((await RunAsync())!.Succeeded);
        Assert.Equal(HeadsetArrival.Attempts, _sound.Switches);
    }

    [Fact]
    public async Task Stops_when_the_user_picks_another_output()
    {
        _sound.Failures = int.MaxValue;
        _onWait = () => _picked.Add(SoundDirection.Output);
        Assert.Null(await RunAsync());
        Assert.Equal(1, _sound.Switches);
    }

    [Fact]
    public async Task Waits_for_a_headset_that_drops_out_for_a_moment()
    {
        _sound.Present = false;
        _onWait = () => _sound.Present = _waits >= 2;
        Assert.True((await RunAsync())!.Succeeded);
        Assert.Equal(1, _sound.Switches);
    }

    [Fact]
    public async Task Says_nothing_when_the_headset_has_left()
    {
        _sound.Present = false;
        Assert.Null(await RunAsync());
        Assert.Equal(0, _sound.Switches);
    }

    [Fact]
    public async Task Keeps_checking_the_microphone_after_the_switch()
    {
        await RunAsync();
        Assert.Equal(HeadsetArrival.MicrophoneChecks, _sound.MicrophoneChecks);
        Assert.Equal("headset", _sound.LeftOwner);
    }

    [Fact]
    public async Task Leaves_a_microphone_the_user_picked()
    {
        _picked.Add(SoundDirection.Input);
        Assert.True((await RunAsync())!.Succeeded);
        Assert.Equal(0, _sound.MicrophoneChecks);
    }

    private sealed class FakeSound : ISoundService
    {
        public bool Present { get; set; } = true;

        public int Failures { get; set; }

        public int Switches { get; private set; }

        public int MicrophoneChecks { get; private set; }

        public string? LeftOwner { get; private set; }

        public SoundState State => new(new SoundChannel(Present ? [Headset] : [], 0, false), SoundChannel.Empty);

        public SoundLevels Levels => default;

        public event Action? Changed { add { } remove { } }

        public Task<OperationResult> SetDefaultAsync(SoundDirection direction, string deviceId)
        {
            Assert.Equal(SoundDirection.Output, direction);
            return Task.FromResult(++Switches > Failures ? OperationResult.Success() : OperationResult.Failure("no", SettingsPage.Sound));
        }

        public Task LeaveMicrophoneAsync(string owner)
        {
            (MicrophoneChecks, LeftOwner) = (MicrophoneChecks + 1, owner);
            return Task.CompletedTask;
        }

        public void Start() { }

        public void SetVolume(SoundDirection direction, float volume) { }

        public void SetMuted(SoundDirection direction, bool muted) { }

        public void StartMetering(Func<SoundDevice, bool> mayListen) { }

        public void StopMetering() { }

        public void Dispose() { }
    }
}
