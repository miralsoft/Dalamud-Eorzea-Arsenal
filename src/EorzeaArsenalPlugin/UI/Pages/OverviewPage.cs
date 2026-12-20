using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Utility;
using EorzeaArsenal.Core;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;
using EorzeaArsenal.Plugin.Configuration;

namespace EorzeaArsenal.Plugin.UI.Pages;

/// <summary>
/// The overview, the first page of the main window: whether the plugin is connected and what the last push
/// brought, what needs the player (open decisions, waiting team items, the sharing question, unread notes),
/// and the actions that send now. The navigation the 1.x menu carried is the rail's job now.
/// </summary>
public sealed class OverviewPage : IMainPage
{
    private readonly PluginConfig _config;
    private readonly ConfigStore _store;
    private readonly Localizer _localizer;
    private readonly GearSyncService _sync;
    private readonly GearsetMappingService _gearsetMapping;
    private readonly InventorySyncService _inventory;
    private readonly WeeklySyncService _weekly;
    private readonly OverviewActions _actions;

    /// <summary>Creates the page.</summary>
    /// <param name="config">Live config.</param>
    /// <param name="store">Config-backed settings and token store.</param>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="sync">The gear sync, for the last push and its answer.</param>
    /// <param name="gearsetMapping">How the server matched the gearsets.</param>
    /// <param name="inventory">The inventory sync, for its last time.</param>
    /// <param name="weekly">The weekly sync, for its last time.</param>
    /// <param name="actions">What the page reads and does beyond the services.</param>
    public OverviewPage(
        PluginConfig config,
        ConfigStore store,
        Localizer localizer,
        GearSyncService sync,
        GearsetMappingService gearsetMapping,
        InventorySyncService inventory,
        WeeklySyncService weekly,
        OverviewActions actions)
    {
        _config = config;
        _store = store;
        _localizer = localizer;
        _sync = sync;
        _gearsetMapping = gearsetMapping;
        _inventory = inventory;
        _weekly = weekly;
        _actions = actions;
    }

    private string T(string key) => _localizer.Get(key);

    /// <inheritdoc />
    public void Draw(ArFrame ar)
    {
        var connected = _store.HasKey;
        var ready = connected && _config.Enabled;

        // The last push and "push now" sit in the toolbar on every page; the card keeps what only it says.
        using (ar.Card(T(LocKeys.NavOverview), emphasis: true))
        {
            ar.StatusDot(connected ? StatusKind.Online : StatusKind.Offline, connected ? T(LocKeys.StatusConnected) : T(LocKeys.StatusDisconnected));
            if (_sync.LastReport is { } report)
            {
                ar.KeyValue(T(LocKeys.StatusLastResult), PushReportFormatter.StatusText(report, _localizer));
                if (!string.IsNullOrEmpty(report.RequestId))
                {
                    ar.Caption($"request_id: {report.RequestId}");
                }
            }
        }

        DrawNotices(ar);
        ar.Gap();
        DrawToDo(ar);

        ar.Gap();
        using (ar.Card(T(LocKeys.SectionActions)))
        {
            // Each sync with its state the way the toolbar shows the push: a dot, then when it last went through. The
            // buttons share the widest one's width, so the states after them start on one line (ArsenalUI 1.3).
            using (ar.SameWidth("##syncs"))
            {
                if (_config.SyncInventory)
                {
                    if (ar.Button(T(LocKeys.InventorySyncButton), ButtonKind.Tonal, enabled: ready))
                    {
                        _actions.SyncInventory();
                    }

                    SyncState(ar, _inventory.LastSuccessfulSyncUtc);
                }

                if (_config.SyncWeekly)
                {
                    if (ar.Button(T(LocKeys.WeeklySyncButton), ButtonKind.Tonal, enabled: ready))
                    {
                        _actions.SyncWeekly();
                    }

                    SyncState(ar, _weekly.LastSuccessfulSyncUtc);
                }
            }

            if (ar.Link(T(LocKeys.OpenWebApp), LinkKind.External))
            {
                OpenWebApp();
            }
        }
    }

    /// <summary>A sync's state beside its button: a dot, and when it last went through or that it never did.</summary>
    private void SyncState(ArFrame ar, DateTimeOffset? last)
    {
        ar.GroupGap();
        ar.StatusDot(last is null ? StatusKind.Offline : StatusKind.Online);
        ImGui.SameLine();
        if (last is { } when)
        {
            // Only the time: the button before it already names the sync (2.0 review, round 4).
            ar.TimeAgo(when);
        }
        else
        {
            ar.Caption(T(LocKeys.StatusNeverAlone));
        }
    }

    /// <summary>What may sit wrong, each as a notice with its remedy.</summary>
    private void DrawNotices(ArFrame ar)
    {
        if (_sync.IsRateLimited)
        {
            var seconds = Math.Max(0, (int)(_sync.BackoffUntilUtc - DateTimeOffset.UtcNow).TotalSeconds);
            ar.Callout(T(LocKeys.StatusLastPush), _localizer.Get(LocKeys.StatusRateLimited, seconds), CalloutKind.Warning);
        }

        // The server guessed on at least one gearset. Nothing is broken, but the comparison may sit on the wrong
        // set. Two rungs, told apart on purpose: a shared name can be ended by renaming, a positional match not.
        var character = _actions.CurrentCharacter();
        var ambiguous = _gearsetMapping.AmbiguousMatches(character);
        var positional = _gearsetMapping.PositionalMatches(character);
        if (ambiguous > 0)
        {
            ar.Callout(T(LocKeys.NavReview), _localizer.Get(ambiguous == 1 ? LocKeys.StatusGearsetIdentityAmbiguousOne : LocKeys.StatusGearsetIdentityAmbiguous, ambiguous), CalloutKind.Warning);
        }

        if (positional > 0)
        {
            ar.Callout(T(LocKeys.NavReview), _localizer.Get(positional == 1 ? LocKeys.StatusGearsetIdentityPositionalOne : LocKeys.StatusGearsetIdentityPositional, positional), CalloutKind.Warning);
        }

        // Two of the player's own gearsets this side cannot tell apart: without this the only symptom is a BiS
        // comparison that stays empty for them. It carries the remedy, because there is one.
        var twins = _actions.TwinCount();
        if (twins > 0)
        {
            ar.Callout(T(LocKeys.NavGear), _localizer.Get(twins == 1 ? LocKeys.StatusGearsetUnattributedOne : LocKeys.StatusGearsetUnattributedMany, twins), CalloutKind.Warning);
        }
    }

    /// <summary>What waits for the player, one row each, leading to its page; nothing when nothing waits.</summary>
    private void DrawToDo(ArFrame ar)
    {
        var rows = new List<(string Title, string? Detail, FontAwesomeIcon Icon, MainPage Page)>();

        // Decisions in the reconciliation: questions and open rows together, as one carousel walks them.
        if (_actions.ReviewWaiting() is { } waiting and > 0)
        {
            rows.Add((T(LocKeys.NavReview), waiting == 1 ? T(LocKeys.ReviewDecisionsOne) : _localizer.Get(LocKeys.ReviewDecisionsMany, waiting), FontAwesomeIcon.QuestionCircle, MainPage.Review));
        }

        var teams = _actions.TeamsWaiting();
        if (_config.SyncTeams && teams > 0)
        {
            rows.Add((T(LocKeys.TeamsOpen), teams == 1 ? T(LocKeys.StatusOpenItemsOne) : _localizer.Get(LocKeys.StatusOpenItemsMany, teams), FontAwesomeIcon.Users, MainPage.Teams));
        }

        // The sharing question again, while a report the server takes is still off.
        if (_actions.SharingOpen())
        {
            rows.Add((T(LocKeys.NavSharing), T(LocKeys.ConsentHeading), FontAwesomeIcon.ShieldAlt, MainPage.Sharing));
        }

        if (ReleaseNotes.HasUnseen(_config.LastSeenReleaseNotes))
        {
            rows.Add((T(LocKeys.WhatsNewOpen), ReleaseNotes.Latest.Version, FontAwesomeIcon.Gift, MainPage.WhatsNew));
        }

        if (rows.Count == 0)
        {
            return;
        }

        using (ar.Card(T(LocKeys.OverviewToDo)))
        {
            foreach (var (title, detail, icon, page) in rows)
            {
                // A row that opens its page says so: chevron, hover and hand (ArsenalUI 1.2.0).
                if (ar.ListItem(new ListEntry(title) { Subtitle = detail, Icon = icon, Opens = true }))
                {
                    // The team to-do leads to the team and the tab where something waits, not only to the page.
                    if (page == MainPage.Teams)
                    {
                        _actions.OpenTeamsWaiting();
                    }
                    else
                    {
                        _actions.Open(page);
                    }
                }
            }
        }
    }

    private void OpenWebApp()
    {
        // Only http(s) links (the address comes from the settings); never hand the OS shell another scheme.
        var url = WebUrl();
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            Util.OpenLink(url);
        }
    }

    private string WebUrl()
    {
        if (!string.IsNullOrWhiteSpace(_config.WebAppUrl))
        {
            return _config.WebAppUrl.Trim();
        }

        var baseUrl = _store.BaseUrl;
        var idx = baseUrl.IndexOf("/api/", StringComparison.OrdinalIgnoreCase);
        return idx > 0 ? baseUrl[..idx] : baseUrl;
    }
}

/// <summary>What the overview reads and does beyond the services it holds.</summary>
public sealed class OverviewActions
{
    /// <summary>Starts an inventory sync now.</summary>
    public required Action SyncInventory { get; init; }

    /// <summary>Starts a weekly sync now.</summary>
    public required Action SyncWeekly { get; init; }

    /// <summary>Opens a page of the main window.</summary>
    public required Action<MainPage> Open { get; init; }

    /// <summary>The decisions waiting in the reconciliation, or null when it has nothing to show.</summary>
    public required Func<int?> ReviewWaiting { get; init; }

    /// <summary>Opens the Teams page at the team and tab where something waits.</summary>
    public required Action OpenTeamsWaiting { get; init; }

    /// <summary>What waits in the teams.</summary>
    public required Func<int> TeamsWaiting { get; init; }

    /// <summary>Whether a report the server takes is still off, so the sharing question is worth asking again.</summary>
    public required Func<bool> SharingOpen { get; init; }

    /// <summary>The player's own gearsets this side cannot tell apart.</summary>
    public required Func<int> TwinCount { get; init; }

    /// <summary>The logged-in character's hash.</summary>
    public required Func<string?> CurrentCharacter { get; init; }
}
