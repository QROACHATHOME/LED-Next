using LedNext.Core;
using LedNext.Core.Games;
using LedNext.Data;
using LedNext.FrontEnd;
using Microsoft.Data.Sqlite;

namespace LedNext.Tests;

/// <summary>Lights sent by UCR-Next's readme wizard ("lights" message): templates, matching the game, not overwriting.</summary>
public class ExternalLightsTests
{
    private static readonly FrontEndLight[] Chomp =
    {
        new("P1_JOY", "stick", 1, 0, "stick"),
        new("P1_B1", "button", 1, 1, "push (Space)"),
        new("P1_B2", "button", 1, 2, "push (Z)"),
        new("P1_COIN", "coin", 1, 0, "coin"),
        new("P2_JOY", "stick", 2, 0, "stick"),
        new("P2_B1", "button", 2, 1, "push"),
        new("P2_COIN", "coin", 2, 0, "coin"),
    };

    private static FrontEndMessage Message(string title, string? platform = null) =>
        new(FrontEndEvents.Lights, "UCR-Next", Title: title, Platform: platform, ApplicationPath: "chomp.exe", Lights: Chomp);

    private static string TempDb() => Path.Combine(Path.GetTempPath(), $"lednext-ext-{Guid.NewGuid():N}.db");

    private static void Cleanup(string path)
    {
        SqliteConnection.ClearAllPools();
        foreach (var f in new[] { path, path + "-wal", path + "-shm" }) if (File.Exists(f)) File.Delete(f);
    }

    private static GameDatabase Db(string path, params (string Platform, string Name, string Title)[] games)
    {
        var lib = new InMemoryGameLibrary();
        foreach (var p in games.Select(g => g.Platform).Distinct()) lib.AddPlatform(new PlatformInfo(p, p, null, false, Rgb.White));
        foreach (var g in games) lib.AddGame(new GameInfo(g.Platform, g.Name, g.Title, null, 2, "", "", GameLighting.PlatformDefault));
        var db = GameDatabase.Open(path);
        db.ReplaceAll(lib, "test");
        return db;
    }

    [Fact]
    public void Panel_ids_become_logical_controls_with_colours_and_labels()
    {
        var panel = Defaults.CreateFourPlayerPanel();
        var profile = ExternalLights.Build(Chomp, new ControlMap(), panel, "UCR-Next", out var missing);
        Assert.Empty(missing); // UCR-Next's P1_JOY isn't an id here, but it is a stick: P1_JOYSTICK (this panel's P1_STICK)
        Assert.Equal(new[] { "P1_JOYSTICK", "P1_BUTTON1", "P1_BUTTON2", "P1_COIN", "P2_JOYSTICK", "P2_BUTTON1", "P2_COIN" },
            profile.Controls.Select(c => c.Control));
        Assert.Equal(new[] { "White", "Red", "Blue", "White", "White", "Red", "White" }, profile.Controls.Select(c => c.ColorName));

        // A panel without joysticks (like the cabinet's): the sticks are reported, the rest is lit.
        panel.Buttons.RemoveAll(b => b.Kind == ControlKind.Joystick);
        var noSticks = ExternalLights.Build(Chomp, new ControlMap(), panel, "UCR-Next", out missing);
        Assert.Equal(new[] { "P1_JOY", "P2_JOY" }, missing);
        Assert.Equal(5, noSticks.Controls.Count);
        Assert.Equal("push (Space)", profile.Find("P1_BUTTON1")!.Label);
        Assert.True(profile.Customized);
    }

    [Fact]
    public void An_explicit_map_is_followed_backwards()
    {
        var panel = Defaults.CreateFourPlayerPanel();
        var map = new ControlMap { Mappings = { new ControlMapping { Control = "P1_BUTTON1", Buttons = { "P1_B3" } } } };
        Assert.Equal("P1_BUTTON1", ExternalLights.LogicalControl(new FrontEndLight("P1_B3", "button", 1, 3), map, panel));
        // An id this panel doesn't have: by kind and number.
        Assert.Equal("P2_BUTTON2", ExternalLights.LogicalControl(new FrontEndLight("PLAYER2_BUTTON_2", "button", 2, 2), new ControlMap(), panel));
        Assert.Null(ExternalLights.LogicalControl(new FrontEndLight("P1_B99", "other", 1), new ControlMap(), panel));
    }

    [Fact]
    public void One_matching_game_gets_the_lights_and_a_template_is_kept()
    {
        var path = TempDb();
        try
        {
            var db = Db(path, ("Windows", "chomp", "Pac-Man Battle Royale Chompionship"), ("MAME", "pacman", "Pac-Man"));
            var r = ExternalLights.Apply(db, Message("pac-man battle royale chompionship"), new ControlMap(), Defaults.CreateFourPlayerPanel(), null);
            Assert.True(r.SavedOnGame, r.Message);
            Assert.Equal(("Windows", "chomp"), (r.Platform, r.Game));
            Assert.True(db.IsCustomized("Windows", "chomp"));
            Assert.Equal("Red", db.GetLights("Windows", "chomp")!.Find("P1_BUTTON1")!.ColorName);
            var t = db.GetTemplate("UCR-Next: pac-man battle royale chompionship");
            Assert.NotNull(t);
            Assert.Equal(7, t!.Profile.Controls.Count);
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public void Own_lights_are_kept_and_unknown_or_ambiguous_titles_only_make_a_template()
    {
        var path = TempDb();
        try
        {
            var db = Db(path, ("Windows", "chomp", "Chomp"), ("Arcade_PC", "chomp", "Chomp"), ("Windows", "mine", "Mine"));
            var own = new LightProfile { Controls = { new ControlLight("P1_BUTTON1", Rgb.White, "White", null) }, Customized = true };
            db.SaveUserLights("Windows", "mine", own);
            var panel = Defaults.CreateFourPlayerPanel();

            var mine = ExternalLights.Apply(db, Message("Mine"), new ControlMap(), panel, null);
            Assert.False(mine.SavedOnGame);
            Assert.Contains("already has lights of your own", mine.Message);
            Assert.Equal("White", db.GetLights("Windows", "mine")!.Find("P1_BUTTON1")!.ColorName);

            var two = ExternalLights.Apply(db, Message("Chomp"), new ControlMap(), panel, null);
            Assert.False(two.SavedOnGame);
            Assert.Contains("is 2 games", two.Message);

            var none = ExternalLights.Apply(db, Message("Nothing like it"), new ControlMap(), panel, null);
            Assert.False(none.SavedOnGame);
            Assert.Contains("no game named", none.Message);
            Assert.NotNull(db.GetTemplate("UCR-Next: Nothing like it"));
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public void The_message_goes_over_the_pipe_as_json()
    {
        var line = FrontEndProtocol.Serialize(Message("Chomp", "Windows"));
        Assert.Contains("\"event\":\"lights\"", line);
        Assert.Contains("\"lights\":[{\"control\":\"P1_JOY\",\"kind\":\"stick\",\"player\":1", line);
        var back = FrontEndProtocol.Parse(line)!;
        Assert.Equal(7, back.Lights!.Count);
        Assert.Equal("push (Space)", back.Lights[1].Label);
        // UCR-Next writes its own JSON (it has no reference to LED-Next): the same shape must parse.
        var ucr = """{"event":"lights","source":"UCR-Next","title":"Chomp","applicationPath":"chomp.exe","lights":[{"control":"P1_B1","kind":"button","player":1,"number":1,"label":"push"}]}""";
        Assert.Equal("P1_B1", FrontEndProtocol.Parse(ucr)!.Lights![0].Control);
    }
}
