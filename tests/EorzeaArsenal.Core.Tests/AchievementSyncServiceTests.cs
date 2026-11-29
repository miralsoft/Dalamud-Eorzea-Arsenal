using System.Text.Json;
using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Core;
using EorzeaArsenal.Gear;
using EorzeaArsenal.Model;
using EorzeaArsenal.Serialization;
using EorzeaArsenal.Tests.TestSupport;
using Xunit;

namespace EorzeaArsenal.Tests;

/// <summary>The achievement report of server 1.5, held to <c>contract-achievements.md</c>.</summary>
public sealed class AchievementSyncServiceTests
{
    private const string Key = "ea_test_key";

    private readonly FakeApiClient _api = new();
    private readonly InMemoryTokenStore _tokens = new();
    private readonly TestClock _clock = new() { UtcNow = new DateTimeOffset(2026, 11, 28, 20, 0, 0, TimeSpan.Zero) };
    private readonly FakeAchievementSource _source = new();
    private readonly Dictionary<string, AchievementRecord> _records = new(StringComparer.Ordinal);
    private int _saves;

    public AchievementSyncServiceTests() => _tokens.SetApiKey(Key);

    private AchievementSyncService Service() => new(_source, _api, _tokens, _clock, () => _records, () => _saves++);

    private static ApiResult<AchievementsResponse> Fail(ApiErrorKind kind, int status, TimeSpan? retryAfter = null) =>
        ApiResult<AchievementsResponse>.Fail(new ApiError { Kind = kind, StatusCode = status, Message = "x", RetryAfter = retryAfter });

    private void Later(int minutes = 6) => _clock.Advance(TimeSpan.FromMinutes(minutes));

    [Fact]
    public async Task The_body_speaks_the_contract()
    {
        _source.Recent = [2214];
        _source.Levels = new Dictionary<string, int> { ["PLD"] = 100, ["WHM"] = 92 };
        using var service = Service();
        await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);

        service.NoteEarned(2300);
        Later();
        await service.SyncAsync(AchievementTrigger.Earned, CancellationToken.None);

        using var first = JsonDocument.Parse(JsonSerializer.Serialize(_api.AchievementPushes[0], EorzeaJson.Options));
        Assert.Equal(TestData.ExampleHash, first.RootElement.GetProperty("character").GetProperty("cid_hash").GetString());
        Assert.Equal(2214, first.RootElement.GetProperty("achievements")[0].GetInt32());
        Assert.Equal(100, first.RootElement.GetProperty("levels").GetProperty("PLD").GetInt32());

        using var second = JsonDocument.Parse(JsonSerializer.Serialize(_api.AchievementPushes[1], EorzeaJson.Options));
        var earned = Assert.Single(second.RootElement.GetProperty("achievements").EnumerateArray());
        Assert.Equal(2300, earned.GetProperty("id").GetInt32());
        Assert.Equal("2026-11-28", earned.GetProperty("day").GetString());
    }

    [Fact]
    public void An_entry_reads_as_a_number_and_as_an_object()
    {
        var entries = JsonSerializer.Deserialize<List<AchievementEntry>>("[2214, { \"id\": 2300, \"day\": \"2026-11-28\" }]", EorzeaJson.Options)!;

        Assert.Equal([new AchievementEntry(2214), new AchievementEntry(2300, "2026-11-28")], entries);
    }

    [Fact]
    public void The_answer_is_read_from_data()
    {
        var response = JsonSerializer.Deserialize<AchievementsResponse>(
            "{\"data\":{\"character_id\":\"1234\",\"achievements\":812,\"new\":3,\"unknown\":1,\"levels\":2,\"relic_stages\":1,\"later\":true}}",
            EorzeaJson.Options)!;

        Assert.Equal("1234", response.Data!.CharacterId);
        Assert.Equal(812, response.Data.Achievements);
        Assert.Equal(1, response.Data.Unknown);
        Assert.Equal(1, response.Data.RelicStages);
    }

    [Fact]
    public async Task Without_the_list_the_day_sends_what_the_game_holds_and_the_settings_keep_asking()
    {
        _source.Recent = [2214, 2215];
        _source.Levels = new Dictionary<string, int> { ["PLD"] = 100 };
        using var service = Service();

        var report = await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);

        Assert.Equal(AchievementOutcome.Sent, report.Outcome);
        Assert.False(report.Full);
        Assert.Equal([2214, 2215], _api.AchievementPushes[0].Achievements.Select(e => e.Id));
        Assert.All(_api.AchievementPushes[0].Achievements, e => Assert.Null(e.Day));
        Assert.True(service.NeedsWindow(TestData.ExampleHash));
        Assert.Equal("2026-11-28", _records[TestData.ExampleHash].Day);
        Assert.Equal(1, _saves);
    }

    [Fact]
    public async Task The_list_loaded_later_goes_up_in_full_without_days_and_ends_the_hint()
    {
        _source.Recent = [2214];
        using var service = Service();
        await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);

        _source.Loaded = true;
        _source.Completed = [1, 2, 3, 2214];
        Later();
        var report = await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);

        Assert.True(report.Full);
        Assert.Equal([1, 2, 3, 2214], _api.AchievementPushes[1].Achievements.Select(e => e.Id));
        Assert.All(_api.AchievementPushes[1].Achievements, e => Assert.Null(e.Day));
        Assert.False(service.NeedsWindow(TestData.ExampleHash));
        Assert.Equal("2026-11-28", _records[TestData.ExampleHash].FullDay);
    }

    [Fact]
    public async Task Nothing_new_sends_nothing()
    {
        _source.Loaded = true;
        _source.Completed = [1, 2];
        _source.Levels = new Dictionary<string, int> { ["PLD"] = 100 };
        using var service = Service();
        await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);

        Later();
        var again = await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);

        Assert.Equal(AchievementOutcome.SkippedNothing, again.Outcome);
        Assert.Single(_api.AchievementPushes);
    }

    [Fact]
    public async Task One_earned_in_the_loaded_list_goes_up_alone_with_its_day()
    {
        _source.Loaded = true;
        _source.Completed = [1, 2];
        using var service = Service();
        await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);

        _source.Completed = [1, 2, 7];
        Later();
        await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);

        Assert.Equal([new AchievementEntry(7, "2026-11-28")], _api.AchievementPushes[1].Achievements);
    }

    [Fact]
    public async Task One_new_among_the_last_five_has_a_day_only_after_the_log_line()
    {
        _source.Recent = [10];
        using var service = Service();
        await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);

        _source.Recent = [11, 10];
        service.NoteEarned(0); // the log line, without an id
        Later();
        await service.SyncAsync(AchievementTrigger.Earned, CancellationToken.None);

        _source.Recent = [12, 11, 10]; // no log line: no day, but sent all the same
        Later();
        await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);

        Assert.Equal([new AchievementEntry(11, "2026-11-28")], _api.AchievementPushes[1].Achievements);
        Assert.Equal([new AchievementEntry(12)], _api.AchievementPushes[2].Achievements);
    }

    [Fact]
    public async Task A_level_up_goes_up_without_achievements()
    {
        _source.Recent = [10];
        _source.Levels = new Dictionary<string, int> { ["PLD"] = 99 };
        using var service = Service();
        await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);

        _source.Levels = new Dictionary<string, int> { ["PLD"] = 100 };
        Later();
        var report = await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);

        Assert.Equal(AchievementOutcome.Sent, report.Outcome);
        Assert.Empty(_api.AchievementPushes[1].Achievements);
        Assert.Equal(100, _api.AchievementPushes[1].Levels!["PLD"]);
    }

    [Fact]
    public async Task Levels_the_server_does_not_take_are_left_out()
    {
        _source.Recent = [10];
        _source.Levels = new Dictionary<string, int> { ["pld"] = 100, ["XX"] = 50, ["GÄR"] = 100, ["WHM"] = 0, ["BLM"] = 201 };
        using var service = Service();

        await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);

        Assert.Equal(["PLD"], _api.AchievementPushes[0].Levels!.Keys);
    }

    [Fact]
    public async Task Reports_are_five_minutes_apart_and_what_waits_goes_with_the_next()
    {
        _source.Recent = [10];
        using var service = Service();
        await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);

        service.NoteEarned(20);
        Later(2);
        var held = await service.SyncAsync(AchievementTrigger.Earned, CancellationToken.None);
        service.NoteEarned(21);
        Later(4);
        await service.SyncAsync(AchievementTrigger.Earned, CancellationToken.None);

        Assert.Equal(AchievementOutcome.SkippedThrottled, held.Outcome);
        Assert.Equal([20, 21], _api.AchievementPushes[1].Achievements.Select(e => e.Id));
        Assert.All(_api.AchievementPushes[1].Achievements, e => Assert.Equal("2026-11-28", e.Day));
    }

    [Fact]
    public async Task A_new_day_reports_again()
    {
        _source.Loaded = true;
        _source.Completed = [1, 2];
        using var service = Service();
        await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);

        _clock.Advance(TimeSpan.FromHours(5)); // 01:00 UTC the next day
        var report = await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);

        Assert.True(report.Full);
        Assert.Equal(2, _api.AchievementPushes.Count);
        Assert.Equal("2026-11-29", _records[TestData.ExampleHash].FullDay);
    }

    [Fact]
    public async Task A_404_waits_for_a_gear_sync_and_tries_once_more()
    {
        _source.Recent = [10];
        _api.AchievementResults.Enqueue(Fail(ApiErrorKind.NotFound, 404));
        using var service = Service();

        var first = await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);
        Later();
        var look = await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);
        var retry = await service.SyncAsync(AchievementTrigger.AfterGearSync, CancellationToken.None);
        var after = await service.SyncAsync(AchievementTrigger.AfterGearSync, CancellationToken.None);

        Assert.Equal(AchievementOutcome.WaitingForGear, first.Outcome);
        Assert.Equal(AchievementOutcome.WaitingForGear, look.Outcome);
        Assert.Equal(AchievementOutcome.WaitingForGear, retry.Outcome);
        Assert.Equal(AchievementOutcome.WaitingForGear, after.Outcome);
        Assert.Equal(2, _api.AchievementPushes.Count);
    }

    [Fact]
    public async Task A_429_waits_for_retry_after()
    {
        _source.Recent = [10];
        _api.AchievementResults.Enqueue(Fail(ApiErrorKind.RateLimited, 429, TimeSpan.FromMinutes(20)));
        _api.AchievementResults.Enqueue(ApiResult<AchievementsResponse>.Ok(new AchievementsResponse { Data = new AchievementsResult() }));
        using var service = Service();

        await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);
        Later(10);
        var waiting = await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);
        Later(11);
        var sent = await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);

        Assert.Equal(AchievementOutcome.SkippedBackoff, waiting.Outcome);
        Assert.Equal(AchievementOutcome.Sent, sent.Outcome);
    }

    [Fact]
    public async Task A_refused_key_stops_until_another_is_connected()
    {
        _source.Recent = [10];
        _api.AchievementResults.Enqueue(Fail(ApiErrorKind.Unauthorized, 401));
        _api.AchievementResults.Enqueue(ApiResult<AchievementsResponse>.Ok(new AchievementsResponse { Data = new AchievementsResult() }));
        using var service = Service();

        await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);
        Later();
        var stopped = await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);
        _tokens.SetApiKey("ea_other_key");
        var sent = await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);

        Assert.Equal(AchievementOutcome.Stopped, stopped.Outcome);
        Assert.Equal(AchievementOutcome.Sent, sent.Outcome);
    }

    [Fact]
    public async Task A_new_pairing_reports_everything_again()
    {
        _source.Loaded = true;
        _source.Completed = [1, 2];
        using var service = Service();
        await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);

        service.ForgetLocalState();
        Later();
        var report = await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);

        Assert.True(report.Full);
        Assert.Equal([1, 2], _api.AchievementPushes[1].Achievements.Select(e => e.Id));
    }

    [Fact]
    public async Task Ids_the_server_did_not_know_go_again_an_hour_later_until_it_knows_them()
    {
        _source.Loaded = true;
        _source.Completed = [1, 2];
        _api.AchievementResults.Enqueue(ApiResult<AchievementsResponse>.Ok(new AchievementsResponse { Data = new AchievementsResult { Unknown = 2 } }));
        _api.AchievementResults.Enqueue(ApiResult<AchievementsResponse>.Ok(new AchievementsResponse { Data = new AchievementsResult { Achievements = 2 } }));
        using var service = Service();
        await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);

        Later(59);
        var early = await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);
        Later(1);
        var again = await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);
        Later(61);
        var known = await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);

        Assert.Equal(AchievementOutcome.SkippedNothing, early.Outcome);
        Assert.True(again.Full);
        Assert.Equal([1, 2], _api.AchievementPushes[1].Achievements.Select(e => e.Id));
        Assert.Equal(AchievementOutcome.SkippedNothing, known.Outcome);
        Assert.Equal(string.Empty, _records[TestData.ExampleHash].UnknownAt);
    }

    [Fact]
    public async Task The_retry_keeps_the_day_of_one_earned()
    {
        _source.Recent = [10];
        _api.AchievementResults.Enqueue(ApiResult<AchievementsResponse>.Ok(new AchievementsResponse { Data = new AchievementsResult() }));
        _api.AchievementResults.Enqueue(ApiResult<AchievementsResponse>.Ok(new AchievementsResponse { Data = new AchievementsResult { Unknown = 1 } }));
        _api.AchievementResults.Enqueue(ApiResult<AchievementsResponse>.Ok(new AchievementsResponse { Data = new AchievementsResult() }));
        using var service = Service();
        await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);

        service.NoteEarned(3246);
        Later();
        await service.SyncAsync(AchievementTrigger.Earned, CancellationToken.None);
        Later(60);
        await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);

        Assert.Contains(new AchievementEntry(3246, "2026-11-28"), _api.AchievementPushes[2].Achievements);
    }

    [Fact]
    public async Task Without_the_list_what_was_sent_goes_again()
    {
        _records[TestData.ExampleHash] = new AchievementRecord { Day = "2026-11-28", FullDay = "2026-11-28", Sent = [1, 2, 3] };
        using var service = Service(); // a record from before the unknown ids were kept: once more

        var report = await service.SyncAsync(AchievementTrigger.Look, CancellationToken.None);

        Assert.Equal(AchievementOutcome.Sent, report.Outcome);
        Assert.False(report.Full);
        Assert.Equal([1, 2, 3], _api.AchievementPushes[0].Achievements.Select(e => e.Id));
        Assert.Equal(string.Empty, _records[TestData.ExampleHash].UnknownAt);
    }

    [Fact]
    public void Jobs_are_named_by_the_job_and_a_class_only_without_one()
    {
        ClassJobRow[] rows =
        [
            new(string.Empty, -1, 0),
            new("GLA", 1, 0),
            new("CRP", 7, 0),
            new("PLD", 1, 1),
            new("ACN", 18, 0),
            new("SMN", 18, 8),
            new("SCH", 18, 9),
            new(string.Empty, 0, 0),
        ];

        var picked = JobLevelPicker.Pick(rows);

        Assert.Equal(["CRP", "PLD", "SMN", "SCH"], picked.Select(p => p.Abbreviation));
        Assert.Equal(18, picked.Single(p => p.Abbreviation == "SCH").ExpArrayIndex);
    }

    private sealed class FakeAchievementSource : IAchievementSource
    {
        public bool Loaded { get; set; }

        public List<int> Completed { get; set; } = [];

        public List<int> Recent { get; set; } = [];

        public Dictionary<string, int> Levels { get; set; } = [];

        public bool IsAvailable => true;

        public Task<AchievementSnapshot?> ReadAsync(CancellationToken ct) =>
            Task.FromResult<AchievementSnapshot?>(new AchievementSnapshot(
                new CharacterDto { Name = "Sanaka Sundream", World = "Twintania", CidHash = TestData.ExampleHash },
                Loaded,
                Loaded ? [.. Completed] : [],
                [.. Recent],
                new Dictionary<string, int>(Levels)));
    }
}
