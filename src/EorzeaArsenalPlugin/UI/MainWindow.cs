using System.Numerics;
using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Plugin.Configuration;
using EorzeaArsenal.Plugin.UI.Pages;

namespace EorzeaArsenal.Plugin.UI;

/// <summary>The pages of the main window, in the order of its navigation rail.</summary>
public enum MainPage
{
    /// <summary>Connection, last push, open questions, quick actions.</summary>
    Overview,

    /// <summary>Gear vs BiS, the purchase advisor and the preview of what will be sent.</summary>
    Gear,

    /// <summary>The gearset reconciliation.</summary>
    Review,

    /// <summary>The goals.</summary>
    Goals,

    /// <summary>The relic progress.</summary>
    Relics,

    /// <summary>Teams, with the calendar as one of its tabs.</summary>
    Teams,

    /// <summary>The plugin's log.</summary>
    Log,

    /// <summary>What the plugin may send.</summary>
    Sharing,

    /// <summary>The settings, with the connection.</summary>
    Settings,

    /// <summary>The release notes.</summary>
    WhatsNew,
}

/// <summary>What the main window asks the plugin to decide which pages it offers.</summary>
public sealed class MainWindowRules
{
    /// <summary>Whether a key is connected and the third-party notice acknowledged; without both only the pages usable without them are offered.</summary>
    public required Func<bool> Connected { get; init; }

    /// <summary>Whether the teams are switched on.</summary>
    public required Func<bool> TeamsOffered { get; init; }

    /// <summary>Whether the server has the relic helper.</summary>
    public required Func<bool> RelicsOffered { get; init; }

    /// <summary>Whether the server offers the goals to read.</summary>
    public required Func<bool> GoalsOffered { get; init; }

    /// <summary>
    /// The decisions waiting in the reconciliation, or null when it has nothing to show at all (then the page
    /// is not offered, as the menu entry was not).
    /// </summary>
    public required Func<int?> ReviewWaiting { get; init; }

    /// <summary>What waits for the player's answer in the teams, 0 when nothing does.</summary>
    public required Func<int> TeamsWaiting { get; init; }

    /// <summary>Whether the release notes of the running version are still unread.</summary>
    public required Func<bool> UnseenNotes { get; init; }

    /// <summary>Starts a push now, for the toolbar; null leaves the button out.</summary>
    public Action? PushNow { get; init; }

    /// <summary>The main switch, shown in the toolbar on every page.</summary>
    public Func<bool>? MainSwitch { get; init; }

    /// <summary>Sets the main switch.</summary>
    public Action<bool>? SetMainSwitch { get; init; }

    /// <summary>Opens the settings, for a page that waits for the main switch.</summary>
    public required Action OpenSettings { get; init; }

    /// <summary>When the last push went through, or <see langword="null"/> before the first; shown in the toolbar.</summary>
    public Func<DateTimeOffset?>? LastPush { get; init; }

    /// <summary>Actions for the command palette (the magnifier in the title bar) besides the pages: text key, action, icon.</summary>
    public IReadOnlyList<(string LabelKey, Action Run, FontAwesomeIcon Icon)> Commands { get; init; } = [];
}

/// <summary>
/// The one main window of 2.0 (blueprint section 8, <c>docs/agents/ui-2-0-redesign.md</c>): a navigation rail
/// decides what it shows. Each page, or each tab of a page, is an <see cref="IMainPage"/>: drawn with
/// ArsenalUI (the 1.x windows were hosted unchanged while the migration ran; all are pages now).
/// </summary>
/// <remarks>
/// The page shown is told when it comes and goes (<see cref="IMainPage.OnShow"/>, <see cref="IMainPage.OnHide"/>),
/// so the reads that hang on opening a view still happen. A page that asks for itself while hidden is opened;
/// one that says it has finished sends the window back to the overview.
/// </remarks>
public sealed class MainWindow : ArsenalWindow
{
    private readonly Localizer _localizer;
    private readonly PluginConfig _config;
    private readonly Action _save;
    private readonly MainWindowRules _rules;
    private readonly Dictionary<MainPage, PageEntry> _pages = [];
    private readonly Dictionary<IMainPage, (MainPage Page, int Tab, Action? After)> _requests = [];
    private readonly List<PageEntry> _shown = [];
    private readonly List<PageEntry> _rail = [];
    private readonly List<(string LabelKey, FontAwesomeIcon Icon, Action Run)> _railActions = [];
    private readonly HashSet<IMainPage> _visible = [];
    private readonly List<(TitleButton Button, string TooltipKey, Func<bool>? Attention)> _buttons = [];
    private string _navSignature = string.Empty;
    private MainPage _current = MainPage.Overview;

    /// <summary>The page shown, by name, for a report's context.</summary>
    internal string CurrentPageName => _current.ToString();

#if EORZEA_ARSENAL_DEVTOOLS
    // Developer tools: the next frame of the page shown throws, to see ArsenalUI's error page.
    private bool _failNextPage;

    /// <summary>Makes the page shown throw once while it is drawn, to try the error page (developer tools).</summary>
    internal void FailNextPageDraw() => _failNextPage = true;
#endif
    private MainPage? _pendingPage;

    /// <summary>Creates the window.</summary>
    /// <param name="ui">The interface library's host.</param>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="config">Live config, for the stored window state.</param>
    /// <param name="save">Persists the config.</param>
    /// <param name="rules">Which pages are offered.</param>
    /// <param name="pages">What each page shows.</param>
    public MainWindow(ArsenalUi ui, Localizer localizer, PluginConfig config, Action save, MainWindowRules rules, MainPages pages)
        : base(ui, "Eorzea Arsenal", "main")
    {
        _localizer = localizer;
        _config = config;
        _save = save;
        _rules = rules;

        Size = new Vector2(1100f, 760f);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(980f, 480f) };

        Add(MainPage.Overview, LocKeys.NavOverview, FontAwesomeIcon.Home, () => _rules.Connected(), [pages.Overview], []);
        Add(MainPage.Gear, LocKeys.NavGear, FontAwesomeIcon.BalanceScale, () => _rules.Connected(),
            [pages.Bis, pages.Advisor, pages.Preview], [LocKeys.BisOpen, LocKeys.AdvisorOpen, LocKeys.GearTabPreview], group: LocKeys.NavGroupCharacter);
        // Offered while something waits, and while it is shown: after the last answer it says so and then goes by itself.
        Add(MainPage.Review, LocKeys.NavReview, FontAwesomeIcon.QuestionCircle,
            () => _rules.Connected() && (_rules.ReviewWaiting() is not null || _visible.Contains(pages.Review)), [pages.Review], [], needsSwitch: true, group: LocKeys.NavGroupCharacter);
        Add(MainPage.Goals, LocKeys.GoalOpen, FontAwesomeIcon.Bullseye, () => _rules.Connected() && _rules.GoalsOffered(), [pages.Goals], [], needsSwitch: true, group: LocKeys.NavGroupCharacter);
        Add(MainPage.Relics, LocKeys.RelicOpen, FontAwesomeIcon.Gem, () => _rules.Connected() && _rules.RelicsOffered(), [pages.Relics], [], needsSwitch: true, group: LocKeys.NavGroupCharacter);
        Add(MainPage.Teams, LocKeys.TeamsOpen, FontAwesomeIcon.Users, () => _rules.Connected() && _rules.TeamsOffered(), [pages.Teams], [], needsSwitch: true, group: LocKeys.NavGroupTeam);
        Add(MainPage.Log, LocKeys.OpenLog, FontAwesomeIcon.ClipboardList, () => true, [pages.Log], [], inRail: false);
        Add(MainPage.Sharing, LocKeys.NavSharing, FontAwesomeIcon.ShieldAlt, () => _rules.Connected(), [pages.Sharing], [], group: LocKeys.NavGroupTeam);
        Add(MainPage.Settings, LocKeys.NavSettings, FontAwesomeIcon.Cog, () => true, [pages.Settings], [], group: LocKeys.NavGroupPlugin);
        Add(MainPage.WhatsNew, LocKeys.WhatsNewOpen, FontAwesomeIcon.Gift, () => true, [pages.WhatsNew], [], group: LocKeys.NavGroupPlugin);

        // The calendar is drawn by the Teams page as one of its tabs; asking for it opens that tab.
        _requests[pages.Calendar.Page] = (MainPage.Teams, 0, pages.Calendar.Select);

        RestoreState(new WindowState
        {
            Compact = config.MainWindow.Compact,
            Width = config.MainWindow.Width,
            Height = config.MainWindow.Height,
            ContextOpen = config.MainWindow.ContextOpen,
            Pinned = config.MainWindow.Pinned,
            Opacity = config.MainWindow.Opacity,
            NavFolded = config.MainWindow.NavFolded,
        });
        _pendingPage = Enum.TryParse<MainPage>(config.MainWindow.Page, out var stored) ? stored : null;
        StateChanged += (_, _) => Store();
    }

    /// <summary>The page shown now.</summary>
    public MainPage CurrentPage => _current;

    /// <summary>
    /// Where a problem report was started from, as the report form names it: the page, and on the gear page
    /// the tab. A fixed English word rather than the translated title: whoever triages the report reads it,
    /// and German and English reports should land in the same bucket.
    /// </summary>
    public string ReportLabel => _current switch
    {
        MainPage.Gear => _pages[MainPage.Gear].Tab switch
        {
            1 => "Advisor",
            2 => "Preview",
            _ => "BiS",
        },
        _ => _current.ToString(),
    };

    /// <summary>Adds a title bar button whose tooltip follows the language.</summary>
    /// <param name="icon">The icon.</param>
    /// <param name="tooltipKey">The tooltip's text key.</param>
    /// <param name="click">What it does.</param>
    /// <param name="attention">When it carries the attention dot; null for never.</param>
    public void AddButton(FontAwesomeIcon icon, string tooltipKey, Action click, Func<bool>? attention = null)
    {
        var button = new TitleButton(icon, _localizer.Get(tooltipKey), click);
        _buttons.Add((button, tooltipKey, attention));
        Buttons.Add(button);
    }

    /// <summary>
    /// Adds an entry at the end of the rail that runs an action instead of showing a page (the problem report,
    /// which is a window of its own); ArsenalUI keeps the page shown selected (`NavItem.Action`, 1.3).
    /// </summary>
    /// <param name="labelKey">The entry's text key.</param>
    /// <param name="icon">The icon, the same as the action's title bar button.</param>
    /// <param name="run">What it does.</param>
    public void AddRailAction(string labelKey, FontAwesomeIcon icon, Action run)
    {
        _railActions.Add((labelKey, icon, run));
        _navSignature = string.Empty;
    }

    /// <summary>
    /// Opens the window on <paramref name="page"/>, unfolded, or on the first offered page when that one is not
    /// offered (not connected yet, for example).
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="tab">The tab on a page with tabs; null keeps the tab it had.</param>
    public void OpenOn(MainPage page, int? tab = null)
    {
        RefreshNavigation();
        var entry = _pages[page];
        if (tab is { } t && t >= 0 && t < entry.Tabs.Length)
        {
            entry.Tab = t;
        }

        SelectPage(_shown.Contains(entry) ? page : _shown[0].Id);
        if (IsCompact)
        {
            SetCompact(false);
        }

        IsOpen = true;
    }

    /// <inheritdoc />
    public override void PreOpenCheck()
    {
        // Runs every frame, also while the window is closed: the rail follows what is offered, a page asking
        // to be shown is opened, and the pages are told when they come and go.
        RefreshNavigation();
        TakeRequests();
        Sync();

        // Escape closes the window, except while a page asks something only once: a question closed by the key that
        // closes everything was never read.
        RespectCloseHotkey = !_visible.Any(p => p.AsksOnce);
    }

    // The folded bar shows nothing but the title (operator, 2.0 review): no DrawCompactStatus override.

    /// <inheritdoc />
    protected override bool HasToolbar => _rules.Connected() && _rules.PushNow is not null;

    /// <summary>
    /// The band across the window on every page: the main switch, "push now" and the state, so the essential
    /// never needs a change of page (blueprint section 8). Order by the operator (2.0 review), the state at the right
    /// edge.
    /// </summary>
    protected override void DrawToolbar(ArFrame ar)
    {
        var on = _rules.MainSwitch?.Invoke() ?? true;
        if (_rules.SetMainSwitch is { } set)
        {
            var value = on;
            if (ar.Switch(_localizer.Get(LocKeys.EnablePushMaster), ref value))
            {
                set(value);
            }

            // The switch and "push now" are two groups: the wider gap keeps them apart (2.0 review).
            ar.GroupGap();
        }

        if (_rules.PushNow is { } push && ar.Button(_localizer.Get(LocKeys.PushNow), ButtonKind.Fill, enabled: on))
        {
            push();
        }

        // The state at the right edge (operator order, ArsenalUI 1.2.0 toolbar layout); on a narrow window it
        // starts the next line.
        using (ar.AlignEnd("toolbar-state"))
        {
            ar.StatusDot(on ? StatusKind.Online : StatusKind.Offline);
            ImGui.SameLine();
            if (_rules.LastPush?.Invoke() is { } last)
            {
                // The same localized "... vor 4 Std." as on the overview, not the server-info bar's short "4h".
                ar.TimeAgo(last, _localizer.Get(LocKeys.StatusLastPush));
            }
            else
            {
                ar.RowText($"{_localizer.Get(LocKeys.StatusLastPush)}: {_localizer.Get(LocKeys.StatusNever)}");
            }
        }
    }

    /// <inheritdoc />
    protected override void DrawContent(ArFrame ar)
    {
        var entry = _pages[_current];
        if (entry.Tabs.Length > 1)
        {
            var tab = entry.Tab;
            if (ar.Tabs($"##tabs.{entry.Id}", ref tab, entry.TabLabels(_localizer)) && tab != entry.Tab)
            {
                entry.Tab = tab;
                Store();
            }

            Sync();
            ar.Gap();
        }

        var page = Shown(entry);
        if (!_visible.Contains(page))
        {
            Sync();
        }

#if EORZEA_ARSENAL_DEVTOOLS
        if (_failNextPage)
        {
            _failNextPage = false;
            throw new InvalidOperationException("Test of the error page from the developer tools.");
        }
#endif

        page.Draw(ar);

        // A page that has finished (a reconciliation done, the consent question answered) has nothing left.
        if (_visible.Contains(page) && page.Finished)
        {
            _visible.Remove(page);
            page.OnHide();
            SelectPage(_shown.Exists(p => p.Id == MainPage.Overview) ? MainPage.Overview : _shown[0].Id);
            Sync();
        }
    }

    private void Add(MainPage id, string labelKey, FontAwesomeIcon icon, Func<bool> offered, IMainPage[] tabs, string[] tabKeys, bool inRail = true, string? group = null, bool needsSwitch = false)
    {
        var entry = new PageEntry(id, labelKey, icon, offered, tabs, tabKeys)
        {
            InRail = inRail,
            GroupKey = group,
            SwitchedOff = needsSwitch ? new SwitchedOffPage(_localizer, labelKey, icon, _rules.OpenSettings) : null,
        };
        _pages[id] = entry;
        for (var i = 0; i < tabs.Length; i++)
        {
            _requests[tabs[i]] = (id, i, null);
        }
    }

    /// <summary>A rail group's heading in the language shown; null for an entry without a group (the overview).</summary>
    private string? Group(string? key) => key is null ? null : _localizer.Get(key);

    /// <summary>Rebuilds the rail when what is offered or the language changed, keeping the page shown.</summary>
    private void RefreshNavigation()
    {
        foreach (var (button, key, attention) in _buttons)
        {
            button.Tooltip = _localizer.Get(key);
            button.Attention = attention?.Invoke() ?? false;
        }

        var offered = _pages.Values.Where(p => p.Offered()).OrderBy(p => p.Id).ToList();
        var signature = $"{_localizer.Language}|{string.Join(',', offered.Select(p => (int)p.Id))}";
        if (signature != _navSignature)
        {
            _navSignature = signature;
            _shown.Clear();
            _shown.AddRange(offered);

            // The rail: the offered pages that have an entry there (the log lives in the title bar), then the actions.
            _rail.Clear();
            _rail.AddRange(_shown.Where(p => p.InRail));
            Navigation.Clear();
            foreach (var entry in _rail)
            {
                Navigation.Add(new NavItem(_localizer.Get(entry.LabelKey), entry.Icon) { Group = Group(entry.GroupKey) });
            }

            // Entries that act without changing the page (ArsenalUI 1.3): the problem report opens its window.
            foreach (var (key, icon, run) in _railActions)
            {
                Navigation.Add(new NavItem(_localizer.Get(key), icon) { Group = Group(LocKeys.NavGroupPlugin), Action = run });
            }

            // The command palette (the magnifier in the title bar): the plugin's actions, then every page offered, in the language shown.
            Commands.Clear();
            foreach (var (key, run, icon) in _rules.Commands)
            {
                Commands.Add(new PaletteCommand(_localizer.Get(key), run, icon));
            }

            foreach (var entry in _shown)
            {
                var id = entry.Id;
                Commands.Add(new PaletteCommand(_localizer.Get(entry.LabelKey), () => OpenOn(id), entry.Icon));
            }

            var wanted = _pendingPage ?? _current;
            _pendingPage = null;
            SelectPage(_shown.Exists(p => p.Id == wanted) ? wanted : _shown[0].Id);
        }
        else
        {
            // The player picked another page on the rail (action entries do not change the page).
            if (Page >= 0 && Page < _rail.Count && _rail[Page].Id != _current)
            {
                _current = _rail[Page].Id;
                Store();
            }
        }

        SetCount(MainPage.Review, _rules.ReviewWaiting() ?? 0);
        SetCount(MainPage.Teams, _rules.TeamsWaiting());
    }

    /// <summary>The number beside an entry of the rail; none when nothing waits or the page is not offered.</summary>
    private void SetCount(MainPage page, int waiting)
    {
        var index = _rail.FindIndex(p => p.Id == page);
        if (index >= 0)
        {
            Navigation[index].Count = waiting > 0 ? waiting : null;
        }
    }

    private void SelectPage(MainPage page)
    {
        _current = page;

        // A page without a rail entry (the log) leaves no entry lit.
        var index = _rail.FindIndex(p => p.Id == page);
        if (Page != index)
        {
            Page = index;
        }
    }

    /// <summary>A page that asked for itself while not shown gets its page opened.</summary>
    private void TakeRequests()
    {
        foreach (var (page, (target, tab, after)) in _requests)
        {
            if (_visible.Contains(page) || !page.Requested)
            {
                continue;
            }

            // Shown through Sync, which opens it properly.
            page.ClearRequest();
            OpenOn(target, tab);
            after?.Invoke();
        }
    }

    /// <summary>What an entry shows: its page or tab, or the note that the main switch is off when it lives from the account.</summary>
    private IMainPage Shown(PageEntry entry) =>
        entry.SwitchedOff is { } note && _rules.MainSwitch?.Invoke() == false ? note : entry.Tabs[entry.Tab];

    /// <summary>Shows the page and tab chosen, and hides every other.</summary>
    private void Sync()
    {
        var entry = _pages[_current];
        var shown = Shown(entry);

        // Folded to its bar the window counts as put away, as for the launcher icon: a page nobody sees must not keep
        // the automatic pushes waiting or its reads warm.
        var wanted = IsOpen && (!IsCompact || shown.AsksOnce) ? shown : null;
        foreach (var page in _visible.ToList())
        {
            if (!ReferenceEquals(page, wanted))
            {
                _visible.Remove(page);
                page.OnHide();
            }
        }

        if (wanted is not null && _visible.Add(wanted))
        {
            wanted.OnShow();
        }
    }

    private void Store()
    {
        var state = CaptureState();
        _config.MainWindow = new MainWindowLayout
        {
            Compact = state.Compact,
            Width = state.Width,
            Height = state.Height,
            ContextOpen = state.ContextOpen,
            Pinned = state.Pinned,
            Opacity = state.Opacity,
            NavFolded = state.NavFolded,
            Page = _current.ToString(),
        };
        _save();
    }

    /// <summary>One page: its rail entry and what it shows, one per tab.</summary>
    private sealed class PageEntry(MainPage id, string labelKey, FontAwesomeIcon icon, Func<bool> offered, IMainPage[] tabs, string[] tabKeys)
    {
        public MainPage Id { get; } = id;

        public string LabelKey { get; } = labelKey;

        public FontAwesomeIcon Icon { get; } = icon;

        public Func<bool> Offered { get; } = offered;

        public IMainPage[] Tabs { get; } = tabs;

        public int Tab { get; set; }

        public bool InRail { get; init; } = true;

        public string? GroupKey { get; init; }

        /// <summary>Shown instead while the main switch is off; null for a page that needs nothing from the account.</summary>
        public IMainPage? SwitchedOff { get; init; }

        public IReadOnlyList<string> TabLabels(Localizer localizer) => [.. tabKeys.Select(localizer.Get)];
    }
}

/// <summary>What each page of the main window shows.</summary>
public sealed class MainPages
{
    /// <summary>The overview.</summary>
    public required IMainPage Overview { get; init; }

    /// <summary>Gear vs BiS.</summary>
    public required IMainPage Bis { get; init; }

    /// <summary>The purchase advisor.</summary>
    public required IMainPage Advisor { get; init; }

    /// <summary>The preview of what will be sent.</summary>
    public required IMainPage Preview { get; init; }

    /// <summary>The reconciliation.</summary>
    public required IMainPage Review { get; init; }

    /// <summary>The goals.</summary>
    public required IMainPage Goals { get; init; }

    /// <summary>The relics.</summary>
    public required IMainPage Relics { get; init; }

    /// <summary>The teams.</summary>
    public required IMainPage Teams { get; init; }

    /// <summary>The calendar: drawn inside the teams; asking for it opens that tab through <c>Select</c>.</summary>
    public required (IMainPage Page, Action Select) Calendar { get; init; }

    /// <summary>The log.</summary>
    public required IMainPage Log { get; init; }

    /// <summary>What the plugin may send.</summary>
    public required IMainPage Sharing { get; init; }

    /// <summary>The settings.</summary>
    public required IMainPage Settings { get; init; }

    /// <summary>The release notes.</summary>
    public required IMainPage WhatsNew { get; init; }
}
