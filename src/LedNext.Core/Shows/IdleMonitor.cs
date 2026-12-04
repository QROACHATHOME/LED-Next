namespace LedNext.Core.Shows;

public enum IdleChange { None, Start, Stop }

/// <summary>
/// Decides when the idle show starts and stops. Pure logic (the App feeds it the time of the last input once a
/// second), unit-tested:
/// <list type="bullet">
/// <item>It starts when nothing was pressed for <see cref="IdleSettings.After"/> and nothing blocks it (a game is
/// playing, a start-up or shut-down show runs, no front end is open when that is required, idle is off).</item>
/// <item>It stops on any newer input, or as soon as something blocks it.</item>
/// <item>After it stopped, the wait starts again from that input.</item>
/// </list>
/// </summary>
public sealed class IdleMonitor
{
    private TimeSpan _inputWhenStarted;

    public bool IsIdle { get; private set; }

    /// <param name="now">Any steady clock.</param>
    /// <param name="lastInput">When the last key, button, mouse move (or other activity) happened, on the same clock.</param>
    /// <param name="blockedBy">Why idle can't run now, or null.</param>
    public IdleChange Tick(TimeSpan now, TimeSpan lastInput, TimeSpan after, string? blockedBy)
    {
        if (IsIdle)
        {
            if (blockedBy is null && lastInput <= _inputWhenStarted) return IdleChange.None;
            IsIdle = false;
            return IdleChange.Stop;
        }
        if (blockedBy is not null || now - lastInput < after) return IdleChange.None;
        IsIdle = true;
        _inputWhenStarted = lastInput;
        return IdleChange.Start;
    }

    /// <summary>The idle show was started without the wait (after the start-up show): any input newer than <paramref name="lastInput"/> stops it.</summary>
    public void Begin(TimeSpan lastInput)
    {
        IsIdle = true;
        _inputWhenStarted = lastInput;
    }

    /// <summary>Forget the idle state (the show was replaced by something else).</summary>
    public void Reset() => IsIdle = false;
}

/// <summary>
/// Turns Windows' last-input tick (<c>GetLastInputInfo</c>, on the 16 ms <c>GetTickCount</c> clock) into a time on
/// the app's steady clock. The conversion is made once per new input and then kept: recomputing it every second
/// wobbles by a few ms between the two clocks, and <see cref="IdleMonitor"/> would read each wobble as an input
/// (seen on the cabinet: the idle show stopped and restarted every 1–5 s).
/// </summary>
public sealed class LastInputClock
{
    private uint? _tick;
    private TimeSpan _at;

    /// <param name="now">The steady clock now.</param>
    /// <param name="lastInputTick">Tick count of the last input.</param>
    /// <param name="tickNow">Tick count now (both wrap after 49 days).</param>
    public TimeSpan LastInput(TimeSpan now, uint lastInputTick, uint tickNow)
    {
        if (_tick != lastInputTick)
        {
            _tick = lastInputTick;
            _at = now - TimeSpan.FromMilliseconds(unchecked(tickNow - lastInputTick));
        }
        return _at;
    }
}
