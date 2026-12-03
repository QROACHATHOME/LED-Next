using System.IO;
using LedNext.Core;
using LedNext.Core.Joysticks;

namespace LedNext.App;

/// <summary>
/// Switches the ServoStik(s) between 4-way and 8-way: the launched game's ways when a front end launches a game,
/// the front-end setting when no game runs. The ways come from LEDBlinky's MAME machine list (read once, in the
/// background). The switch itself runs off the UI thread, in order, through <see cref="Core.Lighting.LedEngine.SetJoystickWays"/>.
/// </summary>
public sealed class ServoStikController
{
    private const string MameList = "LEDBlinkyMinimizedMame.xml";

    private readonly AppSession _session;
    private readonly ServoStikSwitcher _switcher;
    private readonly object _gate = new();
    private Task _queue = Task.CompletedTask;
    private volatile JoystickWaysTable _table = JoystickWaysTable.Empty;
    private string? _loadedFrom;
    private bool _loading;

    public ServoStikController(AppSession session)
    {
        _session = session;
        _switcher = new ServoStikSwitcher(() => session.Config.Hardware.ServoStik, WaysOf);
        if (Settings.Enabled) LoadTable();
    }

    private ServoStikSettings Settings => _session.Config.Hardware.ServoStik;

    /// <summary>Raised (on a worker thread) when the ways table has loaded.</summary>
    public event Action? TableLoaded;

    /// <summary>MAME games with known joystick ways.</summary>
    public int KnownGames => _table.Count;

    public int ServoStiksFound => _session.Engine.JoystickRestrictorCount;

    /// <summary>Reads the ways from the LEDBlinky folder's MAME list, in the background, unless already read from there.</summary>
    public void LoadTable()
    {
        var folder = _session.Config.Games.LedBlinkyFolder;
        var path = string.IsNullOrWhiteSpace(folder) ? null : Path.Combine(folder, MameList);
        lock (_gate)
        {
            if (_loading || (path is not null && path == _loadedFrom)) return;
            if (path is null || !File.Exists(path))
            {
                AppLog.Warn($"ServoStik: {MameList} not found{(path is null ? " (no LEDBlinky folder imported yet)" : $" at {path}")}; every game gets the setting for other games.");
                return;
            }
            _loading = true;
        }
        Task.Run(() =>
        {
            try
            {
                var table = JoystickWaysTable.Load(path);
                _table = table;
                lock (_gate) _loadedFrom = path;
                AppLog.Info($"ServoStik: joystick ways of {table.Count:N0} MAME games read from {path}.");
            }
            catch (Exception ex) { AppLog.Error($"ServoStik: could not read {path}", ex); }
            finally { lock (_gate) _loading = false; }
            TableLoaded?.Invoke();
        });
    }

    /// <summary>A front end launched a game (resolved to LED-Next's platform and game).</summary>
    public void GameLaunched(string platform, string game) => Send(_switcher.GameLaunched(platform, game));

    /// <summary>No game runs (exit, front end started or closed).</summary>
    public void FrontEnd(string why) => Send(_switcher.FrontEnd(why));

    /// <summary>After a rescan the stick's state is unknown: the next switch is sent even if unchanged.</summary>
    public void Forget() => _switcher.Forget();

    /// <summary>Settings changed (turned on, say): read the table if needed and put the stick in front-end mode.</summary>
    public void SettingsChanged()
    {
        if (!Settings.Enabled) return;
        LoadTable();
        _switcher.Forget();
        FrontEnd("ServoStik settings changed");
    }

    private HashSet<string>? _mamePlatforms;

    /// <summary>
    /// The ways MAME's list gives the game, on a platform whose games are MAME roms (MAME, Naomi, Model 2, an arcade
    /// platform of MAME roms such as "Adult Games"). Not on others: a TeknoParrot game may share a MAME rom's name.
    /// </summary>
    private int? WaysOf(string platform, string game)
    {
        if (string.Equals(platform, "MAME", StringComparison.OrdinalIgnoreCase)) return _table.Get(game);
        try { _mamePlatforms ??= _session.Games?.MameRomPlatforms() ?? new(); }
        catch (Exception ex) { AppLog.Error("ServoStik: could not list the MAME platforms", ex); _mamePlatforms = new(); }
        return _mamePlatforms.Contains(platform) ? _table.Get(game) : null;
    }

    private void Send((int? Ways, string Why) step)
    {
        if (step.Ways is not { } ways)
        {
            if (step.Why != "off") AppLog.Info($"ServoStik: {step.Why}.");
            return;
        }
        lock (_gate)
        {
            _queue = _queue.ContinueWith(_ =>
            {
                var result = _session.Engine.SetJoystickWays(ways);
                AppLog.Info($"ServoStik → {ways}-way ({step.Why}): {result}.");
            }, TaskScheduler.Default);
        }
    }
}
