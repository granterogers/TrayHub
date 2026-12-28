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
    public const int Attempts = 5;
    public const int MicrophoneChecks = 8;
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(1);

    /// <summary>Returns the final outcome, or null when the user picked something else or the headset left.</summary>
    public async Task<OperationResult?> RunAsync()
    {
        OperationResult? result = null;
        for (int i = 0; i < Attempts && !picked(SoundDirection.Output); i++)
        {
            if (i > 0)
            {
                await wait(Pause);
            }

            // The connection can drop and return while it settles.
            result = IsHere && !picked(SoundDirection.Output) ? await sound.SetDefaultAsync(SoundDirection.Output, headset.Id) : null;
            await KeepMicrophoneAsync();
            if (result is { Succeeded: true })
            {
                break;
            }
        }

        // The microphone can appear, or be chosen by Windows, seconds after the output.
        for (int i = 0; i < MicrophoneChecks && IsHere; i++)
        {
            await wait(Pause);
            await KeepMicrophoneAsync();
        }

        return picked(SoundDirection.Output) || !IsHere ? null : result;
    }

    private bool IsHere => sound.State.Output.Devices.Any(d => d.Id == headset.Id);

    private Task KeepMicrophoneAsync() =>
        headset.Owner is string owner && !picked(SoundDirection.Input) ? sound.LeaveMicrophoneAsync(owner) : Task.CompletedTask;
}
