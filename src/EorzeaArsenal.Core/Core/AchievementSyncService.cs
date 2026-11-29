using System.Globalization;
using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Model;

namespace EorzeaArsenal.Core;

/// <summary>What asked for an achievement report. A later member outranks an earlier one when two coalesce.</summary>
public enum AchievementTrigger
{
    /// <summary>The periodic look: a new day, the list just loaded, a level-up, an achievement not sent yet.</summary>
    Look,

    /// <summary>The game's log said the character earned an achievement.</summary>
    Earned,

    /// <summary>
    /// A gear sync of the character just went through. The only trigger that sends again after a 404,
    /// because a gear sync is what creates the character on the server.
    /// </summary>
    AfterGearSync,
}

/// <summary>The classified outcome of an achievement report attempt.</summary>
public enum AchievementOutcome
{
    /// <summary>The report was taken.</summary>
    Sent,

    /// <summary>Nothing new: the day's report is done, no achievement or level changed.</summary>
    SkippedNothing,

    /// <summary>Something to send, but within five minutes of the previous report; the next look sends it.</summary>
    SkippedThrottled,

    /// <summary>The hourly limit is reached, here or on the server.</summary>
    SkippedBackoff,

    /// <summary>The key was refused (401/403); nothing is sent until another key is connected.</summary>
    Stopped,

    /// <summary>No API key stored.</summary>
    NotConnected,

    /// <summary>No character logged in, or nothing could be read.</summary>
    NotLoggedIn,

    /// <summary>The server does not know the character yet (404); waiting for a gear sync to create it.</summary>
    WaitingForGear,

    /// <summary>The server refused the report (400/422); not sent again for this character this session.</summary>
    Rejected,

    /// <summary>Any other failure (network, unexpected answer); a later look tries again.</summary>
    Failed,
}

/// <summary>The result of one achievement report attempt.</summary>
/// <param name="Outcome">The classified outcome.</param>
/// <param name="Result">On <see cref="AchievementOutcome.Sent"/>: what the server kept.</param>
/// <param name="Full">On <see cref="AchievementOutcome.Sent"/>: whether the game's full list went up.</param>
/// <param name="ErrorKind">On a server error: its kind.</param>
/// <param name="RequestId">The server's correlation id, if any; safe to log.</param>
public readonly record struct AchievementReport(
    AchievementOutcome Outcome,
    AchievementsResult? Result = null,
    bool Full = false,
    ApiErrorKind? ErrorKind = null,
    string? RequestId = null);

/// <summary>
/// Reports the character's earned achievements and job levels via <c>PUT /me/achievements</c> (server 1.5,
/// feature <c>achievements</c>). The server works out every consequence; this only reports.
/// </summary>
/// <remarks>
/// <para>
/// The game holds the full list only after the achievement window was opened. The plugin never asks the game
/// server for it, so the full list goes up once a day when the game has it, and the settings say that opening
/// the window once is enough. Without it, what the game holds anyway goes up: the last achievements it saw
/// earned, and every one earned while playing.
/// </para>
/// <para>
/// When: the first look of a day sends what is known with the levels; after that only what the server has
/// not taken from this machine yet (an achievement earned, the list just loaded) or a level-up, and never
/// more often than every <see cref="SendInterval"/>, so at most 12 calls an hour against the limit of 60.
/// An achievement seen earned carries its UTC day; the game knows no day for the others.
/// </para>
/// <para>
/// The answers follow the contract: a 404 waits for the next gear sync and sends once more after it, never
/// in a loop; a 429 waits for <c>Retry-After</c>; a 401 or 403 stops until another key is connected. A 200
/// with <c>unknown</c> above 0 sends everything again an hour later, until the server knows all of it.
/// </para>
/// <para>Single in-flight (P11): requests that arrive during a send coalesce into one more run.</para>
/// </remarks>
public sealed class AchievementSyncService : IDisposable
{
    private readonly IAchievementSource _source;
    private readonly IApiClient _api;
    private readonly ITokenStore _tokens;
    private readonly IClock _clock;
    private readonly Func<Dictionary<string, AchievementRecord>> _records;
    private readonly Action _persist;
    private readonly ILog _log;
    private readonly CharacterDirectory? _directory;

    private readonly Lock _gate = new();
    private readonly Dictionary<string, Dictionary<int, string>> _days = new(StringComparer.Ordinal);
    private readonly Dictionary<int, string> _earnedLive = [];
    private readonly Dictionary<string, HashSet<int>> _lastRecent = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<int>> _lastCompleted = new(StringComparer.Ordinal);
    private readonly HashSet<string> _awaitingGear = new(StringComparer.Ordinal);
    private readonly HashSet<string> _retriedAfterGear = new(StringComparer.Ordinal);
    private readonly HashSet<string> _gaveUp = new(StringComparer.Ordinal);
    private readonly HashSet<string> _rejected = new(StringComparer.Ordinal);
    private readonly Queue<DateTimeOffset> _sends = new();
    private DateTimeOffset _lastSendUtc = DateTimeOffset.MinValue;
    private DateTimeOffset _backoffUntilUtc = DateTimeOffset.MinValue;
    private string? _stoppedForKey;
    private bool _earnSignal;
    private bool _running;
    private AchievementTrigger? _queued;
    private readonly CancellationTokenSource _cts = new();

    /// <summary>Creates the service.</summary>
    /// <param name="source">Reads the game.</param>
    /// <param name="api">The API client.</param>
    /// <param name="tokens">Holds the API key.</param>
    /// <param name="clock">Time source (injectable for tests).</param>
    /// <param name="records">What this machine remembers per character (cid_hash), kept in the config.</param>
    /// <param name="persist">Saves the records.</param>
    /// <param name="log">Diagnostics sink.</param>
    /// <param name="directory">Optional registry that learns the character's server id from the answer.</param>
    public AchievementSyncService(
        IAchievementSource source,
        IApiClient api,
        ITokenStore tokens,
        IClock clock,
        Func<Dictionary<string, AchievementRecord>> records,
        Action persist,
        ILog? log = null,
        CharacterDirectory? directory = null)
    {
        _source = source;
        _api = api;
        _tokens = tokens;
        _clock = clock;
        _records = records;
        _persist = persist;
        _log = log ?? NullLog.Instance;
        _directory = directory;
    }

    /// <summary>Raised after each attempt made through <see cref="Request"/> (on a background thread).</summary>
    public event Action<AchievementReport>? Completed;

    /// <summary>The least time between two reports (default five minutes, as the contract asks).</summary>
    public TimeSpan SendInterval { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>How long a 429 without <c>Retry-After</c> holds every report (default one hour).</summary>
    public TimeSpan RateLimitWait { get; set; } = TimeSpan.FromHours(1);

    /// <summary>
    /// How long after an answer with unknown ids everything sent goes again (default one hour): the server
    /// counts ids of a patch it has not read yet as unknown and keeps nothing of them.
    /// </summary>
    public TimeSpan UnknownRetryInterval { get; set; } = TimeSpan.FromHours(1);

    /// <summary>
    /// Asks for an attempt. Returns at once; the game is read and the report sent in the background.
    /// </summary>
    /// <param name="trigger">What asked.</param>
    public void Request(AchievementTrigger trigger)
    {
        lock (_gate)
        {
            if (_running)
            {
                if (_queued is null || trigger > _queued)
                {
                    _queued = trigger;
                }

                return;
            }

            _running = true;
        }

        _ = Task.Run(() => RunAsync(trigger));
    }

    /// <summary>
    /// The game's log said the logged-in character earned an achievement. It is kept with today's UTC day for
    /// the next report; <see cref="Request"/> is still the caller's to make.
    /// </summary>
    /// <param name="achievementId">The achievement, when the log line named it; 0 when it did not.</param>
    public void NoteEarned(int achievementId)
    {
        lock (_gate)
        {
            _earnSignal = true;
            if (achievementId > 0)
            {
                _earnedLive[achievementId] = Today();
            }
        }
    }

    /// <summary>
    /// A new game session: forgets what was seen this session and gives a character the server did not know
    /// another chance. A 429 wait, a refused key and the records are kept.
    /// </summary>
    public void StartSession()
    {
        lock (_gate)
        {
            _lastRecent.Clear();
            _lastCompleted.Clear();
            _earnedLive.Clear();
            _earnSignal = false;
            _awaitingGear.Clear();
            _retriedAfterGear.Clear();
            _gaveUp.Clear();
            _rejected.Clear();
        }
    }

    /// <summary>
    /// Forgets what this machine remembers, never anything on the server. Called when another key is connected
    /// (a new pairing), so every character reports everything again, as the contract asks after pairing.
    /// </summary>
    public void ForgetLocalState()
    {
        StartSession();
        lock (_gate)
        {
            _days.Clear();
        }

        _records().Clear();
        _persist();
    }

    /// <summary>Whether the full list has never gone up for the character: the settings then ask to open the window once.</summary>
    /// <param name="cidHash">The character.</param>
    /// <returns><see langword="true"/> until a report carried the game's full list.</returns>
    public bool NeedsWindow(string cidHash) =>
        !_records().TryGetValue(cidHash, out var record) || record.FullDay.Length == 0;

    /// <summary>
    /// One attempt, awaited. <see cref="Request"/> is the entry point for the plugin; this one is for tests
    /// and must not run twice at the same time.
    /// </summary>
    /// <param name="trigger">What asked.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome.</returns>
    public async Task<AchievementReport> SyncAsync(AchievementTrigger trigger, CancellationToken ct)
    {
        var key = _tokens.ApiKey;
        if (string.IsNullOrEmpty(key))
        {
            return new AchievementReport(AchievementOutcome.NotConnected);
        }

        lock (_gate)
        {
            if (_stoppedForKey is not null)
            {
                if (string.Equals(_stoppedForKey, key, StringComparison.Ordinal))
                {
                    return new AchievementReport(AchievementOutcome.Stopped);
                }

                _stoppedForKey = null; // another key is connected: start again
            }
        }

        if (_clock.UtcNow < _backoffUntilUtc)
        {
            return new AchievementReport(AchievementOutcome.SkippedBackoff);
        }

        if (!_source.IsAvailable)
        {
            return new AchievementReport(AchievementOutcome.NotLoggedIn);
        }

        AchievementSnapshot? snapshot;
        try
        {
            snapshot = await _source.ReadAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _log.Error($"Achievement read failed: {ex.GetType().Name}.");
            return new AchievementReport(AchievementOutcome.NotLoggedIn);
        }

        if (snapshot is null || string.IsNullOrEmpty(snapshot.Character.CidHash))
        {
            return new AchievementReport(AchievementOutcome.NotLoggedIn);
        }

        var cid = snapshot.Character.CidHash;
        var now = _clock.UtcNow;
        var today = Today();
        Plan plan;

        lock (_gate)
        {
            if (_gaveUp.Contains(cid) || _rejected.Contains(cid))
            {
                return new AchievementReport(_rejected.Contains(cid) ? AchievementOutcome.Rejected : AchievementOutcome.WaitingForGear);
            }

            var retry = false;
            if (_awaitingGear.Contains(cid))
            {
                if (trigger != AchievementTrigger.AfterGearSync)
                {
                    return new AchievementReport(AchievementOutcome.WaitingForGear);
                }

                // The gear sync the 404 asked for has happened: this is the one more send.
                _awaitingGear.Remove(cid);
                _retriedAfterGear.Add(cid);
                retry = true;
            }

            var record = _records().TryGetValue(cid, out var held) ? held : new AchievementRecord();
            var sent = record.Sent.ToHashSet();
            var days = NoteDays(cid, snapshot, sent, today);

            var known = new SortedSet<int>(snapshot.Recent.Where(id => id > 0));
            if (snapshot.ListLoaded)
            {
                known.UnionWith(snapshot.Completed.Where(id => id > 0));
            }

            known.UnionWith(days.Keys);

            // The server did not know some of what it took (its game data behind a patch): everything sent goes
            // again an hour later, until it knows all of it.
            var again = record.Sent.Count > 0 && UnknownRetryDue(record, now);
            if (again)
            {
                known.UnionWith(record.Sent);
            }

            var levels = CleanLevels(snapshot.Levels);
            var levelsPrint = LevelsPrint(levels);
            var full = snapshot.ListLoaded && known.Count > 0 && (again || !string.Equals(record.FullDay, today, StringComparison.Ordinal));
            var daily = !string.Equals(record.Day, today, StringComparison.Ordinal);
            var levelsChanged = levels.Count > 0 && !string.Equals(record.Levels, levelsPrint, StringComparison.Ordinal);
            List<int> ids = full || daily || again ? [.. known] : [.. known.Where(id => !sent.Contains(id))];

            if (ids.Count == 0 && levels.Count == 0)
            {
                return new AchievementReport(AchievementOutcome.SkippedNothing);
            }

            if (ids.Count == 0 && !daily && !levelsChanged)
            {
                return new AchievementReport(AchievementOutcome.SkippedNothing);
            }

            if (!retry && now - _lastSendUtc < SendInterval)
            {
                return new AchievementReport(AchievementOutcome.SkippedThrottled);
            }

            while (_sends.Count > 0 && now - _sends.Peek() >= TimeSpan.FromHours(1))
            {
                _sends.Dequeue();
            }

            if (_sends.Count >= AchievementProtocol.MaxCallsPerHour)
            {
                _backoffUntilUtc = _sends.Peek() + TimeSpan.FromHours(1);
                return new AchievementReport(AchievementOutcome.SkippedBackoff);
            }

            _sends.Enqueue(now);
            _lastSendUtc = now;

            var entries = ids
                .Take(AchievementProtocol.MaxPerCall)
                .Select(id => new AchievementEntry(id, days.TryGetValue(id, out var day) ? day : null))
                .ToList();
            plan = new Plan(entries, levels, levelsPrint, full && entries.Count == ids.Count, today, daily, again, now);
        }

        var request = new AchievementsRequest
        {
            Character = snapshot.Character,
            Achievements = plan.Entries,
            Levels = plan.Levels.Count > 0 ? plan.Levels : null,
        };
        var result = await _api.PutAchievementsAsync(key, request, ct).ConfigureAwait(false);
        return Handle(result, cid, key, trigger, plan);
    }

    /// <summary>
    /// Days for what was earned while playing: the log line's id, or with a log line an id new among the last
    /// five, or an id new in the loaded list since the previous look. Remembers this look for the next one.
    /// </summary>
    private Dictionary<int, string> NoteDays(string cid, AchievementSnapshot snapshot, HashSet<int> sent, string today)
    {
        if (!_days.TryGetValue(cid, out var days))
        {
            days = [];
            _days[cid] = days;
        }

        foreach (var (id, day) in _earnedLive)
        {
            if (!sent.Contains(id))
            {
                days.TryAdd(id, day);
            }
        }

        _earnedLive.Clear();

        if (_earnSignal && _lastRecent.TryGetValue(cid, out var recentBefore))
        {
            foreach (var id in snapshot.Recent.Where(id => id > 0 && !recentBefore.Contains(id) && !sent.Contains(id)))
            {
                days.TryAdd(id, today);
            }
        }

        if (snapshot.ListLoaded && _lastCompleted.TryGetValue(cid, out var completedBefore))
        {
            foreach (var id in snapshot.Completed.Where(id => id > 0 && !completedBefore.Contains(id) && !sent.Contains(id)))
            {
                days.TryAdd(id, today);
            }
        }

        _earnSignal = false;
        _lastRecent[cid] = [.. snapshot.Recent];
        if (snapshot.ListLoaded)
        {
            _lastCompleted[cid] = [.. snapshot.Completed];
        }

        return days;
    }

    private AchievementReport Handle(ApiResult<AchievementsResponse> result, string cid, string key, AchievementTrigger trigger, Plan plan)
    {
        if (result.IsSuccess)
        {
            var data = result.Value?.Data;
            lock (_gate)
            {
                var records = _records();
                var record = records.TryGetValue(cid, out var held) ? held : new AchievementRecord();
                record.Sent = [.. record.Sent.Union(plan.Entries.Select(e => e.Id)).Order()];
                record.Day = plan.Today;
                if (plan.Full)
                {
                    record.FullDay = plan.Today;
                }

                if (plan.Levels.Count > 0)
                {
                    record.Levels = plan.LevelsPrint;
                }

                // Ids the server does not know yet: everything goes again an hour after this report.
                record.UnknownAt = (data?.Unknown ?? 0) > 0
                    ? plan.SentAt.ToString("o", CultureInfo.InvariantCulture)
                    : string.Empty;

                records[cid] = record;

                // A day stays while the server may not have kept the id, so the hour's retry carries it too.
                if ((data?.Unknown ?? 0) == 0 && _days.TryGetValue(cid, out var days))
                {
                    foreach (var entry in plan.Entries)
                    {
                        days.Remove(entry.Id);
                    }
                }

                _retriedAfterGear.Remove(cid);
            }

            _persist();
            _directory?.Record(cid, data?.CharacterId);
            var what = (plan.Full ? "the full list" : plan.Daily ? "the day's report" : plan.Again ? "everything sent" : "the changes") +
                (plan.Again ? " again for ids the server did not know" : string.Empty);
            var dated = plan.Entries.Count(e => e.Day is not null);
            _log.Info($"Achievement report: {what}, {plan.Entries.Count} sent ({dated} with a day), {plan.Levels.Count} level(s); " +
                $"the server holds {data?.Achievements ?? 0}, {data?.New ?? 0} new, {data?.Unknown ?? 0} unknown, " +
                $"took {data?.Levels ?? 0} level(s), {data?.RelicStages ?? 0} relic stage(s) ({trigger}).");
            return new AchievementReport(AchievementOutcome.Sent, data, plan.Full);
        }

        var error = result.Error!;
        var tail = error.RequestId is null ? string.Empty : $", request_id {error.RequestId}";
        switch (error.Kind)
        {
            case ApiErrorKind.Unauthorized or ApiErrorKind.Forbidden:
                lock (_gate)
                {
                    _stoppedForKey = key;
                }

                _log.Warning($"Achievement report stopped: {error.StatusCode} until another key is connected{tail}.");
                return new AchievementReport(AchievementOutcome.Stopped, ErrorKind: error.Kind, RequestId: error.RequestId);

            case ApiErrorKind.NotFound:
                bool gaveUp;
                lock (_gate)
                {
                    gaveUp = _retriedAfterGear.Remove(cid);
                    if (gaveUp)
                    {
                        _gaveUp.Add(cid);
                    }
                    else
                    {
                        _awaitingGear.Add(cid);
                    }
                }

                _log.Info(gaveUp
                    ? $"Achievement report: the server still does not know the character after a gear sync; not trying again this session{tail}."
                    : $"Achievement report: the server does not know the character yet; sending once more after the next gear sync{tail}.");
                return new AchievementReport(AchievementOutcome.WaitingForGear, ErrorKind: error.Kind, RequestId: error.RequestId);

            case ApiErrorKind.RateLimited:
                var wait = error.RetryAfter is { } retry && retry > TimeSpan.Zero ? retry : RateLimitWait;
                lock (_gate)
                {
                    _backoffUntilUtc = _clock.UtcNow + wait;
                }

                _log.Info($"Achievement report: limit reached, waiting {wait.TotalMinutes:0} min{tail}.");
                return new AchievementReport(AchievementOutcome.SkippedBackoff, ErrorKind: error.Kind, RequestId: error.RequestId);

            case ApiErrorKind.BadRequest or ApiErrorKind.Validation:
                lock (_gate)
                {
                    _rejected.Add(cid);
                }

                _log.Warning($"Achievement report refused: {error.StatusCode}; not sent again for this character this session{tail}.");
                return new AchievementReport(AchievementOutcome.Rejected, ErrorKind: error.Kind, RequestId: error.RequestId);

            default:
                _log.Info($"Achievement report failed: {error.Kind}{tail}.");
                return new AchievementReport(AchievementOutcome.Failed, ErrorKind: error.Kind, RequestId: error.RequestId);
        }
    }

    /// <summary>Only three-letter jobs in plain letters (the English abbreviations) within the server's range, upper case.</summary>
    private static SortedDictionary<string, int> CleanLevels(IReadOnlyDictionary<string, int> levels)
    {
        var clean = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var (job, level) in levels)
        {
            if (job is { Length: 3 } && job.All(char.IsAsciiLetter) && level is >= AchievementProtocol.MinLevel and <= AchievementProtocol.MaxLevel)
            {
                clean[job.ToUpperInvariant()] = level;
            }
        }

        return clean;
    }

    private static string LevelsPrint(SortedDictionary<string, int> levels) =>
        string.Join(',', levels.Select(pair => $"{pair.Key}:{pair.Value.ToString(CultureInfo.InvariantCulture)}"));

    private string Today() => _clock.UtcNow.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private async Task RunAsync(AchievementTrigger trigger)
    {
        var token = _cts.Token; // captured once: stays cancelled after Dispose
        while (true)
        {
            AchievementReport? report;
            try
            {
                report = await SyncAsync(trigger, token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                report = null;
            }
            catch (Exception ex)
            {
                // P2: never let an exception escape a background task.
                _log.Error($"Unexpected achievement report error: {ex.GetType().Name}.");
                report = new AchievementReport(AchievementOutcome.Failed, ErrorKind: ApiErrorKind.Unexpected);
            }

            if (report is { } done)
            {
                try
                {
                    Completed?.Invoke(done);
                }
                catch (Exception ex)
                {
                    _log.Error($"Achievement report handler failed: {ex.GetType().Name}.");
                }
            }

            lock (_gate)
            {
                if (_queued is not { } next || token.IsCancellationRequested)
                {
                    _queued = null;
                    _running = false;
                    return;
                }

                trigger = next;
                _queued = null;
            }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _cts.Cancel();
        _cts.Dispose();
    }

    /// <summary>
    /// Whether everything sent goes again: an hour after a report the server answered with unknown ids, and once
    /// for a record from before this was kept (<see cref="AchievementRecord.UnknownAt"/> <see langword="null"/>).
    /// </summary>
    private bool UnknownRetryDue(AchievementRecord record, DateTimeOffset now) =>
        record.UnknownAt switch
        {
            null => true,
            "" => false,
            var at => !DateTimeOffset.TryParse(at, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var when) ||
                now - when >= UnknownRetryInterval,
        };

    private sealed record Plan(
        List<AchievementEntry> Entries,
        SortedDictionary<string, int> Levels,
        string LevelsPrint,
        bool Full,
        string Today,
        bool Daily,
        bool Again,
        DateTimeOffset SentAt);
}
