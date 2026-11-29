using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using Dalamud.Utility;
using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Api;
using EorzeaArsenal.Core;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;
using EorzeaArsenal.Plugin.Configuration;

namespace EorzeaArsenal.Plugin.UI;

/// <summary>
/// The settings window. Every string is resolved through <see cref="ILocalizer"/> (R6) and it
/// holds no domain logic — it drives <see cref="ConnectionService"/> and <see cref="IApiClient"/>
/// only (R11). Network work runs on background tasks; the draw loop just reflects their state.
/// </summary>
public sealed class ConfigWindow : Window, IDisposable
{
    private static readonly Vector4 Green = new(0.4f, 0.8f, 0.4f, 1f);
    private static readonly Vector4 Red = new(0.9f, 0.4f, 0.4f, 1f);
    private static readonly Vector4 Yellow = new(0.9f, 0.8f, 0.3f, 1f);
    private static readonly Vector4 Dim = new(0.65f, 0.65f, 0.65f, 1f);

    private readonly PluginConfig _config;
    private readonly ConfigStore _store;
    private readonly Localizer _localizer;
    private readonly ConnectionService _connection;
    private readonly IApiClient _api;
    private readonly KeyScopeService _keyScopes;
    private readonly ILog _log;
    private readonly Action _save;

    /// <summary>What the host's interface language resolves to, for the "same as the host" entry.</summary>
    private readonly Func<string> _hostLanguage;
    private readonly Func<bool> _collectionOffered;
    private readonly Action _syncCollectionAgain;
    private readonly Func<bool> _collectionJustSynced;
    private readonly Func<bool> _achievementsNeedWindow;
    private readonly Func<Task> _refreshFeatures;

    private string _baseUrl;
    private string _webAppUrl;
    private string _pasteKey = string.Empty;
    private bool _armedRestore;
    private bool _restored;

    private CancellationTokenSource? _deviceFlowCts;
    private volatile DeviceCodeResponse? _deviceCode;
    private volatile string _connectStatus = string.Empty;
    private volatile bool _connecting;
    private volatile string _testStatus = string.Empty;
    private string? _lastCopiedDeviceCode;

    /// <summary>Creates the window.</summary>
    /// <param name="config">Live config.</param>
    /// <param name="store">Token/base-URL store.</param>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="connection">Connect/disconnect service.</param>
    /// <param name="api">API client (for the test-connection button).</param>
    /// <param name="keyScopes">What the stored key may do, asked by the test-connection button.</param>
    /// <param name="log">Diagnostics sink.</param>
    /// <param name="save">Persists the config.</param>
    /// <param name="hostLanguage">
    /// The catalogue the host's interface language resolves to. Named in the "same as the host" entry, so
    /// that choice is not made blind.
    /// </param>
    /// <param name="collectionOffered">Whether the server takes the collection (<c>unlock-collection</c>).</param>
    /// <param name="syncCollectionAgain">Sends every kind of the collection in full, for the button.</param>
    /// <param name="collectionJustSynced">Whether a full sync went through a few minutes ago, which greys the button.</param>
    /// <param name="achievementsNeedWindow">
    /// Whether the achievement report is on and the game's full list has never gone up for the character, which
    /// asks to open the achievement window once.
    /// </param>
    /// <param name="refreshFeatures">
    /// Reads the server's features again, after a successful connection test: the natural button to press
    /// after a server update, and it should not wait for the half-hourly read.
    /// </param>
    public ConfigWindow(
        PluginConfig config,
        ConfigStore store,
        Localizer localizer,
        ConnectionService connection,
        IApiClient api,
        KeyScopeService keyScopes,
        ILog log,
        Action save,
        Func<string> hostLanguage,
        Func<bool> collectionOffered,
        Action syncCollectionAgain,
        Func<bool> collectionJustSynced,
        Func<bool> achievementsNeedWindow,
        Func<Task> refreshFeatures)
        : base("Eorzea Arsenal###EorzeaArsenalConfig")
    {
        _refreshFeatures = refreshFeatures;
        _collectionOffered = collectionOffered;
        _achievementsNeedWindow = achievementsNeedWindow;
        _syncCollectionAgain = syncCollectionAgain;
        _collectionJustSynced = collectionJustSynced;
        _config = config;
        _store = store;
        _localizer = localizer;
        _connection = connection;
        _api = api;
        _keyScopes = keyScopes;
        _log = log;
        _save = save;
        _hostLanguage = hostLanguage;
        _baseUrl = config.BaseUrl;
        _webAppUrl = config.WebAppUrl ?? string.Empty;

        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(520, 480),
            MaximumSize = new Vector2(1000, 1400),
        };
    }

    private string T(string key) => _localizer.Get(key);

    /// <summary>A question mark beside the control just drawn, carrying its explanation on hover.</summary>
    /// <param name="text">The explanation, unchanged from when it stood under the control.</param>
    /// <remarks>
    /// Every one of these used to be a full-width paragraph under its switch. Each was right on its own
    /// and the page as a whole became unreadable: two dozen grey paragraphs, and the switches, which are
    /// the thing somebody came for, drowned between them. The text is unchanged and one hover away, so
    /// nothing is lost that anybody was reading on purpose.
    /// </remarks>
    private static void Help(string text)
    {
        ImGui.SameLine(0f, 6f);
        using (ImRaii.PushColor(ImGuiCol.Text, Dim))
        {
            ImGui.TextUnformatted("(?)");
        }

        if (!ImGui.IsItemHovered())
        {
            return;
        }

        using var tip = ImRaii.Tooltip();

        // Wrapped, because these are sentences and a tooltip has no width of its own: without this one
        // runs off the screen as a single line.
        ImGui.PushTextWrapPos(ImGui.GetFontSize() * 24f);
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
    }

    /// <summary>A heading over a group of settings.</summary>
    /// <param name="title">What the group is about.</param>
    /// <remarks>
    /// This is what carries the distinction the hint texts used to make in prose: <b>when</b> something is
    /// sent is a different question from <b>what</b> is sent, and with the prose folded into tooltips the
    /// heading is the only thing left saying so.
    /// </remarks>
    private static void Section(string title)
    {
        ImGui.Spacing();
        ImGui.TextUnformatted(title);
        ImGui.Separator();
        ImGui.Spacing();
    }

    /// <summary>Vertical breathing room between groups: spacing, a rule, and more spacing.</summary>
    private static void GroupGap()
    {
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
    }

    /// <inheritdoc />
    public override void Draw()
    {
        // Bigger, roomier settings: scale the font up and add padding/spacing for legibility.
        ImGui.SetWindowFontScale(1.2f);
        using var framePad = ImRaii.PushStyle(ImGuiStyleVar.FramePadding, new Vector2(7f, 6f));
        using var itemSpace = ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, new Vector2(9f, 10f));

        // First run: the ToS gate is all that's shown until acknowledged (R36).
        if (!_config.TosAccepted)
        {
            DrawTosGate();
            return;
        }

        // Not linked yet: just the "get connected" flow — the tabs appear once connected.
        if (!_store.HasKey)
        {
            DrawConnectPanel();
            return;
        }

        using var tabBar = ImRaii.TabBar("##eaConfigTabs");
        if (!tabBar)
        {
            return;
        }

        Tab(LocKeys.TabSync, DrawSyncTab);
        Tab(LocKeys.TabDisplay, DrawDisplayTab);
        Tab(LocKeys.TabTeams, DrawTeamsTab);
        Tab(LocKeys.TabCharacters, DrawCharacters);
        Tab(LocKeys.TabConnection, DrawConnectionTab);
    }

    private void DrawTeamsTab()
    {
        var enabled = _config.SyncTeams;
        if (ImGui.Checkbox(T(LocKeys.SyncTeams), ref enabled))
        {
            _config.SyncTeams = enabled;
            _save();
        }

        Help(T(LocKeys.SyncTeamsHint));

        Section(T(LocKeys.SectionTeamsDisplay));

        var displayLabels = new[] { T(LocKeys.TeamsDispIconText), T(LocKeys.TeamsDispIcon), T(LocKeys.TeamsDispText) };

        var mit = _config.TeamsMitDisplay;
        ImGui.SetNextItemWidth(240f);
        if (ImGui.Combo(T(LocKeys.TeamsMitDisplayLabel), ref mit, displayLabels, displayLabels.Length))
        {
            _config.TeamsMitDisplay = mit;
            _save();
        }

        Help(T(LocKeys.TeamsMitDisplayHint));

        var res = _config.TeamsResourceDisplay;
        ImGui.SetNextItemWidth(240f);
        if (ImGui.Combo(T(LocKeys.TeamsResourceDisplayLabel), ref res, displayLabels, displayLabels.Length))
        {
            _config.TeamsResourceDisplay = res;
            _save();
        }

        Help(T(LocKeys.TeamsResourceDisplayHint));

        var notes = _config.TeamsShowNotes;
        if (ImGui.Checkbox(T(LocKeys.TeamsShowNotes), ref notes))
        {
            _config.TeamsShowNotes = notes;
            _save();
        }

        Help(T(LocKeys.TeamsShowNotesHint));

        Section(T(LocKeys.SectionTeamsDefaults));

        var jobDefault = _config.TeamsDefaultAllJobs ? 1 : 0;
        var jobLabels = new[] { T(LocKeys.TeamsDefaultCurrentJob), T(LocKeys.TeamsDefaultAllJobsOpt) };
        ImGui.SetNextItemWidth(240f);
        if (ImGui.Combo(T(LocKeys.TeamsDefaultJobLabel), ref jobDefault, jobLabels, jobLabels.Length))
        {
            _config.TeamsDefaultAllJobs = jobDefault == 1;
            _save();
        }

        var showOther = _config.TeamsDefaultShowOther;
        if (ImGui.Checkbox(T(LocKeys.TeamsDefaultShowOther), ref showOther))
        {
            _config.TeamsDefaultShowOther = showOther;
            _save();
        }

        Help(T(LocKeys.TeamsDefaultShowOtherHint));

        var phaseDefault = _config.TeamsDefaultAllPhases ? 0 : 1;
        var phaseLabels = new[] { T(LocKeys.TeamsDefaultPhasesAll), T(LocKeys.TeamsDefaultPhasesFirst) };
        ImGui.SetNextItemWidth(240f);
        if (ImGui.Combo(T(LocKeys.TeamsDefaultPhasesLabel), ref phaseDefault, phaseLabels, phaseLabels.Length))
        {
            _config.TeamsDefaultAllPhases = phaseDefault == 0;
            _save();
        }

        Help(T(LocKeys.TeamsDefaultPhasesHint));

        Section(T(LocKeys.SectionTextSize));

        var eventScale = _config.TeamsEventTextScale;
        ImGui.SetNextItemWidth(240f);
        if (ImGui.SliderFloat(T(LocKeys.TeamsEventScale), ref eventScale, 1f, 1.6f, "%.2fx"))
        {
            _config.TeamsEventTextScale = Math.Clamp(eventScale, 1f, 1.6f);
            _save();
        }

        Help(T(LocKeys.TeamsEventScaleHint));


        var advisorScale = _config.AdvisorTextScale;
        ImGui.SetNextItemWidth(240f);
        if (ImGui.SliderFloat(T(LocKeys.AdvisorScale), ref advisorScale, 1f, 1.6f, "%.2fx"))
        {
            _config.AdvisorTextScale = Math.Clamp(advisorScale, 1f, 1.6f);
            _save();
        }

        Help(T(LocKeys.AdvisorScaleHint));
    }

    private void Tab(string key, Action body)
    {
        using var tab = ImRaii.TabItem(T(key));
        if (!tab)
        {
            return;
        }

        ImGui.Spacing();
        body();
        ImGui.Spacing();
    }

    /// <summary>First-run gate: the ToS notice plus the acceptance checkbox (R36).</summary>
    private void DrawTosGate()
    {
        DrawTosNotice();
        GroupGap();
        DrawTosAccept();
    }

    private void DrawTosNotice()
    {
        ImGui.TextColored(Yellow, T(LocKeys.TosHeader));
        ImGui.Spacing();
        ImGui.TextWrapped(T(LocKeys.TosBody));
    }

    private void DrawTosAccept()
    {
        var accepted = _config.TosAccepted;
        if (ImGui.Checkbox(T(LocKeys.TosAccept), ref accepted))
        {
            _config.TosAccepted = accepted;
            if (!accepted)
            {
                _config.Enabled = false;
            }

            _save();
        }
    }

    /// <summary>
    /// The language, with following the host as the first entry and the default.
    /// </summary>
    /// <remarks>
    /// The first entry names what it currently resolves to, in brackets. Without that it is a choice made
    /// blind: somebody picking "same as the host" has no way of knowing from here what the host is set to,
    /// and the one thing they want to know is whether it lands on the language they read.
    /// </remarks>
    /// <summary>The width of a picker that shows its longest entry whole, at least as wide as the others here.</summary>
    private static float PickerWidth(IEnumerable<string> entries) =>
        Math.Max(260f, entries.Max(e => ImGui.CalcTextSize(e).X) + ImGui.GetFrameHeight() + (ImGui.GetStyle().FramePadding.X * 2f));

    private void DrawLanguage()
    {
        var follows = string.Equals(_config.Language, Localizer.FollowHost, StringComparison.Ordinal);
        var index = follows ? 0 : _config.Language == Localizer.German ? 2 : 1;

        var hostName = _hostLanguage() == Localizer.German ? "Deutsch" : "English";
        string[] labels = [_localizer.Get(LocKeys.LanguageFollowHost, hostName), "English", "Deutsch"];

        // Wide enough for "Same as Dalamud (English)" with its closing bracket; at a fixed 260 it was cut.
        ImGui.SetNextItemWidth(PickerWidth(labels));
        if (ImGui.Combo(T(LocKeys.Language), ref index, labels, labels.Length))
        {
            _config.Language = index switch
            {
                0 => Localizer.FollowHost,
                2 => Localizer.German,
                _ => Localizer.English,
            };

            _localizer.Language = index == 0 ? _hostLanguage() : _config.Language;
            _save();
        }
    }

    private void DrawBaseUrlAndTest()
    {
        ImGui.TextUnformatted(T(LocKeys.BaseUrlLabel));
        ImGui.SetNextItemWidth(-1);
        if (ImGui.InputText("##baseUrl", ref _baseUrl, 256))
        {
            _config.BaseUrl = _baseUrl;

            // Keys belong to an address. Pointing somewhere else must not carry this one along, so the
            // store re-resolves: the key filed for the new host, or none.
            _store.OnAddressChanged();
        }

        Help(T(LocKeys.BaseUrlHint));

        // Say plainly when the plugin is not talking to production — otherwise a bug gets reported
        // against live that only exists on a test server.
        if (_store.IsCustomAddress)
        {
            Wrapped(Yellow, _localizer.Get(LocKeys.BaseUrlCustom, _store.AddressKey));
        }

        if (ImGui.Button(T(LocKeys.TestConnection)))
        {
            RunTestConnection();
        }

        // Wrapped too: an error from the test can be longer than the line beside the button.
        if (!string.IsNullOrEmpty(_testStatus))
        {
            ImGui.SameLine();
            ImGui.TextWrapped(_testStatus);
        }
    }

    /// <summary>Coloured text that wraps at the window edge instead of running out of it.</summary>
    private static void Wrapped(Vector4 color, string text)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, color);
        ImGui.TextWrapped(text);
        ImGui.PopStyleColor();
    }

    /// <summary>The "get connected" flow shown before an account is linked (no tabs yet).</summary>
    private void DrawConnectPanel()
    {
        DrawBaseUrlAndTest();

        ImGui.Separator();
        ImGui.TextUnformatted(T(LocKeys.ConnectHeader));

        using (ImRaii.Disabled(_connecting))
        {
            if (ImGui.Button(T(LocKeys.ConnectDeviceFlow)))
            {
                StartDeviceFlow();
            }
        }

        DrawDeviceFlowState();

        ImGui.Spacing();
        ImGui.TextUnformatted(T(LocKeys.PasteKeyLabel));
        ImGui.SetNextItemWidth(-1);
        ImGui.InputText("##pasteKey", ref _pasteKey, 512, ImGuiInputTextFlags.Password);
        Help(T(LocKeys.PasteKeyHint));
        if (ImGui.Button(T(LocKeys.PasteKeyButton)) && _connection.ConnectWithPastedKey(_pasteKey))
        {
            _pasteKey = string.Empty;
            _connectStatus = T(LocKeys.ConnectSuccess);
        }
    }

    /// <summary>
    /// The last tab: connection status + disconnect, the base URL / test controls, and the ToS
    /// notice (moved here — it is really only relevant during first-time setup).
    /// </summary>
    private void DrawConnectionTab()
    {
        var connected = _store.HasKey;
        ImGui.TextColored(connected ? Green : Red, connected ? T(LocKeys.StatusConnected) : T(LocKeys.StatusDisconnected));
        ImGui.Spacing();

        if (connected && ImGui.Button(T(LocKeys.Disconnect)))
        {
            _connection.Disconnect();
            _connectStatus = string.Empty;
            _deviceCode = null;
        }

        GroupGap();
        DrawBaseUrlAndTest();

        GroupGap();
        DrawTosNotice();
        ImGui.Spacing();
        DrawTosAccept();
    }

    private void DrawDeviceFlowState()
    {
        var code = _deviceCode;
        if (code is not null)
        {
            // Auto-copy the code once when the dialog first shows it (render thread).
            if (_lastCopiedDeviceCode != code.DeviceCode)
            {
                _lastCopiedDeviceCode = code.DeviceCode;
                ImGui.SetClipboardText(code.UserCode);
            }

            ImGui.TextWrapped(T(LocKeys.ConnectOpenBrowser));

            ImGui.TextColored(Yellow, _localizer.Get(LocKeys.ConnectUserCode, code.UserCode));
            ImGui.SameLine();
            ImGui.PushFont(UiBuilder.IconFont);
            if (ImGui.Button($"{FontAwesomeIcon.Copy.ToIconString()}##copyUserCode"))
            {
                ImGui.SetClipboardText(code.UserCode);
            }

            ImGui.PopFont();

            if (ImGui.Button(T(LocKeys.ConnectOpenBrowserAgain)))
            {
                OpenWeb(CompleteVerificationUri(code));
            }

            ImGui.TextDisabled(code.VerificationUri);
        }

        if (_connecting && ImGui.Button(T(LocKeys.ConnectCancel)))
        {
            _deviceFlowCts?.Cancel();
        }

        if (!string.IsNullOrEmpty(_connectStatus))
        {
            ImGui.TextUnformatted(_connectStatus);
        }
    }

    private void DrawSyncTab()
    {
        // The master switch lives here (the "Sync" tab), so a fresh user finds it right where the
        // upload options are — instead of hidden away.
        var enabled = _config.Enabled;
        if (ImGui.Checkbox(T(LocKeys.EnablePushMaster), ref enabled))
        {
            _config.Enabled = _config.TosAccepted && enabled;
            _save();
        }

        Help(T(LocKeys.EnablePushMasterHint));

        // Two headings and not one, because they answer two questions that were being confused. The
        // switches above decide the moment; the switches below decide the contents, and until this
        // distinction was drawn a player could turn every timer off and still see the inventory go up.
        Section(T(LocKeys.SectionWhen));

        var pushOnLogin = _config.PushOnLogin;
        if (ImGui.Checkbox(T(LocKeys.PushOnLogin), ref pushOnLogin))
        {
            _config.PushOnLogin = pushOnLogin;
            _save();
        }

        Help(_localizer.Get(LocKeys.PushOnLoginHint));

        var autoPush = _config.AutoPush;
        if (ImGui.Checkbox(T(LocKeys.AutoPush), ref autoPush))
        {
            _config.AutoPush = autoPush;
            _save();
        }

        Help(_localizer.Get(LocKeys.AutoPushHint, _config.AutoPushIntervalMinutes));

        var pushOnChange = _config.PushOnGearsetChange;
        if (ImGui.Checkbox(T(LocKeys.PushOnChange), ref pushOnChange))
        {
            _config.PushOnGearsetChange = pushOnChange;
            _save();
        }

        Help(T(LocKeys.PushOnChangeHint));

        Section(T(LocKeys.SectionWhat));

        var syncInventory = _config.SyncInventory;
        if (ImGui.Checkbox(T(LocKeys.SyncInventory), ref syncInventory))
        {
            _config.SyncInventory = syncInventory;
            _save();
        }

        Help(T(LocKeys.SyncInventoryHint));

        if (_config.SyncInventory)
        {
            ImGui.Indent();
            var syncRetainers = _config.SyncRetainers;
            if (ImGui.Checkbox(T(LocKeys.SyncRetainers), ref syncRetainers))
            {
                _config.SyncRetainers = syncRetainers;
                _save();
            }

            Help(T(LocKeys.SyncRetainersHint));
            ImGui.Unindent();
        }

        // Its own switch, not nested under the inventory: the currency sync runs with the inventory off.
        var syncCurrencies = _config.SyncCurrencies;
        if (ImGui.Checkbox(T(LocKeys.SyncCurrencies), ref syncCurrencies))
        {
            _config.SyncCurrencies = syncCurrencies;
            _save();
        }

        Help(T(LocKeys.SyncCurrenciesHint));

        // The achievements go with the gear sync and have no switch; the game holds their full list only after
        // its window was opened, and the plugin never asks the game server for it.
        if (_achievementsNeedWindow())
        {
            using (ImRaii.PushColor(ImGuiCol.Text, Yellow))
            {
                ImGui.TextWrapped(T(LocKeys.AchievementsOpenWindow));
            }
        }

        // The collection (server 1.5): its own consent, shown only where the server takes it.
        if (_collectionOffered())
        {
            var collection = _config.ReportCollection;
            if (ImGui.Checkbox(T(LocKeys.ReportCollection), ref collection))
            {
                _config.ReportCollection = collection;
                _save();

                // Just turned on: every kind in full, even if this machine still holds records from before.
                if (collection)
                {
                    _syncCollectionAgain();
                }
            }

            Help(T(LocKeys.ReportCollectionHint));
            if (_config.ReportCollection)
            {
                ImGui.Indent();

                // Greyed for a few minutes after a full sync: another so soon would only send the same again.
                var justSynced = _collectionJustSynced();
                using (ImRaii.Disabled(justSynced))
                {
                    if (ImGui.SmallButton(T(LocKeys.CollectionSyncAgain)))
                    {
                        _syncCollectionAgain();
                    }
                }

                if (justSynced)
                {
                    Help(T(LocKeys.CollectionSyncAgainWait));
                }

                ImGui.Unindent();
            }
        }

        var syncWeekly = _config.SyncWeekly;
        if (ImGui.Checkbox(T(LocKeys.SyncWeekly), ref syncWeekly))
        {
            _config.SyncWeekly = syncWeekly;
            _save();
        }

        Help(T(LocKeys.SyncWeeklyHint));

        var syncTeams = _config.SyncTeams;
        if (ImGui.Checkbox(T(LocKeys.SyncTeams), ref syncTeams))
        {
            _config.SyncTeams = syncTeams;
            _save();
        }

        Help(T(LocKeys.SyncTeamsHint));

        // The two reports of server 1.5, drops and spots, behind one switch: the only thing off by default, as it
        // goes to a shared database rather than serving the player's own data. Last, apart from the rest.
        var shareReports = _config.ShareReports;
        if (ImGui.Checkbox(T(LocKeys.ShareReports), ref shareReports))
        {
            _config.ShareReports = shareReports;
            _save();
        }

        Help(T(LocKeys.ShareReportsHint));
    }

    private void DrawDisplayTab()
    {
        Section(T(LocKeys.SectionInGame));

        var toasts = _config.UseToasts;
        if (ImGui.Checkbox(T(LocKeys.UseToasts), ref toasts))
        {
            _config.UseToasts = toasts;
            _save();
        }

        var bisTooltip = _config.ShowBisTooltip;
        if (ImGui.Checkbox(T(LocKeys.BisTooltipToggle), ref bisTooltip))
        {
            _config.ShowBisTooltip = bisTooltip;
            _save();
        }

        if (_config.ShowBisTooltip)
        {
            ImGui.Indent();
            string[] placements = [T(LocKeys.BisPlacementOverlay), T(LocKeys.BisPlacementTooltip), T(LocKeys.BisPlacementBoth)];
            var placement = (int)_config.BisPlacement;
            ImGui.SetNextItemWidth(220f);
            if (ImGui.Combo(T(LocKeys.BisPlacement), ref placement, placements, placements.Length))
            {
                _config.BisPlacement = (BisTooltipPlacement)Math.Clamp(placement, 0, 2);
                _save();
            }

            Help(T(LocKeys.BisPlacementHint));
            ImGui.Unindent();
        }

        var bisSourcing = _config.BisShowSourcing;
        if (ImGui.Checkbox(T(LocKeys.BisShowSourcing), ref bisSourcing))
        {
            _config.BisShowSourcing = bisSourcing;
            _save();
        }

        Help(T(LocKeys.BisShowSourcingHint));

        var dtrBar = _config.ShowDtrBar;
        if (ImGui.Checkbox(T(LocKeys.ShowDtrBar), ref dtrBar))
        {
            _config.ShowDtrBar = dtrBar;
            _save();
        }

        Help(T(LocKeys.ShowDtrBarHint));

        var whatsNew = _config.ShowWhatsNewOnUpdate;
        if (ImGui.Checkbox(T(LocKeys.WhatsNewOnUpdate), ref whatsNew))
        {
            _config.ShowWhatsNewOnUpdate = whatsNew;
            _save();
        }

        Help(T(LocKeys.WhatsNewOnUpdateHint));

        Section(T(LocKeys.SectionPlugin));

        // Not stretched to the full width: the label beside it ran out of the window. Each picker is as wide as
        // its longest entry needs.
        DrawLanguage();

        var verbosity = (int)_config.Verbosity;
        string[] levels = [T(LocKeys.VerbosityQuiet), T(LocKeys.VerbosityNormal), T(LocKeys.VerbosityVerbose)];
        ImGui.SetNextItemWidth(PickerWidth(levels));
        if (ImGui.Combo(T(LocKeys.Verbosity), ref verbosity, levels, levels.Length))
        {
            _config.Verbosity = (LogVerbosity)verbosity;
            _save();
        }

        ImGui.Spacing();
        ImGui.TextUnformatted(T(LocKeys.WebAppUrlLabel));
        Help(T(LocKeys.WebAppUrlHint));
        ImGui.SetNextItemWidth(-1);
        if (ImGui.InputText("##webAppUrl", ref _webAppUrl, 256))
        {
            _config.WebAppUrl = string.IsNullOrWhiteSpace(_webAppUrl) ? null : _webAppUrl.Trim();
            _save();
        }

        DrawRestoreDefaults();
    }

    /// <summary>
    /// "Restore defaults": the first click asks, the second puts every setting back as a new installation has it
    /// (<see cref="PluginConfig.RestoreDefaults"/>). The connection, the characters and the main switch stay.
    /// </summary>
    private void DrawRestoreDefaults()
    {
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
        if (!_armedRestore)
        {
            if (ImGui.Button(T(LocKeys.SettingsRestore)))
            {
                _armedRestore = true;
                _restored = false;
            }

            Help(T(LocKeys.SettingsRestoreHint));
            if (_restored)
            {
                ImGui.TextColored(Green, T(LocKeys.SettingsRestored));
            }

            return;
        }

        using (ImRaii.PushColor(ImGuiCol.Text, Yellow))
        {
            ImGui.TextWrapped(T(LocKeys.SettingsRestoreAsk));
        }

        if (ImGui.Button(T(LocKeys.SettingsRestoreYes)))
        {
            _config.RestoreDefaults();

            // What the window holds beside the config follows: the language at once, the address field's text.
            _localizer.Language = string.Equals(_config.Language, Localizer.FollowHost, StringComparison.Ordinal)
                ? _hostLanguage()
                : _config.Language;
            _webAppUrl = _config.WebAppUrl ?? string.Empty;
            _save();
            _log.Info("Settings restored to their defaults.");
            _armedRestore = false;
            _restored = true;
        }

        ImGui.SameLine();
        if (ImGui.Button(T(LocKeys.SettingsRestoreNo)))
        {
            _armedRestore = false;
        }
    }

    private void DrawCharacters()
    {
        ImGui.TextUnformatted(T(LocKeys.CharactersHeader));
        Help(T(LocKeys.CharactersHint));
        ImGui.Spacing();

        if (_config.Characters.Count == 0)
        {
            ImGui.TextDisabled(T(LocKeys.CharactersNone));
            return;
        }

        foreach (var (hash, entry) in _config.Characters)
        {
            var enabled = entry.Enabled;
            if (ImGui.Checkbox($"{entry.Name} · {entry.World}##{hash}", ref enabled))
            {
                entry.Enabled = enabled;
                _save();
            }
        }
    }

    private void RunTestConnection()
    {
        _config.BaseUrl = _baseUrl;
        _store.OnAddressChanged();
        _testStatus = "…";

        _ = Task.Run(async () =>
        {
            try
            {
                var result = await _api.GetVersionAsync(_store.ApiKey, CancellationToken.None).ConfigureAwait(false);
                if (!result.IsSuccess)
                {
                    _log.Warning($"Test connection failed: {result.Error!.Kind} (HTTP {result.Error.StatusCode}) {result.Error.Endpoint}.");
                    _testStatus = _localizer.Get(LocKeys.TestFailed, result.Error.Message);
                    return;
                }

                _log.Info($"Test connection OK (protocol v{result.Value!.ProtocolVersion}) at {_store.BaseUrl}/version.");
                var ok = _localizer.Get(LocKeys.TestOk, result.Value.ProtocolVersion);
                // What the server offers may have changed with an update; read it now, not in half an hour.
                await _refreshFeatures().ConfigureAwait(false);
                // R17: if a key is present, warn when it lacks gear:write. Asked of the key itself: the
                // scopes /version lists are the server's catalogue, the same for everybody, so checking
                // them could never fail. A server before 1.4 cannot say (404), and then nothing is judged.
                var missing = false;
                if (_store.HasKey)
                {
                    await _keyScopes.RefreshAsync(CancellationToken.None).ConfigureAwait(false);
                    missing = _keyScopes.Has(ScopeUtil.GearWrite) == false;
                }

                _testStatus = missing ? $"{ok} ⚠ {T(LocKeys.ScopeMissing)}" : ok;
            }
            catch (Exception ex)
            {
                _log.Error($"Test connection failed: {ex.GetType().Name}.");
                _testStatus = _localizer.Get(LocKeys.TestFailed, ex.GetType().Name);
            }
        });
    }

    private static string CompleteVerificationUri(DeviceCodeResponse code) =>
        string.IsNullOrEmpty(code.VerificationUriComplete) ? code.VerificationUri : code.VerificationUriComplete;

    /// <summary>
    /// Opens a link in the browser only if it is an <c>http(s)</c> URL. The value comes from the
    /// configured API server's device-code response; never hand an arbitrary scheme to the OS shell.
    /// </summary>
    private static void OpenWeb(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            Util.OpenLink(url);
        }
    }

    private void StartDeviceFlow()
    {
        _deviceFlowCts?.Cancel();
        _deviceFlowCts?.Dispose();
        _deviceFlowCts = new CancellationTokenSource();
        _connecting = true;
        _connectStatus = string.Empty;
        _deviceCode = null;

        var ct = _deviceFlowCts.Token;
        _ = Task.Run(async () =>
        {
            try
            {
                var start = await _connection.StartDeviceFlowAsync(ct).ConfigureAwait(false);
                if (!start.IsSuccess)
                {
                    _connectStatus = _localizer.Get(LocKeys.ConnectFailed, start.Error!.Message);
                    return;
                }

                _deviceCode = start.Value;
                _connectStatus = T(LocKeys.ConnectWaiting);

                // Open the pre-filled approval page so the user only clicks "Approve".
                // We never approve programmatically — that is the user's explicit action.
                OpenWeb(CompleteVerificationUri(start.Value!));

                var result = await _connection.PollForKeyAsync(start.Value!, ct).ConfigureAwait(false);
                _connectStatus = result.IsSuccess
                    ? T(LocKeys.ConnectSuccess)
                    : _localizer.Get(LocKeys.ConnectFailed, result.Outcome.ToString());
            }
            catch (Exception ex)
            {
                _log.Error($"Device flow failed: {ex.GetType().Name}.");
                _connectStatus = _localizer.Get(LocKeys.ConnectFailed, ex.GetType().Name);
            }
            finally
            {
                _connecting = false;
                _deviceCode = null;
            }
        });
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _deviceFlowCts?.Cancel();
        _deviceFlowCts?.Dispose();
    }
}
