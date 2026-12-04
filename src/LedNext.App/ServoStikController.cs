using System.IO;
using LedNext.Core;
using LedNext.Core.Joysticks;

namespace LedNext.App;

/// <summary>
/// Switches the ServoStik(s) between 4-way and 8-way: the launched game's ways when a front end launches a game,
/// the front-end setting when no game runs. The ways come from LEDBlinkyControls.xml, else LEDBlinky's MAME machine
/// list (read in the background, and again when either file changes). The switch itself runs off the UI thread, in order, through <see cref="Core.Lighting.LedEngine.SetJoystickWays"/>.
/// </summary>
public sealed class ServoStikController
{
    private const string MameList = "LEDBlinkyMinimizedMame.xml";

    private readonly AppSession _session;
    private readonly ServoStikSwitcher _switcher;
    private readonly object _gate = new();
    private Task _queue = Task.CompletedTask;
    private volatile JoystickWaysTable _table = JoystickWaysTable.Empty;
    private volatile ControlsJoystickWays _controls = ControlsJoystickWays.Empty;
    private string? _loadedStamp;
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

    /// <summary>MAME games with known joystick ways (MAME's list).</summary>
    public int KnownGames => _table.Count;

    /// <summary>Games whose joystick type LEDBlinkyControls.xml gives.</summary>
    public int ControlsGames => _controls.Count;

    public int ServoStiksFound => _session.Engine.JoystickRestrictorCount;

    /// <summary>
    /// Reads the ways from the LEDBlinky folder (LEDBlinkyControls.xml and the MAME list), in the background, unless
    /// already read and neither file changed since.
    /// </summary>
    public void LoadTable()
    {
        var folder = _session.Config.Games.LedBlinkyFolder;
        if (string.IsNullOrWhiteSpace(folder))
        {
            lock (_gate) if (_loadedStamp == "") return; else _loadedStamp = "";
            AppLog.Warn("ServoStik: no LEDBlinky folder imported yet; every game gets the setting for other games.");
            return;
        }
        var mamePath = Path.Combine(folder, MameList);
        var controlsPath = Path.Combine(folder, ControlsJoystickWays.FileName);
        var stamp = $"{Stamp(mamePath)}|{Stamp(controlsPath)}";
        lock (_gate)
        {
            if (_loading || stamp == _loadedStamp) return;
            _loading = true;
        }
        Task.Run(() =>
        {
            try
            {
                if (File.Exists(controlsPath))
                {
                    try
                    {
                        _controls = ControlsJoystickWays.Load(controlsPath);
                        AppLog.Info($"ServoStik: joystick types of {_controls.Count:N0} games read from {controlsPath}.");
                    }
                    catch (Exception ex) { AppLog.Error($"ServoStik: could not read {controlsPath}", ex); }
                }
                else
                {
                    _controls = ControlsJoystickWays.Empty;
                    AppLog.Warn($"ServoStik: {controlsPath} not found.");
                }
                if (File.Exists(mamePath))
                {
                    try
                    {
                        _table = JoystickWaysTable.Load(mamePath);
                        AppLog.Info($"ServoStik: joystick ways of {_table.Count:N0} MAME games read from {mamePath}.");
                    }
                    catch (Exception ex) { AppLog.Error($"ServoStik: could not read {mamePath}", ex); }
                }
                else
                {
                    _table = JoystickWaysTable.Empty;
                    AppLog.Warn($"ServoStik: {mamePath} not found; MAME games LEDBlinkyControls.xml doesn't describe get the setting for other games.");
                }
                lock (_gate) _loadedStamp = stamp;
            }
            finally { lock (_gate) _loading = false; }
            TableLoaded?.Invoke();
        });
    }

    private static string Stamp(string path)
    {
        try { return File.Exists(path) ? $"{path}@{File.GetLastWriteTimeUtc(path).Ticks}" : $"{path}@none"; }
        catch (IOException) { return $"{path}@?"; }
        catch (UnauthorizedAccessException) { return $"{path}@?"; }
    }

    /// <summary>A front end launched a game (resolved to LED-Next's platform and game).</summary>
    public void GameLaunched(string platform, string game)
    {
        if (Settings.Enabled) LoadTable(); // picks up an edited LEDBlinkyControls.xml (read in the background: from the next launch)
        Send(_switcher.GameLaunched(platform, game));
    }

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
    /// The game's ways: first LEDBlinkyControls.xml's joystick type for it (the owner's own choice), then, on a
    /// platform whose games are MAME roms (MAME, Naomi, Model 2, an arcade platform of MAME roms such as "Adult
    /// Games"), LEDBlinkyControls.xml's MAME entry for the rom or its parent, then MAME's list. MAME's data is not
    /// used on other platforms: a TeknoParrot game may share a MAME rom's name.
    /// </summary>
    private (int Ways, string From)? WaysOf(string platform, string game)
    {
        const string Controls = "LEDBlinkyControls.xml";
        var controls = _controls;
        var table = _table;
        if (controls.Get(platform, game) is { } own) return (own, Controls);
        bool mameRoms = string.Equals(platform, "MAME", StringComparison.OrdinalIgnoreCase);
        if (!mameRoms)
        {
            try { _mamePlatforms ??= _session.Games?.MameRomPlatforms() ?? new(); }
            catch (Exception ex) { AppLog.Error("ServoStik: could not list the MAME platforms", ex); _mamePlatforms = new(); }
            mameRoms = _mamePlatforms.Contains(platform);
        }
        if (!mameRoms) return null;
        if (controls.Get("MAME", game) is { } mame) return (mame, Controls);
        var parent = table.Parent(game);
        if (controls.Get("MAME", parent) is { } p) return (p, $"{Controls} (as its parent {parent})");
        if (table.Get(game) is { } listed) return (listed, "MAME's list");
        return null;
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
