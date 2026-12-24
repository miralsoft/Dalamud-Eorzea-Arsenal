using System.Globalization;
using System.Numerics;
using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using EorzeaArsenal.Core;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;
using EorzeaArsenal.Plugin.Services;
using EorzeaArsenal.Plugin.UI.Pages;
using ArStep = ArsenalUI.SourceStep;

namespace EorzeaArsenal.Plugin.UI;

/// <summary>
/// Renders the server's <c>routes[]</c> sourcing — "how to get this piece" — shared by the Teams farm
/// table and the BiS window/tooltip so the two never disagree. It turns the routes into an ordered list
/// of concrete <b>steps</b> (fight it / buy it / upgrade it), each with its own "have / need" from the
/// player's inventory, so a Tome+ piece reads as "first get the base, then augment" rather than
/// assuming the base is already in hand. Purely presentational (R11); ownership + the map come through
/// <see cref="IWorldActions"/>. The primary route follows the web's <c>FarmPlanner::primaryRoute</c>.
/// </summary>
/// <remarks>
/// Drawn with ArsenalUI throughout: every way as the library's sourcing steps (<see cref="Draw"/>), the farm's
/// compact summary in the theme's colours (<see cref="DrawCompact"/>), the map entry as a library menu item.
/// </remarks>
internal sealed class SourcingView
{
    private readonly Localizer _localizer;
    private readonly IWorldActions _world;
    private readonly ObtainService _obtain;
    private readonly HoldingsService _holdings;
    private readonly Func<long, uint>? _iconOf;

    /// <summary>Creates the renderer.</summary>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="world">Game actions: how many of an item is owned (live), and pin a vendor on the map.</param>
    /// <param name="obtain">Sourcing lookup — used to recognise an equipped item as a tome base.</param>
    /// <param name="holdings">Server-side owned counts (retainers included); preferred over the live count.</param>
    /// <param name="iconOf">The game's icon of an item, for the steps drawn with ArsenalUI; no icons without it.</param>
    public SourcingView(Localizer localizer, IWorldActions world, ObtainService obtain, HoldingsService holdings, Func<long, uint>? iconOf = null)
    {
        _localizer = localizer;
        _world = world;
        _obtain = obtain;
        _holdings = holdings;
        _iconOf = iconOf;
    }

    private enum StepKind
    {
        Fight,
        Buy,
        Augment,
        Craft,
        Market,
        Retired,
        BaseOwned,

        /// <summary>The coffer this piece drops in is already in the bag — nothing left to farm.</summary>
        CofferOwned,
    }

    private string T(string key) => _localizer.Get(key);

    private bool German => _localizer.Language == Localizer.German;

    /// <summary>
    /// Whether the counts on screen may be read as "this character's". Only ever true for the player's
    /// own character: the plugin can see nobody else's bags, retainers or tomestones, so on a
    /// teammate's row a have/need line would be the player's own stock wearing someone else's name.
    /// The requirement itself is still shown — it is the same for everyone — just never the comparison.
    /// </summary>
    private bool _ownershipKnown = true;

    /// <summary>
    /// How many of an item the player owns: the higher of the server's holdings and the live in-game
    /// count.
    /// </summary>
    /// <remarks>
    /// Neither source alone is right. Only the server sees a retainer's stock (as of its last visit),
    /// so it must be able to win. But a server <c>0</c> means "no record", not "you own none": a
    /// <b>currency</b> like the weekly tomestone is never part of the inventory sync at all, and a
    /// material only synced after the tracked-items list arrived has no rows yet — taking the server's
    /// number there would report 0 of 495 tomestones to a player holding 1109. The game is always right
    /// about what is local, the server adds what is remote, so the maximum is the honest answer; the
    /// only error it can make is briefly counting retainer stock that was already spent.
    /// </remarks>
    private int Owned(long itemId)
    {
        if (itemId <= 0)
        {
            return 0;
        }

        var live = _world.OwnedCount((uint)itemId);
        return _holdings.TryGet(itemId, out var stored) ? Math.Max(stored, live) : live;
    }

    /// <summary>Warms holdings for every material/token/base id a piece references, so counts are ready.</summary>
    private void EnsureHoldings(List<FarmRoute>? routes)
    {
        if (!_ownershipKnown)
        {
            return; // nothing on this row is counted, so nothing needs counting
        }

        var ids = new List<long>();
        CollectHoldingsIds(routes, ids, 0);
        if (ids.Count > 0)
        {
            _ = _holdings.PrefetchAsync(ids, System.Threading.CancellationToken.None);
        }
    }

    private static void CollectHoldingsIds(List<FarmRoute>? routes, List<long> into, int depth)
    {
        if (routes is null || depth > 2)
        {
            return;
        }

        foreach (var route in routes)
        {
            // The coffer counts too: one sitting on a retainer is invisible to the live read, and it is
            // exactly what turns "go and fight for it" into "you already have it".
            if (route.Via is { Id: > 0 } via)
            {
                into.Add(via.Id);
            }

            foreach (var cost in route.Cost ?? [])
            {
                if (cost.Id is { } id && id > 0)
                {
                    into.Add(id);
                }

                foreach (var baseId in cost.Ids ?? [])
                {
                    into.Add(baseId);
                }

                CollectHoldingsIds(cost.Chain, into, depth + 1);
            }
        }
    }

    /// <summary>Localizes a gear-slot key in both languages, the same names Gear vs BiS uses (<see cref="SlotNames"/>).</summary>
    public string SlotName(string key) => _localizer.Get(SlotNames.LocKey(key));

    /// <summary>The short name of an acquisition source, shown as small text beside a piece.</summary>
    public string SourceLabel(string? source) => source switch
    {
        "savage" => "Savage",
        "tomeplus" => "Tome+",
        "tome" => "Tome",
        _ => T(LocKeys.TeamsFarmUnknownSource),
    };

    /// <summary>Sort rank by how hard a piece is to get: savage first, then tome+, tome, unknown.</summary>
    public static int SourceRank(string? source) => source switch
    {
        "savage" => 0,
        "tomeplus" => 1,
        "tome" => 2,
        _ => 3,
    };

    // --- Public rendering -------------------------------------------------------------------------

    /// <summary>
    /// A compact summary for the farm: the primary way's steps joined by an arrow, each in the colour of whether it
    /// can be done now, a fight in the link colour like every other content name, plus an "or ..." hint when other
    /// ways exist (the hover lists them all). Without any way, a muted dash.
    /// </summary>
    /// <remarks>
    /// Wrapped within the room left on the line, never past the right edge of the window or card it stands in
    /// (2.0 review, round 4): a part that does not fit after the one before starts a new line at the summary's
    /// left edge, an arrow staying with the step after it; a part wider than the whole room wraps inside it. Call
    /// it inside a group, so a new line starts at the summary's left edge and the hover covers every line.
    /// </remarks>
    public void DrawCompact(ArFrame ar, string? source, List<FarmRoute>? routes, long equippedItemId = 0, bool ownershipKnown = true)
    {
        _ownershipKnown = ownershipKnown;
        EnsureHoldings(routes);
        var methods = BuildMethods(source, routes, equippedItemId);
        var muted = ImGui.ColorConvertU32ToFloat4(ar.Style.TextMuted);
        if (methods.Count == 0)
        {
            ImGui.TextColored(muted, "-");
            return;
        }

        var gap = ar.Px(ar.Style.SpaceUnit);
        var line = new CompactLine(ImGui.GetCursorScreenPos().X, ImGui.GetContentRegionAvail().X);

        // A wrap position of 0 wraps text at the content region's right edge, the edge the line measures against.
        ImGui.PushTextWrapPos(0f);
        var steps = methods[0];
        for (var i = 0; i < steps.Count; i++)
        {
            var (ready, _) = StepStatus(steps[i]);
            var color = ImGui.ColorConvertU32ToFloat4(StepColor(ar, steps[i], ready));
            var text = CompactStep(steps[i]);
            if (i == 0)
            {
                line.Place(ImGui.CalcTextSize(text).X, gap);
                line.Text(color, text);
                continue;
            }

            // The arrow goes with the step after it, so no line ends in one.
            line.Place(ImGui.CalcTextSize("→").X + gap + ImGui.CalcTextSize(text).X, gap);
            line.Text(muted, "→");
            ImGui.SameLine(0f, gap);
            line.Text(color, text);
        }

        // Say plainly when the way on screen is one the player can take right now: that is the whole
        // reason it was moved to the front. On a line of its own it needs no separator.
        if (_ownershipKnown && IsDoableNow(steps))
        {
            var doable = T(LocKeys.SourceDoableNow);
            var beside = line.Place(ImGui.CalcTextSize($"· {doable}").X, gap * 1.5f);
            line.Text(ImGui.ColorConvertU32ToFloat4(ar.Style.Ok.Text), beside ? $"· {doable}" : doable);
        }

        // There is another way in (e.g. a savage piece can also be traded for books): name it briefly
        // so the row does not read as if the drop were the only option.
        if (methods.Count > 1 && methods[1].Count > 0)
        {
            var other = $"{T(LocKeys.SourceOr)} {StepVerb(methods[1][^1])}";
            line.Place(ImGui.CalcTextSize(other).X, gap * 1.5f);
            line.Text(muted, other);
        }

        ImGui.PopTextWrapPos();
    }

    /// <summary>
    /// The flow of <see cref="DrawCompact"/>: where the next part goes, beside the last one or at the start of a new
    /// line, measured against the right edge of the room the summary started in. A struct, so a frame allocates
    /// nothing for it.
    /// </summary>
    private struct CompactLine(float left, float room)
    {
        private readonly float _right = left + MathF.Max(room, 1f);
        private float _end = float.NaN;

        /// <summary>
        /// Readies the next part: beside the one before (true) when it fits there, otherwise on a new line.
        /// </summary>
        /// <param name="width">The part's width, its leading arrow included.</param>
        /// <param name="spacing">The space between it and the part before on the same line.</param>
        public readonly bool Place(float width, float spacing)
        {
            if (float.IsNaN(_end))
            {
                return true;
            }

            if (_end + spacing + width <= _right)
            {
                ImGui.SameLine(0f, spacing);
                return true;
            }

            return false;
        }

        /// <summary>Draws one piece of text where the cursor is and notes where it ended.</summary>
        public void Text(Vector4 color, string text)
        {
            ImGui.TextColored(color, text);

            // A piece the wrap broke onto more lines ends below: the next part starts a line of its own.
            var min = ImGui.GetItemRectMin();
            var max = ImGui.GetItemRectMax();
            _end = max.Y - min.Y > ImGui.GetTextLineHeight() * 1.5f ? _right : max.X;
        }
    }

    /// <summary>
    /// The fights a piece drops in, in the player's language, for the farm's view by boss: the fights of its
    /// primary way when that way is a drop (the coffer where no fight is linked), none otherwise.
    /// </summary>
    /// <param name="source">The piece's source, which picks the primary way.</param>
    /// <param name="routes">The server's routes.</param>
    /// <returns>The fights, possibly none.</returns>
    public IReadOnlyList<string> DropPlaces(string? source, List<FarmRoute>? routes)
    {
        var primary = PrimaryRoute(source, routes);
        if (primary is null || !string.Equals(primary.Kind, "drop", StringComparison.Ordinal))
        {
            return [];
        }

        var duties = LocalizeDuties(primary.Duties, primary.DutyContentIds);
        if (duties.Count > 0)
        {
            return duties;
        }

        return primary.Via is { } via ? [$"{T(LocKeys.TeamsFarmCoffer)}: {ItemName(via.Id, via.Name)}"] : [];
    }

    // --- ArsenalUI rendering (2.0) ----------------------------------------------------------------

    /// <summary>
    /// Every way to get a piece, drawn with ArsenalUI: each way as the library's sourcing steps (a number that
    /// becomes a tick once the step is covered, the item's icon, what to do and "have / need"), the ways kept
    /// apart by an "or" divider. Used in the Gear page's hovers, the advisor and the hover overlay.
    /// </summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="source">The piece's source, which picks the primary way.</param>
    /// <param name="routes">The server's routes.</param>
    /// <param name="equippedItemId">The piece worn in the slot, to recognise a tome base.</param>
    /// <param name="ownershipKnown">Whether the counts may be read as the player's own.</param>
    /// <param name="heading">Whether "Ways to get it" heads the steps.</param>
    /// <param name="full">
    /// Every cost and the coffer of a fight on each step; otherwise the headline cost and where only, for tight
    /// places like the hover overlay, where the full block is too tall but the "where" still matters.
    /// </param>
    public void Draw(ArFrame ar, string? source, List<FarmRoute>? routes, long equippedItemId = 0, bool ownershipKnown = true, bool heading = true, bool full = true)
    {
        _ownershipKnown = ownershipKnown;
        EnsureHoldings(routes);
        var methods = BuildMethods(source, routes, equippedItemId);
        if (heading)
        {
            ar.Heading(T(LocKeys.TeamsFarmWaysHeading));
        }

        if (methods.Count == 0)
        {
            ar.Caption(T(LocKeys.SourceNoInfo));
            return;
        }

        // Each method is an alternative ("drop OR trade"); the steps inside one are sequential and numbered.
        for (var m = 0; m < methods.Count; m++)
        {
            if (m > 0)
            {
                ar.Divider(T(LocKeys.SourceOr));
            }

            ar.SourcingSteps([.. methods[m].Select(step => ToLibraryStep(step, full))]);
        }
    }

    /// <summary>
    /// A "show NPC on map" entry when a mappable vendor exists. Call inside an open
    /// <see cref="ArFrame.BeginContextMenu"/>. Returns <see langword="true"/> when the entry was drawn.
    /// </summary>
    public bool DrawMapMenuItem(ArFrame ar, List<FarmRoute>? routes)
    {
        if (MappableVendor(routes) is not { } hit)
        {
            return false;
        }

        if (ar.MenuItem($"{T(LocKeys.TeamsFarmShowOnMap)}: {NpcName(hit.Npc)}", FontAwesomeIcon.MapMarkerAlt))
        {
            _world.OpenMap(hit.Pin);
        }

        return true;
    }

    /// <summary>
    /// One step as the library's: what to do and where in its text, and every counted cost as a count of its own
    /// with the item's icon (the first beside the step's icon, the others after it), which the library writes as
    /// "2 of 4" and ticks once every cost is covered. A step held already (the coffer, the base) is done without a
    /// count, a way that is gone is struck through.
    /// </summary>
    private ArStep ToLibraryStep(SourceStep step, bool full)
    {
        var parts = new List<string> { StepVerb(step) };
        if (step.HandInSlot is { } handIn)
        {
            parts.Add($"{T(LocKeys.TeamsFarmHandIn)}: {SlotName(handIn)}");
        }

        var costs = full ? step.Costs : [.. step.Costs.Take(1)];
        var counts = new List<SourceCount>();
        foreach (var cost in costs)
        {
            // A cost the player's stock answers is counted beside the text and named only; any other says what
            // the set needs in the one count form of the gear pages (GearCounts): "495 nötig".
            if (_ownershipKnown && cost.Id is { } id && id > 0)
            {
                counts.Add(new SourceCount(Owned(id), (int)cost.Count, Icon(id)));
                parts.Add(ItemName(cost.Id, cost.Name));
                continue;
            }

            parts.Add($"{ItemName(cost.Id, cost.Name)} · {GearCounts.Needed(_localizer, (int)cost.Count)}");
        }

        var where = StepWhere(step);
        if (!string.IsNullOrEmpty(where))
        {
            parts.Add(where);
        }

        // The coffer as its own part only when the "where" is the fight; otherwise the where already is the coffer.
        if (full && step.Coffer is { Length: > 0 } coffer && step.Duties is { Count: > 0 })
        {
            parts.Add($"{T(LocKeys.TeamsFarmCoffer)}: {coffer}");
        }

        var headline = costs.FirstOrDefault();
        var result = new ArStep(string.Join(" · ", parts), headline?.Id is { } itemId && itemId > 0 ? Icon(itemId) : null)
        {
            // Holding the coffer or the base is the step done: a tick, and no "1/1" beside it.
            Done = step.Kind is StepKind.BaseOwned or StepKind.CofferOwned,

            // A way that is gone (a retired vendor): a cross and the text struck through.
            Unavailable = step.Kind == StepKind.Retired,
        };

        if (counts.Count == 0)
        {
            return result;
        }

        // One count, the headline's: beside the step's icon, which is the headline's item, and the library ticks
        // the step once it is covered.
        if (counts.Count == 1 && _ownershipKnown && headline?.Id is > 0)
        {
            return result with { Have = counts[0].Have, Need = counts[0].Need };
        }

        // Several: each with its own icon; the library ticks the step once every one of them is covered.
        return result with { Counts = counts };
    }

    /// <summary>The game's icon of an item, or <see langword="null"/> where it has none or no resolver was given.</summary>
    private uint? Icon(long itemId) => _iconOf?.Invoke(itemId) is { } found && found > 0 ? found : null;

    // --- Step model -------------------------------------------------------------------------------

    private sealed record SourceStep(
        StepKind Kind,
        IReadOnlyList<FarmCostPart> Costs,
        FarmNpc? Npc,
        IReadOnlyList<string>? Shops,
        string? Coffer,
        IReadOnlyList<string> Duties,
        string? HandInSlot);

    /// <summary>
    /// Every way to get a piece, best/normal first — each an independent alternative (drop <i>or</i>
    /// trade <i>or</i> craft), and each already flattened into its own sequential steps (a Tome+ trade
    /// becomes "get the base, then augment"). This is what the detail view lists in full.
    /// </summary>
    private List<List<SourceStep>> BuildMethods(string? source, List<FarmRoute>? routes, long equippedItemId)
    {
        var methods = new List<List<SourceStep>>();
        foreach (var route in OrderedRoutes(source, routes))
        {
            var steps = FlattenRoute(route, equippedItemId, 0);
            if (steps.Count > 0)
            {
                methods.Add(steps);
            }
        }

        // A way the player can take right now beats the one the source suggests. Holding the coffer, or
        // having the books for the trade, is worth more than being told to go and fight for it — and
        // seeing that without opening anything is the point. Stable, so equally-doable ways keep the
        // server's order, and skipped entirely for a teammate, whose stock is not ours to rank by.
        if (_ownershipKnown && methods.Count > 1)
        {
            return [.. methods.OrderByDescending(IsDoableNow)];
        }

        return methods;
    }

    /// <summary>Whether every step of a way is satisfied by what the player already holds.</summary>
    private bool IsDoableNow(List<SourceStep> steps) =>
        steps.Count > 0
        && steps.All(s => s.Kind != StepKind.Retired && StepStatus(s).Ready)
        && steps.Any(s => s.Kind is StepKind.CofferOwned or StepKind.BaseOwned or StepKind.Buy or StepKind.Augment or StepKind.Craft);

    /// <summary>The routes, the source's primary one first, then the rest in their given order.</summary>
    private static IEnumerable<FarmRoute> OrderedRoutes(string? source, List<FarmRoute>? routes)
    {
        if (routes is not { Count: > 0 })
        {
            yield break;
        }

        var primary = PrimaryRoute(source, routes);
        if (primary is not null)
        {
            yield return primary;
        }

        foreach (var route in routes)
        {
            if (!ReferenceEquals(route, primary))
            {
                yield return route;
            }
        }
    }

    /// <summary>
    /// Flattens ONE route into its sequential steps. A drop/retired is a single step; a trade expands a
    /// handed-in base from its own (primary) chain first — unless the base is already equipped — then the
    /// augment/purchase. Depth-capped so a self-referential price cannot recurse forever.
    /// </summary>
    private List<SourceStep> FlattenRoute(FarmRoute? route, long equippedItemId, int depth)
    {
        var steps = new List<SourceStep>();
        if (route is null || depth > 2)
        {
            return steps;
        }

        switch (route.Kind)
        {
            case "drop":
                // The coffer carries an item id, so it can be named in the player's language.
                var coffer = route.Via is { } via ? ItemName(via.Id, via.Name) : null;

                // A coffer already in the bag is not a drop to chase — it is one right-click away.
                // Only ever asked for the player's own character; a teammate's bags are not visible.
                var haveCoffer = _ownershipKnown && route.Via is { Id: > 0 } held && Owned(held.Id) > 0;

                steps.Add(new SourceStep(
                    haveCoffer ? StepKind.CofferOwned : StepKind.Fight,
                    [],
                    route.Npc?.FirstOrDefault(),
                    null,
                    coffer,
                    LocalizeDuties(route.Duties, route.DutyContentIds),
                    null));
                break;

            case "retired":
                steps.Add(new SourceStep(StepKind.Retired, [], null, null, null, [], null));
                break;

            default:
                var pieces = (route.Cost ?? []).Where(c => string.Equals(c.Role, "piece", StringComparison.Ordinal)).ToList();
                var effort = (route.Cost ?? []).Where(c => !string.Equals(c.Role, "piece", StringComparison.Ordinal)).ToList();

                foreach (var piece in pieces)
                {
                    if (IsBaseOwned(piece, equippedItemId))
                    {
                        steps.Add(new SourceStep(StepKind.BaseOwned, [], null, null, null, [], piece.Slot));
                    }
                    else if (piece.Chain is { Count: > 0 })
                    {
                        steps.AddRange(FlattenRoute(PrimaryRoute(AcqToSource(piece.Acq), piece.Chain), 0, depth + 1));
                    }
                    else
                    {
                        steps.Add(new SourceStep(StepKind.Buy, [], null, null, null, [], piece.Slot));
                    }
                }

                var kind = route.Kind switch
                {
                    "craft" => StepKind.Craft,
                    "market" => StepKind.Market,
                    _ => pieces.Count > 0 ? StepKind.Augment : StepKind.Buy,
                };
                steps.Add(new SourceStep(kind, effort, route.Npc?.FirstOrDefault(), route.Shops, null, [], pieces.FirstOrDefault()?.Slot));
                break;
        }

        return steps;
    }

    private static string? AcqToSource(string? acq) => acq;

    /// <summary>Whether the steps call this handed-in piece "Base owned", for adding up what is still to pay.</summary>
    /// <param name="piece">The piece the way hands in.</param>
    /// <param name="equippedItemId">The piece worn in the slot.</param>
    /// <param name="ownershipKnown">Whether it is the player's own character, whose bags the plugin sees.</param>
    /// <returns>Whether its base is there.</returns>
    public bool HasBase(FarmCostPart piece, long equippedItemId, bool ownershipKnown)
    {
        _ownershipKnown = ownershipKnown;
        return IsBaseOwned(piece, equippedItemId);
    }

    /// <summary>
    /// Whether the handed-in base is already owned, so the "buy the base" step collapses to "base owned":
    /// either it is owned <b>anywhere</b> (any of the server's base ids for the slot held per holdings,
    /// retainers included) or it is the currently equipped piece.
    /// </summary>
    /// <remarks>
    /// For a teammate only the equipped check applies. What they wear comes from the team data and is
    /// real; what they hold in bags or on a retainer is not something the plugin can see, and answering
    /// it from the player's own stock would put a stranger's name on the player's inventory.
    /// </remarks>
    private bool IsBaseOwned(FarmCostPart piece, long equippedItemId)
    {
        if (_ownershipKnown)
        {
            if (piece.Id is { } single && single > 0 && Owned(single) > 0)
            {
                return true;
            }

            foreach (var id in piece.Ids ?? [])
            {
                if (Owned(id) > 0)
                {
                    return true;
                }
            }
        }

        return IsEquippedBase(equippedItemId, piece.Slot);
    }

    /// <summary>
    /// Whether the currently equipped item is the tome base for a slot — resolved from its own sourcing
    /// (a tome piece of the same slot). The fast path for a worn base, and the only path until the
    /// server sends the base ids.
    /// </summary>
    private bool IsEquippedBase(long equippedItemId, string? slot)
    {
        if (equippedItemId <= 0 || string.IsNullOrEmpty(slot) || !_obtain.TryGet(equippedItemId, out var info))
        {
            return false;
        }

        return string.Equals(info?.Source, "tome", StringComparison.Ordinal) && SameSlot(info?.Slot, slot);
    }

    /// <summary>
    /// Whether two slot keys refer to the same wear position. A ring fits either finger, and the config
    /// files a ring item under one canonical ring slot, so <c>RingLeft</c> and <c>RingRight</c> are
    /// treated as one — otherwise a base ring worn in one finger would not satisfy the other's augment.
    /// </summary>
    private static bool SameSlot(string? a, string? b)
    {
        if (string.Equals(a, b, StringComparison.Ordinal))
        {
            return true;
        }

        return IsRing(a) && IsRing(b);
    }

    private static bool IsRing(string? slot) =>
        string.Equals(slot, "RingLeft", StringComparison.Ordinal) || string.Equals(slot, "RingRight", StringComparison.Ordinal);

    // --- Step text --------------------------------------------------------------------------------

    /// <summary>
    /// An item's name in the player's language. The server names everything in English, but the game
    /// carries every language — so whenever an id came along, the game's own name wins and the player
    /// reads what the item is actually called on their client.
    /// </summary>
    /// <param name="itemId">The item id the server sent, if any.</param>
    /// <param name="serverName">The server's English name, used when the id is missing or unknown.</param>
    /// <returns>The best name available.</returns>
    private string ItemName(long? itemId, string? serverName)
    {
        if (itemId is { } id && id > 0 && _world.LocalizedItemName(id) is { Length: > 0 } localized)
        {
            return localized;
        }

        return serverName ?? (itemId is { } raw && raw > 0 ? $"#{raw}" : T(LocKeys.TeamsFarmCoffer));
    }

    /// <summary>Whether a step is satisfied by what the player owns, plus the total items still short.</summary>
    private (bool Ready, int Short) StepStatus(SourceStep step)
    {
        if (step.Kind is StepKind.Fight or StepKind.Market or StepKind.BaseOwned or StepKind.CofferOwned)
        {
            return (true, 0); // an action, or already done
        }

        if (step.Kind == StepKind.Retired)
        {
            return (false, 0);
        }

        if (!_ownershipKnown)
        {
            // Someone else's row: the step is neither "done" nor "short" — it is simply not our answer
            // to give, so it renders neutrally rather than green or red.
            return (true, 0);
        }

        var shortBy = 0;
        foreach (var cost in step.Costs)
        {
            if (cost.Id is { } id && id > 0)
            {
                shortBy += Math.Max(0, cost.Count - Owned(id));
            }
        }

        return (shortBy == 0, shortBy);
    }

    /// <summary>
    /// The colour of a step, which says one thing only: <b>can this be done right now</b>.
    /// </summary>
    /// <remarks>
    /// The theme's "ok" colour means "yes, you have what it takes" everywhere in the plugin: on BiS pieces, in
    /// the advisor grid, here. It must therefore never appear on a teammate's row, where the plugin cannot
    /// see their stock: colouring a purchase green there would claim they can afford it. The kind of
    /// step is carried by its verb ("Fight", "Buy", "Upgrade"), not by the colour, so the two never
    /// compete for the same signal.
    /// </remarks>
    private uint StepColor(ArFrame ar, SourceStep step, bool ready) => step.Kind switch
    {
        // An activity: there is nothing to hold for it, so readiness does not apply to anyone. A fight is a
        // content name, in the link colour like every other one (2.0 review: it was a blue of its own).
        StepKind.Fight => ar.Style.AccentText,

        // You are holding the chest: as "now" as it gets.
        StepKind.CofferOwned => ar.Style.Ok.Text,

        // A fact about the world, not about a person.
        StepKind.Retired => ar.Style.Miss.Text,

        // The one ownership statement that holds for a teammate too: it comes from what they wear,
        // which the team shares, not from the player's own bags.
        StepKind.BaseOwned => ar.Style.Ok.Text,

        // Someone else's row: not ours to judge, so it stays neutral rather than guessing.
        _ when !_ownershipKnown => ar.Style.TextSecondary,

        // Short of something is the normal state of farming, not an error: the waiting colour, not the cross.
        _ => ready ? ar.Style.Ok.Text : ar.Style.Wait.Text,
    };

    private string StepVerb(SourceStep step) => step.Kind switch
    {
        StepKind.Fight => T(LocKeys.SourceStepFight),
        StepKind.Augment => T(LocKeys.SourceStepAugment),
        StepKind.Craft => T(LocKeys.SourceStepCraft),
        StepKind.Market => T(LocKeys.TeamsFarmMarket),
        StepKind.Retired => T(LocKeys.TeamsFarmRetired),
        StepKind.BaseOwned => T(LocKeys.SourceBaseOwned),
        StepKind.CofferOwned => T(LocKeys.SourceCofferOwned),
        _ => step.HandInSlot is not null && step.Costs.Count == 0 ? T(LocKeys.SourceStepBase) : T(LocKeys.SourceStepBuy),
    };

    /// <summary>The compact chip for a step in the table cell: the verb plus its headline cost/where.</summary>
    private string CompactStep(SourceStep step)
    {
        switch (step.Kind)
        {
            case StepKind.Fight:
                return step.Duties is { Count: > 0 } d ? d[0] : T(LocKeys.SourceStepFight);
            case StepKind.Retired:
                return T(LocKeys.TeamsFarmRetired);
            case StepKind.BaseOwned:
                return T(LocKeys.SourceBaseOwned);
            case StepKind.CofferOwned:
                return T(LocKeys.SourceCofferOwned);
            default:
                var headline = step.Costs.FirstOrDefault();
                var verb = StepVerb(step);
                if (headline is null)
                {
                    return verb;
                }

                return $"{verb} {ItemName(headline.Id, headline.Name)} · {GearCounts.Needed(_localizer, (int)headline.Count)}";
        }
    }

    /// <summary>A vendor's name in the player's language, falling back to the server's English one.</summary>
    private string NpcName(FarmNpc npc) =>
        _world.LocalizedNpcName(npc.Id, npc.Name) ?? npc.Name ?? string.Empty;

    /// <summary>A duty's name in the player's language, falling back to the server's English one.</summary>
    private string DutyName(string englishName) =>
        _world.LocalizedDutyName(englishName) ?? englishName;

    /// <summary>
    /// The fight names in the player's language. The server sends the game's own instance ids
    /// alongside the English names, which is the exact way — but it omits the ones it could not
    /// resolve, so the ids only line up with the names when there is one for each. Anything else falls
    /// back to matching the English spelling, which is approximate but never mislabels a fight.
    /// </summary>
    /// <param name="names">The English duty names.</param>
    /// <param name="contentIds">The parallel instance ids, when the server knew all of them.</param>
    /// <returns>The names to display.</returns>
    private IReadOnlyList<string> LocalizeDuties(List<string>? names, List<long>? contentIds)
    {
        if (names is not { Count: > 0 })
        {
            return [];
        }

        if (contentIds is { Count: > 0 } ids && ids.Count == names.Count)
        {
            return [.. names.Select((name, i) => _world.LocalizedDutyNameById(ids[i]) ?? DutyName(name))];
        }

        return [.. names.Select(DutyName)];
    }

    private string StepWhere(SourceStep step)
    {
        if (step.Kind == StepKind.Fight)
        {
            // Prefer the fight name(s); if the server did not link one, the coffer name is the fallback.
            // They are already in the player's language — see LocalizeDuties.
            if (step.Duties is { Count: > 0 } d)
            {
                return string.Join(", ", d);
            }

            return step.Coffer is { Length: > 0 } coffer ? $"{T(LocKeys.TeamsFarmCoffer)}: {coffer}" : string.Empty;
        }

        if (step.Npc is { } npc && !string.IsNullOrEmpty(npc.Name))
        {
            var zoneName = _world.LocalizedZoneName(npc.ZoneId, npc.Zone) ?? npc.Zone;
            var zone = string.IsNullOrEmpty(zoneName) ? string.Empty : $" · {zoneName}";
            var coords = npc is { X: { } x, Y: { } y }
                ? $" ({x.ToString("0.#", CultureInfo.InvariantCulture)}, {y.ToString("0.#", CultureInfo.InvariantCulture)})"
                : string.Empty;
            return $"{NpcName(npc)}{zone}{coords}";
        }

        return step.Shops is { Count: > 0 } shops && !string.IsNullOrEmpty(shops[0]) ? shops[0] : string.Empty;
    }

    // --- Primary route + map ----------------------------------------------------------------------

    /// <summary>
    /// The route matching <paramref name="source"/> (savage → drop, else the trade), falling back to
    /// any trade then the first route — the web's <c>FarmPlanner::primaryRoute</c> rule.
    /// </summary>
    public static FarmRoute? PrimaryRoute(string? source, List<FarmRoute>? routes)
    {
        if (routes is not { Count: > 0 })
        {
            return null;
        }

        if (string.Equals(source, "savage", StringComparison.Ordinal))
        {
            var drop = routes.FirstOrDefault(r => string.Equals(r.Kind, "drop", StringComparison.Ordinal));
            if (drop is not null)
            {
                return drop;
            }
        }

        return routes.FirstOrDefault(r => string.Equals(r.Kind, "trade", StringComparison.Ordinal)) ?? routes[0];
    }

    private (FarmNpc Npc, MapPin Pin)? MappableVendor(List<FarmRoute>? routes)
    {
        foreach (var route in routes ?? [])
        {
            foreach (var npc in route.Npc ?? [])
            {
                if (_world.ResolvePin(npc) is { } pin)
                {
                    return (npc, pin);
                }
            }
        }

        return null;
    }

    /// <summary>Whether any route has a vendor that can be pinned on the map.</summary>
    public bool HasMapTarget(List<FarmRoute>? routes) => MappableVendor(routes) is not null;
}
