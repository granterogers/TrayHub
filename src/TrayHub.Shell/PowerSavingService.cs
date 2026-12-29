using System.Text.Json;
using TrayHub.Core;

namespace TrayHub.Shell;

/// <summary>Power saving, done by the installed Travel Mode. TrayHub changes none of those settings itself.</summary>
public sealed class PowerSavingService : IPowerSavingService
{
    private const string Area = "Power saving";
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(40);   // Radios are slow.
    private readonly SerialWorker _worker = new(Area);
    private int _state = (int)PowerSaving.Off;
    private int _switching;
    private int _reading;

    public PowerSaving State => (PowerSaving)Volatile.Read(ref _state);

    public event Action? Changed;

    public void Refresh()
    {
        if (Interlocked.Exchange(ref _reading, 1) == 0)
        {
            _worker.Post(() =>
            {
                Volatile.Write(ref _reading, 0);
                if (TryRead() is PowerSaving now && Volatile.Read(ref _switching) == 0)
                {
                    Publish(now);
                }
            });
        }
    }

    public bool IsSaving() => TryRead() is PowerSaving.On or PowerSaving.TurningOn;

    public async Task<OperationResult> SetAsync(bool on)
    {
        if (Interlocked.Exchange(ref _switching, 1) != 0)
        {
            return OperationResult.Success();   // A second click. The first is still being dealt with.
        }

        PowerSaving before = State;
        try
        {
            if (await _worker.Run(() => TravelModeClient.Program) is not null)
            {
                Publish(on ? PowerSaving.TurningOn : PowerSaving.TurningOff);
            }

            PowerSaving now = await TravelModeClient.SetAsync(on, Limit);
            Publish(now);
            Log.Info(Area, $"Asked for {(on ? "on" : "off")}, and Travel Mode is {now}");
            return PowerSavingText.Outcome(on, now);
        }
        catch (Exception ex)
        {
            Log.Error(Area, "Could not reach Travel Mode", ex);
            Publish(before);
            return OperationResult.Failure("Couldn't reach Travel Mode.", SettingsPage.PowerSaving);
        }
        finally
        {
            Volatile.Write(ref _switching, 0);
        }
    }

    public async Task<OperationResult> OpenSettingsAsync()
    {
        try
        {
            return await _worker.Run(() =>
            {
                TravelModeClient.OpenWindow();
                return OperationResult.Success();
            });
        }
        catch (Exception ex)
        {
            Log.Error(Area, "Could not open Travel Mode", ex);
            return OperationResult.Failure("Couldn't open Travel Mode.", SettingsPage.None);
        }
    }

    public void Dispose() => _worker.Dispose();   // Saving stays on: Travel Mode looks after it.

    // Null when the file could not be read just now, so the last answer stands.
    private static PowerSaving? TryRead()
    {
        try
        {
            return TravelModeClient.Read();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return null;
        }
    }

    private void Publish(PowerSaving now)
    {
        if (Interlocked.Exchange(ref _state, (int)now) != (int)now)
        {
            Changed?.Invoke();
        }
    }
}
