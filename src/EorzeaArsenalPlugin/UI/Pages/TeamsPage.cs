using System.Globalization;
using System.Numerics;
using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Plugin.Services;
using Dalamud.Utility;
using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Core;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;
using EorzeaArsenal.Plugin.Configuration;
using EorzeaArsenal.Plugin.Services;

namespace EorzeaArsenal.Plugin.UI.Pages;

/// <summary>
/// The Teams page: per team its events, the cross-team calendar, times and polls, the line-up, the mit cheat
/// sheets (a time axis), the content hub, the goals, the who-needs-what farm, FFLogs and own-absence management.
/// Purely renders server-authoritative data via <see cref="TeamsService"/> (R8/R9); links open in the browser
/// and large images open in the image window.
/// </summary>
public sealed partial class TeamsPage : IMainPage, IDisposable
{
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
    private readonly IDataManager _data;
    private readonly IPlayerState _playerState;
    private readonly ISeStringEvaluator _seStrings;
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
    private readonly TeamsTimesTab _timesView;
    private readonly TeamsCalendarTab _calendar;
    private readonly CalendarAsk _calendarRequest = new();

    // The game's generic icons by sheet row (drops, slots), read once: the sheets do not change while the game runs.
    private readonly Dictionary<IconRow, uint> _sheetIcons = [];

    // Both carry the names of team members. They live here and nowhere else: never persisted, and dropped
    // together with every other team read the moment the key is gone.
    private readonly Slot<LineupResponse> _lineupSlot = new();
    private readonly Slot<CoverageResponse> _coverageSlot = new();

    // The team's shared goals (server 1.5) name members and characters too: memory only, like the line-up.
    private readonly Slot<SharedGoalsResponse> _goalsSlot = new();

    // The goals of the team (team-goals) name members and characters too: memory only.
    private readonly Slot<TeamGoalsResponse> _teamGoalsSlot = new();
    private readonly GoalsService _goals;

    // A team's goals were written elsewhere (the context menu, the goals page): read them again when drawn.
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
    private readonly TeamGoalParts _teamGoalWidgets;

    // The one date whose coverage is unfolded, as "team|event|date", or null. One at a time: the list of
    // dates is long, and several unfolded panels would push the rest of it off the screen.
    private string? _coverageOpen;

    // The server whose key was there on the last tick, or null without one, so a key that goes away or changes with
    // the address is noticed once and the team reads are dropped with it.
    private string? _keyedAddress;

    // The team remembered from the last session has been looked for once; from then on the picker leads.
    private bool _lastTeamApplied;

    // The invitation panel. The link is a secret: it lives in this one field while the panel shows it, is
    // never logged or persisted, and is dropped on leaving the page, on a team switch and on disconnect.
    private bool _inviteOpen;
    private int _inviteUses = InviteRequest.DefaultUses;
    private int _inviteDays = InviteRequest.DefaultDays;
    private volatile bool _inviteBusy;
    private volatile int _inviteEpoch;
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

    // The tab shown, by its text key (events and absences share a web slug), the slug of the tab last drawn,
    // a tab asked for from outside, and the query the web link carries for what the tab shows.
    private string? _tabKey;
    private string _activeTab = "mit";
    private string? _selectTabKey;

    // The overview's team to-do asked for the team and tab where something waits; done once the teams are read.
    private bool _jumpToWaiting;
    private readonly WaitingCounter _waiting;
    private string _activeQuery = string.Empty;
    private bool _requested;

    // Filled with today on the player's clock when the form is drawn (KeepAbsenceDefaults).
    private string _absFrom = string.Empty;
    private string _absTo = string.Empty;
    private string _absNote = string.Empty;
    private bool _absWholeDay = true;
    private string _absFromTime = "19:00";
    private string _absToTime = "23:00";
    private string _absLevel = AbsenceRules.LevelAway;
    private long _editingAbsenceId;
    // Outcomes of an answer, shown as a toast at the bottom of the main window (2.0 review, round 4): queued from the
    // reply's thread and shown on the next frame.
    private readonly System.Collections.Concurrent.ConcurrentQueue<(string Text, bool Good)> _toasts = new();
    private string? _absenceError;

    /// <summary>Creates the Teams page.</summary>
    /// <param name="config">Live config.</param>
    /// <param name="store">Token/base-URL store.</param>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="teams">The teams service (reads + writes; holds the key).</param>
    /// <param name="data">Excel data (resolves skill and item icons from their ids).</param>
    /// <param name="playerState">Local player (current job for the mit-sheet preselection).</param>
    /// <param name="world">Game actions (owned counts, open the map at a vendor) for the farm sourcing.</param>
    /// <param name="obtain">Chain-complete "how to get it" sourcing, to enrich the farm's own routes.</param>
    /// <param name="holdings">Server-side owned counts (retainers included) for the farm's have/need.</param>
    /// <param name="myCharacterId">
    /// The player's own server character id, so a farm row belonging to them can be told apart from a
    /// teammate's: only their own may be measured against what the plugin can see.
    /// </param>
    /// <param name="log">Diagnostics sink.</param>
    /// <param name="save">Persists config (remembered team/job/filters).</param>
    /// <param name="openConfig">Opens the settings.</param>
    /// <param name="openImage">Opens a content-hub image in the image window (teamId, resourceId, title).</param>
    /// <param name="ownChatNotice">
    /// Writes one line into the player's own chat log, which nobody else sees. Used to confirm a copied
    /// invitation link, and never with the link in it.
    /// </param>
    /// <param name="hasFeature">Whether the server lists a feature in <c>features</c> of <c>GET /version</c>.</param>
    /// <param name="waiting">What waits in the teams (server 1.5), expired after an answer.</param>
    /// <param name="goals">The goals service: reads the goals of a team and sends the answers (<c>team-goals</c>).</param>
    /// <param name="ownCharacters">The server ids of the characters this machine knows as the player's own.</param>
    /// <param name="quantity">Asks how many each character is to have, for "Menge ändern" and "Als Teamziel festlegen".</param>
    /// <param name="countedInNumbers">Whether an item is collected in numbers, so a goal of the team on it has a quantity.</param>
    /// <param name="isCurrency">Whether an item is gil or a currency, never a goal of a team.</param>
    /// <param name="goalActions">The goal entries of an item's right-click, shared with the game's context menu.</param>
    /// <param name="seStrings">Evaluates the game's text macros (the values in an action's description).</param>
    public TeamsPage(
        PluginConfig config,
        ConfigStore store,
        Localizer localizer,
        TeamsService teams,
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
        GoalItemActions goalActions,
        ISeStringEvaluator seStrings)
    {
        _seStrings = seStrings;
        _hasFeature = hasFeature;
        _quantity = quantity;
        _countedInNumbers = countedInNumbers;
        _isCurrency = isCurrency;
        _goalActions = goalActions;
        _goals = goals;
        _goals.TeamGoalsChanged += OnTeamGoalsChanged;
        _ownCharacters = ownCharacters;
        _teamGoalWidgets = new TeamGoalParts(localizer, goals, AppUrl, OpenExternal, log);
        _waiting = waiting;
        _timesView = new TeamsTimesTab(localizer, teams, waiting, hasFeature, OpenApp, Notify, log) { AbsencesChanged = () => _absencesChanged = true };
        _calendar = new TeamsCalendarTab(teams, config, store, localizer, log, OpenApp, Notify, waiting);
        _myCharacterId = myCharacterId;
        _config = config;
        _store = store;
        _localizer = localizer;
        _sourcing = new SourcingView(localizer, world, obtain, holdings, ItemIcon);
        _obtain = obtain;
        _world = world;
        _holdings = holdings;
        _teams = teams;
        _data = data;
        _playerState = playerState;
        _log = log;
        _save = save;
        _openConfig = openConfig;
        _openImage = openImage;
        _ownChatNotice = ownChatNotice;
    }

    /// <summary>
    /// Stands for the calendar on the main window's list of requests: <see cref="OpenCalendar"/> raises it, and the
    /// main window then opens this page and calls <see cref="SelectCalendarTab"/>. It is never drawn itself.
    /// </summary>
    public IMainPage CalendarRequest => _calendarRequest;

    /// <inheritdoc />
    public bool Requested => _requested;

    private string T(string key) => _localizer.Get(key);

    private bool German => _localizer.Language == Localizer.German;

    /// <summary>Asks the main window for this page (the text command, the overview's link).</summary>
    public void Open() => _requested = true;

    /// <summary>
    /// Asks the main window for this page at the team and tab where something waits (the overview's to-do): the
    /// first team in the selector with something open, events before polls before join requests.
    /// </summary>
    public void OpenWaiting()
    {
        _requested = true;
        _jumpToWaiting = true;
    }

    /// <summary>Asks the main window for this page with the calendar tab in front.</summary>
    public void OpenCalendar() => _calendarRequest.Ask();

    /// <summary>
    /// Brings the calendar tab to the front the next time the tabs are drawn, back at the current month and with
    /// a fresh poll requested, as opening the calendar did when it was a window of its own.
    /// </summary>
    public void SelectCalendarTab()
    {
        _selectTabKey = LocKeys.TeamsCalendarOpen;
        _calendar.Reset();
    }

    /// <inheritdoc />
    public void ClearRequest() => _requested = false;

    /// <inheritdoc />
    /// <remarks>A request made while the page is shown has nothing left to ask for.</remarks>
    public void OnShow() => _requested = false;

    /// <inheritdoc />
    /// <remarks>Leaving the page lets go of an invitation link: it is shown once, not kept for later.</remarks>
    public void OnHide()
    {
        _requested = false;
        CloseInvite();
    }

    /// <summary>Shows a short message at the bottom of the main window; good or not. Framework thread only.</summary>
    internal Action<string, bool>? Toast { get; set; }

    /// <summary>Queues a toast from any thread.</summary>
    private void Notify(string text, bool good) => _toasts.Enqueue((text, good));

    /// <summary>
    /// Every frame, whichever page is shown: the outcomes waiting to be said, and forgetting the team reads once their
    /// key is gone. Without a key this page is not offered, so its drawing could never notice (code sweep of 2.0).
    /// Framework thread.
    /// </summary>
    public void Tick()
    {
        while (_toasts.TryDequeue(out var toast))
        {
            Toast?.Invoke(toast.Text, toast.Good);
        }

        // Disconnecting drops every team read, not only the new ones. The line-up and the coverage carry
        // member names and the farm always did; none of it belongs in memory once there is no key to have
        // asked for it with. Another server's key is another account just the same.
        var address = _store.HasKey ? _store.AddressKey : null;
        if (_keyedAddress is not null && !string.Equals(address, _keyedAddress, StringComparison.Ordinal))
        {
            ForgetTeamReads();
        }

        _keyedAddress = address;
    }

    /// <inheritdoc />
    public void Draw(ArFrame ar)
    {
        if (!_store.HasKey || !_config.Enabled || !_config.SyncTeams)
        {
            ar.EmptyState(T(LocKeys.TeamsOpen), T(LocKeys.TeamsDisabledHint), FontAwesomeIcon.Users);
            if (ar.Button(T(LocKeys.OpenSettings), ButtonKind.Tonal))
            {
                _openConfig();
            }

            return;
        }

        if (_teams.LastOutcome == TeamsPollOutcome.ScopeMissing)
        {
            ar.Callout(T(LocKeys.TeamsOpen), T(LocKeys.TeamsScopeHint), CalloutKind.Warning);
        }

        DrawHeader(ar);
        DrawTabs(ar);
    }

    /// <summary>The tabs the team and the server offer now, in their order.</summary>
    private List<TeamsTab> OfferedTabs()
    {
        var tabs = new List<TeamsTab>
        {
            new(LocKeys.TeamsTabEvents, "termine", DrawEvents),
            new(LocKeys.TeamsCalendarOpen, "kalender", DrawCalendar),
        };

        // Times and polls (server 1.5): only where the server lists them, so an older server never shows
        // a tab whose every read would answer 404.
        if (_timesView.Offered && CurrentTeam() is { } timesTeam)
        {
            tabs.Add(new(LocKeys.TeamsTabTimes, "zeiten", a => _timesView.Draw(a, timesTeam.Id)));
        }

        // Only where the server sends the line-up summary. A server before 1.4 answers the line-up read with
        // a 404, which this page would have to render as "not a member of this team": false, and alarming
        // to a member reading it. The field's presence is the test, agreed with the server side, not a
        // version number.
        if (ServesLineup(CurrentTeam()))
        {
            tabs.Add(new(LocKeys.TeamsTabLineup, "overview", DrawLineup));
        }

        tabs.Add(new(LocKeys.TeamsTabMit, "mit", DrawMit));
        tabs.Add(new(LocKeys.TeamsTabContent, "inhalte", DrawContent));

        // The shared goals: only where the server offers the goals to read.
        if (_hasFeature(FeatureNames.GoalsProgress))
        {
            tabs.Add(new(LocKeys.TeamsTabGoals, "ziele", DrawGoals));
        }

        tabs.Add(new(LocKeys.TeamsTabFarm, "farm", DrawFarm));
        tabs.Add(new(LocKeys.TeamsTabLogs, "logs", DrawLogs));
        tabs.Add(new(LocKeys.TeamsTabAbsence, "termine", DrawAbsence));
        return tabs;
    }

    private void DrawTabs(ArFrame ar)
    {
        var tabs = OfferedTabs();

        // A tab asked for from outside waits until it is offered; one that is gone falls back to the first.
        if (_selectTabKey is { } wanted && tabs.Exists(t => t.Key == wanted))
        {
            _tabKey = wanted;
            _selectTabKey = null;
        }

        // Identified by the text key, not the visible text (which follows the language) and not the slug
        // (events and absences share one).
        var index = Math.Max(0, tabs.FindIndex(t => t.Key == _tabKey));
        ar.Tabs("##eaTeamsTabs", ref index, [.. tabs.Select(t => T(t.Key))]);
        var tab = tabs[index];
        _tabKey = tab.Key;

        // Opening the times tab is when the contract says to read the polls.
        if (tab.Slug == "zeiten" && _activeTab != tab.Slug)
        {
            _timesView.Invalidate();
        }

        // And opening the goals tab is when the contract says to read the shared goals.
        if (tab.Slug == "ziele" && _activeTab != tab.Slug)
        {
            _goalsSlot.Reset();
            _teamGoalsSlot.Reset();
            _teamGoalWidgets.Reset();
            _boardMessage = null;
        }

        _activeTab = tab.Slug;

        // Tabs that can preselect something on the web page set this while drawing.
        _activeQuery = string.Empty;
        tab.Draw(ar);

        // The vertical mit timeline fills the room down to the window's bottom; a gap after it would make the page
        // a few pixels taller than the window and add a second scrollbar.
        if (tab.Slug != "mit" || !_config.TeamsMitVertical)
        {
            ar.Gap();
        }
    }

    /// <summary>
    /// The calendar tab. It has no buttons of its own: the header's refresh and website link serve it, the link
    /// opening the website's calendar at the day picked here.
    /// </summary>
    private void DrawCalendar(ArFrame ar)
    {
        _calendar.Draw(ar);
        _activeQuery = _calendar.WebQuery;
    }

    /// <summary>Selects the team and the tab the overview's to-do leads to; nothing waiting leaves both as they are.</summary>
    private void JumpToWaiting(List<TeamSummary> teams)
    {
        var pick = WaitingJump.Pick(
            [.. teams.Select(t => t.Id)],
            _waiting.For,
            _timesView.Offered,
            id => ServesLineup(teams.Find(t => t.Id == id)));
        if (pick is not { } jump)
        {
            return;
        }

        var index = teams.FindIndex(t => t.Id == jump.TeamId);

        // Remembered as if picked in the selector.
        SelectTeam(index, jump.TeamId);

        _selectTabKey = jump.Tab switch
        {
            WaitingTab.Events => LocKeys.TeamsTabEvents,
            WaitingTab.Times => LocKeys.TeamsTabTimes,
            _ => LocKeys.TeamsTabLineup,
        };
    }

    // --- Header: team picker + refresh + help + open-in-web ---------------------------------------

    private void DrawHeader(ArFrame ar)
    {
        EnsureTeams();
        var teams = _teamsSlot.Value?.Data ?? [];
        if (teams.Count > 0)
        {
            if (_teamIndex >= teams.Count)
            {
                _teamIndex = 0;
            }

            // The remembered team once, and before the jump, which would otherwise be taken back by it.
            if (!_lastTeamApplied)
            {
                _lastTeamApplied = true;
                _teamIndex = Math.Max(0, teams.FindIndex(t => t.Id == _config.TeamsLastTeamId));
            }

            if (_jumpToWaiting)
            {
                _jumpToWaiting = false;
                JumpToWaiting(teams);
            }

            // The short form of what each team still needs rides on its entry, so the whole list can be read
            // without switching teams. The written-out form for the selected team follows below the row.
            var names = teams.Select(t => LineupText.TeamLabel(t.Name ?? $"#{t.Id}", t.LineupSummary, _localizer)).ToArray();

            // As wide as the longest entry needs (within reason): at a fixed width the summary was cut off.
            var longest = names.Length == 0 ? 0f : names.Max(n => ImGui.CalcTextSize(n).X);
            var width = Math.Clamp(longest + ImGui.GetFrameHeight() + ar.Px(ar.Style.SpaceUnit * 6f), ar.Px(320f), ar.Px(560f));
            var idxRef = _teamIndex;
            ImGui.SetNextItemWidth(width);
            if (ar.Combo(T(LocKeys.TeamsTeamLabel), ref idxRef, names))
            {
                SelectTeam(idxRef, teams[idxRef].Id);
            }

            ImGui.SameLine();
        }
        else if (_teamsSlot.Loading)
        {
            ar.RowText(T(LocKeys.TeamsLoading), ar.Style.TextMuted);
            ImGui.SameLine();
        }
        else if (_teamsSlot.Error is { } err)
        {
            ar.Callout(T(LocKeys.TeamsOpen), err, CalloutKind.Error);
        }
        else
        {
            ar.RowText(T(LocKeys.TeamsNoTeams), ar.Style.TextMuted);
            ImGui.SameLine();
        }

        if (ar.Button(T(LocKeys.TeamsRefresh), FontAwesomeIcon.Sync, ButtonKind.Tonal))
        {
            RefreshAll();
        }

        // The two links at the right edge, apart from the team and its refresh.
        using (ar.AlignEnd("##eaTeamsHeaderLinks"))
        {
            if (CurrentTeam() is { } team)
            {
                // Open the page matching the active tab, preselecting whatever the tab currently shows.
                if (ar.Link(T(LocKeys.TeamsOpenWeb) + "##teamweb", LinkKind.External))
                {
                    OpenApp($"/teams/{team.Id}/{_activeTab}{_activeQuery}");
                }

                ar.GroupGap();
            }

            if (ar.Link(T(LocKeys.TeamsHelp) + "##teamhelp", LinkKind.Help))
            {
                OpenApp("/hilfe/plugin-sync");
            }
        }

        // What the selected team still needs is said once, in its entry of the picker. The written-out line
        // that stood below said the same again (2.0 review). A tab's own outcome ("Saved.") is shown beside
        // what it answered, not up here. The section step sets the team block apart from the tabs below it.
        ar.Space(Spacing.Section);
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

    // --- Shared drawing --------------------------------------------------------------------------

    /// <summary>What a tab shows without a team.</summary>
    private void NoTeams(ArFrame ar) => ar.EmptyState(T(LocKeys.TeamsOpen), T(LocKeys.TeamsNoTeams), FontAwesomeIcon.Users);

    /// <summary>What a tab shows while its read is on its way.</summary>
    private void Loading(ArFrame ar)
    {
        ar.Caption(T(LocKeys.TeamsLoading));
        ar.Skeleton(3);
    }

    /// <summary>A read or a write that failed, in the player's words.</summary>
    private void Error(ArFrame ar, string text) => ar.Callout(T(LocKeys.TeamsOpen), text, CalloutKind.Error);

    /// <summary>
    /// The aggregate attendance of an event: all present (a tick), unclear (a clock) or someone missing (a cross),
    /// and its words for the hover. The same marks stand in the calendar's legend.
    /// </summary>
    internal static (BadgeState State, string LabelKey) EventStatus(CalendarOccurrence o)
    {
        if (o.No > 0)
        {
            return (BadgeState.Miss, LocKeys.TeamsCalMissing);
        }

        if (o.Total > 0 && o.Yes >= o.Total)
        {
            return (BadgeState.Ok, LocKeys.TeamsCalAllPresent);
        }

        return (BadgeState.Wait, LocKeys.TeamsCalUnclear);
    }

    /// <summary>The legend entries of <see cref="EventStatus"/>: the marks its markers carry, in their colours.</summary>
    internal static LegendEntry[] EventStatusLegend(Localizer loc) =>
    [
        LegendEntry.FromState(BadgeState.Ok, loc.Get(LocKeys.TeamsCalAllPresent)),
        LegendEntry.FromState(BadgeState.Wait, loc.Get(LocKeys.TeamsCalUnclear)),
        LegendEntry.FromState(BadgeState.Miss, loc.Get(LocKeys.TeamsCalMissing)),
    ];

    /// <summary>
    /// An event's attendance as a marker without words (the mark alone keeps the one-line rows short), its
    /// words on hover. Centred on the row's text before it.
    /// </summary>
    internal static void EventStatusMark(ArFrame ar, Localizer loc, CalendarOccurrence o)
    {
        var (state, key) = EventStatus(o);
        ar.Badge(string.Empty, state, compact: true);
        ar.Tooltip(loc.Get(key));
    }

    /// <summary>
    /// An event's date and time on a row of controls: muted when it is past or the player signed off, and struck
    /// through when they signed off, so that state reads by its shape too.
    /// </summary>
    internal static void EventText(ArFrame ar, string text, bool muted, bool struck)
    {
        ar.RowText(text, muted ? ar.Style.TextMuted : ar.Style.Text);
        if (struck)
        {
            // The row text sits on the middle of its item, so the middle of the item is the middle of the text.
            var min = ImGui.GetItemRectMin();
            var max = ImGui.GetItemRectMax();
            var midY = (min.Y + max.Y) / 2f;
            ImGui.GetWindowDrawList().AddLine(new Vector2(min.X, midY), new Vector2(max.X, midY), ar.Style.TextMuted, ar.Px(1f));
        }
    }

    /// <summary>The game's ClassJob id of a job code ("PLD"), or null for a code the library does not know.</summary>
    private static uint? JobId(string? code) =>
        string.IsNullOrWhiteSpace(code)
            ? null
            : ArsenalUI.Core.Game.Jobs.All.FirstOrDefault(j => string.Equals(j.Abbreviation, code.Trim(), StringComparison.OrdinalIgnoreCase))?.Id;

    // --- Helpers ----------------------------------------------------------------------------------

    /// <summary>The game's icon of an item, or 0 where the id is unknown.</summary>
    private uint ItemIcon(long itemId) =>
        itemId is > 0 and <= uint.MaxValue ? _data.GetExcelSheet<Lumina.Excel.Sheets.Item>()?.GetRowOrDefault((uint)itemId)?.Icon ?? 0u : 0u;

    /// <summary>
    /// One of the game's generic icons (a slot's category, the mount guide) from its sheet row, read from the
    /// game data once and kept; 0 where the row is not there.
    /// </summary>
    private uint SheetIcon(IconRow row)
    {
        if (_sheetIcons.TryGetValue(row, out var known))
        {
            return known;
        }

        var icon = row.Sheet switch
        {
            IconSheet.ItemSearchCategory => (uint)(_data.GetExcelSheet<Lumina.Excel.Sheets.ItemSearchCategory>()?.GetRowOrDefault(row.Row)?.Icon ?? 0),
            IconSheet.MainCommand => (uint)(_data.GetExcelSheet<Lumina.Excel.Sheets.MainCommand>()?.GetRowOrDefault(row.Row)?.Icon ?? 0),
            _ => (uint)(_data.GetExcelSheet<Lumina.Excel.Sheets.ItemUICategory>()?.GetRowOrDefault(row.Row)?.Icon ?? 0),
        };
        _sheetIcons[row] = icon;
        return icon;
    }

    /// <summary>The game's generic icon of a gear slot (its item category), or 0 for a code that is no slot.</summary>
    private uint SlotIcon(string slot) => DropIconRules.ForSlot(slot) is { } row ? SheetIcon(row) : 0u;

    private CultureInfo Culture() => German ? new CultureInfo("de-DE") : CultureInfo.InvariantCulture;

    private string LocalDate(string? iso) =>
        DateOnly.TryParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d.ToDateTime(TimeOnly.MinValue).ToString(German ? "dd.MM.yyyy" : "MM/dd/yyyy", CultureInfo.InvariantCulture)
            : iso ?? string.Empty;

    /// <summary>"1 Kill · 3 Wipes": each count as its own singular/plural pair.</summary>
    private string KillsWipes(int kills, int wipes) => $"{Kills(kills)} · {Wipes(wipes)}";

    private string UnixDate(long unixSeconds)
    {
        if (unixSeconds <= 0)
        {
            return string.Empty;
        }

        var dt = DateTimeOffset.FromUnixTimeSeconds(unixSeconds).LocalDateTime;
        return dt.ToString(German ? "dd.MM.yyyy" : "MM/dd/yyyy", CultureInfo.InvariantCulture);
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
        _timesView.Forget();
        _teams.ForgetCalendar();
        _waiting.Clear();
        _waiting.Expire();
        _teamIndex = 0;
        _lastTeamApplied = false;
        LeaveTeam();
    }

    /// <summary>Lets go of everything that belongs to the team shown until now.</summary>
    /// <remarks>
    /// A link belongs to the team it was made for; under another it would invite somebody to the wrong one. An absence
    /// being changed belongs to its team too: saved from another, it was created there and stayed here.
    /// </remarks>
    private void LeaveTeam()
    {
        _planIndex = 0;

        // The mit tab looks up the plan remembered for the team it shows next, on whichever tab the team changed.
        _mitTeamId = 0;
        _mitCache = null;
        _selectedJob = null;
        _coverageOpen = null;
        _boardMessage = null;
        CloseInvite();
        LeaveAbsenceForm();
    }

    /// <summary>Shows another team and remembers it for the next session.</summary>
    private void SelectTeam(int index, long teamId)
    {
        if (index != _teamIndex)
        {
            _teamIndex = index;
            LeaveTeam();
        }

        _lastTeamApplied = true;
        if (_config.TeamsLastTeamId != teamId)
        {
            _config.TeamsLastTeamId = teamId;
            _save();
        }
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
        var epoch = slot.Epoch;
        _ = Task.Run(async () =>
        {
            try
            {
                var res = await call(CancellationToken.None).ConfigureAwait(false);
                if (slot.Epoch != epoch)
                {
                    // Asked for with a key that is gone.
                    return;
                }

                if (res.IsSuccess)
                {
                    slot.Value = res.Value;
                    slot.LoadedKey = key;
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
                if (slot.Epoch == epoch)
                {
                    slot.Error = _localizer.Get(LocKeys.TeamsErrorGeneric);
                }
            }
            finally
            {
                if (slot.Epoch == epoch)
                {
                    slot.Loading = false;
                }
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

    /// <summary>A team's goals were written (off the UI thread): the board reads them again when next drawn.</summary>
    private void OnTeamGoalsChanged(long teamId) => _teamGoalsChanged = true;

    /// <inheritdoc />
    public void Dispose()
    {
        _goals.TeamGoalsChanged -= OnTeamGoalsChanged;
        _teamGoalWidgets.Dispose();
        _boardCts.Cancel();
        _boardCts.Dispose();
    }

    /// <summary>One tab of the page: its text key, its slug on the website, and how it is drawn.</summary>
    private sealed record TeamsTab(string Key, string Slug, Action<ArFrame> Draw);

    /// <summary>The calendar's place on the main window's list of requests; never drawn.</summary>
    private sealed class CalendarAsk : IMainPage
    {
        private bool _asked;

        public bool Requested => _asked;

        public void Ask() => _asked = true;

        public void Draw(ArFrame ar)
        {
        }

        public void ClearRequest() => _asked = false;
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

        /// <summary>What <see cref="Value"/> was read for: while another key loads, it is still the old one's.</summary>
        public volatile string? LoadedKey;

        /// <summary>Counts the times the slot was emptied, so a read from before does not fill it again.</summary>
        public volatile int Epoch;

        public void Reset()
        {
            Key = null;
            Has = false;
            Error = null;
        }

        /// <summary>Like <see cref="Reset"/>, and lets go of the value and of a read under way too.</summary>
        public void Forget()
        {
            Epoch++;
            Reset();
            Loading = false;
            Value = null;
            LoadedKey = null;
        }
    }
}
