using System.Text.Json;
using System.Text.Json.Serialization;

namespace LedNext.FrontEnd;

/// <summary>What a front end reports. One JSON object per line on the pipe.</summary>
public static class FrontEndEvents
{
    /// <summary>
    /// A game is highlighted in the front end (browsing). Without a game but with a platform: a platform is
    /// highlighted (BigBox's platform wheel); LED-Next shows that platform's default lights.
    /// </summary>
    public const string Select = "select";
    /// <summary>A game is starting.</summary>
    public const string Launch = "launch";
    /// <summary>The game that was running has exited.</summary>
    public const string Exit = "exit";
    /// <summary>The front end finished starting.</summary>
    public const string Started = "started";
    /// <summary>The front end is shutting down.</summary>
    public const string Closing = "closing";
    /// <summary>Bring the LED-Next window to the front (sent by a second LED-Next start).</summary>
    public const string Show = "show";
    /// <summary>The front end's screensaver started / stopped (LedNextCmd; logged, LED-Next has its own idle show).</summary>
    public const string ScreensaverStart = "screensaver-start";
    public const string ScreensaverStop = "screensaver-stop";
    /// <summary>
    /// The buttons a game uses, sent by UCR-Next's "new profile from a game's readme" (<see cref="FrontEndMessage.Lights"/>).
    /// LED-Next keeps them as a template and, when the title names one game without lights of the user's own, as that game's lights.
    /// </summary>
    public const string Lights = "lights";
}

/// <summary>One control a game uses, in a <see cref="FrontEndEvents.Lights"/> message.</summary>
/// <param name="Control">The panel control's id ("P1_B1"), as the sender's panel layout names it.</param>
/// <param name="Kind">"button", "stick", "start" or "coin": used when the id isn't on LED-Next's panel.</param>
/// <param name="Player">1-4 (0 = shared).</param>
/// <param name="Number">The button's number for the player (1 = first), for <paramref name="Kind"/> "button".</param>
/// <param name="Label">What it does in the game ("push"), shown and spoken by LED-Next.</param>
public sealed record FrontEndLight(string Control, string? Kind = null, int Player = 0, int Number = 0, string? Label = null);

/// <param name="Event">One of <see cref="FrontEndEvents"/>.</param>
/// <param name="Source">"LaunchBox", "BigBox", "LED-Next"…</param>
/// <param name="GameId">The front end's own game id (LaunchBox's GUID), the most reliable match.</param>
/// <param name="Platform">The front end's platform name ("Arcade", "Sega Genesis").</param>
/// <param name="ApplicationPath">The game's rom / launch path.</param>
/// <param name="SentAtMs">When the client was handed the message (Unix time, ms, UTC); for timing logs.</param>
public sealed record FrontEndMessage(
    string Event,
    string? Source = null,
    string? GameId = null,
    string? Title = null,
    string? Platform = null,
    string? ApplicationPath = null,
    long? SentAtMs = null,
    IReadOnlyList<FrontEndLight>? Lights = null)
{
    public bool HasGame => !string.IsNullOrWhiteSpace(GameId) || !string.IsNullOrWhiteSpace(Title);

    public bool HasPlatform => !string.IsNullOrWhiteSpace(Platform);

    public override string ToString() =>
        HasGame ? $"{Source ?? "?"} {Event}: {Title} ({Platform})"
        : HasPlatform ? $"{Source ?? "?"} {Event}: platform {Platform}"
        : $"{Source ?? "?"} {Event}";
}

public static class FrontEndProtocol
{
    /// <summary>Per user session (named pipes are local to the machine).</summary>
    public const string PipeName = "LedNext.FrontEnd";

    /// <summary>Longest line accepted; anything longer is not one of our messages.</summary>
    public const int MaxLineLength = 16 * 1024;

    /// <summary>
    /// Messages left while LED-Next wasn't running (one JSON message per *.json file): LED-Next handles and deletes
    /// them when it starts. %LOCALAPPDATA%\LED-Next\inbox, the same for every copy of LED-Next.
    /// </summary>
    public static string InboxFolder =>
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LED-Next", "inbox");

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>A single line (no newline inside: JSON escapes them).</summary>
    public static string Serialize(FrontEndMessage message) => JsonSerializer.Serialize(message, Json);

    /// <summary>The message, or null for an empty, too long or malformed line.</summary>
    public static FrontEndMessage? Parse(string? line)
    {
        if (string.IsNullOrWhiteSpace(line) || line.Length > MaxLineLength) return null;
        try
        {
            var m = JsonSerializer.Deserialize<FrontEndMessage>(line, Json);
            return m is { Event.Length: > 0 } ? m : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
