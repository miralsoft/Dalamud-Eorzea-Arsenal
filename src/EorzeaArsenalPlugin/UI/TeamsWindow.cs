using System.Globalization;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;
using Dalamud.Utility;
using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Core;
using EorzeaArsenal.Gear;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;
using EorzeaArsenal.Plugin.Configuration;
using EorzeaArsenal.Plugin.Services;
using LuminaAction = Lumina.Excel.Sheets.Action;

namespace EorzeaArsenal.Plugin.UI;

/// <summary>
/// The Teams companion window: per-team mit cheat sheets (a time-axis timeline), the content hub, the
/// who-needs-what farm, FFLogs and own-absence management. The calendar lives in its own cross-team
/// window. Purely renders server-authoritative data via <see cref="TeamsService"/> (R8/R9); links open
/// in the browser and large images open in a dedicated window.
/// </summary>
public sealed partial class TeamsWindow : Window, IDisposable
{
    private static readonly Vector4 Green = new(0.4f, 0.8f, 0.4f, 1f);
    private static readonly Vector4 Red = new(0.9f, 0.4f, 0.4f, 1f);
    private static readonly Vector4 Yellow = new(0.9f, 0.8f, 0.3f, 1f);
    private static readonly Vector4 Dim = new(0.65f, 0.65f, 0.65f, 1f);

    private readonly PluginConfig _config;
    private readonly ConfigStore _store;
    private readonly Localizer _localizer;
    private readonly SourcingView _sourcing;
    private readonly ObtainService _obtain;
    private readonly IWorldActions _world;
    private readonly HoldingsService _holdings;

    // The player's own server character id, so a farm row of theirs can be told from a teammate's.
    private readonly Func<long?> _myCharacterId;
    private readonly HashSet<long> _farmObtainRequested = [];
    private readonly TeamsService _teams;
    private readonly ITextureProvider _textures;
    private readonly IDataManager _data;
    private readonly IPlayerState _playerState;
    private readonly ILog _log;
    private readonly Action _save;
    private readonly Action _openConfig;
    private readonly Action<long, long, string?> _openImage;
    private readonly Action<string> _ownChatNotice;

    private readonly Slot<TeamsResponse> _teamsSlot = new();
    private readonly Slot<MitSheetResponse> _mitSlot = new();
    private readonly Slot<ContentSheetResponse> _contentSlot = new();
    private readonly Slot<FarmResponse> _farmSlot = new();
    private readonly Slot<LogsResponse> _logsSlot = new();
    private readonly Slot<AbsencesResponse> _absenceSlot = new();
    private readonly Func<string, bool> _hasFeature;
    private readonly TimesView _timesView;

    // Both carry the names of team members. They live here and nowhere else: never persisted, and dropped
    // together with every other team read the moment the key is gone.
    private readonly Slot<LineupResponse> _lineupSlot = new();
    private readonly Slot<CoverageResponse> _coverageSlot = new();

    // The team's shared goals (server 1.5) name members and characters too: memory only, like the line-up.
    private readonly Slot<SharedGoalsResponse> _goalsSlot = new();

    // The goals of the team (team-goals) name members and characters too: memory only.
    private readonly Slot<TeamGoalsResponse> _teamGoalsSlot = new();
    private readonly GoalsService _goals;

    // A team's goals were written elsewhere (the context menu, the goals view): read them again when drawn.
    private volatile bool _teamGoalsChanged;
    private readonly Func<IReadOnlySet<long>> _ownCharacters;
    private readonly GoalQuantityWindow _quantity;
    private readonly Func<uint, bool> _countedInNumbers;
    private readonly Func<uint, bool> _isCurrency;
    private readonly GoalItemActions _goalActions;

    // A write on the team's goals from this tab ("Menge ändern", "Als Teamziel festlegen") and what it answered.
    private volatile bool _boardWriting;
    private volatile string? _boardMessage;
    private volatile bool _boardMessageGood;
    private readonly CancellationTokenSource _boardCts = new();
    private readonly TeamGoalWidgets _teamGoalWidgets;

    // The one date whose coverage is unfolded, as "team|event|date", or null. One at a time: the list of
    // dates is long, and several unfolded panels would push the rest of it off the screen.
    private string? _coverageOpen;

    // Whether a key was present on the last frame, so its disappearance can be noticed once and the team
    // reads dropped with it rather than lingering in memory behind the "not connected" hint.
    private bool _hadKey;

    // The invitation panel. The link is a secret: it lives in this one field while the panel shows it, is
    // never logged or persisted, and is dropped on close, on a team switch and on disconnect.
    private bool _inviteOpen;
    private int _inviteUses = InviteRequest.DefaultUses;
    private int _inviteDays = InviteRequest.DefaultDays;
    private volatile bool _inviteBusy;
    private volatile string? _inviteLink;
    private volatile string? _inviteError;

    private int _teamIndex;
    private int _planIndex;
    private string? _selectedJob;
    private string _mitPlanKey = string.Empty;
    private bool[] _phaseChecked = [];
    private bool _tagRaidwide = true;
    private bool _tagTankbuster = true;
    private bool _tagOther;
    private bool _showAllJobs;
    private string _activeTab = "mit";
    private string? _selectTab;
    private string _activeQuery = string.Empty;

    /// <summary>
    /// Draws the team calendar as one more tab (2.0: the calendar is a tab of the Teams page, not a
    /// window of its own). Null leaves the tab out.
    /// </summary>
    public Action? DrawCalendarTab { get; set; }

    /// <summary>Brings the calendar tab to the front the next time the tabs are drawn.</summary>
    public void SelectCalendarTab() => _selectTab = "kalender";

    private string _absFrom = DateTime.UtcNow.ToString("yyyy-MM-dd");
    private string _absTo = DateTime.UtcNow.ToString("yyyy-MM-dd");
    private string _absNote = string.Empty;
    private bool _absWholeDay = true;
    private string _absFromTime = "19:00";
    private string _absToTime = "23:00";
    private string _absLevel = AbsenceRules.LevelAway;
    private long _editingAbsenceId;
    private volatile string? _actionMessage;
    private string? _absenceError;

    /// <summary>Creates the Teams window.</summary>
    /// <param name="config">Live config.</param>
    /// <param name="store">Token/base-URL store.</param>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="teams">The teams service (reads + writes; holds the key).</param>
    /// <param name="textures">Texture provider (skill icons).</param>
    /// <param name="data">Excel data (resolves skill icons from action ids).</param>
    /// <param name="playerState">Local player (current job for the mit-sheet preselection).</param>
    /// <param name="log">Diagnostics sink.</param>
    /// <param name="save">Persists config (remembered team/job/filters).</param>
    /// <param name="openConfig">Opens the settings window.</param>
    /// <param name="world">Game actions (owned counts, open the map at a vendor) for the farm sourcing.</param>
    /// <param name="obtain">Chain-complete "how to get it" sourcing, to enrich the farm's own routes.</param>
    /// <param name="holdings">Server-side owned counts (retainers included) for the farm's have/need.</param>
    /// <param name="myCharacterId">
    /// The player's own server character id, so a farm row belonging to them can be told apart from a
    /// teammate's — only their own may be measured against what the plugin can see.
    /// </param>
    /// <param name="openImage">Opens a content-hub image in the image window (teamId, resourceId, title).</param>
    /// <param name="ownChatNotice">
    /// Writes one line into the player's own chat log, which nobody else sees. Used to confirm a copied
    /// invitation link, and never with the link in it.
    /// </param>
    /// <param name="hasFeature">Whether the server lists a feature in <c>features</c> of <c>GET /version</c>.</param>
    /// <param name="waiting">What waits in the teams (server 1.5), expired after an answer in the times tab.</param>
    /// <param name="goals">The goals service: reads the goals of a team and sends the answers (<c>team-goals</c>).</param>
    /// <param name="ownCharacters">The server ids of the characters this machine knows as the player's own.</param>
    /// <param name="quantity">Asks how many each character is to have, for "Menge ändern" and "Als Teamziel festlegen".</param>
    /// <param name="countedInNumbers">Whether an item is collected in numbers, so a goal of the team on it has a quantity.</param>
    /// <param name="isCurrency">Whether an item is gil or a currency, never a goal of a team.</param>
    /// <param name="goalActions">The goal entries of an item's right-click, shared with the game's context menu.</param>
    public TeamsWindow(
        PluginConfig config,
        ConfigStore store,
        Localizer localizer,
        TeamsService teams,
        ITextureProvider textures,
        IDataManager data,
        IPlayerState playerState,
        IWorldActions world,
        ObtainService obtain,
        HoldingsService holdings,
        Func<long?> myCharacterId,
        ILog log,
        Action save,
        Action openConfig,
        Action<long, long, string?> openImage,
        Action<string> ownChatNotice,
        Func<string, bool> hasFeature,
        WaitingCounter waiting,
        GoalsService goals,
        Func<IReadOnlySet<long>> ownCharacters,
        GoalQuantityWindow quantity,
        Func<uint, bool> countedInNumbers,
        Func<uint, bool> isCurrency,
        GoalItemActions goalActions)
        : base("Eorzea Arsenal · Teams###EorzeaArsenalTeams")
    {
        _hasFeature = hasFeature;
        _quantity = quantity;
        _countedInNumbers = countedInNumbers;
        _isCurrency = isCurrency;
        _goalActions = goalActions;
        _goals = goals;
        _goals.TeamGoalsChanged += OnTeamGoalsChanged;
        _ownCharacters = ownCharacters;
        _teamGoalWidgets = new TeamGoalWidgets(localizer, goals, AppUrl, OpenExternal, log);
        _timesView = new TimesView(localizer, teams, waiting, hasFeature, path => OpenApp(path), log);
        _myCharacterId = myCharacterId;
        _config = config;
        _store = store;
        _localizer = localizer;
        _sourcing = new SourcingView(localizer, world, obtain, holdings);
        _obtain = obtain;
        _world = world;
        _holdings = holdings;
        _teams = teams;
        _textures = textures;
        _data = data;
        _playerState = playerState;
        _log = log;
        _save = save;
        _openConfig = openConfig;
        _openImage = openImage;
        _ownChatNotice = ownChatNotice;

        // The tabs manage their own scroll (mit = table, others = child), so the window itself never
        // shows a second scrollbar.
        Flags = ImGuiWindowFlags.NoScrollbar;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(620, 460),
            MaximumSize = new Vector2(1600, 1300),
        };
    }

    private string T(string key) => _localizer.Get(key);

    private bool German => _localizer.Language == Localizer.German;

    /// <inheritdoc />
    public override void Draw()
    {
        // Disconnecting drops every team read, not only the new ones. The line-up and the coverage carry
        // member names and the farm always did; none of it belongs in memory once there is no key to have
        // asked for it with.
        var hasKey = _store.HasKey;
        if (_hadKey && !hasKey)
        {
            ForgetTeamReads();
        }

        _hadKey = hasKey;

        if (!hasKey || !_config.Enabled || !_config.SyncTeams)
        {
            using (ImRaii.PushColor(ImGuiCol.Text, Dim))
            {
                ImGui.TextWrapped(T(LocKeys.TeamsDisabledHint));
            }

            ImGui.Spacing();
            if (ImGui.Button(T(LocKeys.OpenSettings)))
            {
                _openConfig();
            }

            return;
        }

        if (_teams.LastOutcome == TeamsPollOutcome.ScopeMissing)
        {
            ImGui.TextColored(Yellow, T(LocKeys.TeamsScopeHint));
            ImGui.Spacing();
        }

        DrawHeader();

        using var tabBar = ImRaii.TabBar("##eaTeamsTabs");
        if (!tabBar)
        {
            return;
        }

        Tab(LocKeys.TeamsTabEvents, "termine", DrawEvents);
        if (DrawCalendarTab is { } drawCalendar)
        {
            Tab(LocKeys.TeamsCalendarOpen, "kalender", drawCalendar);
        }

        // Times and polls (server 1.5): only where the server lists them, so an older server never shows
        // a tab whose every read would answer 404.
        if (_timesView.Offered && CurrentTeam() is { } timesTeam)
        {
            Tab(LocKeys.TeamsTabTimes, "zeiten", () => _timesView.Draw(timesTeam.Id));
        }

        // Only where the server sends the line-up summary. A server before 1.4 answers the line-up read with
        // a 404, which this window would have to render as "not a member of this team": false, and alarming
        // to a member reading it. The field's presence is the test, agreed with the server side, not a
        // version number.
        if (ServesLineup(CurrentTeam()))
        {
            Tab(LocKeys.TeamsTabLineup, "overview", DrawLineup);
        }
        Tab(LocKeys.TeamsTabMit, "mit", DrawMit);
        Tab(LocKeys.TeamsTabContent, "inhalte", DrawContent);
        // The shared goals: only where the server offers the goals to read.
        if (_hasFeature(FeatureNames.GoalsProgress))
        {
            Tab(LocKeys.TeamsTabGoals, "ziele", DrawGoals);
        }

        Tab(LocKeys.TeamsTabFarm, "farm", DrawFarm);
        Tab(LocKeys.TeamsTabLogs, "logs", DrawLogs);
        Tab(LocKeys.TeamsTabAbsence, "termine", DrawAbsence);
    }

    private void Tab(string key, string slug, Action body)
    {
        var flags = ImGuiTabItemFlags.None;
        if (_selectTab == slug)
        {
            flags = ImGuiTabItemFlags.SetSelected;
            _selectTab = null;
        }

        // Identified by the text key, not the visible text (which follows the language) and not the slug
        // (events and absences share one).
        using var tab = ImRaii.TabItem($"{T(key)}###{key}", flags);
        if (!tab)
        {
            return;
        }

        // Opening the times tab is when the contract says to read the polls.
        if (slug == "zeiten" && _activeTab != slug)
        {
            _timesView.Invalidate();
        }

        // And opening the goals tab is when the contract says to read the shared goals.
        if (slug == "ziele" && _activeTab != slug)
        {
            _goalsSlot.Reset();
            _teamGoalsSlot.Reset();
            _teamGoalWidgets.Reset();
            _boardMessage = null;
        }

        // The header's "Saved." belongs to the tab it answered; carried into another tab it stood beside that
        // tab's own message as a second "Saved.".
        if (_activeTab != slug)
        {
            _actionMessage = null;
        }

        _activeTab = slug;
        // Tabs that can preselect something on the web page set this while drawing.
        _activeQuery = string.Empty;
        ImGui.Spacing();
        body();
        ImGui.Spacing();
    }

    // --- Header: team picker + refresh + help + open-in-web ---------------------------------------

    private void DrawHeader()
    {
        EnsureTeams();
        var teams = _teamsSlot.Value?.Data ?? [];
        if (teams.Count > 0)
        {
            if (_teamIndex >= teams.Count)
            {
                _teamIndex = 0;
            }

            if (_config.TeamsLastTeamId != 0)
            {
                var idx = teams.FindIndex(t => t.Id == _config.TeamsLastTeamId);
                if (idx >= 0)
                {
                    _teamIndex = idx;
                    _config.TeamsLastTeamId = 0;
                }
            }

            // The short form of what each team still needs rides on its entry, so the whole list can be read
            // without switching teams. The written-out form for the selected team follows below the row.
            var names = teams.Select(t => LineupText.TeamLabel(t.Name ?? $"#{t.Id}", t.LineupSummary, _localizer)).ToArray();

            // As wide as the longest entry needs (within reason): at a fixed 320 the summary was cut off.
            var longest = names.Length == 0 ? 0f : names.Max(n => ImGui.CalcTextSize(n).X);
            ImGui.SetNextItemWidth(Math.Clamp(longest + ImGui.GetFrameHeight() + (ImGui.GetStyle().FramePadding.X * 2f), 320f, 560f));
            var idxRef = _teamIndex;
            if (ImGui.Combo(T(LocKeys.TeamsTeamLabel), ref idxRef, names, names.Length))
            {
                _teamIndex = idxRef;
                _planIndex = 0;
                _selectedJob = null;
                _config.TeamsLastTeamId = teams[_teamIndex].Id;

                // A link belongs to the team it was made for; showing it under another would invite
                // somebody to the wrong team.
                CloseInvite();
                _coverageOpen = null;
                _save();
            }
        }
        else if (_teamsSlot.Loading)
        {
            ImGui.TextDisabled(T(LocKeys.TeamsLoading));
        }
        else if (_teamsSlot.Error is { } err)
        {
            ImGui.TextColored(Red, err);
        }
        else
        {
            ImGui.TextDisabled(T(LocKeys.TeamsNoTeams));
        }

        ImGui.SameLine();
        if (ImGui.Button(T(LocKeys.TeamsRefresh)))
        {
            RefreshAll();
        }

        ImGui.SameLine();
        if (CurrentTeam() is { } team && ImGui.Button(T(LocKeys.TeamsOpenWeb)))
        {
            // Open the page matching the active tab, preselecting whatever the tab currently shows.
            OpenApp($"/teams/{team.Id}/{_activeTab}{_activeQuery}");
        }

        ImGui.SameLine();
        if (ImGui.Button(T(LocKeys.TeamsHelp)))
        {
            OpenApp("/hilfe/plugin-sync");
        }

        // Written out for the team that is selected, and only while something is missing: a team that has
        // everything it needs gets no line at all, as the contract asks.
        if (CurrentTeam() is { } selected && LineupText.MissingDetail(selected.LineupSummary, _localizer) is { } need)
        {
            ImGui.TextColored(Yellow, need);
        }

        if (_actionMessage is { } msg)
        {
            ImGui.TextColored(Dim, msg);
        }

        ImGui.Separator();
    }

    /// <summary>Whether the server behind this team serves the Phase E line-up reads.</summary>
    /// <param name="team">The selected team, if any.</param>
    /// <returns><see langword="true"/> when the team list carried a line-up summary for it.</returns>
    /// <remarks>
    /// Read from a field rather than from a version, as the server side asked: the summary arrives together
    /// with the line-up and coverage endpoints in server 1.4, so its presence says those endpoints exist.
    /// </remarks>
    private static bool ServesLineup(TeamSummary? team) => team?.LineupSummary is not null;

    private TeamSummary? CurrentTeam()
    {
        var teams = _teamsSlot.Value?.Data;
        return teams is { Count: > 0 } && _teamIndex < teams.Count ? teams[_teamIndex] : null;
    }

    // --- Termine (per-team event list) ------------------------------------------------------------

    private void DrawEvents()
    {
        var team = CurrentTeam();
        if (team is null)
        {
            ImGui.TextDisabled(T(LocKeys.TeamsNoTeams));
            return;
        }

        var today = DateOnly.FromDateTime(DateTime.Now);
        var all = _teams.Calendar.Where(o => o.TeamId == team.Id).ToList();
        if (all.Count == 0)
        {
            ImGui.TextDisabled(T(LocKeys.TeamsNoEvents));
            return;
        }

        var pastCount = all.Count(o => IsPast(o.Date, today));
        if (pastCount > 0)
        {
            var showPast = _config.TeamsShowPastEvents;
            if (ImGui.Checkbox(_localizer.Get(pastCount == 1 ? LocKeys.TeamsShowPastOne : LocKeys.TeamsShowPast, pastCount), ref showPast))
            {
                _config.TeamsShowPastEvents = showPast;
                _save();
            }
        }

        ImGui.Separator();

        using var child = ImRaii.Child("##events", new Vector2(0, 0), false);
        if (!child)
        {
            return;
        }

        // The list gets long, so it is drawn at a configurable scale with zebra striping (R31).
        var scale = Math.Clamp(_config.TeamsEventTextScale, 1f, 1.6f);
        ImGui.SetWindowFontScale(scale);
        try
        {
            foreach (var group in all.GroupBy(o => o.EventId).OrderBy(g => g.Min(o => o.Date)))
            {
                DrawEventGroup(group.ToList(), today, scale);
            }
        }
        finally
        {
            ImGui.SetWindowFontScale(1f);
        }
    }

    private void DrawEventGroup(List<CalendarOccurrence> group, DateOnly today, float scale)
    {
        var occs = group
            .Where(o => _config.TeamsShowPastEvents || !IsPast(o.Date, today))
            .OrderBy(o => o.Date)
            .ThenBy(o => o.Time)
            .ToList();
        if (occs.Count == 0)
        {
            return;
        }

        var first = group[0];
        using var eid = ImRaii.PushId($"evgrp_{first.EventId}");
        var kind = string.Equals(first.Kind, "recurring", StringComparison.OrdinalIgnoreCase) ? T(LocKeys.TeamsRecurring) : T(LocKeys.TeamsSingle);
        var content = first.Contents is { Count: > 0 } ? string.Join(", ", first.Contents.Select(c => c.Name)) : first.ContentName;
        ImGui.TextColored(Yellow, first.Title ?? string.Empty);
        ImGui.SameLine();
        ImGui.TextDisabled($"· {kind}" + (string.IsNullOrEmpty(content) ? string.Empty : $" · {content}"));

        using var pad = ImRaii.PushStyle(ImGuiStyleVar.CellPadding, new Vector2(6f, 4f) * scale);

        // The table is closed after an unfolded date and opened again for the rest, so the coverage panel
        // sits directly under the row it belongs to with the whole width to itself. The columns are set up
        // identically each time, which makes the pieces read as one table.
        var segment = 0;
        if (!BeginOccurrenceTable(segment, scale))
        {
            return;
        }

        var tableOpen = true;
        try
        {
            for (var i = 0; i < occs.Count; i++)
            {
                if (!tableOpen)
                {
                    if (!BeginOccurrenceTable(++segment, scale))
                    {
                        return;
                    }

                    tableOpen = true;
                }

                var occ = occs[i];
                using (ImRaii.PushId($"occ_{occ.Date}"))
                {
                    DrawOccurrenceRow(occ, IsPast(occ.Date, today), scale, i % 2 == 1);
                }

                if (_coverageOpen is { } open && open == CoverageKey(occ))
                {
                    ImGui.EndTable();
                    tableOpen = false;
                    DrawCoveragePanel(occ, scale);
                }
            }
        }
        finally
        {
            if (tableOpen)
            {
                ImGui.EndTable();
            }
        }

        ImGui.Spacing();
    }

    /// <summary>Opens one piece of an event's date table, with the same columns every time.</summary>
    /// <param name="segment">Which piece this is, so each gets its own table id.</param>
    /// <param name="scale">The list's text scale.</param>
    /// <returns>Whether the table is open and has to be ended.</returns>
    private bool BeginOccurrenceTable(int segment, float scale)
    {
        if (!ImGui.BeginTable($"##occ{segment}", 4, ImGuiTableFlags.NoSavedSettings))
        {
            return false;
        }

        ImGui.TableSetupColumn("##st", ImGuiTableColumnFlags.WidthFixed, 14f * scale);
        // Room for "Away" beside the time too: without it the marker was cut to "Aw".
        var awayWidth = ImGui.CalcTextSize(T(LocKeys.TeamsAwayHere)).X + ImGui.GetStyle().ItemSpacing.X;
        ImGui.TableSetupColumn("##when", ImGuiTableColumnFlags.WidthFixed, ImGui.CalcTextSize("Mo., 00.00.0000    00:00-00:00").X + awayWidth);
        ImGui.TableSetupColumn("##cnt", ImGuiTableColumnFlags.WidthFixed, ImGui.CalcTextSize(_localizer.Get(LocKeys.TeamsAttendCounts, 88, 88, 88, 88)).X);
        ImGui.TableSetupColumn("##rsvp", ImGuiTableColumnFlags.WidthStretch);
        return true;
    }

    private static string CoverageKey(CalendarOccurrence occ) => $"{occ.TeamId}|{occ.EventId}|{occ.Date}";

    /// <summary>
    /// Who is in and who is missing on one date: the open positions, the unsure, the covered, and who could
    /// step in. Read when unfolded, all of it the server's.
    /// </summary>
    private void DrawCoveragePanel(CalendarOccurrence occ, float scale)
    {
        if (occ.Date is not { } date)
        {
            return;
        }

        Ensure(_coverageSlot, CoverageKey(occ), ct => _teams.GetCoverageAsync(occ.TeamId, occ.EventId, date, ct));

        using var indent = ImRaii.PushIndent(24f * scale);
        ImGui.Spacing();

        if (_coverageSlot.Loading)
        {
            ImGui.TextDisabled(T(LocKeys.TeamsLoading));
            ImGui.Spacing();
            return;
        }

        if (_coverageSlot.Error is { } err)
        {
            ImGui.TextColored(Red, err);
            ImGui.Spacing();
            return;
        }

        if (_coverageSlot.Value?.Data is not { } coverage)
        {
            return;
        }

        var open = coverage.Open ?? [];
        var unsure = coverage.Unsure ?? [];
        var covered = coverage.Covered ?? [];
        if (open.Count == 0 && unsure.Count == 0 && covered.Count == 0)
        {
            ImGui.TextColored(Green, T(LocKeys.TeamsCoverageAllFilled));
            ImGui.Spacing();
            return;
        }

        DrawCoverageSection(LocKeys.TeamsCoverageOpen, open, Red);
        DrawCoverageSection(LocKeys.TeamsCoverageUnsure, unsure, Yellow);
        DrawCoverageSection(LocKeys.TeamsCoverageCovered, covered, Green);

        // In the server's order, which puts the ones who fit the role of an open position first. It is not
        // re-sorted here: the website shows the same list in the same order.
        if (coverage.Suggestions is { Count: > 0 } suggestions)
        {
            ImGui.TextDisabled(T(LocKeys.TeamsCoverageSuggestions));
            using var inner = ImRaii.PushIndent();
            foreach (var s in suggestions)
            {
                var who = string.IsNullOrWhiteSpace(s.Member) ? s.Name : $"{s.Name} ({s.Member})";
                var jobs = s.Jobs is { Count: > 0 } j ? $" · {string.Join(", ", j)}" : string.Empty;
                ImGui.TextUnformatted($"{who}{jobs}");
                if (s.Matches)
                {
                    ImGui.SameLine();
                    ImGui.TextColored(Green, T(LocKeys.TeamsCoverageMatches));
                }
            }
        }

        // Putting somebody in stays on the website, and the button says so.
        if (open.Count > 0 && ImGui.SmallButton($"{T(LocKeys.TeamsCoverageSetSubstitute)}##sub"))
        {
            OpenApp($"/teams/{occ.TeamId}/termine?event={occ.EventId}&date={date}");
        }

        ImGui.Spacing();
    }

    private void DrawCoverageSection(string headingKey, List<CoverageEntry> entries, Vector4 colour)
    {
        if (entries.Count == 0)
        {
            return;
        }

        ImGui.TextColored(colour, T(headingKey));
        using var indent = ImRaii.PushIndent();
        foreach (var entry in entries)
        {
            DrawCoverageEntry(entry, colour);
        }
    }

    private void DrawOccurrenceRow(CalendarOccurrence occ, bool past, float scale, bool oddRow)
    {
        ImGui.TableNextRow();
        if (oddRow)
        {
            ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.055f)));
        }

        ImGui.TableNextColumn();
        var (status, _) = EventStatus(occ);
        var dot = 11f * scale;
        ImGui.ColorButton("##st", status, ImGuiColorEditFlags.NoTooltip | ImGuiColorEditFlags.NoInputs, new Vector2(dot, dot));

        ImGui.TableNextColumn();
        ImGui.AlignTextToFramePadding();
        var time = $"{occ.Time}" + (string.IsNullOrEmpty(occ.EndTime) ? string.Empty : $"–{occ.EndTime}");
        var signedOff = string.Equals(occ.OwnStatus, "no", StringComparison.OrdinalIgnoreCase);
        using (ImRaii.PushColor(ImGuiCol.Text, Dim, past || signedOff))
        {
            ImGui.TextUnformatted($"{LocalDate(occ.Date)}    {time}");
            if (signedOff)
            {
                var min = ImGui.GetItemRectMin();
                var max = ImGui.GetItemRectMax();
                var midY = (min.Y + max.Y) / 2f;
                ImGui.GetWindowDrawList().AddLine(new Vector2(min.X, midY), new Vector2(max.X, midY), ImGui.GetColorU32(ImGuiCol.Text));
            }
        }

        // Where the player's own absence is why the status reads "no", say so. Only on a "no": since the
        // server's rule of 2026-11-22 what the player said last counts, so an answer given after the absence
        // wins and the row then shows that answer, with nothing to explain.
        _timesView.EnsureTimes();
        if (signedOff && _timesView.Times is { } times &&
            AbsenceCoverage.AwayAt(times.Absences, occ.TeamId, occ.Date, occ.Time, occ.EndTime) is not null)
        {
            ImGui.SameLine();
            ImGui.TextColored(Red, T(LocKeys.TeamsAwayHere));
            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip(T(LocKeys.TeamsAwayHereHint));
            }
        }

        ImGui.TableNextColumn();
        ImGui.AlignTextToFramePadding();
        ImGui.TextDisabled(_localizer.Get(LocKeys.TeamsAttendCounts, occ.Yes, occ.Maybe, occ.No, occ.Total));

        ImGui.TableNextColumn();
        using (ImRaii.Disabled(past))
        {
            Rsvp(occ, "yes", LocKeys.TeamsRsvpYes, Green);
            ImGui.SameLine();
            Rsvp(occ, "maybe", LocKeys.TeamsRsvpMaybe, Yellow);
            ImGui.SameLine();
            Rsvp(occ, "no", LocKeys.TeamsRsvpNo, Red);
        }

        // Past occurrences stay linkable — the web page reveals them for a direct link.
        ImGui.SameLine();
        if (ImGui.SmallButton(T(LocKeys.TeamsOpenWeb)) && occ.Date is { } date)
        {
            OpenApp($"/teams/{occ.TeamId}/termine?event={occ.EventId}&date={date}");
        }

        // Who is in and who is missing, for dates still to come. A second press folds it again; pressing it
        // on another date moves the one unfolded panel there. Only where the server serves the line-up, for
        // the same reason as the tab: before 1.4 the coverage read answers 404.
        if (!past && ServesLineup(CurrentTeam()))
        {
            ImGui.SameLine();
            var key = CoverageKey(occ);
            var unfolded = _coverageOpen == key;
            // Yellow while unfolded. No arrow glyph: the game font does not reliably carry one, and a box
            // where an arrow was meant is worse than a colour.
            using var colour = ImRaii.PushColor(ImGuiCol.Text, Yellow, unfolded);
            if (ImGui.SmallButton($"{T(LocKeys.TeamsCoverageToggle)}##cov"))
            {
                _coverageOpen = unfolded ? null : key;
            }
        }
    }

    private void Rsvp(CalendarOccurrence occ, string status, string labelKey, Vector4 activeColor)
    {
        var isOwn = string.Equals(occ.OwnStatus, status, StringComparison.OrdinalIgnoreCase);
        using var color = ImRaii.PushColor(ImGuiCol.Text, activeColor, isOwn);
        var label = (isOwn ? "● " : string.Empty) + T(labelKey);
        if (ImGui.SmallButton($"{label}##rsvp_{status}") && occ.Date is { } date)
        {
            SetRsvp(occ.TeamId, occ.EventId, date, status);
        }
    }

    private void SetRsvp(long teamId, long eventId, string date, string status)
    {
        _actionMessage = T(LocKeys.TeamsWorking);
        _ = Task.Run(async () =>
        {
            try
            {
                var req = new AttendanceRequest { OccurrenceDate = date, Status = status };
                var res = await _teams.SetAttendanceAsync(teamId, eventId, req, CancellationToken.None).ConfigureAwait(false);
                _actionMessage = res.IsSuccess ? T(LocKeys.TeamsSaved) : Describe(res.Error);
                if (res.IsSuccess)
                {
                    _teams.RequestPoll(force: true);
                }
            }
            catch (Exception ex)
            {
                _log.Error($"RSVP failed: {ex.GetType().Name}.");
                _actionMessage = T(LocKeys.TeamsErrorGeneric);
            }
        });
    }

    private static (Vector4 Color, int Kind) EventStatus(CalendarOccurrence o)
    {
        if (o.No > 0)
        {
            return (new Vector4(0.9f, 0.4f, 0.4f, 1f), 2);
        }

        if (o.Total > 0 && o.Yes >= o.Total)
        {
            return (new Vector4(0.4f, 0.8f, 0.4f, 1f), 0);
        }

        return (new Vector4(0.9f, 0.8f, 0.3f, 1f), 1);
    }

    private static bool IsPast(string? isoDate, DateOnly today) =>
        DateOnly.TryParseExact(isoDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) && d < today;

    // --- Aufstellung (line-up) ---------------------------------------------------------------------
    //
    // Rendered, never computed. Every count, every gap and every open position is the server's, so the
    // plugin and the website cannot disagree about what a team needs.

    /// <summary>
    /// The team's goals tab: on a server with goals of a team (<c>team-goals</c>) first those, with every
    /// character's state and the answers, then what members show the team of their own goals.
    /// </summary>
    private void DrawGoals()
    {
        var team = CurrentTeam();
        if (team is null)
        {
            ImGui.TextDisabled(T(LocKeys.TeamsNoTeams));
            return;
        }

        var language = _localizer.Language == Localizer.German ? Localizer.German : Localizer.English;
        using var child = ImRaii.Child("##teamGoalsTab", Vector2.Zero, false);
        if (_hasFeature(FeatureNames.TeamGoals))
        {
            ImGui.TextColored(Yellow, T(LocKeys.TeamGoalsSection));
            ImGui.Spacing();
            DrawTeamGoalBoard(team, language);
            ImGui.Spacing();
            ImGui.Spacing();
            ImGui.TextColored(Yellow, T(LocKeys.SharedGoalsSection));
            ImGui.Spacing();
        }

        DrawSharedGoals(team, language);
    }

    /// <summary>
    /// The goals the team's members share (server 1.5): per item its first way's costs, then each member who
    /// wants it with what is done or what they hold of each cost. Read only; every number is the server's.
    /// A number the member keeps to themselves shows a lock, never a 0.
    /// </summary>
    private void DrawSharedGoals(TeamSummary team, string language)
    {
        Ensure(_goalsSlot, $"{team.Id.ToString(CultureInfo.InvariantCulture)}|{language}", ct => _teams.GetSharedGoalsAsync(team.Id, language, ct));
        if (_goalsSlot.Loading)
        {
            ImGui.TextDisabled(T(LocKeys.TeamsLoading));
            return;
        }

        if (_goalsSlot.Error is { } err)
        {
            ImGui.TextColored(Red, err);
            return;
        }

        if (_goalsSlot.Value?.Data is not { } goals)
        {
            return;
        }

        if (goals.Items.Count == 0)
        {
            ImGui.TextDisabled(T(LocKeys.TeamGoalsNone));
            return;
        }

        var culture = _localizer.Language == Localizer.German ? CultureInfo.GetCultureInfo("de-DE") : CultureInfo.GetCultureInfo("en-US");
        var size = ImGui.GetFrameHeight() * 1.4f;
        foreach (var entry in goals.Items)
        {
            var itemId = entry.Item?.Id ?? 0;
            using var id = ImRaii.PushId($"tg{itemId}");
            DrawGoalIcon(itemId, size);
            ImGui.SameLine();
            using (ImRaii.Group())
            {
                var name = GoalItemName(entry.Item?.Name, itemId);
                ImGui.TextUnformatted(name);
                _goalActions.DrawContextPopup(itemId, "##shareditem");
                DrawSetFromShared(team, entry, name, language);
                if (entry.Way is { Cost.Count: > 0 } way)
                {
                    var costs = string.Join(", ", way.Cost.Select(c => $"{c.Count.ToString("N0", culture)} {GoalItemName(c.Name, c.Id)}"));
                    ImGui.TextColored(Dim, _localizer.Get(LocKeys.TeamGoalCost, costs));
                }

                foreach (var want in entry.Wanted)
                {
                    DrawGoalWant(entry, want, culture);
                }
            }

            ImGui.Separator();
        }
    }

    private void DrawGoalWant(SharedGoalItem entry, SharedGoalWant want, CultureInfo culture)
    {
        var who = string.IsNullOrEmpty(want.Member) || want.Member == want.Character ? want.Character ?? string.Empty : $"{want.Character} ({want.Member})";
        ImGui.Bullet();
        ImGui.SameLine();
        ImGui.TextUnformatted(who);
        ImGui.SameLine();
        if (want.Done is { } done)
        {
            ImGui.TextColored(Green, done.By switch
            {
                "hand" => T(LocKeys.GoalDoneHand),
                "learned" => T(LocKeys.GoalDoneLearned),
                "held" => T(LocKeys.GoalDoneHeld),
                _ => string.Empty,
            });
            return;
        }

        if (want.Unused)
        {
            ImGui.TextColored(Green, T(LocKeys.GoalUnused));
            return;
        }

        // What the member holds of each cost, against what one costs: the server's numbers side by side. A cost
        // the member hides is left out by the server; the lock says so instead of a 0.
        var parts = new List<string>();
        var hidden = false;
        foreach (var cost in entry.Way?.Cost ?? [])
        {
            if (want.CostHave.FirstOrDefault(c => c.Id == cost.Id) is { } held)
            {
                parts.Add($"{held.Have.ToString("N0", culture)} / {cost.Count.ToString("N0", culture)} {GoalItemName(cost.Name, cost.Id)}");
            }
            else if (want.CountsHidden)
            {
                hidden = true;
            }
            else
            {
                parts.Add($"0 / {cost.Count.ToString("N0", culture)} {GoalItemName(cost.Name, cost.Id)}");
            }
        }

        if (want.Qty > 1)
        {
            if (want.Held is { } count)
            {
                parts.Insert(0, _localizer.Get(LocKeys.GoalHeldOf, count.ToString("N0", culture), want.Qty.ToString("N0", culture)));
            }
            else
            {
                hidden = true;
            }
        }

        if (parts.Count == 0 && hidden)
        {
            ImGui.TextColored(Dim, T(LocKeys.TeamGoalStateOpen));
            ImGui.SameLine();
        }
        else if (parts.Count > 0)
        {
            ImGui.TextColored(Dim, string.Join("  ·  ", parts));
            if (hidden)
            {
                ImGui.SameLine();
            }
        }

        if (hidden)
        {
            _teamGoalWidgets.DrawHidden();
        }
    }

    private void DrawGoalIcon(long itemId, float size)
    {
        var icon = itemId > 0 ? _data.GetExcelSheet<Lumina.Excel.Sheets.Item>()?.GetRowOrDefault((uint)itemId)?.Icon ?? 0 : 0;
        if (icon == 0)
        {
            ImGui.Dummy(new Vector2(size, size));
            return;
        }

        var wrap = _textures.GetFromGameIcon(new GameIconLookup((uint)icon)).GetWrapOrEmpty();
        ImGui.Image(wrap.Handle, new Vector2(size, size));
    }

    /// <summary>The server's name, or the game's where the server sends none (<c>#&lt;id&gt;</c>).</summary>
    private string GoalItemName(string? name, long itemId)
    {
        if (!string.IsNullOrEmpty(name) && !name.StartsWith('#'))
        {
            return name;
        }

        return itemId > 0 ? _data.GetExcelSheet<Lumina.Excel.Sheets.Item>()?.GetRowOrDefault((uint)itemId)?.Name.ExtractText() ?? string.Empty : string.Empty;
    }

    private void DrawLineup()
    {
        var team = CurrentTeam();
        if (team is null)
        {
            ImGui.TextDisabled(T(LocKeys.TeamsNoTeams));
            return;
        }

        Ensure(_lineupSlot, team.Id.ToString(CultureInfo.InvariantCulture), ct => _teams.GetLineupAsync(team.Id, ct));
        if (_lineupSlot.Loading)
        {
            ImGui.TextDisabled(T(LocKeys.TeamsLoading));
            return;
        }

        if (_lineupSlot.Error is { } err)
        {
            ImGui.TextColored(Red, err);
            return;
        }

        if (_lineupSlot.Value?.Data is not { } lineup)
        {
            return;
        }

        DrawInvite(team);
        DrawNextOpen(team, lineup.NextOpen);
        ImGui.Spacing();
        DrawRoles(lineup.Roles);
        DrawLineupCounts(lineup.Counts);
        DrawAllows(lineup.Allow);
        ImGui.Separator();
        DrawLineupCharacters(lineup.Characters);
    }

    /// <summary>
    /// The invitation link, for a player who may manage members in this team and for nobody else.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The button exists only when the server listed <c>manage_members</c> for this team. Without the list it
    /// does not exist either: offering an action and letting most members meet a 403 is the design this
    /// replaced, and reading the right from some other field happening to be present is the guess it
    /// replaced.
    /// </para>
    /// <para>
    /// The link is shown once and copied on request. Copying confirms in the player's own chat log without
    /// the link in the line, because the chat log ends up in log files and screenshots. Nothing is typed
    /// into the game's chat input.
    /// </para>
    /// </remarks>
    private void DrawInvite(TeamSummary team)
    {
        if (!team.Can(TeamCapability.ManageMembers))
        {
            return;
        }

        if (!_inviteOpen)
        {
            if (ImGui.SmallButton($"{T(LocKeys.TeamsInviteButton)}##invite"))
            {
                _inviteOpen = true;
                _inviteError = null;
            }

            ImGui.Spacing();
            return;
        }

        using var indent = ImRaii.PushIndent();
        if (_inviteLink is { } link)
        {
            ImGui.TextDisabled(T(LocKeys.TeamsInviteCreated));
            ImGui.TextColored(Green, link);
            if (ImGui.SmallButton($"{T(LocKeys.TeamsInviteCopy)}##invitecopy"))
            {
                ImGui.SetClipboardText(link);
                _ownChatNotice(T(LocKeys.TeamsInviteCopied));
            }

            ImGui.SameLine();
        }
        else
        {
            ImGui.SetNextItemWidth(110f);
            if (ImGui.InputInt($"{T(LocKeys.TeamsInviteUses)}##inviteuses", ref _inviteUses))
            {
                _inviteUses = Math.Clamp(_inviteUses, InviteRequest.MinUses, InviteRequest.MaxUsesLimit);
            }

            ImGui.SameLine();
            ImGui.SetNextItemWidth(110f);
            if (ImGui.InputInt($"{T(LocKeys.TeamsInviteDays)}##invitedays", ref _inviteDays))
            {
                _inviteDays = Math.Clamp(_inviteDays, InviteRequest.MinDays, InviteRequest.MaxDays);
            }

            using (ImRaii.Disabled(_inviteBusy))
            {
                if (ImGui.SmallButton($"{T(LocKeys.TeamsInviteCreate)}##invitecreate"))
                {
                    CreateInvite(team.Id);
                }
            }

            ImGui.SameLine();
        }

        if (ImGui.SmallButton($"{T(LocKeys.TeamsInviteClose)}##inviteclose"))
        {
            CloseInvite();
        }

        if (_inviteBusy)
        {
            ImGui.TextDisabled(T(LocKeys.TeamsWorking));
        }
        else if (_inviteError is { } error)
        {
            ImGui.TextColored(Red, error);
        }

        ImGui.Spacing();
    }

    private void CreateInvite(long teamId)
    {
        _inviteBusy = true;
        _inviteError = null;
        var request = InviteRequest.Link(_inviteUses, _inviteDays);
        _ = Task.Run(async () =>
        {
            try
            {
                var res = await _teams.CreateInviteAsync(teamId, request, CancellationToken.None).ConfigureAwait(false);
                if (res.IsSuccess && res.Value?.Link is { Length: > 0 } link)
                {
                    _inviteLink = link;
                }
                else
                {
                    // Status, endpoint and request id only. Never the body: on success it is the secret.
                    _log.Warning($"Invite failed: {res.Error?.Kind} (HTTP {res.Error?.StatusCode}) {res.Error?.Endpoint} req={res.Error?.RequestId}");
                    _inviteError = TeamErrors.DescribeInvite(res.Error, _localizer);
                }
            }
            catch (Exception ex)
            {
                _log.Error($"Invite failed: {ex.GetType().Name}.");
                _inviteError = T(LocKeys.TeamsErrorGeneric);
            }
            finally
            {
                _inviteBusy = false;
            }
        });
    }

    /// <summary>Closes the panel and lets go of the link.</summary>
    private void CloseInvite()
    {
        _inviteOpen = false;
        _inviteLink = null;
        _inviteError = null;
        _inviteUses = InviteRequest.DefaultUses;
        _inviteDays = InviteRequest.DefaultDays;
    }

    /// <summary>The first date in the next 60 days that leaves a position open, with what it leaves open.</summary>
    private void DrawNextOpen(TeamSummary team, OpenDate? next)
    {
        if (next is null)
        {
            ImGui.TextDisabled(T(LocKeys.TeamsLineupNoOpen));
            return;
        }

        ImGui.TextColored(Yellow, _localizer.Get(LocKeys.TeamsLineupNextOpen, next.Title ?? string.Empty, LocalDate(next.Date), next.Time ?? string.Empty));
        ImGui.SameLine();
        if (ImGui.SmallButton($"{T(LocKeys.TeamsOpenWeb)}##nextopen") && next.Date is { } date)
        {
            OpenApp($"/teams/{team.Id}/termine?event={next.EventId}&date={date}");
        }

        using var indent = ImRaii.PushIndent();
        foreach (var entry in next.Open ?? [])
        {
            DrawCoverageEntry(entry, Red);
        }
    }

    /// <summary>One line per role: the core against the target, and what the core lacks.</summary>
    private void DrawRoles(LineupRoles? roles)
    {
        if (roles is null)
        {
            return;
        }

        if (!ImGui.BeginTable("##lineuproles", 3, ImGuiTableFlags.NoSavedSettings | ImGuiTableFlags.SizingFixedFit))
        {
            return;
        }

        try
        {
            ImGui.TableSetupColumn("##role", ImGuiTableColumnFlags.WidthFixed);
            ImGui.TableSetupColumn("##core", ImGuiTableColumnFlags.WidthFixed);
            ImGui.TableSetupColumn("##detail", ImGuiTableColumnFlags.WidthStretch);
            DrawRoleRow(LocKeys.TeamsRoleTank, roles.Tank);
            DrawRoleRow(LocKeys.TeamsRoleHealer, roles.Healer);
            DrawRoleRow(LocKeys.TeamsRoleDps, roles.Dps);
        }
        finally
        {
            ImGui.EndTable();
        }
    }

    private void DrawRoleRow(string roleKey, LineupRole? role)
    {
        if (role is null)
        {
            return;
        }

        // Yellow while the core lacks somebody, green once it has what it needs, grey where the team sets
        // no target and there is nothing to measure against.
        var colour = role.Target <= 0 ? Dim : role.Missing > 0 ? Yellow : Green;

        ImGui.TableNextRow();
        ImGui.TableNextColumn();
        ImGui.TextColored(colour, T(roleKey));

        ImGui.TableNextColumn();
        ImGui.TextColored(colour, role.Target > 0
            ? _localizer.Get(LocKeys.TeamsLineupCoreOfTarget, role.Count, role.Target)
            : _localizer.Get(LocKeys.TeamsLineupCoreNoTarget, role.Count));

        ImGui.TableNextColumn();
        var parts = new List<string>(3);
        if (role.Jobs is { Count: > 0 } jobs)
        {
            parts.Add(_localizer.Get(LocKeys.TeamsLineupJobs, string.Join(", ", jobs)));
        }

        if (role.Positions is { Count: > 0 } positions)
        {
            parts.Add(_localizer.Get(LocKeys.TeamsLineupPositions, string.Join(", ", positions.Select(p => $"{p.Position} {p.Job}"))));
        }

        // "Missing from the core", never just "missing": a substitute may play the very job named here,
        // and the same job listed as missing directly above a character who plays it reads as a fault.
        if (role.NotPresent is { Count: > 0 } absent)
        {
            parts.Add(_localizer.Get(LocKeys.TeamsLineupNotPresent, string.Join(", ", absent)));
        }

        ImGui.TextWrapped(string.Join(" · ", parts));
    }

    /// <summary>Head counts on one line; the ones that are zero and say nothing are left out.</summary>
    private void DrawLineupCounts(LineupCounts? counts)
    {
        if (counts is null)
        {
            return;
        }

        var parts = new List<string>(5)
        {
            Count(counts.Members, LocKeys.TeamsLineupMembersOne, LocKeys.TeamsLineupMembersMany),
            Count(counts.Core, LocKeys.TeamsLineupCoreCountOne, LocKeys.TeamsLineupCoreCountMany),
            Count(counts.Substitutes, LocKeys.TeamsLineupSubsOne, LocKeys.TeamsLineupSubsMany),
        };

        if (counts.SharingNothing > 0)
        {
            parts.Add(Count(counts.SharingNothing, LocKeys.TeamsLineupSharingNothingOne, LocKeys.TeamsLineupSharingNothingMany));
        }

        // Shown because the server sent it, and read as nothing more. Its presence happens to follow the
        // right to manage members, but a right is not inferred from a field that is there or not: the team's
        // own capability list is what answers that question.
        if (counts.Pending is > 0 and var pending)
        {
            parts.Add(Count(pending, LocKeys.TeamsLineupPendingOne, LocKeys.TeamsLineupPendingMany));
        }

        ImGui.TextDisabled(string.Join(" · ", parts));
    }

    private void DrawAllows(LineupAllow? allow)
    {
        if (allow is null || (!allow.Blu && !allow.Bst))
        {
            return;
        }

        var jobs = new List<string>(2);
        if (allow.Blu)
        {
            jobs.Add(T(LocKeys.TeamsJobBlu));
        }

        if (allow.Bst)
        {
            jobs.Add(T(LocKeys.TeamsJobBst));
        }

        ImGui.TextDisabled(_localizer.Get(LocKeys.TeamsLineupAllows, string.Join(", ", jobs)));
    }

    /// <summary>Every character and placeholder, in the server's order, with what it is to the team.</summary>
    private void DrawLineupCharacters(List<LineupCharacter>? characters)
    {
        if (characters is not { Count: > 0 })
        {
            ImGui.TextDisabled(T(LocKeys.TeamsLineupNoCharacters));
            return;
        }

        if (!ImGui.BeginTable("##lineupchars", 5, ImGuiTableFlags.NoSavedSettings | ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingStretchProp))
        {
            return;
        }

        try
        {
            ImGui.TableSetupColumn(T(LocKeys.TeamsLineupColName));
            ImGui.TableSetupColumn(T(LocKeys.TeamsLineupColMember));
            ImGui.TableSetupColumn(T(LocKeys.TeamsLineupColPosition));
            ImGui.TableSetupColumn(T(LocKeys.TeamsLineupColJobs));
            ImGui.TableSetupColumn(T(LocKeys.TeamsLineupColStatus));
            ImGui.TableHeadersRow();

            foreach (var c in characters)
            {
                // Paused, blocked and set-less characters count for nothing in the line-up above, so they
                // are drawn dimmed here: present in the team, absent from its numbers.
                var dimmed = c.Paused || c.Blocked || c.SharesNothing;
                using var colour = ImRaii.PushColor(ImGuiCol.Text, Dim, dimmed);

                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                ImGui.TextUnformatted(c.IsPlaceholder
                    ? $"{c.Name} ({T(LocKeys.TeamsLineupPlaceholder)})"
                    : c.Name ?? string.Empty);
                ImGui.TableNextColumn();
                ImGui.TextUnformatted(c.Member ?? string.Empty);
                ImGui.TableNextColumn();
                ImGui.TextUnformatted(c.Position ?? string.Empty);
                ImGui.TableNextColumn();
                ImGui.TextUnformatted(c.Jobs is { Count: > 0 } jobs ? string.Join(", ", jobs) : string.Empty);
                ImGui.TableNextColumn();
                ImGui.TextUnformatted(CharacterStatus(c));
            }
        }
        finally
        {
            ImGui.EndTable();
        }
    }

    private string CharacterStatus(LineupCharacter c)
    {
        var parts = new List<string>(4) { T(c.IsCore ? LocKeys.TeamsLineupStatusCore : LocKeys.TeamsLineupStatusSub) };
        if (c.Paused)
        {
            parts.Add(T(LocKeys.TeamsLineupStatusPaused));
        }

        if (c.Blocked)
        {
            parts.Add(T(LocKeys.TeamsLineupStatusBlocked));
        }

        if (c.SharesNothing)
        {
            parts.Add(T(LocKeys.TeamsLineupStatusSharesNothing));
        }

        return string.Join(", ", parts);
    }

    /// <summary>A count in the singular or the plural, never with a bracketed suffix.</summary>
    private string Count(int n, string one, string many) => _localizer.Get(n == 1 ? one : many, n);

    /// <summary>
    /// One position of a coverage list: the position (or the name where there is none), who it is, and why
    /// it is open. The note only where the server sent it, which it does only for callers who may see it.
    /// </summary>
    private void DrawCoverageEntry(CoverageEntry entry, Vector4 colour)
    {
        var who = string.IsNullOrWhiteSpace(entry.Member) ? entry.Name : $"{entry.Name} ({entry.Member})";
        var head = string.IsNullOrWhiteSpace(entry.Position) ? who : $"{entry.Position} · {who}";

        var tail = new List<string>(2);
        if (Reason(entry.Reason) is { } reason)
        {
            tail.Add(reason);
        }

        if (!string.IsNullOrWhiteSpace(entry.Substitute))
        {
            tail.Add(_localizer.Get(LocKeys.TeamsCoverageBy, entry.Substitute));
        }

        ImGui.TextColored(colour, head ?? string.Empty);
        if (tail.Count > 0)
        {
            ImGui.SameLine();
            ImGui.TextDisabled(string.Join(", ", tail));
        }

        if (!string.IsNullOrWhiteSpace(entry.Note))
        {
            using var indent = ImRaii.PushIndent();
            ImGui.TextDisabled($"\"{entry.Note}\"");
        }
    }

    /// <summary>The reason in words; an unknown value is shown as sent rather than dropped.</summary>
    private string? Reason(string? reason) => reason switch
    {
        null or "" => null,
        "declined" => T(LocKeys.TeamsCoverageReasonDeclined),
        "absent" => T(LocKeys.TeamsCoverageReasonAbsent),
        "away" => T(LocKeys.TeamsCoverageReasonAway),
        _ => reason,
    };

    // --- Mit cheat sheet (time-axis timeline) -----------------------------------------------------

    private void DrawMit()
    {
        var team = CurrentTeam();
        if (team is null)
        {
            ImGui.TextDisabled(T(LocKeys.TeamsNoTeams));
            return;
        }

        var plans = team.MitPlans ?? [];
        if (plans.Count == 0)
        {
            ImGui.TextDisabled(T(LocKeys.TeamsNoPlan));
            return;
        }

        if (_planIndex >= plans.Count)
        {
            _planIndex = 0;
        }

        // Plan picker — show a real name (name -> boss -> #id).
        var planNames = plans.Select(PlanLabel).ToArray();
        ImGui.SetNextItemWidth(240f);
        var planRef = _planIndex;
        if (ImGui.Combo(T(LocKeys.TeamsPlanLabel), ref planRef, planNames, planNames.Length))
        {
            _planIndex = planRef;
            _selectedJob = null;
        }

        var plan = plans[_planIndex];
        _activeQuery = $"?plan={plan.Id}";
        ImGui.SameLine();
        if (ImGui.SmallButton(T(LocKeys.TeamsOpenWeb)))
        {
            OpenApp($"/teams/{team.Id}/mit?plan={plan.Id}");
        }

        Ensure(_mitSlot, $"{team.Id}:{plan.Id}", ct => _teams.GetMitSheetAsync(team.Id, plan.Id, ct));

        if (_mitSlot.Loading)
        {
            ImGui.TextDisabled(T(LocKeys.TeamsLoading));
            return;
        }

        if (_mitSlot.Error is { } err)
        {
            ImGui.TextColored(Red, err);
            return;
        }

        var sheet = _mitSlot.Value?.Data;
        if (sheet?.Plan is null)
        {
            ImGui.TextDisabled(T(LocKeys.TeamsNoPlan));
            return;
        }

        var jobs = PlanJobs(sheet);
        _selectedJob ??= ResolveJob(plan.Id, jobs);
        SyncPhaseState($"{team.Id}:{plan.Id}", sheet);

        // Controls: job, phase checkboxes, tag filter. The runtime state seeds from the config defaults
        // on each plan change (see SyncPhaseState).
        ImGui.Checkbox(T(LocKeys.TeamsAllJobs), ref _showAllJobs);
        var showAll = _showAllJobs;

        if (!showAll && jobs.Length > 0)
        {
            ImGui.SameLine();
            ImGui.SetNextItemWidth(140f);
            var jobIdx = Math.Max(0, Array.IndexOf(jobs, _selectedJob));
            var jobRef = jobIdx;
            if (ImGui.Combo(T(LocKeys.TeamsJobLabel), ref jobRef, jobs, jobs.Length))
            {
                _selectedJob = jobs[jobRef];
                _config.TeamsPlanJob[plan.Id.ToString()] = _selectedJob;
                _save();
            }
        }

        DrawPhaseChecks(sheet);
        DrawTagFilter();
        ImGui.Separator();

        var activeJobs = showAll ? jobs : (string.IsNullOrEmpty(_selectedJob) ? [] : [_selectedJob]);
        DrawMitTimeline(sheet, activeJobs);
    }

    private void DrawPhaseChecks(MitSheet sheet)
    {
        var phases = sheet.Plan?.Phases ?? [];
        if (_phaseChecked.Length <= 1)
        {
            return; // single/none — nothing to filter
        }

        ImGui.TextUnformatted(T(LocKeys.TeamsPhasesLabel));
        for (var p = 0; p < _phaseChecked.Length; p++)
        {
            ImGui.SameLine();
            var on = _phaseChecked[p];
            if (ImGui.Checkbox(PhaseName(phases, p) + $"##phase{p}", ref on))
            {
                _phaseChecked[p] = on;
            }
        }
    }

    private void DrawTagFilter()
    {
        ImGui.TextUnformatted(T(LocKeys.TeamsFilterLabel));
        ImGui.SameLine();
        ImGui.Checkbox(T(LocKeys.TeamsTagRaidwide) + "##tRw", ref _tagRaidwide);
        ImGui.SameLine();
        ImGui.Checkbox(T(LocKeys.TeamsTagTankbuster) + "##tTb", ref _tagTankbuster);
        ImGui.SameLine();
        ImGui.Checkbox(T(LocKeys.TeamsTagOther) + "##tOt", ref _tagOther);
    }

    private void DrawMitTimeline(MitSheet sheet, string[] jobs)
    {
        var cooldowns = (sheet.Cooldowns ?? []).ToDictionary(c => c.Id, c => c);
        var rows = sheet.Rows ?? [];
        var placements = sheet.Placements ?? [];
        var phases = sheet.Plan?.Phases ?? [];
        var phaseCount = Math.Max(1, _phaseChecked.Length);

        // Collect the visible phases up front so we can render one table (one scrollbar) and show an
        // empty state when nothing matches the phase/tag/job filters.
        var visible = new List<(int Phase, List<MitRow> Mechs, List<MitPlacement> Places)>();
        for (var p = 0; p < phaseCount; p++)
        {
            if (p < _phaseChecked.Length && !_phaseChecked[p])
            {
                continue;
            }

            var mechs = rows.Where(r => r.Phase == p && TagVisible(r.Tag)).ToList();
            var places = placements.Where(pl => pl.Phase == p && jobs.Contains(pl.Job, StringComparer.OrdinalIgnoreCase)).ToList();
            if (mechs.Count > 0 || places.Count > 0)
            {
                visible.Add((p, mechs, places));
            }
        }

        if (visible.Count == 0)
        {
            ImGui.TextDisabled(T(LocKeys.TeamsNoPlacements));
            return;
        }

        var iconOnly = _config.TeamsMitDisplay == 1;
        var jobColW = iconOnly ? 46f : 120f;
        var flags = ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollX | ImGuiTableFlags.ScrollY;
        if (!ImGui.BeginTable("##mitAll", 2 + jobs.Length, flags, new Vector2(0, -1)))
        {
            return;
        }

        ImGui.TableSetupColumn(T(LocKeys.TeamsColTime), ImGuiTableColumnFlags.WidthFixed, 50f);
        ImGui.TableSetupColumn(T(LocKeys.TeamsColMechanic), ImGuiTableColumnFlags.WidthFixed, 210f);
        foreach (var job in jobs)
        {
            ImGui.TableSetupColumn(job, ImGuiTableColumnFlags.WidthFixed, jobColW);
        }

        ImGui.TableSetupScrollFreeze(2, 1); // keep time + mechanic (and the header) pinned while scrolling jobs
        ImGui.TableHeadersRow();

        var showPhaseHeaders = phaseCount > 1;
        foreach (var (phase, mechs, places) in visible)
        {
            if (showPhaseHeaders)
            {
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                ImGui.TableNextColumn();
                ImGui.TextColored(Yellow, "· " + PhaseName(phases, phase) + " ·");
            }

            var times = mechs.Select(m => m.TimeS).Concat(places.Select(pl => pl.TimeS)).Distinct().OrderBy(t => t).ToList();
            foreach (var t in times)
            {
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                ImGui.TextUnformatted(FormatTime(t));

                ImGui.TableNextColumn();
                foreach (var m in mechs.Where(m => m.TimeS == t))
                {
                    var color = ParseColor(m.Color) ?? Yellow;
                    ImGui.TextColored(color, m.Label ?? string.Empty);
                    if (!string.IsNullOrEmpty(m.Tag))
                    {
                        ImGui.SameLine();
                        ImGui.TextDisabled($"[{m.Tag}]");
                    }
                }

                foreach (var job in jobs)
                {
                    ImGui.TableNextColumn();
                    var cell = places.Where(pl => pl.TimeS == t && string.Equals(pl.Job, job, StringComparison.OrdinalIgnoreCase)).ToList();
                    for (var i = 0; i < cell.Count; i++)
                    {
                        if (i > 0 && iconOnly)
                        {
                            ImGui.SameLine();
                        }

                        cooldowns.TryGetValue(cell[i].CatalogId, out var cd);
                        DrawCooldown(cd, cell[i].CatalogId, jobColW);
                    }
                }
            }
        }

        ImGui.EndTable();
    }

    private void DrawCooldown(MitCooldown? cd, long catalogId, float colWidth)
    {
        var name = cd is null ? $"#{catalogId}" : (German && !string.IsNullOrEmpty(cd.NameDe) ? cd.NameDe : cd.Name) ?? $"#{catalogId}";
        var mode = _config.TeamsMitDisplay; // 0 = icon + name, 1 = icon only, 2 = name only

        if (mode != 2 && cd is not null)
        {
            var iconId = ActionIcon(cd.ActionId);
            if (iconId != 0)
            {
                var wrap = _textures.GetFromGameIcon(new GameIconLookup(iconId)).GetWrapOrEmpty();
                ImGui.Image(wrap.Handle, new Vector2(22f, 22f));
            }
            else
            {
                ImGui.Dummy(new Vector2(22f, 22f));
            }

            if (ImGui.IsItemHovered())
            {
                DrawActionTooltip(cd, name);
            }

            if (mode == 0)
            {
                ImGui.SameLine();
                ImGui.TextUnformatted(Truncate(name, colWidth - 30f));
            }
        }
        else
        {
            ImGui.TextUnformatted(Truncate(name, colWidth - 6f));
        }
    }

    /// <summary>Renders a game-like action tooltip (name, category, range/radius, cast/recast, description).</summary>
    private void DrawActionTooltip(MitCooldown cd, string name)
    {
        ImGui.BeginTooltip();
        ImGui.PushTextWrapPos(340f);
        ImGui.TextUnformatted($"{cd.Job}: {name}");

        try
        {
            var action = _data.GetExcelSheet<LuminaAction>()?.GetRowOrDefault(cd.ActionId);
            if (action is { } a)
            {
                var category = a.ActionCategory.ValueNullable?.Name.ExtractText();
                if (!string.IsNullOrEmpty(category))
                {
                    ImGui.TextDisabled(category);
                }

                ImGui.TextDisabled($"{T(LocKeys.TeamsRange)}: {(a.Range < 0 ? "-" : a.Range + "y")}   {T(LocKeys.TeamsRadius)}: {a.EffectRange}y");
                var cast = a.Cast100ms / 10.0;
                var recast = a.Recast100ms / 10.0;
                ImGui.TextDisabled($"{T(LocKeys.TeamsCast)}: {(cast <= 0 ? T(LocKeys.TeamsInstant) : cast.ToString("0.#", CultureInfo.InvariantCulture) + "s")}   {T(LocKeys.TeamsRecast)}: {recast.ToString("0.#", CultureInfo.InvariantCulture)}s");

                var desc = _data.GetExcelSheet<Lumina.Excel.Sheets.ActionTransient>()?.GetRowOrDefault(cd.ActionId)?.Description.ExtractText();
                if (!string.IsNullOrEmpty(desc))
                {
                    ImGui.Separator();
                    ImGui.TextUnformatted(desc);
                }
            }
        }
        catch
        {
            // Fall back to just the name if the game data can't be read.
        }

        ImGui.PopTextWrapPos();
        ImGui.EndTooltip();
    }

    private static string Truncate(string text, float maxWidth)
    {
        if (maxWidth <= 0 || ImGui.CalcTextSize(text).X <= maxWidth)
        {
            return text;
        }

        for (var len = text.Length - 1; len > 1; len--)
        {
            var candidate = text[..len] + "…";
            if (ImGui.CalcTextSize(candidate).X <= maxWidth)
            {
                return candidate;
            }
        }

        return text;
    }

    // --- Content hub ------------------------------------------------------------------------------

    private void DrawContent()
    {
        var team = CurrentTeam();
        if (team is null)
        {
            ImGui.TextDisabled(T(LocKeys.TeamsNoTeams));
            return;
        }

        Ensure(_contentSlot, team.Id.ToString(), ct => _teams.GetContentSheetAsync(team.Id, ct));
        if (_contentSlot.Loading)
        {
            ImGui.TextDisabled(T(LocKeys.TeamsLoading));
            return;
        }

        if (_contentSlot.Error is { } err)
        {
            ImGui.TextColored(Red, err);
            return;
        }

        var contents = _contentSlot.Value?.Data ?? [];
        if (contents.Count == 0)
        {
            ImGui.TextDisabled(T(LocKeys.TeamsNoContent));
            return;
        }

        using var child = ImRaii.Child("##hub", new Vector2(0, 0), false);
        foreach (var content in contents)
        {
            using var id = ImRaii.PushId($"content_{content.Id}");
            if (!ImGui.CollapsingHeader($"{content.Name}##c{content.Id}"))
            {
                continue;
            }

            _activeQuery = $"?content={content.Id}";
            if (ImGui.SmallButton($"{T(LocKeys.TeamsOpenWeb)}##web{content.Id}"))
            {
                OpenApp($"/teams/{team.Id}/inhalte?content={content.Id}");
            }

            DrawBosses(content.Bosses);
            DrawResources(team.Id, content.Resources);
        }
    }

    private void DrawBosses(List<BossEntry>? bosses)
    {
        if (bosses is not { Count: > 0 })
        {
            return;
        }

        ImGui.TextColored(Dim, T(LocKeys.TeamsBosses));
        foreach (var boss in bosses)
        {
            var floor = boss.Floor is { } f ? $"[{f}] " : string.Empty;
            ImGui.TextUnformatted($"{floor}{boss.Name}");
            if (boss.Drops is { Count: > 0 })
            {
                var german = _localizer.Language == Localizer.German;
                var drops = string.Join(", ", boss.Drops.Select(d => d.Text(german)));
                ImGui.SameLine();
                ImGui.TextDisabled($"· {drops}");
            }
        }

        ImGui.Spacing();
    }

    private void DrawResources(long teamId, List<ResourceEntry>? resources)
    {
        if (resources is not { Count: > 0 })
        {
            return;
        }

        ImGui.TextColored(Dim, T(LocKeys.TeamsResources));
        foreach (var res in resources.OrderBy(r => r.Sort))
        {
            using var id = ImRaii.PushId($"res_{res.Id}");
            DrawResourceTag(res);
            ImGui.SameLine();

            if (res.Kind == "note")
            {
                ImGui.TextUnformatted(res.Title ?? string.Empty);
                if (_config.TeamsShowNotes && !string.IsNullOrEmpty(res.Body))
                {
                    using (ImRaii.PushColor(ImGuiCol.Text, Dim))
                    {
                        ImGui.TextWrapped(res.Body);
                    }
                }
            }
            else if (res.IsImage)
            {
                if (ImGui.Button($"{res.Title}##img{res.Id}"))
                {
                    _openImage(teamId, res.Id, res.Title);
                }
            }
            else if (res.Kind == "file")
            {
                if (ImGui.Button($"{res.Title ?? res.FileName}##file{res.Id}"))
                {
                    OpenApp($"/api/v1/teams/{teamId}/resources/{res.Id}/file");
                }
            }
            else if (!string.IsNullOrEmpty(res.Url))
            {
                if (ImGui.Button($"{res.Title}##link{res.Id}"))
                {
                    OpenExternal(res.Url);
                }
            }
            else
            {
                ImGui.TextUnformatted(res.Title ?? string.Empty);
            }
        }
    }

    /// <summary>Renders a resource's type as an icon and/or text label, per the display setting.</summary>
    private void DrawResourceTag(ResourceEntry res)
    {
        var (icon, labelKey) = ResourceKind(res);
        var mode = _config.TeamsResourceDisplay; // 0 = icon + text, 1 = icon only, 2 = text only
        if (mode != 2)
        {
            ImGui.PushFont(UiBuilder.IconFont);
            ImGui.TextUnformatted(icon.ToIconString());
            ImGui.PopFont();
        }

        if (mode != 1)
        {
            if (mode != 2)
            {
                ImGui.SameLine();
            }

            ImGui.TextDisabled($"[{T(labelKey)}]");
        }
    }

    private static (FontAwesomeIcon Icon, string LabelKey) ResourceKind(ResourceEntry res) => res.Kind switch
    {
        "link" => (FontAwesomeIcon.Link, LocKeys.TeamsResLink),
        "video" => (FontAwesomeIcon.Video, LocKeys.TeamsResVideo),
        "plan" => (FontAwesomeIcon.ProjectDiagram, LocKeys.TeamsResPlan),
        "note" => (FontAwesomeIcon.StickyNote, LocKeys.TeamsResNote),
        "file" when res.IsImage => (FontAwesomeIcon.Image, LocKeys.TeamsResImage),
        "file" when res.Mime == "application/pdf" => (FontAwesomeIcon.FilePdf, LocKeys.TeamsResPdf),
        _ => (FontAwesomeIcon.File, LocKeys.TeamsResFile),
    };

    // --- Farm -------------------------------------------------------------------------------------

    private void DrawFarm()
    {
        var team = CurrentTeam();
        if (team is null)
        {
            ImGui.TextDisabled(T(LocKeys.TeamsNoTeams));
            return;
        }

        Ensure(_farmSlot, team.Id.ToString(), ct => _teams.GetFarmAsync(team.Id, ct));
        if (_farmSlot.Loading)
        {
            ImGui.TextDisabled(T(LocKeys.TeamsLoading));
            return;
        }

        if (_farmSlot.Error is { } err)
        {
            ImGui.TextColored(Red, err);
            return;
        }

        var entries = _farmSlot.Value?.Data ?? [];
        if (entries.Count == 0)
        {
            ImGui.TextDisabled(T(LocKeys.TeamsNoFarm));
            return;
        }

        // Enrich the farm (routes are chain-less here) with /gear/obtain so a Tome+ piece shows the
        // base step too. One prefetch per newly-seen target id; the service caches for the session.
        PrefetchFarmObtain(entries);

        // The colours mean the same thing here as everywhere else in the plugin, but a farm row mixes
        // your own character with other people's — so say once what they stand for.
        DisabledWrapped(T(LocKeys.TeamsFarmLegend));
        ImGui.Separator();

        using var child = ImRaii.Child("##farm", new Vector2(0, 0), false);
        foreach (var entry in entries.OrderByDescending(e => e.IsCore))
        {
            using var id = ImRaii.PushId($"farm_{entry.SharedBy}_{entry.CharacterId}_{entry.Job}");
            var who = entry.CharacterName ?? entry.Member ?? "?";
            ImGui.TextColored(entry.IsCore ? Green : Dim, entry.IsCore ? T(LocKeys.TeamsCore) : T(LocKeys.TeamsSubstitute));
            ImGui.SameLine();
            ImGui.TextUnformatted($"{who}  ·  {entry.Job}  ·  {entry.Name}");

            if (entry.Target is not { Count: > 0 } target)
            {
                ImGui.TextDisabled(T(LocKeys.TeamsTargetNone));
                ImGui.Separator();
                continue;
            }

            // Only the player's own row may be measured against what the plugin can see. For everyone
            // else the requirement is shown, but never a have/need — see DrawMemberNeeds.
            var isSelf = _myCharacterId() is { } me && entry.CharacterId == me;

            var notWorn = target
                .Where(kv => kv.Value.Id != 0 && !IsTargetWorn(entry, kv.Key, kv.Value.Id))
                .Select(kv => (Slot: kv.Key, Item: kv.Value, Sourcing: EnrichedSourcing(kv.Value), Equipped: EquippedId(entry, kv.Key)))
                .OrderBy(m => SourcingView.SourceRank(m.Sourcing.Source))
                .ThenBy(m => _sourcing.SlotName(m.Slot), StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            // "Not worn" is not the same as "still to farm": a piece can be sitting in a bag, or the
            // team may have ticked it off. The server answers that per slot for everyone now; for the
            // player's own character the plugin can additionally see the bags themselves.
            if (isSelf)
            {
                PrefetchFarmHoldings(notWorn.Select(m => m.Item.Id));
            }

            var owned = notWorn.Where(m => HasPiece(entry, m.Slot, m.Item.Id, isSelf)).ToList();
            var missing = notWorn.Where(m => !HasPiece(entry, m.Slot, m.Item.Id, isSelf)).ToList();

            if (missing.Count == 0 && owned.Count == 0)
            {
                ImGui.TextColored(Green, T(LocKeys.TeamsComplete));
                ImGui.Separator();
                continue;
            }

            DrawMemberNeeds(missing, owned.Count, isSelf);
            DrawFarmMissing(missing, owned, isSelf);
            ImGui.Separator();
        }
    }

    private static long EquippedId(FarmEntry entry, string slot) =>
        entry.Equipped is not null && entry.Equipped.TryGetValue(slot, out var eq) ? eq.Id : 0;

    /// <summary>
    /// Whether a slot's target piece is already being worn, using the shared slot rule so rings count
    /// as interchangeable — a swapped pair is not two missing rings.
    /// </summary>
    private static bool IsTargetWorn(FarmEntry entry, string slot, long targetItemId) =>
        SlotMatching.IsWorn(slot, targetItemId, s => EquippedId(entry, s));

    /// <summary>Warms the owned counts for a set's target pieces, so "already yours" can be told.</summary>
    private void PrefetchFarmHoldings(IEnumerable<long> itemIds)
    {
        var todo = itemIds.Where(id => id > 0 && !_holdings.TryGet(id, out _)).Distinct().ToList();
        if (todo.Count > 0)
        {
            _ = _holdings.PrefetchAsync(todo, CancellationToken.None);
        }
    }

    /// <summary>
    /// Whether the player holds a piece anywhere — server holdings (retainers included) or the live
    /// game count. Only ever asked about the player's own character.
    /// </summary>
    private bool OwnsPiece(long itemId) =>
        itemId > 0 && (_holdings.TryGet(itemId, out var stored) && stored > 0 || _world.OwnedCount((uint)itemId) > 0);

    /// <summary>
    /// Whether a member already has a slot's target piece, whether or not they are wearing it.
    /// </summary>
    /// <remarks>
    /// The server answers this for every member (worn, ticked off by the team, or marked as an
    /// upgraded tier) — the fact that turns "eleven open" into the five the web tracker shows. For the
    /// player's own character the plugin adds what it can see itself: a piece bought since the last
    /// sync is in the bag before the server hears about it. An older server sends no such map, and
    /// then only the player's own row can be answered at all.
    /// </remarks>
    /// <param name="entry">The member's farm row.</param>
    /// <param name="slot">The contract slot key.</param>
    /// <param name="itemId">The slot's target item.</param>
    /// <param name="isSelf">Whether this row is the player's own character.</param>
    /// <returns><see langword="true"/> when the piece needs no farming.</returns>
    private bool HasPiece(FarmEntry entry, string slot, long itemId, bool isSelf) =>
        (entry.Owned is { } owned && owned.TryGetValue(slot, out var held) && held)
        || (isSelf && OwnsPiece(itemId));

    /// <summary>The (source, routes) a farm piece renders from — the chain-complete obtain data when it
    /// has loaded, else the farm's own chain-less routes as a fallback.</summary>
    private (string? Source, List<FarmRoute>? Routes) EnrichedSourcing(FarmSlot item) =>
        _obtain.TryGet(item.Id, out var info) && info?.Routes is { Count: > 0 }
            ? (info.Source ?? item.Source, info.Routes)
            : (item.Source, item.Routes);

    private void PrefetchFarmObtain(List<FarmEntry> entries)
    {
        var ids = new List<long>();
        foreach (var entry in entries)
        {
            foreach (var kv in entry.Target ?? [])
            {
                if (kv.Value.Id > 0 && _farmObtainRequested.Add(kv.Value.Id))
                {
                    ids.Add(kv.Value.Id);
                }
            }

            // Also the equipped pieces, so an equipped tome base can be recognised per member.
            foreach (var kv in entry.Equipped ?? [])
            {
                if (kv.Value.Id > 0 && _farmObtainRequested.Add(kv.Value.Id))
                {
                    ids.Add(kv.Value.Id);
                }
            }
        }

        if (ids.Count > 0)
        {
            _ = _obtain.PrefetchAsync(ids, CancellationToken.None);
        }
    }

    /// <summary>
    /// A one-line "still short" summary next to the member: the farmable materials/tokens summed across
    /// all their missing pieces, minus what they own — so you see at a glance what to gather for them.
    /// </summary>
    /// <summary>
    /// The one-line summary under a member: how many pieces are still missing and what they cost in
    /// materials and tokens.
    /// </summary>
    /// <param name="missing">The member's still-missing pieces.</param>
    /// <param name="isSelf">
    /// Whether this row is the player's own character. Only then is the cost measured against what is
    /// held — the plugin can see nobody else's bags, retainers or tomestones, so for a teammate it
    /// states the full requirement instead of subtracting the player's own stock from it.
    /// </param>
    /// <param name="ownedCount">Pieces already owned and only waiting to be put on (own character only).</param>
    private void DrawMemberNeeds(
        List<(string Slot, FarmSlot Item, (string? Source, List<FarmRoute>? Routes) Sourcing, long Equipped)> missing,
        int ownedCount,
        bool isSelf)
    {
        // Sum the farmable cost items (materials + tokens, not the tier's tomestone) across every piece.
        var needed = new Dictionary<long, (string Name, int Count)>();
        foreach (var m in missing)
        {
            var primary = SourcingView.PrimaryRoute(m.Sourcing.Source, m.Sourcing.Routes);
            CollectNeeds(primary, needed, depth: 0);
        }

        if (isSelf)
        {
            _ = _holdings.PrefetchAsync(needed.Keys, CancellationToken.None);
        }

        var parts = new List<string>();
        foreach (var (itemId, entry) in needed)
        {
            var name = _world.LocalizedItemName(itemId) ?? entry.Name;
            if (!isSelf)
            {
                parts.Add($"{entry.Count}× {name}");
                continue;
            }

            var have = Math.Max(
                _holdings.TryGet(itemId, out var h) ? h : 0,
                _world.OwnedCount((uint)itemId));
            var shortBy = entry.Count - have;
            if (shortBy > 0)
            {
                parts.Add($"{shortBy}× {name}");
            }
        }

        using (ImRaii.PushColor(ImGuiCol.Text, Yellow))
        {
            ImGui.TextUnformatted($"{T(LocKeys.TeamsMissing)}: {missing.Count}");
        }

        if (ownedCount > 0)
        {
            ImGui.SameLine();
            ImGui.TextColored(Green, $"·  {_localizer.Get(LocKeys.TeamsFarmJustEquipCount, ownedCount)}");
        }

        if (parts.Count == 0)
        {
            return;
        }

        ImGui.SameLine();

        // Word it as the set's requirement, not as their shortfall. The numbers are identical for
        // everyone; what differs is the stock, and that is exactly what cannot be seen here — saying
        // "still missing" about a teammate would be a claim the plugin has no basis for.
        var label = isSelf ? string.Empty : $"{T(LocKeys.TeamsNeedsRequires)} ";
        var stock = isSelf ? string.Empty : $" ({T(LocKeys.TeamsStockUnknown)})";

        // Wrapped: a set needing tomestones, twine and glaze ran out of the window on one line.
        DisabledWrapped($"·  {label}{string.Join(", ", parts)}{stock}");
    }

    /// <summary>Text in the disabled colour that wraps at the window's edge instead of running out of it.</summary>
    private static void DisabledWrapped(string text)
    {
        using (ImRaii.PushColor(ImGuiCol.Text, ImGui.GetStyle().Colors[(int)ImGuiCol.TextDisabled]))
        {
            ImGui.TextWrapped(text);
        }
    }

    private static void CollectNeeds(FarmRoute? route, Dictionary<long, (string Name, int Count)> into, int depth)
    {
        if (route is null || depth > 2)
        {
            return;
        }

        foreach (var cost in route.Cost ?? [])
        {
            if (string.Equals(cost.Role, "material", StringComparison.Ordinal) || string.Equals(cost.Role, "token", StringComparison.Ordinal))
            {
                if (cost.Id is { } id && id > 0)
                {
                    var name = cost.Name ?? $"#{id}";
                    var prev = into.TryGetValue(id, out var e) ? e.Count : 0;
                    into[id] = (name, prev + cost.Count);
                }
            }
            else if (string.Equals(cost.Role, "piece", StringComparison.Ordinal) && cost.Chain is { Count: > 0 } chain)
            {
                CollectNeeds(SourcingView.PrimaryRoute(cost.Acq, chain), into, depth + 1);
            }
        }
    }

    /// <summary>Renders the still-missing pieces as a slot/source/steps table (R8: display only).</summary>
    /// <param name="missing">Pieces still to get.</param>
    /// <param name="owned">Pieces already held, listed apart because they need no farming at all.</param>
    /// <param name="isSelf">Whether this row is the player's own character (only then may stock be judged).</param>
    private void DrawFarmMissing(
        List<(string Slot, FarmSlot Item, (string? Source, List<FarmRoute>? Routes) Sourcing, long Equipped)> missing,
        List<(string Slot, FarmSlot Item, (string? Source, List<FarmRoute>? Routes) Sourcing, long Equipped)> owned,
        bool isSelf)
    {
        if (!ImGui.BeginTable("##farmMissing", 3, ImGuiTableFlags.NoSavedSettings | ImGuiTableFlags.BordersInnerV | ImGuiTableFlags.RowBg))
        {
            return;
        }

        try
        {
            ImGui.TableSetupColumn(T(LocKeys.TeamsFarmColSlot), ImGuiTableColumnFlags.WidthFixed, 130f);
            ImGui.TableSetupColumn(T(LocKeys.TeamsFarmColSource), ImGuiTableColumnFlags.WidthFixed, 70f);
            ImGui.TableSetupColumn(T(LocKeys.TeamsFarmColHow), ImGuiTableColumnFlags.WidthStretch);
            ImGui.TableHeadersRow();

            // Pieces already in a bag come first and say so: sending someone farming for something
            // they own is the one wrong answer this table can give.
            foreach (var (slot, _, sourcing, _) in owned)
            {
                using var rowId = ImRaii.PushId($"own_{slot}");
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted(_sourcing.SlotName(slot));

                ImGui.TableNextColumn();
                var (ownLabel, ownColor) = _sourcing.SourceBadge(sourcing.Source);
                ImGui.TextColored(ownColor, ownLabel);

                ImGui.TableNextColumn();
                ImGui.AlignTextToFramePadding();
                ImGui.TextColored(Green, T(isSelf ? LocKeys.TeamsFarmJustEquip : LocKeys.TeamsFarmAlreadyHas));
            }

            foreach (var (slot, item, sourcing, equipped) in missing)
            {
                using var rowId = ImRaii.PushId(slot);
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted(_sourcing.SlotName(slot));

                ImGui.TableNextColumn();
                var (label, color) = _sourcing.SourceBadge(sourcing.Source);
                ImGui.TextColored(color, label);

                ImGui.TableNextColumn();
                DrawFarmHow(sourcing.Source, sourcing.Routes, equipped, isSelf);

                // Right-click the piece: pin its vendor on the map (when the route has one) and the goal entries,
                // as the game's context menu offers them. Opened only where at least one of them applies.
                var mapTarget = _sourcing.HasMapTarget(sourcing.Routes);
                if (ImGui.IsItemClicked(ImGuiMouseButton.Right) && (mapTarget || _goalActions.HasEntries(item.Id)))
                {
                    ImGui.OpenPopup("##farmctx");
                }

                if (ImGui.BeginPopup("##farmctx"))
                {
                    _sourcing.DrawMapMenuItem(sourcing.Routes);
                    _goalActions.DrawMenuItems(item.Id, separatorFirst: mapTarget);
                    ImGui.EndPopup();
                }
            }
        }
        finally
        {
            ImGui.EndTable();
        }
    }

    /// <summary>The "how to get it" cell: the steps in one line, the full checklist on hover.</summary>
    private void DrawFarmHow(string? source, List<FarmRoute>? routes, long equippedItemId, bool isSelf)
    {
        ImGui.BeginGroup();
        _sourcing.DrawCompact(source, routes, equippedItemId, isSelf);
        ImGui.EndGroup();

        if (routes is { Count: > 0 } && ImGui.IsItemHovered())
        {
            _sourcing.DrawTooltip(source, routes, equippedItemId, isSelf);
        }
    }

    // --- FFLogs -----------------------------------------------------------------------------------

    private void DrawLogs()
    {
        var team = CurrentTeam();
        if (team is null)
        {
            ImGui.TextDisabled(T(LocKeys.TeamsNoTeams));
            return;
        }

        Ensure(_logsSlot, team.Id.ToString(), ct => _teams.GetLogsAsync(team.Id, ct));
        if (_logsSlot.Loading)
        {
            ImGui.TextDisabled(T(LocKeys.TeamsLoading));
            return;
        }

        if (_logsSlot.Error is { } err)
        {
            ImGui.TextColored(Red, err);
            return;
        }

        var logs = _logsSlot.Value?.Data;
        var connection = logs?.Connection;
        if (connection is not { Connected: true })
        {
            ImGui.TextDisabled(T(LocKeys.TeamsLogsNotConnected));
            return;
        }

        if (ImGui.Button($"{connection.Label ?? "FFLogs"}##conn") && !string.IsNullOrEmpty(connection.Url))
        {
            OpenExternal(connection.Url);
        }

        var reports = logs?.Reports ?? [];
        if (reports.Count == 0)
        {
            ImGui.TextDisabled(T(LocKeys.TeamsNoReports));
            return;
        }

        ImGui.Separator();
        using var child = ImRaii.Child("##logs", new Vector2(0, 0), false);
        foreach (var report in reports)
        {
            using var id = ImRaii.PushId($"rep_{report.Code}");
            ImGui.TextColored(Yellow, report.Title ?? report.Zone ?? report.Code ?? "?");
            ImGui.SameLine();
            ImGui.TextDisabled(UnixDate(report.StartTime));

            ImGui.TextUnformatted(_localizer.Get(LocKeys.TeamsKillsWipes, report.Kills, report.Wipes));
            ImGui.SameLine();
            if (ImGui.SmallButton($"{T(LocKeys.TeamsFflogsReport)}##r{report.Code}") && !string.IsNullOrEmpty(report.Code))
            {
                OpenExternal($"https://www.fflogs.com/reports/{report.Code}");
            }

            if (report.Bosses is { Count: > 0 })
            {
                foreach (var boss in report.Bosses)
                {
                    ImGui.TextUnformatted($"    {boss.Name}  ·  {_localizer.Get(LocKeys.TeamsKillsWipes, boss.Kills, boss.Wipes)}");
                }
            }

            ImGui.Separator();
        }
    }

    // --- Absence ----------------------------------------------------------------------------------

    private void DrawAbsence()
    {
        var team = CurrentTeam();
        if (team is null)
        {
            ImGui.TextDisabled(T(LocKeys.TeamsNoTeams));
            return;
        }

        Ensure(_absenceSlot, team.Id.ToString(), ct => _teams.GetAbsencesAsync(team.Id, ct));

        // Add / edit form.
        ImGui.TextColored(Yellow, _editingAbsenceId != 0 ? T(LocKeys.TeamsAbsenceEditing) : T(LocKeys.TeamsAbsenceNew));
        ImGui.Spacing();
        ImGui.TextUnformatted(T(LocKeys.TeamsAbsenceFrom));
        ImGui.SameLine();
        DrawDatePicker("from", ref _absFrom);
        ImGui.SameLine();
        ImGui.TextUnformatted(T(LocKeys.TeamsAbsenceTo));
        ImGui.SameLine();
        DrawDatePicker("to", ref _absTo);

        // Hours and levels arrived with server 1.5; before it the form is the one of Phase D.
        if (AbsenceTimesOffered)
        {
            ImGui.Checkbox(T(LocKeys.TeamsAbsenceWholeDay), ref _absWholeDay);
            if (!_absWholeDay)
            {
                ImGui.SameLine();
                DrawHalfHourCombo("from", ref _absFromTime, asEnd: false);
                ImGui.SameLine();
                ImGui.TextUnformatted(T(LocKeys.TeamsAbsenceTo));
                ImGui.SameLine();
                DrawHalfHourCombo("to", ref _absToTime, asEnd: true);
            }

            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(T(LocKeys.TeamsAbsenceLevel));
            foreach (var level in AbsenceRules.Levels)
            {
                ImGui.SameLine();
                if (ImGui.RadioButton($"{LevelLabel(level)}##lvl{level}", _absLevel == level))
                {
                    _absLevel = level;
                }
            }

            ImGui.TextDisabled(T(LocKeys.TeamsAbsenceLevelHint));
        }

        ImGui.SetNextItemWidth(280f);
        ImGui.InputText(T(LocKeys.TeamsAbsenceNote), ref _absNote, AbsenceRules.MaxNote);

        if (ImGui.Button(_editingAbsenceId != 0 ? T(LocKeys.TeamsAbsenceUpdate) : T(LocKeys.TeamsAbsenceAdd)))
        {
            SubmitAbsence(team.Id);
        }

        if (_editingAbsenceId != 0)
        {
            ImGui.SameLine();
            if (ImGui.Button(T(LocKeys.TeamsAbsenceCancel)))
            {
                ResetAbsenceForm();
            }
        }

        if (_absenceError is { } inputError)
        {
            ImGui.TextColored(Red, inputError);
        }

        ImGui.Separator();
        ImGui.Spacing();

        if (_absenceSlot.Loading)
        {
            ImGui.TextDisabled(T(LocKeys.TeamsLoading));
            return;
        }

        if (_absenceSlot.Error is { } err)
        {
            ImGui.TextColored(Red, err);
            return;
        }

        var absences = _absenceSlot.Value?.Items ?? [];
        if (absences.Count == 0)
        {
            ImGui.TextDisabled(T(LocKeys.TeamsNoAbsences));
            return;
        }

        ImGui.TextColored(Dim, T(LocKeys.TeamsAbsenceCurrent));
        ImGui.Spacing();

        using var child = ImRaii.Child("##absList", new Vector2(0, 0), false);
        foreach (var absence in absences.OrderBy(a => a.FromDate, StringComparer.Ordinal))
        {
            using var id = ImRaii.PushId($"abs_{absence.Id}");
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(absence.FromDate == absence.ToDate
                ? LocalDate(absence.FromDate)
                : $"{LocalDate(absence.FromDate)}  →  {LocalDate(absence.ToDate)}");
            if (!string.IsNullOrEmpty(absence.FromTime) && !string.IsNullOrEmpty(absence.ToTime))
            {
                ImGui.SameLine();
                ImGui.TextUnformatted(AbsenceRules.RunsPastMidnight(absence.FromTime, absence.ToTime)
                    ? $"{absence.FromTime}-{absence.ToTime} ({T(LocKeys.TeamsAbsenceNextDay)})"
                    : $"{absence.FromTime}-{absence.ToTime}");
            }

            // An older server sends no level, and every absence there is "not there", which needs no label.
            if (absence.Level is { } level && !AbsenceRules.CountsAsAway(level))
            {
                ImGui.SameLine();
                ImGui.TextColored(Yellow, LevelLabel(level));
            }

            if (absence.TeamId == 0)
            {
                ImGui.SameLine();
                ImGui.TextColored(Dim, $"[{T(LocKeys.TeamsAbsenceAllTeams)}]");
            }

            if (!string.IsNullOrEmpty(absence.Note))
            {
                ImGui.SameLine();
                ImGui.TextDisabled($"({absence.Note})");
            }

            // One for every team belongs to the player's own times, not to this team: editing it here
            // would turn it into an absence for this team alone. It is managed under the times instead.
            if (absence.TeamId == 0)
            {
                ImGui.Spacing();
                continue;
            }

            ImGui.SameLine();
            if (ImGui.SmallButton(T(LocKeys.TeamsAbsenceEdit)))
            {
                _editingAbsenceId = absence.Id;
                _absFrom = absence.FromDate ?? _absFrom;
                _absTo = absence.ToDate ?? _absTo;
                _absNote = absence.Note ?? string.Empty;
                _absWholeDay = string.IsNullOrEmpty(absence.FromTime) || string.IsNullOrEmpty(absence.ToTime);
                _absFromTime = absence.FromTime ?? _absFromTime;
                _absToTime = absence.ToTime ?? _absToTime;
                _absLevel = absence.Level ?? AbsenceRules.LevelAway;
                _absenceError = null;
            }

            ImGui.SameLine();
            if (ImGui.SmallButton(T(LocKeys.TeamsAbsenceDelete)))
            {
                DeleteAbsence(team.Id, absence.Id);
            }

            ImGui.Spacing();
        }
    }

    private void ResetAbsenceForm()
    {
        _editingAbsenceId = 0;
        _absNote = string.Empty;
        _absWholeDay = true;
        _absLevel = AbsenceRules.LevelAway;
        _absenceError = null;
    }

    /// <summary>Whether the server takes hours and levels on an absence (server 1.5).</summary>
    private bool AbsenceTimesOffered => _hasFeature(FeatureNames.TeamAvailability);

    private string LevelLabel(string level) => level switch
    {
        AbsenceRules.LevelCan => T(LocKeys.TeamsAbsenceLevelCan),
        AbsenceRules.LevelIfNeeded => T(LocKeys.TeamsAbsenceLevelIfNeeded),
        _ => T(LocKeys.TeamsAbsenceLevelAway),
    };

    /// <summary>A combo of the day's half hours; an end also offers 24:00.</summary>
    private static void DrawHalfHourCombo(string id, ref string value, bool asEnd)
    {
        ImGui.SetNextItemWidth(80f);
        using var combo = ImRaii.Combo($"##hh{id}", value);
        if (!combo)
        {
            return;
        }

        foreach (var time in AbsenceRules.HalfHours(asEnd))
        {
            var selected = time == value;
            if (ImGui.Selectable(time, selected))
            {
                value = time;
            }

            if (selected)
            {
                ImGui.SetItemDefaultFocus();
            }
        }
    }

    /// <summary>A button showing the localized date; clicking opens a mini month-grid picker.</summary>
    private void DrawDatePicker(string id, ref string isoValue)
    {
        var display = LocalDate(isoValue);
        if (ImGui.Button($"{display}##dp{id}"))
        {
            ImGui.OpenPopup($"##datepop{id}");
        }

        if (!ImGui.BeginPopup($"##datepop{id}"))
        {
            return;
        }

        var current = DateOnly.TryParseExact(isoValue, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            ? parsed
            : DateOnly.FromDateTime(DateTime.Now);
        var picked = DrawMiniCalendar(id, current);
        if (picked is { } p)
        {
            isoValue = p.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            ImGui.CloseCurrentPopup();
        }

        ImGui.EndPopup();
    }

    private DateOnly? DrawMiniCalendar(string id, DateOnly current)
    {
        // Month state is kept in the popup via a static-ish field keyed by id.
        _pickerMonth.TryGetValue(id, out var month);
        if (month == default)
        {
            month = new DateOnly(current.Year, current.Month, 1);
        }

        if (ImGui.SmallButton($"<##pm{id}"))
        {
            month = month.AddMonths(-1);
        }

        ImGui.SameLine();
        ImGui.TextUnformatted(month.ToDateTime(TimeOnly.MinValue).ToString("MMMM yyyy", Culture()));
        ImGui.SameLine();
        if (ImGui.SmallButton($">##pm{id}"))
        {
            month = month.AddMonths(1);
        }

        _pickerMonth[id] = month;

        DateOnly? result = null;
        var daysInMonth = DateTime.DaysInMonth(month.Year, month.Month);
        var firstWeekday = ((int)month.DayOfWeek + 6) % 7;
        var day = 1;
        for (var week = 0; week < 6 && day <= daysInMonth; week++)
        {
            for (var slot = 0; slot < 7; slot++)
            {
                if ((week == 0 && slot < firstWeekday) || day > daysInMonth)
                {
                    ImGui.Dummy(new Vector2(26f, 24f));
                }
                else
                {
                    var d = new DateOnly(month.Year, month.Month, day);
                    if (ImGui.Button($"{day}##d{id}{day}", new Vector2(26f, 24f)))
                    {
                        result = d;
                    }

                    day++;
                }

                if (slot < 6)
                {
                    ImGui.SameLine();
                }
            }
        }

        return result;
    }

    private readonly Dictionary<string, DateOnly> _pickerMonth = new(StringComparer.Ordinal);

    private void SubmitAbsence(long teamId)
    {
        // The server's checks, made here first so the player reads the plugin's sentence, not a 400 (R18).
        var timed = AbsenceTimesOffered && !_absWholeDay;
        var level = AbsenceTimesOffered ? _absLevel : AbsenceRules.LevelAway;
        var fromTime = timed ? _absFromTime : null;
        var toTime = timed ? _absToTime : null;
        var problem = AbsenceRules.Validate(_absFrom, _absTo, fromTime, toTime, level, DateOnly.FromDateTime(DateTime.Now));
        if (problem is { } p)
        {
            _absenceError = p switch
            {
                AbsenceInputError.RangeInvalid => T(LocKeys.TeamsAbsenceRangeInvalid),
                AbsenceInputError.OutOfWindow => T(LocKeys.TeamsAbsenceOutOfWindow),
                AbsenceInputError.InvalidTimes => T(LocKeys.TeamsAbsenceTimesInvalid),
                _ => T(LocKeys.TeamsAbsenceInvalid),
            };
            return;
        }

        _absenceError = null;
        _actionMessage = T(LocKeys.TeamsWorking);
        var oldId = _editingAbsenceId;
        var req = AbsenceRules.BuildRequest(_absFrom, _absTo, fromTime, toTime, level, _absNote, AbsenceTimesOffered);
        _ = Task.Run(async () =>
        {
            try
            {
                var res = await _teams.CreateAbsenceAsync(teamId, req, CancellationToken.None).ConfigureAwait(false);
                if (!res.IsSuccess)
                {
                    _actionMessage = Describe(res.Error);
                    return;
                }

                // "Edit" = create the new range, then remove the old one (there is no update endpoint).
                if (oldId != 0)
                {
                    await _teams.DeleteAbsenceAsync(teamId, oldId, CancellationToken.None).ConfigureAwait(false);
                }

                _actionMessage = T(LocKeys.TeamsSaved);
                ResetAbsenceForm();
                _absenceSlot.Reset();
            }
            catch (Exception ex)
            {
                _log.Error($"Absence submit failed: {ex.GetType().Name}.");
                _actionMessage = T(LocKeys.TeamsErrorGeneric);
            }
        });
    }

    private void DeleteAbsence(long teamId, long absenceId)
    {
        _actionMessage = T(LocKeys.TeamsWorking);
        _ = Task.Run(async () =>
        {
            try
            {
                var res = await _teams.DeleteAbsenceAsync(teamId, absenceId, CancellationToken.None).ConfigureAwait(false);
                _actionMessage = res.IsSuccess ? T(LocKeys.TeamsSaved) : Describe(res.Error);
                if (res.IsSuccess)
                {
                    _absenceSlot.Reset();
                }
            }
            catch (Exception ex)
            {
                _log.Error($"Absence delete failed: {ex.GetType().Name}.");
                _actionMessage = T(LocKeys.TeamsErrorGeneric);
            }
        });
    }

    // --- Helpers ----------------------------------------------------------------------------------

    private static string PlanLabel(MitPlanRef plan) =>
        !string.IsNullOrWhiteSpace(plan.Name) ? plan.Name! : !string.IsNullOrWhiteSpace(plan.Boss) ? plan.Boss! : $"#{plan.Id}";

    private static string[] PlanJobs(MitSheet sheet)
    {
        var jobs = (sheet.Plan?.Jobs ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToArray();
        if (jobs.Length == 0 && sheet.Placements is { } pls)
        {
            jobs = pls.Where(p => p.Job is not null).Select(p => p.Job!).Distinct().ToArray();
        }

        return jobs;
    }

    private void SyncPhaseState(string planKey, MitSheet sheet)
    {
        var maxPhase = 0;
        foreach (var r in sheet.Rows ?? [])
        {
            maxPhase = Math.Max(maxPhase, r.Phase);
        }

        foreach (var p in sheet.Placements ?? [])
        {
            maxPhase = Math.Max(maxPhase, p.Phase);
        }

        var count = maxPhase + 1;
        if (planKey != _mitPlanKey || _phaseChecked.Length != count)
        {
            if (planKey != _mitPlanKey)
            {
                // A new plan: seed the filters from the configured defaults.
                _showAllJobs = _config.TeamsDefaultAllJobs;
                _tagRaidwide = true;
                _tagTankbuster = true;
                _tagOther = _config.TeamsDefaultShowOther;
            }

            _mitPlanKey = planKey;
            var allPhases = _config.TeamsDefaultAllPhases || count <= 1;
            _phaseChecked = Enumerable.Range(0, count).Select(i => allPhases || i == 0).ToArray();
        }
    }

    private static string PhaseName(List<PhaseName> phases, int index)
    {
        if (index >= 0 && index < phases.Count)
        {
            var phase = phases[index];
            if (!string.IsNullOrEmpty(phase.De) || !string.IsNullOrEmpty(phase.En))
            {
                return phase.De ?? phase.En!;
            }
        }

        return $"P{index + 1}";
    }

    private bool TagVisible(string? tag)
    {
        var t = tag?.ToLowerInvariant() ?? string.Empty;
        if (t.Contains("raid"))
        {
            return _tagRaidwide;
        }

        return t.Contains("tank") ? _tagTankbuster : _tagOther;
    }

    private string ResolveJob(long planId, string[] jobs)
    {
        if (jobs.Length == 0)
        {
            return string.Empty;
        }

        var current = CurrentJob();
        if (current is not null && jobs.Contains(current, StringComparer.OrdinalIgnoreCase))
        {
            return jobs.First(j => j.Equals(current, StringComparison.OrdinalIgnoreCase));
        }

        if (_config.TeamsPlanJob.TryGetValue(planId.ToString(), out var remembered) && jobs.Contains(remembered))
        {
            return remembered;
        }

        return jobs[0];
    }

    private uint ActionIcon(uint actionId)
    {
        if (actionId == 0)
        {
            return 0;
        }

        try
        {
            var sheet = _data.GetExcelSheet<LuminaAction>();
            return sheet?.GetRowOrDefault(actionId)?.Icon ?? 0u;
        }
        catch
        {
            return 0;
        }
    }

    private string? CurrentJob()
    {
        try
        {
            return _playerState.IsLoaded ? _playerState.ClassJob.ValueNullable?.Abbreviation.ExtractText()?.ToUpperInvariant() : null;
        }
        catch
        {
            return null;
        }
    }

    private CultureInfo Culture() => German ? new CultureInfo("de-DE") : CultureInfo.InvariantCulture;

    private string LocalDate(string? iso) =>
        DateOnly.TryParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d.ToDateTime(TimeOnly.MinValue).ToString(German ? "dd.MM.yyyy" : "MM/dd/yyyy", CultureInfo.InvariantCulture)
            : iso ?? string.Empty;

    private string UnixDate(long unixSeconds)
    {
        if (unixSeconds <= 0)
        {
            return string.Empty;
        }

        var dt = DateTimeOffset.FromUnixTimeSeconds(unixSeconds).LocalDateTime;
        return dt.ToString(German ? "dd.MM.yyyy" : "MM/dd/yyyy", CultureInfo.InvariantCulture);
    }

    private static string FormatTime(int seconds)
    {
        var sign = seconds < 0 ? "-" : string.Empty;
        var s = Math.Abs(seconds);
        return $"{sign}{s / 60}:{s % 60:00}";
    }

    private static Vector4? ParseColor(string? hex)
    {
        if (string.IsNullOrEmpty(hex))
        {
            return null;
        }

        var h = hex.TrimStart('#');
        if (h.Length != 6 || !int.TryParse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
        {
            return null;
        }

        return new Vector4(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
    }

    private void EnsureTeams()
    {
        if (!_teamsSlot.Loading && !_teamsSlot.Has && _teamsSlot.Error is null && _teamsSlot.Key is null)
        {
            Ensure(_teamsSlot, "teams", ct => _teams.GetTeamsAsync(ct));
        }
    }

    private void RefreshAll()
    {
        ResetSlots();
        _timesView.Invalidate();
        _teams.RequestPoll(force: true);
    }

    /// <summary>Marks every team read as stale, so the next frame asks again.</summary>
    private void ResetSlots()
    {
        _teamsSlot.Reset();
        _mitSlot.Reset();
        _contentSlot.Reset();
        _farmSlot.Reset();
        _logsSlot.Reset();
        _absenceSlot.Reset();
        _lineupSlot.Reset();
        _coverageSlot.Reset();
        _goalsSlot.Reset();
        _teamGoalsSlot.Reset();
    }

    /// <summary>Drops every team read, values included, after the key went away.</summary>
    /// <remarks>
    /// <see cref="Slot{T}.Reset"/> only marks a slot stale and keeps its value, which is right for a
    /// refresh and wrong here: the names in it would stay in memory until the next successful read.
    /// </remarks>
    private void ForgetTeamReads()
    {
        _teamsSlot.Forget();
        _mitSlot.Forget();
        _contentSlot.Forget();
        _farmSlot.Forget();
        _logsSlot.Forget();
        _absenceSlot.Forget();
        _lineupSlot.Forget();
        _coverageSlot.Forget();
        _goalsSlot.Forget();
        _teamGoalsSlot.Forget();
        _coverageOpen = null;
        CloseInvite();
    }

    /// <inheritdoc />
    /// <remarks>Closing the window lets go of an invitation link: it is shown once, not kept for later.</remarks>
    public override void OnClose()
    {
        CloseInvite();
        base.OnClose();
    }

    private void Ensure<T>(Slot<T> slot, string key, Func<CancellationToken, Task<ApiResult<T>>> call)
        where T : class
    {
        if (slot.Loading || slot.Key == key)
        {
            return;
        }

        slot.Key = key;
        slot.Loading = true;
        slot.Error = null;
        slot.Has = false;
        _ = Task.Run(async () =>
        {
            try
            {
                var res = await call(CancellationToken.None).ConfigureAwait(false);
                if (res.IsSuccess)
                {
                    slot.Value = res.Value;
                    slot.Has = true;
                }
                else
                {
                    _log.Warning($"Teams load '{key}' failed: {res.Error?.Kind} (HTTP {res.Error?.StatusCode}) {res.Error?.Endpoint} req={res.Error?.RequestId} — {res.Error?.Message}");
                    slot.Error = Describe(res.Error);
                }
            }
            catch (Exception ex)
            {
                _log.Error($"Teams load failed: {ex.GetType().Name}.");
                slot.Error = _localizer.Get(LocKeys.TeamsErrorGeneric);
            }
            finally
            {
                slot.Loading = false;
            }
        });
    }

    private string Describe(ApiError? error)
    {
        if (error is null)
        {
            return T(LocKeys.TeamsErrorGeneric);
        }

        // The two kinds of 403 from the members the server names them with, not from the wording of its
        // message: that text is for people, and a reworded sentence must not turn into a wrong remedy here.
        switch (TeamErrors.CauseOf(error))
        {
            case ForbiddenCause.MissingScope:
                return T(LocKeys.TeamsScopeHint);
            case ForbiddenCause.MissingCapability:
                return T(LocKeys.TeamsErrorForbidden);
        }

        return error.Kind switch
        {
            ApiErrorKind.Forbidden => T(LocKeys.TeamsErrorForbidden),
            ApiErrorKind.NotFound => T(LocKeys.TeamsNotMember),
            ApiErrorKind.Unauthorized => T(LocKeys.TeamsDisabledHint),
            ApiErrorKind.Network => T(LocKeys.TeamsErrorNetwork),
            ApiErrorKind.RateLimited => T(LocKeys.TeamsErrorRateLimited),

            // A 400 carries the server's sentence on what it refused; the plugin's own checks catch the
            // usual cases first, so what gets here is the rare one worth reading verbatim.
            ApiErrorKind.BadRequest when error.Readable(_localizer.Language) is { } said => $"{T(LocKeys.TeamsErrorGeneric)} ({said})",
            _ => error.StatusCode is { } sc ? $"{T(LocKeys.TeamsErrorGeneric)} (HTTP {sc})" : $"{T(LocKeys.TeamsErrorGeneric)} ({error.Message})",
        };
    }

    private void OpenApp(string relativePath) => OpenExternal(AppUrl() + relativePath);

    private void OpenExternal(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            Util.OpenLink(url);
        }
    }

    private string AppUrl()
    {
        if (!string.IsNullOrWhiteSpace(_config.WebAppUrl))
        {
            return _config.WebAppUrl.Trim().TrimEnd('/');
        }

        var baseUrl = _store.BaseUrl;
        var idx = baseUrl.IndexOf("/api/", StringComparison.OrdinalIgnoreCase);
        return idx > 0 ? baseUrl[..idx] : baseUrl.TrimEnd('/');
    }

    /// <summary>A lazily-loaded, keyed data slot read on the UI thread and filled off-thread.</summary>
    private sealed class Slot<T>
        where T : class
    {
        public volatile bool Loading;
        public volatile string? Error;
        public volatile bool Has;
        public string? Key;
        public T? Value;

        public void Reset()
        {
            Key = null;
            Has = false;
            Error = null;
        }

        /// <summary>Like <see cref="Reset"/>, and lets go of the value too.</summary>
        public void Forget()
        {
            Reset();
            Value = null;
        }
    }
}
