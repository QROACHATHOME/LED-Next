using System.Text.RegularExpressions;
using LedNext.Core;
using LedNext.Core.Games;
using LedNext.Core.Import.LedBlinky;
using LedNext.FrontEnd;

namespace LedNext.Data;

/// <summary>What LED-Next did with a <see cref="FrontEndEvents.Lights"/> message.</summary>
/// <param name="Template">The template the lights were saved as ("UCR-Next: Pac-Man…").</param>
/// <param name="Platform">The game they were saved on, if any.</param>
/// <param name="Message">One line for the log and the status bar.</param>
/// <param name="NotOnPanel">Controls the message named that aren't on this panel.</param>
public sealed record ExternalLightsResult(string Template, string? Platform, string? Game, string Message, IReadOnlyList<string> NotOnPanel)
{
    public bool SavedOnGame => Game is not null;
}

/// <summary>
/// Lights sent by another program (UCR-Next's readme wizard): the controls a game uses, by panel id. They are saved as a
/// template, and on the game when its title names exactly one game that has no lights of the user's own.
/// </summary>
public static class ExternalLights
{
    private static readonly IReadOnlyDictionary<string, Rgb> Colors = new LedBlinkyColors().Named;
    /// <summary>Button colours in order (button 1 red, 2 blue…), like the built-in templates.</summary>
    private static readonly string[] ButtonColors = { "Red", "Blue", "Yellow", "Lime", "Purple", "Orange", "Cyan", "Magenta" };

    public static string TemplateName(string? source, string title) => $"{(string.IsNullOrWhiteSpace(source) ? "Lights" : source.Trim())}: {title.Trim()}";

    /// <summary>
    /// The logical control (P1_BUTTON1, P1_START, P1_JOYSTICK…) for one sent control: the one that lights the panel
    /// button with the same id, else the one its kind / player / number names. Null when it isn't on this panel.
    /// </summary>
    public static string? LogicalControl(FrontEndLight light, ControlMap map, PanelLayout panel)
    {
        var id = light.Control?.Trim() ?? "";
        int player = light.Player > 0 ? light.Player
            : Regex.Match(id, @"^P(\d)_", RegexOptions.IgnoreCase) is { Success: true } m ? int.Parse(m.Groups[1].Value) : 0;
        var onPanel = panel.Buttons.FirstOrDefault(b => string.Equals(b.Id, id, StringComparison.OrdinalIgnoreCase));
        if (onPanel is not null)
        {
            if (player == 0) player = onPanel.Player;
            var candidates = map.Mappings.Where(x => x.Buttons.Contains(onPanel.Id, StringComparer.OrdinalIgnoreCase)).Select(x => x.Control)
                .Concat(ConventionNames(player > 0 ? player : 1));
            foreach (var c in candidates)
                if (map.Lookup(c, panel).Buttons.Contains(onPanel.Id, StringComparer.OrdinalIgnoreCase)) return c;
        }
        if (player == 0) player = 1;
        string? byKind = (light.Kind ?? "").ToLowerInvariant() switch
        {
            "stick" or "joystick" => $"P{player}_JOYSTICK",
            "start" => $"P{player}_START",
            "coin" => $"P{player}_COIN",
            "button" when light.Number > 0 => $"P{player}_BUTTON{light.Number}",
            _ => null,
        };
        return byKind is not null && map.Lookup(byKind, panel).Buttons.Count > 0 ? byKind : null;
    }

    private static IEnumerable<string> ConventionNames(int p)
    {
        for (int n = 1; n <= 16; n++) yield return $"P{p}_BUTTON{n}";
        yield return $"P{p}_START";
        yield return $"P{p}_COIN";
        yield return $"P{p}_JOYSTICK";
        yield return $"P{p}_TRACKBALL";
        yield return $"P{p}_DIAL";
    }

    /// <summary>The lights as a profile: buttons red, blue, yellow… in each player's order; sticks, starts and coins white.</summary>
    public static LightProfile Build(IEnumerable<FrontEndLight> lights, ControlMap map, PanelLayout panel, string source, out List<string> notOnPanel)
    {
        notOnPanel = new List<string>();
        var controls = new List<ControlLight>();
        var buttonsSoFar = new Dictionary<int, int>();
        foreach (var l in lights)
        {
            var logical = LogicalControl(l, map, panel);
            if (logical is null) { notOnPanel.Add(l.Control); continue; }
            if (controls.Any(c => string.Equals(c.Control, logical, StringComparison.OrdinalIgnoreCase))) continue;
            string color = "White";
            if (logical.Contains("_BUTTON", StringComparison.OrdinalIgnoreCase))
            {
                int p = ControlNames.PlayerOf(logical.ToUpperInvariant());
                buttonsSoFar.TryGetValue(p, out int n);
                buttonsSoFar[p] = n + 1;
                color = ButtonColors[n % ButtonColors.Length];
            }
            var label = string.IsNullOrWhiteSpace(l.Label) ? null : l.Label.Trim();
            controls.Add(new ControlLight(logical.ToUpperInvariant(), Colors[color], color, label));
        }
        return new LightProfile { Controls = controls, Source = source, Customized = true };
    }

    /// <summary>
    /// Saves the lights as a template, and on the game when exactly one game matches: by the front end's platform and title
    /// when a platform is given (as for LaunchBox), else by title alone. A game with lights of the user's own is not changed.
    /// </summary>
    public static ExternalLightsResult Apply(GameDatabase db, FrontEndMessage m, ControlMap map, PanelLayout panel,
        IReadOnlyDictionary<string, string>? platformOverrides)
    {
        var source = string.IsNullOrWhiteSpace(m.Source) ? "Lights" : m.Source!.Trim();
        var title = (m.Title ?? "").Trim();
        if (title.Length == 0) title = Path.GetFileNameWithoutExtension(m.ApplicationPath ?? "") is { Length: > 0 } exe ? exe : "unnamed game";
        var profile = Build(m.Lights ?? Array.Empty<FrontEndLight>(), map, panel, source, out var notOnPanel);
        var template = TemplateName(source, title);
        db.SaveTemplate(new LightTemplate(template, profile, $"From {source} ({DateTime.Now:yyyy-MM-dd}): {profile.Controls.Count} control(s)"));
        string missing = notOnPanel.Count == 0 ? "" : $" Not on this panel: {string.Join(", ", notOnPanel)}.";
        if (profile.Controls.Count == 0)
            return new(template, null, null, $"{source}: none of the controls for '{title}' are on this panel.{missing}", notOnPanel);

        var matches = FindGames(db, m.Platform, title, m.ApplicationPath, platformOverrides);
        string keep = $"saved as template '{template}' — apply it to the game in the Games tab.";
        if (matches.Count == 0)
            return new(template, null, null, $"{source}: no game named '{title}'{(string.IsNullOrWhiteSpace(m.Platform) ? "" : $" on {m.Platform}")}; {keep}{missing}", notOnPanel);
        if (matches.Count > 1)
            return new(template, null, null, $"{source}: '{title}' is {matches.Count} games ({string.Join(", ", matches.Take(3).Select(x => x.Platform))}…); {keep}{missing}", notOnPanel);
        var (platform, game) = matches[0];
        if (db.IsCustomized(platform, game))
            return new(template, null, null, $"{source}: '{title}' ({platform}) already has lights of your own, left as they are; {keep}{missing}", notOnPanel);
        db.SaveUserLights(platform, game, profile);
        return new(template, platform, game, $"{source}: lights saved for '{title}' ({platform}/{game}), {profile.Controls.Count} control(s).{missing}", notOnPanel);
    }

    /// <summary>The LED-Next games a title (and maybe a front-end platform) names.</summary>
    public static List<(string Platform, string Game)> FindGames(GameDatabase db, string? platform, string title, string? applicationPath,
        IReadOnlyDictionary<string, string>? overrides)
    {
        if (!string.IsNullOrWhiteSpace(platform))
        {
            var found = db.FindFrontEndGame(null, platform, title, applicationPath, overrides);
            if (found is { } f && (f.How != "matched now" || db.GetGame(f.Platform, f.Game) is not null)) return new() { (f.Platform, f.Game) };
            return new();
        }
        return db.FindGamesByTitle(title);
    }
}
