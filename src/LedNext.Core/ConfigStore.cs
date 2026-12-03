using System.Text.Json;
using System.Text.Json.Serialization;

namespace LedNext.Core;

public static class ConfigStore
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Loads the config, or creates the default 4-player config if the file is missing.</summary>
    public static CabinetConfig LoadOrCreate(string path)
    {
        if (!File.Exists(path))
        {
            AppLog.Info($"No config at {path}; creating the default 4-player panel.");
            var created = Defaults.CreateFourPlayerCabinet();
            Save(path, created);
            return created;
        }

        var config = JsonSerializer.Deserialize<CabinetConfig>(File.ReadAllText(path), JsonOptions)
                     ?? throw new InvalidDataException($"Config file is empty: {path}");
        if (config.Version > CabinetConfig.CurrentVersion)
            AppLog.Warn($"Config version {config.Version} is newer than this app ({CabinetConfig.CurrentVersion}). Some settings may be ignored.");
        else
            Migrate(config);
        return config;
    }

    /// <summary>Upgrades an older config in place. It is written back on the next save.</summary>
    public static void Migrate(CabinetConfig config)
    {
        if (config.Version < 2)
        {
            // v2 added ControlMap and Games. Missing in a v1 file, so they keep their empty defaults;
            // the null checks cover an explicit "null" in the JSON.
            config.ControlMap ??= new();
            config.Games ??= new();
            AppLog.Info($"Config upgraded from version {config.Version} to 2 (adds the game control map).");
            config.Version = 2;
        }
        if (config.Version < 3)
        {
            // v3 added Games.LaunchBoxFolder / LaunchBoxPlatformMap; both default to empty.
            AppLog.Info("Config upgraded from version 2 to 3 (adds LaunchBox settings).");
            config.Version = 3;
        }
        if (config.Version < 4)
        {
            // v4 added Games.ExtraColorsIni; null (none) by default.
            AppLog.Info("Config upgraded from version 3 to 4 (adds an extra colors.ini).");
            config.Version = 4;
        }
        if (config.Version < 5)
        {
            // v5 added Games.ButtonBannersFolder; null (none) by default.
            AppLog.Info("Config upgraded from version 4 to 5 (adds a button banners folder).");
            config.Version = 5;
        }
        if (config.Version < 6)
        {
            // v6 added Lamps (emulators' live lamp outputs); on by default.
            AppLog.Info("Config upgraded from version 5 to 6 (adds live lamps from emulators).");
            config.Version = 6;
        }
        if (config.Version < 7)
        {
            // v7 added Lamps.Maps (LED-Next's own lamp table); empty by default, so nothing changes.
            AppLog.Info("Config upgraded from version 6 to 7 (adds lamps.maps, LED-Next's own lamp table).");
            config.Version = 7;
        }
        if (config.Version < 8)
        {
            // v8 added Speech (button labels read out at launch); off by default, so nothing changes.
            AppLog.Info("Config upgraded from version 7 to 8 (adds speaking button labels, off).");
            config.Version = 8;
        }
        if (config.Version < 9)
        {
            // v9 added Speech.PauseAfterNameSeconds; 0 by default, so speech sounds as before.
            AppLog.Info("Config upgraded from version 8 to 9 (adds a pause after the game's name, 0 s).");
            config.Version = 9;
        }
        if (config.Version < 10)
        {
            // v10 added Speech.SpeakNameWithoutLabels; on (the property's default), so a game without labels says its name.
            AppLog.Info("Config upgraded from version 9 to 10 (games without button labels now say their name; Speech tab to turn off).");
            config.Version = 10;
        }
        if (config.Version < 11)
        {
            // v11 added Idle (off) and Shows (none): the panel behaves as before.
            AppLog.Info("Config upgraded from version 10 to 11 (adds idle, start-up and shut-down light shows, all off).");
            config.Version = 11;
        }
        if (config.Version < 12)
        {
            // v12 added Idle.Speed; 1 (the property's default), so the animations run as before.
            AppLog.Info("Config upgraded from version 11 to 12 (adds the idle animation's speed, normal).");
            config.Version = 12;
        }
        if (config.Version < 13)
        {
            // v13 added Games.PickerColors (the colour picker's custom colours); empty by default.
            AppLog.Info("Config upgraded from version 12 to 13 (adds the colour picker's custom colours, none yet).");
            config.Version = 13;
        }
        if (config.Version < 14)
        {
            // v14 added the NanoLED, PacDrive, LED-Wiz and LED strip boards; strip settings live on a strip's own
            // board entry, so existing boards are unchanged.
            AppLog.Info("Config upgraded from version 13 to 14 (adds NanoLED, PacDrive, LED-Wiz and LED strip boards).");
            config.Version = 14;
        }
        if (config.Version < 15)
        {
            // v15 added FrontEnds (the Front ends tab's folders), all empty: nothing is set up.
            AppLog.Info("Config upgraded from version 14 to 15 (adds the Front ends tab's folders, none picked).");
            config.Version = 15;
        }
        if (config.Version < 16)
        {
            // v16 added Hardware.ServoStik, off: the joystick is never switched until it is turned on.
            AppLog.Info("Config upgraded from version 15 to 16 (adds ServoStik switching, off).");
            config.Version = 16;
        }
        config.FrontEnds ??= new();
        config.Hardware ??= new();
        config.Hardware.ServoStik ??= new();
        config.Hardware.ServoStik.Normalize();
        foreach (var board in config.Wiring.Boards)
        {
            if (BoardModels.Find(board.Model)?.IsStrip != true) continue;
            // A strip's pins follow its LED count; a hand-edited file may have one without the other.
            int leds = Math.Clamp(board.LedCount ?? Math.Max(1, board.PinCount / 3), 1, BoardModels.MaxStripLeds);
            board.LedCount = leds;
            board.PinCount = leds * 3;
            board.BaudRate ??= BoardModels.DefaultBaudRate;
            board.Segments ??= new();
        }
        config.Games.PickerColors ??= new();
        config.Lamps ??= new LampSettings();
        config.Idle ??= new LedNext.Core.Shows.IdleSettings();
        config.Shows ??= new LedNext.Core.Shows.FrontEndShowSettings();
        config.Speech ??= new LedNext.Core.Speech.SpeechSettings();
        config.Lamps.Maps ??= new();
        // The deserializer builds a case-sensitive dictionary; LaunchBox platform names are matched ignoring case.
        config.Games.LaunchBoxPlatformMap = new Dictionary<string, string>(
            config.Games.LaunchBoxPlatformMap ?? new(), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Writes to a temp file and swaps it in, so a crash never leaves a half-written config.</summary>
    public static void Save(string path, CabinetConfig config)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(config, JsonOptions));
        File.Move(tmp, path, overwrite: true);
    }

    public static CabinetConfig Clone(CabinetConfig config) =>
        JsonSerializer.Deserialize<CabinetConfig>(JsonSerializer.Serialize(config, JsonOptions), JsonOptions)!;
}
