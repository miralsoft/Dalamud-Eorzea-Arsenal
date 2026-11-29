using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;
using EorzeaArsenal.Core;
using EorzeaArsenal.Gear;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;
using EorzeaArsenal.Plugin.Configuration;
using EorzeaArsenal.Plugin.Gear;
using EorzeaArsenal.Plugin.Services;

namespace EorzeaArsenal.Plugin.UI;

/// <summary>
/// The "gear vs BiS" window: per-slot comparison with item icons + names, item level, source and
/// the wrong/missing materia, with scope (current gearset / all) and filter (all / incomplete /
/// materia issues). Holds no domain logic (R11); reads cached comparisons from
/// <see cref="BisService"/> and resolves names/icons via <see cref="GameGearSource"/>.
/// </summary>
public sealed class BisWindow : Window
{
    private const float IconSize = 34f;
    private const float TileSize = 48f;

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

    private static readonly Vector4 Accent = new(0.62f, 0.82f, 1f, 1f);
    private static readonly Vector4 Muted = new(0.78f, 0.80f, 0.85f, 1f);
    private static readonly Vector4 Green = new(0.45f, 0.82f, 0.45f, 1f);
    private static readonly Vector4 Red = new(0.92f, 0.45f, 0.45f, 1f);
    private static readonly Vector4 Orange = new(0.96f, 0.62f, 0.22f, 1f);

    private readonly PluginConfig _config;
    private readonly ConfigStore _store;
    private readonly Localizer _localizer;
    private readonly BisService _bis;
    private readonly GameGearSource _gearSource;
    private readonly ITextureProvider _textures;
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

    /// <summary>Creates the BiS window.</summary>
    /// <param name="config">Live config.</param>
    /// <param name="store">Token store.</param>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="bis">The shared BiS service (cache + comparison).</param>
    /// <param name="gearSource">Resolves item names, item levels and icons.</param>
    /// <param name="textures">Loads game icons.</param>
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
    public BisWindow(
        PluginConfig config,
        ConfigStore store,
        Localizer localizer,
        BisService bis,
        GameGearSource gearSource,
        ITextureProvider textures,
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
        : base("Eorzea Arsenal###EorzeaArsenalBis")
    {
        _config = config;
        _store = store;
        _localizer = localizer;
        _bis = bis;
        _gearSource = gearSource;
        _textures = textures;
        _obtain = obtain;
        _advisor = advisor;
        _world = world;
        _sourcing = new SourcingView(localizer, world, obtain, holdings);
        _save = save;
        _linkItem = linkItem;
        _resolveCharacterId = resolveCharacterId;
        _jobTable = jobTable;
        _openLink = openLink;
        _goalActions = goalActions;

        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(460, 360),
            MaximumSize = new Vector2(1000, 1600),
        };
    }

    private string T(string key) => _localizer.Get(key);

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

    /// <summary>Renders the obtain steps for an item inside an already-open tooltip, if enabled and cached.</summary>
    private void DrawSourcingInTooltip(int itemId, int equippedItemId = 0)
    {
        if (_config.BisShowSourcing && _obtain.TryGet(itemId, out var info) && info?.Routes is { Count: > 0 } routes)
        {
            ImGui.Separator();
            _sourcing.DrawBody(info.Source, routes, equippedItemId);
            ImGui.Spacing();
        }
    }

    /// <inheritdoc />
    public override void OnOpen()
    {
        // Load fresh BiS data when the window is opened, so the user always sees current values.
        if (_config.Enabled && _store.HasKey && !_bis.IsLoading && _bis.IsStale(TimeSpan.FromSeconds(30)))
        {
            _ = Task.Run(() => _bis.RefreshAsync(CancellationToken.None));
        }
    }

    /// <inheritdoc />
    public override void Draw()
    {
        PrefetchObtain();
        DrawToolbar();

        var statusMessage = StatusMessage();
        if (statusMessage is not null)
        {
            ImGui.TextWrapped(statusMessage);
        }

        ImGui.Separator();

        var currentIndex = _gearSource.GetCurrentGearsetIndex();

        // A target no gearset in game answers to is left out of this window entirely. Every view built a
        // comparison out of that nothing: the list said "0 of 11 slots match" with all eleven pieces in
        // red, and the shopping list counted a whole set as still to buy. Both are verdicts about a set
        // that does not exist, and the window is called gear against BiS: with no gear there is no
        // comparison to draw. Nothing is hidden by leaving them out, because that is exactly what the
        // reconciliation window is for, and each of them is already a card or a candidate in it.
        var scoped = _bis.Comparisons
            .Where(c => c.HasLiveGearset)
            .Where(c => _config.BisShowAllSets || c.GearIndex == currentIndex)
            .ToList();

        if (_config.BisShoppingList)
        {
            DrawShoppingList(scoped);
            return;
        }

        // Materialised once: this runs every frame, and the role loop would otherwise walk the list three
        // times over and recompute the same heading decision three times with it.
        var all = scoped;
        var label = RolesPresent(all) > 1;

        // One ordering, two renderers. The grid used to walk the comparisons on its own, which is how it
        // came to be missing both the role groups and every set with no target: switching the view made
        // sets disappear that the list had just been showing.
        var shownAny = false;
        foreach (var role in RoleOrder)
        {
            shownAny |= DrawRoleGroup(role, all, currentIndex, label, _config.BisGridView);
        }

        if (!shownAny && (_bis.Comparisons.Count > 0 || _bis.WithoutTarget.Count > 0))
        {
            ImGui.TextDisabled(T(LocKeys.BisNothingShown));
        }
    }


    /// <summary>
    /// Battle first, then the crafters, then the gatherers. The groups are fixed; the order <i>inside</i> a
    /// group is the player order, because that list is theirs and re-sorting it would hide the position
    /// they navigate by.
    /// </summary>
    private static readonly string[] RoleOrder = [JobMap.RoleCombat, JobMap.RoleHand, JobMap.RoleLand];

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
    /// <param name="role">The role group to draw.</param>
    /// <param name="scoped">The comparisons already narrowed by the current-set filter.</param>
    /// <param name="currentIndex">The gearset the player is wearing.</param>
    /// <param name="label">Whether the group heading is worth drawing at all.</param>
    /// <param name="grid">
    /// Whether a comparison is drawn as the icon grid rather than the per-slot list. The only difference
    /// between the two views: what is in a group, and in which order, is one decision made here.
    /// </param>
    /// <returns>Whether anything was drawn.</returns>
    private bool DrawRoleGroup(
        string role,
        IReadOnlyList<GearsetComparison> scoped,
        int currentIndex,
        bool label,
        bool grid)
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
            ImGui.TextDisabled(T(RoleLabel(role)));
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
                    DrawGrid(comparison);
                    drewSomething = true;
                    continue;
                }

                var slots = comparison.Slots.Where(Included).ToList();
                if (slots.Count == 0)
                {
                    continue;
                }

                DrawGearset(comparison, slots);
                drewSomething = true;
            }
            else if (row.Set is { } set)
            {
                DrawWithoutTarget(set, row.Index);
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
    /// A live gearset with no comparison: named, placed, and told which of the two reasons it is.
    /// </summary>
    /// <param name="set">The live gearset.</param>
    /// <param name="index">Its position in the player list.</param>
    /// <remarks>
    /// The two are not the same sentence. A combat job has lists and simply has none pinned, which the
    /// player can fix in one place; a crafter, a gatherer or a base class has nothing to pin, and saying
    /// "pin one" there sends somebody looking for a page that does not exist. Both are synced either way,
    /// and that is the part worth saying out loud so neither gets reported as a fault.
    /// </remarks>
    private void DrawWithoutTarget(GearsetDto set, int index)
    {
        var name = string.IsNullOrWhiteSpace(set.Name) ? string.Empty : $" · {set.Name}";
        using (ImRaii.PushColor(ImGuiCol.Text, Accent))
        {
            ImGui.TextUnformatted($"#{index + 1} {set.Job}{name}");
        }

        // Three reasons, and the third one arrived with the rule that stops this side guessing between
        // gearsets it cannot tell apart. Such a set has a target and cannot be matched to it, so it lands
        // in this list for want of a claim; telling that player to pin a target would send them to do
        // something they already did. A wrong remedy is worse than none, which is why the three are told
        // apart at all. That third one names no single cause any more: two sets sharing a job and a name
        // is one way in, a copy the server has not been told about is another, and a push that disagreed
        // with what was remembered is a third. Only the first is ended by renaming.
        var reason = _bis.AmbiguousLive.Contains(set.GearIndex)
            ? T(LocKeys.BisUnattributed)
            : JobMap.HasBisCatalogue(set.Job, _jobTable())
                ? T(LocKeys.BisNoTarget)
                : T(LocKeys.BisNoCatalogue);

        ImGui.SameLine();
        ImGui.TextDisabled(reason);
        ImGui.Spacing();
    }

    private void DrawToolbar()
    {
        using (ImRaii.Disabled(_bis.IsLoading || !_store.HasKey || !_config.Enabled))
        {
            if (ImGui.Button(T(LocKeys.BisRefresh)))
            {
                _ = Task.Run(() => _bis.RefreshAsync(CancellationToken.None));
            }
        }

        if (_bis.IsLoading)
        {
            ImGui.SameLine();
            ImGui.TextDisabled(T(LocKeys.BisLoading));
        }

        if (ImGui.RadioButton(T(LocKeys.BisScopeCurrent), !_config.BisShowAllSets))
        {
            _config.BisShowAllSets = false;
            _save();
        }

        ImGui.SameLine();
        if (ImGui.RadioButton(T(LocKeys.BisScopeAll), _config.BisShowAllSets))
        {
            _config.BisShowAllSets = true;
            _save();
        }

        ImGui.SameLine();
        var shopping = _config.BisShoppingList;
        if (ImGui.Checkbox(T(LocKeys.BisShoppingList), ref shopping))
        {
            _config.BisShoppingList = shopping;
            if (shopping)
            {
                _config.BisGridView = false;
            }

            _save();
        }

        ImGui.SameLine();
        var grid = _config.BisGridView;
        if (ImGui.Checkbox(T(LocKeys.BisGridView), ref grid))
        {
            _config.BisGridView = grid;
            if (grid)
            {
                _config.BisShoppingList = false;
            }

            _save();
        }

        // The per-slot filter only applies to the per-set list, not the shopping list or the grid.
        if (_config.BisShoppingList || _config.BisGridView)
        {
            return;
        }

        var filter = Math.Clamp(_config.BisFilter, 0, 2);
        ReadOnlySpan<string> filters = [T(LocKeys.BisFilterAll), T(LocKeys.BisFilterIncomplete), T(LocKeys.BisFilterMateria)];
        ImGui.SetNextItemWidth(220f);
        if (ImGui.Combo(T(LocKeys.BisFilterLabel), ref filter, filters, filters.Length))
        {
            _config.BisFilter = filter;
            _save();
        }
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
    /// The traffic-light status colour for a slot: green = fully BiS, <b>orange = item is correct but
    /// the materia is off</b>, <b>red = the item itself is wrong or the slot is empty</b>. This lets
    /// the user tell "just needs materia" apart from "wrong gear piece" at a glance. The right piece in NQ
    /// where the target wants HQ is orange too: the item is right, one step is left.
    /// </summary>
    private Vector4 StatusColor(SlotComparison slot)
    {
        if (slot.IsComplete)
        {
            return Green;
        }

        return slot.Status == SlotMatch.Match ? Orange : Red;
    }

    private void DrawSetHeader(GearsetComparison comparison)
    {
        // A held gearset still shows numbers, because it gets the job default target like any new row. The
        // marker is what keeps those numbers from looking settled while the question is open.
        var provisional = _bis.IsProvisional(comparison);

        var name = string.IsNullOrEmpty(comparison.Name) ? string.Empty : $" · {comparison.Name}";
        // Unformatted: the target name comes from the server, so a percent sign in it stays one.
        // The position the player sees, which is one more than the index everything else counts with:
        // the API and the game module count gearsets from zero, the gearset list shows them from one.
        // The reconciliation window has added the one for a while; this window never did, so every
        // number in it named the neighbour above. And a row with no gearset in game gets no number at
        // all rather than its stored one, which for a hand-made row is a band value like 1000 and for a
        // parked row is where it used to sit.
        using (ImRaii.PushColor(ImGuiCol.Text, Accent))
        {
            ImGui.TextUnformatted(comparison.HasLiveGearset
                ? $"#{_bis.DisplayIndex(comparison) + 1} {comparison.Job}{name}"
                : $"{comparison.Job}{name}");
        }
        if (provisional)
        {
            ImGui.SameLine();
            ImGui.TextColored(Orange, "?");
            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip(T(LocKeys.BisProvisional));
            }
        }
        ImGui.SameLine();

        var total = comparison.Slots.Count;
        var matched = comparison.FullyMatchedSlots;
        var fraction = total == 0 ? 1f : (float)matched / total;
        var overlay = comparison.IsComplete
            ? T(LocKeys.BisComplete)
            : _localizer.Get(LocKeys.BisSummary, matched, total);
        ImGui.PushStyleColor(ImGuiCol.PlotHistogram, comparison.IsComplete ? Green : Accent);
        ImGui.ProgressBar(fraction, new Vector2(180f, 0f), overlay);
        ImGui.PopStyleColor();
    }

    private void DrawGearset(GearsetComparison comparison, List<SlotComparison> slots)
    {
        DrawSetHeader(comparison);

        var target = _bis.TargetGearset(comparison.GearIndex);
        DrawCraftInfo(target);
        foreach (var slot in slots)
        {
            var piece = target?.Items.GetValueOrDefault(slot.Slot);
            DrawSlot(comparison.GearIndex, slot, piece, piece?.Source ?? target?.Source, target?.IsCraft == true);
        }

        DrawSetNeeds(comparison, target);

        ImGui.Spacing();
        ImGui.Separator();
    }

    /// <summary>
    /// What this set still costs in total, folded away until asked for: the tomestones the remaining
    /// purchases add up to (against the balance the plugin pushes), and every upgrade material and raid
    /// book still to collect, each with what is already held.
    /// </summary>
    /// <remarks>
    /// The sum comes from the server's advisor (<c>GET /me/advisor-options</c>) rather than being added
    /// up here, so it can never disagree with the purchase advisor or the web about which route a piece
    /// takes — the book trade counts as the alternative to a savage drop exactly as the advisor ranks
    /// it. The read only fires once the player actually opens the section: with "all sets" shown that
    /// would otherwise be one request per job for a panel nobody looked at.
    /// </remarks>
    private void DrawSetNeeds(GearsetComparison comparison, BisGearset? target)
    {
        // No set identity from the server means nothing to ask for. A crafter or gatherer set is not
        // ranked at all: the advisor is about tomestones and raids, and the server refuses it with a 422.
        if (target?.Target is not { Length: > 0 } setTarget || !_advisor.Offers(setTarget))
        {
            return;
        }

        if (!ImGui.CollapsingHeader($"{T(LocKeys.BisNeedsHeading)}##needs{comparison.GearIndex}"))
        {
            return;
        }

        var characterId = ParseId(target.CharacterId) ?? _resolveCharacterId(target.CidHash);
        if (characterId is not { } id)
        {
            ImGui.TextDisabled(T(LocKeys.AdvisorNoCharacter));
            return;
        }

        if (!_advisor.TryGetOptions(id, comparison.Job, target.Target, AdvisorSort, out var options) || options is null)
        {
            _ = _advisor.EnsureOptionsAsync(id, comparison.Job, target.Target, comparison.GearIndex, AdvisorSort, CancellationToken.None);
            ImGui.TextDisabled(T(LocKeys.AdvisorLoadingOptions));
            return;
        }

        // The server answers this exact question separately from "what does the advised path cost" —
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
                using (ImRaii.PushColor(ImGuiCol.Text, Muted))
                {
                    ImGui.TextWrapped(_localizer.Get(open == 1 ? LocKeys.BisNeedsUnknownOne : LocKeys.BisNeedsUnknown, open));
                }
            }
            else
            {
                ImGui.TextColored(Green, T(LocKeys.BisNeedsNothing));
            }

            return;
        }

        if (tomes > 0)
        {
            DrawTomeLine(tomes, options.TomeBalance, options.WeeklyCap);
        }

        // A material is only useful if you know where it comes from, so warm its sourcing too — the
        // window otherwise only ever asks for gear pieces and the hover would stay empty.
        if (_config.BisShowSourcing && _store.HasKey)
        {
            var unknown = materials.Select(m => m.Id).Where(id => !_obtain.TryGet((int)id, out _)).ToList();
            if (unknown.Count > 0)
            {
                _ = _obtain.PrefetchAsync(unknown, CancellationToken.None);
            }
        }

        foreach (var need in materials.OrderByDescending(n => n.Need - n.Owned))
        {
            // The advisor counted from stored holdings; the game may already know better (a stack
            // bought since the last sync), so take the higher number — same rule as everywhere else.
            var owned = Math.Max(need.Owned, OwnedNow((int)need.Id));
            var itemId = (int)need.Id;
            var slots = need.For is { Count: > 0 } forSlots
                ? string.Join(", ", forSlots.Select(s => _localizer.Get(SlotNames.LocKey(s))))
                : null;

            DrawIcon(itemId, IconSize);
            if (ImGui.IsItemHovered())
            {
                ImGui.BeginTooltip();
                ImGui.TextColored(Accent, _gearSource.GetItemName(itemId));
                ImGui.TextColored(owned >= need.Need ? Green : Orange, $"{owned}/{need.Need}");
                if (slots is not null)
                {
                    ImGui.TextColored(Muted, slots);
                }

                DrawSourcingInTooltip(itemId);
                ImGui.TextDisabled(T(LocKeys.BisItemHint));
                ImGui.EndTooltip();
            }

            ImGui.SameLine();

            // Naming the slots turns a bare number into something actionable — "3× Twine" says little,
            // "for body, hands and feet" says what it is for.
            var suffix = slots is null ? string.Empty : $"   ·   {slots}";
            ClickableItem(
                owned >= need.Need ? Green : Orange,
                $"{_gearSource.GetItemName(itemId)} · {owned}/{need.Need}{suffix}",
                itemId,
                $"##need{comparison.GearIndex}_{need.Id}");
        }
    }

    /// <summary>The tomestone total, what is banked against it, and how many capped weeks are left.</summary>
    private void DrawTomeLine(int needed, int balance, int weeklyCap)
    {
        var line = _localizer.Get(LocKeys.BisNeedsTomes, needed, balance);
        var missing = needed - balance;
        if (missing <= 0)
        {
            ImGui.TextColored(Green, $"{line} · {T(LocKeys.BisNeedsCovered)}");
            return;
        }

        var weeks = weeklyCap > 0 ? (int)Math.Ceiling(missing / (double)weeklyCap) : 0;
        var suffix = weeks > 0
            ? $" · {_localizer.Get(LocKeys.BisNeedsShort, missing)} · {_localizer.Get(weeks == 1 ? LocKeys.BisNeedsWeeksOne : LocKeys.BisNeedsWeeks, weeks)}"
            : $" · {_localizer.Get(LocKeys.BisNeedsShort, missing)}";
        ImGui.TextColored(Orange, line + suffix);
    }

    /// <summary>The live in-game count, used only to beat a stale server number (never to replace it).</summary>
    private int OwnedNow(int itemId) => _world.OwnedCount((uint)itemId);

    private static long? ParseId(string? value) => long.TryParse(value, out var id) && id > 0 ? id : null;

    /// <summary>The advisor ranking the needs are summed from; the order does not change the total.</summary>
    private const string AdvisorSort = "power";

    /// <summary>
    /// Aggregates, across the shown sets, the BiS items you don't yet own (not equipped and not in
    /// your inventory/armoury) and the missing materia you don't own — a single de-duplicated
    /// "shopping list". Each row keeps the link/copy actions.
    /// </summary>
    private void DrawShoppingList(IEnumerable<GearsetComparison> scoped)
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
            ImGui.TextDisabled(T(LocKeys.BisShoppingEmpty));
            return;
        }

        // Group the items by the set of jobs that need them, so a long all-sets list is structured by
        // class — shared pieces collapse under a combined header (e.g. "PLD · WAR · DRK · GNB"), the
        // rest under their single class. Multi-class groups first, then alphabetical.
        var groups = items
            .GroupBy(kv => string.Join(" · ", kv.Value.Jobs))
            .OrderByDescending(g => g.First().Value.Jobs.Count)
            .ThenBy(g => g.Key, StringComparer.Ordinal);

        foreach (var group in groups)
        {
            ImGui.TextColored(Accent, group.Key);
            foreach (var kv in group.OrderByDescending(kv => _gearSource.GetItemLevel(kv.Key)))
            {
                DrawShoppingItem(kv.Key, kv.Value.Source);
            }

            ImGui.Spacing();
        }

        if (materia.Count > 0)
        {
            ImGui.TextColored(Accent, T(LocKeys.BisShoppingMateria));
            foreach (var (materiaId, count) in materia.OrderByDescending(kv => kv.Value))
            {
                DrawShoppingItem(materiaId, null, count);
            }
        }
    }

    private void DrawShoppingItem(int itemId, string? source, int count = 0)
    {
        DrawIcon(itemId, IconSize);
        ImGui.SameLine();

        // Materia rows (count > 0) show a quantity; gear rows show the item level + source.
        var detail = count > 0
            ? $" ×{count}"
            : $" · iLvl {_gearSource.GetItemLevel(itemId)}{(string.IsNullOrEmpty(source) ? string.Empty : $" · {SourceLabel(source)}")}";
        // One line per row here, so a goal is named at its end rather than below it.
        var goal = _goalActions.MarkFor(itemId) is { } mark ? $"  ·  {mark}" : string.Empty;
        var line = $"{_gearSource.GetItemName(itemId)}{detail}{goal}";
        ClickableItem(Muted, line, itemId, $"##shop{itemId}");
    }

    /// <summary>Renders one gearset as a character-screen-style two-column icon grid.</summary>
    /// <param name="comparison">The set to draw.</param>
    private void DrawGrid(GearsetComparison comparison)
    {
        DrawSetHeader(comparison);

        var bySlot = new Dictionary<string, SlotComparison>(StringComparer.Ordinal);
        foreach (var slot in comparison.Slots)
        {
            bySlot[slot.Slot] = slot;
        }

        var target = _bis.TargetGearset(comparison.GearIndex);
        DrawCraftInfo(target);

        // Four columns per row: [left icon][left name + materia]   [right icon][right name + materia].
        // The two detail columns stretch, which gives the room in the middle/right for the text.
        if (ImGui.BeginTable($"##grid{comparison.GearIndex}", 4, ImGuiTableFlags.PadOuterX))
        {
            ImGui.TableSetupColumn("li", ImGuiTableColumnFlags.WidthFixed, TileSize);
            ImGui.TableSetupColumn("ld", ImGuiTableColumnFlags.WidthStretch);
            ImGui.TableSetupColumn("ri", ImGuiTableColumnFlags.WidthFixed, TileSize);
            ImGui.TableSetupColumn("rd", ImGuiTableColumnFlags.WidthStretch);

            foreach (var (left, right) in GridRows)
            {
                ImGui.TableNextRow();
                DrawSlotCells(comparison.GearIndex, left, bySlot, target);
                DrawSlotCells(comparison.GearIndex, right, bySlot, target);
            }

            ImGui.EndTable();
        }

        DrawSetNeeds(comparison, target);

        ImGui.Spacing();
        ImGui.Separator();
    }

    /// <summary>Renders one slot as two table cells: the bordered icon tile and the name + materia detail.</summary>
    private void DrawSlotCells(int gearIndex, string slotKey, Dictionary<string, SlotComparison> bySlot, BisGearset? target)
    {
        var found = bySlot.TryGetValue(slotKey, out var item);
        var source = found ? target?.Items.GetValueOrDefault(item.Slot)?.Source ?? target?.Source : null;

        ImGui.TableNextColumn();
        DrawTile(gearIndex, slotKey, found ? item : null, source);

        ImGui.TableNextColumn();
        if (found)
        {
            DrawTileDetail(item);
        }
    }

    private void DrawTile(int gearIndex, string slotKey, SlotComparison? slot, string? source)
    {
        var size = new Vector2(TileSize, TileSize);
        var origin = ImGui.GetCursorScreenPos();
        var drawList = ImGui.GetWindowDrawList();

        if (slot is not { } item)
        {
            // Absent slot (e.g. no off-hand for this job): faint placeholder so the rows line up.
            drawList.AddRect(origin, origin + size, ImGui.GetColorU32(Muted with { W = 0.16f }), 4f, ImDrawFlags.RoundCornersAll, 1f);
            ImGui.Dummy(size);
            return;
        }

        DrawIcon(item.TargetItemId, TileSize);
        ImGui.SetCursorScreenPos(origin);
        ImGui.InvisibleButton($"##tile{gearIndex}_{slotKey}", size);

        var color = StatusColor(item);
        drawList.AddRect(origin, origin + size, ImGui.GetColorU32(color), 4f, ImDrawFlags.RoundCornersAll, 2.5f);

        if (ImGui.IsItemHovered())
        {
            DrawTileTooltip(item, source);
        }

        if (ImGui.IsItemClicked(ImGuiMouseButton.Left))
        {
            _linkItem(item.TargetItemId);
        }

        if (ImGui.BeginPopupContextItem($"##tile{gearIndex}_{slotKey}"))
        {
            if (ImGui.Selectable(T(LocKeys.BisCopyName)))
            {
                ImGui.SetClipboardText(_gearSource.GetItemName(item.TargetItemId));
            }

            if (_config.BisShowSourcing && _obtain.TryGet(item.TargetItemId, out var info))
            {
                _sourcing.DrawMapMenuItem(info?.Routes);
            }

            _goalActions.DrawMenuItems(item.TargetItemId);
            ImGui.EndPopup();
        }
    }

    /// <summary>The detail next to a grid tile: the item name plus the materia still to socket (icons).</summary>
    private void DrawTileDetail(SlotComparison item)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, StatusColor(item));
        ImGui.TextWrapped(_gearSource.GetItemName(item.TargetItemId));
        ImGui.PopStyleColor();
        if (_goalActions.MarkFor(item.TargetItemId) is { } goal)
        {
            Wrapped(Accent, goal);
        }

        // The materia still to socket, as small icons (name on hover). The full wrong/missing
        // breakdown stays in the tile's hover tooltip to keep the grid uncluttered.
        var materia = item.MissingMateria;
        if (materia.Count == 0)
        {
            return;
        }

        var iconSize = ImGui.GetTextLineHeight() * 1.3f;
        for (var i = 0; i < materia.Count; i++)
        {
            if (i > 0)
            {
                ImGui.SameLine(0f, 3f);
            }

            DrawIcon(materia[i], iconSize);
            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip(_gearSource.GetItemName(materia[i]));
            }
        }
    }

    private void DrawTileTooltip(SlotComparison slot, string? source)
    {
        ImGui.BeginTooltip();

        var color = StatusColor(slot);
        var slotName = _localizer.Get(SlotNames.LocKey(slot.Slot));
        var sourceSuffix = string.IsNullOrEmpty(source) ? string.Empty : $" · {SourceLabel(source)}";
        ImGui.TextColored(color, $"{slotName}: {_gearSource.GetItemName(slot.TargetItemId)} · iLvl {_gearSource.GetItemLevel(slot.TargetItemId)}{sourceSuffix}");

        if (slot.Status == SlotMatch.ItemDiffers && slot.CurrentItemId is { } currentId && currentId > 0)
        {
            ImGui.TextColored(Muted, _localizer.Get(LocKeys.BisYouHave, $"{_gearSource.GetItemName(currentId)} · iLvl {_gearSource.GetItemLevel(currentId)}"));
        }

        if (slot.HqMissing)
        {
            ImGui.TextColored(Orange, T(LocKeys.BisHqMissing));
        }

        if (slot.ExtraMateria.Count > 0)
        {
            ImGui.TextColored(Red, _localizer.Get(LocKeys.BisMateriaWrong, string.Join(", ", slot.ExtraMateria.Select(_gearSource.GetItemName))));
        }

        if (slot.MissingMateria.Count > 0)
        {
            var key = slot.Status == SlotMatch.Match ? LocKeys.BisMateriaMissing : LocKeys.BisMateriaList;
            ImGui.TextColored(slot.Status == SlotMatch.Match ? Orange : Muted, _localizer.Get(key, string.Join(", ", slot.MissingMateria.Select(_gearSource.GetItemName))));
        }

        DrawSourcingInTooltip(slot.TargetItemId, slot.CurrentItemId ?? 0);

        ImGui.Spacing();
        ImGui.TextDisabled(T(LocKeys.BisItemHint));
        ImGui.EndTooltip();
    }

    private void DrawSlot(int gearIndex, SlotComparison slot, ItemDto? piece, string? source, bool craft)
    {
        DrawIcon(slot.TargetItemId, IconSize);
        ImGui.SameLine();
        ImGui.BeginGroup();

        var color = StatusColor(slot);
        var slotName = _localizer.Get(SlotNames.LocKey(slot.Slot));
        var sourceSuffix = string.IsNullOrEmpty(source) ? string.Empty : $" · {SourceLabel(source)}";
        var hq = piece?.Hq == true ? $" {T(LocKeys.BisHq)}" : string.Empty;
        var line = $"{slotName}: {_gearSource.GetItemName(slot.TargetItemId)}{hq} · iLvl {_gearSource.GetItemLevel(slot.TargetItemId)}{sourceSuffix}";
        ClickableItem(color, line, slot.TargetItemId, $"##slot{gearIndex}_{slot.Slot}", slot.CurrentItemId ?? 0);

        // The target is a goal already: say so right under it (the operator, 2026-11-29).
        if (_goalActions.MarkFor(slot.TargetItemId) is { } goal)
        {
            Wrapped(Accent, $"    {goal}");
        }

        if (slot.Status == SlotMatch.ItemDiffers && slot.CurrentItemId is { } currentId && currentId > 0)
        {
            Wrapped(Muted, $"    {_localizer.Get(LocKeys.BisYouHave, $"{_gearSource.GetItemName(currentId)} · iLvl {_gearSource.GetItemLevel(currentId)}")}");
        }

        if (slot.HqMissing)
        {
            Wrapped(Orange, $"    {T(LocKeys.BisHqMissing)}");
        }

        // A crafter piece's materia are a melding plan, and the order is the plan: guaranteed slots first,
        // then the overmelds. Whether a slot is done is decided by the web's rule, never by the order.
        if (craft && piece is { Materia.Count: > 0 })
        {
            DrawMeldPlan(slot, piece);
            ImGui.EndGroup();
            return;
        }

        if (slot.ExtraMateria.Count > 0)
        {
            DrawMateria(_localizer.Get(LocKeys.BisMateriaWrong, string.Empty), slot.ExtraMateria, Red);
        }

        if (slot.MissingMateria.Count > 0)
        {
            var key = slot.Status == SlotMatch.Match ? LocKeys.BisMateriaMissing : LocKeys.BisMateriaList;
            DrawMateria(_localizer.Get(key, string.Empty), slot.MissingMateria, slot.Status == SlotMatch.Match ? Orange : Muted);
        }

        ImGui.EndGroup();
    }

    /// <summary>
    /// Renders the slot's main line as a hoverable item: left-click prints a clickable item link to
    /// the local chat log (preview), right-click copies the item name to the clipboard so the user
    /// can paste it anywhere (FC/party chat, Discord, the marketboard search).
    /// </summary>
    private void ClickableItem(Vector4 color, string text, int itemId, string id, int equippedItemId = 0)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, color);
        var clicked = ImGui.Selectable(text + id);
        ImGui.PopStyleColor();

        if (ImGui.IsItemHovered())
        {
            ImGui.BeginTooltip();
            DrawSourcingInTooltip(itemId, equippedItemId);
            ImGui.TextDisabled(T(LocKeys.BisItemHint));
            ImGui.EndTooltip();
        }

        if (clicked)
        {
            _linkItem(itemId);
        }

        if (ImGui.BeginPopupContextItem(id))
        {
            if (ImGui.Selectable(T(LocKeys.BisCopyName)))
            {
                ImGui.SetClipboardText(_gearSource.GetItemName(itemId));
            }

            // "Show NPC on map" when this piece is bought from a mappable vendor.
            if (_config.BisShowSourcing && _obtain.TryGet(itemId, out var info))
            {
                _sourcing.DrawMapMenuItem(info?.Routes);
            }

            _goalActions.DrawMenuItems(itemId);
            ImGui.EndPopup();
        }
    }

    /// <summary>
    /// A crafter piece's materia in slot order, as the web shows them: "Slot 1", "Slot 2", "Übermeld 1",
    /// each marked as matching or differing once the piece is worn, and plain while it is not.
    /// </summary>
    /// <param name="slot">The slot's comparison, with <see cref="SlotComparison.Melds"/> when the piece is worn.</param>
    /// <param name="piece">The target piece.</param>
    private void DrawMeldPlan(SlotComparison slot, ItemDto piece)
    {
        var worn = slot.Melds is not null;
        if (!worn)
        {
            ImGui.TextColored(Muted, $"    {T(LocKeys.BisMeldPlan)}");
        }

        // The guaranteed slots come from the same table the web computes with; without a row every slot is
        // a plain "Slot n", which is still the right order.
        var row = _bis.CraftTables?.Items.GetValueOrDefault(piece.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
        var guaranteed = row?.Slots ?? piece.Materia.Count;
        var iconSize = ImGui.GetTextLineHeight();
        for (var i = 0; i < piece.Materia.Count; i++)
        {
            var want = piece.Materia[i];
            var meld = worn && i < slot.Melds!.Count ? slot.Melds[i] : default;
            var color = !worn ? Muted : meld.Filled ? Green : Orange;
            var label = i < guaranteed
                ? _localizer.Get(LocKeys.BisMeldSlot, i + 1)
                : _localizer.Get(LocKeys.BisMeldOver, i - guaranteed + 1);

            ImGui.BeginGroup();
            ImGui.TextColored(color, $"    {label}:");
            ImGui.SameLine();
            DrawIcon(want, iconSize);
            ImGui.SameLine(0f, 3f);
            ImGui.TextColored(color, _gearSource.GetItemName(want));
            if (worn)
            {
                ImGui.SameLine();
                ImGui.TextColored(color, $"· {T(meld.Filled ? LocKeys.BisMeldRight : LocKeys.BisMeldDifferent)}");
            }

            ImGui.EndGroup();

            if (!worn || !ImGui.IsItemHovered())
            {
                continue;
            }

            var now = meld.Worn == 0 ? T(LocKeys.BisMeldEmpty) : _gearSource.GetItemName(meld.Worn);
            if (!meld.Filled)
            {
                ImGui.SetTooltip(_localizer.Get(LocKeys.BisMeldDiffTip, now, _gearSource.GetItemName(want)));
            }
            else if (meld.Worn != want)
            {
                ImGui.SetTooltip(_localizer.Get(LocKeys.BisMeldEnoughTip, now, _gearSource.GetItemName(want)));
            }
        }
    }

    /// <summary>
    /// What a crafter or gatherer set is: its level and source with a link, the slots that carry newer
    /// pieces from the game, and the stats it adds up to. Nothing for a combat set.
    /// </summary>
    /// <param name="target">The target, or <see langword="null"/>.</param>
    /// <remarks>
    /// The level and the set's name are put together here in the player's language from the numbers;
    /// the server's <c>level_name</c> and <c>target_name</c> are English. The source's name and link come
    /// from the data and are never hard-coded, and a set built from the game names the set it was built
    /// from, as the web does.
    /// </remarks>
    private void DrawCraftInfo(BisGearset? target)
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
            Wrapped(Muted, title);
        }

        var attribution = craft.Attribution;
        var linked = false;
        if (attribution?.Url is { Length: > 0 } sourceUrl)
        {
            ImGui.TextColored(Muted, T(LocKeys.BisCraftSource));
            ImGui.SameLine();
            Link(attribution.Name ?? sourceUrl, sourceUrl);
            linked = true;
        }

        if (craft.SetUrl is { Length: > 0 } setUrl)
        {
            if (linked)
            {
                ImGui.SameLine();
                ImGui.TextColored(Muted, "·");
                ImGui.SameLine();
            }

            Link(T(LocKeys.BisCraftOpenSet), setUrl);
        }

        if (craft.BasedOn is { } basedOn && craft.Swapped.Count > 0)
        {
            var set = CollapseSpaces($"{basedOn.Source?.Name} {basedOn.Patch}");
            var slots = string.Join(", ", craft.Swapped.Select(s => _localizer.Get(SlotNames.LocKey(s))));
            Wrapped(Muted, _localizer.Get(LocKeys.BisCraftBasedOn, set, slots));
        }

        if (craft.Totals.Count > 0)
        {
            var stats = string.Join(" · ", OrderedTotals(craft).Select(t => $"{_gearSource.GetBaseParamName(t.Param)} {t.Value}"));
            Wrapped(Muted, $"{_localizer.Get(LocKeys.BisCraftTotals, stats)}. {T(LocKeys.BisCraftNoFood)}");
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

    /// <summary>A text link: the url on hover, opened in the browser on a click (http(s) only, guarded by the caller).</summary>
    private void Link(string text, string url)
    {
        ImGui.TextColored(Accent, text);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            ImGui.SetTooltip(url);
        }

        if (ImGui.IsItemClicked(ImGuiMouseButton.Left))
        {
            _openLink(url);
        }
    }

    /// <summary>Renders a materia label followed by each materia's icon + name inline.</summary>
    private void DrawMateria(string label, IReadOnlyList<int> materiaItemIds, Vector4 color)
    {
        var iconSize = ImGui.GetTextLineHeight();
        ImGui.PushStyleColor(ImGuiCol.Text, color);
        ImGui.TextUnformatted($"    {label.TrimEnd()}");
        ImGui.PopStyleColor();

        foreach (var id in materiaItemIds)
        {
            ImGui.SameLine();
            DrawIcon(id, iconSize);
            ImGui.SameLine(0f, 3f);
            ImGui.PushStyleColor(ImGuiCol.Text, color);
            ImGui.TextUnformatted(_gearSource.GetItemName(id));
            ImGui.PopStyleColor();
        }
    }

    private void DrawIcon(int itemId, float size)
    {
        var iconId = _gearSource.GetItemIconId(itemId);
        if (iconId == 0)
        {
            ImGui.Dummy(new Vector2(size, size));
            return;
        }

        var wrap = _textures.GetFromGameIcon(new GameIconLookup(iconId)).GetWrapOrEmpty();
        ImGui.Image(wrap.Handle, new Vector2(size, size));
    }

    private string SourceLabel(string source)
    {
        var key = SourceNames.LocKey(source);
        return key is not null ? _localizer.Get(key) : char.ToUpperInvariant(source[0]) + source[1..];
    }

    private static void Wrapped(Vector4 color, string text)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, color);
        ImGui.TextWrapped(text);
        ImGui.PopStyleColor();
    }

    private string? StatusMessage() => _bis.Status switch
    {
        BisFetchStatus.NotConnected => T(LocKeys.PushNotConnected),
        BisFetchStatus.NotLoggedIn => T(LocKeys.PushNotLoggedIn),
        BisFetchStatus.Forbidden => T(LocKeys.BisReconnect),
        BisFetchStatus.Empty or BisFetchStatus.NotFound => T(LocKeys.BisNone),
        BisFetchStatus.Error => PushReportFormatter.ErrorMessage(_bis.LastErrorKind, _localizer),
        _ => null,
    };
}
