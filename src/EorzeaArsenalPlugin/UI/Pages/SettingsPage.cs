using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Utility;
using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Api;
using EorzeaArsenal.Core;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;
using EorzeaArsenal.Plugin.Configuration;

namespace EorzeaArsenal.Plugin.UI.Pages;

/// <summary>
/// The settings page: the terms notice until it is accepted (R36), then connecting (device flow or a pasted
/// key), then the settings in five tabs: sync, display, teams, characters, connection. Every setting is one
/// row, its name on the left and its control on the right; the explanation sits behind the question mark
/// beside the control, because two dozen paragraphs under the switches drowned the switches. A search over
/// the names shows the matching rows of every tab at once.
/// </summary>
public sealed class SettingsPage : IMainPage, IDisposable
{
    private readonly PluginConfig _config;
    private readonly ConfigStore _store;
    private readonly Localizer _localizer;
    private readonly ConnectionService _connection;
    private readonly IApiClient _api;
    private readonly KeyScopeService _keyScopes;
    private readonly ILog _log;
    private readonly Action _save;
    private readonly Func<string> _hostLanguage;
    private readonly Func<bool> _collectionOffered;
    private readonly Action _syncCollectionAgain;
    private readonly Func<bool> _collectionJustSynced;
    private readonly Func<bool> _achievementsNeedWindow;
    private readonly Func<Task> _refreshFeatures;

    private string _baseUrl;
    private string _webAppUrl;
    private string _pasteKey = string.Empty;
    private string _query = string.Empty;
    private int _tab;
    private bool _restored;

    private CancellationTokenSource? _deviceFlowCts;
    private volatile DeviceCodeResponse? _deviceCode;
    private DateTimeOffset? _codeExpires;
    private volatile string _connectStatus = string.Empty;
    private volatile string? _connectError;
    private volatile bool _connecting;
    private volatile string _testStatus = string.Empty;
    private string? _lastCopiedDeviceCode;

    /// <summary>Creates the page.</summary>
    /// <param name="config">Live config.</param>
    /// <param name="store">Config-backed settings and token store.</param>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="connection">Connection service (device flow and pasted key).</param>
    /// <param name="api">The API client, for the connection test.</param>
    /// <param name="keyScopes">What the stored key may do.</param>
    /// <param name="log">Diagnostics sink.</param>
    /// <param name="save">Persists the config.</param>
    /// <param name="hostLanguage">The host's language as a catalogue code.</param>
    /// <param name="collectionOffered">Whether the server takes the collection (<c>unlock-collection</c>).</param>
    /// <param name="syncCollectionAgain">Sends every kind of the collection in full, for the button.</param>
    /// <param name="collectionJustSynced">Whether a full sync went through a few minutes ago, which greys the button.</param>
    /// <param name="achievementsNeedWindow">Whether the achievement window has to be opened once.</param>
    /// <param name="refreshFeatures">Reads the server's features again, after a successful connection test.</param>
    public SettingsPage(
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
    {
        _config = config;
        _store = store;
        _localizer = localizer;
        _connection = connection;
        _api = api;
        _keyScopes = keyScopes;
        _log = log;
        _save = save;
        _hostLanguage = hostLanguage;
        _collectionOffered = collectionOffered;
        _syncCollectionAgain = syncCollectionAgain;
        _collectionJustSynced = collectionJustSynced;
        _achievementsNeedWindow = achievementsNeedWindow;
        _refreshFeatures = refreshFeatures;
        _baseUrl = config.BaseUrl;
        _webAppUrl = config.WebAppUrl ?? string.Empty;
    }

    /// <summary>The launcher icon, for its switch on the display tab; set by the plugin once it exists.</summary>
    public LauncherIcon? Launcher { get; set; }

    private string T(string key) => _localizer.Get(key);

    /// <inheritdoc />
    public void OnShow() => _restored = false;

    /// <inheritdoc />
    public void Draw(ArFrame ar)
    {
        // First run: the terms notice is all that is shown until it is acknowledged (R36).
        if (!_config.TosAccepted)
        {
            using (ar.Card(T(LocKeys.TosHeader), emphasis: true))
            {
                DrawTos(ar);
            }

            return;
        }

        // Not connected yet: connecting first, with what works without a key.
        if (!_store.HasKey)
        {
            DrawConnectPanel(ar);
            return;
        }

        ar.SettingsSearch("##settingsSearch", ref _query, T(LocKeys.SettingsSearchHint));
        ar.Gap();
        if (_query.Trim().Length > 0)
        {
            // Searching: the matching rows of every tab, under their tab's name.
            DrawGroup(ar, LocKeys.TabSync, DrawSync);
            DrawGroup(ar, LocKeys.TabDisplay, DrawDisplay);
            DrawGroup(ar, LocKeys.TabTeams, DrawTeams);
            DrawGroup(ar, LocKeys.TabCharacters, DrawCharacters);
            DrawGroup(ar, LocKeys.TabConnection, DrawConnection);
        }
        else
        {
            ar.Tabs("##settingsTabs", ref _tab,
                [T(LocKeys.TabSync), T(LocKeys.TabDisplay), T(LocKeys.TabTeams), T(LocKeys.TabCharacters), T(LocKeys.TabConnection)]);
            ar.Gap();
            switch (_tab)
            {
                case 1: DrawDisplay(ar); break;
                case 2: DrawTeams(ar); break;
                case 3: DrawCharacters(ar); break;
                case 4: DrawConnection(ar); break;
                default: DrawSync(ar); break;
            }
        }

        ar.SettingsSearchEnd();
    }

    private void DrawGroup(ArFrame ar, string titleKey, Action<ArFrame> body)
    {
        ar.Heading(T(titleKey));
        body(ar);
        ar.Gap();
    }

    // ---- rows -------------------------------------------------------------------------------------

    /// <summary>One switch row; the explanation, when there is one, behind the question mark after the name.</summary>
    private void SwitchRow(ArFrame ar, string label, string? hint, bool value, Action<bool> set)
    {
        using (ar.SettingRow(label, null, hint))
        {
            var current = value;
            if (ar.Switch($"##{label}", ref current))
            {
                set(current);
                _save();
            }
        }
    }

    /// <summary>One picker row.</summary>
    private void ComboRow(ArFrame ar, string label, string? hint, int index, IReadOnlyList<string> items, Action<int> set)
    {
        using (ar.SettingRow(label, null, hint))
        {
            var current = index;
            if (ar.Combo($"##{label}", ref current, items))
            {
                set(current);
                _save();
            }
        }
    }

    /// <summary>One slider row for a text size between 1 and 1.6.</summary>
    private void ScaleRow(ArFrame ar, string label, string hint, float value, Action<float> set)
    {
        using (ar.SettingRow(label, null, hint))
        {
            var current = value;
            if (ar.Slider($"##{label}", ref current, 1f, 1.6f, "0.00"))
            {
                set(Math.Clamp(current, 1f, 1.6f));
                _save();
            }
        }
    }

    private static void Help(ArFrame ar, string? hint)
    {
        if (string.IsNullOrEmpty(hint))
        {
            return;
        }

        ImGui.SameLine();
        ar.HelpMarker(hint);
    }

    // ---- first run and connecting -------------------------------------------------------------------

    private void DrawTos(ArFrame ar)
    {
        using (ar.SettingsBlock(T(LocKeys.TosHeader)))
        {
            ar.Paragraph(T(LocKeys.TosBody));
        }

        // A settings row like every other switch: label on the left, switch on the right (2.0 review).
        SwitchRow(ar, T(LocKeys.TosAccept), null, _config.TosAccepted, accepted =>
        {
            _config.TosAccepted = accepted;
            if (!accepted)
            {
                _config.Enabled = false;
            }
        });
    }

    /// <summary>The way in before an account is linked: connect, or paste a key; the language and the address.</summary>
    private void DrawConnectPanel(ArFrame ar)
    {
        using (ar.Card(T(LocKeys.ConnectHeader), emphasis: true))
        {
            DrawAccount(ar);
            ar.Gap();
            // The "?" after the label, not after the field: the field takes the whole width, so a marker after it stood
            // past the card's edge (2.0 review; the "?" goes after the label, operator decision 2).
            ar.Caption(T(LocKeys.PasteKeyLabel));
            Help(ar, T(LocKeys.PasteKeyHint));
            ar.SecretField("##pasteKey", ref _pasteKey);
            if (ar.Button(T(LocKeys.PasteKeyButton), ButtonKind.Tonal, enabled: _pasteKey.Trim().Length > 0) &&
                _connection.ConnectWithPastedKey(_pasteKey))
            {
                _pasteKey = string.Empty;
                _connectStatus = T(LocKeys.ConnectSuccess);
            }

            if (!string.IsNullOrEmpty(_connectStatus))
            {
                ar.Caption(_connectStatus);
            }
        }

        ar.Gap();
        using (ar.Card())
        {
            DrawLanguage(ar);
        }

        ar.Gap();
        using (ar.Card())
        {
            DrawBaseUrlAndTest(ar);
        }
    }

    /// <summary>The device flow as the library's account panel; the plugin runs the flow.</summary>
    private void DrawAccount(ArFrame ar)
    {
        var code = _deviceCode;
        if (code is not null && _lastCopiedDeviceCode != code.DeviceCode)
        {
            // Copied once when the code first shows, so pasting it on the website is one keystroke.
            _lastCopiedDeviceCode = code.DeviceCode;
            ImGui.SetClipboardText(code.UserCode);
        }

        // Between the click and the code the server may take its time: say so and let it be stopped.
        if (_connecting && code is null && !_store.HasKey)
        {
            ar.Spinner(16f);
            ImGui.SameLine();
            ar.RowText(T(LocKeys.ConnectStarting), ar.Style.TextMuted);
            if (ar.Button(T(LocKeys.GoalQtyCancel), ButtonKind.Text))
            {
                _deviceFlowCts?.Cancel();
            }

            return;
        }

        var state = _store.HasKey
            ? new AccountState(AccountStatus.Connected)
            : code is not null
                ? new AccountState(AccountStatus.AwaitingCode)
                {
                    UserCode = code.UserCode,
                    VerificationUrl = IsWeb(CompleteVerificationUri(code)) ? CompleteVerificationUri(code) : null,
                    CodeExpires = _codeExpires,
                }
                : _connectError is { } error
                    ? new AccountState(AccountStatus.Failed) { Error = error }
                    : new AccountState(AccountStatus.Disconnected);

        switch (ar.AccountConnect("##account", state))
        {
            case AccountAction.Connect when !_connecting:
                StartDeviceFlow();
                break;
            case AccountAction.Cancel:
                _deviceFlowCts?.Cancel();
                break;
            case AccountAction.Disconnect:
                _connection.Disconnect();
                _connectStatus = string.Empty;
                _connectError = null;
                _deviceCode = null;
                break;
        }
    }

    private void DrawLanguage(ArFrame ar)
    {
        var follows = string.Equals(_config.Language, Localizer.FollowHost, StringComparison.Ordinal);
        var index = follows ? 0 : _config.Language == Localizer.German ? 2 : 1;

        // The first entry names what it resolves to: picking "same as Dalamud" blind says nothing about the result.
        var hostName = _hostLanguage() == Localizer.German ? "Deutsch" : "English";
        string[] labels = [_localizer.Get(LocKeys.LanguageFollowHost, hostName), "English", "Deutsch"];
        ComboRow(ar, T(LocKeys.Language), null, index, labels, i =>
        {
            _config.Language = i switch
            {
                0 => Localizer.FollowHost,
                2 => Localizer.German,
                _ => Localizer.English,
            };
            _localizer.Language = i == 0 ? _hostLanguage() : _config.Language;
        });
    }

    private void DrawBaseUrlAndTest(ArFrame ar)
    {
        // A text setting like every other row, the test as the row's own action (ArsenalUI 1.2.0).
        var test = false;
        using (ar.SettingRow(T(LocKeys.BaseUrlLabel), null, T(LocKeys.BaseUrlHint), wideControl: true))
        {
            if (ar.TextField("##baseUrl", ref _baseUrl))
            {
                _config.BaseUrl = _baseUrl;

                // Keys belong to an address. Pointing somewhere else must not carry this one along, so the store
                // re-resolves: the key filed for the new host, or none.
                _store.OnAddressChanged();
            }

            test = ar.SettingAction(T(LocKeys.TestConnection));
        }

        if (test)
        {
            RunTestConnection();
        }

        // Said plainly when the plugin is not talking to production, or a bug is reported against live that
        // only exists on a test server.
        if (_store.IsCustomAddress)
        {
            ar.Callout(_localizer.Get(LocKeys.BaseUrlCustom, _store.AddressKey), CalloutKind.Warning);
        }

        if (!string.IsNullOrEmpty(_testStatus))
        {
            ar.Paragraph(_testStatus);
        }
    }

    // ---- tabs ---------------------------------------------------------------------------------------

    private void DrawSync(ArFrame ar)
    {
        // The main switch first, where the upload options are, so a fresh player finds it.
        SwitchRow(ar, T(LocKeys.EnablePushMaster), T(LocKeys.EnablePushMasterHint), _config.Enabled,
            v => _config.Enabled = _config.TosAccepted && v);

        // Two headings, because they answer two questions that were confused: the moment, and the contents.
        // Until this was drawn a player could turn every timer off and still see the inventory go up.
        ar.Heading(T(LocKeys.SectionWhen));
        SwitchRow(ar, T(LocKeys.PushOnLogin), T(LocKeys.PushOnLoginHint), _config.PushOnLogin, v => _config.PushOnLogin = v);
        SwitchRow(ar, T(LocKeys.AutoPush), _localizer.Get(LocKeys.AutoPushHint, _config.AutoPushIntervalMinutes), _config.AutoPush, v => _config.AutoPush = v);
        SwitchRow(ar, T(LocKeys.PushOnChange), T(LocKeys.PushOnChangeHint), _config.PushOnGearsetChange, v => _config.PushOnGearsetChange = v);

        ar.Heading(T(LocKeys.SectionWhat));
        SwitchRow(ar, T(LocKeys.SyncInventory), T(LocKeys.SyncInventoryHint), _config.SyncInventory, v => _config.SyncInventory = v);
        using (ar.DependsOn(_config.SyncInventory))
        {
            SwitchRow(ar, T(LocKeys.SyncRetainers), T(LocKeys.SyncRetainersHint), _config.SyncRetainers, v => _config.SyncRetainers = v);
        }

        // Its own switch, not under the inventory: the currency sync runs with the inventory off.
        SwitchRow(ar, T(LocKeys.SyncCurrencies), T(LocKeys.SyncCurrenciesHint), _config.SyncCurrencies, v => _config.SyncCurrencies = v);

        // The achievements go with the gear sync and have no switch; the game holds their full list only
        // after its window was opened, and the plugin never asks the game server for it.
        if (_achievementsNeedWindow() && !ar.IsSearchingSettings)
        {
            ar.Callout(T(LocKeys.AchievementsOpenWindow), CalloutKind.Warning);
        }

        // The collection (server 1.5): its own consent, shown only where the server takes it.
        if (_collectionOffered())
        {
            // "Sync again" is the row's own action, so it reads as part of the collection (2.0 review). Greyed for a
            // few minutes after a full sync, which the row's description then says: another so soon sends the same.
            var justSynced = _collectionJustSynced();
            var again = false;
            using (ar.SettingRow(T(LocKeys.ReportCollection), justSynced ? T(LocKeys.CollectionSyncAgainWait) : null, T(LocKeys.ReportCollectionHint)))
            {
                var on = _config.ReportCollection;
                if (ar.Switch("##reportCollection", ref on))
                {
                    _config.ReportCollection = on;
                    _save();

                    // Just turned on: every kind in full, even if this machine still holds records from before.
                    if (on)
                    {
                        _syncCollectionAgain();
                    }
                }

                again = ar.SettingAction(T(LocKeys.CollectionSyncAgain), enabled: _config.ReportCollection && !justSynced);
            }

            if (again)
            {
                _syncCollectionAgain();
            }
        }

        SwitchRow(ar, T(LocKeys.SyncWeekly), T(LocKeys.SyncWeeklyHint), _config.SyncWeekly, v => _config.SyncWeekly = v);

        // Drops and spots behind one switch, last: the only thing off by default, because it goes to a shared
        // database rather than serving the player's own data.
        SwitchRow(ar, T(LocKeys.ShareReports), T(LocKeys.ShareReportsHint), _config.ShareReports, v => _config.ShareReports = v);
    }

    private void DrawDisplay(ArFrame ar)
    {
        ar.Heading(T(LocKeys.SectionInGame));
        SwitchRow(ar, T(LocKeys.UseToasts), null, _config.UseToasts, v => _config.UseToasts = v);
        SwitchRow(ar, T(LocKeys.BisTooltipToggle), null, _config.ShowBisTooltip, v => _config.ShowBisTooltip = v);
        // Under the switch, but never greyed with it: the goals block follows the same choice and shows without the BiS info.
        using (ar.DependsOn(enabled: true))
        {
            string[] placements = [T(LocKeys.BisPlacementOverlay), T(LocKeys.BisPlacementTooltip), T(LocKeys.BisPlacementBoth)];
            ComboRow(ar, T(LocKeys.BisPlacement), T(LocKeys.BisPlacementHint), (int)_config.BisPlacement, placements,
                i => _config.BisPlacement = (BisTooltipPlacement)Math.Clamp(i, 0, 2));
        }

        SwitchRow(ar, T(LocKeys.BisShowSourcing), T(LocKeys.BisShowSourcingHint), _config.BisShowSourcing, v => _config.BisShowSourcing = v);
        SwitchRow(ar, T(LocKeys.ShowDtrBar), T(LocKeys.ShowDtrBarHint), _config.ShowDtrBar, v => _config.ShowDtrBar = v);

        // The launcher's own rows from ArsenalUI (show, lock, reset): the same in every plugin, its menu hides it and
        // this is the way back (the server info bar entry is the other).
        if (Launcher is { } launcher)
        {
            ar.LauncherSettings(launcher);
        }

        SwitchRow(ar, T(LocKeys.WhatsNewOnUpdate), T(LocKeys.WhatsNewOnUpdateHint), _config.ShowWhatsNewOnUpdate, v => _config.ShowWhatsNewOnUpdate = v);

        ar.Heading(T(LocKeys.SectionPlugin));
        DrawLanguage(ar);
        string[] levels = [T(LocKeys.VerbosityQuiet), T(LocKeys.VerbosityNormal), T(LocKeys.VerbosityVerbose)];
        ComboRow(ar, T(LocKeys.Verbosity), null, (int)_config.Verbosity, levels, i => _config.Verbosity = (LogVerbosity)i);

        using (ar.SettingRow(T(LocKeys.WebAppUrlLabel), null, T(LocKeys.WebAppUrlHint), wideControl: true))
        {
            if (ar.TextField("##webAppUrl", ref _webAppUrl))
            {
                _config.WebAppUrl = string.IsNullOrWhiteSpace(_webAppUrl) ? null : _webAppUrl.Trim();
                _save();
            }
        }

        ar.Gap();
        using (ar.SettingsBlock(T(LocKeys.SettingsRestore)))
        {
            DrawRestoreDefaults(ar);
        }
    }

    /// <summary>
    /// "Restore defaults": it asks with a second click, then puts every setting back as a new installation has
    /// it (<see cref="PluginConfig.RestoreDefaults"/>). The connection, the characters and the main switch stay.
    /// </summary>
    private void DrawRestoreDefaults(ArFrame ar)
    {
        if (ar.ArmButton(T(LocKeys.SettingsRestore), 4f, ButtonKind.Danger))
        {
            _config.RestoreDefaults();

            // What the page holds beside the config follows: the language at once, the address field's text.
            _localizer.Language = string.Equals(_config.Language, Localizer.FollowHost, StringComparison.Ordinal)
                ? _hostLanguage()
                : _config.Language;
            _webAppUrl = _config.WebAppUrl ?? string.Empty;
            _save();
            _log.Info("Settings restored to their defaults.");
            _restored = true;
        }

        Help(ar, T(LocKeys.SettingsRestoreHint));
        if (_restored)
        {
            ar.Badge(T(LocKeys.SettingsRestored), BadgeState.Ok, compact: true);
        }
    }

    private void DrawTeams(ArFrame ar)
    {
        SwitchRow(ar, T(LocKeys.SyncTeams), T(LocKeys.SyncTeamsHint), _config.SyncTeams, v => _config.SyncTeams = v);

        ar.Heading(T(LocKeys.SectionTeamsDisplay));
        string[] displays = [T(LocKeys.TeamsDispIconText), T(LocKeys.TeamsDispIcon), T(LocKeys.TeamsDispText)];
        ComboRow(ar, T(LocKeys.TeamsResourceDisplayLabel), T(LocKeys.TeamsResourceDisplayHint), _config.TeamsResourceDisplay, displays, i => _config.TeamsResourceDisplay = i);
        SwitchRow(ar, T(LocKeys.TeamsShowNotes), T(LocKeys.TeamsShowNotesHint), _config.TeamsShowNotes, v => _config.TeamsShowNotes = v);

        ar.Heading(T(LocKeys.SectionTeamsDefaults));
        string[] jobs = [T(LocKeys.TeamsDefaultCurrentJob), T(LocKeys.TeamsDefaultAllJobsOpt)];
        ComboRow(ar, T(LocKeys.TeamsDefaultJobLabel), null, _config.TeamsDefaultAllJobs ? 1 : 0, jobs, i => _config.TeamsDefaultAllJobs = i == 1);
        SwitchRow(ar, T(LocKeys.TeamsDefaultShowOther), T(LocKeys.TeamsDefaultShowOtherHint), _config.TeamsDefaultShowOther, v => _config.TeamsDefaultShowOther = v);
        string[] phases = [T(LocKeys.TeamsDefaultPhasesAll), T(LocKeys.TeamsDefaultPhasesFirst)];
        ComboRow(ar, T(LocKeys.TeamsDefaultPhasesLabel), T(LocKeys.TeamsDefaultPhasesHint), _config.TeamsDefaultAllPhases ? 0 : 1, phases, i => _config.TeamsDefaultAllPhases = i == 0);
        SwitchRow(ar, T(LocKeys.TeamsMitVertical), T(LocKeys.TeamsMitVerticalHint), _config.TeamsMitVertical, v => _config.TeamsMitVertical = v);

        ar.Heading(T(LocKeys.SectionTextSize));
        ScaleRow(ar, T(LocKeys.TeamsEventScale), T(LocKeys.TeamsEventScaleHint), _config.TeamsEventTextScale, v => _config.TeamsEventTextScale = v);
        ScaleRow(ar, T(LocKeys.AdvisorScale), T(LocKeys.AdvisorScaleHint), _config.AdvisorTextScale, v => _config.AdvisorTextScale = v);
    }

    private void DrawCharacters(ArFrame ar)
    {
        ar.Heading(T(LocKeys.CharactersHeader));
        Help(ar, T(LocKeys.CharactersHint));
        if (_config.Characters.Count == 0)
        {
            ar.Caption(T(LocKeys.CharactersNone));
            return;
        }

        foreach (var (hash, entry) in _config.Characters)
        {
            ImGui.PushID(hash);
            SwitchRow(ar, $"{entry.Name} · {entry.World}", null, entry.Enabled, v => entry.Enabled = v);
            ImGui.PopID();
        }
    }

    /// <summary>The connection: the account, the address and its test, and the terms notice.</summary>
    private void DrawConnection(ArFrame ar)
    {
        // The account panel is not a row: registered as a block, so the settings search can find or leave it.
        using (ar.SettingsBlock($"{T(LocKeys.TabConnection)} {T(LocKeys.ConnectHeader)}"))
        {
            DrawAccount(ar);
        }

        ar.Gap();
        DrawBaseUrlAndTest(ar);
        ar.Gap();
        ar.Heading(T(LocKeys.TosHeader));
        DrawTos(ar);
    }

    // ---- connecting, testing ------------------------------------------------------------------------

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
                    // A wrong path answers "Not Found", which says nothing to a player and is always English.
                    _testStatus = result.Error.Kind == ApiErrorKind.NotFound
                        ? T(LocKeys.TestNotFound)
                        : _localizer.Get(LocKeys.TestFailed, result.Error.Message);
                    return;
                }

                _log.Info($"Test connection OK (protocol v{result.Value!.ProtocolVersion}) at {_store.BaseUrl}/version.");
                var ok = _localizer.Get(LocKeys.TestOk, result.Value.ProtocolVersion);

                // What the server offers may have changed with an update; read it now, not in half an hour.
                await _refreshFeatures().ConfigureAwait(false);

                // R17: with a key, warn when it lacks gear:write. Asked of the key itself: the scopes /version
                // lists are the server's catalogue, the same for everybody. A server before 1.4 cannot say (404).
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
    /// Opens a link in the browser only if it is an <c>http(s)</c> URL. The value comes from the configured
    /// server's device-code response; never hand an arbitrary scheme to the OS shell.
    /// </summary>
    private static void OpenWeb(string url)
    {
        if (IsWeb(url))
        {
            Util.OpenLink(url);
        }
    }

    private static bool IsWeb(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    private void StartDeviceFlow()
    {
        _deviceFlowCts?.Cancel();
        _deviceFlowCts?.Dispose();
        _deviceFlowCts = new CancellationTokenSource();
        _connecting = true;
        _connectStatus = string.Empty;
        _connectError = null;
        _deviceCode = null;

        var ct = _deviceFlowCts.Token;
        _ = Task.Run(async () =>
        {
            try
            {
                var start = await _connection.StartDeviceFlowAsync(ct).ConfigureAwait(false);
                if (ct.IsCancellationRequested)
                {
                    return;
                }

                if (!start.IsSuccess)
                {
                    _connectError = _localizer.Get(LocKeys.ConnectFailed, start.Error!.Message);
                    return;
                }

                _codeExpires = DateTimeOffset.Now.AddSeconds(start.Value!.ExpiresIn);
                _deviceCode = start.Value;

                // The pre-filled approval page, so the player only clicks "Approve". Never approved by the
                // plugin: that is the player's own action.
                OpenWeb(CompleteVerificationUri(start.Value!));

                var result = await _connection.PollForKeyAsync(start.Value!, ct).ConfigureAwait(false);
                if (result.IsSuccess)
                {
                    _connectStatus = T(LocKeys.ConnectSuccess);
                }
                else if (!ct.IsCancellationRequested)
                {
                    _connectError = _localizer.Get(LocKeys.ConnectFailed, result.Outcome.ToString());
                }
            }
            catch (OperationCanceledException)
            {
                // cancelled by the player
            }
            catch (Exception ex)
            {
                _log.Error($"Device flow failed: {ex.GetType().Name}.");
                _connectError = _localizer.Get(LocKeys.ConnectFailed, ex.GetType().Name);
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
