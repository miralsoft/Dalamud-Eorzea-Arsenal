using Dalamud.Configuration;
using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;

namespace EorzeaArsenal.Plugin.Configuration;

/// <summary>
/// Persisted plugin configuration. Carries a schema <see cref="Version"/> so future format
/// changes can migrate without ever wiping the user's API key or base URL (P12). The API key is
/// a secret stored only here, in the local Dalamud config (plaintext on the user's own machine is
/// the accepted trust boundary, P10); it is never logged or committed (R19/R20).
/// </summary>
[Serializable]
public sealed class PluginConfig : IPluginConfiguration
{
    /// <summary>The current configuration schema version.</summary>
    public const int CurrentVersion = 7;

    /// <summary>
    /// The default production API base URL; always user-editable (P9). For local development,
    /// change it to the launcher's URL (e.g. <c>http://127.0.0.1:8080/api/v1</c>).
    /// </summary>
    public const string DefaultBaseUrl = "https://xivarsenal.app/api/v1";

    /// <inheritdoc />
    public int Version { get; set; } = CurrentVersion;

    /// <summary>The full API base URL including <c>/api/v1</c> (P9). User-configurable.</summary>
    public string BaseUrl { get; set; } = DefaultBaseUrl;

    /// <summary>
    /// The stored API key (secret) for the <b>current</b> <see cref="BaseUrl"/>.
    /// <see langword="null"/> when this address has no key.
    /// </summary>
    /// <remarks>
    /// Kept for the config format and as the live value; the per-address keys live in
    /// <see cref="ApiKeys"/>. Reading this directly is what the store does after resolving the host.
    /// </remarks>
    public string? ApiKey { get; set; }

    /// <summary>
    /// One key per API address, keyed by host. A key issued by one environment is meaningless — and
    /// dangerous — on another: a test key must never reach production, and a production key must never
    /// be sent to a test server. There is deliberately <b>no fallback</b> for an unknown host; without
    /// that rule the map would be decoration and the first switch would leak the live key.
    /// </summary>
    public Dictionary<string, string> ApiKeys { get; set; } = [];

    /// <summary>
    /// Main switch: while false the plugin never contacts the API (R36). On by default since 1.3.0 (the operator,
    /// 2026-11-29): nothing is sent before <see cref="TosAccepted"/> and a paired key, and pushing the gear is
    /// what the plugin is installed for.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Whether the user has acknowledged the third-party-tool ToS notice (R36).</summary>
    public bool TosAccepted { get; set; }

    /// <summary>
    /// UI language: <c>"de"</c>, <c>"en"</c>, or <see cref="Localizer.FollowHost"/> to take whatever the
    /// host is set to. Following the host is the default, because a plugin whose language has to be found
    /// in a settings window is a plugin that greeted its owner in the wrong one.
    /// </summary>
    public string Language { get; set; } = Localizer.FollowHost;

    /// <summary>
    /// The main window's size, fold state, page and options (2.0). Not reset by "Restore defaults": it is
    /// where the player put the window, not a setting. Click-through is deliberately not kept, so the window
    /// never comes back unclickable.
    /// </summary>
    public MainWindowLayout MainWindow { get; set; } = new();

    /// <summary>Where the launcher icon sits and whether it is shown (2.0); null until it was first moved.</summary>
    public LauncherLayout? Launcher { get; set; }

    /// <summary>Whether to push automatically (throttled) when gear changes. On by default since 1.3.0.</summary>
    public bool AutoPush { get; set; } = true;

    /// <summary>Whether to push once on login. On by default since 1.3.0.</summary>
    public bool PushOnLogin { get; set; } = true;

    /// <summary>Minimum minutes between automatic pushes (proactive rate-limit guard, R23).</summary>
    public int AutoPushIntervalMinutes { get; set; } = 5;

    /// <summary>Whether to push (debounced) when a gearset changes in-game. On by default since 1.3.0.</summary>
    public bool PushOnGearsetChange { get; set; } = true;

    /// <summary>Whether to show a game toast on push outcomes (in addition to chat).</summary>
    public bool UseToasts { get; set; } = true;

    /// <summary>Whether to show the BiS hover overlay over equipment items.</summary>
    public bool ShowBisTooltip { get; set; } = true;

    /// <summary>
    /// Where the BiS information of <see cref="ShowBisTooltip"/> appears: the plugin's own window, the game's own
    /// item tooltip, or both, the default (the operator, 2026-11-29; ADR 0006). No migration: a config without
    /// the field reads the default, so a player updating from 1.2 sees both as well.
    /// </summary>
    public BisTooltipPlacement BisPlacement { get; set; } = BisTooltipPlacement.Both;

    /// <summary>Whether to show the compact status entry in the in-game server-info (DTR) bar.</summary>
    public bool ShowDtrBar { get; set; } = true;

    /// <summary>
    /// Also upload the owned, equippable items (inventory) via <c>POST /inventory</c> so the web app can tick
    /// off what the player already has. Independent of the gear push. On by default since 1.3.0 (the operator,
    /// 2026-11-29); a config stored before keeps its value.
    /// </summary>
    public bool SyncInventory { get; set; } = true;

    /// <summary>
    /// When <see cref="SyncInventory"/> is on, also scan a retainer's gear when its bag is opened at a
    /// summoning bell. On by default since 1.3.0; a config stored before keeps its value.
    /// </summary>
    public bool SyncRetainers { get; set; } = true;

    /// <summary>
    /// Send the counts of the currencies the server lists (server 1.5,
    /// <c>POST /inventory/currencies</c>), and before 1.5 the capped-tomestone balance. On by default, as
    /// agreed with the server, and independent of <see cref="SyncInventory"/>: it runs with the inventory
    /// sync off, and turning it off stops it alone. No migration step: a config without the field reads
    /// the initializer's <see langword="true"/>.
    /// </summary>
    public bool SyncCurrencies { get; set; } = true;

    /// <summary>
    /// Opt-in (server 1.5), one switch for both reports, as the operator asked: what drops in duties
    /// (<c>POST /loot/reports</c>: item, quantity, duty, game version and day) and where people, monsters and
    /// FATEs the world database wants placed stand (<c>POST /world/reports</c>: what was seen, the zone, the
    /// spot on the map, game version and day, never the player's own position). Never the character, world,
    /// account or any text. Off by default, one setting per installation; while off nothing is collected and
    /// nothing kept.
    /// </summary>
    public bool ShareReports { get; set; }

    /// <summary>
    /// Whether the dialog of 1.3.0 that asks for the inventory sync, the collection and the reports has been
    /// shown. It is shown once; closing it without an answer leaves everything as it is, so the reports off.
    /// </summary>
    public bool ReportConsentAsked { get; set; }

    /// <summary>
    /// A random id of this installation, sent only with drop and world reports so the server can count one
    /// installation as one reporter. Never shown, never tied to the account; the server keeps a keyed hash.
    /// Created once by the migration to version 4.
    /// </summary>
    public string InstallationId { get; set; } = string.Empty;

    /// <summary>
    /// Server 1.5, <c>unlock-collection</c>: report the whole collection, everything of the ten kinds the
    /// character has learned, not only the goals. On by default since 1.3.0 (the operator, 2026-11-29), shown
    /// ticked in the consent dialog; turning it off stops the reports and deletes nothing on the server.
    /// </summary>
    public bool ReportCollection { get; set; } = true;

    /// <summary>What this machine remembers of the collection per character (cid_hash) and kind.</summary>
    public Dictionary<string, Dictionary<string, CollectionKindRecord>> CollectionRecords { get; set; } = [];

    /// <summary>What this machine remembers of the achievement reports per character (cid_hash).</summary>
    public Dictionary<string, AchievementRecord> AchievementRecords { get; set; } = [];

    /// <summary>Drops collected and not sent yet, kept on disk so a crash loses nothing.</summary>
    public List<DropReport> PendingDropReports { get; set; } = [];

    /// <summary>Spots collected and not sent yet, kept on disk so a crash loses nothing.</summary>
    public List<WorldReport> PendingWorldReports { get; set; } = [];

    /// <summary>The world database's wanted list as last read, with its version; read at most once a day.</summary>
    public WorldWantedResponse? WorldWanted { get; set; }

    /// <summary>When <see cref="WorldWanted"/> was read.</summary>
    public DateTimeOffset? WorldWantedReadUtc { get; set; }

    /// <summary>
    /// Also upload the weekly checklist (tomestones acquired, weekly content done) via
    /// <c>PUT /characters/{id}/weekly</c> so the web app can track weekly progress without manual
    /// ticking. Independent of the gear push; on by default since 1.3.0. Only fields read with confidence
    /// are sent, so it never overwrites a manual web-app entry.
    /// </summary>
    public bool SyncWeekly { get; set; } = true;

    /// <summary>
    /// The <b>Teams companion</b> (calendar, mit cheat sheets, content hub, farm, FFLogs) plus the player's
    /// own writes (RSVP, absence, answers) and in-game team notifications. Independent of the gear push; on
    /// by default since 1.3.0. Needs a key with <c>teams:read</c>/<c>teams:write</c>.
    /// </summary>
    public bool SyncTeams { get; set; } = true;

    /// <summary>The highest team-notification id already toasted (dedup watermark; persisted).</summary>
    public long TeamsLastNotificationId { get; set; }

    /// <summary>The team last selected in the Teams window (id), so it reopens where the user left off.</summary>
    public long TeamsLastTeamId { get; set; }

    /// <summary>Mit-sheet: show every job at once (<see langword="true"/>) instead of a single job.</summary>
    public bool TeamsShowAllJobs { get; set; }

    /// <summary>Remembered mit-sheet job per plan, keyed by <c>planId</c> (as a string).</summary>
    public Dictionary<string, string> TeamsPlanJob { get; set; } = new();

    /// <summary>Remembered mit plan per team, keyed by <c>teamId</c> (as a string): the plan last chosen there.</summary>
    public Dictionary<string, long> TeamsMitPlan { get; set; } = new();

    /// <summary>
    /// Remembered mit view per plan of a team, keyed by <c>teamId:planId</c>: all jobs or one, the phases ticked and
    /// the kinds of mechanic shown, so a plan opens as it was left (2.0 review).
    /// </summary>
    public Dictionary<string, MitViewState> TeamsMitView { get; set; } = new();

    /// <summary>Mit-sheet cooldown display: 0 = icon + name, 1 = icon only (name on hover), 2 = name only.</summary>
    public int TeamsMitDisplay { get; set; }

    /// <summary>Content-hub resource label: 0 = icon + text, 1 = icon only, 2 = text only.</summary>
    public int TeamsResourceDisplay { get; set; }

    /// <summary>Content hub: show note bodies inline (<see langword="true"/>) or just the title.</summary>
    public bool TeamsShowNotes { get; set; } = true;

    /// <summary>Mit-sheet default: show all jobs (<see langword="true"/>) or just the current/first job.</summary>
    public bool TeamsDefaultAllJobs { get; set; }

    /// <summary>Mit-sheet default: include the "other" mechanic tag (off by default = hide clutter).</summary>
    public bool TeamsDefaultShowOther { get; set; }

    /// <summary>Termine list: show already-elapsed occurrences too.</summary>
    public bool TeamsShowPastEvents { get; set; }

    /// <summary>Mit-sheet default: tick every phase (<see langword="true"/>) or just the first one.</summary>
    public bool TeamsDefaultAllPhases { get; set; } = true;

    /// <summary>
    /// Mit sheet: time running down with the jobs as columns (<see langword="true"/>, the default, as on the
    /// website), or running right with a row per job. A new property with a default, so no schema version step.
    /// </summary>
    public bool TeamsMitVertical { get; set; } = true;

    /// <summary>Termine list: text scale (1.0 - 1.6).</summary>
    public float TeamsEventTextScale { get; set; } = 1f;

    /// <summary>Purchase advisor: text scale (1.0 - 1.6). Long item names need the room.</summary>
    public float AdvisorTextScale { get; set; } = 1f;

    /// <summary>The release-notes version the user has acknowledged; empty on a fresh install.</summary>
    public string LastSeenReleaseNotes { get; set; } = string.Empty;

    /// <summary>
    /// Identities of reconciliation rows the player has already been shown once. The window opens by
    /// itself when something new appears and never again for the same row, which is why this is kept
    /// rather than a count: one row decided and another appearing leaves a count unchanged.
    /// </summary>
    public List<string> SeenReviewRows { get; set; } = [];

    /// <summary>Open the what's-new window once after the plugin updated.</summary>
    public bool ShowWhatsNewOnUpdate { get; set; } = true;

    /// <summary>BiS window: show all gearsets (<see langword="true"/>) or only the current one.</summary>
    public bool BisShowAllSets { get; set; }

    /// <summary>BiS window slot filter: 0 = all, 1 = incomplete only, 2 = materia issues only.</summary>
    public int BisFilter { get; set; }

    /// <summary>
    /// How the Gear vs BiS page shows the sets: slot list, shopping list or grid. One value since config
    /// version 5; before it the choice was spread over <see cref="BisShoppingList"/> and <see cref="BisGridView"/>.
    /// </summary>
    public BisViewMode BisView { get; set; } = BisViewMode.List;

    /// <summary>
    /// Legacy (config version 4 and older): the shopping-list checkbox. Only read by <see cref="Migrate"/> to
    /// carry the choice into <see cref="BisView"/>, then cleared and no longer written.
    /// </summary>
    public bool BisShoppingList { get; set; }

    /// <summary>
    /// Legacy (config version 4 and older): the grid checkbox. Only read by <see cref="Migrate"/> to carry the
    /// choice into <see cref="BisView"/>, then cleared and no longer written.
    /// </summary>
    public bool BisGridView { get; set; }

    /// <summary>Keeps the legacy <see cref="BisShoppingList"/> out of the saved file (Newtonsoft's ShouldSerialize convention).</summary>
    /// <returns>Always <see langword="false"/>.</returns>
    public static bool ShouldSerializeBisShoppingList() => false;

    /// <summary>Keeps the legacy <see cref="BisGridView"/> out of the saved file (Newtonsoft's ShouldSerialize convention).</summary>
    /// <returns>Always <see langword="false"/>.</returns>
    public static bool ShouldSerializeBisGridView() => false;

    /// <summary>BiS window: show "how to get it" sourcing (savage/tome routes) on a piece's hover.</summary>
    public bool BisShowSourcing { get; set; } = true;

    /// <summary>How verbose the Dalamud log output is.</summary>
    public LogVerbosity Verbosity { get; set; } = LogVerbosity.Normal;

    /// <summary>Optional web app URL for the "Open web app" button. If empty it is derived from the base URL.</summary>
    public string? WebAppUrl { get; set; }

    /// <summary>
    /// Per-character push opt-in, keyed by the character's <c>cid_hash</c>. A character not in the
    /// map defaults to allowed; the user can disable specific characters (briefing §7).
    /// </summary>
    public Dictionary<string, CharacterOptIn> Characters { get; set; } = new();

    /// <summary>
    /// Learned mapping of <c>cid_hash → server character_id</c> (e.g. <c>"42"</c>), populated from
    /// gear/inventory push responses. Needed to address the per-character REST paths the weekly
    /// checklist uses; persisted so a character's id survives restarts.
    /// </summary>
    public Dictionary<string, string> CharacterIds { get; set; } = new();

    /// <summary>
    /// Cached gearset identities per <c>cid_hash</c>: which <c>set_uid</c> the server gave each gearset,
    /// learned from push responses and from <c>GET /gear/sets</c>. Persisted so the in-game comparison
    /// has an answer before the first push of a session.
    /// </summary>
    /// <remarks>
    /// A cache of the server's decisions, never a source of them — the plugin does not mint identities.
    /// Safe to lose: the next push or read re-establishes it, which is why no migration needs to
    /// reconstruct it.
    /// </remarks>
    public Dictionary<string, List<CachedGearsetIdentity>> GearsetIdentities { get; set; } = new();

    /// <summary>Whether the character with the given hash may be pushed (unknown = allowed).</summary>
    /// <param name="cidHash">The character's <c>cid_hash</c>.</param>
    /// <returns><see langword="true"/> unless the character is known and explicitly disabled.</returns>
    public bool IsCharacterEnabled(string cidHash) =>
        !Characters.TryGetValue(cidHash, out var entry) || entry.Enabled;

    /// <summary>Records a character (enabled by default) if it is not yet known.</summary>
    /// <param name="cidHash">The character's <c>cid_hash</c>.</param>
    /// <param name="name">Character name (display only).</param>
    /// <param name="world">Home world (display only).</param>
    /// <returns><see langword="true"/> if a new entry was added.</returns>
    public bool RecordCharacter(string cidHash, string name, string world)
    {
        if (Characters.ContainsKey(cidHash))
        {
            return false;
        }

        Characters[cidHash] = new CharacterOptIn { Name = name, World = world, Enabled = true };
        return true;
    }

    /// <summary>
    /// "Restore defaults": every setting a player chooses goes back to the value a new installation starts with,
    /// taken from a fresh <see cref="PluginConfig"/> so it can never differ from it. What sends something is off
    /// again, so the consent dialog asks once more.
    /// </summary>
    /// <remarks>
    /// Kept on purpose: the connection (<see cref="BaseUrl"/>, the keys), the main switch and the accepted
    /// third-party notice (a click must not lock the plugin), the characters and their opt-in, and everything
    /// the plugin only remembers for itself (identities, collection and achievement records, pending reports,
    /// the last team notification, the installation id, the release notes seen). Nothing changes on the
    /// server. A new setting a player chooses belongs in this list too.
    /// </remarks>
    public void RestoreDefaults()
    {
        var fresh = new PluginConfig();
        Language = fresh.Language;
        AutoPush = fresh.AutoPush;
        PushOnLogin = fresh.PushOnLogin;
        AutoPushIntervalMinutes = fresh.AutoPushIntervalMinutes;
        PushOnGearsetChange = fresh.PushOnGearsetChange;
        UseToasts = fresh.UseToasts;
        ShowBisTooltip = fresh.ShowBisTooltip;
        BisPlacement = fresh.BisPlacement;
        ShowDtrBar = fresh.ShowDtrBar;
        SyncInventory = fresh.SyncInventory;
        SyncRetainers = fresh.SyncRetainers;
        SyncCurrencies = fresh.SyncCurrencies;
        ShareReports = fresh.ShareReports;
        ReportConsentAsked = fresh.ReportConsentAsked;
        ReportCollection = fresh.ReportCollection;
        SyncWeekly = fresh.SyncWeekly;
        SyncTeams = fresh.SyncTeams;
        TeamsShowAllJobs = fresh.TeamsShowAllJobs;
        TeamsPlanJob = fresh.TeamsPlanJob;
        TeamsMitPlan = fresh.TeamsMitPlan;
        TeamsMitView = fresh.TeamsMitView;
        TeamsMitDisplay = fresh.TeamsMitDisplay;
        TeamsResourceDisplay = fresh.TeamsResourceDisplay;
        TeamsShowNotes = fresh.TeamsShowNotes;
        TeamsDefaultAllJobs = fresh.TeamsDefaultAllJobs;
        TeamsDefaultShowOther = fresh.TeamsDefaultShowOther;
        TeamsShowPastEvents = fresh.TeamsShowPastEvents;
        TeamsDefaultAllPhases = fresh.TeamsDefaultAllPhases;
        TeamsMitVertical = fresh.TeamsMitVertical;
        TeamsEventTextScale = fresh.TeamsEventTextScale;
        AdvisorTextScale = fresh.AdvisorTextScale;
        ShowWhatsNewOnUpdate = fresh.ShowWhatsNewOnUpdate;
        BisShowAllSets = fresh.BisShowAllSets;
        BisFilter = fresh.BisFilter;
        BisView = fresh.BisView;
        BisShowSourcing = fresh.BisShowSourcing;
        Verbosity = fresh.Verbosity;
        WebAppUrl = fresh.WebAppUrl;
    }

    /// <summary>
    /// Migrates an older config in place to <see cref="CurrentVersion"/>. Always additive so no
    /// stored value is lost (P12). Returns whether anything changed (so the caller can re-save).
    /// </summary>
    /// <returns><see langword="true"/> if the config was upgraded.</returns>
    public bool Migrate()
    {
        var changed = false;

        // v0 → v1: stamp the version on configs created before versioning existed.
        if (Version < 1)
        {
            Version = 1;
            changed = true;
        }

        // v1 → v2: the gearset identity cache arrived. Nothing to convert — an absent map deserialises
        // as empty and the first push or mapping read fills it. The version is still stamped so a later
        // migration can tell a config that has been through this step from one that has not.
        if (Version < 2)
        {
            Version = 2;
            changed = true;
        }

        // v2 → v3: the language may now follow the host. Only a stored "en" is moved onto it, and the
        // reasoning is what that value cannot tell apart: it is both the old default and a deliberate
        // choice. Leaving it would keep every existing installation on the old behaviour, and moving all
        // of them would overrule somebody who really did pick English. On an English host the two resolve
        // the same and nothing changes; on any other host this is the setting they never had a way to ask
        // for. A stored "de" is a choice nobody arrives at by accident, so it stays.
        if (Version < 3)
        {
            if (string.Equals(Language, Localizer.English, StringComparison.Ordinal))
            {
                Language = Localizer.FollowHost;
            }

            Version = 3;
            changed = true;
        }

        // v3 → v4: the installation id of the drop and world reports arrived. The id itself is made below,
        // outside the version step, because a config created fresh already starts at version 4.
        if (Version < 4)
        {
            Version = 4;
            changed = true;
        }

        // v4 → v5: the Gear vs BiS page got one view choice instead of two checkboxes. The checkboxes already
        // excluded each other (ticking one cleared the other), so at most one is set; the shopping list is
        // checked first only because the old page drew it in preference when both were.
        if (Version < 5)
        {
            BisView = BisShoppingList ? BisViewMode.Shopping : BisGridView ? BisViewMode.Grid : BisViewMode.List;
            BisShoppingList = false;
            BisGridView = false;
            Version = 5;
            changed = true;
        }

        // v5 → v6: the events list is as large as every other page (2.0: one text size). Only the old default is
        // lifted; a size the player picked stays.
        if (Version < 6)
        {
            if (Math.Abs(TeamsEventTextScale - 1.15f) < 0.001f)
            {
                TeamsEventTextScale = 1f;
            }

            Version = 6;
            changed = true;
        }

        // v6 → v7: the same for the purchase advisor and its old default.
        if (Version < 7)
        {
            if (Math.Abs(AdvisorTextScale - 1.2f) < 0.001f)
            {
                AdvisorTextScale = 1f;
            }

            Version = 7;
            changed = true;
        }

        // Created once and never again, so a reinstall is a new reporter, which the server accepts. 128 random
        // bits, as the contract asks.
        if (string.IsNullOrWhiteSpace(InstallationId))
        {
            InstallationId = Guid.NewGuid().ToString("N");
            changed = true;
        }

        // Future migrations append here, each guarded by `if (Version < n)`.
        return changed;
    }
}
