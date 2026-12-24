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
/// The "Advisor" tab of the Gear page, the purchase advisor ("Kaufberater"): the gear <i>between</i> raid
/// tiers on the way to BiS. Deliberately apart from the BiS tab (BiS is the goal, this is the path to it),
/// and it never surfaces a plan as a gearset.
/// </summary>
/// <remarks>
/// Two views over one set, exactly like the web. <b>Recommendation</b> renders the server's single
/// ranking (<c>GET /me/advisor-options</c>): what to do per slot, what it costs in tomestones, and
/// when it is affordable given the balance the plugin pushed. It is computed server-side on purpose,
/// so a rule change or a tier rotation reaches the plugin without a release. <b>My layout</b> is the
/// player's own override, stored via <c>/me/advisor-plan</c> and edited here from the very options the
/// server offers: the plugin never invents an item id. Below both sits the tier's stock. Holds no
/// domain logic (R11).
/// </remarks>
public sealed class AdvisorPage : IMainPage
{
    private const float IconSize = 32f;
    private const float TileSize = 40f;
    private const float TooltipWidth = 380f;

    /// <summary>The least width of a layout slot's picker: the item names are long.</summary>
    private const float PlanPickerWidth = 360f;

    private static readonly string[] Sorts = ["power", "value", "cheap"];

    // The character-screen layout, row by row: the same shape as the BiS grid, so a player reads both
    // tabs the same way.
    private static readonly (string Left, string Right)[] GridRows =
    [
        ("Weapon", "OffHand"),
        ("Head", "Ears"),
        ("Body", "Neck"),
        ("Hands", "Wrists"),
        ("Legs", "RingLeft"),
        ("Feet", "RingRight"),
    ];

    private readonly PluginConfig _config;
    private readonly ConfigStore _store;
    private readonly Localizer _localizer;
    private readonly BisService _bis;
    private readonly AdvisorService _advisor;
    private readonly TrackedItemsStore _tracked;
    private readonly HoldingsService _holdings;
    private readonly ObtainService _obtain;
    private readonly GameGearSource _gearSource;
    private readonly IWorldActions _world;
    private readonly SourcingView _sourcing;
    private readonly Func<string?, long?> _resolveCharacterId;
    private readonly Action<int> _linkItem;
    private readonly GoalItemActions _goalActions;

    // The layout being edited, and which set it belongs to, so switching sets never carries edits
    // from one set into another.
    private readonly Dictionary<string, long> _draft = new(StringComparer.Ordinal);

    // Stock ids already asked for, so Draw fires one prefetch per set of ids, not one per frame.
    private readonly HashSet<long> _stockRequested = [];

    // The gearset the user is looking at; -1 means "not chosen yet, take the one being worn".
    private string? _selectedSet;

    // The gearset the character wore last frame, so an in-game job/gearset switch can be told apart
    // from the player simply having picked another set from the list.
    private int _lastWornGearIndex = -1;
    private bool _showPlanView;
    private int _sortIndex;
    private string? _draftKey;
    private bool _draftDirty;
    private string? _saveMessage;
    private bool _saveFailed;
    private bool _requested;

    // Per-frame counter giving each drawn icon its own menu id.
    private int _iconSeq;

    /// <summary>Creates the page.</summary>
    /// <param name="config">Live config.</param>
    /// <param name="store">Token store (gates every read).</param>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="bis">Supplies the sets and their targets.</param>
    /// <param name="advisor">Reads the server's advice and the saved layouts.</param>
    /// <param name="tracked">Supplies the active tier's stock groups.</param>
    /// <param name="holdings">Server-side owned counts (retainers included).</param>
    /// <param name="obtain">Impersonal "how to get it" sourcing for the pieces.</param>
    /// <param name="gearSource">Resolves item names, item levels and icons.</param>
    /// <param name="world">Game actions (live owned count, open the map at a vendor).</param>
    /// <param name="resolveCharacterId">Fallback <c>cid_hash</c> → server character id, learned from pushes.</param>
    /// <param name="linkItem">Posts a clickable item link to the game chat (arg: item id).</param>
    /// <param name="goalActions">The goal entries of an item's right-click, shared with the game's context menu.</param>
    public AdvisorPage(
        PluginConfig config,
        ConfigStore store,
        Localizer localizer,
        BisService bis,
        AdvisorService advisor,
        TrackedItemsStore tracked,
        HoldingsService holdings,
        ObtainService obtain,
        GameGearSource gearSource,
        IWorldActions world,
        Func<string?, long?> resolveCharacterId,
        Action<int> linkItem,
        GoalItemActions goalActions)
    {
        _config = config;
        _store = store;
        _localizer = localizer;
        _bis = bis;
        _advisor = advisor;
        _tracked = tracked;
        _holdings = holdings;
        _obtain = obtain;
        _gearSource = gearSource;
        _world = world;
        _sourcing = new SourcingView(localizer, world, obtain, holdings, id => gearSource.GetItemIconId((int)id));
        _resolveCharacterId = resolveCharacterId;
        _linkItem = linkItem;
        _goalActions = goalActions;
    }

    /// <inheritdoc />
    public bool Requested => _requested;

    private string T(string key) => _localizer.Get(key);

    private string Sort => Sorts[Math.Clamp(_sortIndex, 0, Sorts.Length - 1)];

    private float TextScale => Math.Clamp(_config.AdvisorTextScale, 1f, 1.6f);

    /// <summary>Asks the main window to show this page, as opening the window did.</summary>
    public void Open() => _requested = true;

    /// <inheritdoc />
    public void ClearRequest() => _requested = false;

    /// <inheritdoc />
    /// <remarks>A request made while the page is shown has nothing left to ask for.</remarks>
    public void OnHide() => _requested = false;

    /// <inheritdoc />
    public void OnShow()
    {
        // The sets (and their targets) come from the BiS read; the advice is derived from live gear and
        // holdings, so both are worth refreshing when the page comes into view.
        if (_config.Enabled && _store.HasKey && !_bis.IsLoading && _bis.IsStale(TimeSpan.FromSeconds(30)))
        {
            _ = Task.Run(() => _bis.RefreshAsync(CancellationToken.None));
        }

        _advisor.InvalidateOptions();
    }

    /// <inheritdoc />
    public void Draw(ArFrame ar)
    {
        _iconSeq = 0;

        // Item names here are long and the pickers hold dozens of entries, so the page runs at its own
        // scale rather than the game's default: otherwise the list is unreadable in a raid.
        ImGui.SetWindowFontScale(TextScale);
        try
        {
            var sets = OfferedSets();
            var comparison = DrawToolbar(ar, sets);
            if (sets.Count == 0)
            {
                DrawNoSets(ar);
            }

            ar.Divider();

            DrawSetBody(ar, comparison);

            ar.Gap();
            DrawStockSection(ar);
        }
        finally
        {
            ImGui.SetWindowFontScale(1f);
        }
    }

    /// <summary>
    /// The sets the advisor ranks. A crafter or gatherer set is not ranked at all: the advisor is about
    /// tomestones and raids, and the server refuses such a set with a 422. A set without an identity stays,
    /// and says why it has nothing. One without a gearset in game is left out, as on the BiS page.
    /// </summary>
    private List<GearsetComparison> OfferedSets() => _bis.Comparisons
        .Where(c => c.HasLiveGearset)
        .Where(c => _bis.TargetOf(c) is not { } t || (!t.IsCraft && (t.Target is null || _advisor.Offers(t.Target))))
        .ToList();

    /// <summary>No set to advise on: still loading, or none with a target.</summary>
    private void DrawNoSets(ArFrame ar)
    {
        if (_bis.IsLoading)
        {
            ar.Caption(T(LocKeys.BisLoading));
            ar.Skeleton(3);
        }
        else
        {
            ar.EmptyState(T(LocKeys.AdvisorOpen), T(LocKeys.BisNone), FontAwesomeIcon.ShoppingCart);
        }
    }

    /// <summary>
    /// The filter bar as labelled blocks side by side, wrapping on a narrow window (the in-game review of 2.0):
    /// the set, the view with the refresh beside it, and the order for the recommendation.
    /// </summary>
    /// <remarks>
    /// Each block is as wide as what it holds, so the bar wraps only where the blocks really do not fit. The
    /// picker and the combo are given their field width, which grows with the page's own text size.
    /// </remarks>
    /// <returns>The set shown, or null when there is none.</returns>
    private GearsetComparison? DrawToolbar(ArFrame ar, List<GearsetComparison> sets)
    {
        GearsetComparison? shown = null;
        using var flow = ar.Flow();
        if (sets.Count > 0)
        {
            using (ar.FlowBlock(T(LocKeys.AdvisorSetLabel)))
            {
                shown = DrawSetPicker(ar, sets);
            }
        }

        using (ar.FlowBlock(T(LocKeys.AdvisorViewLabel)))
        {
            var view = _showPlanView ? 1 : 0;
            ar.SegmentedControl("##advisorView", ref view, [T(LocKeys.AdvisorViewRecommendation), T(LocKeys.AdvisorViewPlan)]);
            _showPlanView = view == 1;

            // The refresh right of the switch, named and placed as on the BiS page: the same kind of action.
            ImGui.SameLine();
            if (ar.Button(T(LocKeys.AdvisorRefresh), ButtonKind.Tonal))
            {
                _advisor.InvalidateOptions();
                _holdings.Invalidate();
                _stockRequested.Clear();
            }

            ar.Tooltip(T(LocKeys.AdvisorRefreshHint));

            // What the page is for, behind the "?" (long texts go there, 2.0 review).
            ImGui.SameLine();
            ar.HelpMarker(T(LocKeys.AdvisorIntro));
        }

        // The ranking is the server's, not ours: it schedules purchases against the weekly cap, so a
        // client that re-sorted would show an order its own schedule no longer matches.
        if (_showPlanView)
        {
            return shown;
        }

        using (ar.FlowBlock(T(LocKeys.AdvisorSortLabel)))
        {
            var sort = _sortIndex;
            if (ar.Combo("##advisorSort", ref sort, [T(LocKeys.AdvisorSortPower), T(LocKeys.AdvisorSortValue), T(LocKeys.AdvisorSortCheap)]))
            {
                _sortIndex = sort;
            }
        }

        return shown;
    }

    /// <summary>
    /// The set picker: every set with its job icon and how far it is, found by typing. Defaults to the gearset
    /// the character currently wears, so the page opens on what the player is playing; the selection then
    /// sticks until they change it.
    /// </summary>
    private GearsetComparison DrawSetPicker(ArFrame ar, List<GearsetComparison> sets)
    {
        FollowWornGearset(sets);

        var items = new PickerItem[sets.Count];
        var index = 0;
        for (var i = 0; i < sets.Count; i++)
        {
            var set = sets[i];
            if (SetKey(set) == _selectedSet)
            {
                index = i;
            }

            items[i] = new PickerItem(SetLabel(set))
            {
                GameIcon = JobIcons.Of(set.Job),
                Icon = FontAwesomeIcon.Tshirt,
                Subtitle = set.IsComplete
                    ? T(LocKeys.BisComplete)
                    : _localizer.Get(LocKeys.BisSummary, set.FullyMatchedSlots, set.Slots.Count),
            };
        }

        if (ar.Picker("##advisorSet", ref index, items) && index >= 0 && index < sets.Count)
        {
            _selectedSet = SetKey(sets[index]);
        }

        return sets[Math.Clamp(index, 0, sets.Count - 1)];
    }

    /// <summary>
    /// Moves the shown set to the one the character actually wears whenever they switch gearset or job
    /// in game: the BiS tab behaves that way, and switching class to look at that class's advice is
    /// exactly why the page is open. Picking another set from the list still sticks: only a real
    /// in-game change moves the selection, not every frame.
    /// </summary>
    private void FollowWornGearset(IReadOnlyList<GearsetComparison> sets)
    {
        var worn = _gearSource.GetCurrentGearsetIndex();
        var wornSet = sets.FirstOrDefault(s => _bis.DisplayIndex(s) == worn);
        var switched = worn != _lastWornGearIndex;
        _lastWornGearIndex = worn;

        // Never yank the view away from a layout that has unsaved edits in it.
        if (switched && wornSet is not null && !(_showPlanView && _draftDirty))
        {
            _selectedSet = SetKey(wornSet);
            return;
        }

        if (sets.All(s => SetKey(s) != _selectedSet))
        {
            _selectedSet = SetKey(wornSet ?? sets[0]);
        }
    }

    /// <summary>
    /// What the selection remembers: the set's identity, or its stored position on a server without identities. A
    /// position would point at a neighbour once the sets are reordered in game.
    /// </summary>
    private static string SetKey(GearsetComparison set) =>
        set.SetUid ?? string.Create(CultureInfo.InvariantCulture, $"#{set.GearIndex}");

    /// <summary>
    /// A set's name in the picker, numbered as the BiS page and the game's gearset list number it: the live
    /// position, counted from one.
    /// </summary>
    private string SetLabel(GearsetComparison set)
    {
        var number = _bis.DisplayIndex(set) + 1;
        return string.IsNullOrEmpty(set.Name) ? $"#{number} {set.Job}" : $"#{number} {set.Job} · {set.Name}";
    }

    /// <summary>Resolves the set's identity, then renders whichever view is selected.</summary>
    private void DrawSetBody(ArFrame ar, GearsetComparison? comparison)
    {
        if (comparison is null)
        {
            return;
        }

        var set = _bis.TargetOf(comparison);

        // A plan and the advice are both addressed by the set's web identity. Without it there is no
        // key: an older server simply does not send one.
        if (string.IsNullOrEmpty(set?.Target))
        {
            ar.Paragraph(T(LocKeys.AdvisorNoTarget));
            ImGui.SameLine();
            ar.HelpMarker(T(LocKeys.AdvisorNoTargetHint));
            return;
        }

        // The server hands the numeric id back with the set; the locally learned directory is only the
        // fallback for a server that does not.
        var characterId = ParseId(set.CharacterId) ?? _resolveCharacterId(set.CidHash);
        if (characterId is not { } id)
        {
            ar.Paragraph(T(LocKeys.AdvisorNoCharacter));
            return;
        }

        if (!_advisor.TryGetOptions(id, comparison.Job, set.Target, Sort, out var options) || options is null)
        {
            _ = _advisor.EnsureOptionsAsync(id, comparison.Job, set.Target, comparison.GearIndex, Sort, CancellationToken.None);
            DrawWaiting(ar, LocKeys.AdvisorLoadingOptions, _advisor.OptionsWait(id, comparison.Job, set.Target, Sort));
            return;
        }

        if (_showPlanView)
        {
            DrawPlanView(ar, id, comparison.Job, set, options);
        }
        else
        {
            DrawRecommendation(ar, options);
        }
    }

    /// <summary>A read still running, one that failed, or the key's missing access to plans, which no wait will fix.</summary>
    private void DrawWaiting(ArFrame ar, string loadingKey, bool failed)
    {
        if (_advisor.LastErrorKind == ApiErrorKind.Forbidden)
        {
            // No title: the page's name above the sentence said nothing the tab does not.
            ar.Callout(T(LocKeys.AdvisorScopeHint), CalloutKind.Warning);
            return;
        }

        if (failed)
        {
            ar.Callout(T(LocKeys.AdvisorReadFailed), CalloutKind.Warning);
            return;
        }

        ar.Caption(T(loadingKey));
        ar.Skeleton(3);
    }

    // --- Recommendation -------------------------------------------------------------------------

    /// <summary>The server's ranked steps: what to do, what it costs, and when it is affordable.</summary>
    private void DrawRecommendation(ArFrame ar, AdvisorOptions options)
    {
        // Headings and rules rather than cards, the same as on the BiS page: the page is long already.
        DrawHeadline(ar, options);
        DrawSummary(ar, options);
        ar.Gap();

        ar.Heading(T(LocKeys.AdvisorYourSet));
        DrawSlotGrid(ar, options, planned: null);
        DrawLegend(ar);

        ar.Divider();
        ar.Heading(T(LocKeys.AdvisorOrderHeading));
        var steps = options.Steps ?? [];
        if (steps.Count == 0)
        {
            // No steps does not mean the set is done: a slot whose BiS cannot be bought (an Ultimate
            // weapon, a relic) is open with nothing to plan for it. Saying "nothing to do" there would
            // claim the set was finished while a slot is still open in the grid.
            var slots = options.Slots ?? [];
            var open = slots.Count(kv => !IsOnBis(kv.Key, kv.Value, slots));
            if (open > 0)
            {
                ar.Paragraph(_localizer.Get(open == 1 ? LocKeys.AdvisorNoStepsOne : LocKeys.AdvisorNoSteps, open));
                ImGui.SameLine();
                ar.HelpMarker(T(LocKeys.AdvisorNoStepsHint));
            }
            else
            {
                GearMarks.Line(ar, GearMark.Done, T(LocKeys.AdvisorNothingToDo));
            }
        }

        for (var i = 0; i < steps.Count; i++)
        {
            DrawStep(ar, i + 1, steps[i]);
        }

        DrawNeeds(ar, options.Materials);
    }

    /// <summary>
    /// The one-line answer the page exists for: the single best next move, with how much of the
    /// remaining way to BiS it closes.
    /// </summary>
    private void DrawHeadline(ArFrame ar, AdvisorOptions options)
    {
        if (options.Steps is not { Count: > 0 } steps)
        {
            return;
        }

        var best = steps[0];
        var itemId = (int)(best.To ?? 0);
        if (itemId <= 0)
        {
            return;
        }

        var from = (int)(best.From ?? 0);
        ar.Caption(T(LocKeys.AdvisorNextBest));
        DrawItemIcon(ar, itemId, TileSize, from);
        ImGui.SameLine();
        // The block centred on the icon before it, or level with its top when taller (ArsenalUI 1.3).
        var beside = ar.Beside();

        var arrow = from > 0
            ? $"i{_gearSource.GetItemLevel(from)} → i{_gearSource.GetItemLevel(itemId)}"
            : $"i{_gearSource.GetItemLevel(itemId)}";
        ar.Paragraph($"{KindLabel(best.Kind)}: {_gearSource.GetItemName(itemId)}  ·  {arrow}", ar.Style.AccentText);

        var (whenText, whenMark) = WhenLabel(best);
        var cost = best.Cost > 0 ? $"{_localizer.Get(LocKeys.AdvisorCostTomes, best.Cost)} · " : string.Empty;
        GearMarks.Line(ar, whenMark, $"{cost}{whenText}");
        if (_goalActions.MarkFor(itemId) is { } goal)
        {
            ar.Paragraph(goal);
        }

        // A piece only the BiS needs gains nothing on its own: it says so instead of a percentage.
        if (best.ForBis)
        {
            ar.Badge(T(LocKeys.AdvisorForBis), BadgeState.Neutral, compact: true);
        }
        else if (best.Pct > 0)
        {
            ar.Badge($"+{best.Pct}% {T(LocKeys.AdvisorProgress)}", BadgeState.Ok, compact: true);
        }

        beside.Dispose();
        ar.Gap();
    }

    /// <summary>The set at a glance: slots already on BiS, the average item level, and the balance.</summary>
    private void DrawSummary(ArFrame ar, AdvisorOptions options)
    {
        var slots = options.Slots ?? [];
        if (slots.Count == 0)
        {
            return;
        }

        var onBis = slots.Count(kv => IsOnBis(kv.Key, kv.Value, slots));
        var current = slots.Values.Where(s => s.Current is not null).Select(s => s.Current!.Ilvl).ToList();
        var target = slots.Values.Where(s => s.Bis is not null).Select(s => s.Bis!.Ilvl).ToList();

        ar.KeyValue(T(LocKeys.AdvisorOnBis), GearCounts.Of(_localizer, onBis, slots.Count));
        if (current.Count > 0 && target.Count > 0)
        {
            // The way there only when there is one: "790 → 790" said nothing (2.0 review, round 4).
            var now = current.Average().ToString("0", CultureInfo.CurrentCulture);
            var then = target.Average().ToString("0", CultureInfo.CurrentCulture);
            ar.KeyValue(T(LocKeys.AdvisorAvgIlvl), now == then ? now : $"{now} → {then}");
        }

        // The balance and the cap are facts of the same kind as the two above, so the same rows.
        ar.KeyValue(T(LocKeys.AdvisorTomes), options.TomeBalance.ToString(CultureInfo.CurrentCulture));
        ar.KeyValue(T(LocKeys.AdvisorWeeklyCap), options.WeeklyCap.ToString(CultureInfo.CurrentCulture));
    }

    /// <summary>
    /// Rings are interchangeable, so a slot counts as done when its piece sits in <i>either</i> ring
    /// target: the same rule the server ranks by.
    /// </summary>
    private static bool IsOnBis(string slot, AdvisorSlot entry, Dictionary<string, AdvisorSlot> all)
    {
        var worn = entry.Current?.Id ?? 0;
        if (worn <= 0)
        {
            return false;
        }

        if (slot is "RingLeft" or "RingRight")
        {
            return worn == (all.GetValueOrDefault("RingLeft")?.Bis?.Id ?? 0)
                || worn == (all.GetValueOrDefault("RingRight")?.Bis?.Id ?? 0);
        }

        return worn == (entry.Bis?.Id ?? 0);
    }

    /// <summary>
    /// The character-screen grid: per slot what is worn and what it becomes next, each with its state, so
    /// the state of the whole set reads at a glance. In the layout view the "next" piece is the player's
    /// own pick instead of the recommendation.
    /// </summary>
    private void DrawSlotGrid(ArFrame ar, AdvisorOptions options, IReadOnlyDictionary<string, long>? planned)
    {
        var slots = options.Slots ?? [];
        if (slots.Count == 0)
        {
            return;
        }

        // Four columns per side of the character screen: what you wear, the arrow, what it becomes, the label.
        // Every row fills all four, the arrow and the second icon left empty where nothing changes, so the
        // names in a column start at the same place whether a row has an arrow or not (the in-game review of
        // 2.0). The three narrow columns size to their content; the labels take the rest. The arrow and the labels
        // stand on the centre line of the icons beside them. A table, because neither the library's gear slots nor
        // its gear comparison carry the plugin's own hover (the full picture of a piece) on each icon.
        if (!ImGui.BeginTable("##advisorgrid", 8, ImGuiTableFlags.PadOuterX))
        {
            return;
        }

        for (var side = 0; side < 2; side++)
        {
            ImGui.TableSetupColumn($"worn{side}", ImGuiTableColumnFlags.WidthFixed);
            ImGui.TableSetupColumn($"arrow{side}", ImGuiTableColumnFlags.WidthFixed);
            ImGui.TableSetupColumn($"next{side}", ImGuiTableColumnFlags.WidthFixed);
            ImGui.TableSetupColumn($"label{side}", ImGuiTableColumnFlags.WidthStretch);
        }

        foreach (var (left, right) in GridRows)
        {
            ImGui.TableNextRow();
            DrawGridCells(ar, left, slots, planned);
            DrawGridCells(ar, right, slots, planned);
        }

        ImGui.EndTable();
    }

    /// <summary>One slot as its four cells: worn icon, arrow, next icon, label; empty cells where there is nothing.</summary>
    private void DrawGridCells(ArFrame ar, string slot, Dictionary<string, AdvisorSlot> slots, IReadOnlyDictionary<string, long>? planned)
    {
        ImGui.TableNextColumn();
        if (!slots.TryGetValue(slot, out var entry))
        {
            // A slot this job does not fill (no off-hand): keep the row height, draw nothing else.
            ImGui.Dummy(new Vector2(ar.Px(TileSize)));
            ImGui.TableNextColumn();
            ImGui.TableNextColumn();
            ImGui.TableNextColumn();
            return;
        }

        var worn = (int)(entry.Current?.Id ?? 0);
        var next = (int)(planned is not null
            ? planned.GetValueOrDefault(slot)
            : entry.Recommended ?? entry.Current?.Id ?? 0);

        // Both icons answer on hover: the left one is what you wear, the right one what it becomes.
        DrawItemIcon(ar, worn, TileSize, worn);
        ImGui.TableNextColumn();
        var changes = next > 0 && next != worn;
        if (changes)
        {
            // The "becomes" arrow, on the centre line of the icon before it.
            ar.Symbol(FontAwesomeIcon.ArrowRight);
        }

        ImGui.TableNextColumn();
        if (changes)
        {
            DrawItemIcon(ar, next, TileSize, worn);
        }

        ImGui.TableNextColumn();
        var shown = next > 0 ? next : worn;
        var detail = shown > 0 ? $"i{_gearSource.GetItemLevel(shown)}" : "-";
        ItemLine(ar, SlotMark(slot, entry, slots, next, planned is not null), $"{_sourcing.SlotName(slot)}  ·  {detail}", shown, $"##grid{slot}", worn);
    }

    /// <summary>
    /// What the grid's marks mean, with the marks themselves in the library's legend: the tick, the box for
    /// owned, the clock and the dash for already best possible, the ones the lines draw, never a colour named in
    /// words.
    /// </summary>
    private void DrawLegend(ArFrame ar) => ar.Legend(
    [
        LegendEntry.FromState(BadgeState.Ok, T(LocKeys.AdvisorOnBis)),
        LegendEntry.FromState(BadgeState.Owned, T(LocKeys.AdvisorLegendOwned)),
        LegendEntry.FromState(BadgeState.Wait, T(LocKeys.AdvisorLegendNext)),
        LegendEntry.FromState(BadgeState.Best, T(LocKeys.AdvisorLegendBest)),
    ]);

    /// <summary>
    /// The slot's state, matching the web advisor: done = already on BiS, owned = you own the piece and
    /// only have to put it on, short = the next purchase, settled = nothing deterministic left (a savage
    /// BiS you can only get lucky on). Each with its own icon as well as its colour.
    /// In the player's own layout the mark speaks of the piece planned there, not of the one worn.
    /// </summary>
    private GearMark SlotMark(string slot, AdvisorSlot entry, Dictionary<string, AdvisorSlot> slots, long next, bool inLayout)
    {
        // The layout may replace a piece that is on BiS: a check mark beside the replacement was wrong.
        var worn = entry.Current?.Id ?? 0;
        if (inLayout && next > 0 && next != worn)
        {
            return Owned((int)next) > 0 ? GearMark.Owned : GearMark.Short;
        }

        if (IsOnBis(slot, entry, slots))
        {
            return GearMark.Done;
        }

        if (entry.Even)
        {
            return GearMark.Settled;
        }

        if (next > 0 && next != worn && Owned((int)next) > 0)
        {
            return GearMark.Owned;
        }

        return next > 0 && next != worn ? GearMark.Short : GearMark.Settled;
    }

    private void DrawStep(ArFrame ar, int rank, AdvisorStep step)
    {
        var itemId = (int)(step.To ?? 0);
        if (itemId <= 0 || string.IsNullOrEmpty(step.Slot))
        {
            return;
        }

        ar.Gap();
        DrawItemIcon(ar, itemId, IconSize, (int)(step.From ?? 0));
        ImGui.SameLine();
        // The block centred on the icon before it, or level with its top when taller (ArsenalUI 1.3).
        var beside = ar.Beside($"step.{step.Slot}");

        var (whenText, whenMark) = WhenLabel(step);
        var head = $"{rank}. {_sourcing.SlotName(step.Slot)} · {KindLabel(step.Kind)}: " +
            $"{_gearSource.GetItemName(itemId)} · iLvl\u00A0{_gearSource.GetItemLevel(itemId)}";
        ar.Paragraph(head, ar.Style.Text);
        ItemActions(ar, itemId, $"##step{step.Slot}", (int)(step.From ?? 0));

        ImGui.Indent(ar.Px(16f));

        // The piece is a goal already: say so right under it (the operator, 2026-11-29).
        if (_goalActions.MarkFor(itemId) is { } goal)
        {
            ar.Paragraph(goal, ar.Style.AccentText);
        }

        // The price line: what it costs, when it is doable, and where to buy it.
        var parts = new List<string>();
        if (step.ForBis)
        {
            parts.Add(T(LocKeys.AdvisorForBis));
        }

        if (step.Cost > 0)
        {
            parts.Add(_localizer.Get(LocKeys.AdvisorCostTomes, step.Cost));
        }

        parts.Add(whenText);
        if (!string.IsNullOrEmpty(step.Vendor))
        {
            parts.Add(_localizer.Get(LocKeys.AdvisorVendor, step.Vendor));
        }

        GearMarks.Line(ar, whenMark, string.Join(" · ", parts));

        // A bridge piece: say what it is on the way to, so a "why this?" never comes up.
        if (step.Final is { } final && final > 0 && final != step.To)
        {
            ar.Paragraph(_localizer.Get(LocKeys.AdvisorLeadsTo, _gearSource.GetItemName((int)final)));
        }

        foreach (var material in step.Material ?? [])
        {
            // The server counts what it has stored; the game counts what is in the bags right now. The
            // advice may have been computed before the last sync landed, so take the better number. The
            // same count decides the step's state above, so the two lines can never disagree.
            var owned = AdvisorReadiness.Held(material, OwnedById);
            GearMarks.Line(
                ar,
                owned >= material.Count ? GearMark.Done : GearMark.Short,
                $"{_gearSource.GetItemName((int)material.Id)} · {GearCounts.Of(_localizer, owned, material.Count)}");
            _goalActions.DrawContextPopup(ar, material.Id, $"##stepmat{step.Slot}_{material.Id}");
        }

        ImGui.Unindent(ar.Px(16f));
        beside.Dispose();
    }

    /// <summary>What the still-open slots need in material and books, with what is already held.</summary>
    private void DrawNeeds(ArFrame ar, List<AdvisorMaterialNeed>? needs)
    {
        if (needs is not { Count: > 0 })
        {
            return;
        }

        ar.Divider();
        ar.Heading(T(LocKeys.AdvisorNeeds));
        foreach (var need in needs)
        {
            // A list row: the name centred on the item icon, have against need as a value on the right. Whether
            // it is held is the first line of the hover.
            var owned = Math.Max(need.Owned, Owned((int)need.Id));
            ar.ListItem(new ListEntry($"{_gearSource.GetItemName((int)need.Id)}##need{need.Id}")
            {
                GameIcon = IconOf((int)need.Id),
                GameIconSize = IconSize,
                Trailing = GearCounts.Of(_localizer, owned, need.Need),
            });
            ItemActions(ar, (int)need.Id, $"##needmenu{need.Id}");
        }
    }

    /// <summary>
    /// When a step can be done, honestly: "now" with a check only when the tomestones, the books and every
    /// material it consumes are there (<see cref="AdvisorReadiness"/>). The server's schedule alone said "now"
    /// over a step whose glaze was still missing.
    /// </summary>
    private (string Text, GearMark Mark) WhenLabel(AdvisorStep step)
    {
        var weeks = step.When?.Week ?? 0;
        var books = step.When?.Books ?? 0;
        return AdvisorReadiness.Of(step, OwnedById) switch
        {
            AdvisorWait.Weeks => (_localizer.Get(weeks == 1 ? LocKeys.AdvisorWhenWeeksOne : LocKeys.AdvisorWhenWeeks, weeks), GearMark.Short),
            AdvisorWait.Books => (_localizer.Get(books == 1 ? LocKeys.AdvisorWhenBooksOne : LocKeys.AdvisorWhenBooks, books), GearMark.Short),
            AdvisorWait.Material => (T(LocKeys.AdvisorWhenMaterial), GearMark.Short),
            _ => (T(LocKeys.AdvisorWhenNow), GearMark.Done),
        };
    }

    /// <summary>The owned count by a server item id, for the readiness rule.</summary>
    private int OwnedById(long itemId) => Owned((int)itemId);

    private string KindLabel(string? kind) => kind switch
    {
        "buy" => T(LocKeys.AdvisorStepBuy),
        "augment" => T(LocKeys.AdvisorStepAugment),
        "trial" => T(LocKeys.AdvisorStepTrial),
        "books" => T(LocKeys.AdvisorStepBooks),
        "equip" => T(LocKeys.AdvisorStepEquip),
        _ => kind ?? string.Empty,
    };

    // --- My layout ------------------------------------------------------------------------------

    /// <summary>
    /// The player's own layout: one picker per slot, filled from the very options the server offers, so
    /// a saved plan can never contain an item id the plugin made up.
    /// </summary>
    private void DrawPlanView(ArFrame ar, long characterId, string job, BisGearset set, AdvisorOptions options)
    {
        var target = set.Target!;
        if (!_advisor.TryGet(characterId, job, target, out var plan))
        {
            _ = _advisor.EnsureAsync(characterId, job, target, CancellationToken.None);
            DrawWaiting(ar, LocKeys.AdvisorLoading, _advisor.PlanWaits(characterId, job, target));
            return;
        }

        SyncDraft(characterId, job, target, plan, options);

        ar.Heading(T(LocKeys.AdvisorViewPlan));
        if (plan is not null && !string.IsNullOrEmpty(plan.UpdatedAt))
        {
            ImGui.SameLine();
            ar.Caption(_localizer.Get(LocKeys.AdvisorPlanSaved, ShortDate(plan.UpdatedAt)));
        }

        if (_draftDirty)
        {
            ImGui.SameLine();
            ar.Badge(T(LocKeys.AdvisorUnsaved), BadgeState.Wait, compact: true);
        }

        if (plan is null)
        {
            // Its own line: beside the heading it ran out of the window. The how-to behind the "?".
            ar.Paragraph(T(LocKeys.AdvisorNoPlan));
            ImGui.SameLine();
            ar.HelpMarker(T(LocKeys.AdvisorNoPlanHint));
        }

        // The same grid as the recommendation, so switching views does not relearn the layout: only
        // the "next" piece changes from the advisor's pick to the player's.
        DrawSlotGrid(ar, options, _draft);
        DrawLegend(ar);

        ar.Divider();
        foreach (var slot in SlotOrder(options.Slots?.Keys ?? Enumerable.Empty<string>()))
        {
            DrawPlanSlot(ar, slot, options.Slots![slot]);
        }

        ar.Gap();
        DrawPlanActions(ar, characterId, job, set, options, plan);
    }

    /// <summary>
    /// Loads the editable layout when the shown set changes: the saved plan when there is one, else the
    /// recommendation as a starting point. Unsaved edits on the same set survive a redraw.
    /// </summary>
    private void SyncDraft(long characterId, string job, string target, AdvisorPlan? plan, AdvisorOptions options)
    {
        var key = AdvisorService.CacheKey(characterId, job, target);
        if (_draftKey == key)
        {
            return;
        }

        _draftKey = key;
        _draftDirty = false;
        _saveMessage = null;
        _draft.Clear();

        foreach (var (slot, entry) in options.Slots ?? [])
        {
            var planned = plan?.Items is { } items && items.TryGetValue(slot, out var item) && item.Id > 0
                ? item.Id
                : entry.Recommended ?? entry.Current?.Id ?? entry.Bis?.Id ?? 0;
            if (planned > 0)
            {
                _draft[slot] = planned;
            }
        }
    }

    private void DrawPlanSlot(ArFrame ar, string slot, AdvisorSlot entry)
    {
        var options = entry.Options ?? [];
        var chosen = _draft.GetValueOrDefault(slot);

        // A plan may name a piece the current-tier menu does not carry (an older set, a hand-edit on the
        // web). Keep it selectable rather than silently rewriting the player's choice.
        var ids = options.Select(o => o.Id).ToList();
        if (chosen > 0 && !ids.Contains(chosen))
        {
            ids.Insert(0, chosen);
        }

        if (ids.Count == 0)
        {
            return;
        }

        // A picker rather than a combo of long full lines (the in-game review of 2.0): the item with its icon,
        // the item level, source and whether it is the recommendation or BiS on a second line, a search, and
        // the sources as filter chips once there is more than one. The slot names the field.
        var sources = new List<string>();
        var items = new PickerItem[ids.Count];
        for (var i = 0; i < ids.Count; i++)
        {
            var source = (entry.Options ?? []).FirstOrDefault(o => o.Id == ids[i])?.Source;
            var category = -1;
            if (!string.IsNullOrEmpty(source))
            {
                var label = SourceLabel(source);
                category = sources.IndexOf(label);
                if (category < 0)
                {
                    category = sources.Count;
                    sources.Add(label);
                }
            }

            items[i] = new PickerItem(_gearSource.GetItemName((int)ids[i]))
            {
                GameIcon = IconOf((int)ids[i]) is var icon and > 0 ? icon : null,
                Icon = FontAwesomeIcon.Tshirt,
                Subtitle = OptionDetail(ids[i], entry, source),
                Category = category,
            };
        }

        // Nothing chosen shows an empty field rather than the first option, which the layout does not hold.
        var index = ids.IndexOf(chosen);

        // The names are long, so the field takes as much of the page as there is.
        ImGui.SetNextItemWidth(Math.Max(ar.Px(PlanPickerWidth * TextScale), ImGui.GetContentRegionAvail().X));
        if (ar.Picker($"{_sourcing.SlotName(slot)}##planslot{slot}", ref index, items, null, sources.Count > 1 ? sources : null)
            && index >= 0 && index < ids.Count)
        {
            _draft[slot] = ids[index];
            _draftDirty = true;
            _saveMessage = null;
        }

        // The chosen piece answers on the field as its icon did: the full picture on hover, the item menu on a
        // right-click.
        if (chosen > 0)
        {
            DrawItemTooltip(ar, (int)chosen, (int)(entry.Current?.Id ?? 0));
            ItemMenu(ar, (int)chosen, $"##planmenu{slot}");
            WarmSourcing((int)chosen);
        }
    }

    /// <summary>An option's second line: item level, source, and whether it is the recommendation or BiS.</summary>
    private string OptionDetail(long itemId, AdvisorSlot entry, string? source)
    {
        var badge = itemId == entry.Recommended
            ? $" · {T(LocKeys.AdvisorIsRecommended)}"
            : itemId == entry.Bis?.Id
                ? $" · {T(LocKeys.AdvisorIsBis)}"
                : string.Empty;

        var sourceText = string.IsNullOrEmpty(source) ? string.Empty : $" · {SourceLabel(source)}";
        return $"iLvl\u00A0{_gearSource.GetItemLevel((int)itemId)}{sourceText}{badge}";
    }

    private void DrawPlanActions(ArFrame ar, long characterId, string job, BisGearset set, AdvisorOptions options, AdvisorPlan? plan)
    {
        // Saving is the one primary action here. With no layout saved yet it is offered at once: keeping the
        // recommendation as your own layout is a real choice, and greying the button out until a combo moved
        // made it look like a disabled or secondary action next to "take the recommendation".
        if (ar.Button(T(LocKeys.AdvisorSave), ButtonKind.Fill, enabled: !_advisor.IsBusy && (_draftDirty || plan is null)))
        {
            Save(characterId, job, set, new Dictionary<string, long>(_draft, StringComparer.Ordinal));
        }

        ImGui.SameLine();
        if (ar.Button(T(LocKeys.AdvisorAdopt), ButtonKind.Tonal))
        {
            foreach (var (slot, entry) in options.Slots ?? [])
            {
                var recommended = entry.Recommended ?? entry.Current?.Id ?? 0;
                if (recommended > 0)
                {
                    _draft[slot] = recommended;
                }
            }

            _draftDirty = true;
            _saveMessage = null;
        }

        // Only offered when there is something to drop: deleting a layout the player built on the web
        // is not something to invite by accident. It is gone on the website too, so it asks with a second click,
        // and that second click counts only for the set the first one was on.
        if (plan is not null)
        {
            ImGui.SameLine();
            if (ar.ArmButton($"{T(LocKeys.AdvisorDeletePlan)}##{characterId}|{job}|{set.Target}", !_advisor.IsBusy, 4f, ButtonKind.Danger))
            {
                Delete(characterId, job, set.Target!);
            }
        }

        if (_saveMessage is { } message)
        {
            GearMarks.Line(ar, _saveFailed ? GearMark.Wrong : GearMark.Done, message);
        }
    }

    private void Save(long characterId, string job, BisGearset set, Dictionary<string, long> items) => _ = Task.Run(async () =>
    {
        var ok = await _advisor
            .SaveAsync(characterId, job, set.Target!, set.TargetName ?? set.Name, items, CancellationToken.None)
            .ConfigureAwait(false);

        _saveFailed = !ok;
        _saveMessage = ok ? T(LocKeys.AdvisorSaved) : T(LocKeys.AdvisorSaveFailed);
        if (ok)
        {
            _draftDirty = false;
        }
    });

    private void Delete(long characterId, string job, string target) => _ = Task.Run(async () =>
    {
        var ok = await _advisor.DeleteAsync(characterId, job, target, CancellationToken.None).ConfigureAwait(false);
        _saveFailed = !ok;
        _saveMessage = ok ? T(LocKeys.AdvisorSaved) : T(LocKeys.AdvisorSaveFailed);
        if (ok)
        {
            _draftKey = null; // reload the draft from the recommendation on the next frame
        }
    });

    // --- Stock ----------------------------------------------------------------------------------

    /// <summary>
    /// The active tier's tracked consumables with the server's owned counts. The list and its grouping
    /// are server-curated, so a tier rotation carries itself without a plugin release.
    /// </summary>
    private void DrawStockSection(ArFrame ar)
    {
        var groups = _tracked.Groups;
        if (groups.Count == 0)
        {
            ar.Heading(T(LocKeys.AdvisorStockHeading));
            ar.Paragraph(T(LocKeys.AdvisorStockEmpty));
            return;
        }

        if (!ar.Section($"{T(LocKeys.AdvisorStockHeading)}##advisorStock", defaultOpen: false))
        {
            return;
        }

        PrefetchStock(groups);

        foreach (var group in groups)
        {
            ar.Divider(GroupLabel(group.Kind));
            foreach (var itemId in group.ItemIds)
            {
                DrawStockRow(ar, itemId);
            }
        }

        ar.Gap();
        ar.Paragraph(T(LocKeys.AdvisorStockHint));
    }

    private void DrawStockRow(ArFrame ar, int itemId)
    {
        ar.ItemLabel(IconOf(itemId), $"{_gearSource.GetItemName(itemId)} · {GearCounts.Owned(_localizer, Owned(itemId))}");
        ItemActions(ar, itemId, $"##stock{itemId}");
    }

    /// <summary>Asks the server for the stock counts once per new set of ids.</summary>
    private void PrefetchStock(IReadOnlyList<TrackedStockGroup> groups)
    {
        if (!_store.HasKey)
        {
            return;
        }

        var toRequest = new List<long>();
        foreach (var group in groups)
        {
            foreach (var itemId in group.ItemIds)
            {
                if (_stockRequested.Add(itemId))
                {
                    toRequest.Add(itemId);
                }
            }
        }

        if (toRequest.Count > 0)
        {
            _ = _holdings.PrefetchAsync(toRequest, CancellationToken.None);
        }
    }

    /// <summary>
    /// The owned count: the higher of the server's number (it alone covers retainers) and the live
    /// in-game one (it alone covers anything the sync does not carry, such as a currency). A server
    /// <c>0</c> means "no record", never "you own none": see <see cref="SourcingView"/>.
    /// </summary>
    private int Owned(int itemId)
    {
        var live = _world.OwnedCount((uint)itemId);
        return _holdings.TryGet(itemId, out var stored) ? Math.Max(stored, live) : live;
    }

    private string GroupLabel(string kind) => kind switch
    {
        "material" => T(LocKeys.AdvisorStockMaterial),
        "stone" => T(LocKeys.AdvisorStockStone),
        "book" => T(LocKeys.AdvisorStockBook),
        _ => kind,
    };

    // --- Shared helpers -------------------------------------------------------------------------

    /// <summary>A hoverable item line with its state: left-click links it in chat, right-click offers name/map/goal actions.</summary>
    private void ItemLine(ArFrame ar, GearMark mark, string text, int itemId, string id, int equippedItemId = 0)
    {
        GearMarks.Line(ar, mark, text);
        ItemActions(ar, itemId, id, equippedItemId);
    }

    /// <summary>What the item before it answers to: hover (the full picture), left-click (link in chat), right-click (menu).</summary>
    private void ItemActions(ArFrame ar, int itemId, string id, int equippedItemId = 0)
    {
        var clicked = ImGui.IsItemClicked(ImGuiMouseButton.Left);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        }

        DrawItemTooltip(ar, itemId, equippedItemId);
        if (clicked && itemId > 0)
        {
            _linkItem(itemId);
        }

        ItemMenu(ar, itemId, id);
        WarmSourcing(itemId);
    }

    /// <summary>
    /// An item icon that answers for itself on hover: what the piece is, whether you have it and how
    /// to get it. The icons are what the eye lands on in a grid, so they carry the same detail the
    /// text line does rather than being decoration.
    /// </summary>
    private void DrawItemIcon(ArFrame ar, int itemId, float size, int equippedItemId = 0)
    {
        DrawIcon(ar, itemId, size);
        if (itemId <= 0)
        {
            return;
        }

        DrawItemTooltip(ar, itemId, equippedItemId);

        // The same piece can appear several times in one frame (grid, step list, stock), so the menu id
        // counts rather than deriving from the item: two menus sharing an id fight over opening.
        ItemMenu(ar, itemId, $"##icon{_iconSeq++}");
        WarmSourcing(itemId);
    }

    /// <summary>
    /// The full picture of one item on hover: what it is, how it stands against what you wear, where it
    /// comes from, and, for a material, which bag or retainer it is sitting in. Deliberately structured
    /// (heading, status, routes, location) rather than one dense block, because this is read mid-raid.
    /// </summary>
    private void DrawItemTooltip(ArFrame ar, int itemId, int equippedItemId)
    {
        if (itemId <= 0 || !BeginTooltip(ar))
        {
            return;
        }

        // A tooltip is its own window and does not inherit the page's scale, so set it again.
        ImGui.SetWindowFontScale(TextScale);

        _obtain.TryGet(itemId, out var info);

        ar.Paragraph(_gearSource.GetItemName(itemId), ar.Style.AccentText);

        var ilvl = _gearSource.GetItemLevel(itemId);
        var source = info?.Source;
        var subtitle = ilvl > 0 ? $"iLvl\u00A0{ilvl}" : string.Empty;
        if (!string.IsNullOrEmpty(source))
        {
            subtitle = subtitle.Length > 0 ? $"{subtitle} · {SourceLabel(source)}" : SourceLabel(source);
        }

        if (subtitle.Length > 0)
        {
            ar.Paragraph(subtitle);
        }

        DrawOwnershipLine(ar, itemId, equippedItemId);

        if (equippedItemId > 0 && equippedItemId != itemId)
        {
            ar.Paragraph(_localizer.Get(
                LocKeys.BisYouHave,
                $"{_gearSource.GetItemName(equippedItemId)} · iLvl\u00A0{_gearSource.GetItemLevel(equippedItemId)}"));
        }

        ar.Divider();
        if (info?.Routes is { Count: > 0 } routes)
        {
            _sourcing.Draw(ar, info.Source, routes, equippedItemId);
        }
        else
        {
            ar.Caption(T(LocKeys.SourceNoInfo));
        }

        DrawWhereItSits(ar, itemId);
        ar.Caption(T(LocKeys.BisItemHint));

        ImGui.SetWindowFontScale(1f);
        ar.EndRichTooltip();
    }

    /// <summary>Whether the piece is worn, merely owned, or still missing: the first thing to know.</summary>
    private void DrawOwnershipLine(ArFrame ar, int itemId, int equippedItemId)
    {
        if (equippedItemId == itemId)
        {
            GearMarks.Line(ar, GearMark.Done, T(LocKeys.AdvisorPlanWorn));
            return;
        }

        var owned = Owned(itemId);
        if (owned > 0)
        {
            GearMarks.Line(ar, GearMark.Owned, GearCounts.Owned(_localizer, owned));
            return;
        }

        GearMarks.Line(ar, GearMark.Short, T(LocKeys.AdvisorPlanMissing));
    }

    /// <summary>The right-click menu of an item: copy its name, its vendor on the map, the goal entries.</summary>
    private void ItemMenu(ArFrame ar, int itemId, string id)
    {
        // An empty slot has no item to name, find or aim for.
        if (itemId <= 0 || !ar.BeginContextMenu(id))
        {
            return;
        }

        if (ar.MenuItem(T(LocKeys.BisCopyName), FontAwesomeIcon.Copy))
        {
            ImGui.SetClipboardText(_gearSource.GetItemName(itemId));
        }

        if (_obtain.TryGet(itemId, out var info))
        {
            _sourcing.DrawMapMenuItem(ar, info?.Routes);
        }

        _goalActions.DrawMenuItems(ar, itemId);
        ar.EndMenu();
    }

    /// <summary>Warms the sourcing for an item once, so the second hover is instant.</summary>
    private void WarmSourcing(int itemId)
    {
        if (itemId > 0 && !_obtain.TryGet(itemId, out _))
        {
            _ = _obtain.PrefetchAsync([itemId], CancellationToken.None);
        }
    }

    /// <summary>
    /// Where an item's count actually sits, per storage and per retainer: the question that follows
    /// "do I have it" when you are about to go and fetch it. Only the server can answer it, because a
    /// retainer's stock is invisible unless its window is open.
    /// </summary>
    private void DrawWhereItSits(ArFrame ar, int itemId)
    {
        if (!_holdings.TryGetBreakdown(itemId, out var stacks))
        {
            return;
        }

        ar.Divider(T(LocKeys.HoldingWhere));
        foreach (var stack in stacks)
        {
            ar.KeyValue(StackLocation(stack), stack.Qty.ToString(CultureInfo.CurrentCulture));
        }
    }

    /// <summary>A stack's location: the retainer's name when known, else the storage it sits in.</summary>
    private string StackLocation(HoldingStack stack)
    {
        if (stack.Container == InventoryContainers.Retainer)
        {
            return string.IsNullOrEmpty(stack.SourceName)
                ? T(LocKeys.HoldingRetainer)
                : $"{T(LocKeys.HoldingRetainer)} {stack.SourceName}";
        }

        return stack.Container switch
        {
            InventoryContainers.Bags => T(LocKeys.HoldingBags),
            InventoryContainers.Saddlebag => T(LocKeys.HoldingSaddlebag),
            InventoryContainers.Armoury => T(LocKeys.HoldingArmoury),
            InventoryContainers.Equipped => T(LocKeys.HoldingEquipped),
            InventoryContainers.Glamour => T(LocKeys.HoldingGlamour),
            InventoryContainers.Armoire => T(LocKeys.HoldingArmoire),
            "manual" => T(LocKeys.HoldingManual),
            _ => stack.Container ?? string.Empty,
        };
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

    private string SourceLabel(string source)
    {
        var key = SourceNames.LocKey(source);
        return key is not null ? _localizer.Get(key) : source;
    }

    /// <summary>Orders slots like the character screen rather than alphabetically.</summary>
    private static IEnumerable<string> SlotOrder(IEnumerable<string> slots)
    {
        string[] order =
        [
            "Weapon", "OffHand", "Head", "Body", "Hands", "Legs", "Feet",
            "Ears", "Neck", "Wrists", "RingLeft", "RingRight",
        ];

        var present = slots.ToHashSet(StringComparer.Ordinal);
        foreach (var slot in order)
        {
            if (present.Remove(slot))
            {
                yield return slot;
            }
        }

        // Anything the contract gains later still shows, just at the end.
        foreach (var rest in present.OrderBy(s => s, StringComparer.Ordinal))
        {
            yield return rest;
        }
    }

    private static long? ParseId(string? value) =>
        long.TryParse(value, out var id) && id > 0 ? id : null;

    /// <summary>Shortens an ISO timestamp to a plain date; falls back to the raw text.</summary>
    private static string ShortDate(string isoTimestamp) =>
        DateTimeOffset.TryParse(isoTimestamp, out var parsed) ? parsed.ToLocalTime().ToString("d") : isoTimestamp;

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
}
