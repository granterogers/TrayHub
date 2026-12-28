namespace TrayHub.Core;

/// <summary>
/// Moves the sound to a headset that has just connected. Windows and other sound programs make their own choices in
/// the first seconds, so this tries again until things settle. Windows also gives calls the headset's microphone, and
/// any program that opens it drops the headset to call quality, so the microphone used before is put back.
/// A device the user picks meanwhile always wins.
/// </summary>
/// <param name="picked">Whether the user has picked a device in that direction since the headset connected.</param>
public sealed class HeadsetArrival(ISoundService sound, SoundDevice headset, Func<SoundDirection, bool> picked, Func<TimeSpan, Task> wait)
{
    public const int Attempts = 20;
    public const int MicrophoneChecks = 40;
    private static readonly TimeSpan RetryPause = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan MicrophonePause = TimeSpan.FromMilliseconds(250);

    /// <summary>Returns the final outcome, or null when the user picked something else or the headset left.</summary>
    public async Task<OperationResult?> RunAsync()
    {
        // Side by side, as confirming the output takes seconds and the microphone should not wait for that.
        Task<OperationResult?> output = MoveOutputAsync();
        await KeepMicrophoneAsync();
        OperationResult? result = await output;
        return picked(SoundDirection.Output) || !IsHere ? null : result;
    }

    private bool IsHere => sound.State.Output.Devices.Any(d => d.Id == headset.Id);

    private async Task<OperationResult?> MoveOutputAsync()
    {
        OperationResult? result = null;
        for (int i = 0; i < Attempts && !picked(SoundDirection.Output) && result is not { Succeeded: true }; i++)
        {
            if (i > 0)
            {
                await wait(RetryPause);
            }

            // The connection can drop and return while it settles.
            result = IsHere && !picked(SoundDirection.Output) ? await sound.SetDefaultAsync(SoundDirection.Output, headset.Id) : null;
        }

        return result;
    }

    // The microphone can appear, or be chosen by Windows, seconds after the output.
    private async Task KeepMicrophoneAsync()
    {
        for (int i = 0; i < MicrophoneChecks && headset.Owner is not null && !picked(SoundDirection.Input); i++)
        {
            await sound.LeaveMicrophoneAsync(headset.Owner);
            await wait(MicrophonePause);
        }
    }
}
