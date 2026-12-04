namespace LedNext.Core.Shows;

/// <summary>One value in a joystick's or gamepad's report: an axis, a wheel, a pedal or a hat switch.</summary>
/// <param name="Id">Identifies the value within the device (usage page, usage, collection).</param>
/// <param name="Min">Logical minimum.</param>
/// <param name="Max">Logical maximum.</param>
public readonly record struct JoystickValue(long Id, long Value, long Min, long Max, bool IsHat);

/// <summary>
/// Decides whether a joystick or gamepad report means someone used the controls (pure logic; the App reads the
/// reports). Counts: a button pressed or released, a hat switch moved, an axis moved more than
/// <see cref="AxisShare"/> of its range from where it rested in the first report. The wobble of an analog stick,
/// wheel or pedal (a few steps either way) doesn't: before, every report that differed from the previous one ended
/// the idle show, and a drifting analog device ended it seconds after it started.
/// </summary>
public sealed class JoystickActivity
{
    public const double AxisShare = 0.25;
    private HashSet<long>? _buttons;
    private Dictionary<long, long>? _rest, _hats;

    /// <summary>What was used ("button", "hat", "axis"), or null for no use (and for the first report, only remembered).</summary>
    public string? Update(IReadOnlyCollection<long> buttonsDown, IReadOnlyList<JoystickValue> values)
    {
        if (_buttons is null || _rest is null || _hats is null)
        {
            _buttons = new HashSet<long>(buttonsDown);
            _rest = new();
            _hats = new();
            foreach (var v in values) (v.IsHat ? _hats : _rest)[v.Id] = v.Value;
            return null;
        }
        string? used = null;
        if (!_buttons.SetEquals(buttonsDown))
        {
            _buttons = new HashSet<long>(buttonsDown);
            used = "button";
        }
        foreach (var v in values)
        {
            if (v.IsHat)
            {
                if (_hats.TryGetValue(v.Id, out var was) && was != v.Value) used ??= "hat";
                _hats[v.Id] = v.Value;
                continue;
            }
            if (!_rest.TryGetValue(v.Id, out var rest)) { _rest[v.Id] = v.Value; continue; }
            long range = v.Max - v.Min;
            if (range <= 0) continue;
            if (Math.Abs(v.Value - rest) > range * AxisShare) used ??= "axis";
        }
        return used;
    }
}
