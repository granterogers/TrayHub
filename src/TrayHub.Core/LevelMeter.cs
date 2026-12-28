namespace TrayHub.Core;

/// <summary>How loud the sound is right now, from 0 to 1 as Windows measures it.</summary>
public readonly record struct SoundLevels(float Output, float Input);

/// <summary>Turns measured peaks into a bar that moves the way people hear.</summary>
public static class LevelMeter
{
    private const double QuietestDecibels = -60;
    private const double FallPerSecond = 1.6;

    /// <summary>From 0 (silent, or under -60 dB) to 1 (as loud as it goes). Hearing is logarithmic, so the scale is too.</summary>
    public static double Scale(float peak) =>
        peak > 0 ? Math.Clamp(1 - 20 * Math.Log10(peak) / QuietestDecibels, 0, 1) : 0;

    /// <summary>Jumps up at once and falls gently, so that short sounds can be seen.</summary>
    public static double Next(double shown, double level, TimeSpan passed) =>
        Math.Max(level, Math.Max(0, shown - FallPerSecond * passed.TotalSeconds));
}
