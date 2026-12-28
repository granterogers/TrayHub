using System.Diagnostics;
using Microsoft.UI.Xaml.Media;

namespace TrayHub.App;

/// <summary>Runs one movement at a time, a step per drawn frame. Starting another replaces it.</summary>
internal sealed class Tween
{
    private EventHandler<object>? _frame;

    /// <param name="step">Receives the progress, from just above 0 to exactly 1.</param>
    public void Start(TimeSpan duration, Action<double> step, Action? done = null)
    {
        Stop();
        long started = Stopwatch.GetTimestamp();
        _frame = (_, _) =>
        {
            double t = Math.Min(Stopwatch.GetElapsedTime(started) / duration, 1);
            step(t);
            if (t >= 1)
            {
                Stop();
                done?.Invoke();
            }
        };
        CompositionTarget.Rendering += _frame;
    }

    public void Stop()
    {
        if (_frame is not null)
        {
            CompositionTarget.Rendering -= _frame;
            _frame = null;
        }
    }

    /// <summary>Quick at first, then gentle.</summary>
    public static double EaseOut(double t) => 1 - Math.Pow(1 - t, 2);

    /// <summary>Gentle at both ends.</summary>
    public static double EaseInOut(double t) => t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(2 - 2 * t, 3) / 2;
}
