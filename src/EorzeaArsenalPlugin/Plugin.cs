using System.Numerics;
using ArsenalUI;
using ArsenalUI.Core.Themes;
using Dalamud.Bindings.ImGui;
using Dalamud.Game;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.Command;
using Dalamud.Game.Gui.Dtr;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Dalamud.Utility;
using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Api;
using EorzeaArsenal.Core;
using EorzeaArsenal.Gear;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;
using EorzeaArsenal.Plugin.Configuration;
using EorzeaArsenal.Plugin.Gear;
using EorzeaArsenal.Plugin.Services;
using EorzeaArsenal.Plugin.UI;
using EorzeaArsenal.Plugin.UI.Pages;
using FFXIVClientStructs.FFXIV.Client.UI;

namespace EorzeaArsenal.Plugin;

/// <summary>
/// Plugin entry point. Deliberately thin (R11): it injects Dalamud services, wires the swappable
/// modules together and owns their lifecycle. All domain logic lives in the core.
/// </summary>
public sealed class Plugin : IDalamudPlugin
{
    private const string CommandName = "/xivarsenal";
    private const string ChatPrefix = "[Eorzea Arsenal] ";

    /// <summary>The <c>LogMessage</c> row "… earned the achievement …", for the logged-in character and others alike.</summary>
    private const uint AchievementLogMessageId = 952;

    private readonly IDalamudPluginInterface _pluginInterface;
    private readonly ICommandManager _commandManager;
    private readonly IClientState _clientState;
    private readonly IPlayerState _playerState;
    private readonly IFramework _framework;
    private readonly ICondition _condition;
    private readonly IChatGui _chatGui;
    private readonly IToastGui _toastGui;
    private readonly IDataManager _dataManager;

    // The game's own job list, read once at startup: what the plugin can name, and the names to quote in a
    // report when the server does not yet accept one of them.
    private readonly IReadOnlyList<GameJob> _gameJobs;
    private readonly LogBuffer _logBuffer;
    private readonly ILog _log;

    private readonly HttpClient _httpClient;
    private readonly IApiClient _api;
    private readonly PluginConfig _config;
    private readonly ConfigStore _store;
    private readonly Localizer _localizer;
    private readonly GameGearSource _gearSource;
    private readonly GameInventorySource _inventorySource;
    private readonly GameWeeklySource _weeklySource;
    private readonly ConnectionService _connection;
    private readonly CharacterDirectory _characterDirectory;
    private readonly GearSyncService _sync;
    private readonly InventorySyncService _inventorySync;
    private readonly CurrencySyncService _currencySync;
    private readonly UnlockSyncService _unlockSync;
    private readonly CollectionSyncService _collectionSync;
    private readonly AchievementSyncService _achievementSync;
    private readonly IUnlockState _unlockState;
    private readonly UnlockBurst _unlockBurst = new();
    private readonly ReportUploader<DropReport> _dropUploader;
    private readonly GameDropWatcher _dropWatcher;
    private readonly WorldSpotter _worldSpotter;
    private readonly WorldWantedCache _worldWanted;
    private readonly ReportUploader<WorldReport> _worldUploader;
    private readonly GameWorldWatcher _worldWatcher;
    private readonly SharingPage _sharingPage;
    private long _nextCurrencyTicks;
    private long _nextWaitingTicks;
    private long _nextStorageCheckTicks;
    private volatile string? _trackedKey;
    private bool _dresserOpen;
    private bool _armoireOpen;

    // The shop window open on the last look, whether a shop sync waits for its minute, and which one closed.
    private string? _openShop;
    private bool _shopSyncPending;
    private string? _shopClosedName;
    private long _nextShopSyncTicks;
    private readonly IGameGui _gameGui;
    private readonly WeeklySyncService _weeklySync;
    private readonly TeamsService _teamsService;
    private readonly TeamsSeenStore _teamsSeenStore;
    private readonly GearsetIdentityStore _gearsetIdentityStore;
    private readonly GearsetMappingService _gearsetMapping;
    private readonly JobTableCache _jobTable;
    private readonly ServerFeatures _features;
    private readonly WaitingCounter _waiting;
    private long _nextFeaturesTicks;

    // Cancels the fire-and-forget work this class starts, so a reload does not leave a request running
    // against services that are being torn down.
    private readonly CancellationTokenSource _shutdown = new();

    /// <summary>
    /// The last capped-tomestone balance actually accepted by the server, per character. The push
    /// piggy-backs the inventory sync, so it fires every few minutes whether or not the number moved,
    /// and an unchanged value is a write that says nothing and a log line that hides the ones that do.
    /// Cleared at every login, which is the one boundary where re-sending an unchanged value earns its
    /// cost. Written from a background task, hence the gate.
    /// </summary>
    private readonly Dictionary<long, int> _lastTomeBalance = [];
    private readonly Lock _tomeGate = new();
    private readonly GearsetDebugView _gearsetDebug = new();
    private readonly BisService _bisService;
    private readonly ObtainService _obtainService;
    private readonly HoldingsService _holdingsService;
    private readonly AdvisorService _advisorService;
    private readonly TrackedItemsStore _trackedItems;
    private readonly WorldActions _worldActions;

    private readonly WindowSystem _windowSystem = new("EorzeaArsenal");

    /// <summary>
    /// The interface library's host (2.0): one per plugin, created before every window, disposed after
    /// everything that draws with it. Theme Arsenal, no choice for the player, no accent of our own.
    /// </summary>
    private readonly ArsenalUi _ui;

    /// <summary>The one main window of 2.0; its pages host the windows of 1.x while the migration runs.</summary>
    private readonly MainWindow _mainWindow;
    private readonly SettingsPage _settingsPage;
    private readonly OverviewPage _overviewPage;
    private readonly TeamsPage _teamsPage;
    private readonly ImageWindow _imageWindow;
    private readonly BisPage _bisPage;
    private readonly AdvisorPage _advisorPage;
    private readonly RelicService _relicService;
    private readonly RelicPage _relicPage;
    private readonly GoalsService _goalsService;
    private readonly GoalsPage _goalsPage;
    private readonly GoalContextMenu _goalMenu;
    private readonly GoalItemActions _goalActions;
    private readonly GoalQuantityWindow _goalQuantityWindow;
    private readonly Dictionary<uint, bool> _countedInNumbers = new();

    // A goal was added or removed from the game: the tracked list grows and shrinks with the goals, so it is
    // read again on the next frame, and what the bags hold of the new goal is sent.
    private volatile bool _goalsChangedPending;
#if EORZEA_ARSENAL_DEVTOOLS

    /// <summary>The developer window. Only exists in a build that defined the symbol.</summary>
    private readonly DevWindow _devWindow;
#endif
    private readonly PreviewPage _previewPage;
    private readonly ReviewPage _reviewPage;
    private readonly ReviewService _review;
    private readonly KeyScopeService _keyScopes;
    private readonly ReportWindow _reportWindow;
    private bool _whatsNewPending;
    private bool _firstStartPending = true;
    private bool _reviewAnnounceRunning;
    private volatile bool _reviewOpenRequested;
    private readonly BisTooltip _bisTooltip;
    private readonly GameTooltipBis _gameTooltipBis;
    private readonly ServerInfoEntry _dtrEntry;
    private readonly LauncherIcon _launcher;

    // Framework-tick throttles (Environment.TickCount64 milliseconds).
    private long _nextAutoPushCheckTicks;
    private long _nextSignatureCheckTicks;
    private long _nextCharRecordTicks;
    private long _nextBisRefreshTicks;
    private long _nextDtrUpdateTicks;
    private long _nextInventoryAutoTicks;
    private long _nextRetainerCheckTicks;
    private long _nextWeeklyAutoTicks;
    private long _nextRaidFinderCheckTicks;
    private bool _raidFinderWasOpen;
    private uint _lastContentsFinderDutyId;
    private long _nextTeamsPollTicks;
    private uint _nextTeamsLinkId = 1;
    private long _hiddenRefreshDueTicks; // 0 = none scheduled
    private long _nextHiddenRefreshTryTicks;
    private long _contentsRefreshDueTicks; // 0 = none scheduled
    private long _nextContentsRefreshTryTicks;
    private string? _lastRetainerScope;
    private string? _currentCidHash;

    // A successful sync only speaks in chat when the user asked for it. Logins, the periodic timer,
    // a retainer visit and the hidden Duty-Finder refresh all sync too, and announcing every one of
    // them buries the chat in lines nobody asked to read. Failures always speak, whatever caused them.
    private bool _announceInventory;
    private bool _announceWeekly;
    private bool _announcePush;
    private bool _bisLoadPending;

    // Whether the reconciliation state has been read at all in this session. The menu entry that opens
    // the window is drawn from that state, so until it is read there is no way in.
    private bool _reviewNeverRead = true;
    private long _nextReviewReadTicks;
    private ulong _lastStoredSig;
    private ulong _lastEquippedItemsSig;
    private ulong _lastEquippedMateriaSig;
    private int _lastGearsetIndex;
    private bool _signaturesInitialized;
    private bool _pendingChange;
    private long _changeDebounceUntilTicks;

    /// <summary>Constructs and wires the plugin. Dalamud injects the services.</summary>
    /// <param name="pluginInterface">The Dalamud plugin interface.</param>
    /// <param name="commandManager">Command registration.</param>
    /// <param name="clientState">Login state.</param>
    /// <param name="playerState">Local character identity (name, world, ContentId).</param>
    /// <param name="framework">Framework-thread marshaller.</param>
    /// <param name="condition">Game condition flags (combat/duty guards for the weekly refresh).</param>
    /// <param name="dataManager">Excel data access.</param>
    /// <param name="gameGui">Provides the hovered item id for the BiS overlay.</param>
    /// <param name="textureProvider">Loads game item icons for the BiS window.</param>
    /// <param name="log">Plugin log.</param>
    /// <param name="chatGui">Chat output for user feedback.</param>
    /// <param name="toastGui">Toast notifications.</param>
    /// <param name="dtrBar">The in-game server-info bar (compact status entry).</param>
    /// <param name="objectTable">The loaded objects, for the spot reports (only with consent).</param>
    /// <param name="fateTable">The active FATEs, for the spot reports (only with consent).</param>
    /// <param name="addonLifecycle">Addon events, to add the BiS lines to the game's item tooltip when chosen.</param>
    /// <param name="unlockState">What the character has learned, for the goals' unlocks (server 1.5).</param>
    /// <param name="contextMenu">The game's context menus, for "Als Ziel hinzufügen" on an item (server 1.5).</param>
    /// <param name="seStrings">Evaluates the game's text macros, for the values in an action's description.</param>
    public Plugin(
        IDalamudPluginInterface pluginInterface,
        ICommandManager commandManager,
        IClientState clientState,
        IPlayerState playerState,
        IFramework framework,
        ICondition condition,
        IDataManager dataManager,
        IGameGui gameGui,
        ITextureProvider textureProvider,
        IPluginLog log,
        IChatGui chatGui,
        IToastGui toastGui,
        IDtrBar dtrBar,
        IObjectTable objectTable,
        IFateTable fateTable,
        IAddonLifecycle addonLifecycle,
        IUnlockState unlockState,
        IContextMenu contextMenu,
        ISeStringEvaluator seStrings)
    {
        _unlockState = unlockState;
        _pluginInterface = pluginInterface;
        _commandManager = commandManager;
        _clientState = clientState;
        _playerState = playerState;
        _framework = framework;
        _condition = condition;
        _chatGui = chatGui;
        _toastGui = toastGui;
        _dataManager = dataManager;
        _gameGui = gameGui;

        _config = pluginInterface.GetPluginConfig() as PluginConfig ?? new PluginConfig();
        if (_config.Migrate())
        {
            pluginInterface.SavePluginConfig(_config);
        }

        _logBuffer = new LogBuffer();
        _log = new CompositeLog(new PluginLogAdapter(log, () => _config.Verbosity), _logBuffer);
        _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(100) };
        _store = new ConfigStore(_config, Save);
        _localizer = new Localizer(LanguageInUse());

        // The interface library: its own words (window buttons, dialogs) follow the plugin's language
        // setting, "auto" following Dalamud as ours does. Before a login it shows nothing that opened by
        // itself; game icons come through the texture provider.
        _ui = new ArsenalUi(pluginInterface, new ThemeOptions(BuiltinThemes.Arsenal))
        {
            ClientState = clientState,
            Textures = textureProvider,
        };
        _ui.SetLanguage(_config.Language);
        _localizer.LanguageChanged += OnPluginLanguageChanged;

        // A change in the host reaches the plugin only while the plugin is set to follow it. Subscribed
        // once, checked on every event, so switching to an explicit language does not need the handler
        // taken off again.
        pluginInterface.LanguageChanged += OnHostLanguageChanged;

        var api = new ApiClient(_httpClient, _store);
        _api = api;
        _trackedItems = new TrackedItemsStore();

        // Before anything reads a gearset. A job the map cannot name is skipped when the list is read and
        // is then thrown away again by the sanitizer, so learning has to happen ahead of both. It widens
        // what can be named and nothing else: what may be sent stays with the server's table.
        _gameJobs = GameJobSheet.Read(dataManager, _log);
        var learned = JobMap.LearnFromGame(_gameJobs.Select(j => new KeyValuePair<uint, string>(j.Id, j.Code)));
        if (learned.Count > 0)
        {
            _log.Info($"The game knows {learned.Count} job(s) this version was not told about: {string.Join(", ", learned)}.");
        }

        // What the server offers beyond the push, from the features list of GET /version (server 1.5). Never
        // from the version number: dev carries new features under an old number until a release stamps it.
        _features = new ServerFeatures(api, _store, new SystemClock(), _log);
        _waiting = new WaitingCounter(api, _store, new SystemClock(), _log);

        _gearSource = new GameGearSource(clientState, playerState, framework, dataManager, _log, GameNameLanguage);
        _inventorySource = new GameInventorySource(clientState, playerState, framework, dataManager, _trackedItems, _log, () => _features.Has(FeatureNames.InventoryArmoire));
        _weeklySource = new GameWeeklySource(clientState, playerState, framework, gameGui, dataManager, _log);
        _connection = new ConnectionService(api, _store, new RealDelay(), _log);

        // Learns cid_hash → server character_id from push responses (persisted); the weekly sync needs
        // that numeric id to address per-character REST paths.
        _characterDirectory = new CharacterDirectory(_config.CharacterIds);
        _characterDirectory.Changed += OnCharacterDirectoryChanged;

        // Remembers which set_uid the server gave each gearset, so the in-game comparison is keyed on
        // identity instead of on the position — the position moves, and everything hung off it used to
        // move with it, silently and wrongly.
        _gearsetIdentityStore = new GearsetIdentityStore(_config, Save);
        _gearsetMapping = new GearsetMappingService(api, _store, _gearsetIdentityStore, new SystemClock(), _log);

        // Which job codes may leave this machine is the server's answer, held per address so a test
        // instance cannot decide what goes to live. Absent or unreachable, the frozen combat floor governs
        // and the push says so — a narrow push syncs most of it, a wrongly-full one parks rows the game
        // still has.
        _jobTable = new JobTableCache(api, _store, new SystemClock(), _log);

        // Read once at startup, deliberately before any key exists: this route takes none, and fetching it
        // now is what makes the role split right from the first start. Left to the push path it would only
        // be read after connecting, so a fresh install would show one flat list until then. Failure is fine
        // and silent — the cache falls back to the frozen floor and heals on the next attempt.
        _ = Task.Run(async () =>
        {
            try
            {
                await _jobTable.GetPolicyAsync(_shutdown.Token).ConfigureAwait(false);
                await _features.RefreshAsync(_shutdown.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Unloaded before the answer arrived. The floor governs, which is the safe direction.
            }
            catch (Exception ex)
            {
                _log.Error($"Reading the job table at startup threw: {ex.GetType().Name}.");
            }
        });

        _sync = new GearSyncService(_gearSource, api, _store, new SystemClock(), _log, _characterDirectory, _gearsetMapping, _jobTable)
        {
            MinAutoPushInterval = TimeSpan.FromMinutes(Math.Max(1, _config.AutoPushIntervalMinutes)),
        };
        _sync.PushCompleted += OnPushCompleted;

        // Where a person answers what a sync could not. Automatic pushes hold back while it is open,
        // because a push moves the state token and would turn their next decision into a 409.
        _review = new ReviewService(api, _store, _characterDirectory, new SystemClock(), _gearsetMapping, _log);
        _keyScopes = new KeyScopeService(api, _store, _log);
        _reviewPage = new ReviewPage(_review, _keyScopes, _localizer, () => _currentCidHash, OnReviewDecision, _gearSource.GetItemName, _gearSource.GetItemIconId, OpenExternalLink, LiveNumberOf, _log);
        _sync.PauseAutomatic = () => _review.IsOpen;
        _inventorySync = new InventorySyncService(_inventorySource, api, _store, new SystemClock(), _log, _characterDirectory);
        _inventorySync.SyncCompleted += OnInventoryCompleted;
        _currencySync = new CurrencySyncService(
            new GameCurrencySource(clientState, playerState, framework, _log), api, _store, new SystemClock(),
            () => _trackedItems.Currencies, _log, _characterDirectory);
        _unlockSync = new UnlockSyncService(
            new GameUnlockSource(clientState, playerState, framework, dataManager, unlockState, _log), api, _store, new SystemClock(),
            () => _trackedItems.Unlocks, _log);
        _collectionSync = new CollectionSyncService(
            new GameCollectionSource(clientState, playerState, framework, dataManager, unlockState, _log), api, _store, new SystemClock(),
            () => _config.CollectionRecords, Save, _log)
        {
            // The ten kinds where the server takes them (unlock-kinds), else the first four.
            Kinds = () => _features.Has(FeatureNames.UnlockKinds) ? UnlockKinds.Extended : UnlockKinds.All,
        };

        // One hourly limit for both: the server counts the goals mode and the collection together.
        var unlockBudget = new UnlockCallBudget();
        _unlockSync.Budget = unlockBudget;
        _collectionSync.Budget = unlockBudget;
        _unlockState.Unlock += OnUnlocked;
        _achievementSync = new AchievementSyncService(
            new GameAchievementSource(clientState, playerState, framework, dataManager, _log), api, _store, new SystemClock(),
            () => _config.AchievementRecords, Save, _log, _characterDirectory);
        _chatGui.LogMessage += OnLogMessage;
        _dropUploader = new ReportUploader<DropReport>(
            "drop",
            (key, batch, ct) => GameVersion() is { } version
                ? api.PostDropReportsAsync(key, new DropReportRequest { InstallationId = _config.InstallationId, GameVersion = ClipVersion(version), Reports = batch }, ct)
                : Task.FromResult(ApiResult<ReportAck>.Fail(new ApiError { Kind = ApiErrorKind.Unexpected, Message = "No game version." })),
            _store,
            new SystemClock(),
            50,
            r => r.Day,
            ReportKeys.Drop,
            ReportKeys.CombineDrops,
            list =>
            {
                _config.PendingDropReports = [.. list];
                Save();
            },
            _config.PendingDropReports,
            _log);
        _dropWatcher = new GameDropWatcher(clientState, condition, dataManager, _log, DropsActive, reports => _dropUploader.Add(reports),
            () => SendDrops(force: true));

        _worldSpotter = new WorldSpotter();
        _worldSpotter.SetWanted(_config.ShareReports ? _config.WorldWanted?.Wanted : null);
        _worldWanted = new WorldWantedCache(
            api,
            _store,
            new SystemClock(),
            (list, at) =>
            {
                _worldSpotter.SetWanted(list.Wanted);
                _config.WorldWanted = list;
                _config.WorldWantedReadUtc = at;
                Save();
            },
            _config.ShareReports ? _config.WorldWanted : null,
            _config.WorldWantedReadUtc,
            _log);
        _worldUploader = new ReportUploader<WorldReport>(
            "world",
            (key, batch, ct) => GameVersion() is { } version
                ? api.PostWorldReportsAsync(key, new WorldReportRequest { InstallationId = _config.InstallationId, GameVersion = ClipVersion(version), Reports = batch }, ct)
                : Task.FromResult(ApiResult<ReportAck>.Fail(new ApiError { Kind = ApiErrorKind.Unexpected, Message = "No game version." })),
            _store,
            new SystemClock(),
            100,
            r => r.Day,
            ReportKeys.World,
            ReportKeys.KeepFirst,
            list =>
            {
                _config.PendingWorldReports = [.. list];
                Save();
            },
            _config.PendingWorldReports,
            _log);
        // Only now: both uploaders and the wanted list exist, and the startup read may already be answering.
        _features.Changed += OnFeaturesChanged;
        _worldWatcher = new GameWorldWatcher(clientState, objectTable, fateTable, dataManager, _log, _worldSpotter, WorldActive,
            reports => _worldUploader.Add(reports), () => SendSpots(force: true));
        _weeklySync = new WeeklySyncService(_weeklySource, api, _store, _characterDirectory, new SystemClock(), _log);
        _weeklySync.SyncCompleted += OnWeeklyCompleted;
        _weeklySource.HiddenRefreshCompleted += OnHiddenRefreshCompleted;
        _weeklySource.ContentsRefreshCompleted += OnHiddenRefreshCompleted;
        _teamsSeenStore = new TeamsSeenStore(_config, Save);
        _teamsService = new TeamsService(api, _store, _teamsSeenStore, new SystemClock(), _log);
        _teamsService.Toast += OnTeamToast;
        _bisService = new BisService(api, _gearSource, _store, _log, _gearsetMapping);
        _obtainService = new ObtainService(api, _store, _log);
        // Pin the counts to the character actually on screen — without it the server answers for
        // whichever character the account last made active, which on a multi-character account is a
        // different inventory.
        _holdingsService = new HoldingsService(api, _store, _log, () => ServerCharacterId(_currentCidHash));
        _advisorService = new AdvisorService(api, _store, _log);
        _worldActions = new WorldActions(gameGui, dataManager, GameNameLanguage);

        // The goals come first: every window that shows an item offers the same goal entries on a right-click,
        // as the game's context menu does (GoalItemActions).
        _goalsService = new GoalsService(api, _store, _store, _log);
        _goalQuantityWindow = new GoalQuantityWindow(_ui, _localizer);
        _goalActions = new GoalItemActions(dataManager, unlockState, _goalsService, _localizer, GoalsWriteOffered, GoalsOffered,
            () => _currentCidHash, _gearSource.GetItemName, Chat, _goalQuantityWindow, OnGoalsChanged, () => _features.Has(FeatureNames.UnlockKinds),
            () => _features.Has(FeatureNames.TeamGoals), IsCurrency, _log);

        _bisPage = new BisPage(_config, _store, _localizer, _bisService, _gearSource, _obtainService, _worldActions, _holdingsService, _advisorService, ServerCharacterId, Save, LinkItemInChat, () => _jobTable.Current, OpenExternalLink, _goalActions);
        _advisorPage = new AdvisorPage(_config, _store, _localizer, _bisService, _advisorService, _trackedItems, _holdingsService, _obtainService, _gearSource, _worldActions, ServerCharacterId, LinkItemInChat, _goalActions);
#if EORZEA_ARSENAL_DEVTOOLS
        // Named once, used twice: each probe is a button, and "Everything" is all of them in order. A
        // second list of the same reports for the copy is how the two drift apart.
        (string Label, Func<IReadOnlyList<string>> Run)[] probes =
        [
            ("Identity", () => DiagnosticsReport.Identity(_gearsetMapping, _gearsetDebug, _currentCidHash, _bisService.AmbiguousLive, _bisService.FetchedUtc)),
            ("Duplicates", () => DiagnosticsReport.Duplicates(_gearsetDebug, _bisService.AmbiguousLive, _bisService.FetchedUtc)),
            ("Positions", () => DiagnosticsReport.Positions(_bisService)),
            ("Review", () => DiagnosticsReport.Review(_review.Current, _currentCidHash)),
            ("Jobs", () => DiagnosticsReport.Jobs(_gameJobs, _jobTable.CurrentPolicy, _jobTable.Current)),
        ];

        (string Label, Action Run)[] actions =
        [
            ("Sample gearsets", () => SampleGearsetIdentity(toChat: false)),
            ("Re-read identities", RefreshIdentitiesNow),
            ("Refresh BiS", RefreshBisNow),
            ("Re-read review", RefreshReviewNow),
            ("Test error page", () => _mainWindow?.FailNextPageDraw()),
        ];

        _devWindow = new DevWindow(_ui,
            probes,
            actions,
            () => DiagnosticsReport.Compose(
                ProtocolConstants.PluginVersion,
                [.. probes.Select(p => p.Run())]));
#endif
        _previewPage = new PreviewPage(_gearSource, _localizer, _log);
        _imageWindow = new ImageWindow(_ui, _teamsService, textureProvider, _localizer, _log);
        _reportWindow = new ReportWindow(_ui, _store, _localizer, api, _log, DescribeClient);
        _overviewPage = new OverviewPage(_config, _store, _localizer, _sync, _gearsetMapping, _inventorySync, _weeklySync, new OverviewActions
        {
            SyncInventory = RequestInventorySync,
            SyncWeekly = RequestWeeklySync,
            Open = OpenPage,
            ReviewWaiting = ReviewWaiting,
            TeamsWaiting = TeamsWaiting,
            OpenTeamsWaiting = OpenTeamsWaiting,
            SharingOpen = () => !_config.ReportConsentAsked && (ReportsOffered() || CollectionOffered()),
            TwinCount = () => _bisService.AmbiguousLive.Count,
            CurrentCharacter = () => _currentCidHash,
        });
        _currencySync.Completed += OnCurrencyCompleted;
        _goalsPage = new GoalsPage(_localizer, _goalsService, () => _currentCidHash, GoalsWriteOffered, WebAppBase, OpenExternalLink,
            _gearSource.GetItemIconId, _gearSource.GetItemName, _log, OnGoalsChanged,
            () => GoalsWriteOffered() && _features.Has(FeatureNames.GoalsShareFromPlugin),
            () => GoalsWriteOffered() && _features.Has(FeatureNames.GoalsClearDone),
            _goalActions);
        _goalMenu = new GoalContextMenu(contextMenu, gameGui, _goalActions, _log);
        _relicService = new RelicService(api, _store, _store, _log);
        _relicPage = new RelicPage(_localizer, _relicService, () => ServerCharacterId(_currentCidHash), () => _config.SyncInventory, WebAppBase, OpenExternalLink, OpenConfig, _log, _gearSource.GetItemName,
            code => _gameJobs.FirstOrDefault(j => string.Equals(j.Code, code, StringComparison.OrdinalIgnoreCase)));
        _teamsPage = new TeamsPage(_config, _store, _localizer, _teamsService, dataManager, playerState, _worldActions, _obtainService, _holdingsService, () => ServerCharacterId(_currentCidHash), _log, Save, OpenConfig, OpenImage, OwnChatNotice, _features.Has, _waiting, _goalsService, OwnCharacterIds, _goalQuantityWindow,
            CountedInNumbers, IsCurrency, _goalActions, seStrings);
        _settingsPage = new SettingsPage(_config, _store, _localizer, _connection, api, _keyScopes, _log, Save, () => Localizer.Nearest(_pluginInterface.UiLanguage),
            CollectionOffered,
            () => { if (CollectionActive() && !_collectionSync.FullSyncedWithin(CollectionFullPause)) { _collectionSync.Request(CollectionTrigger.Full); } },
            () => _collectionSync.FullSyncedWithin(CollectionFullPause),
            AchievementsNeedWindow,
            () => _features.RefreshAsync(_shutdown.Token));
        _bisTooltip = new BisTooltip(_ui, _config, _localizer, gameGui, _bisService, _gearSource, _obtainService, _worldActions, _holdingsService, _log,
            itemId => GoalsOffered() ? GoalHints.For(_goalsService.Mine, itemId, _localizer) : [], _goalActions.MarkFor);
        _gameTooltipBis = new GameTooltipBis(addonLifecycle, _config, _bisTooltip, _log);
        _sharingPage = new SharingPage(_config, _localizer, Save,
            ReportsOffered, CollectionOffered);

        // 2.0: one main window whose pages host the windows of 1.x (docs/agents/ui-2-0-redesign.md). Those
        // windows are no longer registered; every existing Open() still works, because the main window
        // takes a hosted window that opens itself as a request for its page.
        _mainWindow = new MainWindow(_ui, _localizer, _config, Save, new MainWindowRules
        {
            // Without the acknowledged notice nothing works, so the window offers what an unconnected one does.
            Connected = () => _store.HasKey && _config.TosAccepted,
            TeamsOffered = () => _config.SyncTeams,
            RelicsOffered = () => _features.Has(FeatureNames.Relics),
            // The entry stays while the main switch is off (the page then says so); the reads follow GoalsOffered.
            GoalsOffered = () => _features.Has(FeatureNames.GoalsProgress),
            ReviewWaiting = ReviewWaiting,
            TeamsWaiting = TeamsWaiting,
            UnseenNotes = () => ReleaseNotes.HasUnseen(_config.LastSeenReleaseNotes),
            PushNow = RequestManualPush,
            MainSwitch = () => _config.Enabled,
            SetMainSwitch = on =>
            {
                _config.Enabled = _config.TosAccepted && on;
                Save();
            },
            OpenSettings = OpenConfig,
            LastPush = () => _sync.LastSuccessfulPushUtc,
            Commands =
            [
                (LocKeys.PushNow, RequestManualPush, FontAwesomeIcon.CloudUploadAlt),
                (LocKeys.InventorySyncButton, RequestInventorySync, FontAwesomeIcon.Boxes),
                (LocKeys.WeeklySyncButton, RequestWeeklySync, FontAwesomeIcon.CalendarCheck),
            ],
        }, new MainPages
        {
            Overview = _overviewPage,
            Bis = _bisPage,
            Advisor = _advisorPage,
            Preview = _previewPage,
            Review = _reviewPage,
            Goals = _goalsPage,
            Relics = _relicPage,
            Teams = _teamsPage,
            Calendar = (_teamsPage.CalendarRequest, _teamsPage.SelectCalendarTab),
            Log = new LogPage(_logBuffer, _localizer),

            Sharing = _sharingPage,
            Settings = _settingsPage,
            WhatsNew = new WhatsNewPage(_config, _localizer, Save),
        });
        _teamsPage.Toast = (text, good) => _mainWindow.ShowToast(text, good ? ToastKind.Success : ToastKind.Error);
        _goalsPage.Toast = (text, kind) => _mainWindow.ShowToast(text, kind);
        _relicPage.Toast = (text, kind) => _mainWindow.ShowToast(text, kind);

        // A page that throws while it is drawn shows ArsenalUI's error page instead of Dalamud's panel (2.0 review,
        // ArsenalUI 1.3): logged once per failure, and "Problem melden" opens the report with what went wrong.
        _mainWindow.PageFailed += (_, e) =>
            _log.Error($"Page {_mainWindow.CurrentPageName} failed to draw: {e.Failure.Error.GetType().Name}: {e.Failure.Error.Message}\n{e.Failure.Error.StackTrace}");
        _mainWindow.ReportProblem = failure => _reportWindow.OpenForError(_mainWindow.CurrentPageName, failure.Error);

        // Report from where it went wrong. The label is what turns a report into something that can be
        // acted on: "it does not work" from the Advisor is a different search than the same sentence
        // from Teams. The page the player is looking at is the one piece of that context they should
        // not have to type out, and they cannot get it wrong.
        _mainWindow.AddButton(FontAwesomeIcon.Bug, LocKeys.ReportOpen, () => OpenReport(_mainWindow.ReportLabel));
        _mainWindow.AddRailAction(LocKeys.ReportOpen, FontAwesomeIcon.Bug, () => OpenReport(_mainWindow.ReportLabel));

        // The notes control changes appearance while there are unread notes (blueprint section 8), from the
        // same comparison that decides the automatic opening.
        _mainWindow.AddButton(FontAwesomeIcon.Gift, LocKeys.WhatsNewOpen, () => _mainWindow.OpenOn(MainPage.WhatsNew),
            () => ReleaseNotes.HasUnseen(_config.LastSeenReleaseNotes));

        // The log has no rail entry (rarely needed); settings sit in both places, with the rail's icon (2.0 review).
        _mainWindow.AddButton(FontAwesomeIcon.ClipboardList, LocKeys.OpenLog, () => _mainWindow.OpenOn(MainPage.Log));
        _mainWindow.AddButton(FontAwesomeIcon.Cog, LocKeys.NavSettings, () => _mainWindow.OpenOn(MainPage.Settings));

        _windowSystem.AddWindow(_mainWindow);
        _windowSystem.AddWindow(_imageWindow);
        _windowSystem.AddWindow(_goalQuantityWindow);
        _windowSystem.AddWindow(_reportWindow);

#if EORZEA_ARSENAL_DEVTOOLS
        // Only in a developer build, and only on the main window (operator, 2.0 review): every page lives
        // there, and the small dialogs stay free of a button players never see anyway.
        _windowSystem.AddWindow(_devWindow);
        AddDevToolsButton(_mainWindow);
#endif

        // Show what changed once per new version. Deferred rather than opened here: a plugin usually
        // loads at the title screen, where the window would be dismissed unseen. OnFrameworkUpdate
        // opens it as soon as a character is actually in the world — which also covers installing the
        // update mid-session, where no Login event follows.
        _whatsNewPending = _config.ShowWhatsNewOnUpdate &&
            ReleaseNotes.ShouldAnnounce(_config.LastSeenReleaseNotes, _config.TosAccepted);

        // A first installation starts level with the current version: nothing to announce, and the menu
        // entry must not glow about changes this player never lived through. Stamped once, here, because
        // the alternative is a highlight that only clears by opening a window nobody was told to open.
        if (!_config.TosAccepted && string.IsNullOrEmpty(_config.LastSeenReleaseNotes))
        {
            _config.LastSeenReleaseNotes = ReleaseNotes.Latest.Version;
            Save();
        }

        _dtrEntry = _ui.AddServerInfoEntry(dtrBar, "Eorzea Arsenal", "Arsenal", OpenStatus);

        // The launcher icon (2.0): the plugin is found without knowing a command (blueprint section 8). Its
        // picture is asked for every frame through the shared texture, never a handle kept from an earlier one.
        _launcher = _ui.CreateLauncher("Eorzea Arsenal", ToggleMainWindow, _config.Launcher is { } spot
            ? new LauncherState { X = spot.X, Y = spot.Y, Hidden = spot.Hidden, Anchored = spot.Anchored, Locked = spot.Locked }
            : null);
        _launcher.PictureSource = textureProvider.GetFromFile(Path.Combine(pluginInterface.AssemblyLocation.DirectoryName ?? string.Empty, "images", "icon.png"));

        // The plugin's own icon in every window title instead of the theme's diamond (2.0 review, ArsenalUI 1.2.0).
        _ui.WindowIcon = _launcher.PictureSource;
        _launcher.StateChanged += (_, _) =>
        {
            _config.Launcher = new LauncherLayout { X = _launcher.State.X, Y = _launcher.State.Y, Hidden = _launcher.State.Hidden, Anchored = _launcher.State.Anchored, Locked = _launcher.State.Locked };
            Save();
        };
        _settingsPage.Launcher = _launcher;
        BuildLauncherMenu();
        UpdateDtr();

        _pluginInterface.UiBuilder.Draw += _windowSystem.Draw;
        _pluginInterface.UiBuilder.Draw += _bisTooltip.Draw;
        _pluginInterface.UiBuilder.OpenConfigUi += OpenConfig;
        _pluginInterface.UiBuilder.OpenMainUi += OpenStatus;
        _clientState.Login += OnLogin;
        _framework.Update += OnFrameworkUpdate;

        _commandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = _localizer.Get(LocKeys.CommandHelp),
        });

        // The plugin usually loads mid-session (already logged in), where Login will not fire — so warm
        // the tracked-items list now if a key is already connected.
        RefreshTrackedItems();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _commandManager.RemoveHandler(CommandName);
        _clientState.Login -= OnLogin;
        _framework.Update -= OnFrameworkUpdate;
        _pluginInterface.UiBuilder.Draw -= _windowSystem.Draw;
        _pluginInterface.UiBuilder.Draw -= _bisTooltip.Draw;
        _gameTooltipBis.Dispose();
        _pluginInterface.UiBuilder.OpenConfigUi -= OpenConfig;
        _pluginInterface.UiBuilder.OpenMainUi -= OpenStatus;
        _pluginInterface.LanguageChanged -= OnHostLanguageChanged;
        _windowSystem.RemoveAllWindows();

        _dtrEntry.Dispose();
        // Cancelled first, so nothing new starts while the rest is being taken down. Disposed at the end,
        // because a captured token stays usable after its source is gone and a source does not.
        _shutdown.Cancel();

        _sync.PushCompleted -= OnPushCompleted;
        _sync.Dispose();
        _review.Dispose();
        _inventorySync.SyncCompleted -= OnInventoryCompleted;
        _currencySync.Completed -= OnCurrencyCompleted;
        _inventorySync.Dispose();
        _currencySync.Dispose();
        _unlockState.Unlock -= OnUnlocked;
        _unlockSync.Dispose();
        _collectionSync.Dispose();
        _chatGui.LogMessage -= OnLogMessage;
        _achievementSync.Dispose();
        _relicPage.Dispose();
        _goalMenu.Dispose();
        _goalActions.Dispose();
        _goalsPage.Dispose();
        _teamsPage.Dispose();
        _dropWatcher.Dispose();
        _worldWatcher.Dispose();
        _weeklySource.HiddenRefreshCompleted -= OnHiddenRefreshCompleted;
        _weeklySource.ContentsRefreshCompleted -= OnHiddenRefreshCompleted;
        _weeklySync.SyncCompleted -= OnWeeklyCompleted;
        _weeklySync.Dispose();
        _teamsService.Toast -= OnTeamToast;
        _teamsService.Dispose();
        _imageWindow.Dispose();
        _chatGui.RemoveChatLinkHandler();
        _characterDirectory.Changed -= OnCharacterDirectoryChanged;
        _features.Changed -= OnFeaturesChanged;
        _settingsPage.Dispose();
        _httpClient.Dispose();
        _shutdown.Dispose();

        // Last: everything that draws with the interface library is gone by now.
        _localizer.LanguageChanged -= OnPluginLanguageChanged;
        _ui.Dispose();
    }

    private void Save() => _pluginInterface.SavePluginConfig(_config);

    /// <summary>
    /// The language every <b>game</b> name (items, vendors, zones, duties) is read in.
    /// </summary>
    /// <remarks>
    /// It follows the plugin's own language setting rather than the game client's. Switching the
    /// plugin to English and still reading "Blitzimprägnierte Glasur" is the wrong answer: the setting
    /// is what the player expects to govern everything the plugin writes on screen, and it is also the
    /// only way an English-speaking player on a German client can use the plugin at all.
    /// </remarks>
    /// <returns>The Dalamud client language matching the plugin's language.</returns>
    private ClientLanguage GameNameLanguage() =>
        _localizer.Language == Localizer.German ? ClientLanguage.German : ClientLanguage.English;

    private void OpenConfig() => _mainWindow.OpenOn(MainPage.Settings);

    private void OpenStatus() => _mainWindow.OpenOn(MainPage.Overview);

    /// <summary>A click on the launcher icon: opens the main window, or closes it while it stands there in full.</summary>
    private void ToggleMainWindow()
    {
        // Folded to its bar the window counts as put away: the click unfolds it.
        if (_mainWindow is { IsOpen: true, IsCompact: false })
        {
            _mainWindow.IsOpen = false;
            return;
        }

        OpenStatus();
    }

    private void OpenPage(MainPage page) => _mainWindow.OpenOn(page);

    private void OpenBis() => _bisPage.Open();

    private void OpenAdvisor() => _advisorPage.Open();

    private void OpenRelics() => _mainWindow.OpenOn(MainPage.Relics);

    private void OpenGoals() => _mainWindow.OpenOn(MainPage.Goals);

    /// <summary>How long after a full sync of the collection the button stays grey and turning it on sends nothing new.</summary>
    private static readonly TimeSpan CollectionFullPause = TimeSpan.FromMinutes(5);

    private void OnGoalsChanged() => _goalsChangedPending = true;

    /// <summary>Gil and the currencies of the currency sync: no goal of a team (<c>contract-team-goals.md</c>).</summary>
    private bool IsCurrency(uint itemId) => itemId == 1 || _trackedItems.Currencies.Contains((int)itemId);

    /// <summary>
    /// Whether an item is collected in numbers (it stacks, unlocks nothing and is not unique), so a goal of the team
    /// on it has a quantity. Read from the game data once per item and kept; UI thread only.
    /// </summary>
    private bool CountedInNumbers(uint itemId)
    {
        if (_countedInNumbers.TryGetValue(itemId, out var counted))
        {
            return counted;
        }

        try
        {
            counted = _dataManager.GetExcelSheet<Lumina.Excel.Sheets.Item>().TryGetRow(itemId, out var row)
                && TeamGoalRules.CountedInNumbers(_unlockState.IsItemUnlockable(row), row.StackSize, row.IsUnique);
        }
        catch (Exception ex)
        {
            _log.Error($"Item facts failed: {ex.GetType().Name}.");
            counted = false;
        }

        _countedInNumbers[itemId] = counted;
        return counted;
    }

    /// <summary>The server ids of the characters this machine has seen as the player's, to tell own characters in a team's goals.</summary>
    private IReadOnlySet<long> OwnCharacterIds() =>
        _characterDirectory.Snapshot().Values
            .Select(id => long.TryParse(id, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var value) ? value : 0)
            .Where(id => id > 0)
            .ToHashSet();

    /// <summary>A goal's costs are often currencies (MGP, tomestones, gil): stored ones make the goals read again.</summary>
    private void OnCurrencyCompleted(CurrencyReport report)
    {
        if (report.Outcome == CurrencyOutcome.Sent)
        {
            _goalsService.Invalidate();
        }
    }

    /// <summary>
    /// The server's numeric character id for a <c>cid_hash</c>, which personal per-character endpoints
    /// (the purchase plan, the weekly checklist) are keyed by. Only known once a push has been
    /// answered for that character; <see langword="null"/> until then.
    /// </summary>
    /// <param name="cidHash">The character hash, e.g. from a BiS gearset.</param>
    /// <returns>The numeric id, or <see langword="null"/> when not learned yet.</returns>
    private long? ServerCharacterId(string? cidHash) =>
        !string.IsNullOrEmpty(cidHash) &&
        _characterDirectory.TryGet(cidHash, out var id) &&
        long.TryParse(id, out var numeric)
            ? numeric
            : null;

    /// <summary>
    /// The catalogue to show: the one that was chosen, or the host's where the choice is to follow it.
    /// </summary>
    /// <returns>A code the localizer accepts, English where the host speaks something unshipped.</returns>
    private string LanguageInUse() =>
        string.Equals(_config.Language, Localizer.FollowHost, StringComparison.Ordinal)
            ? Localizer.Nearest(_pluginInterface.UiLanguage)
            : _config.Language;

    /// <summary>Follows a language change in the host, where that is what the configuration asks for.</summary>
    /// <param name="language">The host's new interface language.</param>
    private void OnHostLanguageChanged(string language) => _localizer.Language = LanguageInUse();

    /// <summary>
    /// The plugin's catalogue changed (the setting, or Dalamud while following it): the interface library
    /// gets the setting itself, so "auto" keeps following Dalamud there too.
    /// </summary>
    private void OnPluginLanguageChanged()
    {
        _ui.SetLanguage(_config.Language);
        if (_launcher is not null)
        {
            BuildLauncherMenu();
        }
    }

    /// <summary>
    /// The plugin's own entries in the launcher's right-click menu, above ArsenalUI's standard ones (open, lock,
    /// reset, hide): what a player wants without opening the window. Rebuilt when the language changes.
    /// </summary>
    private void BuildLauncherMenu()
    {
        _launcher.MenuItems.Clear();
        _launcher.MenuItems.Add(new LauncherMenuItem(_localizer.Get(LocKeys.PushNow), RequestManualPush) { Icon = FontAwesomeIcon.CloudUploadAlt });
        _launcher.MenuItems.Add(new LauncherMenuItem(_localizer.Get(LocKeys.NavSettings), OpenConfig) { Icon = FontAwesomeIcon.Cog });
    }

    private void OpenLog() => _mainWindow.OpenOn(MainPage.Log);

    private void OpenPreview() => _previewPage.Open();

    /// <summary>
    /// Which number a gearset carries in the player's list right now, by identity.
    /// </summary>
    /// <param name="setUid">The identity to look up.</param>
    /// <returns>The in-game number, counted from one, or <see langword="null"/> where it is not known.</returns>
    /// <remarks>
    /// Read from the position table rather than from the stored index, because the stored one is where the
    /// server last saw the set and the reader is looking at the list as it is now. The table withdraws
    /// every claim it cannot be sure of, so this is either right or absent, and absent is a real answer:
    /// the set may be one the game no longer holds.
    /// </remarks>
    private int? LiveNumberOf(string setUid) =>
        _bisService.LivePositions.TryGetValue(setUid, out var index) ? index + 1 : null;

    private void OpenReview() => _reviewPage.Request();

    /// <summary>
    /// After a reconciliation decision: the gear did not change, so the unchanged guard would skip the next
    /// push perfectly correctly — and that push answer is the cheap way the mapping gets re-learned after
    /// the decision dropped it.
    /// </summary>
    /// <summary>
    /// After an answer in the reconciliation window: everything keyed on the old identities is now wrong.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A decision is exactly what a review answer changes: a link ends one row and moves its contents,
    /// name and position onto another, and a bulk accept does that several times over. Only the push cache
    /// was cleared here, and the identity mapping, which is what resolves a live gearset to a stored row,
    /// was left holding the picture from before the answer.
    /// </para>
    /// <para>
    /// That is not a cosmetic staleness. With two gearsets sharing a job and a name, the stale mapping
    /// resolved the wrong one: before a bulk accept the only "BRD / Barde" row was one of them, afterwards
    /// the adopted row carried that name too, and the live set went on resolving to the row it used to be.
    /// The plugin then showed a position that belonged to a different gearset. Attribution is the whole
    /// point of this feature, so the mapping is read again rather than left to expire.
    /// </para>
    /// <para>
    /// Read again, and nothing here is thrown away first. Both caches were being emptied, which reads like
    /// the careful version and is the destructive one: what only a push can know goes with it, and every
    /// set number vanishes from the interface until the refresh lands. The refresh is what makes the state
    /// right, and it runs unconditionally two lines below.
    /// </para>
    /// </remarks>
    private void OnReviewDecision()
    {
        _sync.ForgetLastSent();

        if (_currentCidHash is not { Length: > 0 } cidHash)
        {
            return;
        }

        _gearsetMapping.ExpireMapping(cidHash);

        // The position table is refreshed below and not emptied first, which it used to be. Emptying it
        // makes every set number in the interface vanish for as long as the refresh takes, and a missing
        // number is not nothing here: it is this window's way of saying the set is not in the game any
        // more. Putting one aside moves no identity at all, so answering a single question wrongly
        // announced that about every set the player owns.
        //
        // What the emptying guarded against is a number that has moved, and only a link can move one. Even
        // then the row it retires is the row whose card just closed, so nothing is left asking about it,
        // and the refresh that follows lands within a second. Keeping the last known table until then is
        // what the rest of this plugin does when something might have changed, and it is the same reason:
        // stale for a moment beats wrong for a moment.
        _ = Task.Run(async () =>
        {
            await _gearsetMapping.EnsureMappingAsync(cidHash, CancellationToken.None).ConfigureAwait(false);
            await _bisService.RefreshAsync(CancellationToken.None).ConfigureAwait(false);
        });
    }

    private void OpenWhatsNew() => _mainWindow.OpenOn(MainPage.WhatsNew);

    /// <summary>Opens the report window, noting which part of the plugin it was opened from.</summary>
    /// <param name="where">A stable label, e.g. <c>Advisor</c>.</param>
    private void OpenReport(string? where) => _reportWindow.Open(where);

    /// <summary>
    /// The decisions waiting in the reconciliation, or null when it has nothing to show (no questions, no
    /// open rows, nothing put aside), as the menu entry decided before.
    /// </summary>
    private int? ReviewWaiting()
    {
        if ((_review.Summary() ?? _sync.LastReview) is not { } review ||
            !(review.NeedsAttention || (review.Orphans?.Ignored ?? 0) > 0))
        {
            return null;
        }

        return review.Held + (review.Orphans?.Open ?? 0);
    }

#if EORZEA_ARSENAL_DEVTOOLS
    /// <summary>Reads the identity cache again for this character.</summary>
    /// <remarks>
    /// The question the diagnostics window exists to answer is usually "is this stale or is it wrong",
    /// and the two look identical on screen. One press separates them.
    /// <para>
    /// It used to forget the cache first, which sounded like the thorough version and was the destructive
    /// one: a read carries no items, so pressing this threw away everything a push had established and
    /// left every same-named pair on the character unresolvable. The button says re-read, so it re-reads.
    /// </para>
    /// </remarks>
    private void RefreshIdentitiesNow()
    {
        if (_currentCidHash is not { Length: > 0 } cidHash)
        {
            return;
        }

        _gearsetMapping.ExpireMapping(cidHash);
        _ = Task.Run(() => _gearsetMapping.EnsureMappingAsync(cidHash, CancellationToken.None));
    }

    /// <summary>Drops the BiS cache and the position table with it, and fetches again.</summary>
    private void RefreshBisNow()
    {
        _bisService.Invalidate();
        _ = Task.Run(() => _bisService.RefreshAsync(CancellationToken.None));
    }

    /// <summary>Re-reads the reconciliation state, the same call the window's own button makes.</summary>
    private void RefreshReviewNow()
    {
        if (_currentCidHash is { Length: > 0 } cidHash)
        {
            _ = Task.Run(() => _review.RefreshAsync(cidHash, CancellationToken.None));
        }
    }

    /// <summary>
    /// Puts a wrench in a window's title bar that opens the diagnostics window. Compiled in only with
    /// the developer-tools symbol, which comes from a git-ignored local props file — a released build
    /// does not have this method, rather than having it behind a flag somebody could find.
    /// </summary>
    /// <param name="window">The window to add the button to.</param>
    private void AddDevToolsButton(IWindow window) =>
        window.TitleBarButtons.Add(new TitleBarButton
        {
            Icon = FontAwesomeIcon.Wrench,
            IconOffset = new Vector2(2f, 1f),
            Click = _ => _devWindow.IsOpen = true,
            ShowTooltip = () => ImGui.SetTooltip("Developer window"),
        });
#endif

    /// <summary>
    /// The situation a report is written in: who is playing, on what, with which versions.
    /// </summary>
    /// <remarks>
    /// Sent as separate fields rather than one pre-joined line — parts can always be composed again,
    /// but a world name with a space in it cannot be taken apart afterwards. Every part is optional:
    /// what cannot be read is left out rather than guessed at, and none of it decides anything
    /// server-side, it is only shown.
    /// </remarks>
    /// <param name="where">Which part of the plugin the report was written from, if known.</param>
    /// <returns>The client block for <c>POST /contact</c>.</returns>
    private ContactClient DescribeClient(string? where)
    {
        string? character = null;
        string? world = null;
        try
        {
            if (_playerState.IsLoaded)
            {
                character = _playerState.CharacterName;
                world = _playerState.HomeWorld.ValueNullable?.Name.ExtractText();
            }
        }
        catch (Exception ex)
        {
            _log.Info($"Report context: character unreadable ({ex.GetType().Name}).");
        }

        return new ContactClient
        {
            Character = string.IsNullOrWhiteSpace(character) ? null : character,
            World = string.IsNullOrWhiteSpace(world) ? null : world,
            GameVersion = ContactKinds.Clip(GameVersion(), ContactKinds.MaxVersion),
            DalamudVersion = ContactKinds.Clip(DalamudVersion(), ContactKinds.MaxVersion),
            PluginVersion = ContactKinds.Clip(ProtocolConstants.PluginVersion, ContactKinds.MaxVersion),

            // Not the API address: a report arrives at the server it was sent to, so which environment
            // this is needs no field of its own.
            Where = ContactKinds.Clip(where, ContactKinds.MaxWhere),
        };
    }

    /// <summary>
    /// The Dalamud build this plugin is loaded into, or <see langword="null"/> when it cannot be read.
    /// </summary>
    /// <remarks>
    /// <c>ScmVersion</c> is preferred because it is the <c>git describe</c> output — the same string
    /// Dalamud shows about itself, so a report can be matched against a build without arithmetic. It
    /// reads "Local Build" for a self-compiled Dalamud, which is worth knowing rather than hiding.
    /// The plain version is the fallback. A beta track is appended when there is one: a bug that only
    /// happens on a staging branch is a different bug, and nothing else in the report would say so.
    /// </remarks>
    private string? DalamudVersion()
    {
        try
        {
            var info = _pluginInterface.GetDalamudVersion();
            var version = string.IsNullOrWhiteSpace(info.ScmVersion)
                ? info.Version?.ToString()
                : info.ScmVersion;

            if (string.IsNullOrWhiteSpace(version))
            {
                return null;
            }

            return string.IsNullOrWhiteSpace(info.BetaTrack) ? version : $"{version} ({info.BetaTrack})";
        }
        catch (Exception ex)
        {
            _log.Info($"Report context: Dalamud version unreadable ({ex.GetType().Name}).");
            return null;
        }
    }

    /// <summary>The game's data version, or <see langword="null"/> when it cannot be read.</summary>
    private string? GameVersion()
    {
        try
        {
            var version = _dataManager.GameData.Repositories.TryGetValue("ffxiv", out var repo) ? repo.Version : null;
            return string.IsNullOrWhiteSpace(version) ? null : version;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private void OpenImage(long teamId, long resourceId, string? title) => _imageWindow.Open(teamId, resourceId, title);

    private void OpenCalendar()
    {
        _teamsPage.OpenCalendar();
    }

    private void OpenTeamsWaiting()
    {
        _teamsPage.OpenWaiting();
        _mainWindow.OpenOn(MainPage.Teams);
    }

    private void OpenTeams()
    {
        _teamsPage.Open();
        if (_config is { Enabled: true, TosAccepted: true, SyncTeams: true } && _store.HasKey)
        {
            _teamsService.RequestPoll();
        }
    }

    private void Chat(string message) => _chatGui.Print(ChatPrefix + message);

    /// <summary>
    /// Prints a clickable item link to the game chat so the user can inspect it or jump to the
    /// marketboard. The link text is the game's localized item name (P2: wrapped, never throws).
    /// </summary>
    /// <summary>One line in the player's own chat log, which nobody else sees.</summary>
    /// <param name="text">The line, already translated.</param>
    /// <remarks>
    /// Printed locally, never sent: nothing here types into the game's chat input, which has no supported
    /// way in and would be a guess at game memory. The callers pass a confirmation and never a secret: the
    /// chat log lands in log files and screenshots, which is exactly where an invitation code must not go.
    /// </remarks>
    private void OwnChatNotice(string text)
    {
        try
        {
            _chatGui.Print($"{ChatPrefix}{text}");
        }
        catch (Exception ex)
        {
            _log.Error($"Chat notice failed: {ex.GetType().Name}.");
        }
    }

    private void LinkItemInChat(int itemId)
    {
        if (itemId <= 0)
        {
            return;
        }

        try
        {
            var message = new SeStringBuilder()
                .AddText(ChatPrefix)
                .AddItemLink((uint)itemId, false)
                .Build();
            _chatGui.Print(message);
        }
        catch (Exception ex)
        {
            _log.Error($"Item link failed: {ex.GetType().Name}.");
        }
    }

    private void OnCommand(string command, string arguments)
    {
        // A window opened from a command is the player's own, and shows even before a character is in.
        _ui.MarkOpenedByPlayer();
        switch (arguments.Trim().ToLowerInvariant())
        {
            case "config":
                OpenConfig();
                break;
            case "menu":
                OpenStatus();
                break;
            case "teams":
                OpenTeams();
                break;
            case "calendar":
                OpenCalendar();
                break;
            case "advisor":
                OpenAdvisor();
                break;
            case "report":
                OpenReport("Command");
                break;
            case "log":
                OpenLog();
                break;
            case "whatsnew":
                OpenWhatsNew();
                break;
            case "gearsets":
                RunGearsetProbe();
                break;
            case "obtainprobe":
                RunObtainProbe();
                break;
            case "weekdump":
                RunWeeklyProbe();
                break;
            case "weekopen":
                // Temporary experiment: trigger the Raid Finder's own data load, hidden.
                _ = _framework.RunOnFrameworkThread(() => Chat(_weeklySource.TriggerRaidFinderLoad(keepVisible: false)));
                break;
            case "weekopen2":
                // Stage 2: keep the agent alive but suppress the window until the data arrives.
                _ = _framework.RunOnFrameworkThread(() => Chat(_weeklySource.BeginHiddenRefresh()));
                break;
            case "weekshow":
                // Control variant: same trigger but visibly (close manually).
                _ = _framework.RunOnFrameworkThread(() => Chat(_weeklySource.TriggerRaidFinderLoad(keepVisible: true)));
                break;
            case "dutyprobe":
                // Raw probe: load the current normal/alliance raids and read their reward (leaves the
                // window open — kept as a control test).
                _ = _framework.RunOnFrameworkThread(() =>
                {
                    var dump = _weeklySource.ProbeContentsFinderLoad();
                    _log.Info(dump);
                    Chat("Duty-load probe written to the log (/xivarsenal log).");
                });
                break;
            case "dutyrefresh":
                // The real thing: the hidden Duty-Finder refresh — suppress the window, read normal +
                // alliance, close it. Watch the log for "ContentsFinder read (normal=… alliance=…)".
                _ = _framework.RunOnFrameworkThread(() =>
                {
                    _weeklySource.BeginContentsFinderRefresh();
                    Chat("Hidden Duty-Finder refresh started — watch the log (/xivarsenal log).");
                });
                break;
            default:
                RequestManualPush();
                break;
        }
    }

    /// <summary>
    /// Diagnostic: fetches the sourcing for each currently equipped item and logs its source + slot,
    /// so a "base owned" mismatch can be told apart — a plugin one (slot naming) from a server one
    /// (the base not classified as tome, or no info returned). Written to <c>/xivarsenal log</c>.
    /// </summary>
    /// <summary>
    /// Read-only dump of the gearset identity mapping: what the live list looks like, which
    /// <c>set_uid</c> each set resolves to, and on which rung the server matched it. Hidden and kept on
    /// purpose — verifying "reorder, push, every pin still right" needs the uids visible before and
    /// after, and a support answer needs the rung. Never writes; a mapping read is a read.
    /// </summary>
    private void RunGearsetProbe() => SampleGearsetIdentity(toChat: true);

    /// <summary>
    /// Samples the mapping into <see cref="GearsetDebugView"/>, and optionally prints it to chat. Both
    /// the command and the diagnostics window go through here, so the two cannot come to disagree about
    /// what the state is.
    /// </summary>
    /// <param name="toChat">Whether to also print each line to chat.</param>
    private void SampleGearsetIdentity(bool toChat)
    {
        if (_gearsetDebug.IsSampling)
        {
            return;
        }

        if (!_store.HasKey)
        {
            _gearsetDebug.Set([], DateTimeOffset.UtcNow, "not connected");
            if (toChat)
            {
                Chat(_localizer.Get(LocKeys.PushNotConnected));
            }

            return;
        }

        _gearsetDebug.IsSampling = true;
        _ = Task.Run(async () =>
        {
            try
            {
                var snapshot = await _gearSource.ReadAsync(CancellationToken.None).ConfigureAwait(false);
                if (snapshot is null)
                {
                    _gearsetDebug.Set([], DateTimeOffset.UtcNow, "not logged in");
                    if (toChat)
                    {
                        Chat("gearsets: not logged in.");
                    }

                    return;
                }

                var clean = GearSanitizer.Sanitize(snapshot);
                var cid = clean.Character.CidHash;

                // A read, never a push: asking the server what it already knows must not write.
                var read = await _gearsetMapping.EnsureMappingAsync(cid, CancellationToken.None).ConfigureAwait(false);

                // Hashing every set happens here, off the framework thread (P1).
                var rows = _gearsetMapping.Snapshot(cid, clean.Gearsets);
                _gearsetDebug.Set(rows, DateTimeOffset.UtcNow, read ? null : "mapping unavailable");

                if (!toChat)
                {
                    return;
                }

                Chat($"gearsets: {rows.Count} live, {_gearsetMapping.MappingStatus(cid)}, " +
                     $"server mints uids: {_gearsetMapping.ServerMintsUids}.");
                foreach (var row in rows)
                {
                    Chat($"  #{row.GearIndex,-3} {row.Job} {row.ShortUid,-9} {row.Rung,-15} {row.Name}");
                }

                Chat($"gearsets: {_gearsetDebug.Resolved}/{rows.Count} identified, " +
                     $"{_gearsetDebug.Ambiguous} ambiguous, " +
                     $"{_gearsetMapping.UncertainMatches(cid).Count} the server was unsure about.");
            }
            catch (Exception ex)
            {
                _gearsetDebug.Set([], DateTimeOffset.UtcNow, $"probe failed ({ex.GetType().Name})");
                if (toChat)
                {
                    Chat($"gearsets: probe failed ({ex.GetType().Name}).");
                }
            }
            finally
            {
                _gearsetDebug.IsSampling = false;
            }
        });
    }

    private void RunObtainProbe()
    {
        if (!_store.HasKey)
        {
            Chat(_localizer.Get(LocKeys.PushNotConnected));
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                // Probe both the equipped pieces and the BiS targets — the "where do I fight it" info
                // lives on the target's drop route, not the (often off-tier) equipped piece.
                var equipped = await _framework.RunOnFrameworkThread(() => _gearSource.GetEquippedItems()).ConfigureAwait(false);
                var probe = new Dictionary<long, string>();
                foreach (var (slot, item) in equipped)
                {
                    if (item.Id > 0)
                    {
                        probe[item.Id] = $"equipped {slot}";
                    }
                }

                foreach (var comparison in _bisService.Comparisons)
                {
                    foreach (var s in comparison.Slots)
                    {
                        if (s.TargetItemId > 0)
                        {
                            probe[s.TargetItemId] = $"BiS {s.Slot}";
                        }
                    }
                }

                if (probe.Count == 0)
                {
                    Chat("obtainprobe: nothing to probe (open Gear vs BiS first).");
                    return;
                }

                await _obtainService.PrefetchAsync(probe.Keys.ToList(), CancellationToken.None).ConfigureAwait(false);
                foreach (var (id, label) in probe.OrderBy(p => p.Value, StringComparer.Ordinal))
                {
                    if (!_obtainService.TryGet(id, out var info) || info is null)
                    {
                        _log.Info($"obtainprobe {label}: item {id} -> no obtain data");
                        continue;
                    }

                    var route = SourcingView.PrimaryRoute(info.Source, info.Routes);
                    var duties = route?.Duties is { Count: > 0 } d ? string.Join("|", d) : "(none)";
                    var coffer = route?.Via?.Name ?? "(none)";
                    var npc = route?.Npc is { Count: > 0 } n ? n[0].Name ?? "(?)" : "(none)";
                    _log.Info($"obtainprobe {label}: item {id} src={info.Source ?? "(null)"} slot={info.Slot ?? "(null)"} route={route?.Kind ?? "(none)"} duties={duties} coffer={coffer} npc={npc}");

                    // Server text vs. what the game calls the same thing — so a name that looks English
                    // can be told apart from one the lookup failed on (many proper nouns are identical).
                    _log.Info($"obtainprobe {label}: lang item='{_worldActions.LocalizedItemName(id) ?? "(miss)"}'"
                        + $" coffer='{(route?.Via is { } via ? _worldActions.LocalizedItemName(via.Id) ?? "(miss)" : "(none)")}'"
                        + $" npc='{(route?.Npc is { Count: > 0 } np ? _worldActions.LocalizedNpcName(np[0].Id, np[0].Name) ?? "(miss)" : "(none)")}'"
                        + $" zone='{(route?.Npc is { Count: > 0 } nz ? _worldActions.LocalizedZoneName(nz[0].ZoneId, nz[0].Zone) ?? "(miss)" : "(none)")}'"
                        + $" zoneRaw='{(route?.Npc is { Count: > 0 } nr ? $"{nr[0].Zone ?? "(null)"}/id={nr[0].ZoneId?.ToString() ?? "(null)"}/map={nr[0].MapId?.ToString() ?? "(null)"}" : "(none)")}'"
                        + $" dutyIds={(route?.DutyContentIds is { Count: > 0 } di ? string.Join("|", di) : "(none)")}"
                        + $" dutyByName='{(route?.Duties is { Count: > 0 } dn ? _worldActions.LocalizedDutyName(dn[0]) ?? "(miss)" : "(none)")}'");
                }

                Chat("obtainprobe: written to the log (/xivarsenal log).");
            }
            catch (Exception ex)
            {
                _log.Error($"obtainprobe failed: {ex.GetType().Name}.");
            }
        });
    }

    /// <summary>Triggers a manual push, gated by opt-in, connection and per-character settings.</summary>
    private void RequestManualPush()
    {
        if (!_config.Enabled || !_config.TosAccepted)
        {
            OpenConfig();
            Chat(_localizer.Get(LocKeys.EnablePushMasterHint));
            return;
        }

        if (!_store.HasKey)
        {
            OpenConfig();
            Chat(_localizer.Get(LocKeys.PushNotConnected));
            return;
        }

        RecordCurrentCharacter();
        if (!CurrentCharacterAllowed())
        {
            Chat(_localizer.Get(LocKeys.CharacterDisabled));
            return;
        }

        Chat(_localizer.Get(LocKeys.PushStarted));
        _announcePush = true;
        _sync.RequestPush(PushTrigger.Manual);
    }

    /// <summary>Triggers a manual inventory (character-scope) sync, gated like the gear push.</summary>
    private void RequestInventorySync()
    {
        if (!_config.Enabled || !_config.TosAccepted || !_config.SyncInventory)
        {
            OpenConfig();
            Chat(_localizer.Get(LocKeys.EnablePushMasterHint));
            return;
        }

        if (!_store.HasKey)
        {
            OpenConfig();
            Chat(_localizer.Get(LocKeys.PushNotConnected));
            return;
        }

        RecordCurrentCharacter();
        if (!CurrentCharacterAllowed())
        {
            Chat(_localizer.Get(LocKeys.CharacterDisabled));
            return;
        }

        Chat(_localizer.Get(LocKeys.InventoryStarted));
        _announceInventory = true;
        RequestCharacterInventorySync(InventoryTrigger.Manual);
    }

    /// <summary>
    /// Developer probe: reads the candidate weekly values via the game's own APIs on the framework
    /// thread and writes them to the diagnostics log so their meaning can be confirmed / re-verified
    /// after a game patch. Triggered by <c>/xivarsenal weekdump</c> (see docs/dev/weekly-data-probing.md).
    /// </summary>
    private void RunWeeklyProbe() => _ = _framework.RunOnFrameworkThread(() =>
    {
        var dump = _weeklySource.ReadRawWeeklyDiagnostics();
        _log.Info(dump);
        Chat("Weekly probe written to the log (open it via the log button / /xivarsenal log).");
    });

    /// <summary>
    /// Fetches the tracked consumable ids so the inventory scan reports them too. Runs in the
    /// background, gated on a connected key; a failure leaves the previous set — and the "loaded" flag
    /// — untouched, so a scan never mistakes a failed read for "there are none".
    /// </summary>
    /// <param name="thenSyncInventory">Run the deferred character sync once the list is in.</param>
    /// <param name="syncTrigger">What the deferred sync counts as.</param>
    private void RefreshTrackedItems(bool thenSyncInventory = false, InventoryTrigger syncTrigger = InventoryTrigger.Login)
    {
        if (!_config.Enabled || !_store.HasKey)
        {
            return;
        }

        var key = _store.ApiKey;
        if (string.IsNullOrEmpty(key))
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                var result = await _api.GetTrackedItemsAsync(key, CancellationToken.None).ConfigureAwait(false);
                if (result.IsSuccess && result.Value?.Data is { } ids)
                {
                    _trackedItems.Set(ids);

                    // The active tier's classified groups drive the advisor's stock view; absent on an
                    // older server, which just leaves that view empty.
                    _trackedItems.SetGroups(result.Value.Groups);

                    // Server 1.5 adds the currency ids to the same answer; an older server sends none.
                    _trackedItems.SetCurrencies(result.Value.Currencies);

                    // And the goal items that unlock something to learn (goals); the list is the account's.
                    _trackedItems.SetUnlocks(result.Value.Unlocks);
                    _trackedKey = key;
                    _log.Info($"Tracked items updated: {ids.Count} id(s), {_trackedItems.Groups.Count} group(s), {_trackedItems.Unlocks.Count} goal unlock(s).");

                    if (thenSyncInventory)
                    {
                        _inventorySync.RequestCharacterSync(syncTrigger);
                    }
                }
                else
                {
                    _log.Info($"Tracked-items fetch failed: {result.Error?.Kind}. Keeping the previous list.");

                    // A list read before still serves: the sync the player asked for goes ahead with it.
                    if (thenSyncInventory && _trackedItems.IsLoaded)
                    {
                        _inventorySync.RequestCharacterSync(syncTrigger);
                    }
                }
            }
            catch (Exception ex)
            {
                _log.Error($"Tracked-items fetch failed: {ex.GetType().Name}.");
            }
        });
    }

    /// <summary>
    /// Uploads the character scope — but only once the tracked-items list is in.
    /// </summary>
    /// <remarks>
    /// The upload declares the character scope fully observed, so the server replaces it entirely. A
    /// scan that runs before the list arrived carries no materials or books, and the server then
    /// deletes the counts it had — the stock reads 0 in game <i>and</i> on the web until a later sync
    /// happens to run with the list loaded. Waiting costs one HTTP round trip on login; not waiting
    /// costs the player their stock.
    /// </remarks>
    /// <param name="trigger">What asked for the sync.</param>
    private void RequestCharacterInventorySync(InventoryTrigger trigger)
    {
        // The saddlebag no longer blocks the sync: it is its own scope now, so an unread one is simply
        // left undeclared and keeps whatever the server last knew. Worth saying once on a manual sync,
        // since its contents will not be up to date until the player has opened it.
        if (trigger == InventoryTrigger.Manual && !_inventorySource.IsSaddlebagReadable)
        {
            Chat(_localizer.Get(LocKeys.InventorySaddlebagClosed));
        }

        // A sync the player asks for reads the list first: it holds the items of the account's goals, and a
        // goal just made on the website should count at once, not from the next login.
        if (trigger == InventoryTrigger.Manual)
        {
            RefreshTrackedItems(thenSyncInventory: true, syncTrigger: trigger);
            return;
        }

        if (_trackedItems.IsLoaded)
        {
            _inventorySync.RequestCharacterSync(trigger);
            return;
        }

        _log.Info("Inventory sync deferred: the tracked-items list has not loaded yet.");
        RefreshTrackedItems(thenSyncInventory: true);
    }

    /// <summary>Whether the server takes either kind of report, so the one switch for both is worth asking about.</summary>
    /// <summary>
    /// The server changed what it offers, which is what a deploy looks like. A 409 seen during the deploy
    /// would otherwise keep the reports silent for a day although the server lists them again; the rate
    /// limit's wait is left alone. Runs on the read's thread: both calls only touch locked or simple state.
    /// </summary>
    private void OnFeaturesChanged()
    {
        if (_features.Has(FeatureNames.DropReports))
        {
            _dropUploader.ReopenAfterServerChange();
        }

        if (_features.Has(FeatureNames.WorldReports))
        {
            _worldUploader.ReopenAfterServerChange();
            _worldWanted.LookAgainAfterServerChange();
        }
    }

    /// <summary>
    /// Whether the plugin may talk to the server for the account by itself: the main switch, the acknowledged
    /// notice and a key. Only the job table and the feature list, which need no account, are read without it.
    /// </summary>
    private bool AccountOpen() => _config is { Enabled: true, TosAccepted: true } && _store.HasKey;

    /// <summary>What waits in the teams; nothing while the account is not read.</summary>
    private int TeamsWaiting() => AccountOpen() ? _waiting.Total : 0;

    /// <summary>
    /// Starts a server call off the framework thread, all of it: the first one of a kind prepares a lot before it
    /// waits for the first time, and that was time of the game's frame. The services catch their own failures.
    /// </summary>
    private void InBackground(Func<CancellationToken, Task> call)
    {
        // Taken here: a captured token stays usable after its source is disposed of, the source does not.
        var token = _shutdown.Token;
        _ = Task.Run(() => call(token), token);
    }

    /// <summary>Sends collected drop reports; while the account is closed they wait, kept on this machine.</summary>
    private void SendDrops(bool force)
    {
        if (AccountOpen())
        {
            InBackground(ct => _dropUploader.SendIfDueAsync(force, ct));
        }
    }

    /// <summary>Sends collected spot reports; while the account is closed they wait, kept on this machine.</summary>
    private void SendSpots(bool force)
    {
        if (AccountOpen())
        {
            InBackground(ct => _worldUploader.SendIfDueAsync(force, ct));
        }
    }

    private bool ReportsOffered() => _features.Has(FeatureNames.DropReports) || _features.Has(FeatureNames.WorldReports);

    /// <summary>
    /// Whether drops may be collected now: the setting, the terms, a key, a server that takes them, and no
    /// closed intake or limit holding the sends (a closed intake means keep nothing).
    /// </summary>
    private bool DropsActive() =>
        _config is { Enabled: true, TosAccepted: true, ShareReports: true } && _store.HasKey &&
        _features.Has(FeatureNames.DropReports) && !_dropUploader.IsHolding;

    /// <summary>The setting, the terms, a key and a server that takes spot reports.</summary>
    private bool WorldReportsAllowed() =>
        _config is { Enabled: true, TosAccepted: true, ShareReports: true } && _store.HasKey && _features.Has(FeatureNames.WorldReports);

    /// <summary>Whether spots may be collected now: allowed, and no closed intake or limit holding the sends.</summary>
    private bool WorldActive() => WorldReportsAllowed() && !_worldUploader.IsHolding && !_worldWanted.IntakeClosed;

    /// <summary>
    /// Shows the dialog of 1.3.0 once: after the terms are accepted and a key is connected, on a server that
    /// takes at least one of the two reports, while a character is logged in so the player sees it.
    /// </summary>
    private void AskConsentOnce()
    {
        // Only in a quiet moment: a window that pops up in a duty or a cutscene is closed unseen, and the
        // question would be spent without the player having read it.
        // Not over a reconciliation being answered or about to open either; it waits until that is left.
        if (_config.ReportConsentAsked || _sharingPage.IsShown || _sharingPage.Requested || !CanInterrupt() ||
            _review.IsOpen || _reviewPage.Requested || _reviewOpenRequested ||
            _config is not { Enabled: true, TosAccepted: true } || !_store.HasKey ||
            !(_features.Has(FeatureNames.DropReports) || _features.Has(FeatureNames.WorldReports)))
        {
            return;
        }

        _sharingPage.Request();
    }

    /// <summary>The game version as the report contracts take it: at most 32 characters.</summary>
    private static string ClipVersion(string version) => version.Length <= 32 ? version : version[..32];

    /// <summary>
    /// Whether this server takes the currency sync: <c>currency-sync</c> in its features, or a
    /// <c>currencies</c> list in the tracked items. Either one is a 1.5 server, as the contract says.
    /// </summary>
    private bool CurrencySyncOffered() =>
        _features.Has(FeatureNames.CurrencySync) || _trackedItems.ServerListsCurrencies;

    /// <summary>
    /// Asks the unlock report for an attempt (goals, server 1.5). It runs with the inventory sync and has no
    /// switch of its own, as the contract asks; a change the game reports follows the "when" switches like
    /// the currency sync's look for a change.
    /// </summary>
    /// <param name="trigger">What asked.</param>
    private void RequestUnlockSync(UnlockTrigger trigger)
    {
        // The collection holds the goals' items too; with it on, the goals mode is not used.
        if (_config is not { Enabled: true, TosAccepted: true, SyncInventory: true } || !_store.HasKey ||
            !_features.Has(FeatureNames.Goals) || !CurrentCharacterAllowed() || CollectionActive())
        {
            return;
        }

        if (trigger == UnlockTrigger.Change && !(_config.PushOnLogin || _config.AutoPush || _config.PushOnGearsetChange))
        {
            return;
        }

        _unlockSync.Request(trigger);
    }

    /// <summary>The game reports something learned: a goal's mount, minion, roll or card may be among it.</summary>
    private void OnUnlocked(Lumina.Excel.RowRef rowRef)
    {
        // At a login after a game start this comes thousands of times in one frame, for quests and recipes as well:
        // only the collection's kinds are noted, and the framework's next quiet moment acts on all of them at once.
        if (GameCollectionSource.KindOf(rowRef) is { } kind)
        {
            _unlockBurst.Note(kind, Environment.TickCount64);
        }
    }

    /// <summary>Acts once on everything the game reported as unlocked in one go.</summary>
    private void OnUnlocksSettled(string reported)
    {
        if (CollectionActive())
        {
            // Like the goals mode's change, a send nobody asked for at that moment: only with an automatic switch.
            // Without one, the minute's look sends it all the same; the log says which way it went.
            var automatic = _config.PushOnLogin || _config.AutoPush || _config.PushOnGearsetChange;
            _log.Info($"Unlocks reported by the game: {reported}{(automatic ? "; sending the change" : "; the minute's look sends it")}.");
            if (automatic)
            {
                _collectionSync.Request(CollectionTrigger.Change);
            }

            return;
        }

        if (_trackedItems.Unlocks.Count > 0)
        {
            RequestUnlockSync(UnlockTrigger.Change);
        }
    }

    /// <summary>
    /// Whether achievements and job levels are reported now (server 1.5, <c>achievements</c>). They go with the
    /// gear sync, as the contract asks: no switch of their own, and the sync turned off stops them.
    /// </summary>
    private bool AchievementsActive() =>
        _config is { Enabled: true, TosAccepted: true } && _store.HasKey && _features.Has(FeatureNames.Achievements) && CurrentCharacterAllowed();

    /// <summary>
    /// Asks the achievement report for an attempt. A look or an earned achievement is a send nobody asked for at
    /// that moment, so like the currency look it follows the "when" switches; after a gear sync it always may.
    /// </summary>
    /// <param name="trigger">What asked.</param>
    private void RequestAchievementSync(AchievementTrigger trigger)
    {
        if (!AchievementsActive())
        {
            return;
        }

        if (trigger != AchievementTrigger.AfterGearSync && !(_config.PushOnLogin || _config.AutoPush || _config.PushOnGearsetChange))
        {
            return;
        }

        _achievementSync.Request(trigger);
    }

    /// <summary>The settings' hint: on, and the game's full list has never gone up for the logged-in character.</summary>
    private bool AchievementsNeedWindow() =>
        AchievementsActive() && _currentCidHash is { Length: > 0 } cid && _achievementSync.NeedsWindow(cid);

    /// <summary>
    /// The game's log line "… earned the achievement …" (<see cref="AchievementLogMessageId"/>). Only the
    /// logged-in character's own counts: the same line names party members who earn one. Its first number is
    /// the achievement; the report keeps it with today's day.
    /// </summary>
    private void OnLogMessage(Dalamud.Game.Chat.ILogMessage message)
    {
        try
        {
            if (message.LogMessageId != AchievementLogMessageId || !AchievementsActive())
            {
                return;
            }

            var source = message.SourceEntity;
            var own = source is null ||
                (source.IsPlayer && string.Equals(source.Name.ExtractText(), _playerState.CharacterName, StringComparison.Ordinal) &&
                 source.HomeWorldId == _playerState.HomeWorld.RowId);
            if (!own)
            {
                return;
            }

            var id = message.TryGetIntParameter(0, out var number) && number > 0 ? number : 0;
            _log.Info(id > 0 ? $"Achievement earned: {id}." : "Achievement earned (the log line named no id).");
            _achievementSync.NoteEarned(id);
            RequestAchievementSync(AchievementTrigger.Earned);
        }
        catch (Exception ex)
        {
            _log.Error($"Reading the achievement log line failed: {ex.GetType().Name}.");
        }
    }

    /// <summary>Whether the server takes the collection: the goals and <c>unlock-collection</c>.</summary>
    private bool CollectionOffered() => _features.Has(FeatureNames.Goals) && _features.Has(FeatureNames.UnlockCollection);

    /// <summary>The goals view (server 1.5, <c>goals-progress</c>): connected, the terms accepted, and the server reads goals for a key.</summary>
    private bool GoalsOffered() =>
        _config is { Enabled: true, TosAccepted: true } && _store.HasKey && _features.Has(FeatureNames.GoalsProgress);

    /// <summary>Adding and removing a goal from the game (<c>goals-from-plugin</c>), on top of reading them.</summary>
    private bool GoalsWriteOffered() => GoalsOffered() && _features.Has(FeatureNames.GoalsFromPlugin);

    /// <summary>The language the goals are read in: the plugin's own.</summary>
    private string GoalsLanguage() => _localizer.Language == Localizer.German ? Localizer.German : Localizer.English;

    /// <summary>Whether the collection is reported now: its own consent, the terms, a key, a server that takes it.</summary>
    private bool CollectionActive() =>
        _config is { Enabled: true, TosAccepted: true, ReportCollection: true } && _store.HasKey && CollectionOffered() && CurrentCharacterAllowed();

    /// <summary>
    /// Asks the currency sync for an attempt, gated like the other transfers plus its own switch.
    /// </summary>
    /// <param name="trigger">What asked.</param>
    /// <remarks>
    /// A look for a change is a send nobody asked for at that moment, so it follows the "when" switches like
    /// the inventory does at login: with every automatic switch off, the counts go up only after a sync the
    /// player started.
    /// </remarks>
    private void RequestCurrencySync(CurrencyTrigger trigger)
    {
        if (!_config.Enabled || !_config.TosAccepted || !_config.SyncCurrencies || !_store.HasKey ||
            !CurrencySyncOffered() || !CurrentCharacterAllowed())
        {
            return;
        }

        if (trigger == CurrencyTrigger.Change &&
            !(_config.PushOnLogin || _config.AutoPush || _config.PushOnGearsetChange))
        {
            return;
        }

        _currencySync.Request(trigger);
    }

    /// <summary>
    /// Pushes the capped-tomestone balance to <c>PUT /me/tome-balance</c> for the web purchase advisor.
    /// Background, gated on a connected + allowed character whose server id is known; a missing scope or
    /// unknown id just no-ops (the advisor still works with a hand-typed number). Idempotent — a value
    /// equal to the stored one is harmless — and never adds a poll (it piggy-backs the inventory sync).
    /// </summary>
    /// <param name="trigger">What triggered it (for the log line).</param>
    private void PushTomeBalance(string trigger)
    {
        if (!_config.Enabled || !_config.TosAccepted || !_store.HasKey || !CurrentCharacterAllowed())
        {
            return;
        }

        // The currencies switch covers this count too: off means no tomestone count leaves. On a
        // 1.5 server the currency sync carries the capped tomestone and sets the balance itself, so this call
        // is not made there at all.
        if (!_config.SyncCurrencies || CurrencySyncOffered())
        {
            return;
        }

        var key = _store.ApiKey;
        if (string.IsNullOrEmpty(key))
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                var (balance, cidHash) = await _framework.RunOnFrameworkThread(() => _weeklySource.ReadTomeBalance()).ConfigureAwait(false);
                if (balance is null || string.IsNullOrEmpty(cidHash) ||
                    !_characterDirectory.TryGet(cidHash, out var characterId) || !long.TryParse(characterId, out var id))
                {
                    return; // no balance, or the character's server id is not known yet
                }

                // Unchanged since the last accepted push: nothing to tell the server, and nothing worth
                // a log line. Only a real change is news.
                lock (_tomeGate)
                {
                    if (_lastTomeBalance.TryGetValue(id, out var sent) && sent == balance.Value)
                    {
                        return;
                    }
                }

                var result = await _api.PutTomeBalanceAsync(key, id, balance.Value, CancellationToken.None).ConfigureAwait(false);
                lock (_tomeGate)
                {
                    // Remember only what the server took. A failed push must be retried, not forgotten.
                    if (result.IsSuccess)
                    {
                        _lastTomeBalance[id] = balance.Value;
                    }
                    else
                    {
                        _lastTomeBalance.Remove(id);
                    }
                }

                _log.Info(result.IsSuccess
                    ? $"Tome balance pushed: {balance} ({trigger})."
                    : $"Tome balance push: {result.Error?.Kind} ({trigger}).");
            }
            catch (Exception ex)
            {
                _log.Error($"Tome balance push failed: {ex.GetType().Name}.");
            }
        });
    }

    /// <summary>Triggers a manual weekly-checklist sync, gated like the gear push.</summary>
    private void RequestWeeklySync()
    {
        if (!_config.Enabled || !_config.TosAccepted || !_config.SyncWeekly)
        {
            OpenConfig();
            Chat(_localizer.Get(LocKeys.EnablePushMasterHint));
            return;
        }

        if (!_store.HasKey)
        {
            OpenConfig();
            Chat(_localizer.Get(LocKeys.PushNotConnected));
            return;
        }

        RecordCurrentCharacter();
        if (!CurrentCharacterAllowed())
        {
            Chat(_localizer.Get(LocKeys.CharacterDisabled));
            return;
        }

        Chat(_localizer.Get(LocKeys.WeeklyStarted));
        _announceWeekly = true;
        _weeklySync.RequestSync(WeeklyTrigger.Manual);

        // The manual sync reads the current state immediately (tomes/custom/unreal/wondrous), but the
        // Savage and normal/alliance fields live only in the finders — kick off both hidden refreshes
        // too so a button press picks them up as well (their completion fires a follow-up diff-sync).
        _hiddenRefreshDueTicks = Environment.TickCount64;
        _contentsRefreshDueTicks = Environment.TickCount64;
    }

    private void OnLogin()
    {
        // Each login starts a fresh diagnostics log for the new game session.
        _logBuffer.Clear();

        // A session boundary is the one place worth re-sending an unchanged balance: it costs one write
        // and covers the case where the server lost it while nothing here changed.
        lock (_tomeGate)
        {
            _lastTomeBalance.Clear();
        }

        _currencySync.StartSession();
        _unlockSync.StartSession();
        _collectionSync.StartSession();
        _achievementSync.StartSession();
        _inventorySource.StartSession();
        _log.Info("New game session (logged in).");

        RecordCurrentCharacter();
        if (_config is { Enabled: true, TosAccepted: true, PushOnLogin: true } && _store.HasKey && CurrentCharacterAllowed())
        {
            _sync.RequestPush(PushTrigger.Login);
        }

        // A new session means no retainer is open and the character may differ — reset the
        // retainer-scan dedup so the next visited retainer is re-scanned.
        _lastRetainerScope = null;

        // And the questions belong to a character, so a new one gets its own read.
        _reviewNeverRead = true;
        _nextReviewReadTicks = 0;

        // Learn which consumables to also report (materials/tokens for the active tier), so a later
        // inventory sync uploads their counts and "have / need" can be answered server-side.
        RefreshTrackedItems();

        // Upload owned items once per session start so the web app reflects this character on login.
        //
        // Two switches, and both have to be on. The settings read as "what may be sent" above "when it is
        // sent", and the wording follows that: "also send what you own" is an addition to the transfers
        // already happening, not a schedule of its own. It was one all the same, so somebody who had
        // turned every timing switch off to send only by hand still had their inventory go out at login
        // and their checklist with it, with nothing on the page saying so.
        if (_config is { Enabled: true, TosAccepted: true, SyncInventory: true, PushOnLogin: true } &&
            _store.HasKey && CurrentCharacterAllowed())
        {
            RequestCharacterInventorySync(InventoryTrigger.Login);
        }

        // Sync the weekly checklist on login. If this character's server id isn't known yet, the sync
        // reports NotResolved and retries after the gear push records it (see OnPushCompleted).
        if (_config is { Enabled: true, TosAccepted: true, SyncWeekly: true, PushOnLogin: true } &&
            _store.HasKey && CurrentCharacterAllowed())
        {
            _weeklySync.RequestSync(WeeklyTrigger.Login);

            // Also fetch the Savage floor state via the invisible Raid-Finder refresh, once the
            // session has settled (the tick performs it when the character is out of combat/duty), then
            // the normal/alliance state via the invisible Duty-Finder refresh (staggered after it).
            _hiddenRefreshDueTicks = Environment.TickCount64 + 10_000;
            _contentsRefreshDueTicks = Environment.TickCount64 + 12_000;
        }

        // Poll the Teams companion once the session settles (soon after login).
        if (_config is { Enabled: true, TosAccepted: true, SyncTeams: true } && _store.HasKey)
        {
            _nextTeamsPollTicks = Environment.TickCount64 + 8_000;
        }

        // Auto-load BiS for the new session so the window/overlay have current data without a manual
        // refresh. The framework tick performs it once the character is fully loaded and gear-readable.
        if (_store.HasKey)
        {
            _bisLoadPending = true;
            _nextBisRefreshTicks = 0;
        }
    }

    /// <summary>
    /// Framework-tick driver for: recording the current character, the throttled auto-push, and
    /// debounced gearset-change detection. All cadence/limits are enforced by the sync service
    /// (R23, P11); this only *requests* pushes. Runs on the framework thread, so game reads here
    /// (the cheap signature) are safe (P1).
    /// </summary>
    private void OnFrameworkUpdate(IFramework framework)
    {
        var now = Environment.TickCount64;

        // First frame in the world after an install/update: show what changed, exactly once.
        if (_whatsNewPending && _clientState.IsLoggedIn)
        {
            _whatsNewPending = false;

            // One window, one page: the first start would replace the notes before anybody saw them.
            _firstStartPending = false;
            _mainWindow.OpenOn(MainPage.WhatsNew);
        }

        // The first start (2.0): not connected, the main window comes up by itself once per session, in a
        // quiet moment, with only what works without a key; connecting is the first thing on it.
        if (_firstStartPending && _clientState.IsLoggedIn && CanInterrupt())
        {
            _firstStartPending = false;
            if (!_store.HasKey)
            {
                _mainWindow.OpenOn(MainPage.Settings);
            }
        }

        // A reconciliation row nobody has seen yet, and a moment where a window may appear.
        // Not over the one-time question about sharing: it would be gone unread.
        if (_reviewOpenRequested && CanInterrupt() && !_sharingPage.AsksOnce)
        {
            _reviewOpenRequested = false;
            _reviewPage.Request();
        }

        // Outcomes of team writes, and forgetting the teams' names once their key is gone, whichever page is shown.
        _teamsPage.Tick();

        // Hidden-refresh drivers (no-op while idle): the Raid-Finder (Savage) and Duty-Finder
        // (normal/alliance) background reads.
        _weeklySource.PumpHiddenRefresh();
        _weeklySource.PumpContentsFinderRefresh();

        if (_unlockBurst.Take(now) is { } unlocked)
        {
            OnUnlocksSettled(unlocked);
        }

        if (now >= _nextDtrUpdateTicks)
        {
            _nextDtrUpdateTicks = now + 5_000;
            UpdateDtr();
        }

        // The features list is short-lived on purpose (a server gains features while the plugin runs); this
        // only asks the server when the held list has gone stale or the address changed.
        if (now >= _nextFeaturesTicks)
        {
            _nextFeaturesTicks = now + 60_000;
            InBackground(ct => _features.RefreshIfStaleAsync(ct));
        }

        // What waits in the teams, for the count on the Teams entry. The counter reads once a minute, as the site
        // asks, and sooner after an answer; looking every second lets that answer show at once.
        if (now >= _nextWaitingTicks)
        {
            _nextWaitingTicks = now + 1_000;
            if (_config.SyncTeams && AccountOpen() && _features.Has(FeatureNames.TeamAvailability))
            {
                InBackground(ct => _waiting.RefreshIfDueAsync(ct));
            }
            else
            {
                _waiting.Clear();
            }
        }

        // The currency sync's look for a change: the purse is read and compared with what the server last
        // took, so the network is only used for a real change, at most once every five minutes.
        if (now >= _nextCurrencyTicks)
        {
            _nextCurrencyTicks = now + 60_000;
            RequestCurrencySync(CurrencyTrigger.Change);

            // The achievements' look: a new day, the list just loaded, a level-up or one earned; the service
            // reports only when one of these is there, at most once every five minutes.
            RequestAchievementSync(AchievementTrigger.Look);

            // Drop reports: sent every few minutes while on; turning the setting off drops what was kept.
            if (_config.ShareReports)
            {
                if (DropsActive() || _dropUploader.PendingCount > 0)
                {
                    SendDrops(force: false);
                }
            }
            else
            {
                _dropUploader.Clear();
            }

            // Spot reports: the wanted list at most once a day while on; off forgets the list and the spots.
            if (_config.ShareReports)
            {
                if (WorldReportsAllowed())
                {
                    InBackground(ct => _worldWanted.RefreshIfDueAsync(ct));
                }

                if (WorldActive() || _worldUploader.PendingCount > 0)
                {
                    SendSpots(force: false);
                }
            }
            else if (_worldWanted.Current is not null || _worldWanted.IntakeClosed || _worldUploader.PendingCount > 0)
            {
                _worldUploader.Clear();
                _worldWanted.Forget();
                _worldSpotter.SetWanted(null);
                _config.WorldWanted = null;
                _config.WorldWantedReadUtc = null;
                Save();
            }

            AskConsentOnce();

            // The collection: its once-a-session look while on. Turned off, only this machine forgets its records
            // (so turning it on again starts with a first sync); what was reported stays on the server.
            if (CollectionActive())
            {
                _collectionSync.Request(CollectionTrigger.Check);
            }
            else
            {
                if (!_config.ReportCollection && _config.CollectionRecords.Count > 0)
                {
                    _collectionSync.ForgetLocalState();
                }

                // The goals mode looks every minute too: the game does not report what was learned (seen in the game
                // on 2026-11-28), and the service sends only a result other than the one the server last took.
                if (_trackedItems.Unlocks.Count > 0)
                {
                    RequestUnlockSync(UnlockTrigger.Change);
                }
            }

            // The tracked list belongs to the account behind the key (its goals): another key reads it again.
            if (_trackedKey is not null && _store.HasKey && !string.Equals(_trackedKey, _store.ApiKey, StringComparison.Ordinal))
            {
                _trackedKey = null;
                RefreshTrackedItems();

                // A new pairing: every character gets a first full sync of its collection again.
                _collectionSync.ForgetLocalState();

                // And reports every achievement again, as the contract asks after pairing.
                _achievementSync.ForgetLocalState();

                // The goals are the account's too.
                _goalsService.Forget();
            }

            // The context menu and the tooltip decide from the goals last read, never per right-click or hover: keep
            // them read for the logged-in character. Only a reason to read (none yet, a sync, another character) asks.
            if (GoalsOffered() && _currentCidHash is { Length: > 0 } goalsCid
                && _goalsService.NeedsRead(GoalsLanguage(), goalsCid) && !_goalsService.Loading)
            {
                var goalsLanguage = GoalsLanguage();
                InBackground(ct => _goalsService.RefreshAsync(goalsLanguage, goalsCid, ct));
            }
        }

        // Self-throttled to once a second, and a no-op outside a watched duty.
        _dropWatcher.Tick();

        // Self-throttled to every two seconds, and a no-op while the spot reports are off.
        _worldWatcher.Tick();

        if (now >= _nextCharRecordTicks)
        {
            _nextCharRecordTicks = now + 30_000;
            RecordCurrentCharacter();
        }

        // Teams companion polls the calendar + notifications on an account level (independent of the
        // per-character push opt-in). The service itself throttles to ≥ 5 min and backs off on errors.
        if (_config is { Enabled: true, TosAccepted: true, SyncTeams: true } && _store.HasKey && now >= _nextTeamsPollTicks)
        {
            _nextTeamsPollTicks = now + 300_000;
            _teamsService.RequestPoll();
        }

        if (_config is not { Enabled: true, TosAccepted: true } || !_store.HasKey || !CurrentCharacterAllowed())
        {
            return;
        }

        if (_config.AutoPush && now >= _nextAutoPushCheckTicks)
        {
            _nextAutoPushCheckTicks = now + 60_000;
            _sync.RequestPush(PushTrigger.Auto);
        }

        // Keep the BiS cache warm (reads are cheap: 120/min) for the hover overlay, the open window,
        // or a pending login auto-load.
        var wantBis = _config.ShowBisTooltip || _bisPage.IsShown || _bisLoadPending;
        if (wantBis && now >= _nextBisRefreshTicks && _bisService.IsStale(TimeSpan.FromMinutes(5)))
        {
            _nextBisRefreshTicks = now + 60_000;
            _bisLoadPending = false;
            _ = Task.Run(() => _bisService.RefreshAsync(CancellationToken.None));
        }

        // Find out once whether the server is waiting for an answer about a gearset.
        //
        // This was read only after a push that reported something, so a session that pushed nothing never
        // learned there was a question at all: the menu entry that opens the window is drawn from this
        // state, so with nothing read there was no entry, and the only way to reach a waiting question was
        // to push and hope the push mentioned it. Reloading the plugin put it back into that state every
        // time. It is a read like the BiS fetch above and is treated like one, gated on having a key
        // rather than on any transfer switch: those say when to send, and this sends nothing.
        if (_reviewNeverRead &&
            _config is { Enabled: true, TosAccepted: true } &&
            _store.HasKey &&
            _currentCidHash is { Length: > 0 } reviewCid &&
            now >= _nextReviewReadTicks)
        {
            _reviewNeverRead = false;
            _nextReviewReadTicks = now + 60_000;
            _ = Task.Run(() => _review.RefreshAsync(reviewCid, CancellationToken.None));
        }

        if (_config.SyncInventory)
        {
            // Periodic character-scope refresh so sold/looted items reconcile. The service throttles
            // (≥ 15 min) and skips unchanged scans, so this is cheap and never spams the upload budget.
            // Behind the automatic-transfer switch, which is what that switch says: this loop ran whatever
            // it was set to, so turning automatic transfers off silenced the gear and nothing else.
            if (_config.AutoPush && now >= _nextInventoryAutoTicks)
            {
                _nextInventoryAutoTicks = now + 300_000;
                RequestCharacterInventorySync(InventoryTrigger.Auto);
            }

            if (_config.SyncRetainers)
            {
                DetectOpenRetainer(now);
            }

            DetectStorageClosed(now);

            if (_goalsChangedPending)
            {
                _goalsChangedPending = false;
                RefreshTrackedItems(thenSyncInventory: true, syncTrigger: InventoryTrigger.Shop);
            }
        }

        if (_config.SyncWeekly && _config.AutoPush && now >= _nextWeeklyAutoTicks)
        {
            // Hourly is ample: the service GETs the server state and sends only changed fields, so an
            // unchanged week costs one read and no write. Refresh the Savage state first (invisible
            // Raid-Finder request); its completion triggers a follow-up diff-sync with fresh floors.
            _nextWeeklyAutoTicks = now + 3_600_000;
            _hiddenRefreshDueTicks = now;
            _contentsRefreshDueTicks = now;
            _weeklySync.RequestSync(WeeklyTrigger.Auto);
        }

        // Run a due hidden Savage refresh once the character is in a safe state (never in combat,
        // in a duty, between areas or in a cutscene); retries every 5s until it can run.
        if (_config.SyncWeekly && _hiddenRefreshDueTicks != 0 && now >= _hiddenRefreshDueTicks && now >= _nextHiddenRefreshTryTicks)
        {
            _nextHiddenRefreshTryTicks = now + 5_000;
            if (CanHiddenRefresh())
            {
                _hiddenRefreshDueTicks = 0;
                _weeklySource.BeginHiddenRefresh();
            }
        }

        // Same for the normal/alliance Duty-Finder refresh; the IsHiddenBusy guard sequences it after
        // the Savage refresh so the two never drive a window at once.
        if (_config.SyncWeekly && _contentsRefreshDueTicks != 0 && now >= _contentsRefreshDueTicks && now >= _nextContentsRefreshTryTicks)
        {
            _nextContentsRefreshTryTicks = now + 5_000;
            if (CanHiddenRefresh() && !_weeklySource.IsHiddenBusy)
            {
                _contentsRefreshDueTicks = 0;
                _weeklySource.BeginContentsFinderRefresh();
            }
        }

        // Opportunistic Savage read: the per-floor weekly-loot state is only in memory while the Raid
        // Finder is open, so sync once each time it opens (edge-triggered; diff-based, so it only
        // writes when a floor actually changed).
        if (_config.SyncWeekly && now >= _nextRaidFinderCheckTicks)
        {
            _nextRaidFinderCheckTicks = now + 2_000;
            var raidFinderOpen = _weeklySource.IsSavageReadable;
            if (raidFinderOpen && !_raidFinderWasOpen)
            {
                _weeklySync.RequestSync(WeeklyTrigger.RaidFinder);
            }

            _raidFinderWasOpen = raidFinderOpen;

            // Same idea for normal/alliance raids: the Duty Finder only exposes the weekly-reward count
            // for the selected duty, so sync each time the user selects a different done normal/alliance
            // raid (diff-based; a stale/unchanged selection or a closed finder writes nothing).
            var dutyId = _weeklySource.SelectedDoneRaidDutyId;
            if (dutyId != 0 && dutyId != _lastContentsFinderDutyId)
            {
                _weeklySync.RequestSync(WeeklyTrigger.RaidFinder);
            }

            _lastContentsFinderDutyId = dutyId;
        }

        if (_config.PushOnGearsetChange)
        {
            DetectGearsetChange(now);
        }
    }

    /// <summary>
    /// Sends the inventory once the glamour dresser or the armoire closes. Like a retainer's bags, both read as
    /// empty until the player has opened them at an inn, so the visit is the moment their contents can go up,
    /// and closing is the moment that catches whatever was moved in or out. Behind the inventory switch only,
    /// not the timing switches, as for the retainers: there is no other moment to read them.
    /// </summary>
    /// <param name="now">The framework tick count.</param>
    private void DetectStorageClosed(long now)
    {
        if (now < _nextStorageCheckTicks)
        {
            return;
        }

        _nextStorageCheckTicks = now + 1_000;
        var dresser = AddonVisible("MiragePrismPrismBox");
        var armoire = AddonVisible("CabinetWithdraw") || AddonVisible("Cabinet");

        // An open window is proof the player looked inside, so an empty one may now be sent as empty.
        if (dresser)
        {
            _inventorySource.NoteDresserOpened();
        }

        if (armoire)
        {
            _inventorySource.NoteArmoireOpened();
        }

        // Each window on its own, so closing one while the other is still open counts as well, and the log
        // names which one it was.
        var closed = new List<string>(2);
        if (_dresserOpen && !dresser)
        {
            closed.Add("glamour dresser");
        }

        if (_armoireOpen && !armoire)
        {
            closed.Add("armoire");
        }

        _dresserOpen = dresser;
        _armoireOpen = armoire;

        _openShop = DetectShopClosed(now, _openShop);
        if (closed.Count > 0)
        {
            _log.Info($"{string.Join(" and ", closed)} closed: syncing the inventory.");
            RequestCharacterInventorySync(InventoryTrigger.Storage);
        }
    }

    /// <summary>
    /// A shop or an exchange closed: what was bought, traded or handed in changed the bags and the purse, and a
    /// goal's progress counts both. Both syncs send only what changed, so a look into a shop costs nothing.
    /// Several shops in a row make one sync: the next at most a minute later.
    /// </summary>
    /// <returns>The shop window open now, or <see langword="null"/>.</returns>
    private string? DetectShopClosed(long now, string? wasOpen)
    {
        var shop = ShopWindows.FirstOrDefault(AddonVisible);
        if (shop is not null)
        {
            return shop;
        }

        if (wasOpen is not null)
        {
            _shopSyncPending = true;
            _shopClosedName = wasOpen;
        }

        if (_shopSyncPending && now >= _nextShopSyncTicks)
        {
            _shopSyncPending = false;
            _nextShopSyncTicks = now + 60_000;
            _log.Info($"shop ({_shopClosedName}) closed: syncing the inventory and the currencies.");
            RequestCharacterInventorySync(InventoryTrigger.Shop);
            RequestCurrencySync(CurrencyTrigger.AfterInventorySync);
        }

        return null;
    }

    /// <summary>
    /// The game's shop and exchange windows: gil shops, currency and item exchanges (tomestones, MGP, totems,
    /// scrips, seals), the Grand Company, collectables, the marketboard and NPC hand-ins.
    /// </summary>
    private static readonly string[] ShopWindows =
    [
        "Shop", "ShopExchangeCurrency", "ShopExchangeItem", "ShopExchangeCoin", "InclusionShop", "FreeShop",
        "GrandCompanyExchange", "SkyIslandExchange", "CollectablesShop", "TripleTriadCoinExchange", "ItemSearch",
        "Request",
    ];

    private bool AddonVisible(string name)
    {
        var addon = _gameGui.GetAddonByName(name, 1);
        return !addon.IsNull && addon.IsVisible;
    }

    /// <summary>
    /// Polls (cheaply, on the framework thread) for an open retainer whose bag is loaded and uploads
    /// its <c>retainer:&lt;id&gt;</c> scope once per visit; resets when the retainer is closed so the
    /// next visit re-scans (and reconciles anything sold there).
    /// </summary>
    /// <remarks>
    /// The visit is told by the bell, not by what reads: the game keeps the last retainer's bags and id after
    /// the player left it, so reading alone never saw the visit end, and opening the same retainer again sent
    /// nothing. Away from the bell, or back at its list between two retainers, nothing is read and the next
    /// retainer chosen is a new visit.
    /// </remarks>
    private void DetectOpenRetainer(long now)
    {
        if (now < _nextRetainerCheckTicks)
        {
            return;
        }

        _nextRetainerCheckTicks = now + 2_000;

        if (!_condition[ConditionFlag.OccupiedSummoningBell] || AddonVisible("RetainerList"))
        {
            _lastRetainerScope = null;
            return;
        }

        var data = _inventorySource.TryReadActiveRetainer();
        if (data is null || data.Scopes.Count == 0)
        {
            _lastRetainerScope = null; // no retainer open — allow the next visit to re-scan
            return;
        }

        var scope = data.Scopes[0];
        if (scope == _lastRetainerScope)
        {
            return; // already uploaded this retainer for the current visit
        }

        // The retainer scope is replaced wholesale too, so uploading before the tracked-items list is
        // in would delete whatever materials that retainer is holding for us.
        if (!_trackedItems.IsLoaded)
        {
            _log.Info("Retainer sync deferred: the tracked-items list has not loaded yet.");
            RefreshTrackedItems();
            return;
        }

        _lastRetainerScope = scope;
        _inventorySync.RequestScopeSync(data);
    }

    private void DetectGearsetChange(long now)
    {
        if (now >= _nextSignatureCheckTicks)
        {
            _nextSignatureCheckTicks = now + 2_000;
            var sig = _gearSource.ComputeSignatures();
            if (sig.StoredGearsets != 0) // 0 = not readable (e.g. not logged in)
            {
                if (!_signaturesInitialized)
                {
                    _signaturesInitialized = true; // first observation, set the baseline only
                }
                else
                {
                    var storedChanged = sig.StoredGearsets != _lastStoredSig;
                    var indexChanged = sig.CurrentGearset != _lastGearsetIndex;
                    var itemsChanged = sig.EquippedItems != _lastEquippedItemsSig;
                    var materiaChanged = sig.EquippedMateria != _lastEquippedMateriaSig;

                    // Push when a gearset is saved, or when materia is socketed on the worn gear
                    // (materia changed, items unchanged, same gearset). Swapping a piece (items
                    // changed — possibly temporary) or merely switching gearsets is ignored.
                    if (storedChanged || (materiaChanged && !itemsChanged && !indexChanged))
                    {
                        _pendingChange = true;
                        _changeDebounceUntilTicks = now + 5_000; // coalesce rapid edits
                    }
                }

                _lastStoredSig = sig.StoredGearsets;
                _lastEquippedItemsSig = sig.EquippedItems;
                _lastEquippedMateriaSig = sig.EquippedMateria;
                _lastGearsetIndex = sig.CurrentGearset;
            }
        }

        if (_pendingChange && now >= _changeDebounceUntilTicks)
        {
            _pendingChange = false;
            _sync.RequestPush(PushTrigger.GearsetChange);
        }
    }

    private void RecordCurrentCharacter()
    {
        if (!_playerState.IsLoaded || _playerState.ContentId == 0)
        {
            return;
        }

        var hash = CidHash.Compute(_playerState.ContentId);

        // Remembered on the framework thread so background reads can resolve the character without
        // touching game state (the id itself comes from a thread-safe dictionary lookup).
        _currentCidHash = hash;

        var world = _playerState.HomeWorld.ValueNullable?.Name.ExtractText() ?? string.Empty;
        if (_config.RecordCharacter(hash, _playerState.CharacterName, world))
        {
            Save();
        }
    }

    private bool CurrentCharacterAllowed()
    {
        if (!_playerState.IsLoaded || _playerState.ContentId == 0)
        {
            return true; // can't determine; the push path reports "not logged in"
        }

        return _config.IsCharacterEnabled(CidHash.Compute(_playerState.ContentId));
    }

    private void OnPushCompleted(PushReport report)
    {
        UpdateDtr();

        if (report.Outcome == PushOutcome.Sent)
        {
            // A gear sync went through, which is also what a currency 404 waits for.
            RequestCurrencySync(CurrencyTrigger.AfterGearSync);
            RequestUnlockSync(UnlockTrigger.AfterGearSync);
            RequestAchievementSync(AchievementTrigger.AfterGearSync);
            if (CollectionActive())
            {
                _collectionSync.Request(CollectionTrigger.AfterGearSync);
            }

            // A gearset counts toward a relic, so the relic view reads again when it is next drawn.
            _relicService.Invalidate();
            _goalsService.Invalidate();

            // The push just said what is open. Where that disagrees with what the review service is
            // holding, the service is holding a state that is over, and the badge in the menu is drawn
            // from it.
            _review.NoteFromPush(_sync.LastReview);

            if (_sync.LastReview is { NeedsAttention: true })
            {
                AnnounceReviewIfNew();
            }
        }

        if (report.Outcome == PushOutcome.Sent)
        {
            // The advisor ranks against the gear the server has on file, which just changed — drop the
            // cached advice so a job switch does not keep showing the previous set's next step.
            _advisorService.InvalidateOptions();

            // The same sentence applies to the BiS targets and used to be missing here. That cache is
            // keyed on the live position, and a push is exactly the moment the positions may have moved:
            // reorder three sets and the tooltip goes on answering from the old order until somebody
            // happens to open the gear window. Cleared first so a stale key cannot answer at all, then
            // refetched so it is right again without anybody having to visit a window.
            _bisService.Invalidate();
            _ = Task.Run(() => _bisService.RefreshAsync(CancellationToken.None));

            // And the questions themselves, which is the one thing here that was never refreshed. A push
            // is exactly the moment they change: a gearset deleted in game parks a row, a new one raises a
            // question, and an open window went on showing the reading from before the push with no sign
            // that it was stale. Automatic pushes are held back while the window is open (see
            // PauseAutomatic), so this is a manual push somebody asked for, and they are entitled to see
            // what it did. Only while the window is open: with it closed the badge is already fed from the
            // summary the push answered with, and a second request would buy nothing.
            if (_review.IsOpen && _currentCidHash is { Length: > 0 } reviewCid)
            {
                _ = Task.Run(() => _review.RefreshAsync(reviewCid, CancellationToken.None));
            }

            // A successful push just recorded this character's server id — sync the weekly checklist
            // now (covers a first-time character whose id was not yet known at login).
            if (_config is { Enabled: true, TosAccepted: true, SyncWeekly: true } && _store.HasKey)
            {
                _weeklySync.RequestSync(WeeklyTrigger.GearPush);
            }
        }

        var message = PushReportFormatter.Describe(report, _localizer);
        if (message is null)
        {
            return; // quiet "skipped" outcomes
        }

        // Same rule as the other syncs: an automatic push (login, gearset change, timer) reports to the
        // log, not to the chat. On failure, append the target server host so a base-URL mismatch (e.g.
        // an old key sent to the wrong server) is immediately obvious. The host is not a secret (R22).
        var failed = report.Outcome == PushOutcome.Failed;
        var announce = failed || _announcePush;
        _announcePush = false;
        if (!announce)
        {
            // The log stays English (R5): the localized message is only for the chat; the details are logged by the sync.
            _log.Info($"Gear push (background): {report.Outcome}.");
            return;
        }

        Chat(failed ? $"{message} ({ServerHost()})" : message);
        if (_config.UseToasts)
        {
            _toastGui.ShowNormal(message);
        }
    }

    /// <summary>Reports inventory upload outcomes to chat/toast; stays quiet for skipped/no-op runs.</summary>
    private void OnInventoryCompleted(InventoryReport report)
    {
        // New items reached the server, so the cached owned counts are stale — drop them. The advisor's
        // ranking is computed from those same holdings, so it has to go with them; the stored plans are
        // untouched, since they are choices rather than derived state.
        if (report.Outcome == InventoryOutcome.Sent)
        {
            _holdingsService.Invalidate();
            _advisorService.InvalidateOptions();
            _relicService.Invalidate();
            _goalsService.Invalidate();
            RequestCurrencySync(CurrencyTrigger.AfterInventorySync);
            RequestUnlockSync(UnlockTrigger.AfterInventorySync);
        }

        // Piggy-back the capped-tomestone balance on the inventory sync (we just read the game anyway),
        // so the web purchase advisor stays current without the player retyping it.
        PushTomeBalance("inventory");

        var message = InventoryMessage(report);
        if (message is null)
        {
            return;
        }

        var failed = report.Outcome == InventoryOutcome.Failed;
        var announce = failed || _announceInventory;
        _announceInventory = false;
        if (!announce)
        {
            _log.Info($"Inventory sync (background): {report.Outcome}.");
            return;
        }

        Chat(failed ? $"{message} ({ServerHost()})" : message);
        if (_config.UseToasts)
        {
            _toastGui.ShowNormal(message);
        }
    }

    /// <summary>Maps an inventory report to a user message, or <see langword="null"/> to stay quiet.</summary>
    private string? InventoryMessage(InventoryReport report) => report.Outcome switch
    {
        InventoryOutcome.Sent => _localizer.Get(report.ItemCount == 1 ? LocKeys.InventorySuccessOne : LocKeys.InventorySuccess, report.ItemCount ?? 0),
        InventoryOutcome.Failed => InventoryErrorMessage(report.ErrorKind),
        _ => null, // skipped/unchanged/throttled/backoff/not-connected/not-logged-in: no noise
    };

    private string InventoryErrorMessage(ApiErrorKind? kind) => kind switch
    {
        ApiErrorKind.Unauthorized => _localizer.Get(LocKeys.Error401),
        ApiErrorKind.Forbidden => _localizer.Get(LocKeys.Error403Inventory),
        ApiErrorKind.Conflict => _localizer.Get(LocKeys.Error409),
        ApiErrorKind.Validation => _localizer.Get(LocKeys.Error422),
        ApiErrorKind.BadRequest => _localizer.Get(LocKeys.Error400),
        ApiErrorKind.RateLimited => _localizer.Get(LocKeys.Error429),
        ApiErrorKind.Network => _localizer.Get(LocKeys.ErrorNetwork),
        _ => _localizer.Get(LocKeys.ErrorUnexpected),
    };


    /// <summary>
    /// A push reported something waiting. Reads the reconciliation state once and opens the window if it
    /// holds a row this player has never been shown. Runs at most one read per push that reports
    /// anything, and none at all when a push reports nothing.
    /// </summary>
    private void AnnounceReviewIfNew()
    {
        if (_reviewAnnounceRunning || _review.IsOpen || _reviewPage.Requested || string.IsNullOrEmpty(_currentCidHash))
        {
            return;
        }

        _reviewAnnounceRunning = true;
        _ = Task.Run(async () =>
        {
            try
            {
                if (await _review.RefreshAsync(_currentCidHash!, _shutdown.Token).ConfigureAwait(false) != ReviewOutcome.Ok ||
                    _review.Current is not { } state)
                {
                    return;
                }

                var seen = new HashSet<string>(_config.SeenReviewRows, StringComparer.Ordinal);
                var fresh = ReviewRules.Unannounced(state, seen);
                if (fresh.Count == 0)
                {
                    return;
                }

                // Remembered before the window opens, not after: whether the player reads it is their
                // business, and a second announcement for the same row is the thing being avoided.
                _config.SeenReviewRows.AddRange(fresh);
                Save();
                _reviewOpenRequested = true;
                _log.Info($"Reconciliation: {fresh.Count} row(s) nobody has seen yet.");
            }
            catch (OperationCanceledException)
            {
                // Reload during the read. Nothing to say.
            }
            catch (Exception ex)
            {
                _log.Error($"Reconciliation announcement failed: {ex.GetType().Name}.");
            }
            finally
            {
                _reviewAnnounceRunning = false;
            }
        });
    }

    /// <summary>
    /// Whether a window may open itself right now. The same quiet-moment test the hidden refresh uses,
    /// because the cost of getting it wrong is the same: something appearing over a pull is what people
    /// uninstall a plugin for, and it would discredit the one feature whose whole point is being trusted.
    /// </summary>
    private bool CanInterrupt() =>
        _clientState.IsLoggedIn
        && !_condition[ConditionFlag.InCombat]
        && !_condition[ConditionFlag.BoundByDuty]
        && !_condition[ConditionFlag.BetweenAreas]
        && !_condition[ConditionFlag.OccupiedInCutSceneEvent]
        && !_condition[ConditionFlag.WatchingCutscene];
    /// <summary>Whether the invisible Savage refresh may run right now (safe, idle game state).</summary>
    private bool CanHiddenRefresh() =>
        _store.HasKey
        && CurrentCharacterAllowed()
        && !_condition[ConditionFlag.InCombat]
        && !_condition[ConditionFlag.BoundByDuty]
        && !_condition[ConditionFlag.BetweenAreas]
        && !_condition[ConditionFlag.OccupiedInCutSceneEvent]
        && !_condition[ConditionFlag.WatchingCutscene];

    /// <summary>A hidden refresh (Savage or normal/alliance) delivered fresh data — sync it (diff-based, quiet).</summary>
    private void OnHiddenRefreshCompleted()
    {
        if (_config is { Enabled: true, TosAccepted: true, SyncWeekly: true } && _store.HasKey && CurrentCharacterAllowed())
        {
            _weeklySync.RequestSync(WeeklyTrigger.RaidFinder);
        }
    }

    /// <summary>Reports weekly-checklist sync outcomes to chat/toast; stays quiet for skipped/no-op runs.</summary>
    private void OnWeeklyCompleted(WeeklyReport report)
    {
        var message = WeeklyMessage(report);
        if (message is null)
        {
            return;
        }

        // The weekly sync also runs after each hidden Duty-Finder refresh, which happens on its own
        // schedule — announcing those would print several lines the player never asked for.
        var failed = report.Outcome == WeeklyOutcome.Failed;
        var announce = failed || _announceWeekly;
        _announceWeekly = false;
        if (!announce)
        {
            _log.Info($"Weekly sync (background): {report.Outcome}.");
            return;
        }

        Chat(failed ? $"{message} ({ServerHost()})" : message);
        if (_config.UseToasts)
        {
            _toastGui.ShowNormal(message);
        }
    }

    /// <summary>Maps a weekly report to a user message, or <see langword="null"/> to stay quiet.</summary>
    private string? WeeklyMessage(WeeklyReport report) => report.Outcome switch
    {
        WeeklyOutcome.Sent => _localizer.Get(report.FieldCount == 1 ? LocKeys.WeeklySuccessOne : LocKeys.WeeklySuccess, report.FieldCount ?? 0),
        WeeklyOutcome.Failed => WeeklyErrorMessage(report.ErrorKind),
        _ => null, // skipped/unchanged/backoff/not-connected/not-logged-in/not-resolved/nothing: no noise
    };

    private string WeeklyErrorMessage(ApiErrorKind? kind) => kind switch
    {
        ApiErrorKind.Unauthorized => _localizer.Get(LocKeys.Error401),
        ApiErrorKind.Forbidden => _localizer.Get(LocKeys.Error403Weekly),
        ApiErrorKind.Conflict => _localizer.Get(LocKeys.Error409),
        ApiErrorKind.Validation => _localizer.Get(LocKeys.Error422),
        ApiErrorKind.BadRequest => _localizer.Get(LocKeys.Error400),
        ApiErrorKind.RateLimited => _localizer.Get(LocKeys.Error429),
        ApiErrorKind.Network => _localizer.Get(LocKeys.ErrorNetwork),
        _ => _localizer.Get(LocKeys.ErrorUnexpected),
    };

    /// <summary>
    /// A new team notification arrived (loot / reminder / planned event). Shows a game toast with a
    /// sound and prints a clickable chat line that opens the deep link in the browser. Marshals to the
    /// framework thread (game calls); fires only for genuinely-new items (deduped in the service).
    /// </summary>
    private void OnTeamToast(TeamToast toast) => _ = _framework.RunOnFrameworkThread(() => ShowTeamToast(toast));

    private unsafe void ShowTeamToast(TeamToast toast)
    {
        try
        {
            var text = string.IsNullOrEmpty(toast.Body) ? toast.Title : $"{toast.Title}: {toast.Body}";
            if (_config.UseToasts)
            {
                _toastGui.ShowNormal(text);
            }

            try
            {
                UIGlobals.PlaySoundEffect(6); // a soft in-game chime so the toast is noticed
            }
            catch (Exception ex)
            {
                _log.Warning($"Toast sound failed: {ex.GetType().Name}.");
            }

            var url = TeamLinkUrl(toast.Link);
            if (string.IsNullOrEmpty(url))
            {
                Chat(text);
                return;
            }

            // A clickable chat line that opens the deep link (Dalamud toasts themselves aren't clickable).
            var id = _nextTeamsLinkId++;
            var payload = _chatGui.AddChatLinkHandler(id, (_, _) => OpenExternalLink(url));
            var message = new SeStringBuilder()
                .AddText($"{ChatPrefix}{text}  ")
                .Add(payload)
                .AddText($"[{_localizer.Get(LocKeys.OpenWebApp)}]")
                .Add(RawPayload.LinkTerminator)
                .Build();
            _chatGui.Print(message);
        }
        catch (Exception ex)
        {
            _log.Error($"Team toast failed: {ex.GetType().Name}.");
        }
    }

    /// <summary>Turns a relative notification link (<c>/teams/…</c>) into an absolute web-app URL.</summary>
    private string? TeamLinkUrl(string? relative)
    {
        if (string.IsNullOrEmpty(relative))
        {
            return null;
        }

        var baseUrl = WebAppBase();
        return relative.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? relative : baseUrl + relative;
    }

    private string WebAppBase()
    {
        if (!string.IsNullOrWhiteSpace(_config.WebAppUrl))
        {
            return _config.WebAppUrl.Trim().TrimEnd('/');
        }

        var baseUrl = _store.BaseUrl;
        var idx = baseUrl.IndexOf("/api/", StringComparison.OrdinalIgnoreCase);
        return idx > 0 ? baseUrl[..idx] : baseUrl.TrimEnd('/');
    }

    /// <summary>Opens an absolute http(s) URL in the browser; ignores any other scheme (P8).</summary>
    private void OpenExternalLink(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            Util.OpenLink(url);
        }
    }

    /// <summary>Persists the learned <c>cid_hash → character_id</c> map (best-effort; runs off-thread).</summary>
    private void OnCharacterDirectoryChanged()
    {
        _config.CharacterIds = new Dictionary<string, string>(_characterDirectory.Snapshot(), StringComparer.Ordinal);
        Save();

        // The character's server id is now known (learned from a push) — a balance push that no-opped
        // earlier for lack of it can go through.
        PushTomeBalance("character-id");
    }

    private string ServerHost()
    {
        var baseUrl = _store.BaseUrl;
        return Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) ? uri.Host : baseUrl;
    }

    /// <summary>
    /// Refreshes the server-info-bar entry: a compact "Arsenal: &lt;last push&gt;" label (or "off"
    /// when not set up), a tooltip with the full last-push time, and click-to-open the status window.
    /// </summary>
    private void UpdateDtr()
    {
        _dtrEntry.Shown = _config.ShowDtrBar;
        if (!_dtrEntry.Shown)
        {
            return;
        }

        if (!_config.Enabled || !_config.TosAccepted || !_store.HasKey)
        {
            _dtrEntry.Text = "Arsenal: off";
            _dtrEntry.Tooltip = $"{_localizer.Get(LocKeys.StatusDisconnected)}\n{_localizer.Get(LocKeys.DtrClickHint)}";
            return;
        }

        var last = _sync.LastSuccessfulPushUtc;
        var failed = _sync.LastReport?.Outcome == PushOutcome.Failed;
        var when = last is { } t ? RelativeTime(t) : _localizer.Get(LocKeys.StatusNever);

        _dtrEntry.Text = failed ? "Arsenal: !" : $"Arsenal: {when}";
        _dtrEntry.Tooltip = $"{_localizer.Get(LocKeys.StatusLastPush)}: {when}\n{_localizer.Get(LocKeys.DtrClickHint)}";
    }

    /// <summary>Compact relative-age label (e.g. "now", "12s", "5m", "2h", "1d") for the DTR entry.</summary>
    private static string RelativeTime(DateTimeOffset utc)
    {
        var age = DateTimeOffset.UtcNow - utc;
        if (age < TimeSpan.FromSeconds(10))
        {
            return "now";
        }

        if (age < TimeSpan.FromMinutes(1))
        {
            return $"{(int)age.TotalSeconds}s";
        }

        if (age < TimeSpan.FromHours(1))
        {
            return $"{(int)age.TotalMinutes}m";
        }

        return age < TimeSpan.FromDays(1) ? $"{(int)age.TotalHours}h" : $"{(int)age.TotalDays}d";
    }
}
