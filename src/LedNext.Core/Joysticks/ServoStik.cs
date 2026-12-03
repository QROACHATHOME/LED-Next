using System.Xml;
using System.Xml.Linq;

namespace LedNext.Core.Joysticks;

/// <summary>
/// Ultimarc ServoStik: a joystick whose restrictor a servo turns between 4-way and 8-way. Added in config version 16,
/// off by default. LED-Next switches it when a front end launches a game (the game's ways from MAME's machine list)
/// and sets <see cref="FrontEndWays"/> when the game exits or the front end starts or closes. Nothing moves while
/// browsing.
/// </summary>
public sealed class ServoStikSettings
{
    public bool Enabled { get; set; }
    /// <summary>Ways while no game runs: 8, 4, or 0 = leave the stick as the last game set it.</summary>
    public int FrontEndWays { get; set; } = 8;
    /// <summary>Ways for a game MAME's list doesn't describe (TeknoParrot, PC games…): 8 or 4.</summary>
    public int OtherGamesWays { get; set; } = 8;

    /// <summary>Fixes values a hand-edited cabinet.json may hold.</summary>
    public void Normalize()
    {
        if (FrontEndWays is not (0 or 4 or 8)) FrontEndWays = 8;
        if (OtherGamesWays is not (4 or 8)) OtherGamesWays = 8;
    }
}

/// <summary>A device that switches a joystick between 4-way and 8-way. Called only under the engine's output lock.</summary>
public interface IJoystickRestrictor
{
    string Name { get; }
    /// <summary>Sets 4 or 8 ways. False when the device refused it.</summary>
    bool SetWays(int ways);
}

/// <summary>A board provider that also found joystick restrictors (ServoStiks).</summary>
public interface IJoystickRestrictorSource
{
    IReadOnlyList<IJoystickRestrictor> Restrictors { get; }
}

public static class JoystickWays
{
    /// <summary>
    /// A ServoStik's setting for one of MAME's <c>ways</c> values: "8" (and "5 (half8)", "16"…) → 8; "4", "2",
    /// "vertical2", "3 (half4)" → 4, since a 4-way restrictor also suits a 2-way game; "1" or anything else → null.
    /// </summary>
    public static int? Parse(string? ways)
    {
        if (string.IsNullOrWhiteSpace(ways)) return null;
        var s = ways.Trim();
        if (s.StartsWith("vertical", StringComparison.OrdinalIgnoreCase) || s.StartsWith("horizontal", StringComparison.OrdinalIgnoreCase))
            return 4;
        int i = 0;
        while (i < s.Length && char.IsDigit(s[i])) i++;
        if (i == 0 || !int.TryParse(s[..i], out var n)) return null;
        return n switch { >= 5 => 8, >= 2 => 4, _ => null };
    }
}

/// <summary>
/// MAME rom → the ways of its main joystick, from a MAME machine list (LEDBlinky's LEDBlinkyMinimizedMame.xml, or
/// <c>mame -listxml</c>). A machine with an 8-way stick is 8; one with only 4-way (or 2-way) sticks is 4; a clone
/// without joystick data takes its parent's.
/// </summary>
public sealed class JoystickWaysTable
{
    private static readonly StringComparer Cmp = StringComparer.OrdinalIgnoreCase;
    private static readonly HashSet<string> JoystickTypes = new(Cmp) { "joy", "doublejoy", "triplejoy" };
    private readonly Dictionary<string, int> _ways;

    private JoystickWaysTable(Dictionary<string, int> ways) => _ways = ways;

    public static JoystickWaysTable Empty { get; } = new(new Dictionary<string, int>(Cmp));

    public int Count => _ways.Count;

    public int? Get(string? rom) => rom is not null && _ways.TryGetValue(rom, out var w) ? w : null;

    public static JoystickWaysTable Load(string path)
    {
        using var stream = File.OpenRead(path);
        return Load(stream);
    }

    public static JoystickWaysTable Load(Stream stream)
    {
        var own = new Dictionary<string, int>(Cmp);
        var parents = new Dictionary<string, string>(Cmp);
        using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, IgnoreWhitespace = true });
        reader.MoveToContent();
        while (!reader.EOF)
        {
            if (reader.NodeType != XmlNodeType.Element || reader.Name is not ("machine" or "game")) { reader.Read(); continue; }
            var m = (XElement)XNode.ReadFrom(reader);
            var name = (string?)m.Attribute("name");
            if (string.IsNullOrEmpty(name)) continue;
            if ((string?)m.Attribute("cloneof") is { Length: > 0 } parent) parents[name] = parent;
            int? ways = null;
            foreach (var c in m.Elements("input").Elements("control"))
            {
                if (!JoystickTypes.Contains((string?)c.Attribute("type") ?? "")) continue;
                if (JoystickWays.Parse((string?)c.Attribute("ways")) is { } w) ways = Math.Max(ways ?? 0, w);
            }
            if (ways is { } found) own[name] = found;
        }

        var all = new Dictionary<string, int>(own, Cmp);
        foreach (var (clone, parent) in parents)
            if (!all.ContainsKey(clone) && own.TryGetValue(parent, out var w)) all[clone] = w;
        return new JoystickWaysTable(all);
    }
}

/// <summary>
/// When to switch the ServoStik (pure logic, unit-tested; the App sends the result to the engine). Remembers the
/// last setting sent, so the servo only moves when the ways change.
/// </summary>
public sealed class ServoStikSwitcher(Func<ServoStikSettings> settings, Func<string, string, int?> gameWays)
{
    /// <summary>The ways sent last, or null when unknown (at start, after a rescan).</summary>
    public int? Current { get; private set; }

    /// <summary>A front end launched <paramref name="game"/> on <paramref name="platform"/>: the ways to set, or null.</summary>
    public (int? Ways, string Why) GameLaunched(string platform, string game)
    {
        var s = settings();
        if (!s.Enabled) return (null, "off");
        if (gameWays(platform, game) is { } w) return Change(w, $"{game} is {w}-way in MAME's list");
        return Change(s.OtherGamesWays is 4 ? 4 : 8, $"no joystick ways for {platform}/{game}; the setting for other games");
    }

    /// <summary>No game runs now (exit, the front end started or closed): the front-end ways, or null.</summary>
    public (int? Ways, string Why) FrontEnd(string why)
    {
        var s = settings();
        if (!s.Enabled) return (null, "off");
        if (s.FrontEndWays is not (4 or 8)) return (null, "front end: leave as is");
        return Change(s.FrontEndWays, why);
    }

    /// <summary>The stick's state is unknown again (boards rescanned): the next request is sent even if unchanged.</summary>
    public void Forget() => Current = null;

    private (int?, string) Change(int ways, string why)
    {
        if (Current == ways) return (null, $"stays {ways}-way ({why})");
        Current = ways;
        return (ways, why);
    }
}
