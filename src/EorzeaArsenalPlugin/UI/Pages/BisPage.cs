using System.Globalization;
using System.Numerics;
using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using EorzeaArsenal.Core;
using EorzeaArsenal.Gear;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;
using EorzeaArsenal.Plugin.Configuration;
using EorzeaArsenal.Plugin.Gear;
using EorzeaArsenal.Plugin.Services;

namespace EorzeaArsenal.Plugin.UI.Pages;

/// <summary>
/// The "BiS" tab of the Gear page: per gearset its heading and the per-slot comparison (item icons and names,
/// item level, source and the wrong or missing materia), or the same set as the character-screen grid, or one
/// shopping list over the shown sets; with scope (current gearset / all) and filter (all / incomplete /
/// materia issues). Holds no domain logic (R11); reads cached comparisons from <see cref="BisService"/> and
/// resolves names and icons via <see cref="GameGearSource"/>.
/// </summary>
public sealed class BisPage : IMainPage
{
    private const float IconSize = 34f;
    private const float TileSize = 48f;
    private const float TooltipWidth = 360f;

    /// <summary>The width a set's progress bar takes, so the bars of all sets start and end in one column.</summary>
    private const float ProgressWidth = 280f;

    /// <summary>The advisor ranking the needs are summed from; the order does not change the total.</summary>
    private const string AdvisorSort = "power";

    // The character-screen layout, row by row: each row has a left and a right slot at the same
    // height. Top row is weapon + off-hand; then five armour rows (left) and accessory rows (right).
    private static readonly (string Left, string Right)[] GridRows =
    [
        ("Weapon", "OffHand"),
        ("Head", "Ears"),
        ("Body", "Neck"),
        ("Hands", "Wrists"),
        ("Legs", "RingLeft"),
        ("Feet", "RingRight"),
    ];

    /// <summary>
    /// Battle first, then the crafters, then the gatherers. The groups are fixed; the order <i>inside</i> a
    /// group is the player order, because that list is theirs and re-sorting it would hide the position
    /// they navigate by.
    /// </summary>
    private static readonly string[] RoleOrder = [JobMap.RoleCombat, JobMap.RoleHand, JobMap.RoleLand];

    private readonly PluginConfig _config;
    private readonly ConfigStore _store;
    private readonly Localizer _localizer;
    private readonly BisService _bis;
    private readonly GameGearSource _gearSource;
    private readonly ObtainService _obtain;
    private readonly AdvisorService _advisor;
    private readonly IWorldActions _world;
    private readonly SourcingView _sourcing;
    private readonly Action _save;
    private readonly Action<int> _linkItem;
    private readonly Func<string?, long?> _resolveCharacterId;
    private readonly Func<JobTableResponse?> _jobTable;
    private readonly Action<string> _openLink;
    private readonly GoalItemActions _goalActions;

    // Target ids we have already asked the obtain service to resolve, so Draw fires one prefetch per
    // new set of pieces instead of a task every frame.
    private readonly HashSet<int> _obtainRequested = [];

    private bool _requested;

    /// <summary>Creates the page.</summary>
    /// <param name="config">Live config.</param>
    /// <param name="store">Token store.</param>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="bis">The shared BiS service (cache + comparison).</param>
    /// <param name="gearSource">Resolves item names, item levels and icons.</param>
    /// <param name="obtain">Fetches impersonal "how to get it" sourcing.</param>
    /// <param name="world">Game actions (owned counts, open the map at a vendor) for the sourcing.</param>
    /// <param name="holdings">Server-side owned counts (retainers included) for the sourcing.</param>
    /// <param name="advisor">Supplies the set's remaining cost (tomestones, materials, books).</param>
    /// <param name="resolveCharacterId">Fallback <c>cid_hash</c> → server character id, learned from pushes.</param>
    /// <param name="save">Persists the config (filter/scope choices).</param>
    /// <param name="linkItem">Posts a clickable item link to the game chat (arg: item id).</param>
    /// <param name="jobTable">The job table held for this server, which says per job whether BiS lists exist.</param>
    /// <param name="openLink">Opens an http(s) url, already guarded against other schemes (a crafter set's source).</param>
    /// <param name="goalActions">The goal entries of an item's right-click, shared with the game's context menu.</param>
    public BisPage(
        PluginConfig config,
        ConfigStore store,
        Localizer localizer,
        BisService bis,
        GameGearSource gearSource,
        ObtainService obtain,
        IWorldActions world,
        HoldingsService holdings,
        AdvisorService advisor,
        Func<string?, long?> resolveCharacterId,
        Action save,
        Action<int> linkItem,
        Func<JobTableResponse?> jobTable,
        Action<string> openLink,
        GoalItemActions goalActions)
    {
        _config = config;
        _store = store;
        _localizer = localizer;
        _bis = bis;
        _gearSource = gearSource;
        _obtain = obtain;
        _advisor = advisor;
        _world = world;
        _sourcing = new SourcingView(localizer, world, obtain, holdings, id => gearSource.GetItemIconId((int)id));
        _save = save;
        _linkItem = linkItem;
        _resolveCharacterId = resolveCharacterId;
        _jobTable = jobTable;
        _openLink = openLink;
        _goalActions = goalActions;
    }

    /// <summary>Whether the page is in view, which keeps the BiS cache warm like the open window did.</summary>
    public bool IsShown { get; private set; }

    /// <inheritdoc />
    public bool Requested => _requested;

    private string T(string key) => _localizer.Get(key);

    /// <summary>Asks the main window to show this page, as opening the window did.</summary>
    public void Open() => _requested = true;

    /// <inheritdoc />
    public void ClearRequest() => _requested = false;

    /// <inheritdoc />
    public void OnShow()
    {
        IsShown = true;

        // Load fresh BiS data when the page comes into view, so the user always sees current values.
        if (_config.Enabled && _store.HasKey && !_bis.IsLoading && _bis.IsStale(TimeSpan.FromSeconds(30)))
        {
            _ = Task.Run(() => _bis.RefreshAsync(CancellationToken.None));
        }
    }

    /// <inheritdoc />
    public void OnHide() => IsShown = false;

    /// <inheritdoc />
    public void Draw(ArFrame ar)
    {
        PrefetchObtain();
        DrawToolbar(ar);

        if (StatusMessage() is { } status)
        {
            // No title: the page's name above the sentence said nothing the tab does not.
            ar.Callout(status.Text, status.Kind);
        }

        // What the marks before the pieces mean, drawn from the states themselves (2.0 review; ArsenalUI 1.3). The
        // shopping list carries counts, not these marks.
        if (View != BisViewMode.Shopping)
        {
            ar.Space();
            ar.Legend(
            [
                LegendEntry.FromState(GearMarks.State(GearMark.Done), T(LocKeys.BisLegendOnBis)),
                LegendEntry.FromState(GearMarks.State(GearMark.Partly), T(LocKeys.BisLegendPartly)),
                LegendEntry.FromState(GearMarks.State(GearMark.Wrong), T(LocKeys.BisLegendWrong)),
            ]);
        }

        ar.Divider();

        var currentIndex = _gearSource.GetCurrentGearsetIndex();

        // A target no gearset in game answers to is left out of this page entirely. Every view built a
        // comparison out of that nothing: the list said "0 of 11 slots match" with all eleven pieces marked
        // wrong, and the shopping list counted a whole set as still to buy. Both are verdicts about a set
        // that does not exist, and the page is called gear against BiS: with no gear there is no comparison
        // to draw. Nothing is hidden by leaving them out, because that is exactly what the reconciliation
        // page is for, and each of them is already a card or a candidate in it.
        var scoped = _bis.Comparisons
            .Where(c => c.HasLiveGearset)
            .Where(c => _config.BisShowAllSets || c.GearIndex == currentIndex)
            .ToList();

        if (View == BisViewMode.Shopping)
        {
            DrawShoppingList(ar, scoped);
            return;
        }

        // Materialised once: this runs every frame, and the role loop would otherwise walk the list three
        // times over and recompute the same heading decision three times with it.
        var label = RolesPresent(scoped) > 1;

        // One ordering, two renderers. The grid used to walk the comparisons on its own, which is how it
        // came to be missing both the role groups and every set with no target: switching the view made
        // sets disappear that the list had just been showing.
        var shownAny = false;
        foreach (var role in RoleOrder)
        {
            shownAny |= DrawRoleGroup(ar, role, scoped, currentIndex, label, View == BisViewMode.Grid);
        }

        if (!shownAny && (_bis.Comparisons.Count > 0 || _bis.WithoutTarget.Count > 0))
        {
            ar.EmptyState(T(LocKeys.BisOpen), T(LocKeys.BisNothingShown), FontAwesomeIcon.Filter);
        }
    }

    /// <summary>
    /// Warms the obtain cache for every BiS target piece the moment it appears, once per id. The
    /// service caches for the process lifetime, so once resolved a hover is instant; a piece is never
    /// requested twice, and nothing fires when sourcing is off or no key is connected.
    /// </summary>
    private void PrefetchObtain()
    {
        if (!_config.BisShowSourcing || !_store.HasKey)
        {
            return;
        }

        var toRequest = new List<long>();
        foreach (var comparison in _bis.Comparisons)
        {
            foreach (var slot in comparison.Slots)
            {
                if (slot.TargetItemId > 0 && _obtainRequested.Add(slot.TargetItemId))
                {
                    toRequest.Add(slot.TargetItemId);
                }

                // Also resolve the equipped piece, so an equipped tome base can be recognised.
                if (slot.CurrentItemId is { } equipped && equipped > 0 && _obtainRequested.Add(equipped))
                {
                    toRequest.Add(equipped);
                }
            }
        }

        if (toRequest.Count > 0)
        {
            _ = _obtain.PrefetchAsync(toRequest, CancellationToken.None);
        }
    }

    /// <summary>The stored view, read defensively: a hand-edited config with an unknown value shows the list.</summary>
    private BisViewMode View => Enum.IsDefined(_config.BisView) ? _config.BisView : BisViewMode.List;

    /// <summary>
    /// The filter bar as labelled blocks side by side, wrapping on a narrow window (the in-game review of 2.0):
    /// which sets with the refresh beside it, the view, and the slot filter for the list.
    /// </summary>
    /// <remarks>
    /// Each block is as wide as what it holds, so the bar wraps only where the blocks really do not fit; only the
    /// filter's field is given its width.
    /// </remarks>
    private void DrawToolbar(ArFrame ar)
    {
        using var flow = ar.Flow();

        // The set switch first, the refresh right of it: the same place the purchase advisor has its
        // refresh, because it is the same kind of action (the in-game review of 2.0).
        using (ar.FlowBlock(T(LocKeys.BisScopeLabel)))
        {
            var scope = _config.BisShowAllSets ? 1 : 0;
            ar.SegmentedControl("##bisScope", ref scope, [T(LocKeys.BisScopeCurrent), T(LocKeys.BisScopeAll)]);
            if ((scope == 1) != _config.BisShowAllSets)
            {
                _config.BisShowAllSets = scope == 1;
                _save();
            }

            ImGui.SameLine();
            if (ar.Button(T(LocKeys.BisRefresh), ButtonKind.Tonal, enabled: !_bis.IsLoading && _store.HasKey && _config.Enabled))
            {
                _ = Task.Run(() => _bis.RefreshAsync(CancellationToken.None));
            }

            ar.Tooltip(T(LocKeys.BisRefreshHint));
            if (_bis.IsLoading)
            {
                ImGui.SameLine();
                ar.Spinner(18f);
                ar.Tooltip(T(LocKeys.BisLoading));
            }
        }

        // One choice for the three views. Two checkboxes said nothing about there being three views, and
        // ticking one silently cleared the other.
        using (ar.FlowBlock(T(LocKeys.BisViewLabel)))
        {
            var view = (int)View;
            ar.SegmentedControl("##bisView", ref view, [T(LocKeys.BisViewList), T(LocKeys.BisShoppingList), T(LocKeys.BisGridView)]);
            if (view != (int)View)
            {
                _config.BisView = (BisViewMode)view;
                _save();
            }

            ImGui.SameLine();
            ar.HelpMarker(T(LocKeys.BisViewHelp));
        }

        // The per-slot filter only applies to the per-set list, not the shopping list or the grid.
        if (View != BisViewMode.List)
        {
            return;
        }

        using (ar.FlowBlock(T(LocKeys.BisFilterLabel)))
        {
            var filter = Math.Clamp(_config.BisFilter, 0, 2);
            ar.Combo("##bisFilter", ref filter, [T(LocKeys.BisFilterAll), T(LocKeys.BisFilterIncomplete), T(LocKeys.BisFilterMateria)]);
            if (filter != Math.Clamp(_config.BisFilter, 0, 2))
            {
                _config.BisFilter = filter;
                _save();
            }
        }
    }

    private static string RoleLabel(string role) => role switch
    {
        JobMap.RoleHand => LocKeys.BisRoleHand,
        JobMap.RoleLand => LocKeys.BisRoleLand,
        _ => LocKeys.BisRoleCombat,
    };

    /// <summary>One line in the list: either a comparison, or a live set that has no target.</summary>
    /// <param name="Index">The position the player will find it at.</param>
    /// <param name="Comparison">The comparison, when there is a target.</param>
    /// <param name="Set">The live gearset, when there is not.</param>
    private readonly record struct Row(int Index, GearsetComparison? Comparison, GearsetDto? Set);

    /// <summary>
    /// Draws one role group: the comparisons that belong to it, and the live sets in it that have no
    /// target at all, both in the player order and interleaved by position.
    /// </summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="role">The role group to draw.</param>
    /// <param name="scoped">The comparisons already narrowed by the current-set filter.</param>
    /// <param name="currentIndex">The gearset the player is wearing.</param>
    /// <param name="label">Whether the group heading is worth drawing at all.</param>
    /// <param name="grid">
    /// Whether a comparison is drawn as the icon grid rather than the per-slot list. The only difference
    /// between the two views: what is in a group, and in which order, is one decision made here.
    /// </param>
    /// <returns>Whether anything was drawn.</returns>
    private bool DrawRoleGroup(ArFrame ar, string role, IReadOnlyList<GearsetComparison> scoped, int currentIndex, bool label, bool grid)
    {
        var comparisons = scoped
            .Where(c => (JobMap.RoleOf(c.Job) ?? JobMap.RoleCombat) == role)
            .Select(c => new Row(_bis.DisplayIndex(c), c, null))
            .ToList();

        var orphaned = _bis.WithoutTarget
            .Where(s => (JobMap.RoleOf(s.Job) ?? JobMap.RoleCombat) == role)
            .Where(s => _config.BisShowAllSets || s.GearIndex == currentIndex)
            .Select(s => new Row(s.GearIndex, null, s));

        var rows = comparisons.Concat(orphaned).OrderBy(r => r.Index).ToList();
        if (rows.Count == 0)
        {
            return false;
        }

        // Only label the groups once there is more than one to tell apart. A player with battle sets only
        // does not need a heading that says "Battle" over their whole list.
        if (label)
        {
            ar.Divider(T(RoleLabel(role)));
        }

        var drewSomething = false;
        foreach (var row in rows)
        {
            if (row.Comparison is { } comparison)
            {
                if (grid)
                {
                    // No slot filter here, by the same rule as before: it narrows the per-slot list, and
                    // the grid is a picture of the whole set.
                    DrawGrid(ar, comparison);
                    drewSomething = true;
                    continue;
                }

                var slots = comparison.Slots.Where(Included).ToList();
                if (slots.Count == 0)
                {
                    continue;
                }

                DrawGearset(ar, comparison, slots);
                drewSomething = true;
            }
            else if (row.Set is { } set)
            {
                DrawWithoutTarget(ar, set, row.Index);
                drewSomething = true;
            }
        }

        return drewSomething;
    }

    /// <summary>
    /// How many role groups have anything in them. Used to decide whether the headings are worth drawing:
    /// a player with battle sets only does not need one saying "Battle" over their whole list.
    /// </summary>
    /// <param name="scoped">The comparisons after the current-set filter.</param>
    /// <returns>The number of distinct roles present.</returns>
    private int RolesPresent(IReadOnlyList<GearsetComparison> scoped)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var comparison in scoped)
        {
            seen.Add(JobMap.RoleOf(comparison.Job) ?? JobMap.RoleCombat);
        }

        foreach (var set in _bis.WithoutTarget)
        {
            seen.Add(JobMap.RoleOf(set.Job) ?? JobMap.RoleCombat);
        }

        return seen.Count;
    }

    /// <summary>
    /// A live gearset with no comparison: named, placed, and told which of the reasons it is.
    /// </summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="set">The live gearset.</param>
    /// <param name="index">Its position in the player list.</param>
    /// <remarks>
    /// The reasons are not the same sentence. A combat job has lists and simply has none pinned, which the
    /// player can fix in one place; a crafter, a gatherer or a base class has nothing to pin, and saying
    /// "pin one" there sends somebody looking for a page that does not exist. Both are synced either way,
    /// and that is the part worth saying out loud so neither gets reported as a fault.
    /// </remarks>
    private void DrawWithoutTarget(ArFrame ar, GearsetDto set, int index)
    {
        var name = string.IsNullOrWhiteSpace(set.Name) ? string.Empty : $" · {set.Name}";

        // Three reasons, and the third one arrived with the rule that stops this side guessing between
        // gearsets it cannot tell apart. Such a set has a target and cannot be matched to it, so it lands
        // in this list for want of a claim; telling that player to pin a target would send them to do
        // something they already did. A wrong remedy is worse than none, which is why the three are told
        // apart at all. That third one names no single cause any more: two sets sharing a job and a name
        // is one way in, a copy the server has not been told about is another, and a push that disagreed
        // with what was remembered is a third. Only the first is ended by renaming.
        // One short line in view; the longer why behind the "?", by the rule for explanations on these pages.
        (string Reason, string? Help) why = _bis.AmbiguousLive.Contains(set.GearIndex)
            ? (T(LocKeys.BisUnattributedShort), T(LocKeys.BisUnattributed))
            : JobMap.HasBisCatalogue(set.Job, _jobTable())
                ? (T(LocKeys.BisNoTarget), null)
                : (T(LocKeys.BisNoCatalogue), T(LocKeys.BisNoCatalogueHint));

        ar.Heading($"#{index + 1} {set.Job}{name}");
        ar.Paragraph(why.Reason);
        if (why.Help is { } help)
        {
            ImGui.SameLine();
            ar.HelpMarker(help);
        }

        ar.Divider();
    }

    private bool Included(SlotComparison slot)
    {
        var complete = slot.IsComplete;
        var materiaIssue = slot.Status == SlotMatch.Match && !complete;
        return _config.BisFilter switch
        {
            1 => !complete,
            2 => materiaIssue,
            _ => true,
        };
    }

    /// <summary>
    /// The state of a slot: done = fully BiS, <b>partly = the item is correct but the materia is off</b>,
    /// <b>wrong = the item itself is wrong or the slot is empty</b>. This lets the user tell "just needs
    /// materia" apart from "wrong gear piece" at a glance, by icon and colour. The right piece in NQ where the
    /// target wants HQ is partly too: the item is right, one step is left.
    /// </summary>
    private static GearMark SlotMark(SlotComparison slot) =>
        slot.IsComplete ? GearMark.Done : slot.Status == SlotMatch.Match ? GearMark.Partly : GearMark.Wrong;

    /// <summary>
    /// The set's title: the position the player sees, which is one more than the index everything else counts
    /// with. The API and the game module count gearsets from zero, the gearset list shows them from one. A row
    /// with no gearset in game gets no number at all rather than its stored one, which for a hand-made row is a
    /// band value like 1000 and for a parked row is where it used to sit. The heading draws the text as it is,
    /// so a percent sign in a target name from the server stays one.
    /// </summary>
    private string SetTitle(GearsetComparison comparison)
    {
        var name = string.IsNullOrEmpty(comparison.Name) ? string.Empty : $" · {comparison.Name}";
        return comparison.HasLiveGearset
            ? $"#{_bis.DisplayIndex(comparison) + 1} {comparison.Job}{name}"
            : $"{comparison.Job}{name}";
    }

    /// <summary>The set's title and its progress: complete, or how many slots match.</summary>
    private void DrawSetHeader(ArFrame ar, GearsetComparison comparison)
    {
        ar.Heading(SetTitle(comparison));
        // A held gearset still shows numbers, because it gets the job default target like any new row. The
        // marker is what keeps those numbers from looking settled while the question is open.
        if (_bis.IsProvisional(comparison))
        {
            ar.Badge("?", BadgeState.Wait, compact: true);
            ar.Tooltip(T(LocKeys.BisProvisional));
        }

        if (comparison.IsComplete)
        {
            ar.Badge(T(LocKeys.BisComplete), BadgeState.Ok, compact: true);
            return;
        }

        // One line: the bar at one width with its share beside it ("100 %" reserved, so it never jumps), then the
        // count in the body text. The bars of all sets start and end in one column, the count follows them.
        var total = comparison.Slots.Count;
        var matched = comparison.FullyMatchedSlots;
        ImGui.SetNextItemWidth(ar.Px(ProgressWidth));
        ar.ProgressBar(total == 0 ? 1f : (float)matched / total);
        ImGui.SameLine();
        ar.RowText(_localizer.Get(LocKeys.BisSummary, matched, total));
    }

    private void DrawGearset(ArFrame ar, GearsetComparison comparison, List<SlotComparison> slots)
    {
        // A heading and a rule per set rather than a card: with all sets shown the list is long, and a frame
        // around every set would make it heavier, not clearer.
        DrawSetHeader(ar, comparison);

        var target = _bis.TargetGearset(comparison.GearIndex);
        DrawCraftInfo(ar, target);
        foreach (var slot in slots)
        {
            var piece = target?.Items.GetValueOrDefault(slot.Slot);
            var slotTop = ImGui.GetCursorPosY();
            DrawSlot(ar, comparison.GearIndex, slot, piece, piece?.Source ?? target?.Source, target?.IsCraft == true);
            MeasureBlock($"#{comparison.GearIndex} {slot.Slot}", ImGui.GetCursorPosY() - slotTop);
        }

        var needsTop = ImGui.GetCursorPosY();
        DrawSetNeeds(ar, comparison, target);
        MeasureBlock($"#{comparison.GearIndex} needs", ImGui.GetCursorPosY() - needsTop);
        ar.Divider();
    }

    // Temporary diagnostic (2.0 review, round 4): which block of the page changes its height between frames.
    private readonly Dictionary<string, float> _blockHeights = new(StringComparer.Ordinal);

    /// <summary>A line for the log at debug level, for the page-height diagnostic.</summary>
    internal Action<string>? Debug { get; set; }

    private void MeasureBlock(string key, float height)
    {
        if (_blockHeights.TryGetValue(key, out var before) && MathF.Abs(before - height) > 0.5f)
        {
            Debug?.Invoke(string.Create(CultureInfo.InvariantCulture, $"Block height changed: {key} {before:0.0} -> {height:0.0}."));
        }

        _blockHeights[key] = height;
    }

    /// <summary>
    /// What this set still costs in total, folded away until asked for: the tomestones the remaining
    /// purchases add up to (against the balance the plugin pushes), and every upgrade material and raid
    /// book still to collect, each with what is already held.
    /// </summary>
    /// <remarks>
    /// The sum comes from the server's advisor (<c>GET /me/advisor-options</c>) rather than being added
    /// up here, so it can never disagree with the purchase advisor or the web about which route a piece
    /// takes: the book trade counts as the alternative to a savage drop exactly as the advisor ranks it.
    /// The read only fires once the player actually opens the section: with "all sets" shown that would
    /// otherwise be one request per job for a panel nobody looked at.
    /// </remarks>
    private void DrawSetNeeds(ArFrame ar, GearsetComparison comparison, BisGearset? target)
    {
        // No set identity from the server means nothing to ask for. A crafter or gatherer set is not
        // ranked at all: the advisor is about tomestones and raids, and the server refuses it with a 422.
        if (target?.Target is not { Length: > 0 } setTarget || !_advisor.Offers(setTarget))
        {
            return;
        }

        // One section per set: the part after "##" is its identity and not shown.
        if (!ar.Section($"{T(LocKeys.BisNeedsHeading)}##needs{comparison.GearIndex}", defaultOpen: false))
        {
            return;
        }

        var characterId = ParseId(target.CharacterId) ?? _resolveCharacterId(target.CidHash);
        if (characterId is not { } id)
        {
            ar.Paragraph(T(LocKeys.AdvisorNoCharacter));
            return;
        }

        if (!_advisor.TryGetOptions(id, comparison.Job, target.Target, AdvisorSort, out var options) || options is null)
        {
            _ = _advisor.EnsureOptionsAsync(id, comparison.Job, target.Target, comparison.GearIndex, AdvisorSort, CancellationToken.None);
            ar.Caption(T(LocKeys.AdvisorLoadingOptions));
            ar.Skeleton(2);
            return;
        }

        // The server answers this exact question separately from "what does the advised path cost":
        // a bridge piece is a way to the goal, not part of it.
        var tomes = options.TargetNeeds?.Tomes ?? 0;
        var materials = options.TargetNeeds?.Materials ?? [];
        if (tomes <= 0 && materials.Count == 0)
        {
            // "Nothing to get" is only true when the set is actually complete. With slots still open it
            // means the opposite: the remaining pieces have no purchase behind them (an Ultimate weapon
            // is won, not bought), so saying "nothing left" would claim the set was done when it isn't.
            var open = comparison.Slots.Count(s => s.Status != SlotMatch.Match);
            if (open > 0)
            {
                ar.Paragraph(_localizer.Get(open == 1 ? LocKeys.BisNeedsUnknownOne : LocKeys.BisNeedsUnknown, open));
                ImGui.SameLine();
                ar.HelpMarker(T(LocKeys.BisNeedsUnknownHint));
            }
            else
            {
                GearMarks.Line(ar, GearMark.Done, T(LocKeys.BisNeedsNothing));
            }

            return;
        }

        if (tomes > 0)
        {
            DrawTomeLine(ar, tomes, options.TomeBalance, options.WeeklyCap);
        }

        // A material is only useful if you know where it comes from, so warm its sourcing too: the
        // page otherwise only ever asks for gear pieces and the hover would stay empty.
        if (_config.BisShowSourcing && _store.HasKey)
        {
            var unknown = materials.Select(m => m.Id).Where(m => !_obtain.TryGet((int)m, out _)).ToList();
            if (unknown.Count > 0)
            {
                _ = _obtain.PrefetchAsync(unknown, CancellationToken.None);
            }
        }

        foreach (var need in materials.OrderByDescending(n => n.Need - n.Owned))
        {
            // The advisor counted from stored holdings; the game may already know better (a stack
            // bought since the last sync), so take the higher number, the same rule as everywhere else.
            var owned = Math.Max(need.Owned, OwnedNow((int)need.Id));
            var itemId = (int)need.Id;
            var mark = owned >= need.Need ? GearMark.Done : GearMark.Short;
            var count = GearCounts.Of(_localizer, owned, need.Need);
            var slots = need.For is { Count: > 0 } forSlots
                ? string.Join(", ", forSlots.Select(s => _localizer.Get(SlotNames.LocKey(s))))
                : null;

            // A list row: the text centred on the item icon, the count as a value on the right. Naming the slots
            // turns a bare number into something actionable: "3 Twine" says little, "for body, hands and feet"
            // says what it is for. Whether it is enough is the count, and the state line on the hover.
            var clicked = ar.ListItem(new ListEntry($"{_gearSource.GetItemName(itemId)}##need{comparison.GearIndex}_{need.Id}")
            {
                GameIcon = IconOf(itemId),
                GameIconSize = IconSize,
                Subtitle = slots,
                Trailing = count,
            });

            if (BeginTooltip(ar))
            {
                ar.Paragraph(_gearSource.GetItemName(itemId), ar.Style.AccentText);
                GearMarks.Line(ar, mark, count);
                DrawSourcingInTooltip(ar, itemId);
                ar.Caption(T(LocKeys.BisItemHint));
                ar.EndRichTooltip();
            }

            if (clicked)
            {
                _linkItem(itemId);
            }

            ItemMenu(ar, itemId, $"##needmenu{comparison.GearIndex}_{need.Id}");
        }
    }

    /// <summary>The tomestone total, what is banked against it, and how many capped weeks are left.</summary>
    private void DrawTomeLine(ArFrame ar, int needed, int balance, int weeklyCap)
    {
        var line = _localizer.Get(LocKeys.BisNeedsTomes, GearCounts.Of(_localizer, balance, needed));
        var missing = needed - balance;
        if (missing <= 0)
        {
            GearMarks.Line(ar, GearMark.Done, $"{line} · {T(LocKeys.BisNeedsCovered)}");
            return;
        }

        var weeks = weeklyCap > 0 ? (int)Math.Ceiling(missing / (double)weeklyCap) : 0;
        var suffix = weeks > 0
            ? $" · {_localizer.Get(LocKeys.BisNeedsShort, missing)} · {_localizer.Get(weeks == 1 ? LocKeys.BisNeedsWeeksOne : LocKeys.BisNeedsWeeks, weeks)}"
            : $" · {_localizer.Get(LocKeys.BisNeedsShort, missing)}";
        GearMarks.Line(ar, GearMark.Short, line + suffix);
    }

    /// <summary>The live in-game count, used only to beat a stale server number (never to replace it).</summary>
    private int OwnedNow(int itemId) => _world.OwnedCount((uint)itemId);

    private static long? ParseId(string? value) => long.TryParse(value, out var id) && id > 0 ? id : null;

    /// <summary>
    /// Aggregates, across the shown sets, the BiS items you don't yet own (not equipped and not in
    /// your inventory/armoury) and the missing materia you don't own: a single de-duplicated
    /// "shopping list". Each row keeps the link/copy actions.
    /// </summary>
    private void DrawShoppingList(ArFrame ar, IEnumerable<GearsetComparison> scoped)
    {
        var items = new Dictionary<int, (string? Source, SortedSet<string> Jobs)>();
        var materia = new Dictionary<int, int>();

        foreach (var comparison in scoped)
        {
            var target = _bis.TargetGearset(comparison.GearIndex);
            foreach (var slot in comparison.Slots)
            {
                if (slot.TargetItemId > 0 && slot.Status != SlotMatch.Match && !_gearSource.OwnsItem(slot.TargetItemId))
                {
                    if (!items.TryGetValue(slot.TargetItemId, out var entry))
                    {
                        var source = target?.Items.GetValueOrDefault(slot.Slot)?.Source ?? target?.Source;
                        entry = (source, new SortedSet<string>(StringComparer.Ordinal));
                        items[slot.TargetItemId] = entry;
                    }

                    entry.Jobs.Add(comparison.Job);
                }

                foreach (var materiaId in slot.MissingMateria)
                {
                    if (!_gearSource.OwnsItem(materiaId))
                    {
                        materia[materiaId] = materia.GetValueOrDefault(materiaId) + 1;
                    }
                }
            }
        }

        if (items.Count == 0 && materia.Count == 0)
        {
            ar.EmptyState(T(LocKeys.BisShoppingList), T(LocKeys.BisShoppingEmpty), FontAwesomeIcon.CheckCircle);
            return;
        }

        // Group the items by the set of jobs that need them, so a long all-sets list is structured by
        // class: shared pieces collapse under a combined header (e.g. "PLD · WAR · DRK · GNB"), the
        // rest under their single class. Multi-class groups first, then alphabetical.
        var groups = items
            .GroupBy(kv => string.Join(" · ", kv.Value.Jobs))
            .OrderByDescending(g => g.First().Value.Jobs.Count)
            .ThenBy(g => g.Key, StringComparer.Ordinal);

        foreach (var group in groups)
        {
            ar.Heading(group.Key);
            foreach (var kv in group.OrderByDescending(kv => _gearSource.GetItemLevel(kv.Key)))
            {
                DrawShoppingItem(ar, kv.Key, kv.Value.Source);
            }

            ar.Gap();
        }

        if (materia.Count > 0)
        {
            ar.Heading(T(LocKeys.BisShoppingMateria));
            foreach (var (materiaId, count) in materia.OrderByDescending(kv => kv.Value))
            {
                DrawShoppingItem(ar, materiaId, null, count);
            }
        }
    }

    private void DrawShoppingItem(ArFrame ar, int itemId, string? source, int count = 0)
    {
        // Materia rows (count > 0) say how many are needed, in the pages' one count form; gear rows show the
        // item level + source.
        var detail = count > 0
            ? $" · {GearCounts.Needed(_localizer, count)}"
            : $" · iLvl\u00A0{_gearSource.GetItemLevel(itemId)}{(string.IsNullOrEmpty(source) ? string.Empty : $" · {SourceLabel(source)}")}";

        // One line per row here, so a goal is named at its end rather than below it.
        var goal = _goalActions.MarkFor(itemId) is { } mark ? $"  ·  {mark}" : string.Empty;
        ar.ItemLabel(IconOf(itemId), $"{_gearSource.GetItemName(itemId)}{detail}{goal}");
        ItemActions(ar, itemId, $"##shop{itemId}", named: true);
    }

    /// <summary>Renders one gearset as a character-screen-style two-column icon grid.</summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="comparison">The set to draw.</param>
    private void DrawGrid(ArFrame ar, GearsetComparison comparison)
    {
        DrawSetHeader(ar, comparison);

        var bySlot = new Dictionary<string, SlotComparison>(StringComparer.Ordinal);
        foreach (var slot in comparison.Slots)
        {
            bySlot[slot.Slot] = slot;
        }

        var target = _bis.TargetGearset(comparison.GearIndex);
        DrawCraftInfo(ar, target);

        // Room between the progress bar and the tiles (the in-game review of 2.0).
        ar.Space(Spacing.Section);

        // Four columns per row: [left icon][left name + materia]   [right icon][right name + materia].
        // The two detail columns stretch, which gives the room in the middle/right for the text. A table, not
        // the library's gear slots: those show the slot's item and a mark, but not the materia still to socket,
        // the goal under a piece, or the sourcing on the hover.
        if (ImGui.BeginTable($"##grid{comparison.GearIndex}", 4, ImGuiTableFlags.PadOuterX))
        {
            ImGui.TableSetupColumn("li", ImGuiTableColumnFlags.WidthFixed, ar.Px(TileSize));
            ImGui.TableSetupColumn("ld", ImGuiTableColumnFlags.WidthStretch);
            ImGui.TableSetupColumn("ri", ImGuiTableColumnFlags.WidthFixed, ar.Px(TileSize));
            ImGui.TableSetupColumn("rd", ImGuiTableColumnFlags.WidthStretch);

            foreach (var (left, right) in GridRows)
            {
                ImGui.TableNextRow();
                DrawSlotCells(ar, comparison.GearIndex, left, bySlot, target);
                DrawSlotCells(ar, comparison.GearIndex, right, bySlot, target);
            }

            ImGui.EndTable();
        }

        DrawSetNeeds(ar, comparison, target);
        ar.Divider();
    }

    /// <summary>Renders one slot as two table cells: the icon tile and the name + materia detail.</summary>
    private void DrawSlotCells(ArFrame ar, int gearIndex, string slotKey, Dictionary<string, SlotComparison> bySlot, BisGearset? target)
    {
        var found = bySlot.TryGetValue(slotKey, out var item);
        var source = found ? target?.Items.GetValueOrDefault(item.Slot)?.Source ?? target?.Source : null;

        ImGui.TableNextColumn();
        DrawTile(ar, gearIndex, slotKey, found ? item : null, source);

        ImGui.TableNextColumn();
        if (found)
        {
            DrawTileDetail(ar, item);
        }
    }

    private void DrawTile(ArFrame ar, int gearIndex, string slotKey, SlotComparison? slot, string? source)
    {
        var id = $"##tile{gearIndex}_{slotKey}";
        if (slot is not { } item)
        {
            // Absent slot (e.g. no off-hand for this job): a dimmed placeholder so the rows line up.
            ar.GameTile(id, null, new GameTileMarks { Unavailable = true }, TileSize);
            return;
        }

        var clicked = ar.GameTile(id, IconOf(item.TargetItemId), new GameTileMarks { Wash = GearMarks.Color(ar, SlotMark(item)) }, TileSize);
        if (BeginTooltip(ar))
        {
            DrawTileTooltip(ar, item, source);
            ar.EndRichTooltip();
        }

        if (clicked)
        {
            _linkItem(item.TargetItemId);
        }

        ItemMenu(ar, item.TargetItemId, id);
    }

    /// <summary>The detail next to a grid tile: the item name with its state, plus the materia still to socket.</summary>
    private void DrawTileDetail(ArFrame ar, SlotComparison item)
    {
        GearMarks.Line(ar, SlotMark(item), _gearSource.GetItemName(item.TargetItemId));
        if (_goalActions.MarkFor(item.TargetItemId) is { } goal)
        {
            ar.Paragraph(goal, ar.Style.AccentText);
        }

        // The materia still to socket, as small sockets (name on hover). The full wrong/missing
        // breakdown stays in the tile's hover tooltip to keep the grid uncluttered.
        if (item.MissingMateria.Count == 0)
        {
            return;
        }

        ar.MateriaSlots([.. item.MissingMateria.Select(m => new MateriaSlot(IconOf(m), _gearSource.GetItemName(m)))], 20f);
    }

    private void DrawTileTooltip(ArFrame ar, SlotComparison slot, string? source)
    {
        var slotName = _localizer.Get(SlotNames.LocKey(slot.Slot));
        var sourceSuffix = string.IsNullOrEmpty(source) ? string.Empty : $" · {SourceLabel(source)}";
        GearMarks.Line(ar, SlotMark(slot), $"{slotName}: {_gearSource.GetItemName(slot.TargetItemId)} · iLvl\u00A0{_gearSource.GetItemLevel(slot.TargetItemId)}{sourceSuffix}");

        if (slot.Status == SlotMatch.ItemDiffers && slot.CurrentItemId is { } currentId && currentId > 0)
        {
            ar.Paragraph(_localizer.Get(LocKeys.BisYouHave, $"{_gearSource.GetItemName(currentId)} · iLvl\u00A0{_gearSource.GetItemLevel(currentId)}"));
        }

        if (slot.HqMissing)
        {
            GearMarks.Line(ar, GearMark.Partly, T(LocKeys.BisHqMissing));
        }

        if (slot.ExtraMateria.Count > 0)
        {
            GearMarks.Line(ar, GearMark.Wrong, _localizer.Get(LocKeys.BisMateriaWrong, MateriaNames(slot.ExtraMateria)));
        }

        if (slot.MissingMateria.Count > 0)
        {
            var names = MateriaNames(slot.MissingMateria);
            if (slot.Status == SlotMatch.Match)
            {
                GearMarks.Line(ar, GearMark.Partly, _localizer.Get(LocKeys.BisMateriaMissing, names));
            }
            else
            {
                ar.Paragraph(_localizer.Get(LocKeys.BisMateriaList, names));
            }
        }

        DrawSourcingInTooltip(ar, slot.TargetItemId, slot.CurrentItemId ?? 0);
        ar.Caption(T(LocKeys.BisItemHint));
    }

    private void DrawSlot(ArFrame ar, int gearIndex, SlotComparison slot, ItemDto? piece, string? source, bool craft)
    {
        DrawIcon(ar, slot.TargetItemId, IconSize);
        ImGui.SameLine();
        // The block centred on the icon before it, or level with its top when taller (ArsenalUI 1.3).
        var beside = ar.Beside($"slot{gearIndex}.{slot.Slot}");

        var slotName = _localizer.Get(SlotNames.LocKey(slot.Slot));
        var sourceSuffix = string.IsNullOrEmpty(source) ? string.Empty : $" · {SourceLabel(source)}";
        var hq = piece?.Hq == true ? $" {T(LocKeys.BisHq)}" : string.Empty;
        var line = $"{slotName}: {_gearSource.GetItemName(slot.TargetItemId)}{hq} · iLvl\u00A0{_gearSource.GetItemLevel(slot.TargetItemId)}{sourceSuffix}";

        // The materia of a piece that is not worn yet are its plan, not a difference to fix: they made the list
        // heavy (a line of names under every wrong slot) and now sit in the line's hover. Only a difference on the
        // worn piece stays in view.
        var planned = !craft && slot.Status != SlotMatch.Match ? slot.MissingMateria : [];
        GearMarks.Line(ar, SlotMark(slot), line);
        ItemActions(ar, slot.TargetItemId, $"##slot{gearIndex}_{slot.Slot}", slot.CurrentItemId ?? 0, planned);

        ImGui.Indent(ar.Px(16f));

        // The target is a goal already: say so right under it (the operator, 2026-11-29).
        if (_goalActions.MarkFor(slot.TargetItemId) is { } goal)
        {
            ar.Paragraph(goal, ar.Style.AccentText);
        }

        if (slot.Status == SlotMatch.ItemDiffers && slot.CurrentItemId is { } currentId && currentId > 0)
        {
            ar.Paragraph(_localizer.Get(LocKeys.BisYouHave, $"{_gearSource.GetItemName(currentId)} · iLvl\u00A0{_gearSource.GetItemLevel(currentId)}"));
        }

        if (slot.HqMissing)
        {
            GearMarks.Line(ar, GearMark.Partly, T(LocKeys.BisHqMissing));
        }

        // A crafter piece's materia are a melding plan, and the order is the plan: guaranteed slots first,
        // then the overmelds. Whether a slot is done is decided by the web's rule, never by the order.
        if (craft && piece is { Materia.Count: > 0 })
        {
            DrawMeldPlan(ar, slot, piece);
        }
        else if (slot.Status == SlotMatch.Match)
        {
            if (slot.ExtraMateria.Count > 0)
            {
                DrawMateria(ar, LocKeys.BisMateriaWrong, slot.ExtraMateria, GearMark.Wrong);
            }

            if (slot.MissingMateria.Count > 0)
            {
                DrawMateria(ar, LocKeys.BisMateriaMissing, slot.MissingMateria, GearMark.Partly);
            }
        }

        ImGui.Unindent(ar.Px(16f));
        beside.Dispose();
    }

    /// <summary>
    /// What an item line answers to: hover (how to get it), left-click (a clickable item link in the local chat
    /// log), right-click (copy the name, the vendor on the map, the goal entries), so the user can paste it
    /// anywhere (FC/party chat, Discord, the marketboard search).
    /// </summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="itemId">The item the line names.</param>
    /// <param name="id">The id of its right-click menu.</param>
    /// <param name="equippedItemId">The piece worn in its slot, or 0.</param>
    /// <param name="materia">The piece's planned materia, named at the top of the hover; empty for none.</param>
    /// <param name="named">Whether the hover starts with the item's icon and name, for a line that does not stand under one.</param>
    private void ItemActions(ArFrame ar, int itemId, string id, int equippedItemId = 0, IReadOnlyList<int>? materia = null, bool named = false)
    {
        var clicked = ImGui.IsItemClicked(ImGuiMouseButton.Left);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        }

        if (BeginTooltip(ar))
        {
            // The shopping list's hover began with a bare rule above the ways to get it (2.0 review, round 4).
            if (named)
            {
                ar.IconLabel(_gearSource.GetItemName(itemId), gameIcon: IconOf(itemId), color: ar.Style.AccentText);
            }

            if (materia is { Count: > 0 })
            {
                ar.Paragraph(_localizer.Get(LocKeys.BisMateriaList, MateriaNames(materia)));
            }

            DrawSourcingInTooltip(ar, itemId, equippedItemId);
            ar.Caption(T(LocKeys.BisItemHint));
            ar.EndRichTooltip();
        }

        if (clicked)
        {
            _linkItem(itemId);
        }

        ItemMenu(ar, itemId, id);
    }

    /// <summary>The right-click menu of an item: copy its name, its vendor on the map, the goal entries.</summary>
    private void ItemMenu(ArFrame ar, int itemId, string id)
    {
        if (!ar.BeginContextMenu(id))
        {
            return;
        }

        if (ar.MenuItem(T(LocKeys.BisCopyName), FontAwesomeIcon.Copy))
        {
            ImGui.SetClipboardText(_gearSource.GetItemName(itemId));
        }

        // "Show NPC on map" when this piece is bought from a mappable vendor.
        if (_config.BisShowSourcing && _obtain.TryGet(itemId, out var info))
        {
            _sourcing.DrawMapMenuItem(ar, info?.Routes);
        }

        _goalActions.DrawMenuItems(ar, itemId);
        ar.EndMenu();
    }

    /// <summary>Renders the obtain steps for an item inside an already-open tooltip, if enabled and cached.</summary>
    private void DrawSourcingInTooltip(ArFrame ar, int itemId, int equippedItemId = 0)
    {
        if (_config.BisShowSourcing && _obtain.TryGet(itemId, out var info) && info?.Routes is { Count: > 0 } routes)
        {
            ar.Divider();
            _sourcing.Draw(ar, info.Source, routes, equippedItemId);
        }
    }

    /// <summary>
    /// Opens a tooltip on the item before it, at one width. A tooltip sizes itself to its content while the
    /// state lines and paragraphs in it wrap at the width it has, so the floor gives it that width.
    /// </summary>
    private static bool BeginTooltip(ArFrame ar)
    {
        if (!ar.BeginRichTooltip(TooltipWidth))
        {
            return false;
        }

        ImGui.Dummy(new Vector2(ar.Px(TooltipWidth), 0f));
        return true;
    }

    /// <summary>
    /// A crafter piece's materia in slot order, as the web shows them: "Slot 1", "Slot 2", "Overmeld 1",
    /// each marked as matching or differing once the piece is worn, and plain while it is not.
    /// </summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="slot">The slot's comparison, with <see cref="SlotComparison.Melds"/> when the piece is worn.</param>
    /// <param name="piece">The target piece.</param>
    private void DrawMeldPlan(ArFrame ar, SlotComparison slot, ItemDto piece)
    {
        var worn = slot.Melds is not null;
        if (!worn)
        {
            ar.Paragraph(T(LocKeys.BisMeldPlan));
        }

        // The guaranteed slots come from the same table the web computes with; without a row every slot is
        // a plain "Slot n", which is still the right order.
        var row = _bis.CraftTables?.Items.GetValueOrDefault(piece.Id.ToString(CultureInfo.InvariantCulture));
        var guaranteed = row?.Slots ?? piece.Materia.Count;
        for (var i = 0; i < piece.Materia.Count; i++)
        {
            var want = piece.Materia[i];
            var meld = worn && i < slot.Melds!.Count ? slot.Melds[i] : default;
            var label = i < guaranteed
                ? _localizer.Get(LocKeys.BisMeldSlot, i + 1)
                : _localizer.Get(LocKeys.BisMeldOver, i - guaranteed + 1);

            ImGui.BeginGroup();
            ar.ItemLabel(IconOf(want), $"{label}: {_gearSource.GetItemName(want)}");
            if (worn)
            {
                ImGui.SameLine();
                ar.Badge(T(meld.Filled ? LocKeys.BisMeldRight : LocKeys.BisMeldDifferent), meld.Filled ? BadgeState.Ok : BadgeState.Partly, compact: true);
            }

            ImGui.EndGroup();

            if (!worn)
            {
                continue;
            }

            var now = meld.Worn == 0 ? T(LocKeys.BisMeldEmpty) : _gearSource.GetItemName(meld.Worn);
            if (!meld.Filled)
            {
                ar.Tooltip(_localizer.Get(LocKeys.BisMeldDiffTip, now, _gearSource.GetItemName(want)));
            }
            else if (meld.Worn != want)
            {
                ar.Tooltip(_localizer.Get(LocKeys.BisMeldEnoughTip, now, _gearSource.GetItemName(want)));
            }
        }
    }

    /// <summary>
    /// What a crafter or gatherer set is: its level and source with a link, the slots that carry newer
    /// pieces from the game, and the stats it adds up to. Nothing for a combat set.
    /// </summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="target">The target, or <see langword="null"/>.</param>
    /// <remarks>
    /// The level and the set's name are put together here in the player's language from the numbers;
    /// the server's <c>level_name</c> and <c>target_name</c> are English. The source's name and link come
    /// from the data and are never hard-coded, and a set built from the game names the set it was built
    /// from, as the web does.
    /// </remarks>
    private void DrawCraftInfo(ArFrame ar, BisGearset? target)
    {
        if (target?.Craft is not { } craft)
        {
            return;
        }

        var level = craft.Level switch
        {
            3 => T(LocKeys.BisCraftLevelHigh),
            2 => T(LocKeys.BisCraftLevelMid),
            1 => T(LocKeys.BisCraftLevelBudget),
            _ => craft.LevelName ?? string.Empty,
        };

        var fromGame = string.Equals(craft.Source?.Id, CraftSource.GameId, StringComparison.Ordinal);
        string title;
        if (fromGame && craft.BasedOn is { } based)
        {
            title = _localizer.Get(LocKeys.BisCraftNewer, level, based.Source?.Name ?? string.Empty, based.Patch ?? string.Empty);
        }
        else if (fromGame)
        {
            title = $"{level} · {T(LocKeys.BisCraftSourceGame)}";
        }
        else
        {
            var patch = string.IsNullOrEmpty(craft.Patch) ? string.Empty : $" ({craft.Patch})";
            title = $"{level} · {craft.Source?.Name}{patch}";
        }

        // The set's heading names the target already; where it says the same, the line would only repeat it.
        title = CollapseSpaces(title);
        if (!string.Equals(title, CollapseSpaces(target.TargetName ?? string.Empty), StringComparison.OrdinalIgnoreCase))
        {
            ar.Paragraph(title);
        }

        var attribution = craft.Attribution;
        var linked = false;
        if (attribution?.Url is { Length: > 0 } sourceUrl)
        {
            ar.RowText(T(LocKeys.BisCraftSource), ar.Style.TextMuted);
            ImGui.SameLine();
            Link(ar, attribution.Name ?? sourceUrl, sourceUrl);
            linked = true;
        }

        if (craft.SetUrl is { Length: > 0 } setUrl)
        {
            if (linked)
            {
                ImGui.SameLine();
            }

            Link(ar, T(LocKeys.BisCraftOpenSet), setUrl);
        }

        if (craft.BasedOn is { } basedOn && craft.Swapped.Count > 0)
        {
            var set = CollapseSpaces($"{basedOn.Source?.Name} {basedOn.Patch}");
            var slots = string.Join(", ", craft.Swapped.Select(s => _localizer.Get(SlotNames.LocKey(s))));
            ar.Paragraph(_localizer.Get(LocKeys.BisCraftBasedOn, set, slots));
        }

        if (craft.Totals.Count > 0)
        {
            var stats = string.Join(" · ", OrderedTotals(craft).Select(t => $"{_gearSource.GetBaseParamName(t.Param)} {t.Value}"));
            ar.Paragraph($"{_localizer.Get(LocKeys.BisCraftTotals, stats)}. {T(LocKeys.BisCraftNoFood)}");
        }
    }

    /// <summary>The family's own stats first, in the web's order, then anything else by id.</summary>
    private static IEnumerable<(int Param, int Value)> OrderedTotals(CraftBlock craft)
    {
        int[] order = string.Equals(craft.Family, "gatherer", StringComparison.Ordinal) ? [72, 73, 10] : [70, 71, 11];
        var totals = craft.Totals
            .Select(kv => (Ok: int.TryParse(kv.Key, out var p), Param: p, kv.Value))
            .Where(t => t.Ok)
            .ToList();

        return totals
            .OrderBy(t => Array.IndexOf(order, t.Param) is var i and >= 0 ? i : order.Length + t.Param)
            .Select(t => (t.Param, t.Value));
    }

    private static string CollapseSpaces(string text) =>
        string.Join(' ', text.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    /// <summary>A link to a website: the url on hover, opened in the browser on a click (http(s) only, guarded by the caller).</summary>
    private void Link(ArFrame ar, string text, string url)
    {
        if (ar.Link($"{text}##{url}", LinkKind.External, url))
        {
            _openLink(url);
        }
    }

    /// <summary>
    /// A materia difference on the worn piece, compact: the state and its label, then the materia as sockets.
    /// The names are on the hover of the label and of each socket, so they stay one move away without filling
    /// the list with a row of long names under every slot (the in-game review of 2.0).
    /// </summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="labelKey">The label's key, with one placeholder for the names.</param>
    /// <param name="materiaItemIds">The materia item ids.</param>
    /// <param name="mark">The state the label is drawn in.</param>
    private void DrawMateria(ArFrame ar, string labelKey, IReadOnlyList<int> materiaItemIds, GearMark mark)
    {
        // A state line: the half diamond for materia still to socket on the right piece, the cross for the wrong
        // ones, the same marks the library draws for these states everywhere.
        GearMarks.Line(ar, mark, _localizer.Get(labelKey, string.Empty).TrimEnd());
        ar.Tooltip(_localizer.Get(labelKey, MateriaNames(materiaItemIds)));
        ImGui.SameLine();
        ar.MateriaSlots([.. materiaItemIds.Select(m => new MateriaSlot(IconOf(m), _gearSource.GetItemName(m)))], 20f);
    }

    /// <summary>The materia's names, in their order, for a hover.</summary>
    private string MateriaNames(IReadOnlyList<int> materiaItemIds) => string.Join(", ", materiaItemIds.Select(_gearSource.GetItemName));

    private void DrawIcon(ArFrame ar, int itemId, float size)
    {
        var iconId = IconOf(itemId);
        if (iconId == 0)
        {
            ImGui.Dummy(new Vector2(ar.Px(size)));
            return;
        }

        ar.GameIcon(iconId, size);
    }

    private uint IconOf(int itemId) => itemId > 0 ? _gearSource.GetItemIconId(itemId) : 0;

    private string SourceLabel(string source)
    {
        var key = SourceNames.LocKey(source);
        return key is not null ? _localizer.Get(key) : char.ToUpperInvariant(source[0]) + source[1..];
    }

    private (string Text, CalloutKind Kind)? StatusMessage() => _bis.Status switch
    {
        BisFetchStatus.NotConnected => (T(LocKeys.PushNotConnected), CalloutKind.Info),
        BisFetchStatus.NotLoggedIn => (T(LocKeys.PushNotLoggedIn), CalloutKind.Info),
        BisFetchStatus.Forbidden => (T(LocKeys.BisReconnect), CalloutKind.Warning),
        BisFetchStatus.Empty or BisFetchStatus.NotFound => (T(LocKeys.BisNone), CalloutKind.Info),
        BisFetchStatus.Error => (PushReportFormatter.ErrorMessage(_bis.LastErrorKind, _localizer), CalloutKind.Error),
        _ => null,
    };
}
