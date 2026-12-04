using System.Text;
using LedNext.Core;
using LedNext.Core.Joysticks;

namespace LedNext.Tests;

public class ServoStikTests
{
    [Theory]
    [InlineData("8", 8)]
    [InlineData("4", 4)]
    [InlineData("2", 4)]
    [InlineData("vertical2", 4)]
    [InlineData("horizontal2", 4)]
    [InlineData("3 (half4)", 4)]
    [InlineData("5 (half8)", 8)]
    [InlineData("16", 8)]
    [InlineData("1", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    [InlineData("x", null)]
    public void ParsesMameWays(string? ways, int? expected) => Assert.Equal(expected, JoystickWays.Parse(ways));

    private const string MameXml = """
        <?xml version="1.0"?>
        <mame build="0.270">
        <machine name="pacman"><input players="2"><control type="joy" player="1" buttons="0" ways="4"/></input></machine>
        <machine name="puckman" cloneof="pacman"><input players="2"/></machine>
        <machine name="sf2"><input players="2"><control type="joy" player="1" buttons="6" ways="8"/></input></machine>
        <machine name="robotron"><input players="2"><control type="doublejoy" player="1" ways="8" ways2="8"/></input></machine>
        <machine name="mixed"><input players="2"><control type="joy" ways="4"/><control type="joy" ways="8"/></input></machine>
        <machine name="tempest"><input players="2"><control type="dial" player="1"/></input></machine>
        <machine name="sf2ce" cloneof="sf2"><input players="2"><control type="joy" player="1" ways="4"/></input></machine>
        </mame>
        """;

    private static JoystickWaysTable Table() => JoystickWaysTable.Load(new MemoryStream(Encoding.UTF8.GetBytes(MameXml)));

    [Fact]
    public void ReadsWaysFromTheMameList()
    {
        var t = Table();
        Assert.Equal(4, t.Get("pacman"));
        Assert.Equal(4, t.Get("PUCKMAN"));      // a clone without joystick data takes its parent's
        Assert.Equal(8, t.Get("sf2"));
        Assert.Equal(8, t.Get("robotron"));     // twin sticks count
        Assert.Equal(8, t.Get("mixed"));        // an 8-way stick wins
        Assert.Null(t.Get("tempest"));          // no joystick
        Assert.Equal(4, t.Get("sf2ce"));        // a clone's own data wins over its parent's
        Assert.Null(t.Get("unknown"));
        Assert.Equal(6, t.Count);
    }

    [LedBlinkySamplesFact]
    public void ReadsLedBlinkysMameList()
    {
        var t = JoystickWaysTable.Load(Path.Combine(LedBlinkySamplesFactAttribute.Folder, "LEDBlinkyMinimizedMame.xml"));
        Assert.True(t.Count > 1000, $"only {t.Count} games");
        Assert.Equal(4, t.Get("005"));          // <control type="joy" ... ways="4"/> in the sample
    }

    private sealed class Rig
    {
        public ServoStikSettings Settings { get; } = new() { Enabled = true };
        public ServoStikSwitcher Switcher { get; }
        public Rig() => Switcher = new ServoStikSwitcher(() => Settings, (platform, game) =>
            platform == "MAME" && Table().Get(game) is { } w ? (w, "MAME's list") : null);
    }

    [Theory]
    [InlineData("CONTROL_JOY4WAY", 4)]
    [InlineData("CONTROL_JOY8WAY", 8)]
    [InlineData("CONTROL_JOY2WAY", 4)]
    [InlineData("CONTROL_VJOY2WAY", 4)]
    [InlineData("CONTROL_JOYDIAG", 4)]
    [InlineData("CONTROL_DOUBLEJOY8WAY", 8)]
    [InlineData("control_doublejoy4way", 4)]
    [InlineData("CONTROL_TRACKBALL", null)]
    [InlineData("CONTROL_STICK", null)]
    [InlineData("P1_JOYSTICK_UP", null)]
    public void ReadsLedBlinkysJoystickTypes(string control, int? expected) =>
        Assert.Equal(expected, ControlsJoystickWays.WaysOf(control));

    private const string ControlsXml = """
        <?xml version="1.0"?>
        <dat>
          <emulator emuname="MAME">
            <controlGroup groupName="DEFAULT"><player number="0"><control name="CONTROL_JOY4WAY"/></player></controlGroup>
            <controlGroup groupName="kungfum"><player number="0"><control name="CONTROL_JOY4WAY" voice="4-Way Joystick" primaryControl="1"/></player>
              <player number="1"><control name="P1_JOYSTICK_UP" color="Red"/></player></controlGroup>
            <controlGroup groupName="robotron"><player number="0"><control name="CONTROL_JOY4WAY"/><control name="CONTROL_DOUBLEJOY8WAY"/></player></controlGroup>
            <controlGroup groupName="centiped"><player number="0"><control name="CONTROL_TRACKBALL"/></player></controlGroup>
          </emulator>
          <emulator emuname="Sega_Naomi">
            <controlGroup groupName="mvsc2"><player number="0"><control name="CONTROL_JOY8WAY"/></player></controlGroup>
          </emulator>
        </dat>
        """;

    [Fact]
    public void ReadsJoystickTypesPerEmulatorFromLedBlinkyControls()
    {
        var c = ControlsJoystickWays.Load(new MemoryStream(Encoding.UTF8.GetBytes(ControlsXml)));
        Assert.Equal(4, c.Get("MAME", "KUNGFUM"));
        Assert.Equal(8, c.Get("mame", "robotron"));     // 8-way wins
        Assert.Null(c.Get("MAME", "centiped"));         // no joystick
        Assert.Null(c.Get("MAME", "DEFAULT"));
        Assert.Equal(8, c.Get("Sega_Naomi", "mvsc2"));
        Assert.Null(c.Get("MAME", "mvsc2"));
        Assert.Equal(3, c.Count);
    }

    [LedBlinkySamplesFact]
    public void ReadsTheSampleLedBlinkyControls()
    {
        var c = ControlsJoystickWays.Load(Path.Combine(LedBlinkySamplesFactAttribute.Folder, "LEDBlinkyControls.xml"));
        Assert.True(c.Count > 100, $"only {c.Count} games");
        Assert.Equal(4, c.Get("MAME", "guzzler"));
        Assert.Equal(4, c.Get("AAE", "barrier"));
    }

    [Fact]
    public void GamesPastedAfterASectionCountAsItsGames()
    {
        const string xml = """
            <dat>
              <emulator emuname="MAME"><controlGroup groupName="pacman"><player number="0"><control name="CONTROL_JOY4WAY"/></player></controlGroup></emulator>
              <controlGroup groupName="kungfum"><player number="0"><control name="CONTROL_JOY4WAY"/></player></controlGroup>
              <controlGroup groupName="tetris"><player number="0"><control name="CONTROL_JOY4WAY"/></player></controlGroup>
              <emulator emuname="Sega_Naomi"/>
            </dat>
            """;
        var c = ControlsJoystickWays.Load(new MemoryStream(Encoding.UTF8.GetBytes(xml)));
        Assert.Equal(4, c.Get("MAME", "kungfum"));
        Assert.Equal(4, c.Get("MAME", "tetris"));
        Assert.Equal((2, "MAME"), ControlsJoystickWays.StrayGroups(System.Xml.Linq.XElement.Parse(xml)));
    }

    [Fact]
    public void SaysWhereTheWaysCameFrom()
    {
        var s = new ServoStikSettings { Enabled = true };
        var switcher = new ServoStikSwitcher(() => s, (_, _) => (4, "LEDBlinkyControls.xml"));
        var (ways, why) = switcher.GameLaunched("MAME", "kungfum");
        Assert.Equal(4, ways);
        Assert.Equal("kungfum is 4-way in LEDBlinkyControls.xml", why);
    }

    [Fact]
    public void KnowsAClonesParent()
    {
        Assert.Equal("pacman", Table().Parent("puckman"));
        Assert.Null(Table().Parent("pacman"));
    }

    [Fact]
    public void SwitchesAtLaunchAndBackAfterIt()
    {
        var r = new Rig();
        Assert.Equal(4, r.Switcher.GameLaunched("MAME", "pacman").Ways);
        Assert.Equal(8, r.Switcher.FrontEnd("the game exited").Ways);
        Assert.Null(r.Switcher.GameLaunched("MAME", "sf2").Ways);             // already 8-way: the servo doesn't move
        Assert.Equal(8, r.Switcher.Current);
    }

    [Fact]
    public void GamesMameDoesntDescribeGetTheOtherGamesSetting()
    {
        var r = new Rig();
        r.Settings.OtherGamesWays = 4;
        Assert.Equal(4, r.Switcher.GameLaunched("TEKNO_PARROT", "pacman").Ways); // not a MAME platform
        r.Switcher.Forget();
        Assert.Equal(4, r.Switcher.GameLaunched("MAME", "tempest").Ways);        // no joystick in MAME's list
    }

    [Fact]
    public void FrontEndCanLeaveTheStickAlone()
    {
        var r = new Rig();
        r.Settings.FrontEndWays = 0;
        Assert.Equal(4, r.Switcher.GameLaunched("MAME", "pacman").Ways);
        Assert.Null(r.Switcher.FrontEnd("the game exited").Ways);
        Assert.Equal(4, r.Switcher.Current);
    }

    [Fact]
    public void DoesNothingWhenOff()
    {
        var r = new Rig();
        r.Settings.Enabled = false;
        Assert.Null(r.Switcher.GameLaunched("MAME", "pacman").Ways);
        Assert.Null(r.Switcher.FrontEnd("the front end started").Ways);
        Assert.Null(r.Switcher.Current);
    }

    [Fact]
    public void ForgetSendsAgain()
    {
        var r = new Rig();
        Assert.Equal(8, r.Switcher.FrontEnd("started").Ways);
        Assert.Null(r.Switcher.FrontEnd("started").Ways);
        r.Switcher.Forget();
        Assert.Equal(8, r.Switcher.FrontEnd("rescanned").Ways);
    }

    [Fact]
    public void ListsThePlatformsWhoseGamesAreMameRoms()
    {
        var lib = new LedNext.Core.Games.InMemoryGameLibrary();
        void Platform(string key, bool usesMame) => lib.AddPlatform(new LedNext.Core.Games.PlatformInfo(key, key, null, usesMame, Rgb.White));
        void Game(string platform, string name) => lib.AddGame(new LedNext.Core.Games.GameInfo(platform, name, name, null, 2, "", "test",
            LedNext.Core.Games.GameLighting.PlatformDefault));
        Platform("MAME", false);
        Platform("Sega_Naomi", true);
        Platform("ADULT_GAMES", false);
        Platform("TEKNO_PARROT", false);
        foreach (var rom in new[] { "jumpjump", "pacman", "rampage", "sf2", "mjderngr" }) Game("MAME", rom);
        foreach (var rom in new[] { "jumpjump", "mjderngr", "pacman", "sf2", "notmame" }) Game("ADULT_GAMES", rom); // 4 in 5
        foreach (var name in new[] { "rampage", "BLADESTRANGERS", "OTOMEDIUS" }) Game("TEKNO_PARROT", name);   // 1 in 3

        var path = Path.Combine(Path.GetTempPath(), $"lednext-servo-{Guid.NewGuid():N}.db");
        try
        {
            var db = LedNext.Data.GameDatabase.Open(path);
            db.ReplaceAll(lib, "test");
            var platforms = db.MameRomPlatforms();
            Assert.Contains("MAME", platforms);
            Assert.Contains("Sega_Naomi", platforms);
            Assert.Contains("adult_games", platforms);
            Assert.DoesNotContain("TEKNO_PARROT", platforms);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            foreach (var f in new[] { path, path + "-wal", path + "-shm" }) if (File.Exists(f)) File.Delete(f);
        }
    }

    [Theory]
    [InlineData(0xD209, 0x1700, 0, true)]
    [InlineData(0xD209, 0x9999, 3, true)]
    [InlineData(0xD209, 0x1401, 5, false)]   // a PacLED64
    [InlineData(0xFAFA, 0x1700, 3, false)]   // not Ultimarc
    public void RecognisesAServoStik(int vid, int pid, int type, bool expected) =>
        Assert.Equal(expected, BoardModels.IsServoStik(vid, pid, type));

    [Fact]
    public void ConfigVersion16AddsServoStikOff()
    {
        var c = new CabinetConfig { Version = 15 };
        c.Hardware.ServoStik = null!;
        ConfigStore.Migrate(c);
        Assert.Equal(CabinetConfig.CurrentVersion, c.Version);
        Assert.False(c.Hardware.ServoStik.Enabled);
        Assert.Equal(8, c.Hardware.ServoStik.FrontEndWays);
        Assert.Equal(8, c.Hardware.ServoStik.OtherGamesWays);

        c.Hardware.ServoStik.FrontEndWays = 5;   // a hand-edited file
        c.Hardware.ServoStik.OtherGamesWays = 0;
        ConfigStore.Migrate(c);
        Assert.Equal(8, c.Hardware.ServoStik.FrontEndWays);
        Assert.Equal(8, c.Hardware.ServoStik.OtherGamesWays);
    }
}
