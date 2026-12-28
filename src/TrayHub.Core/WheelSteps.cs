namespace TrayHub.Core;

/// <summary>One wheel notch (120) is 2%, as in Windows. Touchpads send smaller amounts, which add up.</summary>
public sealed class WheelSteps
{
    private const int PerPercent = 60;
    private int _left;

    /// <summary>Returns the whole percentage points to move, keeping any remainder for next time.</summary>
    public int Add(int wheelDelta)
    {
        _left += wheelDelta;
        int steps = _left / PerPercent;
        _left -= steps * PerPercent;
        return steps;
    }
}
