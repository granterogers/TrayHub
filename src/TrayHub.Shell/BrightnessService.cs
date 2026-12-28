using TrayHub.Core;

namespace TrayHub.Shell;

public sealed class BrightnessService : IBrightnessService
{
    private const int Nothing = -1;

    // Windows applies a change a moment after accepting it. Measured on build 26300: with changes closer
    // together than this, an older one can win, even after the newest has already been read back.
    private const int GapMs = 50;
    private const int SettleMs = 300;
    private const int Corrections = 2;
    private readonly SerialWorker _worker = new("Brightness");
    private int _level = Nothing;
    private int _wanted = Nothing;

    public int? Level => Volatile.Read(ref _level) is int level && level != Nothing ? level : null;

    public event Action? Changed;

    public void Refresh() => _worker.Post(Read);

    public void Set(int level)
    {
        // Dragging asks for many levels in a row. Only the newest matters.
        if (Interlocked.Exchange(ref _wanted, Math.Clamp(level, 0, 100)) == Nothing)
        {
            _worker.Post(Apply);
        }
    }

    public void Dispose() => _worker.Dispose();

    private void Apply()
    {
        int target = Interlocked.Exchange(ref _wanted, Nothing);
        for (int correction = 0; target != Nothing && correction <= Corrections; correction++)
        {
            if (Backlight.Write(target) is not int written)
            {
                Log.Info("Brightness", "The screen refused a brightness change");
                break;
            }

            // Newer requests replace this one. Otherwise wait for it to settle, and repeat it if it was lost.
            int newer = Nothing;
            for (int waited = 0; waited < SettleMs && newer == Nothing; waited += GapMs)
            {
                Thread.Sleep(GapMs);
                newer = Interlocked.Exchange(ref _wanted, Nothing);
            }

            if (newer != Nothing)
            {
                (target, correction) = (newer, -1);
            }
            else if (Backlight.Read() == written)
            {
                break;
            }
        }

        Read();
    }

    private void Read()
    {
        int now = Backlight.Read() ?? Nothing;
        if (Interlocked.Exchange(ref _level, now) != now)
        {
            Changed?.Invoke();
        }
    }
}
