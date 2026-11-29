using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Model;

namespace EorzeaArsenal.Tests.TestSupport;

/// <summary>A programmable <see cref="IApiClient"/> for service-level tests.</summary>
public sealed class FakeApiClient : IApiClient
{
    private readonly Queue<ApiResult<DeviceTokenResponse>> _tokenResults = new();
    private readonly Queue<ApiResult<GearPushResult>> _pushResults = new();
    private readonly Queue<ApiResult<InventoryPushResult>> _inventoryResults = new();

    /// <summary>Result returned by <see cref="RequestDeviceCodeAsync"/>.</summary>
    public ApiResult<DeviceCodeResponse> DeviceCodeResult { get; set; } =
        ApiResult<DeviceCodeResponse>.Ok(new DeviceCodeResponse
        {
            DeviceCode = "dev-code",
            UserCode = "ABCD-1234",
            VerificationUri = "http://localhost/approve",
            Interval = 1,
            ExpiresIn = 10,
        });

    /// <summary>Result returned by <see cref="GetVersionAsync"/>.</summary>
    public ApiResult<VersionResponse> VersionResult { get; set; } =
        ApiResult<VersionResponse>.Ok(new VersionResponse { ProtocolVersion = 1 });

    /// <summary>Number of push calls made.</summary>
    public int PushCalls { get; private set; }

    /// <summary>The payloads passed to <see cref="PushGearAsync"/>, in order.</summary>
    public List<GearPayload> PushedPayloads { get; } = [];

    /// <summary>Number of inventory upload calls made.</summary>
    public int InventoryCalls { get; private set; }

    /// <summary>The payloads passed to <see cref="PushInventoryAsync"/>, in order.</summary>
    public List<InventoryPayload> InventoryPayloads { get; } = [];

    /// <summary>Queues an inventory upload result.</summary>
    /// <param name="result">The result to return on the next upload.</param>
    public void EnqueueInventory(ApiResult<InventoryPushResult> result) => _inventoryResults.Enqueue(result);

    /// <summary>Queues a device-token poll result.</summary>
    /// <param name="result">The result to return on the next poll.</param>
    public void EnqueueToken(ApiResult<DeviceTokenResponse> result) => _tokenResults.Enqueue(result);

    /// <summary>Queues a push result.</summary>
    /// <param name="result">The result to return on the next push.</param>
    public void EnqueuePush(ApiResult<GearPushResult> result) => _pushResults.Enqueue(result);

    /// <inheritdoc />
    public Task<ApiResult<DeviceCodeResponse>> RequestDeviceCodeAsync(CancellationToken ct) =>
        Task.FromResult(DeviceCodeResult);

    /// <inheritdoc />
    public Task<ApiResult<DeviceTokenResponse>> PollDeviceTokenAsync(string deviceCode, CancellationToken ct)
    {
        var result = _tokenResults.Count > 0
            ? _tokenResults.Dequeue()
            : ApiResult<DeviceTokenResponse>.Ok(new DeviceTokenResponse { Status = "pending" });
        return Task.FromResult(result);
    }

    /// <inheritdoc />
    public Task<ApiResult<GearPushResult>> PushGearAsync(string apiKey, GearPayload payload, CancellationToken ct)
    {
        PushCalls++;
        PushedPayloads.Add(payload);
        var result = _pushResults.Count > 0
            ? _pushResults.Dequeue()
            : ApiResult<GearPushResult>.Ok(new GearPushResult { Status = "ok", Gearsets = payload.Gearsets.Count });
        return Task.FromResult(result);
    }

    /// <inheritdoc />
    public Task<ApiResult<InventoryPushResult>> PushInventoryAsync(string apiKey, InventoryPayload payload, CancellationToken ct)
    {
        InventoryCalls++;
        InventoryPayloads.Add(payload);
        var result = _inventoryResults.Count > 0
            ? _inventoryResults.Dequeue()
            : ApiResult<InventoryPushResult>.Ok(new InventoryPushResult { Status = "ok", Items = payload.Items.Count });
        return Task.FromResult(result);
    }

    /// <inheritdoc />
    public Task<ApiResult<VersionResponse>> GetVersionAsync(string? apiKey, CancellationToken ct) =>
        Task.FromResult(VersionResult);

    /// <summary>Result returned by <see cref="GetBisAsync"/>.</summary>
    public ApiResult<BisResponse> BisResult { get; set; } = ApiResult<BisResponse>.Ok(new BisResponse());

    /// <inheritdoc />
    public Task<ApiResult<BisResponse>> GetBisAsync(string apiKey, string? cidHash, CancellationToken ct) =>
        Task.FromResult(BisResult);

    /// <summary>Result returned by <see cref="GetGearSetsAsync"/>.</summary>
    public ApiResult<GearSetsResponse> GearSetsResult { get; set; } =
        ApiResult<GearSetsResponse>.Ok(new GearSetsResponse());

    /// <summary>How many times the mapping was read — a read must never be replaced by a push.</summary>
    public int GearSetsCalls { get; private set; }

    /// <inheritdoc />
    public Task<ApiResult<GearSetsResponse>> GetGearSetsAsync(string apiKey, string? cidHash, CancellationToken ct)
    {
        GearSetsCalls++;
        return Task.FromResult(GearSetsResult);
    }

    /// <summary>Result returned by <see cref="GetJobTableAsync"/>. A 404 stands for an old server.</summary>
    public ApiResult<JobTableResponse> JobTableResult { get; set; } =
        ApiResult<JobTableResponse>.Ok(new JobTableResponse());

    /// <summary>How many times the job table was read.</summary>
    public int JobTableCalls { get; private set; }

    /// <inheritdoc />
    public Task<ApiResult<JobTableResponse>> GetJobTableAsync(CancellationToken ct)
    {
        JobTableCalls++;
        return Task.FromResult(JobTableResult);
    }

    /// <summary>Result returned by <see cref="GetKeyScopesAsync"/>. A 404 stands for a server before 1.4.</summary>
    public ApiResult<KeyScopesResponse> KeyScopesResult { get; set; } =
        ApiResult<KeyScopesResponse>.Fail(new ApiError { Kind = ApiErrorKind.NotFound, Message = "not found" });

    /// <summary>How many times the key's scopes were read.</summary>
    public int KeyScopesCalls { get; private set; }

    /// <inheritdoc />
    public Task<ApiResult<KeyScopesResponse>> GetKeyScopesAsync(string apiKey, CancellationToken ct)
    {
        KeyScopesCalls++;
        return Task.FromResult(KeyScopesResult);
    }

    /// <summary>Result returned by <see cref="GetReviewAsync"/>.</summary>
    public ApiResult<ReviewState> ReviewResult { get; set; } = ApiResult<ReviewState>.Ok(new ReviewState());

    /// <summary>Results returned by <see cref="PostReviewDecisionAsync"/>, in order.</summary>
    public Queue<ApiResult<ReviewDecisionResponse>> DecisionResults { get; } = new();

    /// <summary>Result returned by <see cref="AcceptReviewMappingAsync"/>.</summary>
    public ApiResult<ReviewAcceptResponse>? AcceptResult { get; set; }

    /// <summary>Every decision that was sent, so a test can assert what the window actually asked for.</summary>
    public List<ReviewDecision> SentDecisions { get; } = [];

    /// <summary>Every accepted mapping that was sent.</summary>
    public List<IReadOnlyList<ReviewDecision>> SentMappings { get; } = [];

    /// <summary>The tokens the calls carried, so staleness can be asserted.</summary>
    public List<string> SentTokens { get; } = [];

    /// <inheritdoc />
    public Task<ApiResult<ReviewState>> GetReviewAsync(string apiKey, string characterId, CancellationToken ct)
    {
        ReviewCalls++;
        return Task.FromResult(ReviewResult);
    }

    /// <summary>How many times the review was read.</summary>
    public int ReviewCalls { get; private set; }

    /// <inheritdoc />
    public Task<ApiResult<ReviewDecisionResponse>> PostReviewDecisionAsync(
        string apiKey,
        string characterId,
        string stateToken,
        ReviewDecision decision,
        CancellationToken ct)
    {
        SentDecisions.Add(decision);
        SentTokens.Add(stateToken);
        return Task.FromResult(DecisionResults.Count > 0
            ? DecisionResults.Dequeue()
            : ApiResult<ReviewDecisionResponse>.Ok(new ReviewDecisionResponse()));
    }

    /// <inheritdoc />
    public Task<ApiResult<ReviewAcceptResponse>> AcceptReviewMappingAsync(
        string apiKey,
        string characterId,
        string stateToken,
        IReadOnlyList<ReviewDecision> pairs,
        CancellationToken ct)
    {
        SentMappings.Add(pairs);
        SentTokens.Add(stateToken);
        return Task.FromResult(AcceptResult ?? ApiResult<ReviewAcceptResponse>.Ok(new ReviewAcceptResponse()));
    }

    private readonly Queue<ApiResult<WeeklyResponse>> _weeklyGetResults = new();
    private readonly Queue<ApiResult<WeeklyPushResult>> _weeklyPutResults = new();

    /// <summary>Number of <see cref="GetWeeklyAsync"/> calls made.</summary>
    public int WeeklyGetCalls { get; private set; }

    /// <summary>Number of <see cref="PutWeeklyAsync"/> calls made.</summary>
    public int WeeklyPutCalls { get; private set; }

    /// <summary>The character ids passed to weekly calls, in order.</summary>
    public List<string> WeeklyCharacterIds { get; } = [];

    /// <summary>The payloads passed to <see cref="PutWeeklyAsync"/>, in order.</summary>
    public List<WeeklyPayload> WeeklyPayloads { get; } = [];

    /// <summary>Queues a weekly-GET result.</summary>
    /// <param name="result">The result to return on the next GET.</param>
    public void EnqueueWeeklyGet(ApiResult<WeeklyResponse> result) => _weeklyGetResults.Enqueue(result);

    /// <summary>Queues a weekly-PUT result.</summary>
    /// <param name="result">The result to return on the next PUT.</param>
    public void EnqueueWeeklyPut(ApiResult<WeeklyPushResult> result) => _weeklyPutResults.Enqueue(result);

    /// <inheritdoc />
    public Task<ApiResult<WeeklyResponse>> GetWeeklyAsync(string apiKey, string characterId, CancellationToken ct)
    {
        WeeklyGetCalls++;
        WeeklyCharacterIds.Add(characterId);
        var result = _weeklyGetResults.Count > 0
            ? _weeklyGetResults.Dequeue()
            : ApiResult<WeeklyResponse>.Ok(new WeeklyResponse());
        return Task.FromResult(result);
    }

    /// <inheritdoc />
    public Task<ApiResult<WeeklyPushResult>> PutWeeklyAsync(string apiKey, string characterId, WeeklyPayload payload, CancellationToken ct)
    {
        WeeklyPutCalls++;
        WeeklyCharacterIds.Add(characterId);
        WeeklyPayloads.Add(payload);
        var result = _weeklyPutResults.Count > 0
            ? _weeklyPutResults.Dequeue()
            : ApiResult<WeeklyPushResult>.Ok(new WeeklyPushResult { Status = "ok" });
        return Task.FromResult(result);
    }

    // --- Teams companion ---------------------------------------------------------------------------

    private readonly Queue<ApiResult<CalendarResponse>> _calendarResults = new();
    private readonly Queue<ApiResult<NotificationsResponse>> _notificationResults = new();

    /// <summary>Number of <see cref="GetCalendarAsync"/> calls made.</summary>
    public int CalendarCalls { get; private set; }

    /// <summary>Number of <see cref="GetNotificationsAsync"/> calls made.</summary>
    public int NotificationCalls { get; private set; }

    /// <summary>The attendance requests posted, in order.</summary>
    public List<AttendanceRequest> AttendanceRequests { get; } = [];

    /// <summary>Result returned by <see cref="GetTeamsAsync"/>.</summary>
    public ApiResult<TeamsResponse> TeamsResult { get; set; } = ApiResult<TeamsResponse>.Ok(new TeamsResponse());

    /// <summary>Result returned by <see cref="GetMitSheetAsync"/>.</summary>
    public ApiResult<MitSheetResponse> MitSheetResult { get; set; } = ApiResult<MitSheetResponse>.Ok(new MitSheetResponse());

    /// <summary>Result returned by <see cref="GetContentSheetAsync"/>.</summary>
    public ApiResult<ContentSheetResponse> ContentSheetResult { get; set; } = ApiResult<ContentSheetResponse>.Ok(new ContentSheetResponse());

    /// <summary>Result returned by <see cref="GetResourceFileAsync"/>.</summary>
    public ApiResult<ResourceFile> ResourceFileResult { get; set; } = ApiResult<ResourceFile>.Ok(new ResourceFile { Bytes = [], Mime = null });

    /// <summary>Result returned by <see cref="GetFarmAsync"/>.</summary>
    public ApiResult<FarmResponse> FarmResult { get; set; } = ApiResult<FarmResponse>.Ok(new FarmResponse());

    /// <summary>Result returned by <see cref="GetLogsAsync"/>.</summary>
    public ApiResult<LogsResponse> LogsResult { get; set; } = ApiResult<LogsResponse>.Ok(new LogsResponse());

    /// <summary>Result returned by <see cref="GetGearObtainAsync"/>.</summary>
    public ApiResult<ObtainResponse> ObtainResult { get; set; } = ApiResult<ObtainResponse>.Ok(new ObtainResponse { Data = new() });

    /// <summary>Each id set passed to <see cref="GetGearObtainAsync"/>, in call order.</summary>
    public List<long[]> ObtainRequests { get; } = [];

    /// <summary>Result returned by <see cref="GetHoldingsAsync"/>.</summary>
    public ApiResult<HoldingsResponse> HoldingsResult { get; set; } = ApiResult<HoldingsResponse>.Ok(new HoldingsResponse { Data = new() });

    /// <summary>Each id set passed to <see cref="GetHoldingsAsync"/>, in call order.</summary>
    public List<long[]> HoldingsRequests { get; } = [];

    /// <summary>The character id each holdings read was pinned to (<see langword="null"/> = server's choice).</summary>
    public List<long?> HoldingsCharacterIds { get; } = [];

    /// <summary>Result returned by <see cref="GetTrackedItemsAsync"/>.</summary>
    public ApiResult<TrackedItemsResponse> TrackedItemsResult { get; set; } = ApiResult<TrackedItemsResponse>.Ok(new TrackedItemsResponse { Data = [] });

    /// <summary>Each (characterId, balance) passed to <see cref="PutTomeBalanceAsync"/>, in call order.</summary>
    public List<(long CharacterId, int Balance)> TomeBalancePushes { get; } = [];

    /// <summary>Result returned by <see cref="PutTomeBalanceAsync"/>.</summary>
    public ApiResult<TomeBalanceResponse> TomeBalanceResult { get; set; } = ApiResult<TomeBalanceResponse>.Ok(new TomeBalanceResponse { Data = new TomeBalanceData { Balance = 0 } });

    /// <summary>Result returned by <see cref="PostAttendanceAsync"/>.</summary>
    public ApiResult<StatusAck> AttendanceResult { get; set; } = ApiResult<StatusAck>.Ok(new StatusAck { Status = "ok" });

    /// <summary>Result returned by <see cref="GetAbsencesAsync"/>.</summary>
    public ApiResult<AbsencesResponse> AbsencesResult { get; set; } = ApiResult<AbsencesResponse>.Ok(new AbsencesResponse());

    /// <summary>Result returned by <see cref="PostAbsenceAsync"/>.</summary>
    public ApiResult<AbsenceCreateResponse> AbsenceCreateResult { get; set; } = ApiResult<AbsenceCreateResponse>.Ok(new AbsenceCreateResponse { Data = new AbsenceCreated { Id = 1 } });

    /// <summary>Result returned by <see cref="DeleteAbsenceAsync"/>.</summary>
    public ApiResult<bool> DeleteAbsenceResult { get; set; } = ApiResult<bool>.Ok(true);

    /// <summary>Queues a calendar result (for the polling service).</summary>
    /// <param name="result">The result to return on the next call.</param>
    public void EnqueueCalendar(ApiResult<CalendarResponse> result) => _calendarResults.Enqueue(result);

    /// <summary>Queues a notifications result (for the polling service).</summary>
    /// <param name="result">The result to return on the next call.</param>
    public void EnqueueNotifications(ApiResult<NotificationsResponse> result) => _notificationResults.Enqueue(result);

    /// <inheritdoc />
    public Task<ApiResult<TeamsResponse>> GetTeamsAsync(string apiKey, CancellationToken ct) =>
        Task.FromResult(TeamsResult);

    /// <inheritdoc />
    public Task<ApiResult<CalendarResponse>> GetCalendarAsync(string apiKey, string? from, string? to, CancellationToken ct)
    {
        CalendarCalls++;
        var result = _calendarResults.Count > 0 ? _calendarResults.Dequeue() : ApiResult<CalendarResponse>.Ok(new CalendarResponse { Data = [] });
        return Task.FromResult(result);
    }

    /// <inheritdoc />
    public Task<ApiResult<MitSheetResponse>> GetMitSheetAsync(string apiKey, long teamId, long planId, CancellationToken ct) =>
        Task.FromResult(MitSheetResult);

    /// <inheritdoc />
    public Task<ApiResult<ContentSheetResponse>> GetContentSheetAsync(string apiKey, long teamId, CancellationToken ct) =>
        Task.FromResult(ContentSheetResult);

    /// <inheritdoc />
    public Task<ApiResult<ResourceFile>> GetResourceFileAsync(string apiKey, long teamId, long resourceId, CancellationToken ct) =>
        Task.FromResult(ResourceFileResult);

    /// <inheritdoc />
    public Task<ApiResult<FarmResponse>> GetFarmAsync(string apiKey, long teamId, CancellationToken ct) =>
        Task.FromResult(FarmResult);

    /// <summary>Result returned by <see cref="GetLineupAsync"/>.</summary>
    public ApiResult<LineupResponse> LineupResult { get; set; } = ApiResult<LineupResponse>.Ok(new LineupResponse());

    /// <summary>Result returned by <see cref="GetCoverageAsync"/>.</summary>
    public ApiResult<CoverageResponse> CoverageResult { get; set; } = ApiResult<CoverageResponse>.Ok(new CoverageResponse());

    /// <inheritdoc />
    public Task<ApiResult<LineupResponse>> GetLineupAsync(string apiKey, long teamId, CancellationToken ct) =>
        Task.FromResult(LineupResult);

    /// <inheritdoc />
    public Task<ApiResult<CoverageResponse>> GetCoverageAsync(string apiKey, long teamId, long eventId, string date, CancellationToken ct) =>
        Task.FromResult(CoverageResult);

    /// <summary>Result returned by <see cref="CreateInviteAsync"/>.</summary>
    public ApiResult<InviteResponse> InviteResult { get; set; } = ApiResult<InviteResponse>.Ok(new InviteResponse());

    /// <summary>The last invitation request that reached this fake.</summary>
    public InviteRequest? LastInvite { get; private set; }

    /// <inheritdoc />
    public Task<ApiResult<InviteResponse>> CreateInviteAsync(string apiKey, long teamId, InviteRequest request, CancellationToken ct)
    {
        LastInvite = request;
        return Task.FromResult(InviteResult);
    }

    /// <inheritdoc />
    public Task<ApiResult<LogsResponse>> GetLogsAsync(string apiKey, long teamId, CancellationToken ct) =>
        Task.FromResult(LogsResult);

    /// <inheritdoc />
    public Task<ApiResult<ObtainResponse>> GetGearObtainAsync(string apiKey, IReadOnlyCollection<long> itemIds, CancellationToken ct)
    {
        ObtainRequests.Add([.. itemIds]);
        return Task.FromResult(ObtainResult);
    }

    /// <inheritdoc />
    public Task<ApiResult<HoldingsResponse>> GetHoldingsAsync(
        string apiKey, IReadOnlyCollection<long> itemIds, long? characterId, bool breakdown, CancellationToken ct)
    {
        HoldingsRequests.Add([.. itemIds]);
        HoldingsCharacterIds.Add(characterId);
        return Task.FromResult(HoldingsResult);
    }

    /// <inheritdoc />
    public Task<ApiResult<TrackedItemsResponse>> GetTrackedItemsAsync(string apiKey, CancellationToken ct) =>
        Task.FromResult(TrackedItemsResult);

    /// <inheritdoc />
    public Task<ApiResult<TomeBalanceResponse>> PutTomeBalanceAsync(string apiKey, long characterId, int balance, CancellationToken ct)
    {
        TomeBalancePushes.Add((characterId, balance));
        return Task.FromResult(TomeBalanceResult);
    }

    /// <summary>Result of <see cref="GetRelicCatalogAsync"/>.</summary>
    public ApiResult<RelicCatalogResponse> RelicCatalogResult { get; set; } = ApiResult<RelicCatalogResponse>.Ok(new RelicCatalogResponse { Data = new RelicCatalog() });

    /// <summary>Languages asked of <see cref="GetRelicCatalogAsync"/>, in call order.</summary>
    public List<string> RelicCatalogReads { get; } = [];

    /// <summary>Result of <see cref="GetMyRelicsAsync"/>.</summary>
    public ApiResult<MyRelicsResponse> MyRelicsResult { get; set; } = ApiResult<MyRelicsResponse>.Ok(new MyRelicsResponse());

    /// <summary>Character ids asked of <see cref="GetMyRelicsAsync"/>, in call order.</summary>
    public List<long?> MyRelicsReads { get; } = [];

    /// <summary>Result of <see cref="PutRelicTickAsync"/>.</summary>
    public ApiResult<MyRelicsResponse> RelicTickResult { get; set; } = ApiResult<MyRelicsResponse>.Ok(new MyRelicsResponse());

    /// <summary>Each tick sent, in call order.</summary>
    public List<RelicTickRequest> RelicTicks { get; } = [];

    /// <inheritdoc />
    public Task<ApiResult<RelicCatalogResponse>> GetRelicCatalogAsync(string apiKey, string language, CancellationToken ct)
    {
        RelicCatalogReads.Add(language);
        return Task.FromResult(RelicCatalogResult);
    }

    /// <summary>Result of <see cref="GetMyGoalsAsync"/>.</summary>
    public ApiResult<MyGoalsResponse> MyGoalsResult { get; set; } = ApiResult<MyGoalsResponse>.Ok(new MyGoalsResponse { Data = new MyGoals() });

    /// <summary>Each <c>(cid_hash, lang)</c> asked of <see cref="GetMyGoalsAsync"/>, in call order.</summary>
    public List<(string CidHash, string Language)> MyGoalsReads { get; } = [];

    /// <summary>Result of <see cref="GetSharedGoalsAsync"/>.</summary>
    public ApiResult<SharedGoalsResponse> SharedGoalsResult { get; set; } = ApiResult<SharedGoalsResponse>.Ok(new SharedGoalsResponse { Data = new SharedGoals() });

    /// <inheritdoc />
    public Task<ApiResult<MyGoalsResponse>> GetMyGoalsAsync(string apiKey, string cidHash, string language, CancellationToken ct)
    {
        MyGoalsReads.Add((cidHash, language));
        return Task.FromResult(MyGoalsResult);
    }

    /// <inheritdoc />
    public Task<ApiResult<SharedGoalsResponse>> GetSharedGoalsAsync(string apiKey, long teamId, string language, CancellationToken ct) =>
        Task.FromResult(SharedGoalsResult);

    /// <summary>Result of <see cref="GetTeamGoalsAsync"/>, <see cref="AddTeamGoalAsync"/> and <see cref="MarkTeamGoalAsync"/>.</summary>
    public ApiResult<TeamGoalsResponse> TeamGoalsResult { get; set; } = ApiResult<TeamGoalsResponse>.Ok(new TeamGoalsResponse { Data = new TeamGoalBoard() });

    /// <summary>Each <c>(team, item)</c> set as a goal of a team, in call order.</summary>
    public List<(long TeamId, long ItemId)> TeamGoalsAdded { get; } = [];

    /// <summary>Each request of <see cref="AddTeamGoalAsync"/>, in call order.</summary>
    public List<TeamGoalAddRequest> TeamGoalAddRequests { get; } = [];

    /// <summary>Each quantity change: the team, the goal and the quantity sent, in call order.</summary>
    public List<(long TeamId, long GoalId, int Qty)> TeamGoalQtyChanges { get; } = [];

    /// <summary>Each <c>(team, goal, answer)</c> given, in call order.</summary>
    public List<(long TeamId, long GoalId, TeamGoalMarkRequest Request)> TeamGoalMarks { get; } = [];

    /// <inheritdoc />
    public Task<ApiResult<TeamGoalsResponse>> GetTeamGoalsAsync(string apiKey, long teamId, string language, CancellationToken ct) =>
        Task.FromResult(TeamGoalsResult);

    /// <inheritdoc />
    public Task<ApiResult<TeamGoalsResponse>> AddTeamGoalAsync(string apiKey, long teamId, TeamGoalAddRequest request, string language, CancellationToken ct)
    {
        TeamGoalsAdded.Add((teamId, request.ItemId));
        TeamGoalAddRequests.Add(request);
        return Task.FromResult(TeamGoalsResult);
    }

    /// <inheritdoc />
    public Task<ApiResult<TeamGoalsResponse>> SetTeamGoalQtyAsync(string apiKey, long teamId, long goalId, TeamGoalQtyRequest request, string language, CancellationToken ct)
    {
        TeamGoalQtyChanges.Add((teamId, goalId, request.Qty));
        return Task.FromResult(TeamGoalsResult);
    }

    /// <inheritdoc />
    public Task<ApiResult<TeamGoalsResponse>> MarkTeamGoalAsync(string apiKey, long teamId, long goalId, TeamGoalMarkRequest request, string language, CancellationToken ct)
    {
        TeamGoalMarks.Add((teamId, goalId, request));
        return Task.FromResult(TeamGoalsResult);
    }

    /// <summary>Result of <see cref="AddGoalAsync"/> and <see cref="RemoveGoalAsync"/>.</summary>
    public ApiResult<MyGoalsResponse> GoalWriteResult { get; set; } = ApiResult<MyGoalsResponse>.Ok(new MyGoalsResponse { Data = new MyGoals() });

    /// <summary>Each goal added, in call order.</summary>
    public List<GoalAddRequest> GoalsAdded { get; } = [];

    /// <summary>Each goal id removed, in call order.</summary>
    public List<long> GoalsRemoved { get; } = [];

    /// <inheritdoc />
    public Task<ApiResult<MyGoalsResponse>> AddGoalAsync(string apiKey, GoalAddRequest request, string language, CancellationToken ct)
    {
        GoalsAdded.Add(request);
        return Task.FromResult(GoalWriteResult);
    }

    /// <inheritdoc />
    public Task<ApiResult<MyGoalsResponse>> RemoveGoalAsync(string apiKey, long goalId, string language, CancellationToken ct)
    {
        GoalsRemoved.Add(goalId);
        return Task.FromResult(GoalWriteResult);
    }

    /// <summary>Each share: the goal and the teams sent, in call order.</summary>
    public List<(long GoalId, List<long> TeamIds)> GoalsShared { get; } = [];

    /// <inheritdoc />
    public Task<ApiResult<MyGoalsResponse>> SetGoalTeamsAsync(string apiKey, long goalId, GoalTeamsRequest request, string language, CancellationToken ct)
    {
        GoalsShared.Add((goalId, request.TeamIds));
        return Task.FromResult(GoalWriteResult);
    }

    /// <summary>Each clear of the done goals, in call order.</summary>
    public List<GoalClearDoneRequest> DoneCleared { get; } = [];

    /// <inheritdoc />
    public Task<ApiResult<MyGoalsResponse>> ClearDoneGoalsAsync(string apiKey, GoalClearDoneRequest request, string language, CancellationToken ct)
    {
        DoneCleared.Add(request);
        return Task.FromResult(GoalWriteResult);
    }

    /// <inheritdoc />
    public Task<ApiResult<MyRelicsResponse>> GetMyRelicsAsync(string apiKey, long? characterId, CancellationToken ct)
    {
        MyRelicsReads.Add(characterId);
        return Task.FromResult(MyRelicsResult);
    }

    /// <inheritdoc />
    public Task<ApiResult<MyRelicsResponse>> PutRelicTickAsync(string apiKey, RelicTickRequest request, CancellationToken ct)
    {
        RelicTicks.Add(request);
        return Task.FromResult(RelicTickResult);
    }

    /// <summary>Result of <see cref="GetMyAvailabilityAsync"/>.</summary>
    public ApiResult<MyAvailabilityResponse> MyAvailabilityResult { get; set; } = ApiResult<MyAvailabilityResponse>.Ok(new MyAvailabilityResponse());

    /// <summary>Weeks set, in call order.</summary>
    public List<AvailabilityWeekRequest> WeekWrites { get; } = [];

    /// <summary>"Not tonight" presses, in call order.</summary>
    public List<NotTonightRequest> NotTonightPresses { get; } = [];

    /// <summary>Own absences deleted, in call order.</summary>
    public List<long> MyAbsenceDeletes { get; } = [];

    /// <summary>Result of <see cref="GetMyPollsAsync"/>.</summary>
    public ApiResult<MyPollsResponse> MyPollsResult { get; set; } = ApiResult<MyPollsResponse>.Ok(new MyPollsResponse());

    /// <summary>Number of <see cref="GetMyPollsAsync"/> calls.</summary>
    public int MyPollsReads { get; private set; }

    /// <summary>Answers sent, in call order.</summary>
    public List<(long TeamId, long PollId, PollAnswerRequest Request)> PollAnswers { get; } = [];

    /// <summary>Result of every write that answers with success only (weeks, not tonight, answers, deletes).</summary>
    public ApiResult<bool> VoidWriteResult { get; set; } = ApiResult<bool>.Ok(true);

    /// <summary>Result of <see cref="GetTeamAvailabilityAsync"/>.</summary>
    public ApiResult<TeamAvailabilityResponse> TeamAvailabilityResult { get; set; } = ApiResult<TeamAvailabilityResponse>.Ok(new TeamAvailabilityResponse());

    /// <summary>Result of <see cref="GetMyWaitingAsync"/>.</summary>
    public ApiResult<MyWaitingResponse> MyWaitingResult { get; set; } = ApiResult<MyWaitingResponse>.Ok(new MyWaitingResponse { Data = new MyWaiting() });

    /// <summary>Number of <see cref="GetMyWaitingAsync"/> calls.</summary>
    public int MyWaitingReads { get; private set; }

    /// <summary>Result of <see cref="GetTeamPulseAsync"/>.</summary>
    public ApiResult<TeamPulseResponse> TeamPulseResult { get; set; } = ApiResult<TeamPulseResponse>.Ok(new TeamPulseResponse());

    /// <inheritdoc />
    public Task<ApiResult<MyAvailabilityResponse>> GetMyAvailabilityAsync(string apiKey, CancellationToken ct) => Task.FromResult(MyAvailabilityResult);

    /// <inheritdoc />
    public Task<ApiResult<bool>> PutAvailabilityWeekAsync(string apiKey, AvailabilityWeekRequest request, CancellationToken ct)
    {
        WeekWrites.Add(request);
        return Task.FromResult(VoidWriteResult);
    }

    /// <inheritdoc />
    public Task<ApiResult<bool>> PostNotTonightAsync(string apiKey, NotTonightRequest request, CancellationToken ct)
    {
        NotTonightPresses.Add(request);
        return Task.FromResult(VoidWriteResult);
    }

    /// <inheritdoc />
    public Task<ApiResult<bool>> DeleteMyAbsenceAsync(string apiKey, long absenceId, CancellationToken ct)
    {
        MyAbsenceDeletes.Add(absenceId);
        return Task.FromResult(VoidWriteResult);
    }

    /// <inheritdoc />
    public Task<ApiResult<MyPollsResponse>> GetMyPollsAsync(string apiKey, CancellationToken ct)
    {
        MyPollsReads++;
        return Task.FromResult(MyPollsResult);
    }

    /// <inheritdoc />
    public Task<ApiResult<bool>> PutPollAnswerAsync(string apiKey, long teamId, long pollId, PollAnswerRequest request, CancellationToken ct)
    {
        PollAnswers.Add((teamId, pollId, request));
        return Task.FromResult(VoidWriteResult);
    }

    /// <inheritdoc />
    public Task<ApiResult<TeamAvailabilityResponse>> GetTeamAvailabilityAsync(string apiKey, long teamId, string? week, CancellationToken ct) =>
        Task.FromResult(TeamAvailabilityResult);

    /// <inheritdoc />
    public Task<ApiResult<MyWaitingResponse>> GetMyWaitingAsync(string apiKey, CancellationToken ct)
    {
        MyWaitingReads++;
        return Task.FromResult(MyWaitingResult);
    }

    /// <inheritdoc />
    public Task<ApiResult<TeamPulseResponse>> GetTeamPulseAsync(string apiKey, long teamId, CancellationToken ct) => Task.FromResult(TeamPulseResult);

    /// <summary>Drop report calls, in order.</summary>
    public List<DropReportRequest> DropReportCalls { get; } = [];

    /// <summary>Results of the drop report calls, one per call; the last one repeats. Empty: all accepted.</summary>
    public Queue<ApiResult<ReportAck>> DropReportResults { get; } = new();

    /// <summary>Result of <see cref="GetWorldWantedAsync"/>.</summary>
    public ApiResult<WorldWantedResponse> WorldWantedResult { get; set; } = ApiResult<WorldWantedResponse>.Ok(new WorldWantedResponse { Version = "v1", Wanted = new WorldWanted() });

    /// <summary>Number of <see cref="GetWorldWantedAsync"/> calls.</summary>
    public int WorldWantedReads { get; private set; }

    /// <summary>World report calls, in order.</summary>
    public List<WorldReportRequest> WorldReportCalls { get; } = [];

    /// <summary>Results of the world report calls, one per call; the last one repeats. Empty: all accepted.</summary>
    public Queue<ApiResult<ReportAck>> WorldReportResults { get; } = new();

    /// <inheritdoc />
    public Task<ApiResult<ReportAck>> PostDropReportsAsync(string apiKey, DropReportRequest request, CancellationToken ct)
    {
        DropReportCalls.Add(request);
        return Task.FromResult(Next(DropReportResults, request.Reports.Count));
    }

    /// <inheritdoc />
    public Task<ApiResult<WorldWantedResponse>> GetWorldWantedAsync(string apiKey, CancellationToken ct)
    {
        WorldWantedReads++;
        return Task.FromResult(WorldWantedResult);
    }

    /// <inheritdoc />
    public Task<ApiResult<ReportAck>> PostWorldReportsAsync(string apiKey, WorldReportRequest request, CancellationToken ct)
    {
        WorldReportCalls.Add(request);
        return Task.FromResult(Next(WorldReportResults, request.Reports.Count));
    }

    private static ApiResult<ReportAck> Next(Queue<ApiResult<ReportAck>> results, int count) =>
        results.Count > 1 ? results.Dequeue()
        : results.Count == 1 ? results.Peek()
        : ApiResult<ReportAck>.Ok(new ReportAck { Accepted = count });

    /// <summary>Each achievement report passed to <see cref="PutAchievementsAsync"/>, in call order.</summary>
    public List<AchievementsRequest> AchievementPushes { get; } = [];

    /// <summary>Results of <see cref="PutAchievementsAsync"/>, one per call; the last one repeats. Empty: ok.</summary>
    public Queue<ApiResult<AchievementsResponse>> AchievementResults { get; } = new();

    /// <inheritdoc />
    public Task<ApiResult<AchievementsResponse>> PutAchievementsAsync(string apiKey, AchievementsRequest request, CancellationToken ct)
    {
        AchievementPushes.Add(request);
        var result = AchievementResults.Count > 1 ? AchievementResults.Dequeue()
            : AchievementResults.Count == 1 ? AchievementResults.Peek()
            : ApiResult<AchievementsResponse>.Ok(new AchievementsResponse
            {
                Data = new AchievementsResult { CharacterId = "1234", Achievements = request.Achievements.Count, New = request.Achievements.Count, Levels = request.Levels?.Count ?? 0 },
            });
        return Task.FromResult(result);
    }

    /// <summary>Each unlock report passed to <see cref="PutUnlocksAsync"/>, in call order.</summary>
    public List<UnlocksRequest> UnlockPushes { get; } = [];

    /// <summary>Results of <see cref="PutUnlocksAsync"/>, one per call; the last one repeats. Empty: ok.</summary>
    public Queue<ApiResult<UnlocksResult>> UnlockResults { get; } = new();

    /// <inheritdoc />
    public Task<ApiResult<UnlocksResult>> PutUnlocksAsync(string apiKey, UnlocksRequest request, CancellationToken ct)
    {
        UnlockPushes.Add(request);
        var result = UnlockResults.Count > 1 ? UnlockResults.Dequeue()
            : UnlockResults.Count == 1 ? UnlockResults.Peek()
            : ApiResult<UnlocksResult>.Ok(new UnlocksResult { Status = "ok", CharacterId = "1234", Checked = request.Checked.Count });
        return Task.FromResult(result);
    }

    /// <summary>Result of <see cref="GetMyUnlocksAsync"/>.</summary>
    public ApiResult<MyUnlocksResponse> MyUnlocksResult { get; set; } = ApiResult<MyUnlocksResponse>.Ok(new MyUnlocksResponse { Data = new MyUnlocks() });

    /// <summary>Number of <see cref="GetMyUnlocksAsync"/> calls.</summary>
    public int MyUnlocksReads { get; private set; }

    /// <inheritdoc />
    public Task<ApiResult<MyUnlocksResponse>> GetMyUnlocksAsync(string apiKey, string cidHash, CancellationToken ct)
    {
        MyUnlocksReads++;
        return Task.FromResult(MyUnlocksResult);
    }


    /// <summary>Each snapshot passed to <see cref="PushCurrenciesAsync"/>, in call order.</summary>
    public List<CurrencyStockRequest> CurrencyPushes { get; } = [];

    /// <summary>Results returned by <see cref="PushCurrenciesAsync"/>, one per call; the last one repeats.</summary>
    public Queue<ApiResult<CurrencyStockResult>> CurrencyResults { get; } = new();

    /// <inheritdoc />
    public Task<ApiResult<CurrencyStockResult>> PushCurrenciesAsync(string apiKey, CurrencyStockRequest request, CancellationToken ct)
    {
        CurrencyPushes.Add(request);
        var result = CurrencyResults.Count > 1 ? CurrencyResults.Dequeue()
            : CurrencyResults.Count == 1 ? CurrencyResults.Peek()
            : ApiResult<CurrencyStockResult>.Ok(new CurrencyStockResult { Status = "ok", CharacterId = "1234", Rows = request.Stock.Count(r => r.Count > 0) });
        return Task.FromResult(result);
    }

    /// <summary>Result returned by <see cref="GetAdvisorPlanAsync"/>.</summary>
    public ApiResult<AdvisorPlanResponse> AdvisorPlanResult { get; set; } = ApiResult<AdvisorPlanResponse>.Ok(new AdvisorPlanResponse());

    /// <summary>Result returned by <see cref="PutAdvisorPlanAsync"/> (<see langword="null"/> echoes the request).</summary>
    public ApiResult<AdvisorPlanResponse>? AdvisorPlanSaveResult { get; set; }

    /// <summary>Result returned by <see cref="DeleteAdvisorPlanAsync"/>.</summary>
    public ApiResult<bool> AdvisorPlanDeleteResult { get; set; } = ApiResult<bool>.Ok(true);

    /// <summary>Each (characterId, job, target) read, in call order.</summary>
    public List<(long CharacterId, string Job, string Target)> AdvisorPlanReads { get; } = [];

    /// <summary>The plans saved via <see cref="PutAdvisorPlanAsync"/>, in order.</summary>
    public List<AdvisorPlanRequest> AdvisorPlanSaves { get; } = [];

    /// <summary>The plans dropped via <see cref="DeleteAdvisorPlanAsync"/>, in order.</summary>
    public List<AdvisorPlanDeleteRequest> AdvisorPlanDeletes { get; } = [];

    /// <summary>Result returned by <see cref="GetAdvisorOptionsAsync"/>.</summary>
    public ApiResult<AdvisorOptionsResponse> AdvisorOptionsResult { get; set; } =
        ApiResult<AdvisorOptionsResponse>.Ok(new AdvisorOptionsResponse { Data = new AdvisorOptions() });

    /// <summary>Each (characterId, job, target, gearIndex, sort) asked for, in call order.</summary>
    public List<(long CharacterId, string Job, string Target, int? GearIndex, string? Sort)> AdvisorOptionsReads { get; } = [];

    /// <inheritdoc />
    public Task<ApiResult<AdvisorOptionsResponse>> GetAdvisorOptionsAsync(
        string apiKey, long characterId, string job, string target, int? gearIndex, string? sort, CancellationToken ct)
    {
        AdvisorOptionsReads.Add((characterId, job, target, gearIndex, sort));
        return Task.FromResult(AdvisorOptionsResult);
    }

    /// <inheritdoc />
    public Task<ApiResult<AdvisorPlanResponse>> GetAdvisorPlanAsync(string apiKey, long characterId, string job, string target, CancellationToken ct)
    {
        AdvisorPlanReads.Add((characterId, job, target));
        return Task.FromResult(AdvisorPlanResult);
    }

    /// <inheritdoc />
    public Task<ApiResult<AdvisorPlanResponse>> PutAdvisorPlanAsync(string apiKey, AdvisorPlanRequest request, CancellationToken ct)
    {
        AdvisorPlanSaves.Add(request);
        return Task.FromResult(AdvisorPlanSaveResult ?? ApiResult<AdvisorPlanResponse>.Ok(new AdvisorPlanResponse
        {
            Data = new AdvisorPlan { Job = request.Job, Target = request.Target, TargetName = request.TargetName, Items = request.Items },
        }));
    }

    /// <inheritdoc />
    public Task<ApiResult<bool>> DeleteAdvisorPlanAsync(string apiKey, AdvisorPlanDeleteRequest request, CancellationToken ct)
    {
        AdvisorPlanDeletes.Add(request);
        return Task.FromResult(AdvisorPlanDeleteResult);
    }

    /// <inheritdoc />
    public Task<ApiResult<StatusAck>> PostAttendanceAsync(string apiKey, long teamId, long eventId, AttendanceRequest request, CancellationToken ct)
    {
        AttendanceRequests.Add(request);
        return Task.FromResult(AttendanceResult);
    }

    /// <inheritdoc />
    public Task<ApiResult<AbsencesResponse>> GetAbsencesAsync(string apiKey, long teamId, CancellationToken ct) =>
        Task.FromResult(AbsencesResult);

    /// <inheritdoc />
    public Task<ApiResult<AbsenceCreateResponse>> PostAbsenceAsync(string apiKey, long teamId, AbsenceCreateRequest request, CancellationToken ct) =>
        Task.FromResult(AbsenceCreateResult);

    /// <inheritdoc />
    public Task<ApiResult<bool>> DeleteAbsenceAsync(string apiKey, long teamId, long absenceId, CancellationToken ct) =>
        Task.FromResult(DeleteAbsenceResult);

    /// <summary>Result returned by <see cref="PostContactAsync"/>.</summary>
    public ApiResult<StatusAck> ContactResult { get; set; } = ApiResult<StatusAck>.Ok(new StatusAck { Status = "sent" });

    /// <summary>The reports sent via <see cref="PostContactAsync"/>, in order.</summary>
    public List<ContactRequest> ContactRequests { get; } = [];

    /// <summary>Result returned by <see cref="GetContactInfoAsync"/>.</summary>
    public ApiResult<ContactInfoResponse> ContactInfoResult { get; set; } =
        ApiResult<ContactInfoResponse>.Ok(new ContactInfoResponse { Data = new ContactInfo { Kinds = ["bug", "feature", "feedback", "other"] } });

    /// <inheritdoc />
    public Task<ApiResult<ContactInfoResponse>> GetContactInfoAsync(string? apiKey, CancellationToken ct) =>
        Task.FromResult(ContactInfoResult);

    /// <inheritdoc />
    public Task<ApiResult<StatusAck>> PostContactAsync(string apiKey, ContactRequest request, CancellationToken ct)
    {
        ContactRequests.Add(request);
        return Task.FromResult(ContactResult);
    }

    /// <inheritdoc />
    public Task<ApiResult<NotificationsResponse>> GetNotificationsAsync(string apiKey, CancellationToken ct)
    {
        NotificationCalls++;
        var result = _notificationResults.Count > 0 ? _notificationResults.Dequeue() : ApiResult<NotificationsResponse>.Ok(new NotificationsResponse { Data = [] });
        return Task.FromResult(result);
    }
}

/// <summary>Builders for common test data.</summary>
public static class TestData
{
    /// <summary>A valid single-gearset snapshot for the given character hash.</summary>
    /// <param name="cidHash">The cid_hash to use (must be 64 lowercase hex).</param>
    /// <param name="itemId">The weapon item id.</param>
    /// <returns>A valid <see cref="GearData"/>.</returns>
    public static GearData Snapshot(string cidHash, int itemId = 49671) => new()
    {
        Character = new CharacterDto { Name = "Sanaka Sundream", World = "Twintania", CidHash = cidHash },
        Gearsets =
        [
            new GearsetDto
            {
                GearIndex = 0,
                Name = "DRK 2.50",
                Job = "DRK",
                Items = new Dictionary<string, ItemDto>
                {
                    ["Weapon"] = new() { Id = itemId, Materia = [41773, 41773] },
                    ["Head"] = new() { Id = 49690 },
                },
                Food = 44096,
                Ilvl = 760,
            },
        ],
    };

    /// <summary>A syntactically valid example cid_hash (64 lowercase hex chars).</summary>
    public const string ExampleHash = "c775e7b757ede630cd0aa1113bd102661ab38829ca52a6422ab782862f268646";
}
