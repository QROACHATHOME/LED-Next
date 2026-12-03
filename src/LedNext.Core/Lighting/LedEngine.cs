using System.Diagnostics;

namespace LedNext.Core.Lighting;

/// <summary>
/// Renders the current <see cref="ILightSource"/> on a background thread and pushes pin values
/// to the boards. All hardware access happens here, under <see cref="_outputLock"/>.
/// </summary>
public sealed class LedEngine : IDisposable
{
    private static readonly TimeSpan FaultRetryInterval = TimeSpan.FromSeconds(5);

    private readonly object _outputLock = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly Dictionary<string, byte[]> _lastWritten = new();
    private readonly Dictionary<string, TimeSpan> _faultedUntil = new();
    private readonly Dictionary<string, long> _retried = new();
    private readonly AutoResetEvent _wake = new(false);

    private volatile PanelSnapshot _snapshot;
    private volatile ILightSource _source = new AllOff();
    private ILedBoardProvider? _provider;
    private List<ILedBoard> _boards = new();
    private Thread? _thread;
    private volatile bool _running;
    private string? _lastSourceError;
    private ILightSource? _timedSource;   // the source set last, until its first frame reaches the boards
    private TimeSpan _timedSourceSetAt;

    public LedEngine(CabinetConfig config) => _snapshot = PanelSnapshot.From(config);

    /// <summary>Raised on the engine thread after every frame.</summary>
    public event Action<FrameSnapshot>? FrameRendered;

    /// <summary>
    /// Raised on the engine thread once per new source, when its first frame has been written to the boards:
    /// the source, the time from setting it to the write finishing, and how long the write itself took.
    /// </summary>
    public event Action<ILightSource, TimeSpan, TimeSpan>? SourceShown;

    public PanelSnapshot Snapshot => _snapshot;

    public ILightSource Source
    {
        get => _source;
        set
        {
            var source = value ?? new AllOff();
            _timedSourceSetAt = _clock.Elapsed;
            _source = source;
            _timedSource = source; // after _source: a frame that sees it renders this source or a newer one
            _lastSourceError = null;
            AppLog.Info($"Light source: {source.Name}");
            _wake.Set(); // render it now instead of at the next frame tick
        }
    }

    /// <summary>
    /// Drawn on top of <see cref="Source"/> every frame, or null (the speaking buttons' blink). Setting it doesn't
    /// change the source, so <see cref="SourceShown"/> and the lamp lifecycle don't see it.
    /// </summary>
    public ILightSource? Highlight
    {
        get => _highlight;
        set { _highlight = value; _wake.Set(); }
    }
    private volatile ILightSource? _highlight;

    public IReadOnlyList<ILedBoard> Boards
    {
        get { lock (_outputLock) return _boards.ToArray(); }
    }

    /// <summary>Renders the next frame now (a live source such as an emulator's lamps changed).</summary>
    public void Refresh() => _wake.Set();

    public void ApplyConfig(CabinetConfig config) => _snapshot = PanelSnapshot.From(config);

    /// <summary>How many joystick restrictors (ServoStiks) the current provider found.</summary>
    public int JoystickRestrictorCount
    {
        get { lock (_outputLock) return (_provider as Joysticks.IJoystickRestrictorSource)?.Restrictors.Count ?? 0; }
    }

    /// <summary>
    /// Switches every joystick restrictor (ServoStik) to 4 or 8 ways, under the output lock like every other hardware
    /// call. Never throws. Returns what happened, for the log.
    /// </summary>
    public string SetJoystickWays(int ways)
    {
        lock (_outputLock)
        {
            var restrictors = (_provider as Joysticks.IJoystickRestrictorSource)?.Restrictors ?? [];
            if (restrictors.Count == 0) return "no ServoStik found";
            var results = new List<string>();
            foreach (var r in restrictors)
            {
                try { results.Add(r.SetWays(ways) ? $"{r.Name} done" : $"{r.Name} refused it"); }
                catch (Exception ex) { results.Add($"{r.Name} failed: {ex.Message}"); }
            }
            return string.Join("; ", results);
        }
    }

    /// <summary>
    /// Blacks out and releases the current boards, then discovers boards from <paramref name="provider"/>.
    /// Runs under the output lock so it never overlaps a write.
    /// </summary>
    public IReadOnlyList<ILedBoard> ReplaceProvider(ILedBoardProvider? provider)
    {
        lock (_outputLock)
        {
            BlackoutLocked();
            foreach (var b in _boards) SafeDispose(b);
            SafeDispose(_provider);
            _boards = new();
            _lastWritten.Clear();
            _faultedUntil.Clear();
            _provider = provider;

            if (provider is not null)
            {
                try
                {
                    _boards = provider.Discover().ToList();
                }
                catch (Exception ex)
                {
                    AppLog.Error($"{provider.Name}: discovery failed", ex);
                }
                AppLog.Info($"{provider.Name}: {_boards.Count} board(s): {string.Join(", ", _boards.Select(b => b.Key))}");
            }
            return _boards.ToArray();
        }
    }

    public void Start()
    {
        if (_running) return;
        _running = true;
        _thread = new Thread(Loop) { IsBackground = true, Name = "LED-Next output", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }

    public void Stop()
    {
        if (!_running) return;
        _running = false;
        _wake.Set();
        _thread?.Join(TimeSpan.FromSeconds(2));
        _thread = null;
        lock (_outputLock) BlackoutLocked();
    }

    public void Dispose()
    {
        Stop();
        ReplaceProvider(null);
    }

    /// <summary>Renders one frame without touching hardware. Public for tests.</summary>
    public FrameSnapshot RenderFrame(TimeSpan time)
    {
        var snapshot = _snapshot;
        var source = _source;
        var ctx = new RenderContext(snapshot, time);

        try
        {
            source.Render(ctx);
        }
        catch (Exception ex)
        {
            // Log once per source, then show nothing rather than crash the output thread.
            if (_lastSourceError != source.Name)
            {
                _lastSourceError = source.Name;
                AppLog.Error($"Light source '{source.Name}' failed", ex);
            }
            ctx = new RenderContext(snapshot, time);
        }
        if (_highlight is { } top)
        {
            try { top.Render(ctx); }
            catch (Exception ex)
            {
                if (_lastSourceError != top.Name) { _lastSourceError = top.Name; AppLog.Error($"Light layer '{top.Name}' failed", ex); }
            }
        }

        var pins = new Dictionary<string, byte[]>();
        foreach (var board in snapshot.Boards) pins[board.Key] = new byte[board.PinCount];

        foreach (var (buttonId, color) in ctx.Colors)
        {
            if (!snapshot.Targets.TryGetValue(buttonId, out var targets)) continue;
            foreach (var t in targets)
            {
                if (pins.TryGetValue(t.BoardKey, out var buf) && t.Pin >= 1 && t.Pin <= buf.Length)
                    buf[t.Pin - 1] = Correct(color[t.Channel], snapshot.Brightness, snapshot.Gamma);
            }
        }

        foreach (var ((boardKey, pin), value) in ctx.RawPins)
        {
            if (pins.TryGetValue(boardKey, out var buf) && pin >= 1 && pin <= buf.Length)
                buf[pin - 1] = value;
        }

        // Button colours are read back from the pins, so the preview shows exactly what the
        // hardware gets — including raw pin tests landing on a wired button.
        var buttonColors = new Dictionary<string, Rgb>(snapshot.Buttons.Count);
        foreach (var b in snapshot.Buttons)
        {
            byte r = 0, g = 0, bl = 0;
            if (snapshot.Targets.TryGetValue(b.Id, out var targets))
            {
                foreach (var t in targets)
                {
                    if (!pins.TryGetValue(t.BoardKey, out var buf) || t.Pin < 1 || t.Pin > buf.Length) continue;
                    var v = buf[t.Pin - 1];
                    switch (t.Channel)
                    {
                        case ColorChannel.R: r = v; break;
                        case ColorChannel.G: g = v; break;
                        default: bl = v; break;
                    }
                }
            }
            buttonColors[b.Id] = new Rgb(r, g, bl);
        }

        return new FrameSnapshot(time, source.Name, ctx.Status, buttonColors, pins);
    }

    public static byte Correct(byte value, double brightness, double gamma)
    {
        if (value == 0) return 0;
        double v = value / 255.0;
        if (Math.Abs(gamma - 1) > 0.001) v = Math.Pow(v, gamma);
        return (byte)Math.Round(Math.Clamp(v * brightness, 0, 1) * 255);
    }

    private void Loop()
    {
        AppLog.Info("Output thread started.");
        while (_running)
        {
            var started = _clock.Elapsed;
            var timed = _timedSource;
            try
            {
                var frame = RenderFrame(started);
                var writeStart = _clock.Elapsed;
                lock (_outputLock) WriteLocked(frame, started);
                var written = _clock.Elapsed;
                if (timed is not null && ReferenceEquals(timed, _source) &&
                    ReferenceEquals(Interlocked.CompareExchange(ref _timedSource, null, timed), timed))
                {
                    try { SourceShown?.Invoke(timed, written - _timedSourceSetAt, written - writeStart); }
                    catch (Exception ex) { AppLog.Error("SourceShown handler failed", ex); }
                }
                FrameRendered?.Invoke(frame);
            }
            catch (Exception ex)
            {
                AppLog.Error("Output loop error", ex);
            }

            var period = TimeSpan.FromSeconds(1.0 / _snapshot.RefreshHz);
            var remaining = period - (_clock.Elapsed - started);
            if (remaining > TimeSpan.Zero) _wake.WaitOne(remaining); // a new source wakes it early
        }
        AppLog.Info("Output thread stopped.");
    }

    private void WriteLocked(FrameSnapshot frame, TimeSpan now)
    {
        foreach (var board in _boards)
        {
            if (_faultedUntil.TryGetValue(board.Key, out var until) && now < until) continue;

            var data = new byte[board.PinCount];
            if (frame.BoardPins.TryGetValue(board.Key, out var src))
                Array.Copy(src, data, Math.Min(src.Length, data.Length));

            if (_lastWritten.TryGetValue(board.Key, out var last) && last.AsSpan().SequenceEqual(data)) continue;

            try
            {
                WriteWithRetries(board, data);
                _lastWritten[board.Key] = data;
                if (_faultedUntil.Remove(board.Key)) AppLog.Info($"{board.Key}: writes working again.");
            }
            catch (Exception ex)
            {
                _faultedUntil[board.Key] = now + FaultRetryInterval;
                _lastWritten.Remove(board.Key);
                AppLog.Error($"{board.Key}: write failed; retrying in {FaultRetryInterval.TotalSeconds:0}s", ex);
            }
        }
    }

    /// <summary>Waits before each retry of a refused write; a board still refusing after them is paused.</summary>
    internal static readonly TimeSpan[] RetryDelays = [TimeSpan.Zero, TimeSpan.FromMilliseconds(20), TimeSpan.FromMilliseconds(100)];

    /// <summary>
    /// A PacLED64 now and then refuses a write during long animations (about 1 in 400 on the cabinet's board #2),
    /// sometimes twice in a row. Retry a few times, briefly, before <see cref="WriteLocked"/> pauses the board.
    /// </summary>
    private void WriteWithRetries(ILedBoard board, byte[] data)
    {
        Exception? first = null;
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                board.Write(data);
                break;
            }
            catch (Exception ex)
            {
                first ??= ex;
                if (attempt >= RetryDelays.Length) throw;
                if (RetryDelays[attempt] > TimeSpan.Zero) Thread.Sleep(RetryDelays[attempt]);
            }
        }
        if (first is null) return;
        long n = _retried[board.Key] = _retried.GetValueOrDefault(board.Key) + 1;
        if (n == 1 || n % 100 == 0) AppLog.Warn($"{board.Key}: a write failed and worked when retried ({n} so far): {first.Message}");
    }

    private void BlackoutLocked()
    {
        foreach (var board in _boards)
        {
            try { board.Write(new byte[board.PinCount]); }
            catch (Exception ex) { AppLog.Error($"{board.Key}: blackout failed", ex); }
        }
        _lastWritten.Clear();
    }

    private static void SafeDispose(IDisposable? d)
    {
        try { d?.Dispose(); }
        catch (Exception ex) { AppLog.Error("Dispose failed", ex); }
    }
}
