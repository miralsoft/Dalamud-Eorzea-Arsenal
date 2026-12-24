using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Core;
using EorzeaArsenal.Model;
using EorzeaArsenal.Tests.TestSupport;
using Xunit;

namespace EorzeaArsenal.Tests;

/// <summary>
/// Verifies the orchestrator's hard rules: single in-flight + coalescing (P11), proactive
/// throttle/back-off/unchanged-skip (R23) and validate-before-send (R18).
/// </summary>
public sealed class GearSyncServiceTests
{
    private static (GearSyncService svc, FakeGearSource gear, FakeApiClient api, InMemoryTokenStore tokens, TestClock clock)
        Make(bool connected = true, bool loggedIn = true)
    {
        var gear = new FakeGearSource { IsAvailable = loggedIn, Snapshot = TestData.Snapshot(TestData.ExampleHash) };
        var api = new FakeApiClient();
        var tokens = new InMemoryTokenStore();
        if (connected)
        {
            tokens.SetApiKey("ea_key");
        }

        var clock = new TestClock();
        var svc = new GearSyncService(gear, api, tokens, clock) { MinAutoPushInterval = TimeSpan.FromMinutes(5) };
        return (svc, gear, api, tokens, clock);
    }

    private static async Task<PushReport> PushAndWait(GearSyncService svc, PushTrigger trigger)
    {
        var tcs = new TaskCompletionSource<PushReport>(TaskCreationOptions.RunContinuationsAsynchronously);
        void Handler(PushReport r)
        {
            svc.PushCompleted -= Handler;
            tcs.TrySetResult(r);
        }

        svc.PushCompleted += Handler;
        svc.RequestPush(trigger);
        return await tcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Manual_push_sends_and_reports_count()
    {
        var (svc, _, api, _, _) = Make();

        var report = await PushAndWait(svc, PushTrigger.Manual);

        Assert.Equal(PushOutcome.Sent, report.Outcome);
        Assert.Equal(1, report.GearsetCount);
        Assert.Equal(1, api.PushCalls);
    }

    [Fact]
    public async Task Tracks_last_report_and_success_time()
    {
        var (svc, _, _, _, _) = Make();

        Assert.Null(svc.LastReport);
        Assert.Null(svc.LastSuccessfulPushUtc);

        await PushAndWait(svc, PushTrigger.Manual);

        Assert.Equal(PushOutcome.Sent, svc.LastReport!.Value.Outcome);
        Assert.NotNull(svc.LastSuccessfulPushUtc);
        Assert.False(svc.IsRateLimited);
    }

    [Fact]
    public async Task No_key_reports_not_connected()
    {
        var (svc, _, api, _, _) = Make(connected: false);

        var report = await PushAndWait(svc, PushTrigger.Manual);

        Assert.Equal(PushOutcome.NotConnected, report.Outcome);
        Assert.Equal(0, api.PushCalls);
    }

    [Fact]
    public async Task Not_logged_in_reports_not_logged_in()
    {
        var (svc, _, api, _, _) = Make(loggedIn: false);

        var report = await PushAndWait(svc, PushTrigger.Manual);

        Assert.Equal(PushOutcome.NotLoggedIn, report.Outcome);
        Assert.Equal(0, api.PushCalls);
    }

    [Fact]
    public async Task Unchanged_data_is_not_resent_on_auto()
    {
        var (svc, _, api, _, _) = Make();
        svc.MinAutoPushInterval = TimeSpan.Zero;

        var first = await PushAndWait(svc, PushTrigger.Manual);
        var second = await PushAndWait(svc, PushTrigger.Auto);

        Assert.Equal(PushOutcome.Sent, first.Outcome);
        Assert.Equal(PushOutcome.SkippedUnchanged, second.Outcome);
        Assert.Equal(1, api.PushCalls);
    }

    [Fact]
    public async Task Automatic_push_is_throttled()
    {
        var (svc, _, api, _, _) = Make();

        await PushAndWait(svc, PushTrigger.Manual);          // sends at t0
        var report = await PushAndWait(svc, PushTrigger.Auto); // immediately after

        Assert.Equal(PushOutcome.SkippedThrottled, report.Outcome);

        // The overview keeps showing what the last push did, not why nothing happened since.
        Assert.Equal(PushOutcome.Sent, svc.LastReport!.Value.Outcome);
        Assert.Equal(1, api.PushCalls);
    }

    /// <summary>
    /// A push while somebody is answering questions can move the state token under them and turn their next
    /// decision into a 409. Automatic triggers hold back for that; a person asking is never held, because
    /// they can see what happened.
    /// </summary>
    [Fact]
    public async Task AnAutomaticPushHoldsBackWhileTheReviewIsOpen()
    {
        var (svc, _, api, _, _) = Make();
        svc.MinAutoPushInterval = TimeSpan.Zero;
        svc.PauseAutomatic = () => true;

        var report = await PushAndWait(svc, PushTrigger.GearsetChange);

        Assert.Equal(PushOutcome.SkippedReviewOpen, report.Outcome);
        Assert.Equal(0, api.PushCalls);
    }

    [Fact]
    public async Task AManualPushIsNeverHeldBack()
    {
        var (svc, _, api, _, _) = Make();
        svc.PauseAutomatic = () => true;

        var report = await PushAndWait(svc, PushTrigger.Manual);

        Assert.Equal(PushOutcome.Sent, report.Outcome);
        Assert.Equal(1, api.PushCalls);
    }

    /// <summary>
    /// After a decision the gear has not changed, so the unchanged guard would skip the next push perfectly
    /// correctly — and that push answer is the cheap way the mapping gets re-learned after a decision
    /// dropped it. Without dropping the guard the plugin shows nothing for the set just decided about.
    /// </summary>
    [Fact]
    public async Task DroppingTheUnchangedGuardLetsTheNextPushThrough()
    {
        var (svc, _, api, _, clock) = Make();
        svc.MinAutoPushInterval = TimeSpan.Zero;

        await PushAndWait(svc, PushTrigger.Manual);
        clock.Advance(TimeSpan.FromMinutes(1));
        var skipped = await PushAndWait(svc, PushTrigger.Auto);
        Assert.Equal(PushOutcome.SkippedUnchanged, skipped.Outcome);

        svc.ForgetLastSent();
        clock.Advance(TimeSpan.FromMinutes(1));
        var again = await PushAndWait(svc, PushTrigger.Auto);

        Assert.Equal(PushOutcome.Sent, again.Outcome);
        Assert.Equal(2, api.PushCalls);
    }

    [Fact]
    public async Task Gearset_change_bypasses_throttle()
    {
        var (svc, _, api, _, _) = Make(); // MinAutoPushInterval = 5 min

        await PushAndWait(svc, PushTrigger.Manual);                      // sends at t0
        var report = await PushAndWait(svc, PushTrigger.GearsetChange);  // immediately after

        Assert.Equal(PushOutcome.Sent, report.Outcome); // event-driven → not throttled
        Assert.Equal(2, api.PushCalls);
    }

    [Fact]
    public async Task RateLimit_sets_backoff_for_subsequent_pushes()
    {
        var (svc, _, api, _, clock) = Make();
        api.EnqueuePush(ApiResult<GearPushResult>.Fail(new ApiError
        {
            Kind = ApiErrorKind.RateLimited,
            StatusCode = 429,
            Message = "slow down",
            RetryAfter = TimeSpan.FromMinutes(10),
        }));

        var first = await PushAndWait(svc, PushTrigger.Manual);
        var second = await PushAndWait(svc, PushTrigger.Manual);

        Assert.Equal(PushOutcome.Failed, first.Outcome);
        Assert.Equal(ApiErrorKind.RateLimited, first.ErrorKind);
        Assert.Equal(PushOutcome.SkippedBackoff, second.Outcome);

        // After the back-off window, manual pushes resume.
        clock.Advance(TimeSpan.FromMinutes(11));
        var third = await PushAndWait(svc, PushTrigger.Manual);
        Assert.Equal(PushOutcome.Sent, third.Outcome);
    }

    [Fact]
    public async Task Invalid_local_data_is_not_sent()
    {
        var (svc, gear, api, _, _) = Make();
        // Valid gearset but a broken cid_hash → passes sanitize, fails validation.
        gear.Snapshot = new GearData
        {
            Character = new CharacterDto { Name = "X", World = "Y", CidHash = "not-a-hash" },
            Gearsets = TestData.Snapshot(TestData.ExampleHash).Gearsets,
        };

        var report = await PushAndWait(svc, PushTrigger.Manual);

        Assert.Equal(PushOutcome.InvalidLocal, report.Outcome);
        Assert.Equal(0, api.PushCalls);
    }

    [Fact]
    public async Task Overlapping_triggers_coalesce_into_one_inflight_push()
    {
        var gear = new FakeGearSource { Snapshot = TestData.Snapshot(TestData.ExampleHash) };
        var tokens = new InMemoryTokenStore();
        tokens.SetApiKey("ea_key");
        var blocking = new BlockingApiClient();
        var svc = new GearSyncService(gear, blocking, tokens, new TestClock()) { MinAutoPushInterval = TimeSpan.Zero };

        var completed = 0;
        svc.PushCompleted += _ => Interlocked.Increment(ref completed);

        // First manual push starts and blocks inside the API call.
        svc.RequestPush(PushTrigger.Manual);
        Assert.True(blocking.Entered.Wait(TimeSpan.FromSeconds(5)));

        // While it is in flight, several more triggers arrive — they must coalesce, not start
        // a second concurrent request.
        svc.RequestPush(PushTrigger.GearsetChange);
        svc.RequestPush(PushTrigger.GearsetChange);
        svc.RequestPush(PushTrigger.Manual);

        blocking.Release.Set(); // let the first call (and the single coalesced follow-up) finish

        var spin = SpinWait.SpinUntil(() => Volatile.Read(ref completed) >= 2, TimeSpan.FromSeconds(5));

        Assert.True(spin);
        Assert.Equal(1, blocking.MaxConcurrent);   // never two at once (P11)
        Assert.Equal(2, blocking.TotalCalls);      // initial + one coalesced (not three)
    }

    /// <summary>An API client whose push blocks until released, tracking concurrency.</summary>
    private sealed class BlockingApiClient : IApiClient
    {
        private int _concurrent;

        public ManualResetEventSlim Entered { get; } = new(false);

        public ManualResetEventSlim Release { get; } = new(false);

        public int MaxConcurrent { get; private set; }

        public int TotalCalls { get; private set; }

        public Task<ApiResult<DeviceCodeResponse>> RequestDeviceCodeAsync(CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<DeviceTokenResponse>> PollDeviceTokenAsync(string deviceCode, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<VersionResponse>> GetVersionAsync(string? apiKey, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<BisResponse>> GetBisAsync(string apiKey, string? cidHash, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<GearSetsResponse>> GetGearSetsAsync(string apiKey, string? cidHash, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<JobTableResponse>> GetJobTableAsync(CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<KeyScopesResponse>> GetKeyScopesAsync(string apiKey, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<ReviewState>> GetReviewAsync(string apiKey, string characterId, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<ReviewDecisionResponse>> PostReviewDecisionAsync(string apiKey, string characterId, string stateToken, ReviewDecision decision, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<ReviewAcceptResponse>> AcceptReviewMappingAsync(string apiKey, string characterId, string stateToken, IReadOnlyList<ReviewDecision> pairs, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<WeeklyResponse>> GetWeeklyAsync(string apiKey, string characterId, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<WeeklyPushResult>> PutWeeklyAsync(string apiKey, string characterId, WeeklyPayload payload, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<InventoryPushResult>> PushInventoryAsync(string apiKey, InventoryPayload payload, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<TeamsResponse>> GetTeamsAsync(string apiKey, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<CalendarResponse>> GetCalendarAsync(string apiKey, string? from, string? to, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<MitSheetResponse>> GetMitSheetAsync(string apiKey, long teamId, long planId, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<ContentSheetResponse>> GetContentSheetAsync(string apiKey, long teamId, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<ResourceFile>> GetResourceFileAsync(string apiKey, long teamId, long resourceId, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<FarmResponse>> GetFarmAsync(string apiKey, long teamId, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<LineupResponse>> GetLineupAsync(string apiKey, long teamId, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<CoverageResponse>> GetCoverageAsync(string apiKey, long teamId, long eventId, string date, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<InviteResponse>> CreateInviteAsync(string apiKey, long teamId, InviteRequest request, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<LogsResponse>> GetLogsAsync(string apiKey, long teamId, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<ObtainResponse>> GetGearObtainAsync(string apiKey, IReadOnlyCollection<long> itemIds, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<HoldingsResponse>> GetHoldingsAsync(string apiKey, IReadOnlyCollection<long> itemIds, long? characterId, bool breakdown, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<TrackedItemsResponse>> GetTrackedItemsAsync(string apiKey, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<TomeBalanceResponse>> PutTomeBalanceAsync(string apiKey, long characterId, int balance, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<CurrencyStockResult>> PushCurrenciesAsync(string apiKey, CurrencyStockRequest request, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<AchievementsResponse>> PutAchievementsAsync(string apiKey, AchievementsRequest request, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<UnlocksResult>> PutUnlocksAsync(string apiKey, UnlocksRequest request, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<MyUnlocksResponse>> GetMyUnlocksAsync(string apiKey, string cidHash, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<RelicCatalogResponse>> GetRelicCatalogAsync(string apiKey, string language, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<MyRelicsResponse>> GetMyRelicsAsync(string apiKey, long? characterId, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<MyGoalsResponse>> GetMyGoalsAsync(string apiKey, string cidHash, string language, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<SharedGoalsResponse>> GetSharedGoalsAsync(string apiKey, long teamId, string language, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<TeamGoalsResponse>> GetTeamGoalsAsync(string apiKey, long teamId, string language, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<TeamGoalsResponse>> AddTeamGoalAsync(string apiKey, long teamId, TeamGoalAddRequest request, string language, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<TeamGoalsResponse>> MarkTeamGoalAsync(string apiKey, long teamId, long goalId, TeamGoalMarkRequest request, string language, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<TeamGoalsResponse>> SetTeamGoalQtyAsync(string apiKey, long teamId, long goalId, TeamGoalQtyRequest request, string language, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<MyGoalsResponse>> AddGoalAsync(string apiKey, GoalAddRequest request, string language, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<MyGoalsResponse>> RemoveGoalAsync(string apiKey, long goalId, string language, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<MyGoalsResponse>> SetGoalTeamsAsync(string apiKey, long goalId, GoalTeamsRequest request, string language, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<MyGoalsResponse>> ClearDoneGoalsAsync(string apiKey, GoalClearDoneRequest request, string language, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<MyRelicsResponse>> PutRelicTickAsync(string apiKey, RelicTickRequest request, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<MyAvailabilityResponse>> GetMyAvailabilityAsync(string apiKey, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<bool>> PutAvailabilityWeekAsync(string apiKey, AvailabilityWeekRequest request, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<bool>> PostNotTonightAsync(string apiKey, NotTonightRequest request, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<bool>> DeleteMyAbsenceAsync(string apiKey, long absenceId, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<MyPollsResponse>> GetMyPollsAsync(string apiKey, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<bool>> PutPollAnswerAsync(string apiKey, long teamId, long pollId, PollAnswerRequest request, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<TeamAvailabilityResponse>> GetTeamAvailabilityAsync(string apiKey, long teamId, string? week, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<MyWaitingResponse>> GetMyWaitingAsync(string apiKey, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<TeamPulseResponse>> GetTeamPulseAsync(string apiKey, long teamId, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<ReportAck>> PostDropReportsAsync(string apiKey, DropReportRequest request, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<WorldWantedResponse>> GetWorldWantedAsync(string apiKey, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<ReportAck>> PostWorldReportsAsync(string apiKey, WorldReportRequest request, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<AdvisorPlanResponse>> GetAdvisorPlanAsync(string apiKey, long characterId, string job, string target, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<AdvisorOptionsResponse>> GetAdvisorOptionsAsync(string apiKey, long characterId, string job, string target, int? gearIndex, string? sort, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<AdvisorPlanResponse>> PutAdvisorPlanAsync(string apiKey, AdvisorPlanRequest request, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<bool>> DeleteAdvisorPlanAsync(string apiKey, AdvisorPlanDeleteRequest request, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<StatusAck>> PostContactAsync(string apiKey, ContactRequest request, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<ContactInfoResponse>> GetContactInfoAsync(string? apiKey, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<StatusAck>> PostAttendanceAsync(string apiKey, long teamId, long eventId, AttendanceRequest request, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<AbsencesResponse>> GetAbsencesAsync(string apiKey, long teamId, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<AbsenceCreateResponse>> PostAbsenceAsync(string apiKey, long teamId, AbsenceCreateRequest request, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<bool>> DeleteAbsenceAsync(string apiKey, long teamId, long absenceId, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<NotificationsResponse>> GetNotificationsAsync(string apiKey, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ApiResult<GearPushResult>> PushGearAsync(string apiKey, GearPayload payload, CancellationToken ct)
        {
            var now = Interlocked.Increment(ref _concurrent);
            MaxConcurrent = Math.Max(MaxConcurrent, now);
            TotalCalls++;
            Entered.Set();
            Release.Wait(ct);
            Interlocked.Decrement(ref _concurrent);
            return Task.FromResult(ApiResult<GearPushResult>.Ok(new GearPushResult { Status = "ok", Gearsets = payload.Gearsets.Count }));
        }
    }
}
