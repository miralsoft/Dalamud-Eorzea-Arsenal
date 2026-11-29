using EorzeaArsenal.Model;

namespace EorzeaArsenal.Abstractions;

/// <summary>
/// The <b>only</b> component that talks to the Eorzea Arsenal API (R10: no HTTP outside
/// this module). Covers exactly the documented slice — device flow, <c>PUT /gear</c> and
/// <c>GET /version</c> (R13) — and nothing else. Swappable for a fake in tests.
/// </summary>
public interface IApiClient
{
    /// <summary>Starts the OAuth device flow via <c>POST /device/code</c> (no auth).</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The device/user codes and polling parameters, or an error.</returns>
    Task<ApiResult<DeviceCodeResponse>> RequestDeviceCodeAsync(CancellationToken ct);

    /// <summary>Polls <c>POST /device/token</c> once for the given device code (no auth).</summary>
    /// <param name="deviceCode">The device code from <see cref="RequestDeviceCodeAsync"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A pending status, the issued key, or a terminal error.</returns>
    Task<ApiResult<DeviceTokenResponse>> PollDeviceTokenAsync(string deviceCode, CancellationToken ct);

    /// <summary>Pushes all gearsets via <c>PUT /gear</c> using the supplied bearer key.</summary>
    /// <param name="apiKey">The <c>gear:write</c> API key (kept secret; never logged — R22).</param>
    /// <param name="payload">The validated gear payload.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The push result, or a classified error (401/403/409/422/400/429).</returns>
    Task<ApiResult<GearPushResult>> PushGearAsync(string apiKey, GearPayload payload, CancellationToken ct);

    /// <summary>
    /// Uploads scope-scoped owned items via <c>POST /inventory</c> (requires the
    /// <c>inventory:write</c> scope). The server replaces only the reported scopes; unreported
    /// scopes keep their last state (R13: documented Phase-2 slice).
    /// </summary>
    /// <param name="apiKey">The API key (must carry <c>inventory:write</c>; never logged — R22).</param>
    /// <param name="payload">The validated inventory payload.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The push result, or a classified error (401/403/409/422/400/429).</returns>
    Task<ApiResult<InventoryPushResult>> PushInventoryAsync(string apiKey, InventoryPayload payload, CancellationToken ct);

    /// <summary>Calls <c>GET /version</c> for an optional capability/compatibility/connection check.</summary>
    /// <param name="apiKey">Optional key to also report the key's scopes; may be <see langword="null"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The server version info, or an error.</returns>
    Task<ApiResult<VersionResponse>> GetVersionAsync(string? apiKey, CancellationToken ct);

    /// <summary>
    /// Reads the BiS targets via <c>GET /gear/bis</c> (requires the <c>gear:read</c> scope). Used
    /// for the in-game "gear vs BiS" diff (R13: still part of the documented slice).
    /// </summary>
    /// <param name="apiKey">The API key (must carry <c>gear:read</c>).</param>
    /// <param name="cidHash">Optional character hash to narrow to one character; <see langword="null"/> for all.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The resolved BiS targets, or a classified error (401/403/404).</returns>
    Task<ApiResult<BisResponse>> GetBisAsync(string apiKey, string? cidHash, CancellationToken ct);

    /// <summary>
    /// Reads the gearset mapping via <c>GET /gear/sets</c> (requires <c>gear:read</c>): every stored
    /// gearset with the <c>set_uid</c> the server minted for it. This is how a cache miss is answered —
    /// pushing to learn the mapping would be a write in order to read.
    /// </summary>
    /// <param name="apiKey">The API key (must carry <c>gear:read</c>).</param>
    /// <param name="cidHash">Optional character hash to narrow to one character; <see langword="null"/> for all.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The stored gearsets, or a classified error. A server that does not know the route answers 404,
    /// which is not a failure of the plugin: the mapping simply is not available there yet.
    /// </returns>
    Task<ApiResult<GearSetsResponse>> GetGearSetsAsync(string apiKey, string? cidHash, CancellationToken ct);

    /// <summary>
    /// Reads the job table via <c>GET /gear/jobs</c>: which codes this server accepts, their roles, and
    /// the base-class relation that decides compatibility. Read-only and cacheable.
    /// </summary>
    /// <remarks>
    /// A <b>404 means an old server</b>, and that is a fact worth acting on rather than an error: the
    /// plugin then reports only the frozen combat floor and says so with <c>scope</c>. What may be sent
    /// is governed by the table this server published, never by the copy shipped with the plugin — that
    /// copy is for display, because assuming what a server accepts is the one thing "on any disagreement
    /// the server wins" forbids in the send direction too.
    /// </remarks>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The table, or a classified error — <see cref="ApiErrorKind.NotFound"/> for an old server.</returns>
    Task<ApiResult<JobTableResponse>> GetJobTableAsync(CancellationToken ct);

    /// <summary>
    /// Reads what the given key may do via <c>GET /device/key</c> (server 1.4).
    /// </summary>
    /// <remarks>
    /// <c>/version</c> lists the server's catalogue, the same for everybody, so it cannot answer this. A
    /// <b>404 means a server before 1.4</b>: there <c>gear:delete</c> does not exist yet and deleting works
    /// without it, so the caller checks nothing and lets a 403 decide.
    /// </remarks>
    /// <param name="apiKey">The key to ask about.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The key's scopes, or a classified error.</returns>
    Task<ApiResult<KeyScopesResponse>> GetKeyScopesAsync(string apiKey, CancellationToken ct);

    /// <summary>
    /// Reads the open questions and the orphan inventory for one character via <c>GET /gear/review</c>
    /// (requires <c>gear:read</c>).
    /// </summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="characterId">The server numeric character id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The state, which always carries a token even when both lists are empty.</returns>
    Task<ApiResult<ReviewState>> GetReviewAsync(string apiKey, string characterId, CancellationToken ct);

    /// <summary>
    /// Answers one question via <c>POST /gear/review</c> (requires <c>gear:review</c>).
    /// </summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="characterId">The server numeric character id.</param>
    /// <param name="stateToken">The token the state was read with.</param>
    /// <param name="decision">The row, the verb, and the target for a link.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// What was done and the fresh state. A stale token comes back as a <b>value</b> with
    /// <see cref="ReviewState.Conflicts"/> filled and nothing applied, because that body is the state to
    /// render rather than an error to report.
    /// </returns>
    Task<ApiResult<ReviewDecisionResponse>> PostReviewDecisionAsync(
        string apiKey,
        string characterId,
        string stateToken,
        ReviewDecision decision,
        CancellationToken ct);

    /// <summary>
    /// Accepts a whole mapping the server composed, via <c>POST /gear/review/accept</c> (requires
    /// <c>gear:review</c>).
    /// </summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="characterId">The server numeric character id.</param>
    /// <param name="stateToken">The token the mapping was read with.</param>
    /// <param name="pairs">
    /// The pairs to apply. Every one must come from the server own proposal for this token: a player may
    /// strike a pair out, and nothing else. One transaction, so all of them or none.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>One result per pair, and the fresh state. A stale token is a value, as above.</returns>
    Task<ApiResult<ReviewAcceptResponse>> AcceptReviewMappingAsync(
        string apiKey,
        string characterId,
        string stateToken,
        IReadOnlyList<ReviewDecision> pairs,
        CancellationToken ct);

    /// <summary>
    /// Reads the server-stored weekly checklist for a character via
    /// <c>GET /characters/{characterId}/weekly</c> (requires <c>gear:read</c>). Used to send only the
    /// fields that actually changed, so manual web-app entries are never overwritten.
    /// </summary>
    /// <param name="apiKey">The API key (must carry <c>gear:read</c>).</param>
    /// <param name="characterId">The server's numeric character id (from a push response).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The current weekly values, or a classified error (401/403/404).</returns>
    Task<ApiResult<WeeklyResponse>> GetWeeklyAsync(string apiKey, string characterId, CancellationToken ct);

    /// <summary>
    /// Merges weekly-checklist fields via <c>PUT /characters/{characterId}/weekly</c> (requires
    /// <c>characters:write</c>). Only the sent fields change; unsent fields keep their state.
    /// </summary>
    /// <param name="apiKey">The API key (must carry <c>characters:write</c>; never logged — R22).</param>
    /// <param name="characterId">The server's numeric character id (from a push response).</param>
    /// <param name="payload">The known fields to merge.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The merge result, or a classified error (401/403/404/422/429).</returns>
    Task<ApiResult<WeeklyPushResult>> PutWeeklyAsync(string apiKey, string characterId, WeeklyPayload payload, CancellationToken ct);

    // --- Teams companion (Phase C + D): teams:read reads + teams:write own-record writes -----------

    /// <summary>Reads the player's teams + active mit plans via <c>GET /me/teams</c> (<c>teams:read</c>).</summary>
    /// <param name="apiKey">The API key (must carry <c>teams:read</c>).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The teams, or a classified error.</returns>
    Task<ApiResult<TeamsResponse>> GetTeamsAsync(string apiKey, CancellationToken ct);

    /// <summary>Reads the expanded calendar via <c>GET /me/calendar</c> (<c>teams:read</c>).</summary>
    /// <param name="apiKey">The API key (must carry <c>teams:read</c>).</param>
    /// <param name="from">Optional window start <c>YYYY-MM-DD</c>.</param>
    /// <param name="to">Optional window end <c>YYYY-MM-DD</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The occurrences, or a classified error.</returns>
    Task<ApiResult<CalendarResponse>> GetCalendarAsync(string apiKey, string? from, string? to, CancellationToken ct);

    /// <summary>Reads a mit cheat sheet via <c>GET /teams/{id}/mit/{planId}/sheet</c> (<c>teams:read</c>).</summary>
    /// <param name="apiKey">The API key (must carry <c>teams:read</c>).</param>
    /// <param name="teamId">The team id.</param>
    /// <param name="planId">The plan id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The sheet, or a classified error (404 if not a member).</returns>
    Task<ApiResult<MitSheetResponse>> GetMitSheetAsync(string apiKey, long teamId, long planId, CancellationToken ct);

    /// <summary>Reads the content hub via <c>GET /teams/{id}/content/sheet</c> (<c>teams:read</c>).</summary>
    /// <param name="apiKey">The API key (must carry <c>teams:read</c>).</param>
    /// <param name="teamId">The team id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The hub, or a classified error (404 if not a member).</returns>
    Task<ApiResult<ContentSheetResponse>> GetContentSheetAsync(string apiKey, long teamId, CancellationToken ct);

    /// <summary>Streams a resource file via <c>GET /teams/{id}/resources/{resourceId}/file</c> (<c>teams:read</c>).</summary>
    /// <param name="apiKey">The API key (must carry <c>teams:read</c>).</param>
    /// <param name="teamId">The team id.</param>
    /// <param name="resourceId">The resource id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The bytes + MIME, or a classified error.</returns>
    Task<ApiResult<ResourceFile>> GetResourceFileAsync(string apiKey, long teamId, long resourceId, CancellationToken ct);

    /// <summary>Reads the who-needs-what farm overview via <c>GET /teams/{id}/farm</c> (<c>teams:read</c>).</summary>
    /// <param name="apiKey">The API key (must carry <c>teams:read</c>).</param>
    /// <param name="teamId">The team id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The farm entries, or a classified error.</returns>
    Task<ApiResult<FarmResponse>> GetFarmAsync(string apiKey, long teamId, CancellationToken ct);

    /// <summary>Reads a team's line-up via <c>GET /teams/{id}/lineup</c> (<c>teams:read</c>).</summary>
    /// <param name="apiKey">The API key (must carry <c>teams:read</c>).</param>
    /// <param name="teamId">The team id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The line-up, or a classified error. It carries member names; never persist it.</returns>
    Task<ApiResult<LineupResponse>> GetLineupAsync(string apiKey, long teamId, CancellationToken ct);

    /// <summary>
    /// Reads which positions one date of an event leaves open via
    /// <c>GET /teams/{id}/events/{eventId}/coverage?date=</c> (<c>teams:read</c>).
    /// </summary>
    /// <param name="apiKey">The API key (must carry <c>teams:read</c>).</param>
    /// <param name="teamId">The team id.</param>
    /// <param name="eventId">The event id.</param>
    /// <param name="date">The occurrence date, <c>YYYY-MM-DD</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The coverage, or a classified error. It carries member names; never persist it.</returns>
    Task<ApiResult<CoverageResponse>> GetCoverageAsync(string apiKey, long teamId, long eventId, string date, CancellationToken ct);

    /// <summary>
    /// Creates an invitation link via <c>POST /teams/{id}/invite</c> (<c>teams:write</c>, and the team right
    /// <c>manage_members</c>, which the server checks).
    /// </summary>
    /// <param name="apiKey">The API key (must carry <c>teams:write</c>).</param>
    /// <param name="teamId">The team id.</param>
    /// <param name="request">Uses and life of the link, already within range.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The link, or a classified error. The code in it is a secret: never store, log or report it.</returns>
    Task<ApiResult<InviteResponse>> CreateInviteAsync(string apiKey, long teamId, InviteRequest request, CancellationToken ct);

    /// <summary>
    /// Reads impersonal "how to get it" sourcing for gear pieces via <c>GET /gear/obtain?item_ids=…</c>.
    /// The data is the same for every player, so any valid bearer passes; no personal scope is needed.
    /// </summary>
    /// <param name="apiKey">The API key (any valid key; the read is impersonal and rate-limited).</param>
    /// <param name="itemIds">The item ids to resolve (server caps at 60 per call — chunk above that).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Per-id sourcing (a <see langword="null"/> entry means "no info yet"), or a classified error.</returns>
    Task<ApiResult<ObtainResponse>> GetGearObtainAsync(string apiKey, IReadOnlyCollection<long> itemIds, CancellationToken ct);

    /// <summary>
    /// Reads the caller's own owned quantity per item via <c>GET /me/holdings?item_ids=…</c> — summed
    /// across every synced storage including retainers (as of their last visit). Personal (<c>gear:read</c>).
    /// </summary>
    /// <param name="apiKey">The API key (must carry <c>gear:read</c>).</param>
    /// <param name="itemIds">The item ids to count.</param>
    /// <param name="characterId">
    /// The character to count for; <see langword="null"/> falls back to the account's <i>active</i>
    /// character, which need not be the one in game. A foreign id is a <c>404</c>.
    /// </param>
    /// <param name="breakdown">Also ask where each count sits (per storage / retainer).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Per-id owned quantity (missing/zero = 0), or a classified error.</returns>
    Task<ApiResult<HoldingsResponse>> GetHoldingsAsync(
        string apiKey, IReadOnlyCollection<long> itemIds, long? characterId, bool breakdown, CancellationToken ct);

    /// <summary>
    /// Reads the active tier's tracked consumable ids via <c>GET /gear/tracked-items</c> (impersonal),
    /// so the plugin can add exactly those to its inventory sync for owned-count coverage.
    /// </summary>
    /// <param name="apiKey">The API key (any valid key; the read is impersonal and rate-limited).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The item ids to track, or a classified error.</returns>
    Task<ApiResult<TrackedItemsResponse>> GetTrackedItemsAsync(string apiKey, CancellationToken ct);

    /// <summary>
    /// Pushes the caller's capped-tomestone balance for a character via <c>PUT /me/tome-balance</c>
    /// (bearer + <c>characters:write</c>, no CSRF). Own character only; the server clamps to 0…9999.
    /// </summary>
    /// <param name="apiKey">The API key (must carry <c>characters:write</c>).</param>
    /// <param name="characterId">The caller's own server character id.</param>
    /// <param name="balance">The capped-tomestone count.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The stored balance echo, or a classified error (403 scope / 404 foreign character).</returns>
    Task<ApiResult<TomeBalanceResponse>> PutTomeBalanceAsync(string apiKey, long characterId, int balance, CancellationToken ct);

    /// <summary>
    /// Sends the character's currencies (tomestones, scrips, gil and what else the server lists) via <c>POST /inventory/currencies</c> (server 1.5,
    /// <c>inventory:write</c>): a full snapshot of the listed ids, which the server stores in place of the
    /// previous one. Also sets the purchase advisor's balance, so it replaces <c>PUT /me/tome-balance</c>.
    /// </summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="request">The snapshot.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The stored row count, or a classified error (404: sync gear first; 429: wait an hour).</returns>
    Task<ApiResult<CurrencyStockResult>> PushCurrenciesAsync(string apiKey, CurrencyStockRequest request, CancellationToken ct);

    /// <summary>
    /// Reports the character's earned achievements and job levels via <c>PUT /me/achievements</c> (server 1.5,
    /// feature <c>achievements</c>, <c>characters:write</c>). Only adds; the server works out the consequences.
    /// </summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="request">The achievements and levels.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>What the server kept, or a classified error (404: sync gear first; 429: wait for Retry-After).</returns>
    Task<ApiResult<AchievementsResponse>> PutAchievementsAsync(string apiKey, AchievementsRequest request, CancellationToken ct);

    /// <summary>Reports the learned unlocks of goal items via <c>PUT /me/unlocks</c> (server 1.5, <c>inventory:write</c>).</summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="request">What was looked at and what of it is learned.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The count kept, or a classified error (404: sync gear first; 429: wait for Retry-After).</returns>
    Task<ApiResult<UnlocksResult>> PutUnlocksAsync(string apiKey, UnlocksRequest request, CancellationToken ct);

    /// <summary>Reads the stored collection state per kind via <c>GET /me/unlocks</c> (<c>unlock-collection</c>, <c>characters:read</c>).</summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="cidHash">The character.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The state per kind, or a classified error (404: not the caller's character).</returns>
    Task<ApiResult<MyUnlocksResponse>> GetMyUnlocksAsync(string apiKey, string cidHash, CancellationToken ct);

    /// <summary>Reads the character's goals via <c>GET /me/goals?cid_hash=&amp;lang=</c> (server 1.5, <c>goals-progress</c>, <c>characters:read</c>).</summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="cidHash">The logged-in character.</param>
    /// <param name="language"><c>de</c> or <c>en</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The goals, or a classified error (404: not the caller's character or not synced yet).</returns>
    Task<ApiResult<MyGoalsResponse>> GetMyGoalsAsync(string apiKey, string cidHash, string language, CancellationToken ct);

    /// <summary>Adds a goal via <c>POST /me/goals?lang=</c> (server 1.5, <c>goals-from-plugin</c>, <c>characters:write</c>).</summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="request">The character and the item.</param>
    /// <param name="language"><c>de</c> or <c>en</c>, for the names in the answer.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The goals after the change (as <c>GET /me/goals</c>), or a classified error (409: learned already or 500 goals).</returns>
    Task<ApiResult<MyGoalsResponse>> AddGoalAsync(string apiKey, GoalAddRequest request, string language, CancellationToken ct);

    /// <summary>Removes a goal via <c>DELETE /me/goals/{id}?lang=</c> (server 1.5, <c>goals-from-plugin</c>).</summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="goalId">The goal's id from the goals read.</param>
    /// <param name="language"><c>de</c> or <c>en</c>, for the names in the answer.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The goals left, or a classified error.</returns>
    Task<ApiResult<MyGoalsResponse>> RemoveGoalAsync(string apiKey, long goalId, string language, CancellationToken ct);

    /// <summary>Sets which teams see an own goal via <c>PUT /me/goals/{id}/teams?lang=</c> (<c>goals-share-from-plugin</c>).</summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="goalId">The goal's id from the goals read.</param>
    /// <param name="request">Exactly the teams that are to see it.</param>
    /// <param name="language"><c>de</c> or <c>en</c>, for the names in the answer.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The goals as <c>GET /me/goals</c>, or a classified error (404: a team the player is not in).</returns>
    Task<ApiResult<MyGoalsResponse>> SetGoalTeamsAsync(string apiKey, long goalId, GoalTeamsRequest request, string language, CancellationToken ct);

    /// <summary>Removes every done goal of a character via <c>POST /me/goals/clear-done?lang=</c> (<c>goals-clear-done</c>, <c>characters:write</c>).</summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="request">The character, and an area to clear only that one.</param>
    /// <param name="language"><c>de</c> or <c>en</c>, for the names in the answer.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The goals left with <c>removed</c>, or a classified error (404: not the caller's character).</returns>
    Task<ApiResult<MyGoalsResponse>> ClearDoneGoalsAsync(string apiKey, GoalClearDoneRequest request, string language, CancellationToken ct);

    /// <summary>Reads a team's shared goals via <c>GET /teams/{id}/goals?lang=</c> (server 1.5, <c>teams:read</c>). Names members: memory only.</summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="teamId">The team id.</param>
    /// <param name="language"><c>de</c> or <c>en</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The team's goals, or a classified error.</returns>
    Task<ApiResult<SharedGoalsResponse>> GetSharedGoalsAsync(string apiKey, long teamId, string language, CancellationToken ct);

    /// <summary>Reads the goals of a team via <c>GET /teams/{id}/team-goals?lang=</c> (<c>team-goals</c>, <c>teams:read</c>). Names members: memory only.</summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="teamId">The team id.</param>
    /// <param name="language"><c>de</c> or <c>en</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The team's goals with each character's state, or a classified error.</returns>
    Task<ApiResult<TeamGoalsResponse>> GetTeamGoalsAsync(string apiKey, long teamId, string language, CancellationToken ct);

    /// <summary>Sets an item as a goal of a team via <c>POST /teams/{id}/team-goals?lang=</c> (<c>team-goals</c>, <c>teams:write</c>).</summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="teamId">The team id.</param>
    /// <param name="request">The item.</param>
    /// <param name="language"><c>de</c> or <c>en</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The team's goals after it (also when the item was an open goal already), or a classified error (403: the right is missing; 409: 100 open goals).</returns>
    Task<ApiResult<TeamGoalsResponse>> AddTeamGoalAsync(string apiKey, long teamId, TeamGoalAddRequest request, string language, CancellationToken ct);

    /// <summary>
    /// Changes how many an open goal to collect asks for via <c>PATCH /teams/{id}/team-goals/{goalId}?lang=</c>
    /// (<c>team-goals-qty</c>, <c>teams:write</c>). Only the quantity goes from a key.
    /// </summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="teamId">The team id.</param>
    /// <param name="goalId">The goal of the team.</param>
    /// <param name="request">The new quantity.</param>
    /// <param name="language"><c>de</c> or <c>en</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The team's goals after it, or a classified error (403: the right is missing; 409: a goal to learn, unique or closed).</returns>
    Task<ApiResult<TeamGoalsResponse>> SetTeamGoalQtyAsync(string apiKey, long teamId, long goalId, TeamGoalQtyRequest request, string language, CancellationToken ct);

    /// <summary>Answers for a character via <c>PUT /teams/{id}/team-goals/{goalId}/marks?lang=</c> (<c>team-goals</c>, <c>teams:write</c>).</summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="teamId">The team id.</param>
    /// <param name="goalId">The goal of the team.</param>
    /// <param name="request">The character or placeholder and the answer, or <see langword="null"/> to take it back.</param>
    /// <param name="language"><c>de</c> or <c>en</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The team's goals after it, or a classified error (403: not allowed; 409: the goal is closed).</returns>
    Task<ApiResult<TeamGoalsResponse>> MarkTeamGoalAsync(string apiKey, long teamId, long goalId, TeamGoalMarkRequest request, string language, CancellationToken ct);

    /// <summary>Reads the relic catalog via <c>GET /relics?lang=</c> (server 1.5, public; the key counts the limit per account).</summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="language"><c>de</c> or <c>en</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The catalog, or a classified error.</returns>
    Task<ApiResult<RelicCatalogResponse>> GetRelicCatalogAsync(string apiKey, string language, CancellationToken ct);

    /// <summary>Reads a character's relic progress via <c>GET /me/relics</c> (server 1.5, <c>gear:read</c>).</summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="characterId">The caller's own character, or <see langword="null"/> for the account's active one.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The progress, or a classified error (404: not the caller's character).</returns>
    Task<ApiResult<MyRelicsResponse>> GetMyRelicsAsync(string apiKey, long? characterId, CancellationToken ct);

    /// <summary>Ticks or clears a relic stage via <c>PUT /me/relics</c> (server 1.5, <c>characters:write</c>).</summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="request">The tick.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The new progress, as <c>GET /me/relics</c> answers it.</returns>
    Task<ApiResult<MyRelicsResponse>> PutRelicTickAsync(string apiKey, RelicTickRequest request, CancellationToken ct);

    /// <summary>Reads the player's own times via <c>GET /me/availability</c> (server 1.5, <c>teams:read</c>).</summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The scopes, absences and teams.</returns>
    Task<ApiResult<MyAvailabilityResponse>> GetMyAvailabilityAsync(string apiKey, CancellationToken ct);

    /// <summary>Sets a week to a plan via <c>PUT /me/availability/weeks</c> (server 1.5, <c>teams:write</c>).</summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="request">The week and plan.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or a classified error.</returns>
    Task<ApiResult<bool>> PutAvailabilityWeekAsync(string apiKey, AvailabilityWeekRequest request, CancellationToken ct);

    /// <summary>"Not tonight" via <c>POST /me/availability/not-tonight</c> (server 1.5, <c>teams:write</c>); once per day and scope.</summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="request">One team, or every team.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or a classified error (429 beyond 30 absences an hour).</returns>
    Task<ApiResult<bool>> PostNotTonightAsync(string apiKey, NotTonightRequest request, CancellationToken ct);

    /// <summary>Deletes one of the player's own absences via <c>DELETE /me/availability/absences/{id}</c> (server 1.5).</summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="absenceId">The absence.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or a classified error.</returns>
    Task<ApiResult<bool>> DeleteMyAbsenceAsync(string apiKey, long absenceId, CancellationToken ct);

    /// <summary>Reads every open poll of the player's teams via <c>GET /me/polls</c> (server 1.5; 10 a minute).</summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The polls, newest first.</returns>
    Task<ApiResult<MyPollsResponse>> GetMyPollsAsync(string apiKey, CancellationToken ct);

    /// <summary>Answers a candidate via <c>PUT /teams/{id}/polls/{pid}/answer</c> (server 1.5); a null answer takes it back.</summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="teamId">The team.</param>
    /// <param name="pollId">The poll.</param>
    /// <param name="request">The candidate and answer.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or a classified error (400 for a closed poll or a chosen candidate).</returns>
    Task<ApiResult<bool>> PutPollAnswerAsync(string apiKey, long teamId, long pollId, PollAnswerRequest request, CancellationToken ct);

    /// <summary>Reads a team's week in numbers via <c>GET /teams/{id}/availability</c> (server 1.5).</summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="teamId">The team.</param>
    /// <param name="week">Any date of the week, or <see langword="null"/> for this week.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The week.</returns>
    Task<ApiResult<TeamAvailabilityResponse>> GetTeamAvailabilityAsync(string apiKey, long teamId, string? week, CancellationToken ct);

    /// <summary>Reads what waits in every team via <c>GET /me/waiting</c> (server 1.5; 10 a minute).</summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The counts per team.</returns>
    Task<ApiResult<MyWaitingResponse>> GetMyWaitingAsync(string apiKey, CancellationToken ct);

    /// <summary>Reads a team's change mark via <c>GET /teams/{id}/pulse</c> (server 1.5; 20 a minute per team).</summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="teamId">The team.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The mark and what waits.</returns>
    Task<ApiResult<TeamPulseResponse>> GetTeamPulseAsync(string apiKey, long teamId, CancellationToken ct);

    /// <summary>Sends drop reports via <c>POST /loot/reports</c> (server 1.5, <c>loot:report</c>; 20 an hour).</summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="request">The reports.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The 202 answer, or a classified error (409 intake closed, 413 too many, 429 limit).</returns>
    Task<ApiResult<ReportAck>> PostDropReportsAsync(string apiKey, DropReportRequest request, CancellationToken ct);

    /// <summary>Reads what the world database still wants placed via <c>GET /world/wanted</c> (server 1.5, <c>world:report</c>).</summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The lists and their version.</returns>
    Task<ApiResult<WorldWantedResponse>> GetWorldWantedAsync(string apiKey, CancellationToken ct);

    /// <summary>Sends spots via <c>POST /world/reports</c> (server 1.5, <c>world:report</c>; 20 an hour).</summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="request">The reports.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The 202 answer, or a classified error.</returns>
    Task<ApiResult<ReportAck>> PostWorldReportsAsync(string apiKey, WorldReportRequest request, CancellationToken ct);

    /// <summary>
    /// Reads the purchase advice for one set via <c>GET /me/advisor-options</c> (<c>gear:read</c>):
    /// the ranked deterministic steps, the pieces selectable per slot, and what the open slots still
    /// need in material. Computed server-side so the plugin and the web can never disagree, and so a
    /// tier rotation needs no plugin release.
    /// </summary>
    /// <param name="apiKey">The API key (must carry <c>gear:read</c>).</param>
    /// <param name="characterId">The caller's own server character id.</param>
    /// <param name="job">The job code.</param>
    /// <param name="target">The target set's apiPath / shortlink, read back from the set.</param>
    /// <param name="gearIndex">Optional gearset index, to disambiguate two sets of the same job.</param>
    /// <param name="sort">Ranking: <c>power</c> (default), <c>value</c> or <c>cheap</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The advice, or a classified error (404 when no gearset points at that target).</returns>
    Task<ApiResult<AdvisorOptionsResponse>> GetAdvisorOptionsAsync(
        string apiKey, long characterId, string job, string target, int? gearIndex, string? sort, CancellationToken ct);

    /// <summary>
    /// Reads the saved purchase plan ("Kaufberater") for one character + job + target set via
    /// <c>GET /me/advisor-plan</c> (<c>plans:read</c>). Own character only; a foreign character or an
    /// unknown set yields <c>data: null</c>, which is a normal "no plan yet", not an error.
    /// </summary>
    /// <param name="apiKey">The API key (must carry <c>plans:read</c>).</param>
    /// <param name="characterId">The caller's own server character id.</param>
    /// <param name="job">The job code (sent lower-case).</param>
    /// <param name="target">The target set's apiPath / shortlink, read back from the set.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The stored plan (possibly <see langword="null"/>), or a classified error.</returns>
    Task<ApiResult<AdvisorPlanResponse>> GetAdvisorPlanAsync(string apiKey, long characterId, string job, string target, CancellationToken ct);

    /// <summary>
    /// Saves a purchase plan via <c>PUT /me/advisor-plan</c> (<c>plans:write</c>, no CSRF). Only ever
    /// called on a deliberate user action — a plan is an explicit choice, not observed state.
    /// An empty item map clears the plan.
    /// </summary>
    /// <param name="apiKey">The API key (must carry <c>plans:write</c>; never logged — R22).</param>
    /// <param name="request">The plan to store.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The stored plan echo, or a classified error (403 scope / 404 foreign character).</returns>
    Task<ApiResult<AdvisorPlanResponse>> PutAdvisorPlanAsync(string apiKey, AdvisorPlanRequest request, CancellationToken ct);

    /// <summary>
    /// Drops a saved purchase plan via <c>DELETE /me/advisor-plan</c> (<c>plans:write</c>), so the view
    /// falls back to the advisor's recommendation. Idempotent — deleting a missing plan is a no-op.
    /// </summary>
    /// <param name="apiKey">The API key (must carry <c>plans:write</c>).</param>
    /// <param name="request">Which plan to drop.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success (2xx), or a classified error.</returns>
    Task<ApiResult<bool>> DeleteAdvisorPlanAsync(string apiKey, AdvisorPlanDeleteRequest request, CancellationToken ct);

    /// <summary>Reads the FFLogs mirror via <c>GET /teams/{id}/logs</c> (<c>teams:read</c>; best-effort).</summary>
    /// <param name="apiKey">The API key (must carry <c>teams:read</c>).</param>
    /// <param name="teamId">The team id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The logs (possibly a disconnected/empty state), or a classified error.</returns>
    Task<ApiResult<LogsResponse>> GetLogsAsync(string apiKey, long teamId, CancellationToken ct);

    /// <summary>Sets your own RSVP via <c>POST /teams/{id}/events/{eventId}/attendance</c> (<c>teams:write</c>).</summary>
    /// <param name="apiKey">The API key (must carry <c>teams:write</c>).</param>
    /// <param name="teamId">The team id.</param>
    /// <param name="eventId">The event id.</param>
    /// <param name="request">The occurrence date + new status.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>An ack, or a classified error (403 capability / 404 not a member).</returns>
    Task<ApiResult<StatusAck>> PostAttendanceAsync(string apiKey, long teamId, long eventId, AttendanceRequest request, CancellationToken ct);

    /// <summary>Reads absence ranges via <c>GET /teams/{id}/absences</c> (<c>teams:read</c>).</summary>
    /// <param name="apiKey">The API key (must carry <c>teams:read</c>).</param>
    /// <param name="teamId">The team id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Your own ranges (plus others' if you hold the right), or a classified error.</returns>
    Task<ApiResult<AbsencesResponse>> GetAbsencesAsync(string apiKey, long teamId, CancellationToken ct);

    /// <summary>Reports your own absence via <c>POST /teams/{id}/absences</c> (<c>teams:write</c>).</summary>
    /// <param name="apiKey">The API key (must carry <c>teams:write</c>).</param>
    /// <param name="teamId">The team id.</param>
    /// <param name="request">The date range + optional note.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The created id, or a classified error.</returns>
    Task<ApiResult<AbsenceCreateResponse>> PostAbsenceAsync(string apiKey, long teamId, AbsenceCreateRequest request, CancellationToken ct);

    /// <summary>Deletes your own absence via <c>DELETE /teams/{id}/absences/{absenceId}</c> (<c>teams:write</c>).</summary>
    /// <param name="apiKey">The API key (must carry <c>teams:write</c>).</param>
    /// <param name="teamId">The team id.</param>
    /// <param name="absenceId">The absence id (must be yours).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success (2xx), or a classified error (403/404).</returns>
    Task<ApiResult<bool>> DeleteAbsenceAsync(string apiKey, long teamId, long absenceId, CancellationToken ct);

    /// <summary>
    /// Reads what the inbox currently accepts via <c>GET /contact</c> — the topics that have a channel
    /// behind them, plus the direct contact details. No auth required.
    /// </summary>
    /// <remarks>
    /// Worth asking before offering a choice: a topic that has been switched off still looks fine to
    /// the player, and their report would fail with a <c>503</c> although they did nothing wrong.
    /// </remarks>
    /// <param name="apiKey">Optional key; the endpoint answers without one.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The open topics and contact details, or a classified error.</returns>
    Task<ApiResult<ContactInfoResponse>> GetContactInfoAsync(string? apiKey, CancellationToken ct);

    /// <summary>
    /// Sends a player-written report via <c>POST /contact</c> (bearer + <c>contact:write</c>) — the
    /// same inbox the website's contact form feeds.
    /// </summary>
    /// <remarks>
    /// Nothing is stored on the way: the report is delivered or it is not, so a failure must reach the
    /// player rather than being swallowed behind a "thank you". Only ever called because someone wrote
    /// something — never from an exception handler.
    /// </remarks>
    /// <param name="apiKey">The API key (must carry <c>contact:write</c>).</param>
    /// <param name="request">Subject, message, and the client's own account of its situation.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>An ack, or a classified error (401/403/400/429/503).</returns>
    Task<ApiResult<StatusAck>> PostContactAsync(string apiKey, ContactRequest request, CancellationToken ct);

    /// <summary>Reads the notification feed via <c>GET /notifications</c> (bearer).</summary>
    /// <param name="apiKey">The API key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The feed (newest first), or a classified error.</returns>
    Task<ApiResult<NotificationsResponse>> GetNotificationsAsync(string apiKey, CancellationToken ct);
}
