using System.Net;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Model;
using EorzeaArsenal.Serialization;

namespace EorzeaArsenal.Api;

/// <summary>
/// The single HTTP implementation of <see cref="IApiClient"/> (R10). Uses one shared, injected
/// <see cref="HttpClient"/> (P5); every call carries an explicit timeout <i>and</i> a
/// <see cref="CancellationToken"/>. Request/response <b>bodies are never logged</b> (R22) — only
/// status codes and the server <c>request_id</c> surface to the caller. TLS validation is left
/// to the platform default and is never disabled (P8).
/// </summary>
public sealed class ApiClient : IApiClient
{
    private const string JsonMediaType = "application/json";

    private readonly HttpClient _http;
    private readonly IApiSettings _settings;
    private readonly TimeSpan _requestTimeout;

    /// <summary>Creates the client.</summary>
    /// <param name="http">The shared, long-lived <see cref="HttpClient"/> (P5).</param>
    /// <param name="settings">Provides the user-configured base URL (P9).</param>
    /// <param name="requestTimeout">Optional per-request timeout (default 30s).</param>
    public ApiClient(HttpClient http, IApiSettings settings, TimeSpan? requestTimeout = null)
    {
        _http = http;
        _settings = settings;
        _requestTimeout = requestTimeout ?? TimeSpan.FromSeconds(30);
    }

    /// <summary>The plugin and its version, as the pairing's approval page shows them: <c>EorzeaArsenalPlugin/1.3.0</c>.</summary>
    public static ProductInfoHeaderValue PluginUserAgent { get; } = new("EorzeaArsenalPlugin", ProtocolConstants.PluginVersion);

    /// <inheritdoc />
    public async Task<ApiResult<DeviceCodeResponse>> RequestDeviceCodeAsync(CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Url("/device/code"));

        // Since server 1.5 the approval page shows which program asked ("Anfrage von: …"), so a player can tell
        // their own pairing from a link somebody else sent them.
        request.Headers.UserAgent.Add(PluginUserAgent);
        return await SendAsync<DeviceCodeResponse>(request, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<ApiResult<DeviceTokenResponse>> PollDeviceTokenAsync(string deviceCode, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Url("/device/token"))
        {
            Content = JsonBody(new DeviceTokenRequest { DeviceCode = deviceCode }),
        };

        // A 400 here is not a transport failure: it carries a terminal device-flow status
        // (expired|invalid|redeemed|denied). Surface it as a value so the poll loop can stop.
        return await SendAsync<DeviceTokenResponse>(request, ct, treatBadRequestAsValue: true).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<ApiResult<GearPushResult>> PushGearAsync(string apiKey, GearPayload payload, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, Url("/gear"))
        {
            Content = JsonBody(payload),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return await SendAsync<GearPushResult>(request, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<ApiResult<InventoryPushResult>> PushInventoryAsync(string apiKey, InventoryPayload payload, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Url("/inventory"))
        {
            Content = JsonBody(payload),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return await SendAsync<InventoryPushResult>(request, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<ApiResult<VersionResponse>> GetVersionAsync(string? apiKey, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Url("/version"));
        if (!string.IsNullOrEmpty(apiKey))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        }

        return await SendAsync<VersionResponse>(request, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<ApiResult<BisResponse>> GetBisAsync(string apiKey, string? cidHash, CancellationToken ct)
    {
        var path = "/gear/bis";
        if (!string.IsNullOrEmpty(cidHash))
        {
            path += "?cid_hash=" + Uri.EscapeDataString(cidHash);
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, Url(path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return await SendAsync<BisResponse>(request, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<ApiResult<GearSetsResponse>> GetGearSetsAsync(string apiKey, string? cidHash, CancellationToken ct)
    {
        var path = "/gear/sets";
        if (!string.IsNullOrEmpty(cidHash))
        {
            path += "?cid_hash=" + Uri.EscapeDataString(cidHash);
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, Url(path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return await SendAsync<GearSetsResponse>(request, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<ApiResult<JobTableResponse>> GetJobTableAsync(CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Url("/gear/jobs"));
        return await SendAsync<JobTableResponse>(request, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<ApiResult<KeyScopesResponse>> GetKeyScopesAsync(string apiKey, CancellationToken ct) =>
        GetAsync<KeyScopesResponse>("/device/key", apiKey, ct);


    /// <inheritdoc />
    public async Task<ApiResult<ReviewState>> GetReviewAsync(string apiKey, string characterId, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Url($"/gear/review?character_id={Uri.EscapeDataString(characterId)}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return await SendAsync<ReviewState>(request, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<ApiResult<ReviewDecisionResponse>> PostReviewDecisionAsync(
        string apiKey,
        string characterId,
        string stateToken,
        ReviewDecision decision,
        CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Url("/gear/review"))
        {
            Content = JsonBody(new ReviewDecisionRequest
            {
                CharacterId = characterId,
                StateToken = stateToken,
                Decision = decision,
            }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        // A 409 is not a failure here: it carries the same body plus what moved, which is the state to
        // render. Mapping it to an error would throw away the one thing that makes it actionable.
        return await SendAsync<ReviewDecisionResponse>(request, ct, treatConflictAsValue: true).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<ApiResult<ReviewAcceptResponse>> AcceptReviewMappingAsync(
        string apiKey,
        string characterId,
        string stateToken,
        IReadOnlyList<ReviewDecision> pairs,
        CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Url("/gear/review/accept"))
        {
            Content = JsonBody(new ReviewAcceptRequest
            {
                CharacterId = characterId,
                StateToken = stateToken,
                Pairs = pairs,
            }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return await SendAsync<ReviewAcceptResponse>(request, ct, treatConflictAsValue: true).ConfigureAwait(false);
    }
    /// <inheritdoc />
    public async Task<ApiResult<WeeklyResponse>> GetWeeklyAsync(string apiKey, string characterId, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Url(WeeklyPath(characterId)));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return await SendAsync<WeeklyResponse>(request, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<ApiResult<WeeklyPushResult>> PutWeeklyAsync(string apiKey, string characterId, WeeklyPayload payload, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, Url(WeeklyPath(characterId)))
        {
            Content = JsonBody(payload),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return await SendAsync<WeeklyPushResult>(request, ct).ConfigureAwait(false);
    }

    private static string WeeklyPath(string characterId) =>
        $"/characters/{Uri.EscapeDataString(characterId)}/weekly";

    // --- Teams companion --------------------------------------------------------------------------

    /// <inheritdoc />
    public Task<ApiResult<TeamsResponse>> GetTeamsAsync(string apiKey, CancellationToken ct) =>
        GetAsync<TeamsResponse>("/me/teams", apiKey, ct);

    /// <inheritdoc />
    public Task<ApiResult<CalendarResponse>> GetCalendarAsync(string apiKey, string? from, string? to, CancellationToken ct)
    {
        var query = new List<string>();
        if (!string.IsNullOrEmpty(from))
        {
            query.Add("from=" + Uri.EscapeDataString(from));
        }

        if (!string.IsNullOrEmpty(to))
        {
            query.Add("to=" + Uri.EscapeDataString(to));
        }

        var path = query.Count > 0 ? "/me/calendar?" + string.Join('&', query) : "/me/calendar";
        return GetAsync<CalendarResponse>(path, apiKey, ct);
    }

    /// <inheritdoc />
    public Task<ApiResult<MitSheetResponse>> GetMitSheetAsync(string apiKey, long teamId, long planId, CancellationToken ct) =>
        GetAsync<MitSheetResponse>($"/teams/{teamId}/mit/{planId}/sheet", apiKey, ct);

    /// <inheritdoc />
    public Task<ApiResult<ContentSheetResponse>> GetContentSheetAsync(string apiKey, long teamId, CancellationToken ct) =>
        GetAsync<ContentSheetResponse>($"/teams/{teamId}/content/sheet", apiKey, ct);

    /// <inheritdoc />
    public async Task<ApiResult<ResourceFile>> GetResourceFileAsync(string apiKey, long teamId, long resourceId, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Url($"/teams/{teamId}/resources/{resourceId}/file"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return await SendBytesAsync(request, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<ApiResult<FarmResponse>> GetFarmAsync(string apiKey, long teamId, CancellationToken ct) =>
        GetAsync<FarmResponse>($"/teams/{teamId}/farm", apiKey, ct);

    /// <inheritdoc />
    public Task<ApiResult<LineupResponse>> GetLineupAsync(string apiKey, long teamId, CancellationToken ct) =>
        GetAsync<LineupResponse>($"/teams/{teamId}/lineup", apiKey, ct);

    /// <inheritdoc />
    public Task<ApiResult<CoverageResponse>> GetCoverageAsync(string apiKey, long teamId, long eventId, string date, CancellationToken ct) =>
        GetAsync<CoverageResponse>(
            $"/teams/{teamId}/events/{eventId}/coverage?date={Uri.EscapeDataString(date)}", apiKey, ct);

    /// <inheritdoc />
    public async Task<ApiResult<InviteResponse>> CreateInviteAsync(string apiKey, long teamId, InviteRequest request, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, Url($"/teams/{teamId}/invite"))
        {
            Content = JsonBody(request),
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return await SendAsync<InviteResponse>(message, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<ApiResult<ObtainResponse>> GetGearObtainAsync(string apiKey, IReadOnlyCollection<long> itemIds, CancellationToken ct)
    {
        var ids = string.Join(',', itemIds);
        return GetAsync<ObtainResponse>($"/gear/obtain?item_ids={Uri.EscapeDataString(ids)}", apiKey, ct);
    }

    /// <inheritdoc />
    public Task<ApiResult<HoldingsResponse>> GetHoldingsAsync(
        string apiKey, IReadOnlyCollection<long> itemIds, long? characterId, bool breakdown, CancellationToken ct)
    {
        var query = "item_ids=" + Uri.EscapeDataString(string.Join(',', itemIds));
        if (characterId is { } id and > 0)
        {
            query += $"&character_id={id}";
        }

        if (breakdown)
        {
            query += "&breakdown=1";
        }

        return GetAsync<HoldingsResponse>($"/me/holdings?{query}", apiKey, ct);
    }

    /// <inheritdoc />
    public Task<ApiResult<TrackedItemsResponse>> GetTrackedItemsAsync(string apiKey, CancellationToken ct) =>
        GetAsync<TrackedItemsResponse>("/gear/tracked-items", apiKey, ct);

    /// <inheritdoc />
    public async Task<ApiResult<TomeBalanceResponse>> PutTomeBalanceAsync(string apiKey, long characterId, int balance, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, Url("/me/tome-balance"))
        {
            Content = JsonBody(new TomeBalanceRequest { Balance = balance, CharacterId = characterId }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return await SendAsync<TomeBalanceResponse>(request, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<ApiResult<CurrencyStockResult>> PushCurrenciesAsync(string apiKey, CurrencyStockRequest request, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, Url("/inventory/currencies"))
        {
            Content = JsonBody(request),
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return await SendAsync<CurrencyStockResult>(message, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<ApiResult<RelicCatalogResponse>> GetRelicCatalogAsync(string apiKey, string language, CancellationToken ct) =>
        GetAsync<RelicCatalogResponse>($"/relics?lang={Uri.EscapeDataString(language)}", apiKey, ct);

    /// <inheritdoc />
    public Task<ApiResult<MyGoalsResponse>> GetMyGoalsAsync(string apiKey, string cidHash, string language, CancellationToken ct) =>
        GetAsync<MyGoalsResponse>($"/me/goals?cid_hash={Uri.EscapeDataString(cidHash)}&lang={Uri.EscapeDataString(language)}", apiKey, ct);

    /// <inheritdoc />
    public Task<ApiResult<MyGoalsResponse>> AddGoalAsync(string apiKey, GoalAddRequest request, string language, CancellationToken ct) =>
        SendJsonAsync<GoalAddRequest, MyGoalsResponse>(HttpMethod.Post, $"/me/goals?lang={Uri.EscapeDataString(language)}", apiKey, request, ct);

    /// <inheritdoc />
    public Task<ApiResult<MyGoalsResponse>> SetGoalTeamsAsync(string apiKey, long goalId, GoalTeamsRequest request, string language, CancellationToken ct) =>
        SendJsonAsync<GoalTeamsRequest, MyGoalsResponse>(HttpMethod.Put, $"/me/goals/{goalId}/teams?lang={Uri.EscapeDataString(language)}", apiKey, request, ct);

    /// <inheritdoc />
    public Task<ApiResult<MyGoalsResponse>> ClearDoneGoalsAsync(string apiKey, GoalClearDoneRequest request, string language, CancellationToken ct) =>
        SendJsonAsync<GoalClearDoneRequest, MyGoalsResponse>(HttpMethod.Post, $"/me/goals/clear-done?lang={Uri.EscapeDataString(language)}", apiKey, request, ct);

    /// <inheritdoc />
    public async Task<ApiResult<MyGoalsResponse>> RemoveGoalAsync(string apiKey, long goalId, string language, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(HttpMethod.Delete, Url($"/me/goals/{goalId}?lang={Uri.EscapeDataString(language)}"));
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return await SendAsync<MyGoalsResponse>(message, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<ApiResult<SharedGoalsResponse>> GetSharedGoalsAsync(string apiKey, long teamId, string language, CancellationToken ct) =>
        GetAsync<SharedGoalsResponse>($"/teams/{teamId}/goals?lang={Uri.EscapeDataString(language)}", apiKey, ct);

    /// <inheritdoc />
    public Task<ApiResult<TeamGoalsResponse>> GetTeamGoalsAsync(string apiKey, long teamId, string language, CancellationToken ct) =>
        GetAsync<TeamGoalsResponse>($"/teams/{teamId}/team-goals?lang={Uri.EscapeDataString(language)}", apiKey, ct);

    /// <inheritdoc />
    public Task<ApiResult<TeamGoalsResponse>> AddTeamGoalAsync(string apiKey, long teamId, TeamGoalAddRequest request, string language, CancellationToken ct) =>
        SendJsonAsync<TeamGoalAddRequest, TeamGoalsResponse>(HttpMethod.Post, $"/teams/{teamId}/team-goals?lang={Uri.EscapeDataString(language)}", apiKey, request, ct);

    /// <inheritdoc />
    public Task<ApiResult<TeamGoalsResponse>> SetTeamGoalQtyAsync(string apiKey, long teamId, long goalId, TeamGoalQtyRequest request, string language, CancellationToken ct) =>
        SendJsonAsync<TeamGoalQtyRequest, TeamGoalsResponse>(HttpMethod.Patch, $"/teams/{teamId}/team-goals/{goalId}?lang={Uri.EscapeDataString(language)}", apiKey, request, ct);

    /// <inheritdoc />
    public Task<ApiResult<TeamGoalsResponse>> MarkTeamGoalAsync(string apiKey, long teamId, long goalId, TeamGoalMarkRequest request, string language, CancellationToken ct) =>
        SendJsonAsync<TeamGoalMarkRequest, TeamGoalsResponse>(HttpMethod.Put, $"/teams/{teamId}/team-goals/{goalId}/marks?lang={Uri.EscapeDataString(language)}", apiKey, request, ct);

    /// <inheritdoc />
    public Task<ApiResult<MyRelicsResponse>> GetMyRelicsAsync(string apiKey, long? characterId, CancellationToken ct) =>
        GetAsync<MyRelicsResponse>(characterId is { } id ? $"/me/relics?character_id={id}" : "/me/relics", apiKey, ct);

    /// <inheritdoc />
    public async Task<ApiResult<MyRelicsResponse>> PutRelicTickAsync(string apiKey, RelicTickRequest request, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(HttpMethod.Put, Url("/me/relics"))
        {
            Content = JsonBody(request),
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return await SendAsync<MyRelicsResponse>(message, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<ApiResult<MyAvailabilityResponse>> GetMyAvailabilityAsync(string apiKey, CancellationToken ct) =>
        GetAsync<MyAvailabilityResponse>("/me/availability", apiKey, ct);

    /// <inheritdoc />
    public Task<ApiResult<bool>> PutAvailabilityWeekAsync(string apiKey, AvailabilityWeekRequest request, CancellationToken ct) =>
        SendJsonVoidAsync(HttpMethod.Put, "/me/availability/weeks", apiKey, request, ct);

    /// <inheritdoc />
    public Task<ApiResult<bool>> PostNotTonightAsync(string apiKey, NotTonightRequest request, CancellationToken ct) =>
        SendJsonVoidAsync(HttpMethod.Post, "/me/availability/not-tonight", apiKey, request, ct);

    /// <inheritdoc />
    public async Task<ApiResult<bool>> DeleteMyAbsenceAsync(string apiKey, long absenceId, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(HttpMethod.Delete, Url($"/me/availability/absences/{absenceId}"));
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return await SendVoidAsync(message, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<ApiResult<MyPollsResponse>> GetMyPollsAsync(string apiKey, CancellationToken ct) =>
        GetAsync<MyPollsResponse>("/me/polls", apiKey, ct);

    /// <inheritdoc />
    public Task<ApiResult<bool>> PutPollAnswerAsync(string apiKey, long teamId, long pollId, PollAnswerRequest request, CancellationToken ct) =>
        SendJsonVoidAsync(HttpMethod.Put, $"/teams/{teamId}/polls/{pollId}/answer", apiKey, request, ct);

    /// <inheritdoc />
    public Task<ApiResult<TeamAvailabilityResponse>> GetTeamAvailabilityAsync(string apiKey, long teamId, string? week, CancellationToken ct) =>
        GetAsync<TeamAvailabilityResponse>(
            week is null ? $"/teams/{teamId}/availability" : $"/teams/{teamId}/availability?week={Uri.EscapeDataString(week)}", apiKey, ct);

    /// <inheritdoc />
    public Task<ApiResult<MyWaitingResponse>> GetMyWaitingAsync(string apiKey, CancellationToken ct) =>
        GetAsync<MyWaitingResponse>("/me/waiting", apiKey, ct);

    /// <inheritdoc />
    public Task<ApiResult<TeamPulseResponse>> GetTeamPulseAsync(string apiKey, long teamId, CancellationToken ct) =>
        GetAsync<TeamPulseResponse>($"/teams/{teamId}/pulse", apiKey, ct);

    /// <inheritdoc />
    public Task<ApiResult<AchievementsResponse>> PutAchievementsAsync(string apiKey, AchievementsRequest request, CancellationToken ct) =>
        SendJsonAsync<AchievementsRequest, AchievementsResponse>(HttpMethod.Put, "/me/achievements", apiKey, request, ct);

    /// <inheritdoc />
    public Task<ApiResult<UnlocksResult>> PutUnlocksAsync(string apiKey, UnlocksRequest request, CancellationToken ct) =>
        SendJsonAsync<UnlocksRequest, UnlocksResult>(HttpMethod.Put, "/me/unlocks", apiKey, request, ct);

    /// <inheritdoc />
    public Task<ApiResult<MyUnlocksResponse>> GetMyUnlocksAsync(string apiKey, string cidHash, CancellationToken ct) =>
        GetAsync<MyUnlocksResponse>($"/me/unlocks?cid_hash={Uri.EscapeDataString(cidHash)}", apiKey, ct);

    /// <inheritdoc />
    public Task<ApiResult<ReportAck>> PostDropReportsAsync(string apiKey, DropReportRequest request, CancellationToken ct) =>
        SendJsonAsync<DropReportRequest, ReportAck>(HttpMethod.Post, "/loot/reports", apiKey, request, ct);

    /// <inheritdoc />
    public Task<ApiResult<WorldWantedResponse>> GetWorldWantedAsync(string apiKey, CancellationToken ct) =>
        GetAsync<WorldWantedResponse>("/world/wanted", apiKey, ct);

    /// <inheritdoc />
    public Task<ApiResult<ReportAck>> PostWorldReportsAsync(string apiKey, WorldReportRequest request, CancellationToken ct) =>
        SendJsonAsync<WorldReportRequest, ReportAck>(HttpMethod.Post, "/world/reports", apiKey, request, ct);

    /// <summary>Sends a JSON body and reads a typed answer.</summary>
    private async Task<ApiResult<TResult>> SendJsonAsync<TBody, TResult>(HttpMethod method, string path, string apiKey, TBody body, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(method, Url(path))
        {
            Content = JsonBody(body),
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return await SendAsync<TResult>(message, ct).ConfigureAwait(false);
    }

    /// <summary>Sends a JSON body and takes any 2xx as success, ignoring the answer's body.</summary>
    private async Task<ApiResult<bool>> SendJsonVoidAsync<TBody>(HttpMethod method, string path, string apiKey, TBody body, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(method, Url(path))
        {
            Content = JsonBody(body),
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return await SendVoidAsync(message, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<ApiResult<AdvisorOptionsResponse>> GetAdvisorOptionsAsync(
        string apiKey, long characterId, string job, string target, int? gearIndex, string? sort, CancellationToken ct)
    {
        var query = $"character_id={characterId}" +
            $"&job={Uri.EscapeDataString(job)}" +
            $"&target={Uri.EscapeDataString(target)}";
        if (gearIndex is { } index)
        {
            query += $"&gear_index={index}";
        }

        if (!string.IsNullOrEmpty(sort))
        {
            query += $"&sort={Uri.EscapeDataString(sort)}";
        }

        return GetAsync<AdvisorOptionsResponse>($"/me/advisor-options?{query}", apiKey, ct);
    }

    /// <inheritdoc />
    public Task<ApiResult<AdvisorPlanResponse>> GetAdvisorPlanAsync(string apiKey, long characterId, string job, string target, CancellationToken ct)
    {
        var query = $"character_id={characterId}" +
            $"&job={Uri.EscapeDataString(job.ToLowerInvariant())}" +
            $"&target={Uri.EscapeDataString(target)}";
        return GetAsync<AdvisorPlanResponse>($"/me/advisor-plan?{query}", apiKey, ct);
    }

    /// <inheritdoc />
    public async Task<ApiResult<AdvisorPlanResponse>> PutAdvisorPlanAsync(string apiKey, AdvisorPlanRequest request, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(HttpMethod.Put, Url("/me/advisor-plan"))
        {
            Content = JsonBody(request),
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return await SendAsync<AdvisorPlanResponse>(message, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<ApiResult<bool>> DeleteAdvisorPlanAsync(string apiKey, AdvisorPlanDeleteRequest request, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(HttpMethod.Delete, Url("/me/advisor-plan"))
        {
            Content = JsonBody(request),
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return await SendVoidAsync(message, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<ApiResult<LogsResponse>> GetLogsAsync(string apiKey, long teamId, CancellationToken ct) =>
        GetAsync<LogsResponse>($"/teams/{teamId}/logs", apiKey, ct);

    /// <inheritdoc />
    public async Task<ApiResult<StatusAck>> PostAttendanceAsync(string apiKey, long teamId, long eventId, AttendanceRequest request, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, Url($"/teams/{teamId}/events/{eventId}/attendance"))
        {
            Content = JsonBody(request),
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return await SendAsync<StatusAck>(message, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<ApiResult<AbsencesResponse>> GetAbsencesAsync(string apiKey, long teamId, CancellationToken ct) =>
        GetAsync<AbsencesResponse>($"/teams/{teamId}/absences", apiKey, ct);

    /// <inheritdoc />
    public async Task<ApiResult<AbsenceCreateResponse>> PostAbsenceAsync(string apiKey, long teamId, AbsenceCreateRequest request, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, Url($"/teams/{teamId}/absences"))
        {
            Content = JsonBody(request),
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return await SendAsync<AbsenceCreateResponse>(message, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<ApiResult<bool>> DeleteAbsenceAsync(string apiKey, long teamId, long absenceId, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(HttpMethod.Delete, Url($"/teams/{teamId}/absences/{absenceId}"));
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return await SendVoidAsync(message, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<ApiResult<ContactInfoResponse>> GetContactInfoAsync(string? apiKey, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Url("/contact"));
        if (!string.IsNullOrEmpty(apiKey))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        }

        return await SendAsync<ContactInfoResponse>(request, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<ApiResult<StatusAck>> PostContactAsync(string apiKey, ContactRequest request, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, Url("/contact"))
        {
            Content = JsonBody(request),
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return await SendAsync<StatusAck>(message, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<ApiResult<NotificationsResponse>> GetNotificationsAsync(string apiKey, CancellationToken ct) =>
        GetAsync<NotificationsResponse>("/notifications", apiKey, ct);

    private async Task<ApiResult<T>> GetAsync<T>(string path, string apiKey, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Url(path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return await SendAsync<T>(request, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Goes on in the background. A read is often started from the game's frame or while a page is drawn, and what
    /// HTTP does before its first wait (connection, headers, the first use of everything) would be time of that frame.
    /// </summary>
    private static ConfiguredTaskAwaitable LeaveCallerAsync() => Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);

    /// <summary>Sends a request expecting raw bytes (a streamed file) rather than JSON.</summary>
    private async Task<ApiResult<ResourceFile>> SendBytesAsync(HttpRequestMessage request, CancellationToken ct)
    {
        await LeaveCallerAsync();
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(_requestTimeout);
        var endpoint = $"{request.Method} {request.RequestUri}";

        try
        {
            using var response = await _http
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);
                return ApiResult<ResourceFile>.Fail(MapError(response, body, endpoint));
            }

            var bytes = await response.Content.ReadAsByteArrayAsync(timeoutCts.Token).ConfigureAwait(false);
            var mime = response.Content.Headers.ContentType?.MediaType;
            return ApiResult<ResourceFile>.Ok(new ResourceFile { Bytes = bytes, Mime = mime });
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return ApiResult<ResourceFile>.Fail(new ApiError { Kind = ApiErrorKind.Network, Message = "The request timed out.", Endpoint = endpoint });
        }
        catch (HttpRequestException ex)
        {
            return ApiResult<ResourceFile>.Fail(new ApiError { Kind = ApiErrorKind.Network, Message = ex.Message, Endpoint = endpoint });
        }
    }

    /// <summary>Sends a request whose success carries no body (e.g. a DELETE); 2xx → <c>true</c>.</summary>
    private async Task<ApiResult<bool>> SendVoidAsync(HttpRequestMessage request, CancellationToken ct)
    {
        await LeaveCallerAsync();
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(_requestTimeout);
        var endpoint = $"{request.Method} {request.RequestUri}";

        try
        {
            using var response = await _http
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token)
                .ConfigureAwait(false);

            if (response.IsSuccessStatusCode)
            {
                return ApiResult<bool>.Ok(true);
            }

            var body = await response.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);
            return ApiResult<bool>.Fail(MapError(response, body, endpoint));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return ApiResult<bool>.Fail(new ApiError { Kind = ApiErrorKind.Network, Message = "The request timed out.", Endpoint = endpoint });
        }
        catch (HttpRequestException ex)
        {
            return ApiResult<bool>.Fail(new ApiError { Kind = ApiErrorKind.Network, Message = ex.Message, Endpoint = endpoint });
        }
    }

    private async Task<ApiResult<T>> SendAsync<T>(
        HttpRequestMessage request,
        CancellationToken ct,
        bool treatBadRequestAsValue = false,
        bool treatConflictAsValue = false)
    {
        await LeaveCallerAsync();
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(_requestTimeout);
        var endpoint = $"{request.Method} {request.RequestUri}";

        try
        {
            using var response = await _http
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token)
                .ConfigureAwait(false);

            var body = await response.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);

            if (response.IsSuccessStatusCode ||
                (treatBadRequestAsValue && response.StatusCode == HttpStatusCode.BadRequest) ||
                (treatConflictAsValue && response.StatusCode == HttpStatusCode.Conflict))
            {
                return Deserialize<T>(body, endpoint);
            }

            return ApiResult<T>.Fail(MapError(response, body, endpoint));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Caller-initiated cancellation: propagate.
            throw;
        }
        catch (OperationCanceledException)
        {
            return ApiResult<T>.Fail(new ApiError
            {
                Kind = ApiErrorKind.Network,
                Message = "The request timed out.",
                Endpoint = endpoint,
            });
        }
        catch (HttpRequestException ex)
        {
            // Note: ex.Message only; never the body (R22).
            return ApiResult<T>.Fail(new ApiError
            {
                Kind = ApiErrorKind.Network,
                Message = ex.Message,
                Endpoint = endpoint,
            });
        }
    }

    private static ApiResult<T> Deserialize<T>(string body, string endpoint)
    {
        try
        {
            var value = JsonSerializer.Deserialize<T>(body, EorzeaJson.Options);
            if (value is null)
            {
                return ApiResult<T>.Fail(new ApiError
                {
                    Kind = ApiErrorKind.Unexpected,
                    Message = "Empty response body.",
                    Endpoint = endpoint,
                });
            }

            return ApiResult<T>.Ok(value);
        }
        catch (JsonException ex)
        {
            // The exception message carries the JSON path + expected type (no values), which is
            // exactly what is needed to fix a shape mismatch and is safe to surface (R22).
            return ApiResult<T>.Fail(new ApiError
            {
                Kind = ApiErrorKind.Unexpected,
                Message = $"Could not parse the server response. {ex.Message}",
                Endpoint = endpoint,
            });
        }
    }

    private static ApiError MapError(HttpResponseMessage response, string body, string endpoint)
    {
        var kind = response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => ApiErrorKind.Unauthorized,
            HttpStatusCode.Forbidden => ApiErrorKind.Forbidden,
            HttpStatusCode.Conflict => ApiErrorKind.Conflict,
            HttpStatusCode.UnprocessableEntity => ApiErrorKind.Validation,
            HttpStatusCode.NotFound => ApiErrorKind.NotFound,
            HttpStatusCode.BadRequest => ApiErrorKind.BadRequest,
            HttpStatusCode.TooManyRequests => ApiErrorKind.RateLimited,
            _ => ApiErrorKind.Unexpected,
        };

        var problem = TryParseProblem(body);
        var retryAfter = response.Headers.RetryAfter?.Delta
            ?? (response.Headers.RetryAfter?.Date is { } date ? date - DateTimeOffset.UtcNow : null);

        return new ApiError
        {
            Kind = kind,
            StatusCode = (int)response.StatusCode,
            Message = problem?.Title ?? $"HTTP {(int)response.StatusCode}",
            Detail = problem?.Detail,
            TextDe = problem?.TextIn("de"),
            TextEn = problem?.TextIn("en"),
            RequestId = problem?.RequestId,
            Endpoint = endpoint,
            RetryAfter = retryAfter is { Ticks: > 0 } ? retryAfter : null,
            Code = problem?.Error,
            Jobs = problem?.Jobs,
            MissingScope = problem?.MissingScope,
            MissingCapability = problem?.MissingCapability,
            Reason = problem?.Reason,
        };
    }

    private static ProblemDetails? TryParseProblem(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<ProblemDetails>(body, EorzeaJson.Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static StringContent JsonBody<T>(T value)
    {
        var json = JsonSerializer.Serialize(value, EorzeaJson.Options);
        return new StringContent(json, Encoding.UTF8, JsonMediaType);
    }

    private string Url(string path) => $"{_settings.BaseUrl.TrimEnd('/')}{path}";


    private sealed class ReviewDecisionRequest
    {
        public required string CharacterId { get; init; }

        public required string StateToken { get; init; }

        public required ReviewDecision Decision { get; init; }
    }

    private sealed class ReviewAcceptRequest
    {
        public required string CharacterId { get; init; }

        public required string StateToken { get; init; }

        public required IReadOnlyList<ReviewDecision> Pairs { get; init; }
    }
    private sealed class DeviceTokenRequest
    {
        public required string DeviceCode { get; init; }
    }
}
