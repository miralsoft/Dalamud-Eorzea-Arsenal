using System.Numerics;
using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Plugin.Configuration;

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
    /// <summary>Whether a key is connected; without one only the pages usable without it are offered.</summary>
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

    /// <summary>Whether the release notes of the running version are still unread.</summary>
    public required Func<bool> UnseenNotes { get; init; }
}

/// <summary>
/// The one main window of 2.0 (blueprint section 8, <c>docs/agents/ui-2-0-redesign.md</c>): a navigation rail
/// decides what it shows. While the migration runs, each page hosts a window of 1.x unchanged: the window is
/// no longer registered with the window system, and this class opens, draws and closes it as its page comes
/// and goes, so the window's own <c>OnOpen</c> and <c>OnClose</c> still mark the moments its reads hang on.
/// </summary>
/// <remarks>
/// A hosted window that sets its own <c>IsOpen</c> while its page is not shown is asking to be shown: that
/// is how every existing <c>Open()</c> keeps working without knowing about this window. One that clears it
/// while shown has closed itself (a finished reconciliation, an answered consent question), and the window
/// goes back to the overview.
/// </remarks>
public sealed class MainWindow : ArsenalWindow
{
    private readonly Localizer _localizer;
    private readonly PluginConfig _config;
    private readonly Action _save;
    private readonly MainWindowRules _rules;
    private readonly Dictionary<MainPage, PageEntry> _pages = [];
    private readonly Dictionary<Window, (MainPage Page, int Tab, Action? After)> _requests = [];
    private readonly List<PageEntry> _shown = [];
    private readonly HashSet<Window> _visible = [];
    private readonly List<(TitleButton Button, string TooltipKey, Func<bool>? Attention)> _buttons = [];
    private string _navSignature = string.Empty;
    private MainPage _current = MainPage.Overview;
    private MainPage? _pendingPage;

    /// <summary>Creates the window.</summary>
    /// <param name="ui">The interface library's host.</param>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="config">Live config, for the stored window state.</param>
    /// <param name="save">Persists the config.</param>
    /// <param name="rules">Which pages are offered.</param>
    /// <param name="windows">The windows of 1.x the pages host.</param>
    public MainWindow(ArsenalUi ui, Localizer localizer, PluginConfig config, Action save, MainWindowRules rules, HostedWindows windows)
        : base(ui, "Eorzea Arsenal", "main")
    {
        _localizer = localizer;
        _config = config;
        _save = save;
        _rules = rules;

        Size = new Vector2(1100f, 760f);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(760f, 480f) };

        Add(MainPage.Overview, LocKeys.NavOverview, FontAwesomeIcon.Home, () => _rules.Connected(), [windows.Status], []);
        Add(MainPage.Gear, LocKeys.NavGear, FontAwesomeIcon.BalanceScale, () => _rules.Connected(),
            [windows.Bis, windows.Advisor, windows.Preview], [LocKeys.BisOpen, LocKeys.AdvisorOpen, LocKeys.GearTabPreview]);
        Add(MainPage.Review, LocKeys.NavReview, FontAwesomeIcon.QuestionCircle, () => _rules.Connected() && _rules.ReviewWaiting() is not null, [windows.Review], []);
        Add(MainPage.Goals, LocKeys.GoalOpen, FontAwesomeIcon.Bullseye, () => _rules.Connected() && _rules.GoalsOffered(), [windows.Goals], []);
        Add(MainPage.Relics, LocKeys.RelicOpen, FontAwesomeIcon.Gem, () => _rules.Connected() && _rules.RelicsOffered(), [windows.Relics], []);
        Add(MainPage.Teams, LocKeys.TeamsOpen, FontAwesomeIcon.Users, () => _rules.Connected() && _rules.TeamsOffered(), [windows.Teams], []);
        Add(MainPage.Log, LocKeys.OpenLog, FontAwesomeIcon.ClipboardList, () => true, [windows.Log], []);
        Add(MainPage.Sharing, LocKeys.NavSharing, FontAwesomeIcon.ShieldAlt, () => _rules.Connected(), [windows.Consent], []);
        Add(MainPage.Settings, LocKeys.NavSettings, FontAwesomeIcon.Cog, () => true, [windows.Config], []);
        Add(MainPage.WhatsNew, LocKeys.WhatsNewOpen, FontAwesomeIcon.Gift, () => true, [windows.WhatsNew], []);

        // The calendar is drawn by the Teams page as one of its tabs; asking for it opens that tab.
        _requests[windows.Calendar] = (MainPage.Teams, 0, windows.Teams.SelectCalendarTab);

        // Entering the sharing page reads the switches as they are now, like the question did.
        _pages[MainPage.Sharing].OnEnter = windows.Consent.Ask;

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
        MainPage.Settings => "Settings",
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
        // Runs every frame, also while the window is closed: the rail follows what is offered, a hosted
        // window asking to be shown opens its page, and the hosted windows open and close with their page.
        RefreshNavigation();
        TakeRequests();
        Sync();
    }

    /// <inheritdoc />
    protected override void DrawCompactStatus(ArFrame ar) => ar.Caption(_localizer.Get(PageLabel(_current)));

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

        var window = entry.Tabs[entry.Tab];
        if (!_visible.Contains(window))
        {
            Sync();
        }

        window.Draw();

        // A hosted window that cleared its own IsOpen has finished; the page it was on has nothing left.
        if (_visible.Contains(window) && !window.IsOpen)
        {
            _visible.Remove(window);
            window.OnClose();
            SelectPage(_shown.Exists(p => p.Id == MainPage.Overview) ? MainPage.Overview : _shown[0].Id);
            Sync();
        }
    }

    private void Add(MainPage id, string labelKey, FontAwesomeIcon icon, Func<bool> offered, Window[] tabs, string[] tabKeys)
    {
        var entry = new PageEntry(id, labelKey, icon, offered, tabs, tabKeys);
        _pages[id] = entry;
        for (var i = 0; i < tabs.Length; i++)
        {
            _requests[tabs[i]] = (id, i, null);
        }
    }

    private string PageLabel(MainPage page) => _pages[page].LabelKey;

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
            Navigation.Clear();
            foreach (var entry in _shown)
            {
                Navigation.Add(new NavItem(_localizer.Get(entry.LabelKey), entry.Icon));
            }

            var wanted = _pendingPage ?? _current;
            _pendingPage = null;
            SelectPage(_shown.Exists(p => p.Id == wanted) ? wanted : _shown[0].Id);
        }
        else
        {
            // The player picked another entry on the rail.
            var index = Math.Clamp(Page, 0, _shown.Count - 1);
            if (_shown[index].Id != _current)
            {
                _current = _shown[index].Id;
                Store();
            }
        }

        var review = _shown.FindIndex(p => p.Id == MainPage.Review);
        if (review >= 0)
        {
            var waiting = _rules.ReviewWaiting() ?? 0;
            Navigation[review].Count = waiting > 0 ? waiting : null;
        }
    }

    private void SelectPage(MainPage page)
    {
        _current = page;
        var index = _shown.FindIndex(p => p.Id == page);
        if (index >= 0 && Page != index)
        {
            Page = index;
        }
    }

    /// <summary>A hosted window that set its own IsOpen while not shown asks for its page.</summary>
    private void TakeRequests()
    {
        foreach (var (window, (page, tab, after)) in _requests)
        {
            if (_visible.Contains(window) || !window.IsOpen)
            {
                continue;
            }

            // Shown again through Sync, which opens it properly; until then it is closed.
            window.IsOpen = false;
            OpenOn(page, tab);
            after?.Invoke();
        }
    }

    /// <summary>Opens the hosted window of the page and tab shown, and closes every other.</summary>
    private void Sync()
    {
        var entry = _pages[_current];
        var wanted = IsOpen ? entry.Tabs[entry.Tab] : null;
        foreach (var window in _visible.ToList())
        {
            if (!ReferenceEquals(window, wanted))
            {
                _visible.Remove(window);
                window.IsOpen = false;
                window.OnClose();
            }
        }

        if (wanted is not null && _visible.Add(wanted))
        {
            if (entry.OnEnter is { } enter && entry.Tabs.Length == 1)
            {
                enter();
            }

            wanted.IsOpen = true;
            wanted.OnOpen();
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

    /// <summary>One page: its rail entry and the windows it hosts, one per tab.</summary>
    private sealed class PageEntry(MainPage id, string labelKey, FontAwesomeIcon icon, Func<bool> offered, Window[] tabs, string[] tabKeys)
    {
        public MainPage Id { get; } = id;

        public string LabelKey { get; } = labelKey;

        public FontAwesomeIcon Icon { get; } = icon;

        public Func<bool> Offered { get; } = offered;

        public Window[] Tabs { get; } = tabs;

        public int Tab { get; set; }

        public Action? OnEnter { get; set; }

        public IReadOnlyList<string> TabLabels(Localizer localizer) => [.. tabKeys.Select(localizer.Get)];
    }
}

/// <summary>The windows of 1.x the main window's pages host while the migration runs.</summary>
public sealed class HostedWindows
{
    /// <summary>The menu, now the overview.</summary>
    public required StatusWindow Status { get; init; }

    /// <summary>Gear vs BiS.</summary>
    public required BisWindow Bis { get; init; }

    /// <summary>The purchase advisor.</summary>
    public required AdvisorWindow Advisor { get; init; }

    /// <summary>The preview of what will be sent.</summary>
    public required PreviewWindow Preview { get; init; }

    /// <summary>The reconciliation.</summary>
    public required ReviewWindow Review { get; init; }

    /// <summary>The goals.</summary>
    public required GoalsWindow Goals { get; init; }

    /// <summary>The relics.</summary>
    public required RelicWindow Relics { get; init; }

    /// <summary>The teams.</summary>
    public required TeamsWindow Teams { get; init; }

    /// <summary>The calendar, drawn inside the teams.</summary>
    public required CalendarWindow Calendar { get; init; }

    /// <summary>The log.</summary>
    public required LogWindow Log { get; init; }

    /// <summary>The consent question, now the sharing page.</summary>
    public required ConsentWindow Consent { get; init; }

    /// <summary>The settings.</summary>
    public required ConfigWindow Config { get; init; }

    /// <summary>The release notes.</summary>
    public required WhatsNewWindow WhatsNew { get; init; }
}
